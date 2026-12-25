using System;
using System.IO;
using System.Threading;
using System.Net.Sockets;
using AOT.Framework.Core.Log;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Network
{
	/// <summary>
	/// Web Socket 网络频道。
	/// </summary>
	internal sealed class WebSocketNetworkChannel : NetworkChannelBase
	{
		/// <summary>
		/// 最近一次连接的地址，用于在地址解析完成后创建 WebSocket 客户端。
		/// </summary>
		private Uri m_lastAddress;

		/// <summary>
		/// 取消令牌源。每次连接都会重建（见 OnConnectEndPointReady），
		/// 原实现为 readonly 且只 Cancel 不重建，导致 Cancel 之后频道永远无法重连。
		/// </summary>
		private CancellationTokenSource m_cancellationTokenSource;

		/// <summary>
		/// 初始化网络频道的新实例。
		/// </summary>
		public WebSocketNetworkChannel() { }

		/// <summary>
		/// WebSocket 的 URL 由底层客户端自行解析，无需在这里做 DNS 解析。
		/// </summary>
		protected override bool NeedResolveHost => false;

		/// <summary>
		/// 连接到远程主机。
		/// </summary>
		/// <param name="address">远程主机的地址。</param>
		public override void Connect(Uri address)
		{
			if (m_IsConnecting) return;

			m_lastAddress = address;
			base.Connect(address);
		}

		/// <summary>
		/// 地址解析完成后创建 WebSocket 客户端并发起连接。
		/// </summary>
		protected override void OnConnectEndPointReady()
		{
			WebSocketNetSocket socket = null;
			socket = new WebSocketNetSocket(m_lastAddress.ToString(), buffer => ReceiveCallback(socket, buffer), _ => CloseLost(socket));
			m_Socket                  = socket;
			m_cancellationTokenSource = new CancellationTokenSource();

			PrepareForConnecting();
			ConnectAsync().Forget();
		}

		/// <summary>
		/// 关闭时仅摘出当前连接的令牌源，避免取消回调中重建的连接。
		/// </summary>
		/// <returns>当前连接的令牌源</returns>
		protected override CancellationTokenSource DetachConnectionToken() => Interlocked.Exchange(ref m_cancellationTokenSource, null);

		/// <summary>
		/// 判断频道是否已关闭
		/// </summary>
		/// <returns>Socket 断开且连接令牌已取消时返回 true</returns>
		private bool IsClose()
		{
			return m_Socket is { IsConnected: false } && m_cancellationTokenSource?.IsCancellationRequested == true;
		}

		/// <summary>
		/// 处理发送：序列化待发消息并交由底层 WebSocket 发出
		/// </summary>
		/// <returns>是否发送成功</returns>
		protected override bool ProcessSend()
		{
			lock (m_SendPacketPool)
			{
				if (m_SendPacketPool.Count <= 0) return false;

				while (m_SendPacketPool.First != null)
				{
					var msgObj        = m_SendPacketPool.First.Value;
					var sentMessageId = -1;

					try
					{
						sentMessageId = ProcessSendMessage(msgObj);
#if ENABLE_NETWORK_REQ_LOG
						DebugSendLog(msgObj, sentMessageId);
#endif
					}
					catch (Exception exception)
					{
						IsOpen = false;
						if (m_NetworkChannelError == null) throw;
						var socketException = exception as SocketException;
						EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
						                      errorCode: ENetworkErrorCode.SerializeError,
						                      socketError: socketException?.SocketErrorCode ?? SocketError.Success,
						                      errorMessage: exception.ToString());
						return false;
					}
					finally
					{
						m_SendPacketPool.RemoveFirst();
					}

					if (sentMessageId == -1)
					{
						const string errorMessage = "序列化消息失败。";
						if (m_NetworkChannelError == null) throw new InvalidOperationException(errorMessage);
						EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
						                      errorCode: ENetworkErrorCode.SerializeError,
						                      socketError: SocketError.Success,
						                      errorMessage: errorMessage);
						return false;
					}

					m_SendState.Reset();
				}

				return true;
			}
		}

		/// <summary>
		/// 处理发送消息对象
		/// </summary>
		/// <param name="msgObj">消息对象</param>
		/// <returns>本次发送的消息 ID</returns>
		/// <exception cref="InvalidOperationException"></exception>
		protected override int ProcessSendMessage(MessageObject msgObj)
		{
			if (IsClose())
			{
				IsOpen = false;
				EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
				                      errorCode: ENetworkErrorCode.SocketError,
				                      socketError: SocketError.Disconnecting,
				                      errorMessage: "网络频道正在关闭。");
				return -1;
			}

			var messageId = base.ProcessSendMessage(msgObj);
			var webSocketClientNetSocket = (WebSocketNetSocket)m_Socket;

			var buffer = new byte[m_SendState.CacheStream.Length];
			m_SendState.CacheStream.Seek(0, SeekOrigin.Begin);
			_ = m_SendState.CacheStream.Read(buffer, 0, buffer.Length);

			webSocketClientNetSocket.Client.SendAsync(buffer);
			return messageId;
		}

		/// <summary>
		/// 异步连接远程主机（超时与取消由 CancellationTokenSource 控制）
		/// </summary>
		private async UniTaskVoid ConnectAsync()
		{
			var cancellationTokenSource = m_cancellationTokenSource;
			if (cancellationTokenSource == null) return;

			try
			{
				m_IsConnecting = true;
				var socketClient = (WebSocketNetSocket)m_Socket;

				// 连接超时/取消由 CTS 控制：原实现是 async void，既无超时也无取消，失败还可能抛出。
				cancellationTokenSource.CancelAfter(NetworkModule.CONNECT_TIMEOUT_MILLISECONDS);

				await socketClient.ConnectAsync(cancellationTokenSource.Token);
				lock (m_SendPacketPool)
				{
					lock (CloseLock)
					{
						if (!ReferenceEquals(cancellationTokenSource, m_cancellationTokenSource)) return;
						ConnectCallback(new ConnectState(socketClient));
					}
				}
			}
			catch (OperationCanceledException)
			{
				lock (CloseLock)
				{
					if (!ReferenceEquals(cancellationTokenSource, m_cancellationTokenSource)) return;

					m_IsConnecting = false;
					IsOpen         = false;
					EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
					                      errorCode: ENetworkErrorCode.ConnectError,
					                      socketError: SocketError.TimedOut,
					                      errorMessage: $"WebSocket 连接已取消或超时（{NetworkModule.CONNECT_TIMEOUT_MILLISECONDS}ms）。");
				}
			}
			catch (Exception exception)
			{
				lock (CloseLock)
				{
					if (!ReferenceEquals(cancellationTokenSource, m_cancellationTokenSource)) return;

					m_IsConnecting = false;
					var socketException = exception as SocketException;
					if (m_NetworkChannelError == null)
					{
						// UniTaskVoid 中禁止抛出，否则异常无人接管。
						FuLogger.LogError(exception.ToString());
						return;
					}

					EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
					                      errorCode: ENetworkErrorCode.ConnectError,
					                      socketError: socketException?.SocketErrorCode ?? SocketError.Success,
					                      errorMessage: exception.ToString());
				}
			}
		}

		/// <summary>
		/// 连接完成回调：校验连接状态，成功后重置计数并广播连接成功事件
		/// </summary>
		/// <param name="connectState">连接状态</param>
		private void ConnectCallback(ConnectState connectState)
		{
			m_IsConnecting = false;
			try
			{
				var webSocketNetSocket = (WebSocketNetSocket)m_Socket;
				if (!webSocketNetSocket.IsConnected)
					throw new SocketException((int)ENetworkErrorCode.ConnectError);
			}
			catch (ObjectDisposedException)
			{
				return;
			}
			catch (Exception exception)
			{
				IsOpen = false;
				if (m_NetworkChannelError == null) throw;
				var socketException = exception as SocketException;
				EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
				                      errorCode: ENetworkErrorCode.ConnectError,
				                      socketError: socketException?.SocketErrorCode ?? SocketError.Success,
				                      errorMessage: exception.ToString());
				return;
			}

			m_SendState.Reset();

			m_SendPacketPool.Clear();
			lock (m_HeartBeatLock) m_HeartBeatState.Reset(true);
			EnqueueLifecycleEvent(EChannelLifecycleEventType.Connected);
			IsOpen = true;
		}

		/// <summary>
		/// 底层消息回调：投递数据到接收缓冲并驱动心跳重置
		/// </summary>
		/// <param name="source">本次接收所属的连接</param>
		/// <param name="buffer">收到的原始字节</param>
		private void ReceiveCallback(WebSocketNetSocket source, byte[] buffer)
		{
			lock (CloseLock)
			{
				if (!ReferenceEquals(source, m_Socket)) return;
				ProcessReceivedBytes(source, buffer);
			}
		}

		/// <summary>
		/// 解析当前连接收到的完整消息。
		/// </summary>
		/// <param name="source">本次接收所属的连接</param>
		/// <param name="buffer">收到的原始字节</param>
		private void ProcessReceivedBytes(WebSocketNetSocket source, byte[] buffer)
		{
			try
			{
				lock (m_HeartBeatLock)
				{
					// 收包仅清零丢失计数，不重置流逝时长
					m_HeartBeatState.Reset(false);
				}

				if (buffer.Length < NetworkModule.PACKET_HEADER_LENGTH) return;

				PacketHeader header;
				try
				{
					header = NetworkChannelHelper.ParseHeader(buffer);
				}
				catch (InvalidOperationException)
				{
					EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
					                      errorCode: ENetworkErrorCode.DeserializePacketHeaderError,
					                      errorMessage: "包头无效。");
					return;
				}

				var bodyLength = (int)(header.PacketLength - NetworkModule.PACKET_HEADER_LENGTH);
				m_ReceiveState.ZipFlag = header.ZipFlag;
				m_ReceiveState.Reset(bodyLength);
				if (buffer.Length < bodyLength) return;

				var body = buffer.ReadBytes(NetworkModule.PACKET_HEADER_LENGTH, bodyLength);
				if (m_ReceiveState.ZipFlag != 0)
				{
					// 解压
					body = Utility.Zip.Decompress(body);
				}

				// 反序列化数据
				var deserializeSuccess = NetworkChannelHelper.DeserializePacketBody(body, header.MessageId, out var msgObj);
				if (!deserializeSuccess)
				{
					// 未注册 messageId：Warn 已由 NetworkChannelHelper 输出。这里只丢弃本包并返回，
					// 不报 Error（否则触发断线重连）、不入队 null。
					return;
				}

				msgObj.SetUniqueId(header.UniqueId);

#if ENABLE_NETWORK_RSP_LOG
					DebugReceiveLog(msgObj, header.MessageId);
#endif

				EnqueueReceived(source, msgObj);
			}
			catch (Exception e)
			{
				EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
				                      errorCode: ENetworkErrorCode.DeserializePacketError,
				                      errorMessage: "包体无效。" + e.Message + "\n" + e.StackTrace);
			}
		}
	}
}
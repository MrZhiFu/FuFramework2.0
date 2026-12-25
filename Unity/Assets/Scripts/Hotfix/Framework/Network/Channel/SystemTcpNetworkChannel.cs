using System;
using System.Net.Sockets;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Core;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Network
{
	/// <summary>
	/// TCP 网络频道。
	/// 功能：
	///     1. 实现TCP网络通讯功能。
	///     2. 实现消息的发送和接收。
	/// </summary>
	internal sealed class SystemTcpNetworkChannel : NetworkChannelBase
	{
		/// <summary>
		/// 连接状态
		/// </summary>
		private ConnectState m_connectState;

		/// <summary>
		/// 当前正在接收的包头解析结果（包头期写入、包体期消费）
		/// </summary>
		private PacketHeader m_currentPacketHeader;

		/// <summary>
		/// 系统 Socket 封装
		/// </summary>
		private SystemNetSocket m_systemNetSocket;

		/// <summary>
		/// 初始化网络频道的新实例。
		/// </summary>
		public SystemTcpNetworkChannel() { }

		/// <summary>
		/// 连接到远程主机。
		/// </summary>
		/// <param name="address">远程主机的地址。</param>
		public override void Connect(Uri address)
		{
			if (m_IsConnecting) return;
			base.Connect(address);
		}

		/// <summary>
		/// 目标地址解析完成（或确认解析失败）后创建 Socket 并发起连接。
		/// </summary>
		protected override void OnConnectEndPointReady()
		{
			// 频道已销毁：不再建连。
			if (IsDisposed) return;

			// 正常流程进入这里时 m_Socket 必为空（Connect 开头已 Close 并置空）；
			// 若已有 Socket，说明是过期或并发路径，放弃本次建连，避免出现双 Socket。
			if (m_Socket != null)
			{
				m_IsConnecting = false;
				return;
			}

			if (m_IsVerifyAddress)
			{
				if (m_systemNetSocket != null)
				{
					// 旧连接未完成的异步读仍持有原数组，重连时改用独立缓冲区。
					m_ReceiveState.Dispose();
					m_ReceiveState = new ReceiveState();
					m_ReceiveState.PrepareForPacketHeader();
				}

				m_systemNetSocket = new SystemNetSocket(m_ConnectEndPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
				m_Socket          = m_systemNetSocket;
			}

			if (m_Socket == null)
			{
				const string errorMessage = "初始化网络频道失败。";
				if (m_NetworkChannelError == null) throw new InvalidOperationException(errorMessage);
				EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
				                      errorCode: ENetworkErrorCode.SocketError,
				                      socketError: SocketError.Success,
				                      errorMessage: errorMessage);
				return;
			}

			PrepareForConnecting();

			ConnectAsync();
		}

		/// <summary>
		/// 处理发送：序列化完成后发起异步发送
		/// </summary>
		/// <returns>是否成功发起发送</returns>
		protected override bool ProcessSend()
		{
			if (!base.ProcessSend()) return false;
			SendAsync();
			return true;
		}

		#region 收包

		/// <summary>
		/// 发起异步接收（写入接收缓冲区）
		/// </summary>
		/// <param name="source">本次接收所属的连接</param>
		private void ReceiveAsync(SystemNetSocket source)
		{
			try
			{
				byte[] buffer;
				int position, length;
				lock (CloseLock)
				{
					if (!ReferenceEquals(source, m_Socket) || !IsOpen) return;
					var stream = m_ReceiveState.Stream;
					buffer     = stream.GetBuffer();
					position   = (int)stream.Position;
					length     = (int)(stream.Length - stream.Position);
				}

				source.BeginReceive(buffer, position, length, SocketFlags.None, ReceiveCallback, source);
			}
			catch (Exception exception)
			{
				HandleReceiveError(source, exception);
			}
		}

		/// <summary>
		/// 迟到的接收错误不能关闭新连接的收发闸门。
		/// </summary>
		/// <param name="source">报错的连接</param>
		/// <param name="exception">接收异常</param>
		private void HandleReceiveError(SystemNetSocket source, Exception exception)
		{
			lock (CloseLock)
			{
				if (!ReferenceEquals(source, m_Socket)) return;
				IsOpen = false;
				var socketException = exception as SocketException;
				EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
				                      errorCode: ENetworkErrorCode.ReceiveError,
				                      socketError: socketException?.SocketErrorCode ?? SocketError.Success,
				                      errorMessage: exception.ToString());
			}
		}

		/// <summary>
		/// 异步接收完成回调：投递数据到接收缓冲并继续发起下一次接收
		/// </summary>
		/// <param name="asyncResult">异步操作结果</param>
		private void ReceiveCallback(IAsyncResult asyncResult)
		{
			var source = (SystemNetSocket)asyncResult.AsyncState;
			int bytesReceived;
			try
			{
				bytesReceived = source.EndReceive(asyncResult);
			}
			catch (Exception exception)
			{
				HandleReceiveError(source, exception);
				return;
			}

			if (bytesReceived <= 0)
			{
				CloseLost(source);
				return;
			}

			lock (CloseLock)
			{
				if (!ReferenceEquals(source, m_Socket)) return;
				lock (m_HeartBeatLock) m_HeartBeatState.Reset(false);

				try
				{
					ProcessReceivedBytes(bytesReceived, source);
				}
				catch (Exception exception)
				{
					// 解析失败也要续收，避免线程池回调因坏包退出。
					var socketException = exception as SocketException;
					EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
					                      errorCode: ENetworkErrorCode.DeserializePacketError,
					                      socketError: socketException?.SocketErrorCode ?? SocketError.Success,
					                      errorMessage: exception.ToString());
				}
			}

			ReceiveAsync(source);
		}

		/// <summary>
		/// 处理本次收到的字节。
		/// </summary>
		/// <param name="bytesReceived">本次收到的字节数</param>
		/// <param name="source">本次接收所属的连接</param>
		private void ProcessReceivedBytes(int bytesReceived, SystemNetSocket source)
		{
			m_ReceiveState.Stream.Position += bytesReceived;

			// 如果每凑够一个完整的数据包，就返回等待继续接收
			if (m_ReceiveState.Stream.Position < m_ReceiveState.Stream.Length) return;

			// 完整的包，从头开始处理
			m_ReceiveState.Stream.Position = 0L;
			bool processSuccess;
			if (m_ReceiveState.IsAwaitingBody)
			{
				// 解析包体
				processSuccess = ProcessPackBody(source);
			}
			else
			{
				// 解析包头
				processSuccess = ProcessPackHeader();
				if (m_ReceiveState.IsEmptyBody)
				{
					// 空消息（包体长度 = 0）：包头即整条消息，没有包体可等攒，
					// 当帧调 ProcessPackBody 解析入队并复位状态机后再返回（不能省略，否则消息丢失且状态机残留错位）。
					ProcessPackBody(source);
					return;
				}
			}

			if (!processSuccess)
			{
				FuLogger.LogWarning("数据包解析失败，已丢弃。");
			}
		}

		/// <summary>
		/// 解析消息头
		/// </summary>
		/// <returns></returns>
		private bool ProcessPackHeader()
		{
			var headerLength = NetworkModule.PACKET_HEADER_LENGTH;
			var buffer       = new byte[headerLength];
			_ = m_ReceiveState.Stream.Read(buffer, 0, headerLength);

			PacketHeader header;
			try
			{
				header = NetworkChannelHelper.ParseHeader(buffer);
			}
			catch (InvalidOperationException)
			{
				// 包头解析失败（包长非法/超上限）：恢复为“等待包头”的状态，避免流状态与网络数据错位。
				m_ReceiveState.PrepareForPacketHeader();
				return false;
			}

			m_currentPacketHeader = header;
			var bodyLength = (int)(header.PacketLength - NetworkModule.PACKET_HEADER_LENGTH);
			m_ReceiveState.ZipFlag      = header.ZipFlag;
			m_ReceiveState.Reset(bodyLength);
			m_ReceiveState.IsAwaitingBody = true;
			return true;
		}

		/// <summary>
		/// 解析消息体
		/// </summary>
		/// <param name="source">本次接收所属的连接</param>
		/// <returns>是否成功解析</returns>
		private bool ProcessPackBody(SystemNetSocket source)
		{
			var bodyLength = (int)m_ReceiveState.Stream.Length;
			var buffer     = new byte[bodyLength];
			_ = m_ReceiveState.Stream.Read(buffer, 0, bodyLength);

			if (m_ReceiveState.ZipFlag != 0)
			{
				// 解压
				buffer = Utility.Zip.Decompress(buffer);
			}

			var processSuccess = NetworkChannelHelper.DeserializePacketBody(buffer, m_currentPacketHeader.MessageId, out var msgObj);
			if (!processSuccess)
			{
				// 未注册 messageId：Warn 已由 NetworkChannelHelper 输出。这里只丢弃本包并复位状态机继续下一包，
				// 绝不能把 null 入队（主线程派发会对 null 取类型）。
				m_ReceiveState.PrepareForPacketHeader();
				return false;
			}

			msgObj.SetUniqueId(m_currentPacketHeader.UniqueId);

#if UNITY_EDITOR
			// 网络调试面板接收埋点：解码点成条——消息号取自本包解析结果（显式传递，非共享字段），
			// 此处 msgObj/消息号/未压缩包体一把抓全，Seq 反映到达序
			NetworkDebug.RecordReceived(msgObj, m_currentPacketHeader.MessageId, buffer);
#endif

#if ENABLE_NETWORK_RSP_LOG
			DebugReceiveLog(msgObj, m_currentPacketHeader.MessageId);
#endif

			EnqueueReceived(source, msgObj);
			m_ReceiveState.PrepareForPacketHeader();
			return true;
		}

		#endregion

		#region 发包

		/// <summary>
		/// 处理待发送消息：频道未激活时报错，序列化失败则抛出异常
		/// </summary>
		/// <param name="msgObj">待发送的消息对象</param>
		/// <returns>本次发送的消息 ID</returns>
		protected override int ProcessSendMessage(MessageObject msgObj)
		{
			if (IsOpen == false)
			{
				IsOpen = false;
				EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
				                      errorCode: ENetworkErrorCode.SocketError,
				                      socketError: SocketError.Disconnecting,
				                      errorMessage: "网络频道正在关闭。");
				return -1;
			}

			return base.ProcessSendMessage(msgObj);
		}


		/// <summary>
		/// 实际发送异步数据
		/// </summary>
		private void SendAsync()
		{
			try
			{
				// 每次都是从"进度指针"往后发，所以续发永远不会把已发的字节重发一遍
				m_systemNetSocket.BeginSend(m_SendState.CacheStream.GetBuffer(), (int)m_SendState.CacheStream.Position,
				                            (int)(m_SendState.CacheStream.Length - m_SendState.CacheStream.Position), SocketFlags.None, SendCallback, m_systemNetSocket);
			}
			catch (Exception exception)
			{
				IsOpen = false;
				if (m_NetworkChannelError == null) throw;
				var socketException = exception as SocketException;
				EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
				                      errorCode: ENetworkErrorCode.SendError,
				                      socketError: socketException?.SocketErrorCode ?? SocketError.Success,
				                      errorMessage: exception.ToString());
			}
		}

		/// <summary>
		/// 异步发送完成回调：未发完则续发，发完则重置发送状态
		/// </summary>
		/// <param name="asyncResult">异步操作结果</param>
		private void SendCallback(IAsyncResult asyncResult)
		{
			var systemNetSocket = (SystemNetSocket)asyncResult.AsyncState;
			lock (CloseLock)
			{
				if (!ReferenceEquals(systemNetSocket, m_Socket) || !systemNetSocket.IsConnected) return;
				CompleteSend(systemNetSocket, asyncResult);
			}
		}

		/// <summary>
		/// 更新当前连接的发送进度。
		/// </summary>
		/// <param name="systemNetSocket">发送数据的连接</param>
		/// <param name="asyncResult">异步发送结果</param>
		private void CompleteSend(SystemNetSocket systemNetSocket, IAsyncResult asyncResult)
		{
			// 这次发送实际发出字节数
			int bytesSent;
			try
			{
				bytesSent = systemNetSocket.EndSend(asyncResult, out _);
			}
			catch (Exception exception)
			{
				IsOpen = false;
				if (m_NetworkChannelError == null) return;
				var socketException = exception as SocketException;
				EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
				                      errorCode: ENetworkErrorCode.SendError,
				                      socketError: socketException?.SocketErrorCode ?? SocketError.Success,
				                      errorMessage: exception.ToString());
				return;
			}

			// 发送进度往前推
			m_SendState.CacheStream.Position += bytesSent;

			// 如果未发完则续发，否则重置发送状态
			if (m_SendState.CacheStream.Position < m_SendState.CacheStream.Length)
			{
				SendAsync();
				return;
			}

			m_SendState.Reset();
		}

		#endregion

		#region 连接

		/// <summary>
		/// 发起异步连接
		/// </summary>
		private void ConnectAsync()
		{
			try
			{
				m_IsConnecting = true;
				m_connectState = new ConnectState(m_systemNetSocket);
				((SystemNetSocket)m_Socket).BeginConnect(m_ConnectEndPoint.Address, m_ConnectEndPoint.Port, ConnectCallback, m_connectState);
			}
			catch (Exception exception)
			{
				if (m_NetworkChannelError == null) throw;
				var socketException = exception as SocketException;
				EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
				                      errorCode: ENetworkErrorCode.ConnectError,
				                      socketError: socketException?.SocketErrorCode ?? SocketError.Success,
				                      errorMessage: exception.ToString());
			}
		}

		/// <summary>
		/// 异步连接完成回调：连接成功后初始化频道并启动接收
		/// </summary>
		/// <param name="asyncResult">异步操作结果</param>
		private void ConnectCallback(IAsyncResult asyncResult)
		{
			var connectState    = (ConnectState)asyncResult.AsyncState;
			var systemNetSocket = (SystemNetSocket)connectState.Socket;
			try
			{
				systemNetSocket.EndConnect(asyncResult);
			}
			catch (ObjectDisposedException)
			{
				return;
			}
			catch (Exception exception)
			{
				lock (CloseLock)
				{
					if (!ReferenceEquals(systemNetSocket, m_Socket)) return;
					var socketException = exception as SocketException;
					EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
					                      errorCode: ENetworkErrorCode.ConnectError,
					                      socketError: socketException?.SocketErrorCode ?? SocketError.Success,
					                      errorMessage: exception.ToString());
				}

				CloseLost(systemNetSocket);
				return;
			}

			lock (m_SendPacketPool)
			{
				lock (CloseLock)
				{
					if (!ReferenceEquals(systemNetSocket, m_Socket)) return;
					m_IsConnecting = false;
					m_SendState.Reset();
					m_SendPacketPool.Clear();
					lock (m_HeartBeatLock) m_HeartBeatState.Reset(true);
					EnqueueLifecycleEvent(EChannelLifecycleEventType.Connected);
					IsOpen = true;
				}
			}

			ReceiveAsync(systemNetSocket);
		}

		#endregion
	}
}
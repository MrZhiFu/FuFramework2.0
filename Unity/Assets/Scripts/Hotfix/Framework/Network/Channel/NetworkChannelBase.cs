using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Threading;
using Hotfix.Framework.Core;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Network
{
	/// <summary>
	/// 网络频道基类。
	/// 核心分部：构造、帧调度（Update）、连接关闭（Close）、销毁（Dispose）与生命周期事件队列。
	/// 其余职责见 Send / Receive / HeartBeat / Connection / API 各分部文件。
	/// </summary>
	internal abstract partial class NetworkChannelBase : INetworkChannel, IDisposable
	{
		/// <summary>
		/// 网络Socket 对象
		/// </summary>
		protected INetworkSocket m_Socket;

		/// <summary>
		/// 是否已释放
		/// </summary>
		private bool m_disposed;

		/// <summary>
		/// 关闭流程的专用锁对象
		/// </summary>
		private readonly object m_closeLock = new();

		/// <summary>
		/// 子类在校验回调来源和更新共享状态期间持有的关闭锁。
		/// </summary>
		protected object CloseLock => m_closeLock;

		/// <summary>
		/// 当前连接的代次，异常断开后保留到下次建连或主动关闭。
		/// </summary>
		private int m_connectionVersion;

		/// <summary>
		/// 主动关闭后重复调用关闭不能让已排队的主动关闭事件失效。
		/// </summary>
		private bool m_closedActively;

		/// <summary>
		/// 当前连接是否有尚未派发完的终止通知。
		/// </summary>
		private bool m_terminalQueued;

		/// <summary>
		/// 先派发终止通知，再取消断线时摘出的请求，避免登录请求同步取消后丢失登录状态。
		/// </summary>
		private List<RpcMessageData> m_deferredPending;

		/// <summary>
		/// 用于判断延迟广播是否仍属于当前连接。
		/// </summary>
		internal int ConnectionVersion => Volatile.Read(ref m_connectionVersion);

		/// <summary>
		/// 当前关闭回调对应的原始代次，订阅者可能在回调中同步重连。
		/// </summary>
		internal int DispatchingCloseVersion { get; private set; }

		/// <summary>
		/// 会话闸门：频道当前是否开放（可收发消息）。
		/// 置位点：连接成功事件处置时 true；收发/序列化出错、Close 后 false。
		/// 与 <see cref="Connected"/> 的分工：Connected 是 Socket 物理连接状态；
		/// IsOpen 是上层判活的业务闸门——收发出错后、物理连接断开前，
		/// 存在「Connected 仍为 true 但 IsOpen 已为 false」的窗口，此窗口内拒绝再发消息。
		/// </summary>
		protected bool IsOpen { get; set; }

		/// <summary>
		/// 频道生命周期事件类型。
		/// MissHeartBeat 由主线程 Update 的心跳检查触发，无需封送。
		/// protected 而非 private：作为 protected 方法 EnqueueLifecycleEvent 的参数类型，
		/// private 会报 CS0051，且子类触发点需要引用本类型。
		/// </summary>
		protected enum EChannelLifecycleEventType
		{
			/// <summary>
			/// 连接成功事件
			/// </summary>
			Connected,

			/// <summary>
			/// 连接关闭事件
			/// </summary>
			Closed,

			/// <summary>
			/// 网络错误事件
			/// </summary>
			Error,

			/// <summary>
			/// 断线前已收到的会话终止通知。
			/// </summary>
			TerminalNotify
		}

		/// <summary>
		/// 待主线程派发的生命周期事件记录。
		/// 生命周期事件频率极低（每连接至多 Connected/Closed 各一次、Error 罕见），直接 new，不入池。
		/// </summary>
		private sealed class LifecycleEvent
		{
			/// <summary>
			/// 生命周期事件类型
			/// </summary>
			public EChannelLifecycleEventType m_Type;

			/// <summary>
			/// 网络错误码
			/// </summary>
			public ENetworkErrorCode m_ErrorCode;

			/// <summary>
			/// 套接字错误码
			/// </summary>
			public SocketError m_SocketError;

			/// <summary>
			/// 错误消息
			/// </summary>
			public string m_ErrorMessage;

			/// <summary>
			/// 关闭原因（仅 Closed 事件有意义；Active=主动，Lost=异常断线）
			/// </summary>
			public ENetworkCloseReason m_CloseReason;

			/// <summary>
			/// 终止当前会话的通知。
			/// </summary>
			public MessageObject m_Notification;

			/// <summary>
			/// 事件入队时的连接代次。
			/// </summary>
			public int m_Generation;
		}

		/// <summary>
		/// 生命周期事件队列：Socket 回调线程入队，主线程 Update 排水后触发。
		/// 互斥复用 m_handleMsgLock（与数据包接收队列同族：接收线程生产、主线程消费）。
		/// 排水位置在 Update 活跃检查之前——关闭后仍可处理本次连接的终止通知及关闭事件。
		/// 频道销毁后 Update 不再被调，未派发事件随本对象一并回收（丢弃，无泄漏）。
		/// </summary>
		private readonly Queue<LifecycleEvent> m_lifecycleEventQueue = new();

		/// <summary>
		/// 连接成功回调（参数：频道、用户自定义数据）
		/// </summary>
		public Action<NetworkChannelBase> m_NetworkChannelConnected;

		/// <summary>
		/// 连接关闭回调（参数：频道、关闭原因）
		/// </summary>
		public Action<NetworkChannelBase, ENetworkCloseReason> m_NetworkChannelClosed;

		/// <summary>
		/// 心跳丢失回调（参数：频道、连续丢失次数）
		/// </summary>
		public Action<NetworkChannelBase, int> m_NetworkChannelMissHeartBeat;

		/// <summary>
		/// 网络错误回调（参数：频道、错误码、套接字错误码、错误消息）
		/// </summary>
		public Action<NetworkChannelBase, ENetworkErrorCode, SocketError, string> m_NetworkChannelError;

		/// <summary>
		/// 获取网络频道所使用的 Socket。
		/// </summary>
		public INetworkSocket Socket => m_Socket;

		/// <summary>
		/// 获取是否已连接。
		/// </summary>
		public bool Connected => m_Socket is { IsConnected: true };

		/// <summary>
		/// 初始化网络频道基类的新实例。
		/// </summary>
		protected NetworkChannelBase()
		{
			m_SendPacketPool              = new FuLinkedList<MessageObject>();
			m_Socket                      = null;
			m_SendState                   = new SendState();
			m_ReceiveState                = new ReceiveState();
			m_HeartBeatState              = new HeartBeatState();
			m_rpcState                    = new RpcState();
			IsOpen                        = false;
			m_IsConnecting                = false;
			m_disposed                    = false;
			m_NetworkChannelConnected     = null;
			m_NetworkChannelClosed        = null;
			m_NetworkChannelMissHeartBeat = null;
			m_NetworkChannelError         = null;

			NetworkChannelHelper.RunExternalPacketHandlers(this); // 外部装配委托（含生成物注册的游戏心跳）
		}

		/// <summary>
		/// 网络频道轮询。
		/// </summary>
		/// <param name="deltaTime">帧间隔时间。</param>
		public virtual void Update(float deltaTime)
		{
			// 先排水生命周期事件，再做活跃检查：频道 Close 后 IsOpen=false，若排水在检查之后，已入队的 Closed 事件将永远滞留队列（Update 不再被有效执行）。
			DrainLifecycleEvents();

			if (m_Socket == null || !IsOpen) return;

			// 处理发送
			ProcessSend();
			
			if (m_Socket == null || !IsOpen) return;

			// 处理心跳
			ProcessHeartBeat();
			
			// 处理接收
			ProcessReceived();
			
			// 同帧回包优先，剩余请求再检查超时。
			m_rpcState.Update();

			// RPC 超时联动探活：
			// 超时可能意味着链路异常——立即拉满心跳流逝，下一帧 ProcessHeartBeat 补发心跳体检，不等下一个心跳周期。
			if (m_rpcState.ConsumeTimeoutFlag())
			{
				lock (m_HeartBeatLock) m_HeartBeatState.HeartBeatElapseSeconds = NetworkModule.HEART_BEAT_INTERVAL;
			}
		}

		/// <summary>
		/// 关闭连接并释放所有相关资源。
		/// 语义：断开连接（可重连）——重连时将重建 Socket；彻底销毁频道请调 Dispose。
		/// </summary>
		/// <param name="reason">关闭原因（Active=主动：登出/销毁；Lost=异常断线：心跳判死、收发异常、对端断开）</param>
		public virtual void Close(ENetworkCloseReason reason = ENetworkCloseReason.Active) => CloseConnection(reason, null);

		/// <summary>
		/// 只有触发回调的连接仍是当前连接时，才处理断线。
		/// </summary>
		/// <param name="source">断开的连接</param>
		protected void CloseLost(INetworkSocket source)
		{
			if (source != null) CloseConnection(ENetworkCloseReason.Lost, source);
		}

		/// <summary>
		/// 锁内摘取本轮连接的令牌源，锁外再取消。
		/// </summary>
		/// <returns>待取消的令牌源</returns>
		protected virtual CancellationTokenSource DetachConnectionToken() => Interlocked.Exchange(ref m_resolveHostCts, null);

		/// <summary>
		/// 校验连接归属后关闭。返回取消回调执行前的代次，防止覆盖回调中建立的连接。
		/// </summary>
		/// <param name="reason">关闭原因</param>
		/// <param name="source">回调所属的连接，主动调用时为空</param>
		/// <param name="beforeConnect">建连前只清理旧连接或尚待取消的请求</param>
		/// <returns>关闭时的连接代次</returns>
		private int CloseConnection(ENetworkCloseReason reason, INetworkSocket source, bool beforeConnect = false)
		{
			int generation;
			CancellationTokenSource tokenSource;
			INetworkSocket socket;
			List<RpcMessageData> pending;
			List<RpcMessageData> deferred = null;

			// 与 RPC 受理保持相同锁序，旧队列和在途请求必须在重新开放前一起摘出。
			lock (m_SendPacketPool)
			{
				lock (m_closeLock)
				{
					if (source != null && !ReferenceEquals(source, m_Socket)) return m_connectionVersion;
					if (beforeConnect && m_Socket == null && m_deferredPending == null) return m_connectionVersion;
					if (reason == ENetworkCloseReason.Active && !m_closedActively)
					{
						m_connectionVersion++;
						m_closedActively  = true;
						m_terminalQueued  = false;
						deferred          = m_deferredPending;
						m_deferredPending = null;
					}

					generation     = m_connectionVersion;
					tokenSource    = DetachConnectionToken();
					m_IsConnecting = false;
					socket         = m_Socket;
					m_Socket       = null;
					IsOpen         = false;
					pending        = m_rpcState.DetachPending();
					if (reason == ENetworkCloseReason.Lost && m_terminalQueued && m_deferredPending == null)
					{
						m_deferredPending = pending;
						pending           = null;
					}

					m_SendPacketPool.Clear();

					lock (m_HeartBeatLock) m_HeartBeatState.Reset(true);
					lock (m_handleMsgLock) m_waitingHandleMsgLkList.Clear();
					if (socket != null) EnqueueLifecycleEvent(EChannelLifecycleEventType.Closed, closeReason: reason, generation: generation);
				}
			}

			try
			{
				socket?.Dispose();
			}
			catch
			{
				// 底层关闭失败也必须终结已摘出的等待。
			}

			try
			{
				if (deferred != null) RpcState.CancelPending(deferred);
				if (pending != null) RpcState.CancelPending(pending);
			}
			finally
			{
				using (tokenSource) tokenSource?.Cancel();
			}

			return generation;
		}

		/// <summary>
		/// 销毁网络频道（终态：断开连接 + 释放全部状态与辅助器，频道不可复用）。
		/// 仅断开连接请调 Close（可重连：重连时将重建 Socket）。
		/// </summary>
		public void Dispose()
		{
			lock (m_closeLock)
			{
				if (m_disposed) return;
				m_disposed = true;
			}

			Close(ENetworkCloseReason.Active);
			m_SendState.Dispose();
			m_ReceiveState.Dispose();
		}

		/// <summary>
		/// 连接前的准备：设置 Socket 收发缓冲区大小。
		/// </summary>
		protected void PrepareForConnecting()
		{
			m_Socket.ReceiveBufferSize = NetworkModule.SOCKET_BUFFER_SIZE;
			m_Socket.SendBufferSize    = NetworkModule.SOCKET_BUFFER_SIZE;
		}

		/// <summary>
		/// 将生命周期事件入队，由主线程 Update 排水时触发（封送，替代跨线程直接 Invoke）。
		/// </summary>
		/// <param name="type">事件类型</param>
		/// <param name="errorCode">网络错误码</param>
		/// <param name="socketError">套接字错误码</param>
		/// <param name="errorMessage">错误信息</param>
		/// <param name="closeReason">关闭原因</param>
		/// <param name="notification">会话终止通知</param>
		/// <param name="generation">事件所属代次，未指定时取当前连接代次</param>
		protected void EnqueueLifecycleEvent(EChannelLifecycleEventType type,
		                                     ENetworkErrorCode errorCode = ENetworkErrorCode.SocketError,
		                                     SocketError socketError = SocketError.Success,
		                                     string errorMessage = null,
		                                     ENetworkCloseReason closeReason = ENetworkCloseReason.Active,
		                                     MessageObject notification = null,
		                                     int? generation = null)
		{
			var lifecycleEvent = new LifecycleEvent
			{
				m_Type         = type,
				m_ErrorCode    = errorCode,
				m_SocketError  = socketError,
				m_ErrorMessage = errorMessage,
				m_CloseReason  = closeReason,
				m_Notification = notification,
				m_Generation   = generation ?? ConnectionVersion,
			};

			lock (m_handleMsgLock)
			{
				m_lifecycleEventQueue.Enqueue(lifecycleEvent);
			}
		}

		/// <summary>
		/// 排水生命周期事件队列：锁内逐条出队、锁外触发（写法同 ProcessReceived 的出队-派发分离，
		/// handler 内同步 Close 频道只会继续入队，不会破坏本循环）。
		/// </summary>
		private void DrainLifecycleEvents()
		{
			while (true)
			{
				LifecycleEvent lifecycleEvent;
				lock (m_handleMsgLock)
				{
					if (m_lifecycleEventQueue.Count == 0) break;
					lifecycleEvent = m_lifecycleEventQueue.Dequeue();
				}

				if (lifecycleEvent.m_Generation != ConnectionVersion) continue;

				switch (lifecycleEvent.m_Type)
				{
					case EChannelLifecycleEventType.Connected:
						m_NetworkChannelConnected?.Invoke(this);
						break;
					case EChannelLifecycleEventType.Closed:
						var previous = DispatchingCloseVersion;
						try
						{
							DispatchingCloseVersion = lifecycleEvent.m_Generation;
							m_NetworkChannelClosed?.Invoke(this, lifecycleEvent.m_CloseReason);
						}
						finally
						{
							DispatchingCloseVersion = previous;
						}
						break;
					case EChannelLifecycleEventType.TerminalNotify:
						try
						{
							NotifyMessageHandlerRegistry.DispatchTerminal(lifecycleEvent.m_Notification);
						}
						finally
						{
							CompleteTerminalNotify(lifecycleEvent.m_Generation);
						}
						break;
					case EChannelLifecycleEventType.Error:
						m_NetworkChannelError?.Invoke(this, lifecycleEvent.m_ErrorCode, lifecycleEvent.m_SocketError, lifecycleEvent.m_ErrorMessage);
						break;
				}
			}
		}

		/// <summary>
		/// 通知处理可能已销毁或重连频道，只取回本次连接尚未取消的请求。
		/// </summary>
		/// <param name="generation">终止通知所属的连接代次</param>
		private void CompleteTerminalNotify(int generation)
		{
			List<RpcMessageData> deferred;
			lock (m_closeLock)
			{
				if (generation != m_connectionVersion) return;
				m_terminalQueued  = false;
				deferred          = m_deferredPending;
				m_deferredPending = null;
			}

			if (deferred != null) RpcState.CancelPending(deferred);
		}
	}
}

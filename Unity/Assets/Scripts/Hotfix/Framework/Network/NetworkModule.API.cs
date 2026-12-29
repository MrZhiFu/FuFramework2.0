using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Network
{
	/// <summary>
	/// 网络管理模块的公共 API。
	/// 功能：
	///     1. 单频道模型：模块直接持有唯一网络频道，按平台和目标协议选择 TCP 或 WebSocket。
	///     2. 业务侧通过 CallAsync/Send 门面收发消息，不感知频道对象与频道名。
	/// </summary>
	public sealed partial class NetworkModule : ModuleBase
	{
		/// <summary>
		/// 当前网络频道。未创建时为 null。
		/// 业务侧优先使用 CallAsync/Send 门面，仅在需要频道级配置（如 SetIgnoreLogNetworkIds）时直接触碰频道对象。
		/// </summary>
		public INetworkChannel Channel => m_networkChannel;

		#region 频道生命周期

		/// <summary>
		/// 创建网络频道（模块内唯一，重复创建抛异常）。
		/// 传输实现由编译宏决定：WebGL + WebSocket 宏（或 FORCE_ENABLE_WEB_SOCKET）→ WebSocket，否则 TCP。
		/// 频道辅助器（信封读写）由频道构造内化创建，调用方无需也不应传入。
		/// </summary>
		/// <returns>要创建的网络频道。</returns>
		public INetworkChannel CreateChannel() => CreateChannel(null);

		/// <summary>
		/// 浏览器只能使用 WebSocket，原生端也允许安全网关下发显式 WSS 地址。
		/// </summary>
		/// <param name="address">异步拨号地址，空时使用平台默认频道。</param>
		/// <returns>新建频道。</returns>
		private NetworkChannelBase CreateChannel(Uri address)
		{
			if (m_networkChannel != null)
			{
				throw new InvalidOperationException("[NetworkModule]网络频道已存在，请先 DestroyChannel。");
			}

#if UNITY_WEBGL || FORCE_ENABLE_WEB_SOCKET
			NetworkChannelBase networkChannel = new WebSocketNetworkChannel();
#else
			NetworkChannelBase networkChannel = address?.Scheme is "ws" or "wss"
				? new WebSocketNetworkChannel()
				: new SystemTcpNetworkChannel();
#endif
			networkChannel.m_NetworkChannelConnected     += OnNetworkChannelConnected;
			networkChannel.m_NetworkChannelClosed        += OnNetworkChannelClosed;
			networkChannel.m_NetworkChannelMissHeartBeat += OnNetworkChannelMissHeartBeat;
			networkChannel.m_NetworkChannelError         += OnNetworkChannelError;
			m_networkChannel                             =  networkChannel;
			return networkChannel;
		}

		/// <summary>
		/// 销毁网络频道（Dispose 终态）。
		/// 内部先置空引用再 Dispose：Dispose 触发的 Closed 事件回调里若再 CreateChannel，模块状态依然一致（消除重入竞态）。
		/// </summary>
		/// <returns>是否销毁成功（无频道时返回 false）。</returns>
		public void DestroyChannel()
		{
			if (m_networkChannel == null) return;

			var networkChannel = m_networkChannel;
			m_networkChannel                             =  null;
			networkChannel.m_NetworkChannelConnected     -= OnNetworkChannelConnected;
			networkChannel.m_NetworkChannelClosed        -= OnNetworkChannelClosed;
			networkChannel.m_NetworkChannelMissHeartBeat -= OnNetworkChannelMissHeartBeat;
			networkChannel.m_NetworkChannelError         -= OnNetworkChannelError;
			networkChannel.Dispose();
		}

		/// <summary>
		/// 获取当前频道；未创建时抛出明确异常（区别于空引用异常）。
		/// </summary>
		private NetworkChannelBase GetChannel()
		{
			if (m_networkChannel == null)
			{
				throw new InvalidOperationException("[NetworkModule]网络频道未创建，请先创建网络频道。");
			}

			return m_networkChannel;
		}

		/// <summary>
		/// 连接服务器（转发当前频道 Connect；频道须已创建）。
		/// </summary>
		/// <param name="address">服务器地址。</param>
		public void Connect(Uri address) => GetChannel().Connect(address);

		/// <summary>
		/// 关闭连接（可重连，转发当前频道 Close）。频道未创建时静默。
		/// </summary>
		/// <param name="reason">关闭原因（默认主动关闭；异常断线由框架内部标注，业务侧一般无需传）</param>
		public void Close(ENetworkCloseReason reason = ENetworkCloseReason.Active) => m_networkChannel?.Close(reason);

		/// <summary>
		/// 创建频道并发起连接，等待拨号结果（替代"Connect 发完即忘 + 业务手写事件桥"）。
		/// 拨通返回已连接频道；超时抛 <see cref="TimeoutException"/>；拨号失败经网络错误事件抛 <see cref="InvalidOperationException"/>。
		/// 已有频道时与 <see cref="CreateChannel"/> 一致抛出「频道已存在」异常（重连场景由 ReconnectAsync 先销毁）。
		/// 契约：失败/超时/取消时解绑事件订阅，只销毁仍属于本次拨号的频道。
		/// 外部已替换频道或重新拨号时，新连接由新调用方管理。
		/// 铁律 5：cancellationToken 必传；取消时抛 <see cref="OperationCanceledException"/> 并清理事件订阅。
		/// </summary>
		/// <param name="address">服务器地址</param>
		/// <param name="cancellationToken">取消令牌</param>
		/// <returns>已连接的网络频道</returns>
		public async UniTask<INetworkChannel> ConnectAsync(Uri address, CancellationToken cancellationToken)
		{
			address.NotNull(nameof(address));
			cancellationToken.ThrowIfCancellationRequested();

			var channel           = CreateChannel(address);
			var connectionVersion = channel.ConnectionVersion;
			var tcs               = new UniTaskCompletionSource<bool>();
			var timeoutSource     = new CancellationTokenSource();
			timeoutSource.CancelAfter(NetworkModule.CONNECT_TIMEOUT_MILLISECONDS);

			bool IsCurrentDial() => ReferenceEquals(Channel, channel) && channel.ConnectionVersion == connectionVersion;

			void OnConnected(GameEventArgs e)
			{
				if (e is not NetworkConnectedEventArgs ne || ne.NetworkChannel != channel) return;
				tcs.TrySetResult(true);
			}

			void OnError(GameEventArgs e)
			{
				if (e is not NetworkErrorEventArgs ne || ne.NetworkChannel != channel) return;
				tcs.TrySetException(new InvalidOperationException($"网络连接失败。错误码：{ne.ErrorCode}，消息：'{ne.ErrorMessage}'。"));
			}

			void OnClosed(GameEventArgs e)
			{
				if (e is not NetworkClosedEventArgs ne || ne.NetworkChannel != channel) return;

				// 被替换的拨号应及时结束，当前拨号则忽略旧连接迟到的关闭事件。
				if (ne.IsCurrentConnection) tcs.TrySetException(new InvalidOperationException("连接已关闭。"));
				else if (!IsCurrentDial()) tcs.TrySetCanceled();
			}

			ModuleManager.GetModule<EventModule>().Subscribe<NetworkConnectedEventArgs>(OnConnected);
			ModuleManager.GetModule<EventModule>().Subscribe<NetworkErrorEventArgs>(OnError);
			ModuleManager.GetModule<EventModule>().Subscribe<NetworkClosedEventArgs>(OnClosed);
			Exception capturedException = null;
			try
			{
				// 超时：timeoutSource 取消 → Register 回调把等待变为 TimeoutException
				await using var timeoutRegistration = timeoutSource.Token.Register(() => tcs.TrySetException(new TimeoutException($"连接超时（{NetworkModule.CONNECT_TIMEOUT_MILLISECONDS}ms）。")));
				try
				{
					channel.Connect(address);
				}
				finally
				{
					// 频道在拨号开始时换代，即使同步抛错也要按新代次清理。
					connectionVersion = channel.ConnectionVersion;
				}

				await tcs.Task.AttachExternalCancellation(cancellationToken);
			}
			catch (Exception e)
			{
				capturedException = e;
			}

			// 超时/取消的 await 恢复可能在线程池线程（CancelAfter 的 Timer 回调驱动）——切回主线程再退订（EventModule 仅主线程可访问）
			await UniTask.SwitchToMainThread();
			timeoutSource.Dispose();
			ModuleManager.GetModule<EventModule>().Unsubscribe<NetworkConnectedEventArgs>(OnConnected);
			ModuleManager.GetModule<EventModule>().Unsubscribe<NetworkErrorEventArgs>(OnError);
			ModuleManager.GetModule<EventModule>().Unsubscribe<NetworkClosedEventArgs>(OnClosed);
			if (capturedException != null)
			{
				if (IsCurrentDial()) DestroyChannel();
				throw capturedException;
			}

			if (!IsCurrentDial()) throw new OperationCanceledException();
			return channel;
		}

		#endregion

		#region 消息发送

		/// <summary>
		/// 向服务器发起 RPC 调用：发送请求并挂起等待响应（转发当前频道 CallAsync；
		/// Req→Resp 编译期配对与响应类型推断同频道接口，业务侧无需感知频道）。
		/// 铁律 5：cancellationToken 必传；取消时从在途表清理本请求并以 <see cref="OperationCanceledException"/> 结束等待。
		/// </summary>
		/// <typeparam name="TResponse">响应消息类型，从请求实现的 IRequestMessage&lt;TResponse&gt; 自动推断。</typeparam>
		/// <param name="msgObj">请求消息对象。</param>
		/// <param name="cancellationToken">取消令牌（调用方生命周期持有者传入）。</param>
		/// <returns>服务器响应消息；响应类型与 TResponse 不符时抛出异常。</returns>
		public UniTask<TResponse> CallAsync<TResponse>(IRequestMessage<TResponse> msgObj, CancellationToken cancellationToken) where TResponse : MessageObject, IResponseMessage
			=> GetChannel().CallAsync(msgObj, cancellationToken);

		/// <summary>
		/// 向服务器单向发送消息（发完即忘，转发当前频道 Send）。
		/// </summary>
		/// <typeparam name="T">消息包类型。</typeparam>
		/// <param name="msgObj">要发送的消息包。</param>
		public void Send<T>(T msgObj) where T : MessageObject => GetChannel().Send(msgObj);

		/// <summary>
		/// 挂起普通推送派发：终止通知仍立即派发，其他推送进入缓冲队列（保持到达顺序，上限 1024 条，超出丢弃最旧并警告）。
		/// 用于「连接已建立但业务基线未就绪」的窗口期——推送多为增量更新，
		/// 在登录/重连流程拉取全量数据前挂起，拉取完成后调 <see cref="ResumeNotifyDispatch"/> 按序回放。
		/// 幂等：已挂起时重复调用无副作用。
		/// </summary>
		public void SuspendNotifyDispatch() => NotifyMessageHandlerRegistry.SuspendDispatch();

		/// <summary>
		/// 恢复推送派发并按到达顺序回放缓冲队列。
		/// 幂等：未挂起时调用无副作用。回放过程中可再次挂起（此时剩余消息留在队列）。
		/// </summary>
		public void ResumeNotifyDispatch() => NotifyMessageHandlerRegistry.ResumeDispatch();

		/// <summary>
		/// 清空推送缓冲队列（不派发）。用于登出/切换账号时丢弃旧会话的推送，防止串号。
		/// </summary>
		public void ClearNotifyBuffer() => NotifyMessageHandlerRegistry.ClearBuffer();

		#endregion
	}
}
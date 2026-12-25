using System.Net.Sockets;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Network
{
	/// <summary>
	/// 网络管理模块：持有唯一网络频道（单连接模型，传输由编译宏决定 TCP/WS），
	/// 驱动频道轮询并将频道生命周期转发为网络事件广播。
	/// </summary>
	public sealed partial class NetworkModule : ModuleBase
	{

		/// <summary>
		/// 当前网络频道
		/// </summary>
		private NetworkChannelBase m_networkChannel;

		/// <summary>
		/// 事件组件。
		/// </summary>
		private EventModule m_eventModule;

		/// <summary>
		/// 协议注册表提供者（Game 层生成实现，经 SetRegistryProvider 注入；null = 尚未注入）。
		/// </summary>
		private IMessageRegistryProvider m_registryProvider;

		/// <summary>
		/// 初始化。
		/// </summary>
		protected internal override void OnInit()
		{
			m_eventModule = ModuleManager.GetModule<EventModule>();
			if (m_eventModule == null)
			{
				FuLogger.LogFatal("事件模块不存在!");
			}

			// 先 Reset 保证「注册失败后重试」不残留半成品；注册数据由 Game 层在模块注册后经 SetRegistryProvider 写入
			MessageIdRegistry.Reset();
			NotifyMessageHandlerRegistry.Reset();

#if UNITY_EDITOR
			m_debugResendIssuer ??= new CancellationTokenIssuer();
#endif
		}

		/// <summary>
		/// 注入协议注册表提供者并写入全部注册数据（HotfixLauncher 在模块注册后调用）。
		/// </summary>
		/// <param name="provider">Game 层生成的注册表提供者。</param>
		public void SetRegistryProvider(IMessageRegistryProvider provider)
		{
			m_registryProvider = provider;
			MessageIdRegistry.Reset();
			NotifyMessageHandlerRegistry.Reset();
			m_registryProvider?.RegisterAll();
		}

		/// <summary>
		/// 帧更新。
		/// </summary>
		/// <param name="deltaTime">帧间隔时间。</param>
		/// <param name="unscaledDeltaTime">无缩放的帧间隔时间。</param>
		protected internal override void OnUpdate(float deltaTime, float unscaledDeltaTime)
		{
			m_networkChannel?.Update(deltaTime);
		}

		/// <summary>
		/// 释放。
		/// </summary>
		protected internal override void OnDispose()
		{
#if UNITY_EDITOR
			// 销毁频道时取消等待可能同步触发重新初始化，只释放本轮签发器。
			var issuer          = m_debugResendIssuer;
			m_debugResendIssuer = null;
			m_registryProvider  = null;

			try
			{
				DestroyChannel();
			}
			finally
			{
				issuer?.Dispose();
			}
#else
			DestroyChannel();
			m_registryProvider = null;
#endif
		}

		/// <summary>
		/// 频道连接成功回调，广播连接成功事件
		/// </summary>
		/// <param name="networkChannel">网络频道</param>
		private void OnNetworkChannelConnected(NetworkChannelBase networkChannel)
		{
			FuLogger.LogInfo("网络连接成功");
			var networkConnectedEventArgs = NetworkConnectedEventArgs.Create(networkChannel);
			m_eventModule.Broadcast(networkConnectedEventArgs);
		}

		/// <summary>
		/// 频道关闭回调，广播连接关闭事件
		/// </summary>
		/// <param name="networkChannel">网络频道</param>
		/// <param name="closeReason">关闭原因</param>
		private void OnNetworkChannelClosed(NetworkChannelBase networkChannel, ENetworkCloseReason closeReason)
		{
			FuLogger.LogInfo($"网络连接关闭（{closeReason}）");
			var networkClosedEventArgs = NetworkClosedEventArgs.Create(networkChannel, closeReason, networkChannel.DispatchingCloseVersion);
			m_eventModule.Broadcast(networkClosedEventArgs);
		}

		/// <summary>
		/// 频道心跳丢失回调，广播心跳丢失事件
		/// </summary>
		/// <param name="networkChannel">网络频道</param>
		/// <param name="missHeartBeatCount">连续丢失次数</param>
		private void OnNetworkChannelMissHeartBeat(NetworkChannelBase networkChannel, int missHeartBeatCount)
		{
			FuLogger.LogWarning($"网络心跳连续丢失 {missHeartBeatCount} 次");
			var networkMissHeartBeatEventArgs = NetworkMissHeartBeatEventArgs.Create(networkChannel, missHeartBeatCount);
			m_eventModule.Broadcast(networkMissHeartBeatEventArgs);
		}

		/// <summary>
		/// 频道错误回调，广播网络错误事件
		/// </summary>
		/// <param name="networkChannel">网络频道</param>
		/// <param name="errorCode">网络错误码</param>
		/// <param name="socketErrorCode">套接字错误码</param>
		/// <param name="errorMessage">错误消息</param>
		private void OnNetworkChannelError(NetworkChannelBase networkChannel, ENetworkErrorCode errorCode, SocketError socketErrorCode,
		                                   string errorMessage)
		{
			FuLogger.LogError($"网络错误，错误码：'{errorCode}'，错误消息：'{errorMessage}'");
			networkChannel.Close(ENetworkCloseReason.Lost); // 错误兜底断线：Lost 驱动自动重连（原 helper 订阅行为归位）
			var networkErrorEventArgs = NetworkErrorEventArgs.Create(networkChannel, errorCode, socketErrorCode, errorMessage);
			m_eventModule.Broadcast(networkErrorEventArgs);
		}
	}
}

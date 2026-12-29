using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using AOT.Framework.Core.Log;
using AOT.Framework.ModuleSetting.Runtime;
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;
using Hotfix.Framework.Guide;
using Hotfix.Framework.Network;
using Hotfix.Framework.UI;
using Hotfix.Game.UI;
using Hotfix.Game.Proto;
using Hotfix.Game.Manager_ToDelete;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Network
{
	/// <summary>
	/// 登录中或已登录的玩家收到顶号通知时直接登出，只有当前连接的异常断线才启动自动重连。
	/// </summary>
	public class ReconnectManager : Singleton<ReconnectManager>
	{
		/// <summary>
		/// 是否正处于重连事务中（重入防护：重连过程中再次断线不再开新事务）
		/// </summary>
		private bool m_isReconnecting;

		/// <summary>
		/// 重连事务令牌签发器（Task 7 的 StartReconnectFlowAsync 使用其 Token；CancelReconnect 供登出/取消按钮调用）
		/// </summary>
		private readonly CancellationTokenIssuer m_reconnectIssuer = new();

		/// <summary>
		/// 是否已初始化（Initialize 幂等标记，防重复订阅）
		/// </summary>
		private bool m_initialized;

		/// <summary>
		/// 初始化：订阅网络关闭事件（登出/销毁之外的异常断线由此进入重连分流）。
		/// 由 HotfixLauncher 在进入游戏时调用；幂等——重复初始化先退订旧订阅再重新订阅（任何时刻仅一份监听，防双重回调）。
		/// 热重启后 EventModule 已清空订阅但本单例 m_initialized 仍为 true，故不能永久短路；同时复位上一生命周期的残留状态，
		/// 保证重启后断线仍能重新进入重连流程。
		/// </summary>
		public void Initialize()
		{
			if (m_initialized)
			{
				// 解除旧订阅（未订阅项为安全空操作），随后重新订阅，避免重启后断线事件失效或重复触发
				ModuleManager.GetModule<EventModule>().Unsubscribe<NetworkClosedEventArgs>(OnNetworkClosed);
			}

			NotifyMessageHandlerRegistry.SetTerminalFilter(IsTerminalNotice);
			ModuleManager.GetModule<EventModule>().Subscribe<NetworkClosedEventArgs>(OnNetworkClosed);
			m_initialized    = true;
			m_isReconnecting = false;

			FuLogger.LogInfo(nameof(ReconnectManager) + " 已初始化。");
		}

		/// <summary>
		/// 取消进行中的重连事务（登出流程 / 转圈框取消按钮调用）
		/// </summary>
		public void CancelReconnect() => m_reconnectIssuer.Cancel();

		/// <summary>
		/// 收包时只检查协议类型，玩家状态留到主线程派发时判断。
		/// </summary>
		/// <param name="msg">已解析的消息。</param>
		/// <returns>服务端要求返回登录页时返回 true。</returns>
		private static bool IsTerminalNotice(MessageObject msg) => msg is NotifyServerFullyLoaded or NotifyPrompt { Type: 5 };

		#region 事件处理

		/// <summary>
		/// 登出后仍可能收到旧会话的提示或断线事件。
		/// </summary>
		/// <returns>当前玩家已有有效角色时返回 true。</returns>
		private static bool HasActivePlayer()
		{
			var playerInfo = PlayerManager.Instance?.PlayerInfo;
			return playerInfo != null && playerInfo.Id > 0;
		}

		/// <summary>
		/// 顶号后直接登出，登录页打开后再显示原因，不等待服务器断开连接。
		/// </summary>
		/// <param name="msg">服务器下发的提示。</param>
		[NotifyMessageHandler(typeof(NotifyPrompt), nameof(OnNotifyPrompt))]
		internal void OnNotifyPrompt(NotifyPrompt msg)
		{
			if (!IsTerminalNotice(msg)) return;
			if (!HasActivePlayer() && !GameSessionFlow.IsEntering) return;

			var content = string.IsNullOrEmpty(msg.Content) ? "您的账号已在其他设备登录。" : msg.Content;
			GameSessionFlow.LogoutFlowAsync(content).Forget();
		}

		/// <summary>
		/// 满员通知可能早于登录请求到达，立即结束连接并在登录页告知玩家。
		/// </summary>
		/// <param name="msg">服务端拒绝新连接时发出的空通知。</param>
		[NotifyMessageHandler(typeof(NotifyServerFullyLoaded), nameof(OnNotifyServerFullyLoaded))]
		internal void OnNotifyServerFullyLoaded(NotifyServerFullyLoaded msg)
		{
			GameSessionFlow.LogoutFlowAsync("服务器人数已满，请稍后重试。").Forget();
		}

		/// <summary>
		/// 心跳校时：NotifyHeartBeat 携带服务器时间戳。
		/// SyncServerTime 内部有 2s 死区（偏差变化小于阈值不校准，防网络往返抖动导致倒计时跳变）。
		/// </summary>
		[NotifyMessageHandler(typeof(NotifyHeartBeat), nameof(OnNotifyHeartBeat))]
		internal void OnNotifyHeartBeat(NotifyHeartBeat msg)
		{
			if (msg.Timestamp > 0) Utility.Time.SyncServerTime(msg.Timestamp);
		}

		/// <summary>
		/// 只处理当前频道本次连接的异常断线，忽略延迟送达的旧事件。
		/// </summary>
		/// <param name="e">网络连接关闭事件。</param>
		private void OnNetworkClosed(GameEventArgs e)
		{
			if (e is not NetworkClosedEventArgs ne || ne.CloseReason != ENetworkCloseReason.Lost) return;
			if (!ne.IsCurrentConnection || !ReferenceEquals(ne.NetworkChannel, ModuleManager.GetModule<NetworkModule>().Channel)) return;
			if (!HasActivePlayer()) return;
			if (m_isReconnecting) return; // 重入防护：已有重连事务在跑

			StartReconnectFlowAsync().Forget();
		}

		#endregion

		/// <summary>
		/// 断线后静默重登。凭证失效或玩家取消时返回登录，其余失败允许重试。
		/// </summary>
		/// <returns>重连、登录和界面恢复任务。</returns>
		private async UniTask StartReconnectFlowAsync()
		{
			m_isReconnecting = true;
			m_reconnectIssuer.Recreate(); // 每轮新 Token：CancelReconnect 只取消本轮
			try
			{
				var playerId = PlayerManager.Instance.PlayerInfo.Id; // 断线未登出，PlayerInfo 仍在

				await ModuleManager.GetModule<UIModule>().OpenAsync<WinReconnecting>(); // 转圈框在所有出口经 CloseAll 关闭，无需持有引用

				try
				{
					await ReconnectPlayerAsync(playerId, m_reconnectIssuer.Token);
					await RestoreMainWindowAsync(GameSessionFlow.TransactionToken);
				}
				catch (UnauthorizedAccessException)
				{
					await GameSessionFlow.LogoutFlowAsync("登录凭证已失效，请重新登录。");
				}
				catch (OperationCanceledException)
				{
					// 玩家取消（转圈框取消按钮）/ 登出竞态：回登录界面
					await GameSessionFlow.LogoutFlowAsync();
				}
				catch (Exception)
				{
					// 重连失败（退避耗尽或重登失败）：交玩家手选
					ModuleManager.GetModule<UIModule>().CloseAll();
					var dialogData = new WinDialogMessageBox.DialogMessageBoxData("重连失败，请重试或返回登录。",
					                                                              () => StartReconnectFlowAsync().Forget(),        // 再试一次：重头再来，计数天然重置
					                                                              () => GameSessionFlow.LogoutFlowAsync().Forget()); // 返回登录
					await ModuleManager.GetModule<UIModule>().OpenAsync<WinDialogMessageBox>(dialogData);
				}
			}
			finally
			{
				m_isReconnecting = false;
			}
		}

		/// <summary>
		/// 退避结束后才获取票据，重登只使用成功拨号时取得的那一张。
		/// </summary>
		/// <param name="playerId">断线前登录的角色编号。</param>
		/// <param name="cancellationToken">本轮重连事务的生命周期令牌。</param>
		/// <returns>重新建立连接并恢复角色数据的任务。</returns>
		private static async UniTask ReconnectPlayerAsync(long playerId, CancellationToken cancellationToken)
		{
			string ticket = null;
			async UniTask<Uri> ResolveAddressAsync(CancellationToken token)
			{
				var entry = await GatewaySession.GetEntryAsync(playerId, token);
				ticket = entry.Ticket;
				return entry.Address;
			}

			var options = new ReconnectOptions { ResolveAddressAsync = ResolveAddressAsync };
			await ModuleManager.GetModule<NetworkModule>().ReconnectAsync(options, cancellationToken);
			await GameSessionFlow.LoginFlowAsync(playerId, ticket, cancellationToken);
		}

		/// <summary>
		/// 重登成功后关闭等待界面，重新建立主界面与引导状态。
		/// </summary>
		/// <param name="transactionToken">恢复后登录事务的生命周期令牌。</param>
		/// <returns>主界面重建任务。</returns>
		private static async UniTask RestoreMainWindowAsync(CancellationToken transactionToken)
		{
			if (transactionToken.IsCancellationRequested) return;

			// 中止当前引导，避免 CloseAll 关窗触发节点回调把未完成步骤误记为完成
			ModuleManager.GetModule<GuideModule>()?.OnLogout();
			ModuleManager.GetModule<UIModule>().CloseAll();
			if (transactionToken.IsCancellationRequested) return;

			var main = await ModuleManager.GetModule<UIModule>().OpenAsync<WinMain>();
			if (main == null || transactionToken.IsCancellationRequested) return;

			ModuleManager.GetModule<GuideModule>()?.NotifyLoginComplete();
		}
	}
}

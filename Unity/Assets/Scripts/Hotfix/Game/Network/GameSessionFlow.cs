using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using AOT.Framework.Core.Utility;
using Hotfix.Framework.Core;
using Hotfix.Framework.Guide;
using Hotfix.Framework.Network;
using Hotfix.Framework.Scene;
using Hotfix.Framework.UI;
using Hotfix.Game.Proto;
using Hotfix.Game.UI;
using Hotfix.Game.Manager_ToDelete;

namespace Hotfix.Game.Network
{
	/// <summary>
	/// 游戏会话流：会话建立（进游戏）与销毁（登出）的对称操作，登录窗口与重连编排共用。
	/// 进游戏：挂起推送派发 → CallAsync(ReqPlayerLogin) 建立全量基线 → 恢复派发；失败收尾（清缓冲+解除挂起）在内，异常上抛。
	/// 登出：取消进游戏事务 → 终止重连 → 清玩家状态 → 清推送缓冲 → 关频道（Active，不触发自动重连）→ 卸载主场景 → 关全部窗口 → 回登录界面。
	/// </summary>
	public static class GameSessionFlow
	{
		/// <summary>
		/// 登录调用方的令牌。取消后仍需等本次登录收尾，才能开始下一次登录。
		/// </summary>
		private static CancellationToken? s_enteringToken;

		/// <summary>
		/// 是否正在执行登出事务（重入守卫：清理链路只跑一遍，避免重复卸载场景/关窗）
		/// </summary>
		private static bool s_isExiting;

		/// <summary>
		/// 进游戏事务令牌签发器：事务 Token 供 <b>登录成功之后</b>的后续链使用（加载主场景、打开主界面等）——
		/// 这些步骤的寿命比触发它的选角窗口长（窗口在事务中途 Close，其 Token 随之取消），故不能沿用窗口令牌。
		/// 每次事务开始（LoginFlowAsync）Recreate：新事务开启新生命周期，旧事务未完成的链路随之作废。
		/// </summary>
		private static readonly CancellationTokenIssuer sr_transactionIssuer = new();

		/// <summary>
		/// 进游戏事务令牌：登录成功后的后续异步链（场景加载等）统一使用，与窗口生命周期解耦。
		/// </summary>
		public static CancellationToken TransactionToken => sr_transactionIssuer.Token;

		/// <summary>
		/// 登录回包可能晚于同帧的顶号通知，此时调用方和登录事务都未取消才算正在登录。
		/// </summary>
		internal static bool IsEntering => s_enteringToken is { IsCancellationRequested: false } && !TransactionToken.IsCancellationRequested;

		/// <summary>
		/// 进游戏：执行登录事务。
		/// </summary>
		/// <param name="playerId">角色 ID</param>
		/// <param name="ticket">本次拨号取得的网关一次性入场票据。</param>
		/// <param name="cancellationToken">取消令牌（铁律 5：调用方生命周期持有者传入）</param>
		/// <returns>登录响应（含 PlayerInfo）</returns>
		public static async UniTask<RspPlayerLogin> LoginFlowAsync(long playerId, string ticket, CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();
			if (string.IsNullOrWhiteSpace(ticket)) throw new UnauthorizedAccessException();
			if (s_enteringToken.HasValue) throw new InvalidOperationException("已有登录事务进行中，请勿重入。");
			s_enteringToken = cancellationToken;
			sr_transactionIssuer.Recreate(); // 新事务开启新生命周期：旧事务未完成的后续链路随之取消
			var transactionToken = TransactionToken;

			// 挂起推送派发：全量基线建立前的增量推送进缓冲
			ModuleManager.GetModule<NetworkModule>().SuspendNotifyDispatch();

			try
			{
				var reqPlayerLogin = new ReqPlayerLogin { Id = playerId, Ticket = ticket, IsSensitive = true };
				var rspPlayerLogin = await ModuleManager.GetModule<NetworkModule>().CallAsync(reqPlayerLogin, cancellationToken);

				cancellationToken.ThrowIfCancellationRequested();
				transactionToken.ThrowIfCancellationRequested();
				if (rspPlayerLogin.ErrorCode != 0 || rspPlayerLogin.PlayerInfo?.Id != playerId)
				{
					throw new System.IO.InvalidDataException($"[GameSessionFlow] 角色登录失败，错误码：{rspPlayerLogin.ErrorCode}，角色信息为空：{rspPlayerLogin.PlayerInfo == null}。");
				}

				PlayerManager.Instance.PlayerInfo = rspPlayerLogin.PlayerInfo;

				// 基线就绪：恢复派发，缓冲推送按到达顺序回放
				ModuleManager.GetModule<NetworkModule>().ResumeNotifyDispatch();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
				DevelopmentConfig.WatchAsync(transactionToken).Forget();
#endif
				return rspPlayerLogin;
			}
			catch
			{
				// 失败：基线未建立，缓冲中的增量全是脏数据——丢弃且解除挂起，保证下一个会话派发状态干净
				ModuleManager.GetModule<NetworkModule>().ClearNotifyBuffer();
				ModuleManager.GetModule<NetworkModule>().ResumeNotifyDispatch();
				throw;
			}
			finally
			{
				s_enteringToken = null;
			}
		}

		/// <summary>
		/// 登出：取消进游戏事务 → 终止重连 → 清玩家状态 → 清推送缓冲 → 关频道（Active，不触发自动重连）→ 卸载主场景 → 关全部窗口 → 回登录界面。
		/// 【返回登录】/ 被顶号 / 主动登出共用。重入时直接返回，清理链路只跑一遍。
		/// </summary>
		/// <param name="kickedContent">顶号后在登录页显示的提示，普通登出不传。</param>
		/// <returns>登出和可选提示开窗任务。</returns>
		public static async UniTask LogoutFlowAsync(string kickedContent = null)
		{
			if (s_isExiting) return;

			UIModule ui;
			WinLogin login;

			var transactionToken = TransactionToken;

			s_isExiting = true;

			try
			{
				ClearGameSession();

				// 关闭全部窗口（含主界面），回账号登录界面
				ui = ModuleManager.GetModule<UIModule>();
				ui.CloseAll();
				login = await ui.OpenAsync<WinLogin>();
			}
			finally
			{
				s_isExiting = false;
			}

			if (kickedContent == null || login == null) return;

			// 登出会取消旧令牌，新登录才替换令牌。窗口池复用则通过开窗序号区分。
			var loginSerialId = login.SerialId;
			bool IsCurrentLogin() => transactionToken == TransactionToken && ReferenceEquals(ui.Get(loginSerialId), login);
			if (!IsCurrentLogin()) return;

			var dialogData = new WinDialogMessageBox.DialogMessageBoxData(kickedContent, null, null, WinDialogMessageBox.EBtnType.ShowOk);
			var dialog     = await ui.OpenAsync<WinDialogMessageBox>(dialogData);
			if (dialog == null || IsCurrentLogin()) return;

			// 同名窗口可能被其他流程打开，只清理这次迟到的提示。
			if (ReferenceEquals(dialog.UserData, dialogData) && ReferenceEquals(ui.Get(dialog.SerialId), dialog))
			{
				ui.CloseNow(dialog);
			}
		}

		/// <summary>
		/// 回到登录窗口前取消未完成的登录和重连，清除账号凭证、角色数据及当前频道。
		/// </summary>
		private static void ClearGameSession()
		{
			// 作废进游戏事务：取消「登录成功→加载场景→打开主界面」的后续链。
			// 场景加载中触发登出时，链上以 TransactionToken 取消的加载 await 点随即中止，不再继续开主界面。
			sr_transactionIssuer.Cancel();
			GatewaySession.ClearCredentials();
			AccountManager.Instance.PlayerList = null;
			BagManager.Instance.Clear();

			// 终止可能进行中的重连事务（否则断线判定可能抢先新建频道）
			ReconnectManager.Instance.CancelReconnect();

			// 清玩家本地状态（断线重连认领的玩家身份随之废弃）
			PlayerManager.Instance.PlayerInfo = null;

			// 清推送缓冲：旧会话脏数据不带到下一会话
			ModuleManager.GetModule<NetworkModule>().ClearNotifyBuffer();

			// 关闭频道（Dispose → Close(Active)，不会触发自动重连）
			ModuleManager.GetModule<NetworkModule>().DestroyChannel();

			// 卸载主场景：登出回到"未进游戏"状态。不卸载则再登录时 LoadScene 因"已加载"直接抛异常；
			// 幂等防御：场景未加载（异常时序）时跳过，UnloadScene 对未加载场景同样抛异常。
			var mainScenePath = UtilityAOT.AssetPath.GetScenePath("Main");
			if (ModuleManager.GetModule<SceneModule>().IsLoaded(mainScenePath))
				ModuleManager.GetModule<SceneModule>().UnloadScene(mainScenePath);

			// 中止当前引导并关闭引导窗口（先于 CloseAll，避免引导悬挂）
			ModuleManager.GetModule<GuideModule>()?.OnLogout();
		}
	}
}

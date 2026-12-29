using System;
using System.Collections.Generic;
using System.Threading;
using Hotfix.Game.UI;
using Hotfix.Game.Config;
using Hotfix.Game.Proto;
using Hotfix.Game.Network;
using Cysharp.Threading.Tasks;
using FairyGUI;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using Hotfix.Framework.UI;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	/// <summary>
	/// 在已登录账号下创建角色，确认角色列表后进入选角界面。
	/// </summary>
	public partial class WinPlayerCreate : WinBase
	{
		/// <summary>
		/// 创建角色的进度，决定下一次点击从哪一步继续。
		/// </summary>
		private enum ECreateStage
		{
			/// <summary>
			/// 允许编辑名称并提交创建。
			/// </summary>
			Ready,

			/// <summary>
			/// 等待创建结果。
			/// </summary>
			Creating,

			/// <summary>
			/// 正在查询角色列表。
			/// </summary>
			Querying,

			/// <summary>
			/// 已创建，等待重新查询角色列表。
			/// </summary>
			RetryList,

			/// <summary>
			/// 创建结果未知，只允许查询确认。
			/// </summary>
			RetryConfirmation,

			/// <summary>
			/// 等待选角界面打开。
			/// </summary>
			Opening,

			/// <summary>
			/// 列表已就绪，只需重新打开选角界面。
			/// </summary>
			RetryOpen
		}

		/// <summary>
		/// 本次打开创建界面后的操作进度。
		/// </summary>
		private ECreateStage m_stage;

		/// <summary>
		/// 开窗失败后保留的角色列表，重试时无需重复请求。
		/// </summary>
		private List<PlayerInfo> m_players;

		/// <summary>
		/// 恢复创建按钮时使用的原始标题。
		/// </summary>
		private string m_createTitle;

		/// <summary>
		/// 切换语言重新打开界面时保留的提示。
		/// </summary>
		private string m_error = string.Empty;

		/// <summary>
		/// 初始化
		/// </summary>
		protected override void OnInit()
		{
			InitUIComp();
			m_createTitle = btnCreate.title;
			InitUIEvent();
			InitEvent();
		}

		/// <summary>
		/// 界面可交互组件事件初始化
		/// </summary>
		private void InitUIEvent()
		{
			AddUIListener(inputUserName.onChanged, OnInputUserNameChanged);
			AddUIListener(inputUserName.onFocusOut, OnInputUserNameFocusOut);
			AddUIListener(btnCreate.onClick, OnBtnCreateClickAsync);
		}

		/// <summary>
		/// 注册相关逻辑事件
		/// </summary>
		private void InitEvent()
		{
			// Example:Subscribe(XxxEventArgs.EventId, OnXxxEventHandler);
		}


		/// <summary>
		/// 界面打开
		/// </summary>
		protected override void OnOpen()
		{
			Refresh();
		}

		/// <summary>
		/// 界面关闭
		/// </summary>
		protected override void OnClose()
		{
			m_players = null;
			SetStage(ECreateStage.Ready);
		}

		/// <summary>
		/// 界面销毁
		/// </summary>
		protected override void OnDispose() { }

		/// <summary>
		/// 更新操作进度及提示。
		/// </summary>
		/// <param name="stage">下一步进度。</param>
		/// <param name="error">需要显示的错误提示。</param>
		private void SetStage(ECreateStage stage, string error = "")
		{
			m_stage = stage;
			m_error = error;
			Refresh();
		}

		/// <summary>
		/// 请求和开窗期间禁止再次提交。
		/// </summary>
		private bool IsBusy => m_stage is ECreateStage.Creating or ECreateStage.Querying or ECreateStage.Opening;

		/// <summary>
		/// 按当前进度恢复按钮、名称编辑权限和提示。
		/// </summary>
		private void Refresh()
		{
			inputUserName.editable = m_stage == ECreateStage.Ready;
			btnCreate.enabled      = !IsBusy;
			btnCreate.title        = m_stage is ECreateStage.Ready or ECreateStage.Creating ? m_createTitle : "重试";
			txtError.text          = m_error;
		}

		#region 交互事件与ListItem渲染回调处理

		private void OnInputUserNameChanged(EventContext ctx)
		{
			// todo
		}

		private void OnInputUserNameFocusOut(EventContext ctx)
		{
			// todo
		}

		/// <summary>
		/// 根据当前进度创建角色、复查列表或重试打开选角界面。
		/// </summary>
		/// <param name="ctx">按钮点击事件。</param>
		/// <returns>本次点击的处理任务。</returns>
		private async UniTask OnBtnCreateClickAsync(EventContext ctx)
		{
			var token = Token;
			if (IsBusy || token.IsCancellationRequested) return;

			if (m_stage == ECreateStage.Ready && inputUserName.text.IsNullOrWhiteSpace())
			{
				SetStage(m_stage, "角色名不能为空");
				return;
			}

			if (UserData is not long accountId || accountId == default)
			{
				SetStage(m_stage, "账号信息无效，请重新登录");
				return;
			}

			if (m_stage == ECreateStage.RetryOpen)
			{
				await OpenPlayerListAsync(token);
				return;
			}

			var unconfirmed = m_stage == ECreateStage.RetryConfirmation;
			if (m_stage == ECreateStage.Ready)
			{
				SetStage(ECreateStage.Creating);
				var response = await CreatePlayerAsync(accountId, token);
				if (token.IsCancellationRequested) return;
				unconfirmed = response == null;
				if (!unconfirmed && response.ErrorCode > 0)
				{
					FuLogger.LogError($"创建角色失败，错误信息：{response.ErrorCode}");
					SetStage(ECreateStage.Ready, "创建角色失败，请重试");
					return;
				}

				if (response?.PlayerInfo != null) FuLogger.LogInfo("创建角色成功");
			}

			await QueryPlayersAsync(accountId, unconfirmed, token);
		}

		/// <summary>
		/// 提交当前账号和角色名称。
		/// </summary>
		/// <param name="accountId">登录账号 ID。</param>
		/// <param name="token">本次打开界面的生命周期令牌。</param>
		/// <returns>创建响应，结果未知时返回空。</returns>
		private async UniTask<RspPlayerCreate> CreatePlayerAsync(long accountId, CancellationToken token)
		{
			var req = new ReqPlayerCreate
			{
				Id          = accountId,
				Name        = inputUserName.text,
				AccessToken = GatewaySession.AccessToken
			};

			try
			{
				return await GatewaySession.PostAsync<RspPlayerCreate>(nameof(ReqPlayerCreate), req, token);
			}
			catch (UnauthorizedAccessException)
			{
				if (!token.IsCancellationRequested) await GameSessionFlow.LogoutFlowAsync("登录凭证已失效，请重新登录。");
				return null;
			}
			catch (Exception e)
			{
				if (token.IsCancellationRequested) return null;
				FuLogger.LogWarning($"创建角色结果未知，尝试查询角色列表：{e.Message}");
				return null;
			}
		}

		/// <summary>
		/// 查询角色列表，无法确认结果时只允许继续查询，避免重复创建。
		/// </summary>
		/// <param name="accountId">登录账号 ID。</param>
		/// <param name="unconfirmed">是否尚未收到明确的创建结果。</param>
		/// <param name="token">本次打开界面的生命周期令牌。</param>
		/// <returns>复查并进入选角界面的任务。</returns>
		private async UniTask QueryPlayersAsync(long accountId, bool unconfirmed, CancellationToken token)
		{
			SetStage(ECreateStage.Querying);
			RspPlayerList response;
			try
			{
				var req = new ReqPlayerList { Id = accountId, AccessToken = GatewaySession.AccessToken };
				response = await GatewaySession.PostAsync<RspPlayerList>(nameof(ReqPlayerList), req, token);
			}
			catch (UnauthorizedAccessException)
			{
				if (!token.IsCancellationRequested) await GameSessionFlow.LogoutFlowAsync("登录凭证已失效，请重新登录。");
				return;
			}
			catch (Exception e)
			{
				if (token.IsCancellationRequested) return;
				FuLogger.LogWarning($"查询角色列表异常：{e.Message}");
				response = null;
			}

			if (token.IsCancellationRequested) return;
			if (response == null || response.ErrorCode > 0 || response.PlayerList == null || response.PlayerList.Count == 0)
			{
				if (response?.ErrorCode > 0) FuLogger.LogError($"查询角色列表失败，错误信息：{response.ErrorCode}");
				if (unconfirmed)
					SetStage(ECreateStage.RetryConfirmation, "创建结果待确认，请重试查询或重新登录");
				else
					SetStage(ECreateStage.RetryList, "角色已创建，请重试查询角色列表");
				return;
			}

			m_players = response.PlayerList;
			await OpenPlayerListAsync(token);
		}

		/// <summary>
		/// 仅在选角界面接管本轮数据后关闭创建界面。
		/// </summary>
		/// <param name="token">本次打开界面的生命周期令牌。</param>
		/// <returns>选角界面打开任务。</returns>
		private async UniTask OpenPlayerListAsync(CancellationToken token)
		{
			SetStage(ECreateStage.Opening);
			var result = await LoginWindowTransition.OpenPlayerListAsync(m_players, token);
			if (token.IsCancellationRequested) return;
			if (result == LoginWindowTransition.EResult.Opened)
			{
				CloseSelf();
				return;
			}

			SetStage(ECreateStage.RetryOpen, result == LoginWindowTransition.EResult.Busy ? "选角界面正在使用，请稍后重试" : "选角界面打开失败，请重试");
		}

		#endregion
	}
}

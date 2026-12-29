using Hotfix.Game.UI;
using Hotfix.Game.Config;
using Hotfix.Game.Proto;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using FairyGUI;
using Hotfix.Framework.UI;
using Hotfix.Framework.Network;
using Hotfix.Framework.Core;
using Hotfix.Framework.Scene;
using Hotfix.Framework.Guide;
using Hotfix.Game.Manager_ToDelete;
using Hotfix.Game.Network;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	/// <summary>
	/// 展示当前账号的可选角色，并按当前平台建立长连接进入游戏。
	/// </summary>
	public partial class WinPlayerList : WinBase
	{
		/// <summary>
		/// 当前窗口展示的角色列表。
		/// </summary>
		private List<PlayerInfo> playerList;

		/// <summary>
		/// 玩家在本次打开的窗口中选择的角色。
		/// </summary>
		private PlayerInfo m_selectedPlayerInfo;

		/// <summary>
		/// 角色在数据列表中的下标，虚拟列表的子项下标不能用于校验角色归属。
		/// </summary>
		private int m_selectedIndex;

		/// <summary>
		/// 从获取票据到角色登录完成期间，禁止重复点击和切换角色。
		/// </summary>
		private bool m_pendingLogin;

		/// <summary>
		/// 初始化
		/// </summary>
		protected override void OnInit()
		{
			InitUIComp();
			InitUIEvent();
		}

		/// <summary>
		/// 界面可交互组件事件初始化
		/// </summary>
		private void InitUIEvent()
		{
			AddUIListener(listPlayer.onClickItem, OnClickListPlayerItem);
			AddUIListener(btnLogin.onClick, OnBtnLoginClickAsync);
			listPlayer.itemRenderer = OnRenderListPlayerItem;
		}

		/// <summary>
		/// 界面打开
		/// </summary>
		protected override void OnOpen()
		{
			// 切换语言也会重新打开窗口，只保留仍属于当前列表的选择。
			if (!HasValidSelection()) ClearSelection();
			playerList          = AccountManager.Instance.PlayerList;
			listPlayer.numItems = playerList?.Count ?? 0;
		}

		/// <summary>
		/// 界面关闭后不再持有上次登录的角色数据。
		/// </summary>
		protected override void OnClose()
		{
			ClearSelection();
			playerList = null;
		}

		/// <summary>
		/// 界面销毁
		/// </summary>
		protected override void OnDispose() { }

		/// <summary>
		/// 检查当前选择是否仍属于正在展示的账号角色列表。
		/// </summary>
		/// <returns>列表、下标及角色实例均有效时返回真。</returns>
		private bool HasValidSelection()
		{
			return m_selectedPlayerInfo != null && m_selectedPlayerInfo.Id > 0
				&& playerList != null && ReferenceEquals(playerList, AccountManager.Instance.PlayerList)
				&& m_selectedIndex >= 0 && m_selectedIndex < playerList.Count
				&& ReferenceEquals(playerList[m_selectedIndex], m_selectedPlayerInfo);
		}

		/// <summary>
		/// 清除角色详情及尚未发出的登录意图，恢复首次打开时的未选中状态。
		/// </summary>
		private void ClearSelection()
		{
			SetPendingLogin(false);
			m_selectedPlayerInfo    = null;
			m_selectedIndex         = default;
			loaderSelectedIcon.icon = null;
			txtSelectedName.text    = string.Empty;
			txtSelectedLevel.text   = string.Empty;
			listPlayer.ClearSelection();
			SetCtrlSelectedCtrl(ECtrlSelected.No);
		}

		/// <summary>
		/// 取票、拨号和登录共用一次点击的生命周期，防止在途角色发生变化。
		/// </summary>
		/// <param name="pending">是否等待角色登录结果。</param>
		private void SetPendingLogin(bool pending)
		{
			m_pendingLogin = pending;
			btnLogin.enabled = !pending;
			listPlayer.enabled = !pending;
		}

		/// <summary>
		/// 选角后先取得入场地址及票据，只在本次拨号成功后发起一次角色登录。
		/// </summary>
		/// <param name="ctx">登录按钮点击事件。</param>
		/// <returns>连接、登录及进入主场景的任务。</returns>
		private async UniTask OnBtnLoginClickAsync(EventContext ctx)
		{
			if (m_pendingLogin) return;
			if (!HasValidSelection())
			{
				ClearSelection();
				await ShowSelectPlayerTipAsync("请先选择角色");
				return;
			}

			var windowToken = Token;
			var playerId = m_selectedPlayerInfo.Id;
			var network = ModuleManager.GetModule<NetworkModule>();
			SetPendingLogin(true);
			try
			{
				await ConnectPlayerAsync(network, playerId, windowToken);
			}
			catch (OperationCanceledException)
			{
				return;
			}
			catch (UnauthorizedAccessException)
			{
				if (!windowToken.IsCancellationRequested) await GameSessionFlow.LogoutFlowAsync("登录凭证已失效，请重新登录。");
				return;
			}
			catch (Exception)
			{
				if (windowToken.IsCancellationRequested) return;
				network.DestroyChannel();
				await ShowSelectPlayerTipAsync("角色登录失败，请重试");
				return;
			}
			finally
			{
				if (!windowToken.IsCancellationRequested) SetPendingLogin(false);
			}

			if (!windowToken.IsCancellationRequested)
				await EnterMainSceneAsync(GameSessionFlow.TransactionToken);
		}

		/// <summary>
		/// 为选定角色换票和拨号，再次确认当前选择后才发送角色登录消息。
		/// </summary>
		/// <param name="network">当前网络模块。</param>
		/// <param name="playerId">点击登录时选中的角色编号。</param>
		/// <param name="windowToken">选角窗口的生命周期令牌。</param>
		/// <returns>长连接建立与角色登录任务。</returns>
		private async UniTask ConnectPlayerAsync(NetworkModule network, long playerId, CancellationToken windowToken)
		{
			var entry = await GatewaySession.GetEntryAsync(playerId, windowToken);
			windowToken.ThrowIfCancellationRequested();
			// 网关每条连接只认领一个角色，重试不能复用已消费票据的频道。
			network.DestroyChannel();
			await network.ConnectAsync(entry.Address, windowToken);

			windowToken.ThrowIfCancellationRequested();
			if (!HasValidSelection() || m_selectedPlayerInfo.Id != playerId) throw new OperationCanceledException();
			await GameSessionFlow.LoginFlowAsync(playerId, entry.Ticket, windowToken);
		}

		/// <summary>
		/// 登录事务接管后续场景切换，避免关窗取消自身的加载任务。
		/// </summary>
		/// <param name="transactionToken">当前登录事务的生命周期令牌。</param>
		/// <returns>主场景和主界面加载任务。</returns>
		private async UniTask EnterMainSceneAsync(CancellationToken transactionToken)
		{
			if (transactionToken.IsCancellationRequested) return;

			// 关闭当前界面
			ModuleManager.GetModule<UIModule>().Close(this);

			// 加载主场景
			await ModuleManager.GetModule<SceneModule>().LoadSceneByNameAsync("Main", transactionToken);
			if (transactionToken.IsCancellationRequested) return;

			// 打开主界面
			var main = await ModuleManager.GetModule<UIModule>().OpenAsync<WinMain>();
			if (main == null || transactionToken.IsCancellationRequested) return;

			// 主界面打开后触发引导初始扫描与调度
			ModuleManager.GetModule<GuideModule>().NotifyLoginComplete();
		}

		#region 交互事件与ListItem渲染回调处理

		/// <summary>
		/// 点击角色列表项，记录实际数据下标并刷新选中详情。
		/// </summary>
		/// <param name="ctx">点击事件上下文。</param>
		private void OnClickListPlayerItem(EventContext ctx)
		{
			if (m_pendingLogin) return;
			var idx = listPlayer.GetChildIndex((GObject)ctx.data);
			if (idx < 0) return;
			if (listPlayer.isVirtual) idx = listPlayer.ChildIndexToItemIndex(idx);
			if (playerList == null || idx < 0 || idx >= playerList.Count) return;

			m_selectedIndex      = idx;
			m_selectedPlayerInfo = playerList[idx];
			if (!HasValidSelection())
			{
				ClearSelection();
				return;
			}

			loaderSelectedIcon.icon = UIPackage.GetItemURL("Common", "wrap_1");
			txtSelectedName.text    = m_selectedPlayerInfo.Name;
			txtSelectedLevel.text   = "当前等级:" + m_selectedPlayerInfo.Level;
			SetCtrlSelectedCtrl(ECtrlSelected.Yes);
		}

		/// <summary>
		/// 用当前列表渲染角色项，忽略窗口关闭后才到达的刷新。
		/// </summary>
		/// <param name="idx">角色下标。</param>
		/// <param name="item">列表项。</param>
		private void OnRenderListPlayerItem(int idx, GObject item)
		{
			if (playerList == null || idx < 0 || idx >= playerList.Count) return;
			if (item is not CompPlayerListItem compItem) return;
			compItem.SetData(playerList[idx]);
		}

		/// <summary>
		/// 显示选角或角色登录提示。
		/// </summary>
		/// <param name="message">提示内容。</param>
		/// <returns>提示窗口打开及过期清理任务。</returns>
		private async UniTask ShowSelectPlayerTipAsync(string message)
		{
			var windowToken      = Token;
			var transactionToken = GameSessionFlow.TransactionToken;
			var ui               = ModuleManager.GetModule<UIModule>();
			var dialogData       = new WinDialogMessageBox.DialogMessageBoxData(message, null, null, WinDialogMessageBox.EBtnType.ShowOk);
			var dialog           = await ui.OpenAsync<WinDialogMessageBox>(dialogData);
			if (dialog == null || (!windowToken.IsCancellationRequested && transactionToken == GameSessionFlow.TransactionToken)) return;

			// 关闭选角或重新登录后，只清理本次迟到的弹窗。
			if (ReferenceEquals(dialog.UserData, dialogData) && ReferenceEquals(ui.Get(dialog.SerialId), dialog))
			{
				ui.CloseNow(dialog);
			}
		}

		#endregion
	}
}

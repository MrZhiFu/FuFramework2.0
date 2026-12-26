using Hotfix.Game.UI;
using Hotfix.Game.Config;
using Hotfix.Game.Proto;
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FairyGUI;
using Hotfix.Framework.UI;
using Hotfix.Framework.Event;
using Hotfix.Framework.Network;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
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
		/// 是否已由用户点击登录、正在等待网络连上后发起角色登录。
		/// 仅该标记为真时，网络连上事件才触发角色登录；断线重连触发的 Connected 不会自动登录。
		/// </summary>
		private bool m_pendingLogin;

		/// <summary>
		/// 初始化
		/// </summary>
		protected override void OnInit()
		{
			InitUIComp();
			InitUIEvent();
			InitEvent();
		}

		/// <summary>
		/// 界面可交互组件事件初始化
		/// </summary>
		private void InitUIEvent()
		{
			AddUIListener(listPlayer.onClickItem, OnClickListPlayerItem);
			AddUIListener(btnLogin.onClick, OnBtnLoginClick);
			listPlayer.itemRenderer = OnRenderListPlayerItem;
		}

		/// <summary>
		/// 注册网络事件订阅。订阅放 OnInit（每实例一次）：框架在关窗时自动挂起、开窗时自动重放，
		/// 业务不再手动配对退订（历史幽灵触发与 UnSubscribeAll 误杀问题见设计稿 2026-11-08 §1.2）。
		/// </summary>
		private void InitEvent()
		{
			Subscribe<NetworkConnectedEventArgs>(OnNetworkConnected);
			Subscribe<NetworkClosedEventArgs>(OnNetworkClosed);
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
			m_pendingLogin          = false;
			m_selectedPlayerInfo    = null;
			m_selectedIndex         = default;
			loaderSelectedIcon.icon = null;
			txtSelectedName.text    = string.Empty;
			txtSelectedLevel.text   = string.Empty;
			listPlayer.ClearSelection();
			SetCtrlSelectedCtrl(ECtrlSelected.No);
		}

		/// <summary>
		/// 经平台长连接登录角色：事务已抽入 <see cref="GameSessionFlow.LoginFlowAsync"/>
		/// （挂阀门 → CallAsync 建立基线 → 恢复派发，失败收尾在其中）。Token 随界面关闭自动取消。
		/// 与 WinLogin.UserLoginAsync（账号登录，HTTP）分工：账号层管"你是谁"，进游戏层管"建立会话与数据基线"。
		/// </summary>
		/// <returns>从选角发起的登录流程，由窗口令牌和登录事务控制。</returns>
		private async UniTaskVoid PlayerLoginAsync()
		{
			// 未选中角色（或数据不完整）不得发起登录，避免空引用与非法 Id 请求
			if (!HasValidSelection())
			{
				ClearSelection();
				FuLogger.LogWarning("[角色登录] 未选中角色，已取消登录");
				return;
			}

			var windowToken = Token;
			try
			{
				await GameSessionFlow.LoginFlowAsync(m_selectedPlayerInfo.Id, windowToken);
			}
			catch (OperationCanceledException)
			{
				return;
			}
			catch (System.IO.InvalidDataException)
			{
				if (!windowToken.IsCancellationRequested) await ShowSelectPlayerTipAsync("角色登录失败，请重试");
				return;
			}

			// 关窗会取消窗口令牌，后续只使用本轮登录事务的令牌。
			var transactionToken = GameSessionFlow.TransactionToken;
			if (windowToken.IsCancellationRequested || transactionToken.IsCancellationRequested) return;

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

		/// <summary>
		/// 网络连接成功事件
		/// </summary>
		/// <param name="e">频道派发的连接状态事件。</param>
		private void OnNetworkConnected(GameEventArgs e)
		{
			FuLogger.LogInfo(nameof(OnNetworkConnected));

			// 只有用户主动点击登录后置位的待登录标记，才在连上后发起角色登录；
			// 断线重连同样会触发 Connected，此时标记为假，不得自动登录。
			if (!m_pendingLogin) return;

			// 消费掉待登录标记，保证一次点击只登录一次
			m_pendingLogin = false;
			PlayerLoginAsync().Forget();
		}

		/// <summary>
		/// 网络连接关闭事件
		/// </summary>
		/// <param name="e">频道派发的连接状态事件。</param>
		private void OnNetworkClosed(GameEventArgs e)
		{
			// 连接已断开，未完成的待登录作废，避免后续重连成功时误触发角色登录
			m_pendingLogin = false;
			FuLogger.LogInfo(nameof(OnNetworkClosed));
		}

		#region 交互事件与ListItem渲染回调处理

		/// <summary>
		/// 点击角色列表项，记录实际数据下标并刷新选中详情。
		/// </summary>
		/// <param name="ctx">点击事件上下文。</param>
		private void OnClickListPlayerItem(EventContext ctx)
		{
			var idx = listPlayer.GetChildIndex((GObject)ctx.data);
			if (idx < 0) return;
			if (listPlayer.isVirtual) idx = listPlayer.ChildIndexToItemIndex(idx);
			if (playerList == null || idx < 0 || idx >= playerList.Count) return;

			if (!ReferenceEquals(m_selectedPlayerInfo, playerList[idx])) m_pendingLogin = false;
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
		/// 玩家确认角色后复用现有连接，或按当前平台创建新连接。
		/// </summary>
		/// <param name="ctx">登录按钮的点击事件。</param>
		private void OnBtnLoginClick(EventContext ctx)
		{
			// 未选中角色不得建连，先提示玩家选择角色
			if (!HasValidSelection())
			{
				ClearSelection();
				ShowSelectPlayerTipAsync("请先选择角色").Forget();
				return;
			}

			var channel = ModuleManager.GetModule<NetworkModule>().Channel;
			if (channel is { Connected: true })
			{
				PlayerLoginAsync().Forget();
				return;
			}

			// 服务器地址来自当前选中的服务器；缺失/非法时不建连（原因由 TryGetSocketUri 记录）。
			if (!ServerSelection.TryGetSocketUri(out var serverUri)) return;

			if (channel != null)
			{
				// 未连接的旧频道直接销毁重建，保证装配状态干净
				ModuleManager.GetModule<NetworkModule>().DestroyChannel();
			}

			channel = ModuleManager.GetModule<NetworkModule>().CreateChannel();

			// 标记"待登录"：仅本次用户主动点击造成的 Connected 才触发角色登录，断线重连的 Connected 不触发
			m_pendingLogin = true;

			channel.Connect(serverUri);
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

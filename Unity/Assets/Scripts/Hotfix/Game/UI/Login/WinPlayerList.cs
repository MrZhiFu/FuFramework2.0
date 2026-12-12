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
using AOT.Framework.ModuleSetting.Runtime;
using Hotfix.Framework.Scene;
using Hotfix.Framework.Guide;
using Hotfix.Game.Manager_ToDelete;
using Hotfix.Game.Network;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	public partial class WinPlayerList : WinBase
	{
		 private List<PlayerInfo> playerList = new();
		 private PlayerInfo       m_selectedPlayerInfo;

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
			playerList = AccountManager.Instance.PlayerList;
			listPlayer.numItems = playerList.Count;
			Refresh();
		}

		/// <summary>
		/// 界面销毁
		/// </summary>
		protected override void OnDispose() { }

		/// <summary>
		/// 刷新界面
		/// </summary>
		private void Refresh()
		{
			// TODO：刷新逻辑
		}

		/// <summary>
		/// 角色登录进游戏（TCP）：事务已抽入 <see cref="GameSessionFlow.LoginFlowAsync"/>
		/// （挂阀门 → CallAsync 建立基线 → 恢复派发，失败收尾在其中）。Token 随界面关闭自动取消。
		/// 与 WinLogin.UserLoginAsync（账号登录，HTTP）分工：账号层管"你是谁"，进游戏层管"建立会话与数据基线"。
		/// </summary>
		private async UniTaskVoid PlayerLoginAsync()
		{
			// 未选中角色（或数据不完整）不得发起登录，避免空引用与非法 Id 请求
			if (m_selectedPlayerInfo == null || m_selectedPlayerInfo.Id <= 0)
			{
				FuLogger.LogWarning("[角色登录] 未选中角色，已取消登录");
				return;
			}

			//进入游戏事务
			await GameSessionFlow.LoginFlowAsync(m_selectedPlayerInfo.Id, Token);

			// 关闭当前界面
			ModuleManager.GetModule<UIModule>().Close(this);

			// 加载主场景。注意不用窗口 Token：Close(this) 已取消它，此后的链路（场景加载/开主界面）
			// 寿命比选角窗口长，归"进游戏事务"所有（GameSessionFlow.TransactionToken）。
			await ModuleManager.GetModule<SceneModule>().LoadSceneByNameAsync("Main", GameSessionFlow.TransactionToken);

			// 场景加载完成到开窗之间可能已被登出取消，开窗前再确认一次，避免登出后又弹出主界面
			GameSessionFlow.TransactionToken.ThrowIfCancellationRequested();

			// 打开主界面
			await ModuleManager.GetModule<UIModule>().OpenAsync<WinMain>();

			// 主界面打开后再启动新手引导：EnterGame 阶段登录界面尚未交互，
			// 提前启动会把引导播在登录界面上（引导已完成的版本由 GuideModule 内部跳过）。
			if (GameSetting.Instance.OpenGuide)
				ModuleManager.GetModule<GuideModule>().StartFirstGuide();
		}

		/// <summary>
		/// 网络连接成功事件
		/// </summary>
		/// <param name="e"></param>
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
		/// <param name="e"></param>
		private void OnNetworkClosed(GameEventArgs e)
		{
			// 连接已断开，未完成的待登录作废，避免后续重连成功时误触发角色登录
			m_pendingLogin = false;
			FuLogger.LogInfo(nameof(OnNetworkClosed));
		}

		#region 交互事件与ListItem渲染回调处理

		private void OnClickListPlayerItem(EventContext ctx)
		{
			var idx = listPlayer.GetChildIndex((GObject)ctx.data);
			if (listPlayer.isVirtual) idx = listPlayer.ChildIndexToItemIndex(idx);

			m_selectedPlayerInfo  = playerList[idx];
			// var data = xxxModel:GetListDataByIdx(idx);
			loaderSelectedIcon.icon  = UIPackage.GetItemURL("Common", "wrap_1");
			txtSelectedName.text  = playerList[idx].Name;
			txtSelectedLevel.text = "当前等级:" + playerList[idx].Level;
			SetCtrlSelectedCtrl(ECtrlSelected.Yes);
		}

		private void OnRenderListPlayerItem(int idx, GObject item)
		{
			if (item is not CompPlayerListItem compItem) return;
			//var data = xxxModel:GetListPlayerDataByIdx(idx);
			var playerInfo       = playerList[idx];
			compItem.SetData(playerInfo);
		}

		private void OnBtnLoginClick(EventContext ctx)
		{
			// 未选中角色不得建连，先提示玩家选择角色
			if (m_selectedPlayerInfo == null || m_selectedPlayerInfo.Id <= 0)
			{
				ShowSelectPlayerTip();
				return;
			}

			var channel = ModuleManager.GetModule<NetworkModule>().Channel;
			if (channel is { Connected: true })
			{
				PlayerLoginAsync().Forget();
				return;
			}

			// 服务器地址来自当前选中的服务器；缺失/非法时不建连（原因由 TryGetTcpUri 记录）。
			if (!ServerSelection.TryGetTcpUri(out var serverUri)) return;

			if (channel != null)
			{
				// 未连接的旧频道直接销毁重建，保证装配状态干净
				ModuleManager.GetModule<NetworkModule>().DestroyChannel();
			}

			channel = ModuleManager.GetModule<NetworkModule>().CreateChannel();

			// 标记"待登录"：仅本次用户主动点击造成的 Connected 才触发角色登录，断线重连的 Connected 不触发
			m_pendingLogin = true;

			// 心跳处理器由框架在创建频道时自动装配（NetworkChannelHelper.Initialize →
			// 生成式静态注册表会注册游戏侧 HeartBeatReqCreatorImpl），此处无需再手动注册。
			// （原先的手动补注册是框架反射扫描顺序问题的兜底，已随生成式静态注册消除。）
			channel.Connect(serverUri);
		}

		/// <summary>
		/// 提示玩家先选择角色再登录
		/// </summary>
		private void ShowSelectPlayerTip()
		{
			var dialogData = new WinDialogMessageBox.DialogMessageBoxData(
				"请先选择角色", null, null, WinDialogMessageBox.EBtnType.ShowOk);
			ModuleManager.GetModule<UIModule>().Open<WinDialogMessageBox>(dialogData);
		}

		#endregion
	}
}

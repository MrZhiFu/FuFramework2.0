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
using Hotfix.Game.Manager_ToDelete;
using Hotfix.Game.Network;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	public partial class WinPlayerList : WinBase
	{
		 private List<PlayerInfo> playerList = new();
		 private PlayerInfo       m_selectedPlayerInfo;

		 public static string serverIp   = "127.0.0.1"; // 服务器IP
		 public static int    serverPort = 29100;       // 服务器端口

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
		}

		/// <summary>
		/// 网络连接成功事件
		/// </summary>
		/// <param name="e"></param>
		private void OnNetworkConnected(GameEventArgs e)
		{
	        PlayerLoginAsync().Forget();
	        FuLogger.LogInfo(nameof(OnNetworkConnected));
		}

		/// <summary>
		/// 网络连接关闭事件
		/// </summary>
		/// <param name="e"></param>
		private void OnNetworkClosed(GameEventArgs e)
		{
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
			var channel = ModuleManager.GetModule<NetworkModule>().Channel;
			if (channel is { Connected: true })
			{
				PlayerLoginAsync().Forget();
				return;
			}

			if (channel != null)
			{
				// 未连接的旧频道直接销毁重建，保证装配状态干净
				ModuleManager.GetModule<NetworkModule>().DestroyChannel();
			}

			channel = ModuleManager.GetModule<NetworkModule>().CreateChannel();

			// 心跳处理器由框架在创建频道时自动装配（NetworkChannelHelper.Initialize →
			// 生成式静态注册表会注册游戏侧 HeartBeatReqCreatorImpl），此处无需再手动注册。
			// （原先的手动补注册是框架反射扫描顺序问题的兜底，已随生成式静态注册消除。）
			channel.Connect(new Uri($"tcp://{serverIp}:{serverPort}"));
		}

		#endregion
	}
}

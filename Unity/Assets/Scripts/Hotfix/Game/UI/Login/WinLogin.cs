using System;
using System.Threading;
using Hotfix.Game.UI;
using Hotfix.Game.Config;
using Hotfix.Game.Proto;
using Hotfix.Game.Network;
using Cysharp.Threading.Tasks;
using FairyGUI;
using Hotfix.Framework.Core;
using Hotfix.Framework.Localization;
using AOT.Framework.Core.Utility;
using AOT.Framework.Core.Log;
using UtilityAOT = AOT.Framework.Core.Utility.UtilityAOT;
using Hotfix.Framework.UI;
using Hotfix.Framework.Sound;
using Hotfix.Framework.Web;
using AOT.Framework.ModuleSetting.Runtime;
using UnityEngine;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	public partial class WinLogin : WinBase
	{
		/// <summary>
		/// 账号登录、角色列表请求或窗口交接是否正在进行。
		/// </summary>
		private bool m_isLoggingIn;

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
			AddUIListener(btnLogin.onClick, OnBtnLoginClickAsync);
			AddUIListener(inputUserName.onChanged, OnInputUserNameChanged);
			AddUIListener(inputUserName.onFocusOut, OnInputUserNameFocusOut);
			AddUIListener(inputPassword.onChanged, OnInputPasswordChanged);
			AddUIListener(inputPassword.onFocusOut, OnInputPasswordFocusOut);
			AddUIListener(listServer.onClickItem, OnClickServerItem);
			listServer.itemRenderer = OnRenderServerItem;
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
			RefreshServerList();
			SetLoggingIn(m_isLoggingIn);
			// 登录界面负责确保飞道具常驻层存在（登出后 CloseAll 会关闭该层，重新打开登录界面时补回）
			UIHelper.EnsureFlyItemLayer();
		}

		/// <summary>
		/// 界面关闭
		/// </summary>
		protected override void OnClose()
		{
			SetLoggingIn(false);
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
			txtError.text = string.Empty;
		}

		/// <summary>
		/// 登录期间禁止重复提交和切服，确保两次请求使用同一服务器。
		/// </summary>
		/// <param name="isLoggingIn">是否正在登录。</param>
		private void SetLoggingIn(bool isLoggingIn)
		{
			m_isLoggingIn      = isLoggingIn;
			btnLogin.enabled   = !isLoggingIn;
			listServer.enabled = !isLoggingIn;
		}

		#region 交互事件与ListItem渲染回调处理

		/// <summary>
		/// 登录按钮点击：账号登录（HTTP）：验证凭证 → 获取角色列表 → 跳转角色界面。
		/// 异步签名直接挂 AddUIListener：生命周期取消（窗口关闭时在途请求自动取消）与异常
		/// 由 UI 事件适配层统一处理，业务内无需 try/catch、无需 .Forget() 包装方法。
		/// 与 WinPlayerList.PlayerLoginAsync（角色登录进游戏，TCP）分工：账号层管"你是谁"，进游戏层管"建立会话与数据基线"。
		/// </summary>
		private async UniTask OnBtnLoginClickAsync(EventContext ctx)
		{
			if (m_isLoggingIn) return;

			var userName = inputUserName.text;
			var password = inputPassword.text;

			if (userName.IsNullOrWhiteSpace() || password.IsNullOrWhiteSpace())
			{
				txtError.text = "用户名或密码不能为空";
				return;
			}

			txtError.text = string.Empty;

			// 请求登录
			var req = new ReqUserLogin
			{
				SdkType  = 0,
				SdkToken = "",
				UserName = userName,
				Password = password,
				Device   = SystemInfo.deviceUniqueIdentifier,
				Platform = UtilityAOT.Application.PlatformName
			};

			var token = Token;
			SetLoggingIn(true);
			try
			{
				await LoginAsync(req, token);
			}
			finally
			{
				// 窗口复用后，旧请求不能解锁新一轮登录。
				if (!token.IsCancellationRequested) SetLoggingIn(false);
			}
		}

		/// <summary>
		/// 验证账号并获取角色列表，成功后进入角色选择或创建界面。
		/// </summary>
		/// <param name="req">账号登录请求。</param>
		/// <param name="token">本次点击时的窗口生命周期令牌。</param>
		/// <returns>登录及角色列表请求任务。</returns>
		private async UniTask LoginAsync(ReqUserLogin req, CancellationToken token)
		{
			var rspLogin = await ModuleManager.GetModule<WebModule>().PostAsync<RspUserLogin>(GameApiUrl.Combine(nameof(ReqUserLogin)), req, token);
			if (token.IsCancellationRequested) return;
			if (rspLogin.ErrorCode > 0)
			{
				FuLogger.LogError("登录失败，错误信息:" + rspLogin.ErrorCode);
				return;
			}

			var accountId = rspLogin.Id;
			if (accountId == default)
			{
				txtError.text = "账号信息无效，请重新登录";
				return;
			}

			// 获取角色列表
			var reqPlayerList  = new ReqPlayerList { Id = accountId };
			var rspPlayerList = await ModuleManager.GetModule<WebModule>().PostAsync<RspPlayerList>(GameApiUrl.Combine(nameof(ReqPlayerList)), reqPlayerList, token);
			if (token.IsCancellationRequested) return;

			if (rspPlayerList.ErrorCode > 0)
			{
				FuLogger.LogError("登录失败，错误信息:" + rspPlayerList.ErrorCode);
				return;
			}

			var players = rspPlayerList.PlayerList;
			if (players == null)
			{
				txtError.text = "角色列表无效，请重试";
				return;
			}

			var result = players.Count > 0
				? await LoginWindowTransition.OpenPlayerListAsync(players, token)
				: await LoginWindowTransition.OpenPlayerCreateAsync(accountId, players, token);
			if (token.IsCancellationRequested || result == LoginWindowTransition.EResult.Canceled) return;

			if (result == LoginWindowTransition.EResult.Opened)
			{
				CloseSelf();
				return;
			}

			txtError.text = result == LoginWindowTransition.EResult.Busy ? "角色界面正在使用，请稍后重试" : "角色界面打开失败，请重试";
		}

		/// <summary>
		/// 刷新服务器选择列表：仅在运行期可选且服务器多于 1 台时显示。
		/// </summary>
		private void RefreshServerList()
		{
			var selectable = ServerSelection.SelectionPolicy == EBuildSelectionPolicy.RuntimeSelectable
				&& ServerSelection.Servers.Count > 1;
			listServer.visible = selectable;
			if (!selectable) return;

			listServer.numItems = ServerSelection.Servers.Count;
			UpdateServerItemTitles();
		}

		/// <summary>
		/// 更新列表项标题：非虚拟列表按子项顺序直接刷新（选中项加前缀标记）。
		/// </summary>
		private void UpdateServerItemTitles()
		{
			var servers = ServerSelection.Servers;
			var selectedId = ServerSelection.SelectedServerId;
			var count = listServer.numChildren;
			for (var i = 0; i < count && i < servers.Count; i++)
			{
				if (listServer.GetChildAt(i) is not GButton button) continue;
				var entry = servers[i];
				button.title = entry.Id == selectedId ? $"● {entry.Name}" : entry.Name;
			}
		}

		/// <summary>
		/// 渲染服务器列表项：选中项加前缀标记。
		/// </summary>
		/// <param name="index">列表项下标。</param>
		/// <param name="item">列表项对象。</param>
		private void OnRenderServerItem(int index, GObject item)
		{
			var servers = ServerSelection.Servers;
			if (index < 0 || index >= servers.Count) return;
			if (item is not GButton button) return;

			var entry = servers[index];
			button.title = entry.Id == ServerSelection.SelectedServerId ? $"● {entry.Name}" : entry.Name;
		}

		/// <summary>
		/// 点击服务器项：切换选中并刷新列表标记。
		/// </summary>
		/// <param name="ctx">点击事件上下文。</param>
		private void OnClickServerItem(EventContext ctx)
		{
			if (m_isLoggingIn) return;

			var index = listServer.GetChildIndex((GObject)ctx.data);
			if (listServer.isVirtual) index = listServer.ChildIndexToItemIndex(index);
			var servers = ServerSelection.Servers;
			if (index < 0 || index >= servers.Count) return;

			ServerSelection.TrySelectServer(servers[index].Id);
			RefreshServerList();
		}

		private void OnInputUserNameChanged(EventContext ctx)
		{
			// todo
		}

		private void OnInputUserNameFocusOut(EventContext ctx)
		{
			// if (_soundId != -1)
			// ModuleManager.GetModule<SoundModule>().PauseSound(_soundId);
		}

		private void OnInputPasswordChanged(EventContext ctx)
		{
			// todo
		}

		private void OnInputPasswordFocusOut(EventContext ctx)
		{
			// if (_soundId != -1)
			// ModuleManager.GetModule<SoundModule>().ResumeSound(_soundId);
		}

		// Example: ModuleManager.GetModule<RedDotModule>().RegisterLeaf(ERedDotKey.Bag_Item, () => GetBagRedDotCount(), "BagChanged");

		#endregion
	}
}

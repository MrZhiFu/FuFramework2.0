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
using UnityEngine;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	/// <summary>
	/// 展示可用区服，验证账号后进入角色选择或创建界面。
	/// </summary>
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
			if (!m_isLoggingIn) ReloadDirectoryAsync(Token).Forget();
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

		/// <summary>
		/// 目录加载期间禁用登录按钮。入口不可用时，下一次点击登录仅重试目录。
		/// </summary>
		/// <param name="token">本次开窗的生命周期令牌。</param>
		/// <returns>刷新服务器列表的任务。</returns>
		private async UniTask ReloadDirectoryAsync(CancellationToken token)
		{
			SetLoggingIn(true);
			txtError.text = "正在获取区服列表";
			try
			{
				await ServerSelection.RefreshDirectoryAsync(token);
				if (token.IsCancellationRequested) return;
				if (ServerSelection.Servers.Count == 0) txtError.text = "当前环境暂无区服，请点击登录重试";
				else if (ServerSelection.SelectedServer != null) txtError.text = string.Empty;
				else txtError.text = "区服暂未开放，请点击登录重试";
			}
			catch (Exception)
			{
				if (token.IsCancellationRequested) return;
				if (GatewaySession.Root == null) txtError.text = "网关入口未配置或地址无效，请检查环境配置";
				else txtError.text = "区服目录不可用，请点击登录重试";
			}
			finally
			{
				if (!token.IsCancellationRequested)
				{
					RefreshServerList();
					SetLoggingIn(false);
				}
			}
		}

		#region 交互事件与ListItem渲染回调处理

		/// <summary>
		/// 提交当前选服的账号登录。未取得目录时只恢复选服，防止把密码送至错误区服。
		/// </summary>
		/// <param name="ctx">登录按钮点击事件。</param>
		/// <returns>刷新区服或提交账号登录的任务。</returns>
		private async UniTask OnBtnLoginClickAsync(EventContext ctx)
		{
			if (m_isLoggingIn) return;
			if (ServerSelection.SelectedServer == null)
			{
				await ReloadDirectoryAsync(Token);
				return;
			}

			var userName = inputUserName.text;
			var password = inputPassword.text;

			if (userName.IsNullOrWhiteSpace() || password.IsNullOrWhiteSpace())
			{
				txtError.text = "用户名或密码不能为空";
				return;
			}

			txtError.text = string.Empty;

			var token = Token;
			SetLoggingIn(true);
			try
			{
				GatewaySession.ClearCredentials();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
				await DevelopmentConfig.SyncAsync(token);
#endif
				await LoginAsync(BuildLoginRequest(userName, password), token);
			}
			catch (System.IO.InvalidDataException error)
			{
				if (!token.IsCancellationRequested) txtError.text = error.Message;
			}
			catch (UnauthorizedAccessException)
			{
				if (!token.IsCancellationRequested) txtError.text = "登录凭证无效，请重新登录";
			}
			catch (Exception)
			{
				if (token.IsCancellationRequested) return;
				await ReloadDirectoryAsync(token);
				if (!token.IsCancellationRequested && ServerSelection.SelectedServer != null)
					txtError.text = "登录服务不可用，请确认区服后重试";
			}
			finally
			{
				// 窗口复用后，旧请求不能解锁新一轮登录。
				if (!token.IsCancellationRequested) SetLoggingIn(false);
			}
		}

		/// <summary>
		/// 将当前输入与设备信息组装为账号登录请求。
		/// </summary>
		/// <param name="userName">输入的账号名。</param>
		/// <param name="password">输入的密码。</param>
		/// <returns>待提交的登录请求。</returns>
		private static ReqUserLogin BuildLoginRequest(string userName, string password)
		{
			return new ReqUserLogin
			{
				SdkType  = 0,
				SdkToken = "",
				UserName = userName,
				Password = password,
				Device   = SystemInfo.deviceUniqueIdentifier,
				Platform = UtilityAOT.Application.PlatformName
			};
		}

		/// <summary>
		/// 验证账号并获取角色列表，成功后进入角色选择或创建界面。
		/// </summary>
		/// <param name="req">账号登录请求。</param>
		/// <param name="token">本次点击时的窗口生命周期令牌。</param>
		/// <returns>登录及角色列表请求任务。</returns>
		private async UniTask LoginAsync(ReqUserLogin req, CancellationToken token)
		{
			var rspLogin = await GatewaySession.PostAsync<RspUserLogin>(nameof(ReqUserLogin), req, token);
			if (token.IsCancellationRequested) return;
			if (rspLogin.ErrorCode > 0)
			{
				txtError.text = "账号登录失败，请确认账号和密码";
				FuLogger.LogError("登录失败，错误信息:" + rspLogin.ErrorCode);
				return;
			}

			var accountId = rspLogin.Id;
			if (accountId == default)
			{
				txtError.text = "账号信息无效，请重新登录";
				return;
			}

			GatewaySession.AcceptLogin(rspLogin.AccessToken);
			await OpenRoleWindowAsync(accountId, token);
		}

		/// <summary>
		/// 用当前账号的角色列表决定打开选角还是创建窗口。
		/// </summary>
		/// <param name="accountId">已通过登录验证的账号编号。</param>
		/// <param name="token">本次登录窗口的生命周期令牌。</param>
		/// <returns>角色列表查询及窗口交接任务。</returns>
		private async UniTask OpenRoleWindowAsync(long accountId, CancellationToken token)
		{
			var reqPlayerList = new ReqPlayerList { Id = accountId, AccessToken = GatewaySession.AccessToken };
			var rspPlayerList = await GatewaySession.PostAsync<RspPlayerList>(nameof(ReqPlayerList), reqPlayerList, token);
			if (token.IsCancellationRequested) return;

			if (rspPlayerList.ErrorCode > 0)
			{
				txtError.text = "角色列表获取失败，请重新登录";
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
		/// 单个开放区服自动选中，维护或离线时保留列表中的状态提示。
		/// </summary>
		private void RefreshServerList()
		{
			var count = ServerSelection.Servers.Count;
			listServer.visible = count > 1 || count == 1 && ServerSelection.SelectedServer == null;
			listServer.numItems = listServer.visible ? count : 0;
			UpdateServerItemTitles();
		}

		/// <summary>
		/// 更新列表项标题：非虚拟列表按子项顺序直接刷新（选中项加前缀标记）。
		/// </summary>
		private void UpdateServerItemTitles()
		{
			for (var i = 0; i < listServer.numChildren; i++)
			{
				OnRenderServerItem(i, listServer.GetChildAt(i));
				if (ServerSelection.Servers[i].Id == ServerSelection.SelectedServerId) listServer.ScrollToView(i);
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
			button.enabled = ServerSelection.CanLogin(entry);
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

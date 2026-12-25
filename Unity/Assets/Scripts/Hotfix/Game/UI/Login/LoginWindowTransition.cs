using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.UI;
using Hotfix.Game.Manager_ToDelete;
using Hotfix.Game.Proto;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	/// <summary>
	/// 登录流程中的窗口交接。来源窗口确认目标已打开后才能关闭自己。
	/// </summary>
	internal static class LoginWindowTransition
	{
		/// <summary>
		/// 本轮打开目标窗口的结果。
		/// </summary>
		internal enum EResult
		{
			/// <summary>
			/// 目标窗口打开失败。
			/// </summary>
			Failed,

			/// <summary>
			/// 目标窗口已打开或正在加载。
			/// </summary>
			Busy,

			/// <summary>
			/// 本轮目标窗口已打开。
			/// </summary>
			Opened,

			/// <summary>
			/// 来源窗口已关闭。
			/// </summary>
			Canceled
		}

		/// <summary>
		/// 打开角色选择界面。每次尝试使用独立标记，区分复用同一列表的重试。
		/// </summary>
		/// <param name="players">本轮查到的角色列表。</param>
		/// <param name="token">来源窗口的生命周期令牌。</param>
		/// <returns>本轮窗口交接结果。</returns>
		internal static UniTask<EResult> OpenPlayerListAsync(List<PlayerInfo> players, CancellationToken token)
		{
			return OpenAsync<WinPlayerList>(nameof(WinPlayerList), new object(), players, token);
		}

		/// <summary>
		/// 打开角色创建界面，传递本轮登录的账号。
		/// </summary>
		/// <param name="accountId">登录账号编号。</param>
		/// <param name="players">本轮查到的空角色列表。</param>
		/// <param name="token">来源窗口的生命周期令牌。</param>
		/// <returns>本轮窗口交接结果。</returns>
		internal static UniTask<EResult> OpenPlayerCreateAsync(long accountId, List<PlayerInfo> players, CancellationToken token)
		{
			return OpenAsync<WinPlayerCreate>(nameof(WinPlayerCreate), accountId, players, token);
		}

		/// <summary>
		/// 目标窗口在打开时读取角色列表，交接失败时只撤销本轮写入。
		/// </summary>
		/// <typeparam name="T">目标窗口类型。</typeparam>
		/// <param name="winName">目标窗口名称。</param>
		/// <param name="data">标识本次打开请求的窗口参数。</param>
		/// <param name="players">传给目标窗口的角色列表。</param>
		/// <param name="token">来源窗口的生命周期令牌。</param>
		/// <returns>本轮窗口交接结果。</returns>
		private static async UniTask<EResult> OpenAsync<T>(string winName, object data, List<PlayerInfo> players, CancellationToken token) where T : WinBase, new()
		{
			if (token.IsCancellationRequested) return EResult.Canceled;

			var ui = ModuleManager.GetModule<UIModule>();
			if (ui == null || players == null) return EResult.Failed;
			if (ui.IsLoading(winName) || ui.Get<T>() != null) return EResult.Busy;

			var account  = AccountManager.Instance;
			var previous = account.PlayerList;
			account.PlayerList = players;
			try
			{
				var win   = await ui.OpenAsync<T>(data);
				var owned = win != null && ReferenceEquals(win.UserData, data) && ReferenceEquals(ui.Get(win.SerialId), win);
				if (token.IsCancellationRequested)
				{
					if (owned) ui.CloseNow(win);
					return EResult.Canceled;
				}

				if (owned) return EResult.Opened;
				FuLogger.LogWarning($"目标窗口打开失败，窗口名称：{winName}");
			}
			catch (Exception e)
			{
				if (token.IsCancellationRequested) return EResult.Canceled;
				FuLogger.LogError($"目标窗口打开异常，窗口名称：{winName}，原因：{e.Message}");
			}

			if (!token.IsCancellationRequested && ReferenceEquals(account.PlayerList, players)) account.PlayerList = previous;
			return EResult.Failed;
		}
	}
}

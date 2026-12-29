using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using AOT.Framework.ModuleSetting.Runtime;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Network
{
	/// <summary>
	/// 只从网关目录选择开放区服。按环境和网关地址分别保存上次选择。
	/// </summary>
	internal static class ServerSelection
	{
		/// <summary>
		/// 选区记录按环境和网关隔离。
		/// </summary>
		private const string SELECTED_PREFS_PREFIX = "FuFramework.Server.Selected.";

		/// <summary>
		/// 网关下发的区服，按 Sort、Id 排序。
		/// </summary>
		private static readonly List<GatewayZone> sr_servers = new();

		/// <summary>
		/// 当前选中的服务器。
		/// </summary>
		private static GatewayZone s_selectedServer;

		/// <summary>
		/// 本次启动的环境编号。
		/// </summary>
		private static string s_activeCategory = string.Empty;

		/// <summary>
		/// 当前网关的全部区服，包含维护和离线区。
		/// </summary>
		internal static IReadOnlyList<GatewayZone> Servers => sr_servers;

		/// <summary>
		/// 当前选中服务器编号；无可用服务器时为 0。
		/// </summary>
		internal static int SelectedServerId => s_selectedServer != null ? s_selectedServer.Id : 0;

		/// <summary>
		/// 当前选中的服务器；无可用服务器时为 null。
		/// </summary>
		internal static GatewayZone SelectedServer => s_selectedServer;

		/// <summary>
		/// 当前选中服务器的 HTTP 接口根地址；无可用服务器时为空串。
		/// </summary>
		internal static string HttpApiUrl => s_selectedServer != null ? s_selectedServer.HttpApiUrl : string.Empty;

		/// <summary>
		/// 启动或热重启时读取网关入口。登录窗打开后才向网关请求目录。
		/// </summary>
		internal static void Initialize()
		{
			Reset();
			var setting = GameSetting.Instance;
			s_activeCategory = setting.ActiveServerCategory;
			GatewaySession.Initialize(setting);
		}

		/// <summary>
		/// 仅保存区服编号，不保存账号和令牌。
		/// </summary>
		private static string SelectionKey => SELECTED_PREFS_PREFIX + s_activeCategory + GatewaySession.Root;

		/// <summary>
		/// 打开登录窗口时刷新网关目录。查询失败后保持无选服状态，禁止退回本地直连。
		/// </summary>
		/// <param name="token">登录窗口生命周期。</param>
		/// <returns>加载、校验并选择开放区服的任务。</returns>
		internal static async UniTask RefreshDirectoryAsync(CancellationToken token)
		{
			token.ThrowIfCancellationRequested();
			GatewaySession.ClearCredentials();
			sr_servers.Clear();
			s_selectedServer = null;

			var servers = await GatewaySession.LoadServersAsync(token);
			token.ThrowIfCancellationRequested();
			if (servers.Count == 0) return;
			servers.Sort(CompareServer);
			GatewayZone defaultServer = null;
			GatewayZone firstOpen     = null;
			foreach (var server in servers)
			{
				if (CanLogin(server)) firstOpen ??= server;
				if (!server.IsDefault) continue;
				if (defaultServer != null) throw new InvalidOperationException("区服目录中存在多个默认服。");
				defaultServer = server;
			}

			sr_servers.AddRange(servers);
			// 上次手选的区服可能已维护或下线，只在本次开放的区服中恢复。
			var previous = Find(PlayerPrefs.GetInt(SelectionKey, 0));
			if (CanLogin(previous)) s_selectedServer = previous;
			else s_selectedServer = CanLogin(defaultServer) ? defaultServer : firstOpen;
		}

		/// <summary>
		/// 维护和离线区服仅展示，不参与默认选择或手动切换。
		/// </summary>
		/// <param name="server">候选服务器。</param>
		/// <returns>是否允许登录该区服。</returns>
		internal static bool CanLogin(GatewayZone server) => server != null && !string.IsNullOrEmpty(server.HttpApiUrl);

		/// <summary>
		/// 切换到当前目录中的开放区服，并记住玩家的选择。
		/// </summary>
		/// <param name="id">服务器编号。</param>
		/// <returns>是否切换成功。</returns>
		internal static bool TrySelectServer(int id)
		{
			var server = Find(id);
			if (!CanLogin(server)) return false;

			if (server != s_selectedServer) GatewaySession.ClearCredentials();
			s_selectedServer = server;
			PlayerPrefs.SetInt(SelectionKey, id);
			PlayerPrefs.Save();
			return true;
		}

		/// <summary>
		/// 清除登录凭证和当前区服，避免热重启后复用上一环境的入口。
		/// </summary>
		internal static void Reset()
		{
			GatewaySession.Reset();
			sr_servers.Clear();
			s_selectedServer = null;
			s_activeCategory = string.Empty;
		}

		/// <summary>
		/// 在本次目录中查找区服。
		/// </summary>
		/// <param name="id">区服编号。</param>
		/// <returns>对应区服，找不到时返回 null。</returns>
		private static GatewayZone Find(int id)
		{
			for (var i = 0; i < sr_servers.Count; i++)
			{
				if (sr_servers[i].Id == id) return sr_servers[i];
			}

			return null;
		}

		/// <summary>
		/// 服务器排序：先 Sort，再 Id。
		/// </summary>
		/// <param name="x">左项。</param>
		/// <param name="y">右项。</param>
		/// <returns>比较结果。</returns>
		private static int CompareServer(GatewayZone x, GatewayZone y)
		{
			var bySort = x.Sort.CompareTo(y.Sort);
			return bySort != 0 ? bySort : x.Id.CompareTo(y.Id);
		}
	}
}

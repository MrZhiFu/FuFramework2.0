using System;
using System.Collections.Generic;
using AOT.Framework.Core.Log;
using AOT.Framework.ModuleSetting.Runtime;
using Hotfix.Framework.Config;
using Hotfix.Framework.Core;
using Hotfix.Game.Config;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Network
{
	/// <summary>
	/// 游戏侧选服服务：从 Luban 的 TbServer 表读取当前分类的服务器，
	/// 解析默认服/上次选择，并提供 HTTP 和平台长连接地址与选服入口。
	/// 由 HotfixLauncher 在配置表加载完成后调用 Initialize。
	/// </summary>
	internal static class ServerSelection
	{
		/// <summary>
		/// 选服持久化键前缀；完整键为前缀 + 分类。
		/// </summary>
		private const string SELECTED_PREFS_PREFIX = "FuFramework.Server.Selected.";

		/// <summary>
		/// 编辑器未烘焙环境配置时的默认分类。
		/// </summary>
		private const string DEFAULT_EDITOR_CATEGORY = "local";

		/// <summary>
		/// 当前分类的服务器列表（已按 Sort、Id 排序）。
		/// </summary>
		private static readonly List<Server> sr_servers = new();

		/// <summary>
		/// 当前分类的默认服。
		/// </summary>
		private static Server s_defaultServer;

		/// <summary>
		/// 当前选中的服务器。
		/// </summary>
		private static Server s_selectedServer;

		/// <summary>
		/// 当前分类。
		/// </summary>
		private static string s_activeCategory = string.Empty;

		/// <summary>
		/// 当前选服策略。
		/// </summary>
		private static EBuildSelectionPolicy s_policy = EBuildSelectionPolicy.Fixed;

		/// <summary>
		/// 当前分类的服务器列表。
		/// </summary>
		internal static IReadOnlyList<Server> Servers => sr_servers;

		/// <summary>
		/// 当前选中服务器编号；无可用服务器时为 0。
		/// </summary>
		internal static int SelectedServerId => s_selectedServer != null ? s_selectedServer.Id : 0;

		/// <summary>
		/// 当前选中的服务器；无可用服务器时为 null。
		/// </summary>
		internal static Server SelectedServer => s_selectedServer;

		/// <summary>
		/// 当前选中服务器的 HTTP 接口根地址；无可用服务器时为空串。
		/// </summary>
		internal static string HttpApiUrl => s_selectedServer != null ? s_selectedServer.HttpApiUrl : string.Empty;

		/// <summary>
		/// 当前选中服务器的长连接地址；无可用服务器时为空串。
		/// </summary>
		internal static string TcpSocketUrl => s_selectedServer != null ? s_selectedServer.TcpSocketUrl : string.Empty;

		/// <summary>
		/// 当前选服策略。
		/// </summary>
		internal static EBuildSelectionPolicy SelectionPolicy => s_policy;

		/// <summary>
		/// 当前分类。
		/// </summary>
		internal static string ActiveCategory => s_activeCategory;

		/// <summary>
		/// 初始化/重建选服状态；配置表重新加载或热重启时调用。
		/// </summary>
		internal static void Initialize()
		{
			Reset();

			var configModule = ModuleManager.GetModule<ConfigModule>();
			var table = configModule != null ? configModule.GetConfig<TbServer>() : null;
			if (table == null)
				throw new InvalidOperationException("[ServerSelection] 找不到服务器配置表 TbServer。");

			var category = GameSetting.Instance != null ? GameSetting.Instance.ActiveServerCategory : string.Empty;
			if (string.IsNullOrEmpty(category))
			{
#if UNITY_EDITOR
				category = DEFAULT_EDITOR_CATEGORY;
#else
				throw new InvalidOperationException("[ServerSelection] 启动环境配置缺失：ActiveCategory 为空。");
#endif
			}

			if (!Enum.TryParse<EServerCategory>(category, true, out var activeCategory) ||
			    !Enum.IsDefined(typeof(EServerCategory), activeCategory))
			{
				throw new InvalidOperationException($"[ServerSelection] 未知服务器分类：{category}");
			}

			s_activeCategory = category;
			s_policy = ResolvePolicy();

			for (var i = 0; i < table.Count; i++)
			{
				var server = table[i];
				if (server.Category == activeCategory)
					sr_servers.Add(server);
			}

			sr_servers.Sort(CompareServer);

			var defaultCount = 0;
			for (var i = 0; i < sr_servers.Count; i++)
			{
				var server = sr_servers[i];
				if (!server.IsDefault) continue;
				s_defaultServer = server;
				defaultCount++;
			}

			if (sr_servers.Count == 0)
				throw new InvalidOperationException($"[ServerSelection] 分类 {category} 没有服务器。");
			if (defaultCount != 1)
				throw new InvalidOperationException($"[ServerSelection] 分类 {category} 的默认服数量为 {defaultCount}，应恰好为 1。");

			if (s_policy == EBuildSelectionPolicy.Fixed)
			{
				// 固定服策略不读取历史选择，避免分类改策略后旧 PlayerPrefs 继续生效。
				s_selectedServer = s_defaultServer;
			}
			else
			{
				var selectedId = PlayerPrefs.GetInt(SELECTED_PREFS_PREFIX + category, 0);
				s_selectedServer = Find(selectedId);
				if (s_selectedServer == null) s_selectedServer = s_defaultServer;
			}

			FuLogger.LogInfo($"[ServerSelection] 分类={category}，策略={s_policy}，服务器数={sr_servers.Count}，默认={s_defaultServer?.Name ?? "<none>"}，选中={s_selectedServer?.Name ?? "<none>"}");
		}

		/// <summary>
		/// 选中指定服务器；仅运行期可选策略下生效。
		/// </summary>
		/// <param name="id">服务器编号。</param>
		/// <returns>是否切换成功。</returns>
		internal static bool TrySelectServer(int id)
		{
			if (s_policy != EBuildSelectionPolicy.RuntimeSelectable) return false;

			var server = Find(id);
			if (server == null) return false;

			s_selectedServer = server;
			PlayerPrefs.SetInt(SELECTED_PREFS_PREFIX + s_activeCategory, id);
			PlayerPrefs.Save();
			return true;
		}

		/// <summary>
		/// 现有选服表中供原生端使用的默认游戏端口。
		/// </summary>
		private const int DEFAULT_TCP_PORT = 29100;

		/// <summary>
		/// 与默认游戏端口配套的服务端 WebSocket 监听端口。
		/// </summary>
		private const int DEFAULT_WEB_SOCKET_PORT = 29110;

		/// <summary>
		/// 登录与重连根据频道类型选择相同的游戏地址。
		/// </summary>
		/// <param name="uri">当前平台可用的地址，配置不匹配时为空。</param>
		/// <returns>当前选服项可以创建所需频道时返回真。</returns>
		internal static bool TryGetSocketUri(out Uri uri)
		{
#if UNITY_WEBGL || FORCE_ENABLE_WEB_SOCKET
			const bool useWebSocket = true;
#else
			const bool useWebSocket = false;
#endif
			var securePage = Application.absoluteURL.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
			if (TryResolveSocketUri(TcpSocketUrl, useWebSocket, securePage, out uri)) return true;

			FuLogger.LogError($"选服表的长连接地址与当前平台不匹配，服务器编号 {SelectedServerId}。");
			return false;
		}

		/// <summary>
		/// 优先保留显式指定的 WebSocket 地址和路径。旧表只转换已知的默认端口，其他端口须明确配置。
		/// </summary>
		/// <param name="address">选服表中配置的长连接地址。</param>
		/// <param name="useWebSocket">是否使用浏览器频道。</param>
		/// <param name="securePage">页面是否要求加密连接。</param>
		/// <param name="uri">符合当前频道要求的地址，失败时为空。</param>
		/// <returns>协议和端口均匹配时返回真。</returns>
		internal static bool TryResolveSocketUri(string address, bool useWebSocket, bool securePage, out Uri uri)
		{
			uri = null;
			if (!Uri.TryCreate(address, UriKind.Absolute, out var configured) ||
			    string.IsNullOrEmpty(configured.Host) || configured.Port <= 0) return false;

			if (!useWebSocket)
			{
				if (configured.Scheme != "tcp") return false;
				uri = configured;
				return true;
			}

			if (configured.Scheme == "wss" || (!securePage && configured.Scheme == "ws"))
			{
				uri = configured;
				return true;
			}

			if (configured.Scheme != "tcp" || configured.Port != DEFAULT_TCP_PORT) return false;
			var builder = new UriBuilder(configured)
			{
				Scheme = securePage ? "wss" : "ws",
				Port   = DEFAULT_WEB_SOCKET_PORT
			};
			uri = builder.Uri;
			return true;
		}

		/// <summary>
		/// 清空选服状态；热重启回滚时调用。
		/// </summary>
		internal static void Reset()
		{
			sr_servers.Clear();
			s_defaultServer = null;
			s_selectedServer = null;
			s_activeCategory = string.Empty;
			s_policy = EBuildSelectionPolicy.Fixed;
		}

		/// <summary>
		/// 解析当前选服策略：真机用烘焙策略；编辑器未烘焙时允许选服，便于调试。
		/// </summary>
		/// <returns>选服策略</returns>
		private static EBuildSelectionPolicy ResolvePolicy()
		{
			var setting = GameSetting.Instance;
			if (setting == null) return EBuildSelectionPolicy.Fixed;
			if (setting.EnvironmentConfig != null) return setting.BakedSelectionPolicy;
#if UNITY_EDITOR
			return EBuildSelectionPolicy.RuntimeSelectable;
#else
			return EBuildSelectionPolicy.Fixed;
#endif
		}

		/// <summary>
		/// 按编号查找当前分类的服务器。
		/// </summary>
		/// <param name="id">服务器编号。</param>
		/// <returns>服务器；不存在时为 null。</returns>
		private static Server Find(int id)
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
		private static int CompareServer(Server x, Server y)
		{
			var bySort = x.Sort.CompareTo(y.Sort);
			return bySort != 0 ? bySort : x.Id.CompareTo(y.Id);
		}
	}
}

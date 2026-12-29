using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.Network;
using Hotfix.Framework.Web;
using AOT.Framework.ModuleSetting.Runtime;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hotfix.Game.Network
{
	/// <summary>
	/// 网关入口及当前区服的账号会话。账号令牌只驻留内存，入场票据只交给当次拨号。
	/// </summary>
	internal static class GatewaySession
	{
		/// <summary>
		/// 规范化的网关入口。缺失或无效时禁止发送请求。
		/// </summary>
		internal static string Root { get; private set; }

		/// <summary>
		/// 当前账号和区服绑定的令牌。
		/// </summary>
		internal static string AccessToken { get; private set; }

		/// <summary>
		/// 使用包内网关，仅编辑器和开发包允许通过进程环境变量覆盖地址。
		/// </summary>
		/// <param name="setting">启动时确定的环境配置。</param>
		internal static void Initialize(GameSetting setting)
		{
			var value = setting.GatewayRoot;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
			const bool development = true;
			value = Environment.GetEnvironmentVariable("FU_DIRECTORY_URL") ?? value;
#else
			const bool development = false;
#endif
			if (EnvironmentConfig.TryNormalizeGatewayRoot(value, setting.ActiveServerCategory, development, out var root))
				Root = root;
		}

		/// <summary>
		/// 热重启或环境切换时清空所有凭证。
		/// </summary>
		internal static void Reset()
		{
			Root = null;
			ClearCredentials();
		}

		/// <summary>
		/// 换区、重新登录或登出时立即作废旧账号凭证。
		/// </summary>
		internal static void ClearCredentials() => AccessToken = null;

		/// <summary>
		/// 保存网关签发的账号令牌，拒绝缺少令牌的响应。
		/// </summary>
		/// <param name="accessToken">登录响应中的令牌。</param>
		internal static void AcceptLogin(string accessToken)
		{
			ClearCredentials();
			if (string.IsNullOrWhiteSpace(accessToken)) throw new UnauthorizedAccessException("网关未签发账号凭证。");
			AccessToken = accessToken;
		}

		/// <summary>
		/// 读取当前平台的区服，不信任跨域返回地址，防止转发登录凭证。
		/// </summary>
		/// <param name="token">登录窗口生命周期。</param>
		/// <returns>校验后的区服列表。</returns>
		internal static async UniTask<List<GatewayZone>> LoadServersAsync(CancellationToken token)
		{
			if (Root == null) throw new InvalidOperationException("网关入口未配置或地址无效。");
			var directory = await RequestJsonAsync("/directory", null, token);
			if (directory["zones"] is not JArray zones) throw new InvalidOperationException("区服目录格式无效。");

			var servers = new List<GatewayZone>(zones.Count);
			var ids = new HashSet<int>();
			foreach (var zone in zones)
			{
				var status = (string)zone["status"];
				var id = (int)zone["id"];
				var name = (string)zone["name"];
				var url = Root + "/zones/" + id.ToString(CultureInfo.InvariantCulture);
				if (id <= 0 || !ids.Add(id) || string.IsNullOrWhiteSpace(name) ||
				    !Uri.TryCreate((string)zone["httpUrl"], UriKind.Absolute, out var endpoint) ||
				    !IsCleanAddress(endpoint) || endpoint.AbsoluteUri != url)
					throw new InvalidOperationException("区服编号、名称或接口地址无效。");

				// 关闭的区服保留显示顺序，但不提供可用于登录的地址。
				if (status == "open")
				{
					GetSocketAddress(zone);
				}
				else
				{
					name += status == "maintenance" ? "（维护中）" : "（离线）";
					url = string.Empty;
				}

				servers.Add(new GatewayZone(id, name, url, (bool?)zone["isDefault"] ?? false, (int?)zone["sort"] ?? 0));
			}

			return servers;
		}

		/// <summary>
		/// 账号、角色列表与创建角色走同一条私密请求链，换区后丢弃晚到的响应。
		/// </summary>
		/// <param name="requestName">协议名。</param>
		/// <param name="request">请求消息。</param>
		/// <param name="token">调用窗口生命周期。</param>
		/// <typeparam name="T">响应消息类型。</typeparam>
		/// <returns>当前区服返回的消息。</returns>
		internal static async UniTask<T> PostAsync<T>(string requestName, MessageObject request, CancellationToken token)
			where T : MessageObject, IResponseMessage
		{
			var server = ServerSelection.SelectedServer ?? throw new InvalidOperationException("尚未选择服务器。");
			var web = ModuleManager.GetModule<WebModule>();
			var result = await web.PostPrivateAsync<T>(GameApiUrl.Combine(requestName), request, token);
			token.ThrowIfCancellationRequested();
			if (!ReferenceEquals(server, ServerSelection.SelectedServer)) throw new OperationCanceledException();
			return result;
		}

		/// <summary>
		/// 每次拨号前现取绑定区服、角色的票据，退避重试也不能复用。
		/// </summary>
		/// <param name="playerId">本次登录的角色编号。</param>
		/// <param name="token">选角窗口或重连事务的令牌。</param>
		/// <returns>当前拨号地址及一次性票据。</returns>
		internal static async UniTask<(Uri Address, string Ticket)> GetEntryAsync(long playerId, CancellationToken token)
		{
			token.ThrowIfCancellationRequested();
			var accessToken = AccessToken;
			var zoneId = ServerSelection.SelectedServerId;
			if (zoneId <= 0 || playerId <= 0 || string.IsNullOrEmpty(accessToken)) throw new UnauthorizedAccessException();

			// JSON 角色编号按字符串发送，避免经过 JavaScript 时丢失 64 位精度。
			var body = new JObject
			{
				["zoneId"] = zoneId,
				["roleId"] = playerId.ToString(CultureInfo.InvariantCulture),
				["accessToken"] = accessToken
			};
			var result = await RequestJsonAsync("/ticket", body, token);
			if (accessToken != AccessToken || zoneId != ServerSelection.SelectedServerId) throw new OperationCanceledException();
			var ticket = (string)result["ticket"];
			if (string.IsNullOrWhiteSpace(ticket)) throw new UnauthorizedAccessException("未取得入场票据。");
			return (GetSocketAddress(result), ticket);
		}

		/// <summary>
		/// 入口和票据均不接受附带凭证、查询或片段的地址。
		/// </summary>
		/// <param name="address">待验证地址。</param>
		/// <returns>仅包含主机、端口和路径时为真。</returns>
		private static bool IsCleanAddress(Uri address)
			=> address.UserInfo.Length == 0 && address.Query.Length == 0 && address.Fragment.Length == 0;

		/// <summary>
		/// 浏览器走显式 WS 地址并保留路径，HTTPS 站点只接受 WSS。
		/// </summary>
		/// <param name="data">目录中的区服或换票响应。</param>
		/// <returns>适配当前频道的地址。</returns>
		private static Uri GetSocketAddress(JToken data)
		{
			var secure = Root.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
			             Application.absoluteURL.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
#if !UNITY_WEBGL && !FORCE_ENABLE_WEB_SOCKET
			// 本地调试沿用 TCP。HTTPS 入口的原生客户端也必须走 WSS，不允许明文降级。
			if (!secure && Uri.TryCreate((string)data["socketUrl"], UriKind.Absolute, out var tcp) &&
			    tcp.Scheme == "tcp" && tcp.Host.Length > 0 && tcp.Port > 0 && IsCleanAddress(tcp)) return tcp;
#endif
			if (Uri.TryCreate((string)data["wsUrl"], UriKind.Absolute, out var uri) && uri.Host.Length > 0 && uri.Port > 0 &&
			    IsCleanAddress(uri) && (uri.Scheme == "wss" || !secure && uri.Scheme == "ws")) return uri;
			throw new InvalidOperationException("网关长连接地址与当前平台不兼容。");
		}

		/// <summary>
		/// 发送目录或换票请求，解析失败时隐藏原始响应正文。
		/// </summary>
		/// <param name="path">网关固定路径。</param>
		/// <param name="body">请求体，目录查询传空。</param>
		/// <param name="token">调用方生命周期。</param>
		/// <returns>服务端返回的对象。</returns>
		internal static async UniTask<JObject> RequestJsonAsync(string path, JObject body, CancellationToken token)
		{
			var bytes = body == null ? null : Encoding.UTF8.GetBytes(body.ToString(Formatting.None));
			var web = ModuleManager.GetModule<WebModule>();
			var result = await web.SendPrivateAsync(Root + path, bytes, "application/json", token);
			token.ThrowIfCancellationRequested();
			try
			{
				return JObject.Parse(Encoding.UTF8.GetString(result));
			}
			catch (JsonException)
			{
				throw new InvalidOperationException("网关响应格式错误。");
			}
		}
	}
}

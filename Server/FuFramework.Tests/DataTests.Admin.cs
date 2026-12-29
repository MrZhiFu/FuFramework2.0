using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Core.Actors;
using FuFramework.Proto.Proto;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 用真实的 HTTP、角色队列和临时数据库验证管理接口。
/// </summary>
public static partial class DataTests
{
	/// <summary>
	/// 临时游戏服切换本机开发与令牌校验模式时使用的环境变量名。
	/// </summary>
	private const string ADMIN_TOKEN_VARIABLE = "FU_GAME_ADMIN_TOKEN";

	/// <summary>
	/// 角色查询与工单变更共用的相对路径。
	/// </summary>
	private const string ADMIN_PLAYER_PATH = "req_admin_player";

	/// <summary>
	/// 从旧发奖场景的 15 件库存开始，验证令牌隔离、资料变更和跨角色卸载的幂等重放。
	/// </summary>
	/// <param name="setting">本机临时服务配置。</param>
	/// <param name="id">已有背包的测试角色。</param>
	/// <param name="token">本轮数据库测试的超时令牌。</param>
	/// <returns>库存恢复至 15 件后完成。</returns>
	private static async ValueTask CheckAdminAsync(AppSetting setting, long id, CancellationToken token)
	{
		using var http = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false });
		http.BaseAddress = new Uri($"http://{setting.OuterIp}:{setting.HttpPort}{setting.HttpUrl}");
		var roleId = id.ToString(CultureInfo.InvariantCulture);
		var lookup = new { roleId };
		http.DefaultRequestHeaders.Add("Origin", "http://localhost");
		using (var browser = await http.PostAsJsonAsync(ADMIN_PLAYER_PATH, lookup, token))
			Check(browser.StatusCode == HttpStatusCode.Forbidden, "GM 未配置令牌时接受了带 Origin 的请求");
		http.DefaultRequestHeaders.Remove("Origin");

		var secret = Guid.NewGuid().ToString("N");
		Environment.SetEnvironmentVariable(ADMIN_TOKEN_VARIABLE, secret);
		using (var denied = await http.PostAsJsonAsync(ADMIN_PLAYER_PATH, lookup, token))
			Check(denied.StatusCode == HttpStatusCode.Forbidden, "GM 配置令牌后仍接受匿名访问");
		http.DefaultRequestHeaders.Add("X-Fu-Admin", secret);
		using (var legacy = await http.PostAsJsonAsync("req_player_send_item", lookup, token))
			Check(legacy.StatusCode == HttpStatusCode.Forbidden, "GM 令牌模式未关闭旧发奖接口");

		var original = (await PostAdminAsync(http, lookup, token)).GetProperty("data");
		Check(original.GetProperty("roleId").GetString() == roleId && !original.GetProperty("online").GetBoolean(), "GM 角色快照错误");
		var version = original.GetProperty("playerVersion").GetInt32();
		var profile = new { roleId, operationId = "profile", @operator = "qa", reason = "资料验证", version, level = 20, avatar = 3 };
		var saved = (await PostAdminAsync(http, profile, token)).GetProperty("data");
		Check(saved.GetProperty("playerVersion").GetInt32() > version, "GM 资料未更新版本");

		version = original.GetProperty("bagVersion").GetInt32();
		var grant = new { roleId, operationId = "grant", @operator = "qa", reason = "库存验证", version, itemId = ITEM_ID, delta = 2 };
		var issued = (await PostAdminAsync(http, grant, token)).GetProperty("data");
		await ActorManager.Remove(id);
		var replay = (await PostAdminAsync(http, grant, token)).GetProperty("data");
		Check(replay.GetProperty("level").GetUInt32() == 20 && replay.GetProperty("avatar").GetUInt32() == 3, "GM 资料未持久化");
		var current = replay.GetProperty("bagVersion").GetInt32();
		Check(current > version && current == issued.GetProperty("bagVersion").GetInt32() &&
		      replay.GetProperty("items").GetProperty(ITEM_ID.ToString(CultureInfo.InvariantCulture)).GetString() == "17", "GM 重放导致重复发奖");
		var stale = new { roleId, operationId = "restore", @operator = "qa", reason = "还原库存", version, itemId = ITEM_ID, delta = -2 };
		Check((await PostAdminAsync(http, stale, token)).GetProperty("code").GetInt32() == 409, "GM 接受过期版本");
		var conflict = new { roleId, operationId = "profile", @operator = "qa", reason = "还原库存", version = current, itemId = ITEM_ID, delta = -2 };
		Check((await PostAdminAsync(http, conflict, token)).GetProperty("code").GetInt32() == 409, "GM 接受跨存档复用工单");
		var restore = new { roleId, operationId = "restore", @operator = "qa", reason = "还原库存", version = current, itemId = ITEM_ID, delta = -2 };
		Check((await PostAdminAsync(http, restore, token)).GetProperty("code").GetInt32() == 0, "GM 扣减失败");
		await CheckOnlineProfileAsync(http, setting, id, token);
	}

	/// <summary>
	/// 在线调级后重放同一工单，再单独修改头像。第二帧必须是新头像，不能重复推送旧工单。
	/// </summary>
	/// <param name="http">带管理令牌的回环客户端。</param>
	/// <param name="setting">测试服的本地监听配置。</param>
	/// <param name="id">已有离线资料的角色编号。</param>
	/// <param name="token">本轮数据测试的超时令牌。</param>
	/// <returns>同一连接收到两次变更后的完整等级和头像。</returns>
	private static async ValueTask CheckOnlineProfileAsync(HttpClient http, AppSetting setting, long id, CancellationToken token)
	{
		using var client = new TcpClient();
		await client.ConnectAsync(IPAddress.Loopback, setting.InnerPort, token);
		using var stream = client.GetStream();
		await LoginRoleAsync(stream, id, token);

		var roleId  = id.ToString(CultureInfo.InvariantCulture);
		var current = (await PostAdminAsync(http, new { roleId }, token)).GetProperty("data");
		var version = current.GetProperty("playerVersion").GetInt32();
		var level   = new { roleId, operationId = "online-level", @operator = "qa", reason = "在线调级", version, level = 36 };
		var saved   = (await PostAdminAsync(http, level, token)).GetProperty("data");
		var notice  = await ReadGameFrameAsync(stream, token) as NotifyPlayerProfileChanged;
		Check(notice?.Id == id && notice.Level == 36 && notice.Avatar == 3, "GM 在线调级通知错误");

		version = saved.GetProperty("playerVersion").GetInt32();
		var replay = (await PostAdminAsync(http, level, token)).GetProperty("data");
		Check(replay.GetProperty("playerVersion").GetInt32() == version, "重复工单改变了角色资料版本");
		var avatar = new { roleId, operationId = "online-avatar", @operator = "qa", reason = "在线改头像", version, avatar = 4 };
		Check((await PostAdminAsync(http, avatar, token)).GetProperty("code").GetInt32() == 0, "GM 在线修改头像失败");
		notice = await ReadGameFrameAsync(stream, token) as NotifyPlayerProfileChanged;
		Check(notice?.Id == id && notice.Level == 36 && notice.Avatar == 4, "GM 重复推送旧资料或丢失等级");
	}

	/// <summary>
	/// 将结果与 HTTP 响应的释放时机分离。
	/// </summary>
	/// <param name="http">已经配置管理头的本机客户端。</param>
	/// <param name="body">查询或变更请求。</param>
	/// <param name="token">测试超时令牌。</param>
	/// <returns>可在释放 HTTP 响应后读取的 JSON。</returns>
	private static async ValueTask<JsonElement> PostAdminAsync(HttpClient http, object body, CancellationToken token)
	{
		using var response = await http.PostAsJsonAsync(ADMIN_PLAYER_PATH, body, JsonSerializerOptions.Default, token);
		response.EnsureSuccessStatusCode();
		using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
		return document.RootElement.Clone();
	}
}

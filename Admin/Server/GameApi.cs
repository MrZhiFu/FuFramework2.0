using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 只代理固定 Game 路由，内部凭证与原始错误都不能离开此边界。
/// </summary>
internal static class GameApi
{
	/// <summary>
	/// 热换已经在本机校验过的配置，要求游戏进程确认版本。
	/// </summary>
	/// <param name="game">目标环境。</param>
	/// <param name="version">当前实例的快照编号。</param>
	/// <param name="token">宿主停机信号。</param>
	/// <returns>游戏已确认读表。</returns>
	internal static async ValueTask ConfigAsync(Instance game, string version, CancellationToken token)
	{
		var data = await SendAsync(game, "reload", new JsonObject { ["config"] = version }, token);
		if (data?.ToString() != version) throw new ApiError(502, "游戏未确认配置版本。");
	}

	/// <summary>
	/// 禁止代理环境变量、Cookie 和重定向把私有请求转发给第三方。
	/// </summary>
	private static readonly HttpClient sr_client = new(new HttpClientHandler
	{
		UseProxy = false, UseCookies = false, AllowAutoRedirect = false
	})
	{
		Timeout = TimeSpan.FromSeconds(Limits.ACTION_SECONDS), MaxResponseContentBufferSize = Limits.RESPONSE_LIMIT
	};

	/// <summary>
	/// 发送受控请求，并区分版本冲突和服务不可用。
	/// </summary>
	/// <param name="game">目标环境。</param>
	/// <param name="action">内部固定路由。</param>
	/// <param name="body">已过滤的请求。</param>
	/// <param name="token">请求或宿主停机信号。</param>
	/// <returns>Game 返回的业务数据。</returns>
	private static async ValueTask<JsonNode?> SendAsync(Instance game, string action, JsonObject body, CancellationToken token)
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, game.Url + "/game/api/" + action);
		request.Headers.Add("X-Fu-Admin", game.Secret);
		request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
		try
		{
			using var response = await sr_client.SendAsync(request, token);
			if (!response.IsSuccessStatusCode) throw new ApiError(502, "游戏服务未接受请求。");
			var data = JsonNode.Parse(await response.Content.ReadAsByteArrayAsync(token)) as JsonObject;
			var code = data?["code"]?.GetValue<int>() ?? throw new ApiError(502, "游戏服务未返回有效状态。");
			return code switch
			{
				0 => data!["data"],
				404 => throw new ApiError(404, "目标角色不存在。"),
				409 => throw new ApiError(409, "存档版本、工单内容或工单容量冲突，请刷新核对。"),
				>= 500 and < 600 => throw new ApiError(502, "游戏处理失败，请核对当前状态。"),
				_ => throw new ApiError(400, "游戏拒绝操作，请检查角色、变更参数或库存。")
			};
		}
		catch (HttpRequestException)
		{
			throw new ApiError(502, "游戏服务不可用。");
		}
		catch (JsonException)
		{
			throw new ApiError(502, "游戏服务返回格式异常。");
		}
		catch (OperationCanceledException) when (!token.IsCancellationRequested)
		{
			throw new ApiError(504, "请求超时，请查询当前结果，重试变更须使用原工单号。");
		}
	}

	/// <summary>
	/// 启动阶段允许短时间不可达。
	/// </summary>
	/// <param name="game">目标环境。</param>
	/// <param name="token">就绪期限。</param>
	/// <returns>探活是否通过。</returns>
	internal static async ValueTask<bool> HealthyAsync(Instance game, CancellationToken token)
	{
		try
		{
			// 旧 TestHttpHandler 把对象先编码为 JSON 字符串再放入 data。
			var data = await SendAsync(game, "test", new JsonObject(), token);
			if (data is JsonValue text && text.TryGetValue<string>(out var json)) data = JsonNode.Parse(json);
			return data is JsonObject && (data["message"] ?? data["Message"])?.ToString() == "hello";
		}
		catch (ApiError)
		{
			return false;
		}
		catch (JsonException)
		{
			return false;
		}
	}

	/// <summary>
	/// 从目标 Game 获取实际生效目录，只有和暂存目录一致才算切换完成。
	/// </summary>
	/// <param name="game">目标环境。</param>
	/// <param name="directory">热更暂存名。</param>
	/// <param name="token">宿主停机信号。</param>
	/// <returns>热更确认。</returns>
	internal static async ValueTask ReloadAsync(Instance game, string directory, CancellationToken token)
	{
		var data = await SendAsync(game, "reload", new JsonObject { ["version"] = directory }, token);
		if (data?.ToString() != directory) throw new ApiError(502, "热更返回版本与预期不符。");
	}

	/// <summary>
	/// 在线列表原来返回序列化字符串，只提取两项，避免长整数经过浏览器浮点数。
	/// </summary>
	/// <param name="game">目标环境。</param>
	/// <param name="page">从零开始的页码。</param>
	/// <param name="token">请求取消信号。</param>
	/// <returns>当前页在线角色。</returns>
	internal static async ValueTask<JsonArray> OnlineAsync(Instance game, int page, CancellationToken token)
	{
		var body = new JsonObject { ["PageSize"] = Limits.PAGE_SIZE, ["PageIndex"] = page };
		var data = await SendAsync(game, "get_online_player_list", body, token);
		var rows = JsonNode.Parse(data?.ToString() ?? "[]")!.AsArray();
		var result = new JsonArray();
		foreach (var row in rows)
		{
			result.Add(new JsonObject
			{
				["roleId"] = (row?["RoleId"] ?? row?["roleId"])?.ToString(),
				["createTime"] = (row?["CreateTime"] ?? row?["createTime"])?.ToString()
			});
		}
		return result;
	}

	/// <summary>
	/// 二次验证和游戏请求使用同一条查询规则，任何额外字段都按写入处理。
	/// </summary>
	/// <param name="body">玩家操作参数。</param>
	/// <returns>是否只提交了角色编号。</returns>
	internal static bool IsPlayerQuery(JsonObject body) => body.Count == 1 && body.ContainsKey("roleId");

	/// <summary>
	/// 只放行约定字段，写入身份从已认证账户取得。
	/// </summary>
	/// <param name="game">目标环境。</param>
	/// <param name="user">当前身份。</param>
	/// <param name="action">角色查询、变更或踢线。</param>
	/// <param name="body">网页请求。</param>
	/// <param name="token">宿主停机信号。</param>
	/// <returns>最新角色快照或踢线确认。</returns>
	internal static async ValueTask<JsonNode> PlayerAsync(Instance game, Account user, string action, JsonObject body, CancellationToken token)
	{
		var id = body["roleId"]?.GetValue<string>();
		if (!long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var roleId) || roleId < 1)
			throw new ApiError(400, "角色编号必须为正整数字符串。");
		if (action == "kick")
		{
			if (!user.Writer) throw new ApiError(403, "无踢线权限。");
			await SendAsync(game, "kick_off_line_by_user_id_player", new JsonObject { ["RoleId"] = roleId }, token);
			return new JsonObject { ["ok"] = true };
		}
		if (!IsPlayerQuery(body))
		{
			if (!user.Writer) throw new ApiError(403, "无角色修改权限。");
			foreach (var item in body)
				if (item.Key is not ("roleId" or "operationId" or "reason" or "version" or "level" or "avatar" or "itemId" or "delta"))
					throw new ApiError(400, "包含不允许的字段。");
			if (string.IsNullOrWhiteSpace(body["operationId"]?.GetValue<string>()) ||
			    string.IsNullOrWhiteSpace(body["reason"]?.GetValue<string>()) || body["version"] == null)
				throw new ApiError(400, "必须填写工单号、原因和存档版本。");
			body["operator"] = user.Name;
		}
		return await SendAsync(game, "req_admin_player", body, token) ?? throw new ApiError(502, "未收到角色快照。");
	}
}

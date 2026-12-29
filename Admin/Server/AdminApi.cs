using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 同源 API。小型开发宿主串行提交写操作，避免并发覆盖网关文件或越过权限变更。
/// </summary>
internal sealed class AdminApi(Configuration config, Registry registry, Deployment deployment, Audit audit, CancellationToken stopping) : IDisposable
{
	/// <summary>
	/// 一个宿主共享一份注册表和网关配置。
	/// </summary>
	private readonly SemaphoreSlim m_gate = new(1, 1);

	/// <summary>
	/// 运维审计。
	/// </summary>
	private readonly Audit m_audit = audit;

	/// <summary>
	/// 个人设置与团队账号管理。
	/// </summary>
	private readonly AccountApi m_accounts = new(config, new IdentityStore(config, registry), audit);

	/// <summary>
	/// 同源与内容类型校验在读取表单之前进行。查询请求没有表单。
	/// </summary>
	/// <param name="request">管理接口请求。</param>
	/// <param name="token">浏览器断开信号。</param>
	/// <returns>业务参数，查询请求返回空。</returns>
	private static async ValueTask<JsonObject?> ReadBodyAsync(HttpRequest request, CancellationToken token)
	{
		if (request.Headers.Origin.Count != 0 && !string.Equals(request.Headers.Origin.ToString(),
			    $"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase))
			throw new ApiError(403, "拒绝跨源请求。");
		if (request.Headers["Sec-Fetch-Site"] == "cross-site") throw new ApiError(403, "拒绝跨站请求。");
		if (HttpMethods.IsGet(request.Method)) return null;
		if (!HttpMethods.IsPost(request.Method)) throw new ApiError(405, "不支持此方法。");
		if (request.Headers["X-Fu-Request"] != "admin") throw new ApiError(403, "缺少同源请求标记。");
		if (!request.HasJsonContentType()) throw new ApiError(415, "请提交 JSON 对象。");
		return await JsonNode.ParseAsync(request.Body, cancellationToken: token) as JsonObject ??
		       throw new ApiError(400, "请提交 JSON 对象。");
	}

	/// <summary>
	/// 认证、限制提交类型，并在进入串行区之前读取请求体，避免慢客户端阻塞其他人。
	/// </summary>
	/// <param name="request">同源请求。</param>
	/// <param name="token">浏览器断开信号。</param>
	/// <returns>允许返回给浏览器的数据。</returns>
	internal async ValueTask<JsonNode> HandleAsync(HttpRequest request, CancellationToken token)
	{
		if (request.Path == "/health" && HttpMethods.IsGet(request.Method)) return new JsonObject { ["ok"] = true };
		if (!request.Path.StartsWithSegments("/api", out var path)) throw new ApiError(404, "页面不存在。");
		var body = await ReadBodyAsync(request, token);
		var parts = (path.Value ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries);
		using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(stopping, token);
		Account user;
		await m_gate.WaitAsync(lifetime.Token);
		try
		{
			stopping.ThrowIfCancellationRequested();
			var sessions = m_accounts.Sessions;
			var setup = m_accounts.Setup;
			if (body == null && parts is ["auth", "options"]) return setup.Options(request);
			if (setup.Required) return await setup.HandleAsync(request, parts, body, m_gate, lifetime.Token);
			if (parts is ["auth", "setup" or "initialize"]) throw new ApiError(409, "管理员已完成设置，请直接登录。");
			if (body != null && parts is ["auth", "login" or "local"])
				return await sessions.LoginAsync(request, body, parts[1] == "local", m_gate, lifetime.Token);

			user = sessions.Authenticate(request, out var current);
			if (body == null && parts is ["me"]) return sessions.Profile(user, current);
			if (body != null && parts is ["auth", "logout"])
			{
				sessions.Logout(request);
				return new JsonObject();
			}
			if (sessions.MustChange(user) && (body == null || parts is not ["security", "password"]))
				throw new ApiError(403, "当前密码已泄露或过于常见，请先修改密码。");
			if (config.Production && body != null && RequiresVerification(parts, body))
			{
				sessions.VerifyAction(request, user);
			}
			if (parts is ["security", var action])
				return body == null ? m_accounts.List(user, action) :
					await m_accounts.ChangeAsync(request, user, current, action, body, m_gate, lifetime.Token);
			if (body == null) return await QueryAsync(user, parts, request.Query["page"].ToString(), token);
			if (parts is not ["source", _]) return await ExecuteAsync(user, parts, body, stopping);
		}
		finally
		{
			m_gate.Release();
		}

		return await SourceAsync(user, request, parts[1], body, lifetime.Token);
	}

	/// <summary>
	/// 登录、退出和初始化单独处理。其余提交默认需要二次验证，只放行明确的只读操作。
	/// </summary>
	/// <param name="parts">已经解析的路由。</param>
	/// <param name="body">原始业务请求。</param>
	/// <returns>是否需要验证当前操作。</returns>
	private static bool RequiresVerification(string[] parts, JsonObject body) => parts switch
	{
		["source", "refs" or "history"] => false,
		["environments", _, "player"] => !GameApi.IsPlayerQuery(body),
		_ => true
	};

	/// <summary>
	/// 构建期间释放管理锁，结束时重新核对环境归属和当前版本。
	/// </summary>
	/// <param name="user">当前操作者。</param>
	/// <param name="request">用于重新验证长任务的会话。</param>
	/// <param name="op">构建动作。</param>
	/// <param name="body">请求参数。</param>
	/// <param name="token">请求或宿主停止信号。</param>
	/// <returns>构建结果或预览。</returns>
	private async ValueTask<JsonObject> SourceAsync(Account user, HttpRequest request, string op, JsonObject body, CancellationToken token)
	{
		if (op is "refs" or "history") return await SourceBuild.RunAsync(config, user, op, body, null, token);
		if (op is not ("prepare" or "fetch" or "build")) throw new ApiError(404, "未知操作。");
		var target = op == "prepare" ? body["env"]?.GetValue<string>() ?? "" : "";
		var id = Guid.NewGuid().ToString("N");
		string? stage = null;
		await m_gate.WaitAsync(token);
		try
		{
			m_accounts.Sessions.Authenticate(request, out _);
			if (op == "prepare")
			{
				var game = Find(user, target);
				if (!game.Owns(user)) throw new ApiError(403, "无环境发布权限。");
				if (!game.Open) throw new ApiError(409, "请先启动环境并解除维护。");
				stage = Path.Combine(Directory.CreateDirectory(ConfigRelease.Home(config, game)).FullName, id);
			}
			m_audit.Add(user, target, op, "pending", body);
		}
		finally { m_gate.Release(); }

		var status = "failed";
		try
		{
			var result = await SourceBuild.RunAsync(config, user, op, body, stage, token);
			if (op == "prepare")
			{
				await m_gate.WaitAsync(token);
				try
				{
					m_accounts.Sessions.Authenticate(request, out _);
					var game = Find(user, target);
					if (!game.Open || !game.Owns(user)) throw new ApiError(409, "环境状态已变更。");
					result = ConfigRelease.Preview(config, game, id);
				}
				finally { m_gate.Release(); }
			}
			status = "success";
			return result;
		}
		finally
		{
			await m_gate.WaitAsync(stopping);
			try { m_audit.Add(user, target, op, status, body); }
			finally { m_gate.Release(); }
		}
	}

	/// <summary>
	/// 不可见的环境按不存在处理。
	/// </summary>
	/// <param name="user">当前身份。</param>
	/// <param name="id">环境编号。</param>
	/// <returns>当前用户可见的实例。</returns>
	private Instance Find(Account user, string id) =>
		registry.Games.TryGetValue(id, out var game) && game.Visible(user) ? game : throw new ApiError(404, "环境不存在或无权查看。");

	/// <summary>
	/// 查询接口按访问身份裁剪结果。
	/// </summary>
	/// <param name="user">当前身份。</param>
	/// <param name="parts">路径段。</param>
	/// <param name="page">在线列表页码。</param>
	/// <param name="token">客户端断开信号。</param>
	/// <returns>查询结果。</returns>
	private async ValueTask<JsonNode> QueryAsync(Account user, string[] parts, string page, CancellationToken token)
	{
		switch (parts)
		{
			case ["environments"]:
				var list = new JsonArray();
				foreach (var game in registry.Games.Values)
					if (game.Visible(user)) list.Add(game.View());
				return list;
			case ["audit"]:
				return m_audit.List(user, registry);
			case ["artifacts"]:
				return Files.Catalog(config.Artifacts);
			case ["environments", var id, "logs"]:
				return Find(user, id).Process.Logs();
			case ["environments", var env, "online"]:
				var target = Find(user, env);
				if (!target.Process.Ready) throw new ApiError(409, "游戏服务尚未就绪。");
				if (!int.TryParse(page.Length == 0 ? "0" : page, out var index) || index < 0 || index > int.MaxValue / Limits.PAGE_SIZE)
					throw new ApiError(400, "页码无效。");
				return await GameApi.OnlineAsync(target, index, token);
			default:
				throw new ApiError(404, "接口不存在。");
		}
	}

	/// <summary>
	/// 接受操作之后使用宿主生命周期完成发布，不受网页关闭影响。
	/// </summary>
	/// <param name="user">当前身份。</param>
	/// <param name="parts">路径段。</param>
	/// <param name="body">提交参数。</param>
	/// <param name="token">宿主停机信号。</param>
	/// <returns>操作结果。</returns>
	private async ValueTask<JsonNode> ExecuteAsync(Account user, string[] parts, JsonObject body, CancellationToken token)
	{
		var create = parts is ["environments"];
		if (!create && parts is not ["environments", _, "start" or "stop" or "restart" or "deploy" or "hotfix" or
		    "rollback" or "maintenance" or "share" or "player" or "kick" or "config" or "configRollback"]) throw new ApiError(404, "接口不存在。");
		var action = create ? "create" : parts[2];
		var id = create ? "" : parts[1];
		var result = "failed";
		m_audit.Add(user, id, action, "pending", body);
		try
		{
			var game = create ? registry.Create(user, body) : Find(user, id);
			id = game.Id;
			JsonNode response;
			if (action is "player" or "kick")
			{
				if (!game.Process.Ready) throw new ApiError(409, "游戏服务尚未就绪。");
				response = await GameApi.PlayerAsync(game, user, action, body, token);
			}
			else
			{
				if (!game.Owns(user)) throw new ApiError(403, "只有管理员和环境所有者可执行运维操作。");
				response = await deployment.ManageAsync(game, create ? "start" : action, body, token);
			}
			result = "success";
			return response;
		}
		finally
		{
			m_audit.Add(user, id, action, result, body);
		}
	}

	/// <summary>
	/// Kestrel 退出后释放串行队列。
	/// </summary>
	public void Dispose() => m_gate.Dispose();
}

using System.Net;
using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 只在后台请求队列内读写会话。浏览器只保存随机凭证。
/// </summary>
internal sealed class AdminSessions(Configuration config, IdentityStore store, Audit audit)
{
	/// <summary>
	/// 只按已知账号计数，未知账号共用一个桶。
	/// </summary>
	private readonly Dictionary<string, (DateTimeOffset Until, int Count)> m_failures = new(StringComparer.Ordinal);

	/// <summary>
	/// 隔离同一台机器上不同端口的后台。
	/// </summary>
	/// <param name="request">当前请求。</param>
	/// <returns>此服务使用的会话名称。</returns>
	private static string CookieName(HttpRequest request) => "fu_admin_" + request.HttpContext.Connection.LocalPort;

	/// <summary>
	/// 按连接和主机头同时核验本机入口。
	/// </summary>
	/// <param name="request">当前请求。</param>
	/// <returns>是否为直接连接的本机浏览器。</returns>
	internal static bool Loopback(HttpRequest request)
	{
		var connection = request.HttpContext.Connection;
		return connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip) &&
		       request.Host.Host is "127.0.0.1" or "localhost" && request.Host.Port == connection.LocalPort;
	}

	/// <summary>
	/// 消费启动器在私有目录写入的短期许可。文件名只由固定长度摘要构成。
	/// </summary>
	/// <param name="request">待核对的本机请求。</param>
	/// <param name="body">启动器签发的许可。</param>
	/// <returns>本机启动器是否完成授权。</returns>
	internal bool ConsumeLocal(HttpRequest request, JsonObject body)
	{
		if (!config.Local || !Loopback(request)) return false;
		var ticket = body["ticket"]?.GetValue<string>() ?? "";
		if (ticket.Length != Limits.SECRET_BYTES * 2) return false;
		var path = Path.Combine(config.Root, "launch-" + AdminCredentials.Digest(ticket));
		if (!File.Exists(path)) return false;
		var age = (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalSeconds;
		File.Delete(path);
		return age is >= 0 and <= Limits.LAUNCH_SECONDS;
	}

	/// <summary>
	/// 多次输错后暂时暂停密码和动态码校验。
	/// </summary>
	/// <param name="name">已知账号或空字符串。</param>
	internal void CheckLimit(string name)
	{
		if (!m_failures.TryGetValue(name, out var failed)) return;
		if (failed.Until <= DateTimeOffset.UtcNow) m_failures.Remove(name);
		else if (failed.Count >= Limits.LOGIN_ATTEMPTS) throw new ApiError(429, "尝试过多，请一分钟后再试。");
	}

	/// <summary>
	/// 记录密码或动态码验证失败。
	/// </summary>
	/// <param name="name">已知账号或空字符串。</param>
	internal void Fail(string name)
	{
		m_failures[name] = m_failures.TryGetValue(name, out var failed)
			? (failed.Until, failed.Count + 1) : (DateTimeOffset.UtcNow.AddMinutes(1), 1);
	}

	/// <summary>
	/// 只接受本机一次性许可或账号密码。已绑定验证器的账号还须提供未使用的动态码。
	/// </summary>
	/// <param name="request">当前请求。</param>
	/// <param name="body">认证输入。</param>
	/// <param name="local">是否通过本机启动器进入。</param>
	/// <param name="gate">当前请求已持有的管理锁。</param>
	/// <param name="token">请求断开或服务关闭信号。</param>
	/// <returns>经校验的公开身份或动态码提示。</returns>
	internal async ValueTask<JsonObject> LoginAsync(HttpRequest request, JsonObject body, bool local, SemaphoreSlim gate, CancellationToken token)
	{
		if (local && (!config.Local || !Loopback(request))) throw new ApiError(401, "本机登录未启用。");
		var name = local ? store.LocalName : body["name"]?.GetValue<string>()?.Trim() ?? "";
		var account = store.Users[name]?.AsObject();
		var key = account == null ? "" : name;
		var remember = !config.Production && body["remember"]?.GetValue<bool>() == true;
		var method = local ? "local" : "password";
		var valid = account?["enabled"]?.GetValue<bool>() == true;
		if (local)
		{
			valid &= ConsumeLocal(request, body);
		}
		else
		{
			CheckLimit(key);
			valid &= AdminCredentials.Match(name, account?["password"]?.ToString(), body["password"]?.GetValue<string>() ?? "");
			if (valid && account!["otp"]?.ToString() is { } secret)
			{
				method = "otp";
				var otp = body["code"]?.GetValue<string>() ?? "";
				if (otp.Length == 0 && !config.Production) return new JsonObject { ["challenge"] = true };
				var step = AdminCredentials.VerifyCode(secret, otp, account["last"]?.GetValue<long>() ?? 0);
				valid = step > 0;
				if (valid) account["last"] = step;
			}
			else if (config.Production) valid = false;
		}

		if (valid && config.Production)
			await ScreenLoginAsync(name, body["password"]!.GetValue<string>(), gate, token);
		if (valid) return Grant(request, name, method, remember);

		if (!local) Fail(key);
		Record(request, key, method, false);
		store.Save();
		throw new ApiError(401, local ? "本机登录已过期，请重新打开快捷方式。" : "账号、密码或动态码无效，请检查后重试。");
	}

	/// <summary>
	/// 验证密码与动态码后才查泄露库，等待期间发生账号变更时放弃签发会话。
	/// </summary>
	/// <param name="name">已验证的账号。</param>
	/// <param name="password">本次登录提交的完整密码。</param>
	/// <param name="gate">当前请求已持有的管理锁。</param>
	/// <param name="token">请求断开或服务关闭信号。</param>
	/// <returns>完成筛查并撤销风险账号的旧会话。</returns>
	private async ValueTask ScreenLoginAsync(string name, string password, SemaphoreSlim gate, CancellationToken token)
	{
		// 先保留已使用的动态码，避免并发请求或外部查询失败后再次使用。
		store.Save();
		var snapshot = store.Users[name]!.DeepClone();
		var blocked = snapshot["mustChange"]?.GetValue<bool>() == true ||
		              await ProductionPasswords.BlockedAsync(name, password, gate, token);
		token.ThrowIfCancellationRequested();
		if (!JsonNode.DeepEquals(snapshot, store.Users[name]))
			throw new ApiError(409, "登录期间账号已变更，请使用新的动态码重新登录。");
		if (!blocked) return;

		store.Users[name]!["mustChange"] = true;
		store.Revoke(name);
		store.Save();
		audit.Add(new Account(name, snapshot["role"]!.ToString()), "", "account.requireChange", "success",
			new JsonObject { ["account"] = name });
	}

	/// <summary>
	/// 成功和失败共用相同的脱敏记录。
	/// </summary>
	/// <param name="request">请求来源。</param>
	/// <param name="name">已知账号或空字符串。</param>
	/// <param name="method">认证方式。</param>
	/// <param name="valid">是否成功。</param>
	private void Record(HttpRequest request, string name, string method, bool valid)
	{
		var now = DateTimeOffset.UtcNow;
		var ip = request.HttpContext.Connection.RemoteIpAddress?.ToString();
		store.Events.Insert(0, new JsonObject
		{
			["name"] = name, ["at"] = now.ToString("O"), ["ip"] = ip, ["method"] = method, ["success"] = valid
		});
		if (store.Events.Count > Limits.HISTORY_COUNT) store.Events.RemoveAt(Limits.HISTORY_COUNT);
	}

	/// <summary>
	/// 仅在认证或首次设置完成后创建全新会话，首次管理员凭证与会话一起落盘。
	/// </summary>
	/// <param name="request">响应凭证的目标浏览器。</param>
	/// <param name="name">已验证账号。</param>
	/// <param name="method">登录方式。</param>
	/// <param name="remember">是否在受信设备保留登录。</param>
	/// <returns>已登录的公开身份。</returns>
	internal JsonObject Grant(HttpRequest request, string name, string method, bool remember)
	{
		var account = store.Users[name]!.AsObject();
		var local = method == "local";
		var now = DateTimeOffset.UtcNow;
		var ip = request.HttpContext.Connection.RemoteIpAddress?.ToString();
		Record(request, name, method, true);
		m_failures.Remove(name);
		if (request.Cookies[CookieName(request)] is { } old) store.Sessions.Remove(AdminCredentials.Digest(old));
		store.MakeRoom(name);
		var secretId = AdminCredentials.Secret();
		var end = local ? now.AddDays(Limits.LOCAL_DAYS) :
			remember ? now.AddDays(Limits.REMEMBER_DAYS) : now.AddHours(Limits.SESSION_HOURS);
		var session = new JsonObject
		{
			["id"] = Guid.NewGuid().ToString("N"), ["name"] = name, ["method"] = method,
			["at"] = now.ToString("O"), ["end"] = end.ToUnixTimeSeconds(), ["ip"] = ip
		};
		// 升级前签发的生产会话没有经过风险密码筛查，必须重新登录。
		if (config.Production) session["screened"] = true;
		store.Sessions[AdminCredentials.Digest(secretId)] = session;
		store.Save();
		request.HttpContext.Response.Cookies.Append(CookieName(request), secretId, new CookieOptions
		{
			Path = "/api/", HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = request.IsHttps,
			Expires = local || remember ? end : null
		});
		return Profile(new Account(name, account!["role"]!.ToString()), session);
	}

	/// <summary>
	/// 每次请求重新核对账号状态。其他标签页切换账号后，旧页面不能借用新身份提交操作。
	/// </summary>
	/// <param name="request">带会话的同源请求。</param>
	/// <param name="session">匹配的在线记录。</param>
	/// <returns>当前角色。</returns>
	internal Account Authenticate(HttpRequest request, out JsonObject session)
	{
		if (request.Cookies[CookieName(request)] is { } value &&
		    store.Sessions[AdminCredentials.Digest(value)] is JsonObject current &&
		    (!config.Production || current["screened"]?.GetValue<bool>() == true) &&
		    current["end"]!.GetValue<long>() > DateTimeOffset.UtcNow.ToUnixTimeSeconds() &&
		    current["name"]!.ToString() is { } name && config.Accounts.Contains(name) &&
		    (!request.Headers.TryGetValue("X-Fu-Session", out var expected) || expected == current["id"]!.ToString()))
		{
			session = current;
			return new Account(name, store.Users[name]!["role"]!.ToString());
		}
		throw new ApiError(401, "登录已过期或账号已切换，请重新登录。");
	}

	/// <summary>
	/// 返回页面展示和会话核对所需的最小信息。
	/// </summary>
	/// <param name="user">当前身份。</param>
	/// <param name="session">在线记录。</param>
	/// <returns>公开信息。</returns>
	internal JsonObject Profile(Account user, JsonObject session) => new()
	{
		["name"] = user.Name, ["role"] = user.Role, ["id"] = session["id"]!.ToString(),
		["mode"] = config.Mode, ["production"] = config.Production, ["hasPassword"] = store.Users[user.Name]!["password"] != null,
		["hasOtp"] = store.Users[user.Name]!["otp"] != null, ["passwordMin"] = config.PasswordMin,
		["mustChange"] = MustChange(user)
	};

	/// <summary>
	/// 被标记的账号只能修改密码或退出，不能通过刷新或换设备解除。
	/// </summary>
	/// <param name="user">已认证的当前账号。</param>
	/// <returns>是否必须更换密码。</returns>
	internal bool MustChange(Account user) => config.Production && store.Users[user.Name]!["mustChange"]?.GetValue<bool>() == true;

	/// <summary>
	/// 高危写入须由操作者提供未用过的动态码，和登录共用失败限制与防重放记录。
	/// </summary>
	/// <param name="request">验证码只从请求头读取，不进入业务数据或审计参数。</param>
	/// <param name="user">当前会话的操作者。</param>
	internal void VerifyAction(HttpRequest request, Account user)
	{
		CheckLimit(user.Name);
		if (!request.Headers.TryGetValue("X-Fu-Verification", out var code))
			throw new ApiError(428, "本次操作需要新的验证器动态码。");
		var account = store.Users[user.Name]!;
		var step = AdminCredentials.VerifyCode(account["otp"]?.ToString() ?? "", code.ToString(), account["last"]?.GetValue<long>() ?? 0);
		if (step == 0)
		{
			Fail(user.Name);
			audit.Add(user, "", "account.verify", "failed", new JsonObject { ["account"] = user.Name });
			throw new ApiError(403, "动态码错误、已使用或已过期，请等待验证器刷新后重试。");
		}
		account["last"] = step;
		store.Save();
	}

	/// <summary>
	/// 主动注销同时清理服务器记录和浏览器凭证。
	/// </summary>
	/// <param name="request">发起退出的请求。</param>
	internal void Logout(HttpRequest request)
	{
		store.Sessions.Remove(AdminCredentials.Digest(request.Cookies[CookieName(request)]!));
		store.Save();
		request.HttpContext.Response.Cookies.Delete(CookieName(request), new CookieOptions { Path = "/api/", Secure = request.IsHttps });
	}
}

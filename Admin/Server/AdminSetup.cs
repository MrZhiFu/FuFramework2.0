using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 初始化只允许一个受信浏览器设置管理员。临时许可与正常管理会话完全分开。
/// </summary>
internal sealed class AdminSetup
{
	/// <summary>
	/// 当前宿主的初始化策略。
	/// </summary>
	private readonly Configuration m_config;

	/// <summary>
	/// 凭证与会话共用的原子存储。
	/// </summary>
	private readonly IdentityStore m_store;

	/// <summary>
	/// 复用启动器许可、失败限制及登录会话签发。
	/// </summary>
	private readonly AdminSessions m_sessions;

	/// <summary>
	/// 仅记录操作人和结果。
	/// </summary>
	private readonly Audit m_audit;

	/// <summary>
	/// 独立宿主在私有目录交付的一次性链接摘要。
	/// </summary>
	private string? m_invitation;

	/// <summary>
	/// 受信浏览器持有的短期许可摘要。
	/// </summary>
	private string? m_grant;

	/// <summary>
	/// 链接或当前设置步骤的到期时间。
	/// </summary>
	private DateTimeOffset m_until;

	/// <summary>
	/// 正式环境验证器确认前只在内存暂存密码散列。
	/// </summary>
	private string? m_password;

	/// <summary>
	/// 等待首次动态码验证的密钥。
	/// </summary>
	private string? m_key;

	/// <summary>
	/// 完成前禁止请求进入业务路由。
	/// </summary>
	internal bool Required => m_store.NeedsSetup;

	/// <summary>
	/// 初始化独立部署时只将短期链接交给宿主文件所有者。
	/// </summary>
	/// <param name="config">当前宿主配置。</param>
	/// <param name="store">管理员身份来源。</param>
	/// <param name="sessions">登录和认证服务。</param>
	/// <param name="audit">操作审计。</param>
	internal AdminSetup(Configuration config, IdentityStore store, AdminSessions sessions, Audit audit)
	{
		m_config = config;
		m_store = store;
		m_sessions = sessions;
		m_audit = audit;
		if (config.SetupUrl == null) return;

		var ticket = AdminCredentials.Secret();
		m_invitation = AdminCredentials.Digest(ticket);
		m_until = DateTimeOffset.UtcNow.AddMinutes(Limits.SETUP_MINUTES);
		Files.Write(Path.Combine(config.Root, Limits.SETUP_FILE), new JsonObject
		{
			["url"] = $"{config.SetupUrl}#setup={ticket}", ["expires"] = m_until.ToString("O")
		});
	}

	/// <summary>
	/// 多个开发实例可在同一台机器同时运行。
	/// </summary>
	/// <param name="request">发起初始化的请求。</param>
	/// <returns>本实例专用的初始化 Cookie 名称。</returns>
	private static string CookieName(HttpRequest request) => "fu_setup_" + request.HttpContext.Connection.LocalPort;

	/// <summary>
	/// 仅接受启动器或独立宿主已授权的设备。
	/// </summary>
	/// <param name="request">当前浏览器请求。</param>
	/// <returns>是否可以提交首次密码。</returns>
	private bool Authorized(HttpRequest request) =>
		m_grant != null && DateTimeOffset.UtcNow < m_until &&
		(m_config.Local ? AdminSessions.Loopback(request) : request.IsHttps) &&
		request.Cookies[CookieName(request)] is { } value && AdminCredentials.Digest(value) == m_grant;

	/// <summary>
	/// 匿名页面仅根据服务端模式给出正确的入口提示。
	/// </summary>
	/// <param name="request">当前浏览器请求。</param>
	/// <returns>环境标识和可执行的首次设置步骤。</returns>
	internal JsonObject Options(HttpRequest request)
	{
		return Options(Required && Authorized(request));
	}

	/// <summary>
	/// 首次兑换许可和刷新设置页时返回相同的密码要求。
	/// </summary>
	/// <param name="authorized">当前设备是否已获得设置许可。</param>
	/// <returns>仅向已获许可的设备提供管理员账号。</returns>
	private JsonObject Options(bool authorized)
	{
		return new JsonObject
		{
			["mode"] = m_config.Mode, ["production"] = m_config.Production, ["needsSetup"] = Required,
			["passwordMin"] = m_config.PasswordMin, ["canSetup"] = authorized, ["name"] = authorized ? m_store.LocalName : null
		};
	}

	/// <summary>
	/// 未完成初始化时，除发放和兑换设置许可外拒绝所有操作。
	/// </summary>
	/// <param name="request">同源请求。</param>
	/// <param name="parts">接口路径段。</param>
	/// <param name="body">提交字段。</param>
	/// <param name="gate">当前请求已持有的管理锁。</param>
	/// <param name="token">请求断开或服务关闭信号。</param>
	/// <returns>下一步设置提示或完成后的登录身份。</returns>
	internal async ValueTask<JsonObject> HandleAsync(HttpRequest request, string[] parts, JsonObject? body,
		SemaphoreSlim gate, CancellationToken token)
	{
		if (body != null && parts is ["auth", "local" or "initialize"])
		{
			var valid = parts[1] == "local"
				? m_sessions.ConsumeLocal(request, body)
				: ConsumeInvitation(request, body);
			if (!valid) throw new ApiError(401, "首次设置许可无效或已过期，请重新从受信入口打开。");
			if (!m_store.Users[m_store.LocalName]!["enabled"]!.GetValue<bool>())
				throw new ApiError(403, "初始化账号已停用。");

			m_password = m_key = null;
			var grant = AdminCredentials.Secret();
			m_grant = AdminCredentials.Digest(grant);
			m_until = DateTimeOffset.UtcNow.AddMinutes(Limits.SETUP_MINUTES);
			request.HttpContext.Response.Cookies.Append(CookieName(request), grant, new CookieOptions
			{
				Path = "/api/auth/", HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = request.IsHttps, Expires = m_until
			});
			return Options(true);
		}

		if (parts is ["auth", "login"]) throw new ApiError(403, "请先完成管理员初始化。");
		if (body == null || parts is not ["auth", "setup"] || !Authorized(request))
			throw new ApiError(401, "尚未完成初始化，请从受信入口打开设置页面。");
		if (m_config.Production && body["password"] != null)
		{
			await ProductionPasswords.CheckNewAsync(m_store.LocalName, body, gate, token);
			if (!Required) throw new ApiError(409, "管理员已完成设置，请直接登录。");
			if (!Authorized(request)) throw new ApiError(401, "初始化许可已失效，请重新打开设置页面。");
		}
		return Complete(request, body);
	}

	/// <summary>
	/// 独立环境首次链接只能在当前进程消费一次。重启后旧链接自动失效。
	/// </summary>
	/// <param name="request">当前浏览器请求。</param>
	/// <param name="body">链接中的随机值。</param>
	/// <returns>是否已授权当前设备。</returns>
	private bool ConsumeInvitation(HttpRequest request, JsonObject body)
	{
		if (m_invitation == null || !request.IsHttps || DateTimeOffset.UtcNow >= m_until ||
		    AdminCredentials.Digest(body["ticket"]?.GetValue<string>() ?? "") != m_invitation) return false;
		File.Delete(Path.Combine(m_config.Root, Limits.SETUP_FILE));
		m_invitation = null;
		return true;
	}

	/// <summary>
	/// 正式环境必须实际验证动态码，不能只录入密码或只生成密钥就签发会话。
	/// </summary>
	/// <param name="request">已获初始化许可的浏览器。</param>
	/// <param name="body">新密码或验证器动态码。</param>
	/// <returns>首次验证器密钥或完成后的新会话。</returns>
	private JsonObject Complete(HttpRequest request, JsonObject body)
	{
		var name = m_store.LocalName;
		var account = m_store.Users[name]!.AsObject();
		if (body["password"] != null)
		{
			m_password = AdminCredentials.Hash(name, body["password"]!.GetValue<string>(), m_config.PasswordMin);
			if (m_config.Production)
			{
				m_key = AdminCredentials.NewKey();
				return new JsonObject { ["key"] = m_key };
			}
		}
		if (m_password == null) throw new ApiError(400, "请先设置管理员密码。");
		if (m_config.Production)
		{
			m_sessions.CheckLimit(name);
			var step = AdminCredentials.VerifyCode(m_key!, body["code"]?.GetValue<string>() ?? "", 0);
			if (step == 0)
			{
				m_sessions.Fail(name);
				throw new ApiError(400, "动态码无效，请检查验证器和设备时间。");
			}
			account["otp"] = m_key;
			account["last"] = step;
		}

		account["password"] = m_password;
		m_store.Revoke(name);
		request.HttpContext.Response.Cookies.Delete(CookieName(request), new CookieOptions { Path = "/api/auth/", Secure = request.IsHttps });
		var method = m_config.Production ? "otp" : m_config.Local ? "local" : "password";
		var profile = m_sessions.Grant(request, name, method, false);
		m_grant = m_password = m_key = null;
		m_audit.Add(new Account(name, "admin"), "", "account.setup", "success", new JsonObject { ["account"] = name });
		return profile;
	}
}

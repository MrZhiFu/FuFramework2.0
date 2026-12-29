using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 账号管理和个人安全设置。敏感字段只在创建验证器密钥时显示一次。
/// </summary>
internal sealed class AccountApi
{
	/// <summary>
	/// 当前环境。
	/// </summary>
	private readonly Configuration m_config;

	/// <summary>
	/// 账号和会话的唯一数据源。
	/// </summary>
	private readonly IdentityStore m_store;

	/// <summary>
	/// 与区服运维共用的操作审计。
	/// </summary>
	private readonly Audit m_audit;

	/// <summary>
	/// 请求认证和退出。
	/// </summary>
	internal AdminSessions Sessions { get; }

	/// <summary>
	/// 首次设置只授予设置密码与验证器的权限。
	/// </summary>
	internal AdminSetup Setup { get; }

	/// <summary>
	/// 宿主持有状态目录锁后初始化身份。
	/// </summary>
	/// <param name="config">宿主配置。</param>
	/// <param name="store">已完成迁移的身份数据。</param>
	/// <param name="audit">审计记录。</param>
	internal AccountApi(Configuration config, IdentityStore store, Audit audit)
	{
		m_config = config;
		m_store = store;
		m_audit = audit;
		Sessions = new AdminSessions(config, m_store, audit);
		Setup = new AdminSetup(config, store, Sessions, audit);
	}

	/// <summary>
	/// 账号列表仅管理员可读，个人可以查看自己的会话和登录记录。
	/// </summary>
	/// <param name="user">发起人。</param>
	/// <param name="op">查询类别。</param>
	/// <returns>经过权限裁剪的公开信息。</returns>
	internal JsonArray List(Account user, string op)
	{
		var list = new JsonArray();
		if (op == "users")
		{
			if (!user.Admin) throw new ApiError(403, "只有管理员可查看账号列表。");
			foreach (var pair in m_store.Users)
			{
				var account = pair.Value!.AsObject();
				list.Add(new JsonObject
				{
					["name"] = pair.Key, ["role"] = account["role"]!.ToString(), ["enabled"] = account["enabled"]!.GetValue<bool>(),
					["hasPassword"] = account["password"] != null, ["hasOtp"] = account["otp"] != null,
					["local"] = m_config.Local && pair.Key == m_store.LocalName
				});
			}
		}
		else if (op == "events")
		{
			foreach (var row in m_store.Events)
				if (user.Admin || row!["name"]!.ToString() == user.Name) list.Add(row!.DeepClone());
		}
		else if (op == "sessions")
		{
			m_store.Revoke(null);
			foreach (var row in m_store.Sessions)
			{
				var active = row.Value!.AsObject();
				if (!user.Admin && active["name"]!.ToString() != user.Name) continue;
				list.Insert(0, new JsonObject
				{
					["name"] = active["name"]!.ToString(), ["method"] = active["method"]!.ToString(),
					["ip"] = active["ip"]?.ToString(), ["at"] = active["at"]!.ToString(),
					["id"] = active["id"]!.ToString(), ["end"] = active["end"]!.GetValue<long>()
				});
			}
		}
		else throw new ApiError(404, "未知安全设置。");
		return list;
	}

	/// <summary>
	/// 记录操作人和目标账号，不把密码或动态码传入审计。
	/// </summary>
	/// <param name="request">用于密码查询结束后重新核实会话。</param>
	/// <param name="user">发起人。</param>
	/// <param name="session">发起操作的会话。</param>
	/// <param name="op">受支持的操作。</param>
	/// <param name="body">请求参数。</param>
	/// <param name="gate">当前请求已持有的管理锁。</param>
	/// <param name="token">请求断开或服务关闭信号。</param>
	/// <returns>是否需要重新登录或录入密钥。</returns>
	internal async ValueTask<JsonObject> ChangeAsync(HttpRequest request, Account user, JsonObject session, string op,
		JsonObject body, SemaphoreSlim gate, CancellationToken token)
	{
		if (op is not ("create" or "edit" or "reset" or "renew" or "password" or "begin" or "bind" or "revoke"))
			throw new ApiError(404, "未知账号操作。");

		var name = user.Name;
		var result = "failed";
		try
		{
			if (op is "create" or "edit" or "reset" or "renew")
			{
				if (!user.Admin) throw new ApiError(403, "只有管理员可以管理团队账号。");
				name = body["name"]?.GetValue<string>()?.Trim() ?? "";
			}
			if (m_config.Production && op is ("password" or "create" or "reset"))
			{
				await ProductionPasswords.CheckNewAsync(name, body, gate, token);
				var active = Sessions.Authenticate(request, out session);
				if (active != user) throw new ApiError(403, "账号权限已变更，请重新登录。");
			}
			JsonObject response;
			if (op == "revoke") response = Revoke(user, session, body, out name);
			else if (op is "password" or "begin" or "bind") response = Personal(user, session, op, body);
			else response = Manage(name, user.Name, op, body);
			m_store.Save();
			result = "success";
			return response;
		}
		finally
		{
			var details = new JsonObject { ["account"] = m_store.Users.ContainsKey(name) ? name : "" };
			m_audit.Add(user, "", "account." + op, result, details);
		}
	}

	/// <summary>
	/// 只能注销自己或受管理账号的会话。
	/// </summary>
	/// <param name="user">发起人。</param>
	/// <param name="session">当前会话。</param>
	/// <param name="body">公开会话编号。</param>
	/// <param name="name">目标账号。</param>
	/// <returns>当前页面是否退出。</returns>
	private JsonObject Revoke(Account user, JsonObject session, JsonObject body, out string name)
	{
		name = user.Name;
		var id = body["id"]?.GetValue<string>();
		foreach (var pair in m_store.Sessions)
		{
			if (pair.Value!["id"]!.ToString() != id) continue;
			if (!user.Admin && pair.Value["name"]!.ToString() != user.Name) break;
			name = pair.Value["name"]!.ToString();
			m_store.Sessions.Remove(pair.Key);
			return new JsonObject { ["signedOut"] = session["id"]!.ToString() == id };
		}
		throw new ApiError(404, "会话已失效或无权管理。");
	}

	/// <summary>
	/// 改密和验证器绑定均撤销旧会话。
	/// </summary>
	/// <param name="user">当前账号。</param>
	/// <param name="session">当前会话。</param>
	/// <param name="op">操作类型。</param>
	/// <param name="body">本人提交的验证信息。</param>
	/// <returns>一次性绑定信息或退出提示。</returns>
	private JsonObject Personal(Account user, JsonObject session, string op, JsonObject body)
	{
		var name = user.Name;
		var account = m_store.Users[name]!.AsObject();
		Sessions.CheckLimit(name);
		if (op == "bind")
		{
			var pending = session["pending"]?.ToString() ?? "";
			var step = AdminCredentials.VerifyCode(pending, body["code"]?.GetValue<string>() ?? "", 0);
			if (step == 0 || session["until"]!.GetValue<long>() < DateTimeOffset.UtcNow.ToUnixTimeSeconds())
			{
				Sessions.Fail(name);
				throw new ApiError(400, "动态码无效或绑定已过期。");
			}
			account["otp"] = pending;
			account["last"] = step;
		}
		else
		{
			var hash = account["password"]?.ToString();
			if (!AdminCredentials.Match(name, hash, body["current"]?.GetValue<string>() ?? ""))
			{
				Sessions.Fail(name);
				throw new ApiError(400, "当前密码不正确。");
			}
			if (op == "begin")
			{
				if (account["otp"] != null) throw new ApiError(409, "验证器已绑定。");
				var key = AdminCredentials.NewKey();
				session["pending"] = key;
				session["until"] = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds();
				return new JsonObject { ["key"] = key };
			}
			account["password"] = AdminCredentials.Hash(name, body["password"]?.GetValue<string>() ?? "", m_config.PasswordMin);
			account.Remove("mustChange");
		}
		m_store.Revoke(name);
		return new JsonObject { ["signedOut"] = true };
	}

	/// <summary>
	/// 只有其他管理员才能修改本人的角色和状态，保留本机开发入口。
	/// </summary>
	/// <param name="name">目标账号。</param>
	/// <param name="actor">操作人。</param>
	/// <param name="op">管理动作。</param>
	/// <param name="body">表单参数。</param>
	/// <returns>正式环境新账号或重置验证器时返回的一次性密钥。</returns>
	private JsonObject Manage(string name, string actor, string op, JsonObject body)
	{
		if (name == actor) throw new ApiError(409, "请从个人设置修改自己的凭证。");
		var account = m_store.Users[name]?.AsObject();
		if (op == "create")
		{
			if (account != null || name == m_store.FormerLocalName) throw new ApiError(409, "账号已存在或已保留。");
			if (name.Length is 0 or > Limits.NAME_LIMIT || name.AsSpan().IndexOfAnyExcept(
				    "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789._-") >= 0)
				throw new ApiError(400, "账号限英文、数字、点、下划线或短横线，最多 64 位。");
			account = new JsonObject { ["enabled"] = true };
		}
		else if (account == null) throw new ApiError(404, "找不到该账号。");
		if (op is "edit" or "create")
		{
			if (m_config.Local && name == m_store.LocalName) throw new ApiError(409, "请保留本机管理员。");
			var role = body["role"]?.GetValue<string>();
			if (!IdentityStore.ValidRole(role)) throw new ApiError(400, "角色无效。");
			var enabled = op == "create" || (body["enabled"]?.GetValue<bool>() ?? throw new ApiError(400, "缺少启用状态。"));
			account["role"] = role;
			account["enabled"] = enabled;
		}
		if (op is "reset" or "create")
			account["password"] = AdminCredentials.Hash(name, body["password"]?.GetValue<string>() ?? "", m_config.PasswordMin);
		if (op == "reset") account.Remove("mustChange");
		var response = new JsonObject();
		if (op == "renew" || op == "create" && m_config.Production)
		{
			var key = AdminCredentials.NewKey();
			account["otp"] = key;
			account.Remove("last");
			response["key"] = key;
		}
		if (op == "create") m_store.Users.Add(name, account);
		m_store.Revoke(name);
		return response;
	}
}

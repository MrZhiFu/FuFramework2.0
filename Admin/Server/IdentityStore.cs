using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 身份状态与区服快照分开保存。所有修改共用管理请求的串行队列。
/// </summary>
internal sealed class IdentityStore
{
	/// <summary>
	/// 共享成员校验使用的宿主配置。
	/// </summary>
	private readonly Configuration m_config;

	/// <summary>
	/// 仅服务进程所属用户可读写的状态文件。
	/// </summary>
	private readonly string m_path;

	/// <summary>
	/// 账号、会话和最近登录记录一起提交。
	/// </summary>
	private JsonObject m_state;

	/// <summary>
	/// 最初由本机启动器管理的账号。
	/// </summary>
	internal string LocalName => m_state["localName"]!.GetValue<string>();

	/// <summary>
	/// 旧账号名继续保留给历史审计，避免新成员继承原管理员记录。
	/// </summary>
	internal string? FormerLocalName => m_state["formerLocalName"]?.GetValue<string>();

	/// <summary>
	/// 以区分大小写的用户名索引。
	/// </summary>
	internal JsonObject Users => m_state["users"]!.AsObject();

	/// <summary>
	/// 以随机凭证摘要索引，页面只拿到独立的会话编号。
	/// </summary>
	internal JsonObject Sessions => m_state["sessions"]!.AsObject();

	/// <summary>
	/// 最新登录在前。
	/// </summary>
	internal JsonArray Events => m_state["events"]!.AsArray();

	/// <summary>
	/// 本机旧管理员没有密码时也必须完成首次设置。
	/// </summary>
	internal bool NeedsSetup => (m_config.Local || m_config.SetupUrl != null) && Users[LocalName]!["password"] == null;

	/// <summary>
	/// 首次在宿主取得目录锁后迁移旧名单，改用新身份文件后禁止自动重建。
	/// </summary>
	/// <param name="config">当前宿主。</param>
	/// <param name="registry">同步迁移环境归属和共享名单。</param>
	internal IdentityStore(Configuration config, Registry registry)
	{
		m_config = config;
		m_path = Path.Combine(config.Root, "identity.json");
		var file = Files.Read(config.ConfigPath);
		if (config.SetupUrl != null)
		{
			// 所有凭证验证通过后才首次写入身份文件。
			m_state = NewIdentity();
			return;
		}

		m_state = File.Exists(m_path) ? Files.Read(m_path) : Migrate(file);
		if ((m_state["mode"]?.ToString() == "production") != config.Production)
			throw new InvalidDataException("正式环境需要独立身份目录，禁止与研发或测试共用。");

		var ready = false;
		foreach (var pair in Users)
		{
			var user = pair.Value!.AsObject();
			if (!ValidRole(user["role"]!.GetValue<string>())) throw new InvalidDataException("管理账号角色无效。");
			if (user["enabled"]!.GetValue<bool>() && user["role"]!.ToString() == "admin" &&
			    user["password"] != null && user["otp"] != null) ready = true;
		}
		if (config.Production && !ready)
			throw new InvalidDataException("正式环境至少需要一个已设置密码并绑定动态码的管理员。");
		if (config.Local && Users[LocalName]?["role"]?.ToString() != "admin")
			throw new InvalidDataException("本机登录必须对应原管理员。");

		if (config.Local && LocalName == Limits.LEGACY_LOCAL_ADMIN && !Users.ContainsKey(Limits.LOCAL_ADMIN))
		{
			// 先保存环境引用，意外中断时可按旧身份重试，不会覆盖已有的同名账号。
			var oldName = LocalName;
			registry.RenameMember(oldName, Limits.LOCAL_ADMIN);
			var admin = Users[oldName]!;
			Users.Remove(oldName);
			Users.Add(Limits.LOCAL_ADMIN, admin);
			m_state["formerLocalName"] = oldName;
			m_state["localName"] = Limits.LOCAL_ADMIN;
			Revoke(oldName);
		}

		// 模式切换时禁止沿用旧会话，防止把开发登录带到正式环境。
		if (m_state["mode"]?.ToString() != config.Mode) Sessions.Clear();
		m_state["mode"] = config.Mode;
		if (NeedsSetup) Revoke(LocalName);
		Save();
		if (file.Remove("accounts")) Files.Write(config.ConfigPath, file);
	}

	/// <summary>
	/// 独立宿主不导入研发机的人员、密码或会话。
	/// </summary>
	/// <returns>等待首次设置的管理员。</returns>
	private JsonObject NewIdentity() => new()
	{
		["mode"] = m_config.Mode, ["localName"] = Limits.LOCAL_ADMIN,
		["users"] = new JsonObject
		{
			[Limits.LOCAL_ADMIN] = new JsonObject { ["role"] = "admin", ["enabled"] = true }
		},
		["sessions"] = new JsonObject(), ["events"] = new JsonArray()
	};

	/// <summary>
	/// 只迁移身份和角色，历史令牌不能作为密码。
	/// </summary>
	/// <param name="file">首次启动配置。</param>
	/// <returns>尚未设置任何密码的初始人员清单。</returns>
	private JsonObject Migrate(JsonObject file)
	{
		if (!m_config.Local || file["accounts"] is not JsonArray accounts)
			throw new InvalidDataException("未找到身份文件，请恢复备份或在受保护的本机初始化。");

		var users = new JsonObject();
		string? localName = null;
		foreach (var row in accounts)
		{
			var name = row?["name"]?.GetValue<string>();
			var role = row?["role"]?.GetValue<string>();
			if (string.IsNullOrWhiteSpace(name) || name.Length > Limits.NAME_LIMIT || name != name.Trim() || !ValidRole(role))
				throw new InvalidDataException("管理账号或角色无效。");
			users.Add(name, new JsonObject { ["role"] = role, ["enabled"] = true });
			if (role != "admin" || localName == Limits.LOCAL_ADMIN) continue;
			if (localName == null || name is Limits.LOCAL_ADMIN or Limits.LEGACY_LOCAL_ADMIN) localName = name;
		}
		return new JsonObject
		{
			["users"] = users, ["sessions"] = new JsonObject(), ["events"] = new JsonArray(),
			["localName"] = localName ?? throw new InvalidDataException("必须指定本机管理员。")
		};
	}

	/// <summary>
	/// 仅接受内置角色。
	/// </summary>
	/// <param name="role">角色标识。</param>
	/// <returns>是否可分配。</returns>
	internal static bool ValidRole(string? role) => role is "admin" or "developer" or "qa" or "design" or "viewer";

	/// <summary>
	/// 保存失败时恢复磁盘版本，以免未提交的权限在内存中生效。
	/// </summary>
	internal void Save()
	{
		try
		{
			Files.Write(m_path, m_state);
		}
		catch
		{
			m_state = m_config.SetupUrl != null && !File.Exists(m_path) ? NewIdentity() : Files.Read(m_path);
			throw;
		}
		m_config.Accounts.Clear();
		foreach (var pair in Users)
			if (pair.Value!["enabled"]!.GetValue<bool>()) m_config.Accounts.Add(pair.Key);
	}

	/// <summary>
	/// 删除失效会话或指定人员的所有会话。
	/// </summary>
	/// <param name="name">为空时只清除到期记录。</param>
	internal void Revoke(string? name)
	{
		var remove = new List<string>();
		var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
		foreach (var pair in Sessions)
			if (pair.Value!["end"]!.GetValue<long>() <= now || pair.Value["name"]!.ToString() == name)
				remove.Add(pair.Key);
		foreach (var key in remove) Sessions.Remove(key);
	}

	/// <summary>
	/// 新增设备时淘汰该账号最早的一台，防止长期积累。
	/// </summary>
	/// <param name="name">已登录账号。</param>
	internal void MakeRoom(string name)
	{
		Revoke(null);
		string? first = null;
		var count = 0;
		foreach (var pair in Sessions)
		{
			if (pair.Value!["name"]!.ToString() != name) continue;
			first ??= pair.Key;
			count++;
		}
		if (count >= Limits.MAX_SESSIONS) Sessions.Remove(first!);
	}
}

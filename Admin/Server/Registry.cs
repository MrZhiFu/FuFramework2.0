using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 单宿主的持久环境清单与网关注册。状态文件先落盘，重启时以其为准重建路由。
/// </summary>
internal sealed class Registry : IDisposable
{
	/// <summary>
	/// 启动时锁定私有状态目录。
	/// </summary>
	private readonly FileStream m_lock;

	/// <summary>
	/// 同一份网关配置只允许一个管理宿主写入。
	/// </summary>
	private readonly FileStream m_gatewayLock;

	/// <summary>
	/// 运行配置。
	/// </summary>
	private readonly Configuration m_config;

	/// <summary>
	/// 管理进程独占的状态文件。
	/// </summary>
	private readonly string m_state;

	/// <summary>
	/// 已分配的全部实例。
	/// </summary>
	internal Dictionary<string, Instance> Games { get; } = new(StringComparer.Ordinal);

	/// <summary>
	/// 加载上次确认的版本，禁止多个管理进程接管。
	/// </summary>
	/// <param name="config">运行配置。</param>
	internal Registry(Configuration config)
	{
		m_config = config;
		m_lock = File.Open(Path.Combine(config.Root, "admin.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
		m_gatewayLock = File.Open(config.GatewayConfig + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
		m_state = Path.Combine(config.Root, "instances.json");
		if (config.SetupUrl != null)
		{
			// 身份丢失时不能用空白账号接管已有实例。
			foreach (var path in Directory.EnumerateFileSystemEntries(config.Root))
				if (Path.GetFileName(path) is not ("admin.lock" or Limits.SETUP_FILE))
					throw new InvalidDataException("只能在独立的空状态目录中初始化，请勿覆盖已有环境。");
			return;
		}
		if (!File.Exists(m_state)) return;
		var state = Files.Read(m_state);
		var migrated = false;
		foreach (var row in state["instances"]!.AsArray())
		{
			var game = new Instance(row!.AsObject());
			Games.Add(game.Id, game);
			if (!game.State.ContainsKey("accessKey")) continue;

			// 先给旧路由写入实例编号，再清理状态，升级中断后可安全重试。
			Register(game, true);
			game.State.Remove("accessKey");
			migrated = true;
		}
		if (migrated) Files.Write(m_state, state);
	}

	/// <summary>
	/// 校验分享对象，禁止未知账户以及重复名称。
	/// </summary>
	/// <param name="users">输入清单。</param>
	/// <returns>可持久化的共享名单。</returns>
	internal JsonArray Members(JsonArray users)
	{
		var unique = new HashSet<string>(StringComparer.Ordinal);
		foreach (var entry in users)
		{
			var name = entry?.GetValue<string>();
			if (name == null || !m_config.Accounts.Contains(name) || !unique.Add(name))
				throw new ApiError(400, "共享账户不存在或重复。");
		}
		return users.DeepClone().AsArray();
	}

	/// <summary>
	/// 首次分配时避开现有区服、已保留端口和其他程序。
	/// </summary>
	/// <param name="user">创建者。</param>
	/// <param name="body">创建请求。</param>
	/// <returns>已注册的实例。</returns>
	internal Instance Create(Account user, JsonObject body)
	{
		if (!user.Writer) throw new ApiError(403, "无创建权限。");
		var name = body["name"]?.GetValue<string>()?.Trim();
		if (string.IsNullOrEmpty(name) || name.Length > Limits.NAME_LIMIT) throw new ApiError(400, "环境名称应为 1 到 64 字符。");
		foreach (var c in name)
			if (char.IsControl(c)) throw new ApiError(400, "环境名称不允许控制字符。");
		var version = body["version"]?.GetValue<string>() ?? "";
		Files.Release(m_config.Artifacts, version);
		var shared = Members(body["sharedWith"]?.AsArray() ?? new JsonArray());
		var zones = Files.Read(m_config.GatewayConfig)["zones"]!.AsArray();
		var reserved = new HashSet<int>();
		var ports = new HashSet<int>();
		foreach (var zone in zones)
		{
			reserved.Add(zone!["id"]!.GetValue<int>());
			ports.Add(new Uri(zone["httpUrl"]!.GetValue<string>()).Port);
			ports.Add(new Uri(zone["socketUrl"]!.GetValue<string>()).Port);
		}
		foreach (var game in Games.Values)
		{
			reserved.Add(game.Zone);
			for (var i = 0; i < Limits.PORT_COUNT; i++) ports.Add(game.Port + i);
		}
		for (var slot = 1; slot <= Limits.MAX_INSTANCES; slot++)
		{
			if (reserved.Contains(Limits.ZONE_BASE + slot)) continue;
			var port = m_config.PortBase + (slot - 1) * Limits.PORT_COUNT;
			var free = true;
			for (var i = 0; i < Limits.PORT_COUNT; i++) free &= !ports.Contains(port + i);
			if (!free || !GameProcess.Available(port)) continue;
			var created = Instance.Create(slot, port, user, name, version, shared);
			Games.Add(created.Id, created);
			Save(created);
			return created;
		}
		throw new ApiError(409, "当前宿主没有空闲区号或端口。");
	}

	/// <summary>
	/// 保存期望状态，进程丢失后可以按相同数据库和版本恢复。
	/// </summary>
	/// <param name="changed">发生更改的环境。</param>
	internal void Save(Instance changed)
	{
		changed.State["updatedAt"] = DateTimeOffset.UtcNow.ToString("O");
		SaveInstances();
		Register(changed);
	}

	/// <summary>
	/// 改名只更新当前授权，不改变部署时间、配置预览或网关路由。
	/// </summary>
	/// <param name="oldName">原账号名。</param>
	/// <param name="newName">未占用的新账号名。</param>
	internal void RenameMember(string oldName, string newName)
	{
		var changed = false;
		foreach (var game in Games.Values)
		{
			if (game.State["owner"]!.GetValue<string>() == oldName)
			{
				game.State["owner"] = newName;
				changed = true;
			}
			var members = game.State["sharedWith"]!.AsArray();
			for (var i = 0; i < members.Count; i++)
			{
				if (members[i]!.GetValue<string>() != oldName) continue;
				members[i] = newName;
				changed = true;
			}
		}
		if (changed) SaveInstances();
	}

	/// <summary>
	/// 所有实例共用一份原子写入的快照。
	/// </summary>
	private void SaveInstances()
	{
		var rows = new JsonArray();
		foreach (var game in Games.Values) rows.Add(game.State.DeepClone());
		Files.Write(m_state, new JsonObject { ["instances"] = rows });
	}

	/// <summary>
	/// 旧版托管记录尚无实例编号，仅迁移时核对原有标记，避免认领手工路由。
	/// </summary>
	/// <param name="game">当前实例。</param>
	/// <param name="zone">同区号、同内网端点的路由。</param>
	/// <returns>路由是否归属该实例。</returns>
	private static bool OwnsRoute(Instance game, JsonNode zone)
	{
		if (zone["instanceId"] != null) return zone["instanceId"]?.ToString() == game.Id;
		var legacy = game.State["accessKey"]?.ToString();
		return !string.IsNullOrEmpty(legacy) && zone["accessKey"]?.ToString() == legacy;
	}

	/// <summary>
	/// 只替换本实例的托管记录，保留手工配置的区服。
	/// </summary>
	/// <param name="game">需要同步的环境。</param>
	/// <param name="draining">运维切换时提前关闭入口。</param>
	internal void Register(Instance game, bool draining = false)
	{
		var gateway = Files.Read(m_config.GatewayConfig);
		var zones = gateway["zones"]!.AsArray();
		var index = -1;
		for (var i = 0; i < zones.Count; i++)
		{
			var zone = zones[i]!;
			if (zone["id"]!.GetValue<int>() == game.Zone)
			{
				if (index >= 0 || zone["httpUrl"]?.ToString() != game.Url || zone["socketUrl"]?.ToString() != game.SocketUrl ||
				    !OwnsRoute(game, zone))
					throw new ApiError(409, "区服编号或内网地址冲突，注册已中止。");
				index = i;
			}
		}
		var route = game.Route();
		if (draining) route["status"] = "maintenance";
		else if (game.Open) route["clientConfig"] = ConfigRelease.Publish(m_config, game);
		if (index == -1) zones.Add(route);
		else zones[index] = route;
		Files.Write(m_config.GatewayConfig, gateway);
	}

	/// <summary>
	/// 先关闭所有入口和进程，再释放状态写锁。
	/// </summary>
	public void Dispose()
	{
		foreach (var game in Games.Values)
		{
			try
			{
				Register(game, true);
			}
			catch (Exception)
			{
				Environment.ExitCode = 1;
			}
			try
			{
				game.Process.Stop();
			}
			catch (Exception)
			{
				Environment.ExitCode = 1;
			}
		}
		m_gatewayLock.Dispose();
		m_lock.Dispose();
	}
}

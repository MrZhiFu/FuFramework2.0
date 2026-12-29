using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 单个开发环境的持久信息。网页视图显式列出可见字段。
/// </summary>
internal sealed class Instance(JsonObject state)
{
	/// <summary>
	/// 原始私有状态，包含访问凭证。
	/// </summary>
	internal JsonObject State { get; } = state;

	/// <summary>
	/// 稳定环境编号。
	/// </summary>
	internal string Id => State["id"]!.GetValue<string>();

	/// <summary>
	/// 区服编号。
	/// </summary>
	internal int Zone => Limits.ZONE_BASE + Slot;

	/// <summary>
	/// 保留的实例号。
	/// </summary>
	internal int Slot => State["slot"]!.GetValue<int>();

	/// <summary>
	/// HTTP 起始端口。
	/// </summary>
	internal int Port => State["port"]!.GetValue<int>();

	/// <summary>
	/// 私有地址由宿主生成。
	/// </summary>
	internal string Url => $"http://{Limits.LOOPBACK}:{Port}";

	/// <summary>
	/// 区服内网套接字。
	/// </summary>
	internal string SocketUrl => $"tcp://{Limits.LOOPBACK}:{Port + 1}";

	/// <summary>
	/// 独立数据库名。
	/// </summary>
	internal string Database => State["database"]!.GetValue<string>();

	/// <summary>
	/// Game 内部接口鉴权。
	/// </summary>
	internal string Secret => State["secret"]!.GetValue<string>();

	/// <summary>
	/// 当前已提交版本。
	/// </summary>
	internal string Version => State["version"]!.GetValue<string>();

	/// <summary>独立热更的配置版本，base 表示随包配置。</summary>
	internal string ConfigVersion => State["configVersion"]?.ToString() ?? ConfigRelease.BASE;

	/// <summary>
	/// 目标运行状态，管理服务重启后按此恢复。
	/// </summary>
	internal bool Enabled => State["enabled"]!.GetValue<bool>();

	/// <summary>
	/// 开放状态和手动维护开关必须同时满足。
	/// </summary>
	internal bool Open => Process.Ready && !State["maintenance"]!.GetValue<bool>();

	/// <summary>
	/// 环境进程只在当前宿主存活期间有效。
	/// </summary>
	internal GameProcess Process { get; } = new();

	/// <summary>
	/// 为 Game 内部管理接口生成独立凭证。
	/// </summary>
	/// <returns>随机凭证。</returns>
	private static string NewSecret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(Limits.SECRET_BYTES));

	/// <summary>
	/// 新环境先进入维护状态，通过探活后才允许接入。
	/// </summary>
	/// <param name="slot">保留编号。</param>
	/// <param name="port">首端口。</param>
	/// <param name="user">创建人。</param>
	/// <param name="name">名称。</param>
	/// <param name="version">首次部署版本。</param>
	/// <param name="shared">初始共享列表。</param>
	/// <returns>待持久化的环境。</returns>
	internal static Instance Create(int slot, int port, Account user, string name, string version, JsonArray shared) =>
		new(new JsonObject
		{
			["id"] = $"DEV-{slot:D3}", ["slot"] = slot, ["port"] = port, ["name"] = name,
			["owner"] = user.Name, ["sharedWith"] = shared, ["enabled"] = true, ["maintenance"] = false,
			["version"] = version, ["previousVersion"] = "", ["secret"] = NewSecret(),
			["database"] = $"fu_e_{slot}_{Guid.NewGuid():N}"
		});

	/// <summary>
	/// 运维权限只属于创建者和管理员。
	/// </summary>
	/// <param name="user">当前身份。</param>
	/// <returns>是否可以部署。</returns>
	internal bool Owns(Account user) => user.Admin || (user.Writer && user.Name == State["owner"]!.GetValue<string>());

	/// <summary>
	/// 每次操作都从最新共享清单判定访问权。
	/// </summary>
	/// <param name="user">当前身份。</param>
	/// <returns>是否可见。</returns>
	internal bool Visible(Account user)
	{
		if (user.Admin || user.Name == State["owner"]!.GetValue<string>()) return true;
		foreach (var entry in State["sharedWith"]!.AsArray())
			if (entry!.GetValue<string>() == user.Name) return true;
		return false;
	}

	/// <summary>
	/// 网关只获得接入和路由所需字段。
	/// </summary>
	/// <returns>托管区服记录。</returns>
	internal JsonObject Route() => new()
	{
		["id"] = Zone, ["name"] = State["name"]!.GetValue<string>(), ["httpUrl"] = Url,
		["socketUrl"] = SocketUrl, ["status"] = Open ? "open" : "maintenance",
		["instanceId"] = Id, ["isDefault"] = false, ["sort"] = Zone
	};

	/// <summary>
	/// 排除 Game 凭证、数据库标识和内部端口。
	/// </summary>
	/// <returns>授权用户可见的环境卡片。</returns>
	internal JsonObject View() => new()
	{
		["id"] = Id, ["zoneId"] = Zone, ["name"] = State["name"]!.GetValue<string>(),
		["owner"] = State["owner"]!.GetValue<string>(), ["sharedWith"] = State["sharedWith"]!.DeepClone(),
		["version"] = Version, ["previousVersion"] = State["previousVersion"]!.GetValue<string>(),
		["updatedAt"] = State["updatedAt"]!.GetValue<string>(), ["maintenance"] = State["maintenance"]!.GetValue<bool>(),
		["programRef"] = State["programRef"]?.ToString(), ["configVersion"] = ConfigVersion, ["previousConfig"] = State["previousConfig"]?.ToString(),
		["configCommit"] = State["configCommit"]?.ToString(), ["sourceRef"] = State["sourceRef"]?.ToString(),
		["node"] = "local", ["branch"] = State["branch"]?.ToString() ?? "",
		["status"] = Process.Ready ? "running" : Enabled || Process.Alive ? "failed" : "stopped"
	};
}

using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 每次请求按会话查到的当前身份。
/// </summary>
internal sealed record Account(string Name, string Role)
{
	/// <summary>
	/// 只有管理员可访问所有租户。
	/// </summary>
	internal bool Admin => Role == "admin";

	/// <summary>
	/// 观察员只读。
	/// </summary>
	internal bool Writer => Role != "viewer";
}

/// <summary>
/// 由宿主提供的运行配置。
/// </summary>
internal sealed class Configuration
{
	/// <summary>
	/// 状态根目录。
	/// </summary>
	internal string Root { get; } = RequiredPath(Environment.GetEnvironmentVariable("FU_ADMIN_ROOT"));

	/// <summary>
	/// 外部受信构建产物目录。
	/// </summary>
	internal string Artifacts { get; }

	/// <summary>
	/// 网关与管理后端共享的私有配置文件。
	/// </summary>
	internal string GatewayConfig { get; }

	/// <summary>
	/// 仅通过子进程环境变量传递的数据库 URI。
	/// </summary>
	internal string MongoUrl { get; }

	/// <summary>
	/// 固定端口区间的起始值。
	/// </summary>
	internal int PortBase { get; }

	/// <summary>
	/// 按账户名精确匹配共享权限。
	/// </summary>
	internal HashSet<string> Accounts { get; } = new(StringComparer.Ordinal);

	/// <summary>
	/// 初次启动时从这里迁移人员名单。
	/// </summary>
	internal string ConfigPath { get; } = RequiredPath(Environment.GetEnvironmentVariable("FU_ADMIN_CONFIG"));

	/// <summary>
	/// 正式环境强制使用加密传输和动态码。
	/// </summary>
	internal bool Production { get; }

	/// <summary>
	/// 仅允许受本机启动脚本托管的开发实例接收一次性登录。
	/// </summary>
	internal bool Local { get; }

	/// <summary>
	/// 服务器确定的登录环境，网页和持久化会话使用相同标识。
	/// </summary>
	internal string Mode => Production ? "production" : Local ? "local" : "team";

	/// <summary>
	/// 设置新密码时，网页提示和服务端校验使用同一个下限。
	/// </summary>
	internal int PasswordMin => Production ? Limits.PRODUCTION_PASSWORD_MIN : Limits.PASSWORD_MIN;

	/// <summary>
	/// 仅独立环境首次部署时允许生成受保护的一次性链接。
	/// </summary>
	internal Uri? SetupUrl { get; }

	/// <summary>
	/// 拒绝相对路径，避免启动目录变动后打开错误配置。
	/// </summary>
	/// <param name="path">管理员配置的路径。</param>
	/// <returns>绝对路径。</returns>
	private static string RequiredPath(string? path)
	{
		if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
			throw new InvalidDataException("请提供绝对路径。");
		return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
	}

	/// <summary>
	/// 独立运行默认启用正式策略。开发机由受信启动脚本显式开启本机入口。
	/// </summary>
	/// <param name="initialize">是否显式请求初始化独立环境。</param>
	/// <param name="urls">宿主配置的监听地址。</param>
	internal Configuration(bool initialize, string? urls)
	{
		var file = Files.Read(ConfigPath);
		var launcher = Environment.GetEnvironmentVariable("FU_ADMIN_LOCAL") == "1";
		Production = file["production"]?.GetValue<bool>() ?? !launcher;
		Local = launcher && !Production;
		if (initialize)
		{
			if (launcher || !Uri.TryCreate(urls, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps ||
			    address.AbsolutePath != "/" || address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0 ||
			    address.Host is "0.0.0.0" or "[::]" || address.Port == 0 || urls!.Contains(';'))
				throw new InvalidDataException("初始化需要独立宿主和一个可直接访问的 HTTPS 根地址。");
			SetupUrl = address;
		}
		Artifacts = RequiredPath(file["artifacts"]?.GetValue<string>());
		GatewayConfig = RequiredPath(file["gatewayConfig"]?.GetValue<string>());
		MongoUrl = file["mongoUrl"]?.GetValue<string>() ?? throw new InvalidDataException("缺少数据库配置。");
		if (!MongoUrl.StartsWith("mongodb://", StringComparison.OrdinalIgnoreCase) &&
		    !MongoUrl.StartsWith("mongodb+srv://", StringComparison.OrdinalIgnoreCase))
			throw new InvalidDataException("数据库连接无效。");
		if ((Root + Path.DirectorySeparatorChar).StartsWith(Artifacts + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
		    (Artifacts + Path.DirectorySeparatorChar).StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
			throw new InvalidDataException("状态目录与发行目录必须相互独立。");
		PortBase = file["portBase"]?.GetValue<int>() ?? Limits.DEFAULT_PORT;
		if (PortBase < 1024 || PortBase > 65535 - Limits.MAX_INSTANCES * Limits.PORT_COUNT)
			throw new InvalidDataException("端口范围无效。");
		if (!Directory.Exists(Artifacts) || File.GetAttributes(Artifacts).HasFlag(FileAttributes.ReparsePoint) ||
		    Files.Read(GatewayConfig)["zones"] is not JsonArray)
			throw new InvalidDataException("产物目录或网关配置无效。");
		if (Directory.CreateDirectory(Root).Attributes.HasFlag(FileAttributes.ReparsePoint))
			throw new InvalidDataException("状态目录不能是链接。");
	}
}

/// <summary>
/// 允许安全返回给网页的错误。
/// </summary>
internal sealed class ApiError(int status, string message) : Exception(message)
{
	/// <summary>
	/// 标准 HTTP 状态码。
	/// </summary>
	internal int Status { get; } = status;
}

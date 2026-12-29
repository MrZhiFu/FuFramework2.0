namespace FuFramework.Admin;

/// <summary>
/// 开发环境容量、目录和进程边界。
/// </summary>
internal static class Limits
{
	/// <summary>
	/// 角色编号中的实例号只有六位，零留给独立服。
	/// </summary>
	internal const int MAX_INSTANCES = 63;

	/// <summary>
	/// 托管区服从此编号之后分配。
	/// </summary>
	internal const int ZONE_BASE = 9000;

	/// <summary>
	/// 未指定时使用的起始端口，每个环境依次分配四个端口。
	/// </summary>
	internal const int DEFAULT_PORT = 31000;

	/// <summary>
	/// 每个实例独占 HTTP、TCP、WS、APM。
	/// </summary>
	internal const int PORT_COUNT = 4;

	/// <summary>
	/// 在线角色每页上限与 Game 请求校验保持一致。
	/// </summary>
	internal const int PAGE_SIZE = 100;

	/// <summary>
	/// 环境、版本、账户与工单名称上限。
	/// </summary>
	internal const int NAME_LIMIT = 64;

	/// <summary>
	/// 禁止不受限地读取管理提交内容。
	/// </summary>
	internal const int REQUEST_LIMIT = 32 * 1024;

	/// <summary>
	/// 每次只能代理一页数据。
	/// </summary>
	internal const int RESPONSE_LIMIT = 1024 * 1024;

	/// <summary>
	/// 密钥按字节生成，返回十六进制字符串。
	/// </summary>
	internal const int SECRET_BYTES = 32;

	/// <summary>
	/// 保留最近操作的页面显示条数，磁盘保留全量审计。
	/// </summary>
	internal const int HISTORY_COUNT = 200;

	/// <summary>
	/// 等待测试服初始化的轮询次数。
	/// </summary>
	internal const int START_POLLS = 100;

	/// <summary>
	/// 启动检查间隔，单位毫秒。
	/// </summary>
	internal const int POLL_MS = 200;

	/// <summary>
	/// 回存超时禁止继续切换。
	/// </summary>
	internal const int STOP_MS = 30000;

	/// <summary>
	/// 游戏管理请求超时。
	/// </summary>
	internal const int ACTION_SECONDS = 20;

	/// <summary>
	/// 游戏入口程序集。
	/// </summary>
	internal const string LAUNCHER = "FuFramework.Launcher.dll";

	/// <summary>
	/// 热更程序集。
	/// </summary>
	internal const string HOTFIX = "FuFramework.Hotfix.dll";

	/// <summary>
	/// 子进程使用回环地址。
	/// </summary>
	internal const string LOOPBACK = "127.0.0.1";

	/// <summary>
	/// 本机开发环境的默认管理员账号。
	/// </summary>
	internal const string LOCAL_ADMIN = "admin";

	/// <summary>
	/// 仅用于识别旧版启动器创建的账号。
	/// </summary>
	internal const string LEGACY_LOCAL_ADMIN = "ops";

	/// <summary>
	/// 登录和续用的绝对期限。
	/// </summary>
	internal const int SESSION_HOURS = 8;

	/// <summary>
	/// 团队成员在受信设备上选择记住登录。
	/// </summary>
	internal const int REMEMBER_DAYS = 7;

	/// <summary>
	/// 本机开发者免重复登录的天数。
	/// </summary>
	internal const int LOCAL_DAYS = 30;

	/// <summary>
	/// 首次设置许可的有效分钟数。
	/// </summary>
	internal const int SETUP_MINUTES = 10;

	/// <summary>
	/// 仅在独立宿主显式初始化期间生成的私有链接文件。
	/// </summary>
	internal const string SETUP_FILE = "setup-link.json";

	/// <summary>
	/// 本机一次性登录文件的有效秒数。
	/// </summary>
	internal const int LAUNCH_SECONDS = 60;

	/// <summary>
	/// 同一账号最多保留的设备数量。
	/// </summary>
	internal const int MAX_SESSIONS = 10;

	/// <summary>
	/// 每分钟允许的连续认证失败次数。
	/// </summary>
	internal const int LOGIN_ATTEMPTS = 5;

	/// <summary>
	/// 本机开发和团队测试允许使用六位密码。
	/// </summary>
	internal const int PASSWORD_MIN = 6;

	/// <summary>
	/// 正式环境的密码长度要求独立于研发环境。
	/// </summary>
	internal const int PRODUCTION_PASSWORD_MIN = 12;

	/// <summary>
	/// 限制密码处理的输入长度。
	/// </summary>
	internal const int PASSWORD_MAX = 128;
}

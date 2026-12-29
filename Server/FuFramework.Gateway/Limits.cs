namespace FuFramework.Gateway;

/// <summary>
/// 网关只暴露当前客户端实际使用的接口，其余协议留在 Game 内网。
/// </summary>
internal static class Limits
{
	/// <summary>
	/// 与客户端大端帧头一致。HTTP 信封不含这个头部。
	/// </summary>
	internal const int HEADER = 14;

	/// <summary>
	/// Game 下行最大正文为 1 MiB。
	/// </summary>
	internal const int BODY_LIMIT = 1024 * 1024;

	/// <summary>
	/// 限制玩家单次上行正文，防止慢端占用大量内存。
	/// </summary>
	internal const int CLIENT_LIMIT = 64 * 1024;

	/// <summary>
	/// 低于客户端压缩阈值的首包才允许登录。
	/// </summary>
	internal const int ADMISSION_LIMIT = 512;

	/// <summary>
	/// HTTP 仅提供小型认证接口。
	/// </summary>
	internal const int REQUEST_LIMIT = 16 * 1024;

	/// <summary>
	/// 网关入口并发上限。
	/// </summary>
	internal const int MAX_CONNECTIONS = 4096;

	/// <summary>
	/// HTTP 全局每秒请求上限。
	/// </summary>
	internal const int HTTP_PER_SECOND = 1000;

	/// <summary>
	/// 单条玩家连接每秒最大帧数。
	/// </summary>
	internal const int FRAMES_PER_SECOND = 100;

	/// <summary>
	/// 每类凭证最大数量。
	/// </summary>
	internal const int MAX_KEYS = 32768;

	/// <summary>
	/// 连接认证与内部服务调用的最长等待秒数。
	/// </summary>
	internal const int AUTH_SECONDS = 12;

	/// <summary>
	/// 消息读写的空闲超时秒数。
	/// </summary>
	internal const int IDLE_SECONDS = 90;

	/// <summary>
	/// 区服快照刷新及健康探测周期。
	/// </summary>
	internal const int PROBE_SECONDS = 2;

	/// <summary>
	/// 账号访问凭证有效分钟数。
	/// </summary>
	internal const int ACCESS_MINUTES = 30;

	/// <summary>
	/// 单次入场凭证有效秒数。
	/// </summary>
	internal const int TICKET_SECONDS = 45;

	/// <summary>
	/// 凭证随机源字节数。
	/// </summary>
	internal const int KEY_BYTES = 32;

	/// <summary>
	/// 大端协议编号偏移量。
	/// </summary>
	internal const int MESSAGE_OFFSET = 10;

	/// <summary>
	/// 帧头压缩标记偏移量。
	/// </summary>
	internal const int ZIP_OFFSET = 5;

	/// <summary>
	/// 用户协议中凭证字段编号。
	/// </summary>
	internal const int AUTH_TAG = 20;

	/// <summary>
	/// 统一错误码字段编号。
	/// </summary>
	internal const int ERROR_TAG = 2047;

	/// <summary>
	/// 心跳请求编号。
	/// </summary>
	internal const int HEARTBEAT = 655370;

	/// <summary>
	/// 背包查询请求编号。
	/// </summary>
	internal const int BAG_INFO = 6553610;

	/// <summary>
	/// 使用物品请求编号。
	/// </summary>
	internal const int BAG_USE = 6553612;

	/// <summary>
	/// 移除物品请求编号。
	/// </summary>
	internal const int BAG_REMOVE = 6553616;

	/// <summary>
	/// 账号登录协议编号。
	/// </summary>
	internal const int LOGIN = 19660810;

	/// <summary>
	/// 创建角色协议编号。
	/// </summary>
	internal const int CREATE = 19660812;

	/// <summary>
	/// 查询角色协议编号。
	/// </summary>
	internal const int LIST = 19660814;

	/// <summary>
	/// 进入角色协议编号。
	/// </summary>
	internal const int ENTER = 19660816;

	/// <summary>
	/// 游戏服的二进制内容类型。
	/// </summary>
	internal const string PROTO_TYPE = "application/x-protobuf";

	/// <summary>
	/// 允许新会话进入。
	/// </summary>
	internal const string OPEN = "open";

	/// <summary>
	/// 暂停新会话，保留存量连接。
	/// </summary>
	internal const string MAINTENANCE = "maintenance";

	/// <summary>
	/// 游戏服不可用。
	/// </summary>
	internal const string OFFLINE = "offline";

	/// <summary>
	/// 固定账号入口。
	/// </summary>
	internal const string LOGIN_ENDPOINT = "req_user_login";

	/// <summary>
	/// 固定角色查询入口。
	/// </summary>
	internal const string LIST_ENDPOINT = "req_player_list";

	/// <summary>
	/// 固定建角入口。
	/// </summary>
	internal const string CREATE_ENDPOINT = "req_player_create";
}

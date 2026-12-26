using Prometheus;

// ReSharper disable once CheckNamespace
namespace FuFramework.Monitor.Player;

/// <summary>
/// 玩家监控帮助类
/// </summary>
public static class MetricsPlayerHelper
{
	/// <summary>
	/// 获取玩家列表
	/// </summary>
	public static Counter GetPlayerListCounterOptions { get; } = Metrics.CreateCounter("player_get_player_list", "获取玩家列表");

	/// <summary>
	/// 玩家角色创建数量
	/// </summary>
	public static Counter CreateCounterOptions { get; } = Metrics.CreateCounter("player_create", "玩家角色创建数量");

	/// <summary>
	/// 建角参数错误、插入失败或编号冲突的次数。
	/// </summary>
	public static Counter CreateFailureCounter { get; } = Metrics.CreateCounter("player_create_failed_total", "角色创建失败次数");

	/// <summary>
	/// 插入新角色时发现编号已被占用的次数。
	/// </summary>
	public static Counter DuplicateCreateCounter { get; } = Metrics.CreateCounter("player_create_duplicate_total", "角色编号冲突次数");

	/// <summary>
	/// 玩家角色登录
	/// </summary>
	public static Counter LoginCounterOptions { get; } = Metrics.CreateCounter("player_login", "玩家角色登录");

	/// <summary>
	/// 玩家角色心跳
	/// </summary>
	public static Counter HeartBeatCounterOptions { get; } = Metrics.CreateCounter("player_heart_beat", "玩家角色心跳");

	/// <summary>
	/// 在线玩家数量
	/// </summary>
	public static Gauge OnlineCounterOptions { get; } = Metrics.CreateGauge("player_online", "在线玩家数量");
}

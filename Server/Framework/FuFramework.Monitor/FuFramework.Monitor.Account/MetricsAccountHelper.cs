using Prometheus;

// ReSharper disable once CheckNamespace
namespace FuFramework.Monitor.Account;

/// <summary>
/// 按最终结果统计账号注册与登录，同名并发只计一次创建。
/// </summary>
public static class MetricsAccountHelper
{
	/// <summary>
	/// 通过验证的登录次数，含首次注册成功后的登录。
	/// </summary>
	public static Counter LoginCounterOptions { get; } = Metrics.CreateCounter("account_login", "账号登录成功次数");

	/// <summary>
	/// 无效请求、验证未通过或数据库失败的次数。
	/// </summary>
	public static Counter LoginFailureCounter { get; } = Metrics.CreateCounter("account_login_failed_total", "账号登录失败次数");

	/// <summary>
	/// 已确认插入的新账号数量。
	/// </summary>
	public static Counter RegisterCounterOptions { get; } = Metrics.CreateCounter("account_register", "账号注册成功次数");

	/// <summary>
	/// 两次注册竞争同一个唯一键的次数。
	/// </summary>
	public static Counter DuplicateCounter { get; } = Metrics.CreateCounter("account_register_duplicate_total", "账号注册唯一键冲突次数");
}

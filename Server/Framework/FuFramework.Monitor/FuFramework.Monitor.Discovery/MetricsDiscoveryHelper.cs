using Prometheus;

// ReSharper disable once CheckNamespace
namespace FuFramework.Monitor.Discovery;

/// <summary>
/// 汇总发现中心当前登记的服务。
/// </summary>
public static class MetricsDiscoveryHelper
{
	/// <summary>
	/// 已注册且尚未移除的服务数量。
	/// </summary>
	public static Gauge ServiceCounterOptions { get; } = Metrics.CreateGauge("service_count", "注册到发现中心的服务数量");
}

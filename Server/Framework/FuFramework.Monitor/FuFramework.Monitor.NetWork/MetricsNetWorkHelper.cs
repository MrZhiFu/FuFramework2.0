using Prometheus;

// ReSharper disable once CheckNamespace
namespace FuFramework.Monitor.NetWork;

/// <summary>
/// 统计连接数量、流量和网络异常，供指标采集服务读取。
/// </summary>
public static class MetricsNetWorkHelper
{
	/// <summary>
	/// 总连接数
	/// </summary>
	public static Counter TotalConnectionsCounter { get; } = Metrics.CreateCounter("total_connections", "总连接数");

	/// <summary>
	/// 流量平均值(bytes/s)
	/// </summary>
	public static Gauge AverageTrafficGauge { get; } = Metrics.CreateGauge("average_traffic", "流量平均值");

	/// <summary>
	/// 流量峰值(bytes/s)
	/// </summary>
	public static Gauge PeakTrafficGauge { get; } = Metrics.CreateGauge("peak_traffic", "流量峰值");

	/// <summary>
	/// 总流量(bytes)
	/// </summary>
	public static Counter TotalTrafficCounter { get; } = Metrics.CreateCounter("total_traffic", "总流量");

	/// <summary>
	/// 连接失败次数
	/// </summary>
	public static Counter ConnectionFailuresCounter { get; } = Metrics.CreateCounter("connection_failures", "连接失败次数");

	/// <summary>
	/// 连接超时次数
	/// </summary>
	public static Counter ConnectionTimeoutsCounter { get; } = Metrics.CreateCounter("connection_timeouts", "连接超时次数");

	/// <summary>
	/// 数据包错误数
	/// </summary>
	public static Counter PacketErrorsCounter { get; } = Metrics.CreateCounter("packet_errors", "数据包错误数");

	/// <summary>
	/// 丢包数
	/// </summary>
	public static Counter PacketDroppedCounter { get; } = Metrics.CreateCounter("packet_dropped", "丢包数");

	/// <summary>
	/// 连接质量指标(0-100)
	/// </summary>
	public static Gauge ConnectionQualityGauge { get; } = Metrics.CreateGauge("connection_quality", "连接质量指标");

	/// <summary>
	/// 带宽利用率(%)
	/// </summary>
	public static Gauge BandwidthUtilizationGauge { get; } = Metrics.CreateGauge("bandwidth_utilization", "带宽利用率");

	/// <summary>
	/// 数据包大小分布
	/// </summary>
	public static Histogram PacketSizeHistogram { get; } = Metrics.CreateHistogram("packet_size", "数据包大小分布");

	/// <summary>
	/// 重传率(%)
	/// </summary>
	public static Gauge RetransmissionRateGauge { get; } = Metrics.CreateGauge("retransmission_rate", "重传率");

	/// <summary>
	/// TCP重置次数
	/// </summary>
	public static Counter TcpResetCounter { get; } = Metrics.CreateCounter("tcp_reset", "TCP重置次数");

	/// <summary>
	/// DNS解析失败次数
	/// </summary>
	public static Counter DnsFailuresCounter { get; } = Metrics.CreateCounter("dns_failures", "DNS解析失败次数");

	/// <summary>
	/// Socket积压队列大小
	/// </summary>
	public static Gauge SocketBacklogGauge { get; } = Metrics.CreateGauge("socket_backlog", "Socket积压队列大小");

	/// <summary>
	/// TLS握手失败次数
	/// </summary>
	public static Counter TlsHandshakeFailuresCounter { get; } = Metrics.CreateCounter("tls_handshake_failures", "TLS握手失败次数");

	/// <summary>
	/// IPv4连接数
	/// </summary>
	public static Gauge Ipv4ConnectionsGauge { get; } = Metrics.CreateGauge("ipv4_connections", "IPv4连接数");

	/// <summary>
	/// IPv6连接数
	/// </summary>
	public static Gauge Ipv6ConnectionsGauge { get; } = Metrics.CreateGauge("ipv6_connections", "IPv6连接数");

	/// <summary>
	/// UDP错误数
	/// </summary>
	public static Counter UdpErrorsCounter { get; } = Metrics.CreateCounter("udp_errors", "UDP错误数");

	/// <summary>
	/// 总接收数据包数量
	/// </summary>
	public static Counter TotalPacketsReceivedCounter { get; } = Metrics.CreateCounter("total_packets_received", "总接收数据包数量");

	/// <summary>
	/// 总发送数据包数量
	/// </summary>
	public static Counter TotalPacketsSentCounter { get; } = Metrics.CreateCounter("total_packets_sent", "总发送数据包数量");

	/// <summary>
	/// 每分钟接收数据包数量
	/// </summary>
	public static Gauge PacketsReceivedPerMinuteGauge { get; } = Metrics.CreateGauge("packets_received_per_minute", "每分钟接收数据包数量");

	/// <summary>
	/// 每分钟发送数据包数量
	/// </summary>
	public static Gauge PacketsSentPerMinuteGauge { get; } = Metrics.CreateGauge("packets_sent_per_minute", "每分钟发送数据包数量");

	/// <summary>
	/// 总接收字节数
	/// </summary>
	public static Counter TotalBytesReceivedCounter { get; } = Metrics.CreateCounter("total_bytes_received", "总接收字节数");

	/// <summary>
	/// 总发送字节数
	/// </summary>
	public static Counter TotalBytesSentCounter { get; } = Metrics.CreateCounter("total_bytes_sent", "总发送字节数");

	/// <summary>
	/// 当前连接数
	/// </summary>
	public static Gauge CurrentConnectionsGauge { get; } = Metrics.CreateGauge("current_connections", "当前连接数");

	/// <summary>
	/// 每秒接收字节数
	/// </summary>
	public static Gauge BytesReceivedPerSecondGauge { get; } = Metrics.CreateGauge("bytes_received_per_second", "每秒接收字节数");

	/// <summary>
	/// 每秒发送字节数
	/// </summary>
	public static Gauge BytesSentPerSecondGauge { get; } = Metrics.CreateGauge("bytes_sent_per_second", "每秒发送字节数");

	/// <summary>
	/// 网络延迟
	/// </summary>
	public static Gauge NetworkLatencyGauge { get; } = Metrics.CreateGauge("network_latency", "网络延迟(毫秒)");
}

using System;
using System.Net;
using Prometheus;

// ReSharper disable once CheckNamespace
namespace FuFramework.Monitor;

/// <summary>
/// 管理独立指标端口，默认只允许本机采集。
/// </summary>
public static class MetricsHelper
{
	/// <summary>
	/// 独立端口的启动和释放必须依次完成。
	/// </summary>
	private static readonly object sr_gate = new();

	/// <summary>
	/// 当前正在运行的指标服务，停服后置空。
	/// </summary>
	private static KestrelMetricServer s_server;

	/// <summary>
	/// 停止采集服务并释放监听端口，未启动或已停止时无需处理。
	/// </summary>
	public static void Stop()
	{
		lock (sr_gate)
		{
			if (s_server == null) return;
			using var server = s_server;
			s_server = null;
			server.Stop();
		}
	}

	/// <summary>
	/// 启动独立采集服务，已有服务运行时复用当前实例。
	/// </summary>
	/// <param name="port">采集端口，零表示禁用。</param>
	public static void Start(int port = 0)
	{
		if (port == 0) return;
		if (port is < 0 or > IPEndPoint.MaxPort) throw new ArgumentOutOfRangeException(nameof(port));

		lock (sr_gate)
		{
			if (s_server != null) return;
			var server = new KestrelMetricServer(IPAddress.Loopback.ToString(), port);
			try
			{
				server.Start();
				s_server = server;
			}
			catch
			{
				server.Dispose();
				throw;
			}
		}
	}
}

using System;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Threading;
using FuFramework.Foundation.Logger;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Setting;

/// <summary>
/// 应用程序配置类
/// </summary>
public sealed class AppSetting
{
	/// <summary>
	/// 停服时取消完成信号，唤醒正在等待程序退出的调用方。
	/// </summary>
	[JsonIgnore]
	public readonly TaskCompletionSource<bool> AppExitSource = new();

	/// <summary>
	/// 当前实例是否已完成启动。
	/// </summary>
	private bool m_appRunning;

	/// <summary>
	/// 由应用拥有，停服时通知仍在执行的请求。
	/// </summary>
	private readonly CancellationTokenSource m_shutdownIssuer = new();

	/// <summary>
	/// 停止接收请求时取消。最终存档使用数据库服务自身的生命周期令牌。
	/// </summary>
	[JsonIgnore]
	public CancellationToken ShutdownToken => m_shutdownIssuer.Token;

	/// <summary>
	/// 服务角色，修改时同步更新显示名称。
	/// </summary>
	private EServerType m_serverType;

	/// <summary>
	/// 等待应用退出的信号，停服时进入取消状态。
	/// </summary>
	[JsonIgnore]
	public Task<bool> AppExitToken => AppExitSource.Task;

	/// <summary>
	/// 应用程序启动时间
	/// </summary>
	public DateTime LaunchTime { get; set; }

	/// <summary>
	/// 获取或设置应用程序是否正在运行
	/// </summary>
	[JsonIgnore]
	public bool AppRunning
	{
		get
		{
			return m_appRunning;
		}
		set
		{
			lock (AppExitSource)
			{
				if (AppExitSource.Task.IsCanceled)
				{
					if (value)
					{
						LogHelper.Error("AppRunning已经被设置为退出，不能再次开启...");
					}
					m_appRunning = false;
					return;
				}
				m_appRunning = value;
				if (!value && !AppExitSource.Task.IsCompleted)
				{
					LogHelper.Info("停止接受新请求");
					AppExitSource.TrySetCanceled();
					m_shutdownIssuer.Cancel();
				}
			}
		}
	}

	/// <summary>
	/// 获取或设置服务器类型
	/// </summary>
	public EServerType ServerType
	{
		get
		{
			return m_serverType;
		}
		set
		{
			m_serverType = value;
			ServerName = value.ToString();
		}
	}

	/// <summary>
	/// 是否启用指标收集功能,需要IsOpenTelemetry为true时有效
	/// <para>用于收集和监控应用程序的性能指标数据</para>
	/// <para>默认值为false</para>
	/// </summary>
	public bool IsOpenTelemetryMetrics { get; set; }

	/// <summary>
	/// 是否启用分布式追踪功能,需要IsOpenTelemetry为true时有效
	/// <para>用于跟踪和分析分布式系统中的请求流程</para>
	/// <para>默认值为false</para>
	/// </summary>
	public bool IsOpenTelemetryTracing { get; set; }

	/// <summary>
	/// 是否启用OpenTelemetry遥测功能
	/// <para>OpenTelemetry是一个开源的可观测性框架</para>
	/// <para>启用后可以统一管理指标、追踪和日志等可观测性数据</para>
	/// <para>默认值为false</para>
	/// </summary>
	public bool IsOpenTelemetry { get; set; }

	/// <summary>
	/// 是否是Debug打印日志模式,默认值为false
	/// </summary>
	public bool IsDebug { get; set; }

	/// <summary>
	/// 是否打印超时日志。
	/// </summary>
	public bool IsMonitorTimeOut { get; set; }

	/// <summary>
	/// 处理器超时时间，单位为秒。
	/// </summary>
	public int MonitorTimeOutSeconds { get; set; }

	/// <summary>
	/// 网络发送等待超时时间，单位为秒。
	/// </summary>
	public int NetWorkSendTimeOutSeconds { get; set; }

	/// <summary>
	/// 是否打印发送数据,只有在IsDebug为true时有效,默认值为false
	/// </summary>
	public bool IsDebugSend { get; set; }

	/// <summary>
	/// 是否打印发送的心跳数据,只有在IsDebugSend为true时有效,默认值为false
	/// </summary>
	public bool IsDebugSendHeartBeat { get; set; }

	/// <summary>
	/// 是否打印接收数据,只有在IsDebug为true时有效,默认值为false
	/// </summary>
	public bool IsDebugReceive { get; set; }

	/// <summary>
	/// 是否打印接收的心跳数据,只有在IsDebugReceive为true时有效,默认值为false
	/// </summary>
	public bool IsDebugReceiveHeartBeat { get; set; }

	/// <summary>
	/// 服务器ID
	/// </summary>
	public int ServerId { get; set; }

	/// <summary>
	/// 服务器实例ID
	/// </summary>
	public long ServerInstanceId { get; set; }

	/// <summary>
	/// 服务器名称
	/// </summary>
	public string ServerName { get; set; }

	/// <summary>
	/// 标记名称
	/// </summary>
	public string TagName { get; set; }

	/// <summary>
	/// 保存数据的时间间隔（毫秒）
	/// </summary>
	public int SaveDataInterval { get; set; } = GlobalConst.SaveIntervalInMilliSeconds;

	/// <summary>
	/// 内部IP地址
	/// </summary>
	public string InnerIp { get; set; }

	/// <summary>
	/// 内部端口
	/// </summary>
	public ushort InnerPort { get; set; }

	/// <summary>
	/// 外部IP地址
	/// </summary>
	public string OuterIp { get; set; }

	/// <summary>
	/// 外部端口
	/// </summary>
	public ushort OuterPort { get; set; }

	/// <summary>
	/// HTTP地址
	/// </summary>
	public string HttpUrl { get; set; }

	/// <summary>
	/// HTTP 是否是开发模式
	/// </summary>
	public bool HttpIsDevelopment { get; set; }

	/// <summary>
	/// HTTP端口
	/// </summary>
	public ushort HttpPort { get; set; }

	/// <summary>
	/// HTTPS端口
	/// </summary>
	public ushort HttpsPort { get; set; }

	/// <summary>
	/// WebSocket端口
	/// </summary>
	public ushort WsPort { get; set; }

	/// <summary>
	/// WebSocket加密端口
	/// </summary>
	public ushort WssPort { get; set; }

	/// <summary>
	/// Wss使用的证书路径
	/// </summary>
	public string WssCertFilePath { get; set; }

	/// <summary>
	/// 数据库地址
	/// </summary>
	public string DataBaseUrl { get; set; }

	/// <summary>
	/// 数据库名称
	/// </summary>
	public string DataBaseName { get; set; }

	/// <summary>
	/// 语言
	/// </summary>
	public string Language { get; set; }

	/// <summary>
	/// 数据中心
	/// </summary>
	public string DataCenter { get; set; }

	/// <summary>
	/// 发现中心地址
	/// </summary>
	public string DiscoveryCenterIp { get; set; }

	/// <summary>
	/// 发现中心端口
	/// </summary>
	public ushort DiscoveryCenterPort { get; set; }

	/// <summary>
	/// 数据库服务连接地址
	/// </summary>
	public string DBIp { get; set; }

	/// <summary>
	/// 数据库服务连接端口
	/// </summary>
	public ushort DBPort { get; set; }

	/// <summary>
	/// SDK类型
	/// </summary>
	public int SDKType { get; set; }

	/// <summary>
	/// 应用性能监控端口
	/// </summary>
	public ushort APMPort { get; set; }

	/// <summary>
	/// 最大客户端数量
	/// </summary>
	public int MaxClientCount { get; set; } = 3000;

	/// <summary>
	/// 游戏逻辑服务器的处理最小模块ID
	/// </summary>
	public short MinModuleId { get; set; }

	/// <summary>
	/// 游戏逻辑服务器的处理最大模块ID
	/// </summary>
	public short MaxModuleId { get; set; }

	/// <summary>
	/// 创建配置时记录本机启动时间。
	/// </summary>
	public AppSetting()
	{
		LaunchTime = DateTime.Now;
	}

	/// <summary>
	/// 判断指定的服务ID是否为本地服务
	/// </summary>
	/// <param name="serverId">服务ID</param>
	/// <returns>返回是否是本地服务</returns>
	public bool IsLocal(int serverId)
	{
		return serverId == ServerId;
	}

	/// <summary>
	/// 只显示运维所需的非敏感字段。
	/// </summary>
	/// <returns>不包含凭据的配置摘要。</returns>
	public override string ToString()
	{
		return $"类型={ServerType} 服号={ServerId} 实例={ServerInstanceId} TCP={InnerPort} HTTP={HttpPort} WS={WsPort} 慢消息监控={IsMonitorTimeOut} 阈值秒={MonitorTimeOutSeconds}";
	}

	/// <summary>
	/// 生成启动和停服使用的安全摘要。
	/// </summary>
	/// <returns>不包含凭据的配置摘要。</returns>
	public string ToFormatString()
	{
		return ToString();
	}
}

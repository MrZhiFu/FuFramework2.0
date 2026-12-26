using System;
using CommandLine;
using FuFramework.Utility.Extensions;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.StartUp.Options;

/// <summary>
/// 启动参数
/// </summary>
public sealed class LauncherOptions
{
	/// <summary>
	/// 服务器类型
	/// </summary>
	[Option("ServerType", HelpText = "服务器类型，省略时使用配置文件")]
	public string ServerType { get; set; }

	/// <summary>
	/// APM监控端口
	/// </summary>
	[Option("APMPort", HelpText = "APM监控端口")]
	public ushort APMPort { get; set; }

	/// <summary>
	/// 是否启用指标收集功能,需要IsOpenTelemetry为true时有效
	/// <para>用于收集和监控应用程序的性能指标数据</para>
	/// <para>默认值为false</para>
	/// </summary>
	[Option("IsOpenTelemetryMetrics", Default = false, HelpText = "是否启用指标收集，需要先启用 IsOpenTelemetry，默认关闭")]
	public bool IsOpenTelemetryMetrics { get; set; }

	/// <summary>
	/// 是否启用分布式追踪功能,需要IsOpenTelemetry为true时有效
	/// <para>用于跟踪和分析分布式系统中的请求流程</para>
	/// <para>默认值为false</para>
	/// </summary>
	[Option("IsOpenTelemetryTracing", Default = false, HelpText = "是否启用分布式追踪功能,需要 IsOpenTelemetry为true时有效,默认值为false")]
	public bool IsOpenTelemetryTracing { get; set; }

	/// <summary>
	/// 是否启用OpenTelemetry遥测功能
	/// <para>OpenTelemetry是一个开源的可观测性框架</para>
	/// <para>启用后可以统一管理指标、追踪和日志等可观测性数据</para>
	/// <para>默认值为false</para>
	/// </summary>
	[Option("IsOpenTelemetry", Default = false, HelpText = "是否启用OpenTelemetry遥测功能,默认值为false")]
	public bool IsOpenTelemetry { get; set; }

	/// <summary>
	/// 是否监控打印超时日志
	/// </summary>
	[Option("IsMonitorMessageTimeOut", Default = false, HelpText = "是否打印超时日志,默认值为false")]
	public bool IsMonitorMessageTimeOut { get; set; }

	/// <summary>
	/// 监控处理器超时时间（秒）,默认值为1秒，只有IsMonitorMessageTimeOut为true时有效
	/// </summary>
	[Option("MonitorMessageTimeOutSeconds", Default = 1, HelpText = "处理器超时时间（秒）,默认值为1秒，只有IsMonitorMessageTimeOut为true时有效")]
	public int MonitorMessageTimeOutSeconds { get; set; }

	/// <summary>
	/// 网络发送等待超时时间（秒）,默认值为5秒
	/// </summary>
	[Option("NetWorkSendTimeOutSeconds", Default = 5, HelpText = "网络发送等待超时时间（秒）,默认值为5秒,最小值为1秒")]
	public int NetWorkSendTimeOutSeconds { get; set; }

	/// <summary>
	/// 是否是Debug打印日志模式,默认值为false
	/// </summary>
	[Option("IsDebug", Default = false, HelpText = "是否是Debug打印日志模式,默认值为false")]
	public bool IsDebug { get; set; }

	/// <summary>
	/// 是否打印发送数据,只有在IsDebug为true时有效,默认值为false
	/// </summary>
	[Option("IsDebugSend", Default = false, HelpText = "是否打印发送数据,只有在IsDebug为true时有效,默认值为false")]
	public bool IsDebugSend { get; set; }

	/// <summary>
	/// 是否打印发送的心跳数据,只有在IsDebugSend为true时有效,默认值为false
	/// </summary>
	[Option("IsDebugSendHeartBeat", Default = false, HelpText = "是否打印发送的心跳数据,只有在IsDebugSend为true时有效,默认值为false")]
	public bool IsDebugSendHeartBeat { get; set; }

	/// <summary>
	/// 是否打印接收数据,只有在IsDebug为true时有效,默认值为false
	/// </summary>
	[Option("IsDebugReceive", Default = false, HelpText = "是否打印接收数据,只有在IsDebug为true时有效,默认值为false")]
	public bool IsDebugReceive { get; set; }

	/// <summary>
	/// 是否打印接收的心跳数据,只有在IsDebugReceive为true时有效,默认值为false
	/// </summary>
	[Option("IsDebugReceiveHeartBeat", Default = false, HelpText = "是否打印接收的心跳数据,只有在IsDebugReceive为true时有效,默认值为false")]
	public bool IsDebugReceiveHeartBeat { get; set; }

	/// <summary>
	/// 服务器ID
	/// </summary>
	[Option("ServerId", HelpText = "服务器ID")]
	public int ServerId { get; set; }

	/// <summary>
	/// 服务器实例ID
	/// </summary>
	[Option("ServerInstanceId", HelpText = "服务器实例ID")]
	public long ServerInstanceId { get; set; }

	/// <summary>
	/// 保存数据间隔,单位毫秒,默认300秒(5分钟),最小值为5秒(5000毫秒)
	/// </summary>
	[Option("SaveDataInterval", Default = 300000, HelpText = "保存数据间隔,单位毫秒,默认300秒(5分钟),最小值为5秒(5000毫秒)")]
	public int SaveDataInterval { get; set; }

	/// <summary>
	/// 内部IP
	/// </summary>
	[Option("InnerIp", Default = "0.0.0.0", HelpText = "内部IP")]
	public string InnerIp { get; set; }

	/// <summary>
	/// 内部端口
	/// </summary>
	[Option("InnerPort", HelpText = "内部端口")]
	public ushort InnerPort { get; set; }

	/// <summary>
	/// 外部IP
	/// </summary>
	[Option("OuterIp", Default = "0.0.0.0", HelpText = "外部IP")]
	public string OuterIp { get; set; }

	/// <summary>
	/// 外部端口
	/// </summary>
	[Option("OuterPort", HelpText = "外部端口")]
	public ushort OuterPort { get; set; }

	/// <summary>
	/// API接口根路径,必须以/开头和以/结尾,默认为[/game/api/]
	/// </summary>
	[Option("HttpUrl", Default = "/game/api/", HelpText = "API接口根路径,必须以/开头和以/结尾,默认为[/game/api/]")]
	public string HttpUrl { get; set; }

	/// <summary>
	/// HTTP 是否是开发模式,当是开发模式的时候将会启用Swagger
	/// </summary>
	[Option("HttpIsDevelopment", Default = false, HelpText = "HTTP 是否是开发模式,当是开发模式的时候将会启用Swagger")]
	public bool HttpIsDevelopment { get; set; }

	/// <summary>
	/// HTTP 端口
	/// </summary>
	[Option("HttpPort", Default = (ushort)28080, HelpText = "HTTP 端口")]
	public ushort HttpPort { get; set; }

	/// <summary>
	/// HTTPS 端口
	/// </summary>
	[Option("HttpsPort", HelpText = "HTTPS 端口")]
	public ushort HttpsPort { get; set; }

	/// <summary>
	/// WebSocket 端口
	/// </summary>
	[Option("WsPort", HelpText = "WebSocket 端口")]
	public ushort WsPort { get; set; }

	/// <summary>
	/// 游戏逻辑服务器的处理最小模块ID
	/// </summary>
	[Option("MinModuleId", HelpText = "游戏逻辑服务器的处理最小模块ID")]
	public short MinModuleId { get; set; }

	/// <summary>
	/// 游戏逻辑服务器的处理最大模块ID
	/// </summary>
	[Option("MaxModuleId", HelpText = "游戏逻辑服务器的处理最大模块ID")]
	public short MaxModuleId { get; set; }

	/// <summary>
	/// WebSocket 加密端口
	/// </summary>
	[Option("WssPort", HelpText = "WebSocket 加密端口")]
	public ushort WssPort { get; set; }

	/// <summary>
	/// Wss 使用的证书路径
	/// </summary>
	[Option("WssCertFilePath", HelpText = "Wss 使用的证书路径")]
	public string WssCertFilePath { get; set; }

	/// <summary>
	/// 数据库 地址
	/// </summary>
	[Option("DataBaseUrl", HelpText = "数据库 地址")]
	public string DataBaseUrl { get; set; }

	/// <summary>
	/// 数据库名称
	/// </summary>
	[Option("DataBaseName", HelpText = "数据库名称")]
	public string DataBaseName { get; set; }

	/// <summary>
	/// 语言
	/// </summary>
	[Option("Language", HelpText = "语言")]
	public string Language { get; set; }

	/// <summary>
	/// 数据中心
	/// </summary>
	[Option("DataCenter", HelpText = "数据中心")]
	public string DataCenter { get; set; }

	/// <summary>
	/// 发现中心地址
	/// </summary>
	[Option("DiscoveryCenterIp", HelpText = "发现中心地址")]
	public string DiscoveryCenterIp { get; set; }

	/// <summary>
	/// 发现中心端口
	/// </summary>
	[Option("DiscoveryCenterPort", HelpText = "发现中心端口")]
	public ushort DiscoveryCenterPort { get; set; }

	/// <summary>
	/// 数据库服务连接地址
	/// </summary>
	[Option("DBIp", HelpText = "数据库服务连接地址")]
	public string DBIp { get; set; }

	/// <summary>
	/// 数据库服务连接端口
	/// </summary>
	[Option("DBPort", HelpText = "数据库服务连接端口")]
	public ushort DBPort { get; set; }

	/// <summary>
	/// 标签名称
	/// </summary>
	[Option("TagName", Default = "", HelpText = "标签名称")]
	public string TagName { get; set; }

	/// <summary>
	/// 检查APM 监控端口是否在允许的监听范围内。
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">APM 监控端口小于 10001。</exception>
	public void CheckApmPort() => CheckPort(APMPort, nameof(APMPort));

	/// <summary>
	/// 校验命令行指定的服务器编号。
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">服号低于最小值或超过最大值。</exception>
	public void CheckServerId()
	{
		if (ServerId is < GlobalConst.MinServerId or > GlobalConst.MaxServerId)
		{
			throw new ArgumentOutOfRangeException(nameof(ServerId), ServerId, $"[LauncherOptions] 服号必须在 {GlobalConst.MinServerId} 到 {GlobalConst.MaxServerId} 之间。");
		}
	}

	/// <summary>
	/// 检查是否已指定内部 IP 地址。
	/// </summary>
	/// <exception cref="ArgumentNullException">内部 IP 地址为空或只含空白字符。</exception>
	public void CheckInnerIp() => CheckRequired(InnerIp, nameof(InnerIp));

	/// <summary>
	/// 检查内部端口是否在允许的监听范围内。
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">内部端口小于 10001。</exception>
	public void CheckInnerPort() => CheckPort(InnerPort, nameof(InnerPort));

	/// <summary>
	/// 检查是否已指定外部 IP 地址。
	/// </summary>
	/// <exception cref="ArgumentNullException">外部 IP 地址为空或只含空白字符。</exception>
	public void CheckOuterIp() => CheckRequired(OuterIp, nameof(OuterIp));

	/// <summary>
	/// 检查外部端口是否在允许的监听范围内。
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">外部端口小于 10001。</exception>
	public void CheckOuterPort() => CheckPort(OuterPort, nameof(OuterPort));

	/// <summary>
	/// 检查 HTTP 接口根路径是否完整。
	/// </summary>
	/// <exception cref="ArgumentNullException">根路径为空或只含空白字符。</exception>
	/// <exception cref="ArgumentException">根路径的开头或结尾缺少斜杠。</exception>
	public void CheckHttpUrl()
	{
		CheckRequired(HttpUrl, nameof(HttpUrl));
		if (!HttpUrl.StartsWith('/') || !HttpUrl.EndsWith('/'))
		{
			throw new ArgumentException("[LauncherOptions] HTTP 接口根路径必须以斜杠开头和结尾。", nameof(HttpUrl));
		}
	}

	/// <summary>
	/// 检查HTTP 端口是否在允许的监听范围内。
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">HTTP 端口小于 10001。</exception>
	public void CheckHttpPort() => CheckPort(HttpPort, nameof(HttpPort));

	/// <summary>
	/// 检查HTTPS 端口是否在允许的监听范围内。
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">HTTPS 端口小于 10001。</exception>
	public void CheckHttpsPort() => CheckPort(HttpsPort, nameof(HttpsPort));

	/// <summary>
	/// 检查WebSocket 端口是否在允许的监听范围内。
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">WebSocket 端口小于 10001。</exception>
	public void CheckWsPort() => CheckPort(WsPort, nameof(WsPort));

	/// <summary>
	/// 检查游戏逻辑服务器处理的最小模块编号。
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">模块编号不在 1 到 32756 之间。</exception>
	public void CheckMinModuleId() => CheckModuleId(MinModuleId, nameof(MinModuleId));

	/// <summary>
	/// 检查游戏逻辑服务器处理的最大模块编号。
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">模块编号不在 1 到 32756 之间。</exception>
	public void CheckMaxModuleId() => CheckModuleId(MaxModuleId, nameof(MaxModuleId));

	/// <summary>
	/// 检查加密 WebSocket 端口是否在允许的监听范围内。
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">加密 WebSocket 端口小于 10001。</exception>
	public void CheckWssPort() => CheckPort(WssPort, nameof(WssPort));

	/// <summary>
	/// 检查是否已指定加密 WebSocket 的证书路径。
	/// </summary>
	/// <exception cref="ArgumentNullException">加密 WebSocket 的证书路径为空或只含空白字符。</exception>
	public void CheckWssCertFilePath() => CheckRequired(WssCertFilePath, nameof(WssCertFilePath));

	/// <summary>
	/// 检查是否已指定数据库地址。
	/// </summary>
	/// <exception cref="ArgumentNullException">数据库地址为空或只含空白字符。</exception>
	public void CheckDataBaseUrl() => CheckRequired(DataBaseUrl, nameof(DataBaseUrl));

	/// <summary>
	/// 检查是否已指定数据库名称。
	/// </summary>
	/// <exception cref="ArgumentNullException">数据库名称为空或只含空白字符。</exception>
	public void CheckDataBaseName() => CheckRequired(DataBaseName, nameof(DataBaseName));

	/// <summary>
	/// 检查是否已指定发现中心地址。
	/// </summary>
	/// <exception cref="ArgumentNullException">发现中心地址为空或只含空白字符。</exception>
	public void CheckDiscoveryCenterIp() => CheckRequired(DiscoveryCenterIp, nameof(DiscoveryCenterIp));

	/// <summary>
	/// 检查发现中心端口是否在允许的监听范围内。
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">发现中心端口小于 10001。</exception>
	public void CheckDiscoveryCenterPort() => CheckPort(DiscoveryCenterPort, nameof(DiscoveryCenterPort));

	/// <summary>
	/// 检查是否已指定数据库服务连接地址。
	/// </summary>
	/// <exception cref="ArgumentNullException">数据库服务连接地址为空或只含空白字符。</exception>
	public void CheckDbIp() => CheckRequired(DBIp, nameof(DBIp));

	/// <summary>
	/// 检查数据库服务连接端口是否在允许的监听范围内。
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">数据库服务连接端口小于 10001。</exception>
	public void CheckDbPort() => CheckPort(DBPort, nameof(DBPort));

	/// <summary>
	/// 端口类型已限制上界为 65535，这里仅校验项目约定的下界。
	/// </summary>
	/// <param name="port">待检查的端口号。</param>
	/// <param name="optionName">端口对应的启动参数名。</param>
	private static void CheckPort(ushort port, string optionName)
	{
		const ushort MIN_PORT = 10001;
		if (port < MIN_PORT)
		{
			throw new ArgumentOutOfRangeException(optionName, port, $"[LauncherOptions] 端口必须在 {MIN_PORT} 到 {ushort.MaxValue} 之间。");
		}
	}

	/// <summary>
	/// 模块范围的两个端点沿用相同的启动限制。
	/// </summary>
	/// <param name="moduleId">最小或最大模块编号。</param>
	/// <param name="optionName">模块编号对应的启动参数名。</param>
	private static void CheckModuleId(short moduleId, string optionName)
	{
		const short MAX_MODULE_ID = 32756;
		if (moduleId is <= 0 or > MAX_MODULE_ID)
		{
			throw new ArgumentOutOfRangeException(optionName, moduleId, $"[LauncherOptions] 模块编号必须在 1 到 {MAX_MODULE_ID} 之间。");
		}
	}

	/// <summary>
	/// 检查角色启动所需的文本参数，异常中只指出参数名。
	/// </summary>
	/// <param name="value">待检查的地址、路径或名称。</param>
	/// <param name="optionName">缺少内容时要报告的启动参数名。</param>
	private static void CheckRequired(string value, string optionName)
	{
		if (value.IsNullOrEmptyOrWhiteSpace())
		{
			throw new ArgumentNullException(optionName, "[LauncherOptions] 必填参数不能为空或只包含空白字符。");
		}
	}
}

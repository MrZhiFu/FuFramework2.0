using System;
using System.Buffers;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Foundation.Logger;
using FuFramework.NetWork;
using FuFramework.NetWork.Abstractions;
using FuFramework.NetWork.HTTP;
using FuFramework.NetWork.Message;
using FuFramework.StartUp.Abstractions;
using FuFramework.SuperSocket.Connection;
using FuFramework.SuperSocket.Primitives;
using FuFramework.SuperSocket.Server;
using FuFramework.SuperSocket.Server.Abstractions;
using FuFramework.SuperSocket.Server.Abstractions.Session;
using FuFramework.SuperSocket.Server.Host;
using FuFramework.SuperSocket.WebSocket;
using FuFramework.SuperSocket.WebSocket.Server;
using FuFramework.Utility;
using FuFramework.Utility.Extensions;
using FuFramework.Utility.Setting;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
#if FU_OPENTELEMETRY
using Grafana.OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
#endif

// ReSharper disable once CheckNamespace
namespace FuFramework.StartUp;

/// <summary>
/// 统一管理 TCP、WebSocket 和 HTTP 的监听与关闭。
/// </summary>
public abstract partial class AppStartUpBase : IAppStartUp
{
	/// <summary>
	/// 容纳同时完成握手、正在等待宿主接收的连接，不影响已登录人数上限。
	/// </summary>
	private const int LISTEN_BACKLOG = 128;

	/// <summary>
	/// 应用退出
	/// </summary>
	protected readonly TaskCompletionSource<string> AppExitSource = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

	/// <summary>
	/// TCP 与 WebSocket 共用的监听宿主。
	/// </summary>
	private IHost m_gameServer;

	/// <summary>
	/// 独立的 HTTP 宿主，须与游戏监听一起关闭。
	/// </summary>
	private WebApplication m_httpServer;

	/// <summary>
	/// 服务器类型
	/// </summary>
	public EServerType ServerType { get; private set; }

	/// <summary>
	/// 配置信息
	/// </summary>
	public AppSetting Setting { get; protected set; }

	/// <summary>
	/// 应用退出
	/// </summary>
	public Task<string> AppExitToken => AppExitSource.Task;

	/// <summary>
	/// 初始化
	/// </summary>
	/// <param name="serverType">服务器类型</param>
	/// <param name="setting">配置信息对象</param>
	/// <param name="args">参数</param>
	/// <returns>配置通过初始化后返回真。</returns>
	public bool Init(EServerType serverType, AppSetting setting, string[] args = null)
	{
		ServerType = serverType;
		Setting    = setting;
		Init();
		Setting.CheckNotNull("Setting");
		GlobalSettings.SetCurrentSetting(Setting);
		return true;
	}

	/// <summary>
	/// 启动
	/// </summary>
	/// <returns>服务主循环退出并完成资源清理后结束。</returns>
	public abstract Task StartAsync();

	/// <summary>
	/// 终止服务器
	/// </summary>
	/// <param name="message">终止原因</param>
	/// <returns>所有监听宿主停止后完成。</returns>
	public virtual async Task StopAsync(string message = "")
	{
		GlobalSettings.IsAppRunning = false;
		try
		{
			Setting.AppRunning = false;
			LogHelper.InfoConsole($"服务器停止 {Setting}");
			await StopServerAsync();
		}
		finally
		{
			AppExitSource.TrySetResult(message);
		}
	}

	/// <summary>
	/// 初始化
	/// </summary>
	protected virtual void Init() { }

	/// <summary>
	/// 按已校验的内部地址和业务帧长度配置 TCP。
	/// </summary>
	/// <param name="options">宿主监听设置。</param>
	protected virtual void ConfigureSuperSocket(ServerOptions options)
	{
		if (Setting.InnerIp.IsNotNullOrWhiteSpace() && Setting.InnerPort <= 1000)
		{
			throw new ArgumentOutOfRangeException("InnerPort", $"InnerPort参数必须大于1000,当前值为{Setting.InnerPort}");
		}
		FuFramework.SuperSocket.Server.Abstractions.ListenOptions listener = new FuFramework.SuperSocket.Server.Abstractions.ListenOptions
		{
			Ip      = Setting.InnerIp,
			Port    = Setting.InnerPort,
			BackLog = LISTEN_BACKLOG
		};
		options.MaxPackageLength = MessageObjectPipelineFilter.MAX_FRAME_LENGTH;
		options.AddListener(listener);
	}

	/// <summary>
	/// 启动服务器 - 同时启动TCP和WebSocket服务
	/// </summary>
	/// <typeparam name="TMessageDecoderHandler">消息解码处理器类型，必须实现IMessageDecoderHandler和IPackageDecoder接口</typeparam>
	/// <typeparam name="TMessageEncoderHandler">消息编码处理器类型，必须实现IMessageEncoderHandler和IPackageEncoder接口</typeparam>
	/// <param name="messageCompressHandler">消息编码的时候使用的压缩处理器，如果为空则不处理压缩消息</param>
	/// <param name="messageDecompressHandler">消息解码的时候使用的解压处理器,如果为空则不处理压缩消息</param>
	/// <param name="baseHandler">HTTP处理器列表,用于处理不同的HTTP请求</param>
	/// <param name="httpFactory">HTTP处理器工厂,根据命令标识符创建对应的处理器实例</param>
	/// <param name="aopHandlerTypes">AOP处理器列表,用于在HTTP请求处理前后执行额外的逻辑</param>
	/// <param name="minimumLevelLogLevel">日志记录的最小级别,用于控制日志输出</param>
	/// <returns>各监听服务成功启动后完成。</returns>
	protected async Task StartServerAsync<TMessageDecoderHandler, TMessageEncoderHandler>(IMessageCompressHandler messageCompressHandler, IMessageDecompressHandler messageDecompressHandler, List<BaseHttpHandler> baseHandler, Func<string, BaseHttpHandler> httpFactory, List<IHttpAopHandler> aopHandlerTypes = null, LogLevel minimumLevelLogLevel = LogLevel.Debug) where TMessageDecoderHandler : class, IMessageDecoderHandler, new() where TMessageEncoderHandler : class, IMessageEncoderHandler, new()
	{
		MessageHelper.SetMessageDecoderHandler(new TMessageDecoderHandler(), messageDecompressHandler);
		MessageHelper.SetMessageEncoderHandler(new TMessageEncoderHandler(), messageCompressHandler);
		try
		{
			Setting.InnerIp = NormalizeIp(Setting.InnerIp);
			Setting.OuterIp = NormalizeIp(Setting.OuterIp);
			await StartServer(baseHandler, httpFactory, aopHandlerTypes, minimumLevelLogLevel);
		}
		catch
		{
			await StopServerAsync();
			throw;
		}
	}

	/// <summary>
	/// 停止服务器 - 关闭所有网络服务
	/// </summary>
	/// <returns>HTTP 与游戏宿主都已释放。</returns>
	protected async Task StopServerAsync()
	{
		GlobalSettings.IsAppRunning = false;
		var game = Interlocked.Exchange(ref m_gameServer, null);
		var http = Interlocked.Exchange(ref m_httpServer, null);
		try
		{
			if (http != null)
			{
				try
				{
					await http.StopAsync();
				}
				finally
				{
					await http.DisposeAsync();
				}
			}
		}
		finally
		{
			using (game)
			{
				if (game != null) await game.StopAsync();
			}
		}
	}

	/// <summary>
	/// 消息处理异常处理方法
	/// </summary>
	/// <param name="appSession">会话对象</param>
	/// <param name="exception">异常信息</param>
	/// <returns>返回true表示继续处理，返回false表示终止处理</returns>
	protected virtual ValueTask<bool> PackageErrorHandler(IAppSession appSession, PackageHandlingException<IMessage> exception)
	{
		return ValueTask.FromResult(result: true);
	}

	/// <summary>
	/// 客户端断开连接时的处理方法
	/// </summary>
	/// <param name="appSession">断开连接的会话对象</param>
	/// <param name="disconnectEventArgs">断开连接的相关参数</param>
	/// <returns>会话断开通知处理完成后结束。</returns>
	protected virtual ValueTask OnDisconnected(IAppSession appSession, CloseEventArgs disconnectEventArgs)
	{
		LogHelper.Info($"客户端断开连接 - SessionID: {appSession.SessionID}, 断开原因: {disconnectEventArgs.Reason}");
		return ValueTask.CompletedTask;
	}

	/// <summary>
	/// 客户端连接成功时的处理方法
	/// </summary>
	/// <param name="appSession">新建立的会话对象</param>
	/// <returns>新连接通知处理完成后结束。</returns>
	protected virtual ValueTask OnConnected(IAppSession appSession)
	{
		LogHelper.Info($"新客户端连接 - SessionID: {appSession.SessionID}, 远程终端: {appSession.RemoteEndPoint}");
		return ValueTask.CompletedTask;
	}

	/// <summary>
	/// 收到消息包的处理方法
	/// </summary>
	/// <param name="session">会话对象</param>
	/// <param name="message">接收到的消息</param>
	/// <returns>收到的消息处理完成后结束。</returns>
	protected virtual ValueTask PackageHandler(IAppSession session, IMessage message)
	{
		if (Setting.IsDebug && Setting.IsDebugReceive)
		{
			LogHelper.Debug($"收到消息 - 服务器类型: [{ServerType}], 消息内容: {message.ToFormatMessageString()}");
		}
		return ValueTask.CompletedTask;
	}

	/// <summary>
	/// 将连接关闭令牌传给处理器，避免旧会话的排队请求在断开后开始执行。
	/// </summary>
	/// <param name="handler">消息处理器</param>
	/// <param name="message">网络消息</param>
	/// <param name="netWorkChannel">网络通道</param>
	/// <param name="cancellationToken">接收这条消息的原连接关闭令牌。</param>
	/// <param name="timeout">处理超时毫秒数，默认三十秒。</param>
	/// <returns>初始化和处理均完成后结束，任何阶段的异常均传给收包循环。</returns>
	protected async Task InvokeMessageHandler(IMessageHandler handler, INetworkMessage message, INetWorkChannel netWorkChannel, CancellationToken cancellationToken, int timeout = 30000)
	{
		cancellationToken.ThrowIfCancellationRequested();
		await handler.Init(message, netWorkChannel);
		await handler.InnerAction(timeout, cancellationToken);
	}

	/// <summary>
	/// 先启动 HTTP，再启动共用宿主的 TCP 和可选 WebSocket 监听。
	/// </summary>
	/// <param name="baseHandler">HTTP处理器列表,用于处理不同的HTTP请求</param>
	/// <param name="httpFactory">HTTP处理器工厂,根据命令标识符创建对应的处理器实例</param>
	/// <param name="aopHandlerTypes">AOP处理器列表,用于在HTTP请求处理前后执行额外的逻辑</param>
	/// <param name="minimumLevelLogLevel">日志记录的最小级别,用于控制日志输出</param>
	/// <returns>配置指定的所有监听器启动后完成。</returns>
	private async Task StartServer(List<BaseHttpHandler> baseHandler, Func<string, BaseHttpHandler> httpFactory, List<IHttpAopHandler> aopHandlerTypes = null, LogLevel minimumLevelLogLevel = LogLevel.Debug)
	{
		if (Setting.InnerPort <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(Setting.InnerPort), "TCP 端口必须大于零");
		}

		var host = MultipleServerHostBuilder.Create();
		LogHelper.InfoConsole($"启动 [TCP] 服务器 - 类型: {ServerType}, 地址: {Setting.InnerIp}, 端口: {Setting.InnerPort}");
		host.AddServer<IMessage, MessageObjectPipelineFilter>(builder =>
		{
			builder.UseClearIdleSession()
				.UseSessionHandler(OnConnected, OnDisconnected)
				.UsePackageHandler(PackageHandler, PackageErrorHandler)
				.UseInProcSessionContainer()
				.ConfigureServices((_, services) => services.Configure<ServerOptions>(ConfigureSuperSocket));
		});

		var wsPort = Setting.WsPort;
		if (wsPort > 0)
		{
			LogHelper.InfoConsole("启动 [WebSocket] 服务器...");
			host.AddWebSocketServer(builder =>
			{
				builder.UseWebSocketMessageHandler(WebSocketMessageHandler)
					.UseSessionHandler(OnConnected, OnDisconnected)
					.ConfigureServices((_, services) => services.Configure<ServerOptions>(ConfigureWebSocket));
			});
		}
		else
		{
			LogHelper.InfoConsole("未启用 WebSocket 监听");
		}

		await StartHttpServer(baseHandler, httpFactory, aopHandlerTypes, minimumLevelLogLevel);
		if (Setting.IsOpenTelemetry)
		{
#if FU_OPENTELEMETRY
			host.ConfigureServices(services => ConfigureTelemetry(services, isHttp: false));
#else
			LogHelper.WarnConsole("当前版本未编入 OpenTelemetry，已忽略 IsOpenTelemetry。请使用 -p:EnableOpenTelemetry=true 重新发布。");
#endif
		}

		host.ConfigureLogging(logging => ConfigureLogging(logging, minimumLevelLogLevel));
		m_gameServer = host.Build();
		await m_gameServer.StartAsync(Setting.ShutdownToken);
		LogHelper.InfoConsole($"TCP 监听成功 {Setting.InnerIp}:{Setting.InnerPort}");
		if (wsPort > 0) LogHelper.InfoConsole($"WebSocket 监听成功 {Setting.OuterIp}:{wsPort}");
	}

	/// <summary>
	/// 使用外部地址监听 WebSocket，接收长度上限包含其额外的帧头。
	/// </summary>
	/// <param name="options">WebSocket 宿主使用的连接及帧长度选项。</param>
	private void ConfigureWebSocket(ServerOptions options)
	{
		options.MaxPackageLength = MessageObjectPipelineFilter.MAX_WEB_SOCKET_FRAME_LENGTH;
		options.AddListener(new FuFramework.SuperSocket.Server.Abstractions.ListenOptions
		{
			Ip      = Setting.OuterIp,
			Port    = Setting.WsPort,
			BackLog = LISTEN_BACKLOG
		});
	}

#if FU_OPENTELEMETRY
	/// <summary>
	/// 共用指标和追踪配置，保留两个宿主各自的服务名称、追踪来源及导出器。
	/// </summary>
	/// <param name="services">当前宿主的服务注册表。</param>
	/// <param name="isHttp">是否为独立的 HTTP 宿主配置遥测。</param>
	private void ConfigureTelemetry(IServiceCollection services, bool isHttp)
	{
		var prefix = isHttp ? "HTTP:" : string.Empty;
		var name = $"{prefix}{Setting.ServerName}-{Setting.TagName}";
		var telemetry = services.AddOpenTelemetry().ConfigureResource(resource =>
			resource.AddService(name, isHttp ? "FuFramework.HTTP" : "FuFramework").AddTelemetrySdk());

		if (Setting.IsOpenTelemetryMetrics)
		{
			telemetry.WithMetrics(metrics =>
			{
				metrics.AddAspNetCoreInstrumentation();
				if (EnvironmentHelper.IsDevelopment()) metrics.AddConsoleExporter();
				metrics.AddMeter("Microsoft.AspNetCore.Hosting");
				metrics.AddMeter("Microsoft.AspNetCore.Server.Kestrel");
				metrics.AddMeter("System.Net.Http");
				metrics.AddMeter("System.Net.NameResolution");
				metrics.AddPrometheusExporter();
			});
		}

		if (Setting.IsOpenTelemetryTracing)
		{
			telemetry.WithTracing(tracing =>
			{
				tracing.AddAspNetCoreInstrumentation();
				tracing.AddHttpClientInstrumentation();
				tracing.AddSource($"{prefix}FuFramework.{Setting.ServerName}.{Setting.TagName}");
				if (EnvironmentHelper.IsDevelopment()) tracing.AddConsoleExporter();
			});
		}

		if (!isHttp) telemetry.UseGrafana();
	}
#endif

	/// <summary>
	/// 将宿主日志交给统一的日志服务，启用遥测时同时导出至 Grafana。
	/// </summary>
	/// <param name="logging">正在构建的宿主日志配置。</param>
	/// <param name="minimumLevel">宿主允许输出的最低等级。</param>
	private void ConfigureLogging(ILoggingBuilder logging, LogLevel minimumLevel)
	{
		logging.ClearProviders();
		logging.AddSerilog(Log.Logger);
		logging.SetMinimumLevel(minimumLevel);
#if FU_OPENTELEMETRY
		if (Setting.IsOpenTelemetry) logging.AddOpenTelemetry(options => options.UseGrafana());
#endif
	}

	/// <summary>
	/// 只接受明确的 IP 地址，兼容旧配置中的 Any。
	/// </summary>
	/// <param name="ip">监听地址。</param>
	/// <returns>用于实际监听和日志的同一地址。</returns>
	private static string NormalizeIp(string ip)
	{
		if (string.IsNullOrEmpty(ip) || ip.Equals("Any", StringComparison.OrdinalIgnoreCase)) return IPAddress.Any.ToString();
		if (!IPAddress.TryParse(ip, out var address)) throw new ArgumentException("无效的监听地址", nameof(ip));
		return address.ToString();
	}

	/// <summary>
	/// WebSocket消息处理方法
	/// </summary>
	/// <param name="session">WebSocket会话对象</param>
	/// <param name="messagePackage">接收到的消息包</param>
	/// <returns>二进制帧处理完毕或违规连接关闭后完成。</returns>
	private async ValueTask WebSocketMessageHandler(WebSocketSession session, WebSocketPackage messagePackage)
	{
		if (messagePackage.OpCode != OpCode.Binary)
		{
			await session.CloseAsync(FuFramework.SuperSocket.WebSocket.CloseReason.ProtocolError);
			return;
		}
		ReadOnlySequence<byte> sequence = messagePackage.Data;
		IMessage message = MessageHelper.DecoderHandler.Handler(ref sequence);
		await PackageHandler(session, message);
	}
}

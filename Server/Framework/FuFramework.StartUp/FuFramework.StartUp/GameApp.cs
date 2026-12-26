using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using CommandLine;
using FuFramework.Foundation.Logger;
using FuFramework.StartUp.Abstractions;
using FuFramework.StartUp.Options;
using FuFramework.Utility;
using FuFramework.Utility.Extensions;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.StartUp;

/// <summary>
/// 程序入口类
/// </summary>
public static class GameApp
{
	/// <summary>
	/// 启动入口函数
	/// </summary>
	/// <param name="args">启动参数</param>
	/// <param name="initAction">在启动服务器之前执行,需要外部初始化协议注册</param>
	/// <param name="logConfiguration">初始化日志系统之前回调,可以重写参数</param>
	/// <returns>启动、运行与停服全部完成后结束。</returns>
	public static async Task Entry(string[] args, Action initAction, Action<LogOptions> logConfiguration = null)
	{
		var options = ParseOptions(args);
		var selected = EServerType.None;
		if (!string.IsNullOrEmpty(options.ServerType) &&
		    (!Enum.TryParse(options.ServerType, out selected) || !Enum.IsDefined(selected) || selected == EServerType.None))
		{
			throw new ArgumentException("无法识别服务器类型");
		}
		LogOptions.Default.LogType = selected == EServerType.None ? null : selected.ToString();
		logConfiguration?.Invoke(LogOptions.Default);
		LogHandler.Create(LogOptions.Default);
		GlobalSettings.Load("Configs/app_config.json");
		initAction?.Invoke();
		var entries = new List<KeyValuePair<Type, StartUpTagAttribute>>();
		foreach (var type in AssemblyHelper.GetTypes())
		{
			if (!type.IsClass || !type.IsImplWithInterface(typeof(IAppStartUp))) continue;
			var tag = type.GetCustomAttribute<StartUpTagAttribute>();
			if (tag != null && (selected == EServerType.None || tag.ServerType == selected))
			{
				entries.Add(new(type, tag));
			}
		}
		if (entries.Count == 0) throw new InvalidOperationException("没有对应的服务器启动入口");

		entries.Sort(static (left, right) => left.Value.Priority.CompareTo(right.Value.Priority));
		var tasks = new List<Task>(entries.Count);
		var settings = GlobalSettings.GetSettings();
		foreach (var entry in entries)
		{
			var setting = settings.Find(item => item.ServerType == entry.Value.ServerType);
			setting = ResolveSetting(setting, options, selected);
			tasks.Add(Start(args, entry.Key, entry.Value.ServerType, setting));
		}
		await Task.WhenAll(tasks);
	}

	/// <summary>
	/// 只读启动选项同名的环境变量，显式参数优先，解析器不回显参数。
	/// </summary>
	/// <param name="args">进程原始参数。</param>
	/// <returns>校验语法后的选项，不改变直接传给启动器的原始数组。</returns>
	private static LauncherOptions ParseOptions(string[] args)
	{
		var values = new List<string>(args);
		var specified = new HashSet<string>(StringComparer.Ordinal);
		foreach (var arg in args)
		{
			var separator = arg.IndexOf('=');
			specified.Add(separator < 0 ? arg : arg[..separator]);
		}
		foreach (var (name, flag) in GetOptions())
		{
			var key = "--" + name;
			if (specified.Contains(key)) continue;
			var value = Environment.GetEnvironmentVariable(name) ?? Environment.GetEnvironmentVariable(key);
			if (string.IsNullOrEmpty(value)) continue;
			if (flag)
			{
				if (!bool.TryParse(value, out var enabled)) throw new ArgumentException($"布尔选项 {name} 无效");
				if (enabled) values.Add(key);
				continue;
			}
			values.Add(key);
			values.Add(value);
		}
		using var parser = new Parser(configuration => configuration.HelpWriter = null);
		var result = parser.ParseArguments<LauncherOptions>(values);
		if (result.Tag != ParserResultType.Parsed) throw new ArgumentException("启动选项解析失败");
		return result.Value;
	}

	/// <summary>
	/// 环境变量允许清单，布尔开关只向命令行解析器传递选项名。
	/// </summary>
	/// <returns>选项名称和是否为布尔开关。</returns>
	private static (string Name, bool Flag)[] GetOptions()
	{
		return new[]
		{
			(nameof(LauncherOptions.ServerType), false),
			(nameof(LauncherOptions.APMPort), false),
			(nameof(LauncherOptions.IsOpenTelemetryMetrics), true),
			(nameof(LauncherOptions.IsOpenTelemetryTracing), true),
			(nameof(LauncherOptions.IsOpenTelemetry), true),
			(nameof(LauncherOptions.IsMonitorMessageTimeOut), true),
			(nameof(LauncherOptions.MonitorMessageTimeOutSeconds), false),
			(nameof(LauncherOptions.NetWorkSendTimeOutSeconds), false),
			(nameof(LauncherOptions.IsDebug), true),
			(nameof(LauncherOptions.IsDebugSend), true),
			(nameof(LauncherOptions.IsDebugSendHeartBeat), true),
			(nameof(LauncherOptions.IsDebugReceive), true),
			(nameof(LauncherOptions.IsDebugReceiveHeartBeat), true),
			(nameof(LauncherOptions.ServerId), false),
			(nameof(LauncherOptions.ServerInstanceId), false),
			(nameof(LauncherOptions.SaveDataInterval), false),
			(nameof(LauncherOptions.InnerIp), false),
			(nameof(LauncherOptions.InnerPort), false),
			(nameof(LauncherOptions.OuterIp), false),
			(nameof(LauncherOptions.OuterPort), false),
			(nameof(LauncherOptions.HttpUrl), false),
			(nameof(LauncherOptions.HttpIsDevelopment), true),
			(nameof(LauncherOptions.HttpPort), false),
			(nameof(LauncherOptions.HttpsPort), false),
			(nameof(LauncherOptions.WsPort), false),
			(nameof(LauncherOptions.MinModuleId), false),
			(nameof(LauncherOptions.MaxModuleId), false),
			(nameof(LauncherOptions.WssPort), false),
			(nameof(LauncherOptions.WssCertFilePath), false),
			(nameof(LauncherOptions.DataBaseUrl), false),
			(nameof(LauncherOptions.DataBaseName), false),
			(nameof(LauncherOptions.Language), false),
			(nameof(LauncherOptions.DataCenter), false),
			(nameof(LauncherOptions.DiscoveryCenterIp), false),
			(nameof(LauncherOptions.DiscoveryCenterPort), false),
			(nameof(LauncherOptions.DBIp), false),
			(nameof(LauncherOptions.DBPort), false),
			(nameof(LauncherOptions.TagName), false)
		};
	}

	/// <summary>
	/// 优先使用已匹配的文件配置，只在单服启动且缺少配置时读取启动参数。
	/// </summary>
	/// <param name="configured">文件中匹配当前入口的配置，未匹配时为空。</param>
	/// <param name="options">命令行和环境变量解析出的启动参数。</param>
	/// <param name="selected">已解析的服务器类型，未指定时为 None。</param>
	/// <returns>当前入口的配置，未指定类型且文件未匹配时返回空。</returns>
	public static AppSetting ResolveSetting(AppSetting configured, LauncherOptions options, EServerType selected)
	{
		if (configured != null || selected == EServerType.None) return configured;
		LauncherOptionsValidate(options, selected);
		return new AppSetting
		{
			ServerType                = selected,
			APMPort                   = options.APMPort,
			IsOpenTelemetryMetrics    = options.IsOpenTelemetryMetrics,
			IsOpenTelemetryTracing    = options.IsOpenTelemetryTracing,
			IsOpenTelemetry           = options.IsOpenTelemetry,
			IsMonitorTimeOut          = options.IsMonitorMessageTimeOut,
			MonitorTimeOutSeconds     = options.MonitorMessageTimeOutSeconds,
			NetWorkSendTimeOutSeconds = options.NetWorkSendTimeOutSeconds,
			IsDebug                   = options.IsDebug,
			IsDebugSend               = options.IsDebugSend,
			IsDebugSendHeartBeat      = options.IsDebugSendHeartBeat,
			IsDebugReceive            = options.IsDebugReceive,
			IsDebugReceiveHeartBeat   = options.IsDebugReceiveHeartBeat,
			ServerId                  = options.ServerId,
			ServerInstanceId          = options.ServerInstanceId,
			SaveDataInterval          = options.SaveDataInterval,
			InnerIp                   = options.InnerIp,
			InnerPort                 = options.InnerPort,
			OuterIp                   = options.OuterIp,
			OuterPort                 = options.OuterPort,
			HttpUrl                   = options.HttpUrl,
			HttpIsDevelopment         = options.HttpIsDevelopment,
			HttpPort                  = options.HttpPort,
			HttpsPort                 = options.HttpsPort,
			WsPort                    = options.WsPort,
			MinModuleId               = options.MinModuleId,
			MaxModuleId               = options.MaxModuleId,
			WssPort                   = options.WssPort,
			WssCertFilePath           = options.WssCertFilePath,
			DataBaseUrl               = options.DataBaseUrl,
			DataBaseName              = options.DataBaseName,
			Language                  = options.Language,
			DataCenter                = options.DataCenter,
			DiscoveryCenterIp         = options.DiscoveryCenterIp,
			DiscoveryCenterPort       = options.DiscoveryCenterPort,
			DBIp                      = options.DBIp,
			DBPort                    = options.DBPort,
			TagName                   = options.TagName,
		};
	}

	/// <summary>
	/// 无匹配文件配置时检查各角色必需的命令行参数。
	/// </summary>
	/// <param name="options">待校验选项。</param>
	/// <param name="selected">已解析的服务器类型。</param>
	private static void LauncherOptionsValidate(LauncherOptions options, EServerType selected)
	{
		options.CheckServerId();
		switch (selected)
		{
		case EServerType.DataBase:
			options.CheckDataBaseUrl();
			options.CheckDataBaseName();
			options.CheckOuterIp();
			options.CheckOuterPort();
			break;
		case EServerType.Gateway:
			options.CheckOuterIp();
			options.CheckOuterPort();
			break;
		case EServerType.Router:
			options.CheckOuterIp();
			options.CheckOuterPort();
			options.CheckWsPort();
			options.CheckDiscoveryCenterIp();
			options.CheckDiscoveryCenterPort();
			break;
		case EServerType.DiscoveryCenter:
			options.CheckOuterIp();
			options.CheckOuterPort();
			break;
		case EServerType.Game:
			options.CheckDataBaseUrl();
			options.CheckDataBaseName();
			break;
		}
	}

	/// <summary>
	/// 初始化已匹配的服务入口并等待主循环退出。
	/// </summary>
	/// <param name="args">进程原始参数。</param>
	/// <param name="appStartUpType">已注册的入口类型。</param>
	/// <param name="serverType">目标服务角色。</param>
	/// <param name="setting">文件或命令行提供的配置。</param>
	/// <returns>启动或停服失败都向入口报告。</returns>
	private static Task Start(string[] args, Type appStartUpType, EServerType serverType, AppSetting setting)
	{
		IAppStartUp appStartUp = (IAppStartUp)Activator.CreateInstance(appStartUpType);
		if (appStartUp == null || !appStartUp.Init(serverType, setting, args))
		{
			throw new InvalidOperationException($"启动入口初始化失败 {serverType}");
		}
		LogHelper.InfoConsole($"启动配置 {appStartUp.Setting}");
		return AppEnter.Entry(appStartUp);
	}
}

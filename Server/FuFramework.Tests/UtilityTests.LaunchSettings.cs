using FuFramework.StartUp;
using FuFramework.StartUp.Options;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 验证服务端启动配置。
/// </summary>
public static partial class UtilityTests
{
	/// <summary>
	/// 使用不同的端口和地址，防止同类型的启动字段被互换。
	/// </summary>
	/// <returns>包含全部启动字段的命令行样例。</returns>
	private static LauncherOptions CreateLaunchOptions()
	{
		return new LauncherOptions
		{
			ServerType                   = nameof(EServerType.Game),
			APMPort                      = 10001,
			IsOpenTelemetryMetrics       = true,
			IsOpenTelemetryTracing       = true,
			IsOpenTelemetry              = true,
			IsMonitorMessageTimeOut      = true,
			MonitorMessageTimeOutSeconds = 10006,
			NetWorkSendTimeOutSeconds    = 10007,
			IsDebug                      = true,
			IsDebugSend                  = true,
			IsDebugSendHeartBeat         = true,
			IsDebugReceive               = true,
			IsDebugReceiveHeartBeat      = true,
			ServerId                     = 1001,
			ServerInstanceId             = 10014,
			SaveDataInterval             = 10015,
			InnerIp                      = "InnerIp",
			InnerPort                    = 10017,
			OuterIp                      = "OuterIp",
			OuterPort                    = 10019,
			HttpUrl                      = "HttpUrl",
			HttpIsDevelopment            = true,
			HttpPort                     = 10022,
			HttpsPort                    = 10023,
			WsPort                       = 10024,
			MinModuleId                  = 10025,
			MaxModuleId                  = 10026,
			WssPort                      = 10027,
			WssCertFilePath              = "WssCertFilePath",
			DataBaseUrl                  = "DataBaseUrl",
			DataBaseName                 = "DataBaseName",
			Language                     = "Language",
			DataCenter                   = "DataCenter",
			DiscoveryCenterIp            = "DiscoveryCenterIp",
			DiscoveryCenterPort          = 10034,
			DBIp                         = "DBIp",
			DBPort                       = 10036,
			TagName                      = "TagName",
		};
	}

	/// <summary>
	/// 文件优先且多服启动不补配置，单服启动逐项核对映射及非启动字段默认值。
	/// </summary>
	private static void CheckLaunchSettings()
	{
		CheckSendDebugOnly();
		var options    = CreateLaunchOptions();
		var setting    = GameApp.ResolveSetting(null, options, EServerType.Game);
		var configured = new AppSetting { ServerType = EServerType.Game };
		Check(GameApp.ResolveSetting(configured, new LauncherOptions(), EServerType.Game) == configured, "U22 文件配置被覆盖");
		Check(GameApp.ResolveSetting(null, options, EServerType.None) == null, "U22 多服启动不应补配置");
		Check(setting.MaxClientCount == configured.MaxClientCount, "U22 默认连接数");
		Check(setting.ServerType == EServerType.Game && setting.ServerName == options.ServerType, "U22 服务器类型");
		Check(setting.APMPort == options.APMPort, "U22 APMPort");
		Check(setting.IsOpenTelemetryMetrics == options.IsOpenTelemetryMetrics, "U22 IsOpenTelemetryMetrics");
		Check(setting.IsOpenTelemetryTracing == options.IsOpenTelemetryTracing, "U22 IsOpenTelemetryTracing");
		Check(setting.IsOpenTelemetry == options.IsOpenTelemetry, "U22 IsOpenTelemetry");
		Check(setting.IsMonitorTimeOut == options.IsMonitorMessageTimeOut, "U22 IsMonitorMessageTimeOut");
		Check(setting.MonitorTimeOutSeconds == options.MonitorMessageTimeOutSeconds, "U22 MonitorMessageTimeOutSeconds");
		Check(setting.NetWorkSendTimeOutSeconds == options.NetWorkSendTimeOutSeconds, "U22 NetWorkSendTimeOutSeconds");
		Check(setting.IsDebug == options.IsDebug, "U22 IsDebug");
		Check(setting.IsDebugSend == options.IsDebugSend, "U22 IsDebugSend");
		Check(setting.IsDebugSendHeartBeat == options.IsDebugSendHeartBeat, "U22 IsDebugSendHeartBeat");
		Check(setting.IsDebugReceive == options.IsDebugReceive, "U22 IsDebugReceive");
		Check(setting.IsDebugReceiveHeartBeat == options.IsDebugReceiveHeartBeat, "U22 IsDebugReceiveHeartBeat");
		Check(setting.ServerId == options.ServerId, "U22 ServerId");
		Check(setting.ServerInstanceId == options.ServerInstanceId, "U22 ServerInstanceId");
		Check(setting.SaveDataInterval == options.SaveDataInterval, "U22 SaveDataInterval");
		Check(setting.InnerIp == options.InnerIp, "U22 InnerIp");
		Check(setting.InnerPort == options.InnerPort, "U22 InnerPort");
		Check(setting.OuterIp == options.OuterIp, "U22 OuterIp");
		Check(setting.OuterPort == options.OuterPort, "U22 OuterPort");
		Check(setting.HttpUrl == options.HttpUrl, "U22 HttpUrl");
		Check(setting.HttpIsDevelopment == options.HttpIsDevelopment, "U22 HttpIsDevelopment");
		Check(setting.HttpPort == options.HttpPort, "U22 HttpPort");
		Check(setting.HttpsPort == options.HttpsPort, "U22 HttpsPort");
		Check(setting.WsPort == options.WsPort, "U22 WsPort");
		Check(setting.MinModuleId == options.MinModuleId, "U22 MinModuleId");
		Check(setting.MaxModuleId == options.MaxModuleId, "U22 MaxModuleId");
		Check(setting.WssPort == options.WssPort, "U22 WssPort");
		Check(setting.WssCertFilePath == options.WssCertFilePath, "U22 WssCertFilePath");
		Check(setting.DataBaseUrl == options.DataBaseUrl, "U22 DataBaseUrl");
		Check(setting.DataBaseName == options.DataBaseName, "U22 DataBaseName");
		Check(setting.Language == options.Language, "U22 Language");
		Check(setting.DataCenter == options.DataCenter, "U22 DataCenter");
		Check(setting.DiscoveryCenterIp == options.DiscoveryCenterIp, "U22 DiscoveryCenterIp");
		Check(setting.DiscoveryCenterPort == options.DiscoveryCenterPort, "U22 DiscoveryCenterPort");
		Check(setting.DBIp == options.DBIp, "U22 DBIp");
		Check(setting.DBPort == options.DBPort, "U22 DBPort");
		Check(setting.TagName == options.TagName, "U22 TagName");
	}

	/// <summary>
	/// 单独启用发送调试时，接收和心跳调试应保持关闭。
	/// </summary>
	private static void CheckSendDebugOnly()
	{
		var options = new LauncherOptions
		{
			ServerType   = nameof(EServerType.Game),
			ServerId     = 1001,
			DataBaseUrl  = "DataBaseUrl",
			DataBaseName = "DataBaseName",
			IsDebugSend  = true,
		};
		var setting = GameApp.ResolveSetting(null, options, EServerType.Game);
		Check(setting.IsDebugSend && !setting.IsDebugReceive && !setting.IsDebug, "U22 发送调试开关串用");
		Check(!setting.IsDebugSendHeartBeat && !setting.IsDebugReceiveHeartBeat, "U22 发送调试误开启心跳调试");
	}
}

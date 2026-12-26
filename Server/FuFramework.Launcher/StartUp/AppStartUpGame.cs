using FuFramework.DataBase.Abstractions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Launcher.StartUp;

/// <summary>
/// 游戏服务器
/// </summary>
[StartUpTag(EServerType.Game)]
internal sealed class AppStartUpGame : AppStartUpBase
{
	/// <summary>
	/// 数据库、组件及网络服务全部就绪后才开放游戏请求。
	/// </summary>
	/// <returns>服务主循环退出并完成资源清理后结束。</returns>
	public override async Task StartAsync()
	{
		ActorLimit.Init(ActorLimit.ERuleType.None);
		var connected = await GameDb.Init<MongoDbService>(new DbOptions
		{
			ConnectionString = Setting.DataBaseUrl,
			Name             = Setting.DataBaseName,
		});
		if (!connected) throw new InvalidOperationException("数据库连接失败，取消启动");

		try
		{
			await ComponentRegister.Init(typeof(AppsHandler).Assembly);
			if (!await HotfixManager.LoadHotfixModule(Setting))
			{
				throw new InvalidOperationException("热更模块未就绪，取消启动");
			}
			Setting.ShutdownToken.ThrowIfCancellationRequested();
			GlobalSettings.LaunchTime   = DateTime.UtcNow;
			GlobalSettings.IsAppRunning = true;
			Setting.AppRunning          = true;
			LogHelper.InfoConsole($"服务器 {Setting.ServerType} 启动完成");
			await AppExitToken;
		}
		finally
		{
			GlobalSettings.IsAppRunning = false;
			try
			{
				await HotfixManager.Stop("服务器退出");
			}
			finally
			{
				GameDb.Close();
			}
		}
		LogHelper.InfoConsole("退出服务器成功");
	}

	/// <summary>
	/// 未提供文件和命令行配置时，沿用本地开发默认值。
	/// </summary>
	protected override void Init()
	{
		if (Setting == null)
		{
			Setting = new AppSetting
			{
				ServerId                  = 9000,
				IsDebug                   = true,
				IsDebugSend               = true,
				IsDebugReceive            = true,
				NetWorkSendTimeOutSeconds = 5,
				ServerType                = EServerType.Game,
				InnerPort                 = 29100,
				APMPort                   = 29090,
				HttpPort                  = 28080,
				WsPort                    = 29110,
				MinModuleId               = 10,
				MaxModuleId               = 9999,
				HttpUrl                   = "/game/api/",
				DiscoveryCenterIp         = "127.0.0.1",
				DiscoveryCenterPort       = 21001,
				DataBaseUrl               = "mongodb://localhost:27017",
				DataBaseName              = "fuframework",
			};
		}

		base.Init();
	}
}

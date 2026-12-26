#if ENABLE_GAME_ANALYTICS
using FuFramework.GameAnalytics;
#endif
using FuFramework.NetWork.Abstractions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Launcher;

/// <summary>
/// 读取可选分析服务配置，启动游戏并报告退出码。
/// </summary>
internal static class Program
{
	/// <summary>
	/// 启动协议和数据库类型注册，失败时不回显原始配置。
	/// </summary>
	/// <param name="args">传入进程的原始启动参数。</param>
	/// <returns>进程主循环结束并刷新日志后完成。</returns>
	private static async Task Main(string[] args)
	{
		try
		{
#if ENABLE_GAME_ANALYTICS
			var key = Environment.GetEnvironmentVariable("FU_ANALYTICS_GAME_KEY");
			var secret = Environment.GetEnvironmentVariable("FU_ANALYTICS_GAME_SECRET");
			if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(secret))
			{
				GameAnalyticsHelper.Init(key, secret, Environment.Version.ToString());
			}
#endif
			await GameApp.Entry(args, () =>
			{
				CacheStateTypeManager.Init();
				MessageProtoHelper.Init(typeof(MessageProtoHandler).Assembly);
			}, LogAction);
		}
		catch (Exception error)
		{
			Environment.ExitCode = 1;
			LogHelper.ErrorConsole($"服务器启动或停服失败，异常类型 {error.GetType().Name}");
		}
		finally
		{
			LogHelper.FlushAndSave();
		}
	}

	/// <summary>
	/// 正式版本关闭控制台输出，保留配置的日志目标。
	/// </summary>
	/// <param name="options">启动日志选项。</param>
	private static void LogAction(LogOptions options)
	{
		// 发布之后控制台不输出
#if !DEBUG
		options.IsConsole = false;
#endif
	}
}

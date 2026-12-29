using System;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Foundation.Logger;
using FuFramework.StartUp.Abstractions;
using FuFramework.Utility.Extensions;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.StartUp;

/// <summary>
/// App入口
/// </summary>
internal static class AppEnter
{
	/// <summary>
	/// 多个退出信号只允许首个执行停服。
	/// </summary>
	private static int s_exitCalled;

	/// <summary>
	/// 从启动到停服回存的完整执行过程。
	/// </summary>
	private static volatile Task s_gameLoopTask;

	/// <summary>
	/// 接收退出通知的当前启动器。
	/// </summary>
	private static volatile IAppStartUp s_appStartUp;

	/// <summary>
	/// 启动
	/// </summary>
	/// <param name="appStartUp">启动对象</param>
	/// <returns>启动、运行与停服全部完成后结束。</returns>
	internal static async Task Entry(IAppStartUp appStartUp)
	{
		appStartUp.CheckNotNull("appStartUp");
		s_appStartUp = appStartUp;
		Interlocked.Exchange(ref s_exitCalled, 0);
		var supervised = Environment.GetEnvironmentVariable("FU_GAME_SUPERVISED") == "1" && Console.IsInputRedirected;
		// 管理进程崩溃重启时，旧实例可能仍在回存，不能仅凭端口空闲判断可接管。
		using var lease = supervised && Environment.GetEnvironmentVariable("FU_GAME_LEASE") is { Length: > 0 } path
			? System.IO.File.Open(path, System.IO.FileMode.OpenOrCreate, System.IO.FileAccess.ReadWrite, System.IO.FileShare.None)
			: null;
		AppExitHandler.Init(HandleExit, appStartUp.Setting);
		try
		{
			s_gameLoopTask = appStartUp.StartAsync();
			if (supervised) new Thread(WaitForSupervisor) { IsBackground = true }.Start();
			await s_gameLoopTask;
		}
		finally
		{
			Interlocked.Exchange(ref s_exitCalled, 1);
			AppExitHandler.Kill();
		}
	}

	/// <summary>
	/// 仅托管子进程使用专属输入管道，收到停服指令或管理进程退出时走正常回存流程。
	/// </summary>
	private static void WaitForSupervisor()
	{
		try
		{
			while (Console.ReadLine() is { } input && input != "stop") { }
		}
		catch (System.IO.IOException)
		{
			// 管道中断也表示管理进程已离开。
		}
		Thread.CurrentThread.IsBackground = false;
		HandleExit("管理进程停止");
	}

	/// <summary>
	/// 进程退出回调是同步边界，必须等热更桥完成最终存档。
	/// </summary>
	/// <param name="message">退出信号说明。</param>
	private static void HandleExit(string message)
	{
		if (Interlocked.Exchange(ref s_exitCalled, 1) != 0) return;
		GlobalSettings.IsAppRunning = false;
		try
		{
			s_appStartUp.StopAsync(message).GetAwaiter().GetResult();
			s_gameLoopTask?.GetAwaiter().GetResult();
		}
		catch (Exception error)
		{
			Environment.ExitCode = 1;
			LogHelper.ErrorConsole($"停服失败，异常类型 {error.GetType().Name}");
		}
		finally
		{
			LogHelper.FlushAndSave();
		}
	}
}

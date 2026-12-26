using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Threading.Tasks;
using FuFramework.Foundation.Logger;
using FuFramework.StartUp.Abstractions;
using FuFramework.Utility;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.StartUp;

/// <summary>
/// 将控制台、进程和运行时的退出信号交给当前启动器处理。
/// </summary>
internal static class AppExitHandler
{
	/// <summary>
	/// 接收退出原因并等待主循环完成的回调。
	/// </summary>
	private static Action<string> s_exitCallback;

	/// <summary>
	/// 异常退出处理器读取的服务配置。
	/// </summary>
	private static AppSetting s_setting;

	/// <summary>
	/// 应用持有的终止信号订阅，避免重复注册。
	/// </summary>
	private static PosixSignalRegistration s_exitSignalRegistration;

	/// <summary>
	/// 停服完成后忽略迟到的退出通知。
	/// </summary>
	private static bool s_isKill;

	/// <summary>
	/// 程序退出前需要通知的异常处理器。
	/// </summary>
	private static readonly List<IFetalExceptionExitHandler> sr_fetalExceptionExitHandlers = new List<IFetalExceptionExitHandler>();

	/// <summary>
	/// 更新退出回调，首次启动时注册进程信号。
	/// </summary>
	/// <param name="existCallBack">退出回调</param>
	/// <param name="setting">启动设置</param>
	public static void Init(Action<string> existCallBack, AppSetting setting)
	{
		s_isKill = false;
		s_setting = setting;
		s_exitCallback = existCallBack;
		if (s_exitSignalRegistration != null) return;
		foreach (Type runtimeImplementTypeName in AssemblyHelper.GetRuntimeImplementTypeNames<IFetalExceptionExitHandler>())
		{
			IFetalExceptionExitHandler item = (IFetalExceptionExitHandler)Activator.CreateInstance(runtimeImplementTypeName);
			sr_fetalExceptionExitHandlers.Add(item);
		}
		s_exitSignalRegistration = PosixSignalRegistration.Create(PosixSignal.SIGTERM, ExitSignalRegistrationHandler);
		AppDomain.CurrentDomain.ProcessExit += delegate
		{
			s_exitCallback?.Invoke("process exit");
		};
		AssemblyLoadContext.Default.Unloading += DefaultOnUnloading;
		AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
		{
			HandleFetalException("AppDomain.CurrentDomain.UnhandledException", e.ExceptionObject);
		};
		TaskScheduler.UnobservedTaskException += delegate(object s, UnobservedTaskExceptionEventArgs e)
		{
			HandleFetalException("TaskScheduler.UnobservedTaskException", e.Exception);
		};
		Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs args)
		{
			args.Cancel = true;
			s_exitCallback?.Invoke("ctrl+c exit");
		};
	}

	/// <summary>
	/// 收到终止信号后先等待退出回调，防止回存中断。
	/// </summary>
	/// <param name="posixSignalContext">终止信号上下文。</param>
	private static void ExitSignalRegistrationHandler(PosixSignalContext posixSignalContext)
	{
		posixSignalContext.Cancel = true;
		LogHelper.Info("收到 SIGTERM 停服信号");
		s_exitCallback?.Invoke("SIGTERM exit");
	}

	/// <summary>
	/// 主程序集卸载时通知尚未停止的服务器。
	/// </summary>
	/// <param name="obj">即将卸载的运行环境。</param>
	private static void DefaultOnUnloading(AssemblyLoadContext obj)
	{
		if (!s_isKill) s_exitCallback?.Invoke("运行环境卸载");
	}

	/// <summary>
	/// 关闭程序
	/// </summary>
	public static void Kill()
	{
		s_isKill = true;
		s_exitCallback = null;
	}

	/// <summary>
	/// 程序发生内部异常导致程序终止
	/// </summary>
	/// <param name="tag">引发退出的事件名称。</param>
	/// <param name="e">事件附带的异常。</param>
	private static void HandleFetalException(string tag, object e)
	{
		if (s_isKill)
		{
			return;
		}
		List<IFetalExceptionExitHandler> fetalExceptionExitHandlers = sr_fetalExceptionExitHandlers;
		if (fetalExceptionExitHandlers != null && fetalExceptionExitHandlers.Count > 0)
		{
			foreach (IFetalExceptionExitHandler fetalExceptionExitHandler in sr_fetalExceptionExitHandlers)
			{
				fetalExceptionExitHandler.Run(tag, s_setting, e?.ToString());
			}
		}
		LogHelper.Error($"退出前发生未处理异常，来源 {tag}，异常类型 {e?.GetType().Name}");
		s_exitCallback?.Invoke(tag);
	}
}

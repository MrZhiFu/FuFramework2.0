using System;
using System.Threading.Tasks;
using System.Threading;
using FuFramework.Core.Actors;
using FuFramework.Core.Components;
using FuFramework.Foundation.Logger;
using FuFramework.Utility;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Timer;

/// <summary>
/// 全局定时器
/// </summary>
public static class GlobalTimer
{
	/// <summary>
	/// 循环任务
	/// </summary>
	private static Task s_loopTask;

	/// <summary>
	/// 停服时唤醒等待回存的循环。
	/// </summary>
	private static CancellationTokenSource s_delayIssuer;

	/// <summary>
	/// 是否正在工作
	/// </summary>
	public static volatile bool IsWorking;

	/// <summary>
	/// 开始全局定时
	/// </summary>
	public static void Start()
	{
		LogHelper.Debug("初始化全局定时开始...");
		if (IsWorking) return;
		IsWorking = true;
		s_delayIssuer = new CancellationTokenSource();
		s_loopTask = Loop(s_delayIssuer.Token);
		LogHelper.Debug("初始化全局定时完成...");
	}

	/// <summary>
	/// 循环执行的方法
	/// </summary>
	/// <param name="token">停服时中断等待的令牌。</param>
	/// <returns>停服信号到达并结束本轮保存后完成。</returns>
	private static async Task Loop(CancellationToken token)
	{
		long nextSaveTime = NextSaveTime();
		TimeSpan onceDelay = TimeSpan.FromSeconds(5.0);
		while (IsWorking)
		{
			LogHelper.Info($"下次定时回存时间 {nextSaveTime}");
			long num = TimeHelper.UnixTimeMilliseconds();
			while (num < nextSaveTime && IsWorking)
			{
				try
				{
					await Task.Delay(onceDelay, token);
				}
				catch (OperationCanceledException) when (token.IsCancellationRequested)
				{
					return;
				}
				num = TimeHelper.UnixTimeMilliseconds();
			}
			if (IsWorking)
			{
				long startTime = TimeHelper.UnixTimeMilliseconds();
				LogHelper.Info($"开始定时回存 时间:{startTime}");
				try
				{
					await StateComponent.TimerSave();
				}
				catch (Exception error)
				{
					LogHelper.Error(error);
				}
				long num2 = TimeHelper.UnixTimeMilliseconds();
				long value = num2 - startTime;
				LogHelper.Info($"结束定时回存 时间:{num2} 耗时: {value}ms");
				LogHelper.Info($"开始回收空闲Actor 时间:{startTime}");
				await ActorManager.CheckIdle();
				num = TimeHelper.UnixTimeMilliseconds();
				LogHelper.Info($"结束回收空闲Actor 时间:{num}");
				do
				{
					nextSaveTime = NextSaveTime();
				}
				while (num > nextSaveTime);
				continue;
			}
			break;
		}
	}

	/// <summary>
	/// 计算下次回存时间
	/// </summary>
	/// <returns>下次回存时间</returns>
	private static long NextSaveTime()
	{
		return TimeHelper.UnixTimeMilliseconds() + GlobalSettings.CurrentSetting.SaveDataInterval;
	}

	/// <summary>
	/// 停止全局定时
	/// </summary>
	/// <returns>监听和定时回存全部结束后完成。</returns>
	public static async Task Stop()
	{
		LogHelper.Info("停止全局定时开始...");
		if (!IsWorking) return;
		IsWorking = false;
		s_delayIssuer.Cancel();
		try
		{
			await s_loopTask;
		}
		finally
		{
			s_delayIssuer.Dispose();
			try
			{
				await StateComponent.SaveAll(force: true);
			}
			catch (Exception error)
			{
				LogHelper.Error($"最终回存失败，重试未确认的记录，异常类型 {error.GetType().Name}");
				await StateComponent.SaveAll(force: false);
			}
		}
		LogHelper.Info("停止全局定时完成...");
	}
}

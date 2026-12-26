using System.Timers;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 重新开始系统计时器的等待周期。
/// </summary>
public static class TimerExtension
{
	/// <summary>
	/// 重置计时器
	/// </summary>
	/// <param name="timer">要停止后重新启动的计时器。</param>
	public static void Reset(this Timer timer)
	{
		timer.Stop();
		timer.Start();
	}
}

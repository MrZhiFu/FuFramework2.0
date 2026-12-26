using System;
using UnityEngine;

#if UNITY_IOS
using System.Runtime.InteropServices;
#endif

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	/// <summary>
	/// 时间防作弊工具类：各平台系统启动时间（秒表）实现。
	/// </summary>
	public static partial class TimeAntiCheating
	{
		#region 静态字段

#if UNITY_ANDROID
		/// <summary>
		/// 可跨帧使用的 SystemClock 全局引用，退出落盘后释放。
		/// </summary>
		private static IntPtr s_androidSystemClockClass;

		/// <summary>
		/// 与 SystemClock 类一起缓存的 elapsedRealtime 方法标识。
		/// </summary>
		private static IntPtr s_androidElapsedRealtimeMethodId;
#endif

		#endregion

		#region 平台秒表实现

		/// <summary>
		/// 获取系统启动时间(毫秒)。PC 端 49.8 天轮转一次（32位 TickCount），iOS/安卓端无重置
		/// </summary>
		/// <returns></returns>
		private static long GetTickCount()
		{
			var tickCount = -1;
#if UNITY_IOS && !UNITY_EDITOR
			// iOS：mach_continuous_time() 是含睡眠时间的单调时钟（与安卓 elapsedRealtime 语义对等），
			// 设备息屏挂机期间也在走，与系统时钟的增量对比不会被睡眠打断。
			tickCount = GetIosUptimeMs();
#else
			//由于 TickCount 属性值的值是32位有符号整数，因此，如果系统连续运行，TickCount 将从零递增到 Int32.MaxValue 大约24.9 天，
			//然后跳转到 Int32.MinValue，这是一个负数，然后在下一个24.9 天内递增为零
			//这里将负数转为整数，一轮周期就变为49.8天
			tickCount = Environment.TickCount;
			if (tickCount < 0)
			{
				tickCount = tickCount - int.MinValue + int.MaxValue;
			}
#endif
			return tickCount;
		}


#if UNITY_IOS
		/// <summary>
		/// 含睡眠时间的单调时钟刻度（Mach 时间单位，非纳秒）。
		/// libsystem 公开符号，__Internal 可直接解析，无需往 Xcode 工程注入任何原生代码。
		/// </summary>
		[DllImport("__Internal")]
		private static extern ulong mach_continuous_time();

		/// <summary>
		/// Mach 时间刻度到纳秒的换算系数（numer/denom，全机恒定）。
		/// </summary>
		private struct MachTimebaseInfo
		{
			public uint Numer;
			public uint Denom;
		}

		[DllImport("__Internal")]
		private static extern int mach_timebase_info(out MachTimebaseInfo info);

		private static uint s_machTimebaseNumer;  // 换算分子
		private static uint s_machTimebaseDenom;  // 换算分母（0=尚未查询）

		/// <summary>
		/// 获取 iOS 设备开机后经过的毫秒数：刻度 × numer ÷ denom = 纳秒，再转毫秒。
		/// timebase 全机恒定只查一次；换算系数异常时返回 0，由 GetUtcNow 的失败兜底分支接住。
		/// </summary>
		private static long GetIosUptimeMs()
		{
			if (s_machTimebaseDenom == 0)
			{
				mach_timebase_info(out var info);
				s_machTimebaseNumer = info.Numer;
				s_machTimebaseDenom = info.Denom > 0 ? info.Denom : 1;
			}

			var ticks = mach_continuous_time();
			var nanoseconds = ticks * s_machTimebaseNumer / s_machTimebaseDenom;
			return (long)(nanoseconds / 1_000_000);
		}
#endif


#if UNITY_ANDROID
		/// <summary>
		/// FindClass 返回的局部引用在当前 JNI 调用结束时失效，跨帧读取前需要转为全局引用。
		/// </summary>
		/// <returns>系统时钟类和方法是否都已就绪。</returns>
		private static bool TryInitAndroidClock()
		{
			var localClass = AndroidJNI.FindClass("android/os/SystemClock");
			if (localClass == IntPtr.Zero) return false;

			try
			{
				var methodId = AndroidJNI.GetStaticMethodID(localClass, "elapsedRealtime", "()J");
				if (methodId == IntPtr.Zero) return false;

				var globalClass = AndroidJNI.NewGlobalRef(localClass);
				if (globalClass == IntPtr.Zero) return false;

				s_androidElapsedRealtimeMethodId = methodId;
				s_androidSystemClockClass        = globalClass;
				return true;
			}
			finally
			{
				AndroidJNI.DeleteLocalRef(localClass);
			}
		}

		/// <summary>
		/// 退出时最后一次记录系统启动时间后再归还全局引用。
		/// </summary>
		private static void ReleaseAndroidClock()
		{
			if (s_androidSystemClockClass == IntPtr.Zero) return;
			AndroidJNI.DeleteGlobalRef(s_androidSystemClockClass);
			s_androidSystemClockClass        = IntPtr.Zero;
			s_androidElapsedRealtimeMethodId = IntPtr.Zero;
		}

		/// <summary>
		/// 获取安卓设备启动后经过的毫秒数，包含睡眠时间。
		/// </summary>
		/// <returns>单调时钟读数，获取失败时返回零。</returns>
		private static long GetAndroidTickCount()
		{
			try
			{
				if (s_androidSystemClockClass == IntPtr.Zero && !TryInitAndroidClock()) return 0;
				return AndroidJNI.CallStaticLongMethod(s_androidSystemClockClass, s_androidElapsedRealtimeMethodId, Array.Empty<jvalue>());
			}
			catch (Exception e)
			{
				Log("获取安卓端系统启动时间失败: " + e.Message);
				return 0;
			}
		}
#endif

		#endregion
	}
}

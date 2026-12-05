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
		private static IntPtr s_androidSystemClockClass;        // 缓存的 SystemClock 类引用（JNI 一次性查找）
		private static IntPtr s_androidElapsedRealtimeMethodId; // 缓存的 elapsedRealtime 方法ID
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
		/// 获取安卓端系统启动时间(毫秒)(必须在安卓真机上才有用) 无重置
		/// </summary>
		/// <returns></returns>
		private static long GetAndroidTickCount()
		{
			try
			{
				// jclass/jmethodID 仅首次查找（Unity 的 FindClass 返回全局引用，可跨调用缓存），
				// 之后每次调用只剩一次 CallStaticLongMethod JNI 往返——TickCount 是 GetUtcNow 每次调用的必经之路
				if (s_androidSystemClockClass == IntPtr.Zero)
				{
					var clazz = AndroidJNI.FindClass("android/os/SystemClock");
					if (clazz == IntPtr.Zero) return 0;

					var methodId = AndroidJNI.GetStaticMethodID(clazz, "elapsedRealtime", "()J");
					if (methodId == IntPtr.Zero) return 0;

					s_androidSystemClockClass        = clazz;
					s_androidElapsedRealtimeMethodId = methodId;
				}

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

using System;
using System.Threading;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	public static partial class Utility
	{
		/// <summary>
		/// 时间相关的实用函数：统一时间入口 + 时间戳/时间转换 + 跨天与天/周/月/年历法工具。
		///
		/// 【时间源：两条时间线，业务无需选择，<see cref="GetUtcNow"/> 自动切换】
		///     联机：心跳响应携带服务器时间戳，经 <see cref="SyncServerTime"/> 校准偏差（2s 死区防抖），
		///           此后 GetUtcNow = 真实系统时钟 + 服务器偏差 —— 服务器权威投影，改本地时钟/存档无效；
		///           断线期间已校准的偏差持续有效，重连后自动重新校准。
		///     单机：防作弊时钟兜底（TimeAntiCheating：NTP 优先 + TickCount 双源验证）。
		///
		/// 【用法】
		///     业务时间（活动/倒计时/每日重置/结算判定）一律用 <see cref="Now"/> / <see cref="NowMs"/>，
		///     不要用 DateTime.Now（可被玩家改表欺骗）；
		///     本地自然日展示用 NowLocal 系与周/月/年系列（基于 DateTime.Now）；UTC 展示用 NowUtc 系列。
		/// </summary>
		/// <remarks>
		/// 方法名约定：不带Ms的为秒级时间戳，带Ms的为毫秒级时间戳。
		/// 说明：时间源/转换/跨天在本文件，历法工具见 Utility.Time.Calendar.cs。
		/// </remarks>
		public static partial class Time
		{
			/// <summary>
			/// Unix纪元起点 1970-01-01 00:00:00 UTC 格林威治时间。主动声明，避免new DateTime(1970, 1, 1) 每次都会在堆上创建新对象
			/// </summary>
			public static readonly DateTime sr_UtcEpoch = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

			/// <summary>
			/// Unix纪元起点时间戳(刻度)
			/// 621355968000000000。0001-01-01 00:00:00 ~ 1970.1.1  00:00:00  之间的时间差刻度数
			/// </summary>
			public static readonly long sr_EpochTicks = sr_UtcEpoch.Ticks;

			/// <summary>
			/// 校时死区阈值（毫秒）：偏差变化小于该值不校准——避免网络往返抖动导致倒计时跳变
			/// </summary>
			private const long SYNC_TIME_THRESHOLD_MS = 2000;

			/// <summary>
			/// "未校准"哨兵：时钟偏差尚无有效值（真实偏差不可能是此值）。单机/未登录时走防作弊兜底
			/// </summary>
			private const long DIFF_UNSET = long.MinValue;

			/// <summary>
			/// 服务器与客户端的时钟偏差（毫秒）：服务器时间戳 − 客户端真实时钟戳。
			/// 由心跳校时（<see cref="SyncServerTime"/>）以 Interlocked 原子写入（防 32 位平台 long 撕裂），
			/// 联机后 <see cref="GetUtcNow"/> 据此投影出服务器权威时间。
			/// </summary>
			private static long s_diffTimeMs = DIFF_UNSET;

			#region 校时与统一时间入口

			/// <summary>
			/// 服务器校时（心跳响应调用）：按服务器时间戳校准时钟偏差。
			/// 死区：已校准且偏差变化小于 <see cref="SYNC_TIME_THRESHOLD_MS"/> 时忽略——
			/// 单次校准的误差来自网络往返的一半，小偏差大概率是抖动，直接校准会让倒计时跳变。
			/// </summary>
			/// <param name="serverTimestamp">服务器当前时间戳（毫秒）</param>
			public static void SyncServerTime(long serverTimestamp)
			{
				var clientTimestamp = (long)(DateTime.UtcNow - sr_UtcEpoch).TotalMilliseconds;
				var newDiff         = serverTimestamp - clientTimestamp;

				var current = Interlocked.Read(ref s_diffTimeMs);
				if (current != DIFF_UNSET && System.Math.Abs(newDiff - current) < SYNC_TIME_THRESHOLD_MS) return;

				Interlocked.Exchange(ref s_diffTimeMs, newDiff);
				FuLogger.LogInfo($"服务器时间校准完成，时钟偏差 {newDiff}ms（含网络往返误差）。");
			}

			/// <summary>
			/// 当前 UTC 时刻（业务唯一入口）：
			///   已校准（联机）→ 真实系统时钟 + 服务器偏差 —— 服务器权威投影，改本地时钟/存档无效；
			///   未校准（单机）→ 防作弊时钟（NTP + 双源验证）兜底。
			/// </summary>
			public static DateTime GetUtcNow()
			{
				var diff = Interlocked.Read(ref s_diffTimeMs);
				return diff != DIFF_UNSET ? DateTime.UtcNow.AddMilliseconds(diff) : TimeAntiCheating.GetUtcNow();
			}

			/// <summary>
			/// 当前时间戳(秒)。已校准=服务器权威时间；未校准=防作弊时钟
			/// </summary>
			public static long Now() => (GetUtcNow().Ticks - sr_EpochTicks) / TimeSpan.TicksPerSecond;

			/// <summary>
			/// 当前时间戳(毫秒)。已校准=服务器权威时间；未校准=防作弊时钟
			/// </summary>
			public static long NowMs() => (GetUtcNow().Ticks - sr_EpochTicks) / TimeSpan.TicksPerMillisecond;

			#endregion

			#region 时间转换相关

			/// <summary>
			/// 获取指定时间的时间戳(秒)
			/// </summary>
			/// <param name="timeDate">指定时间。</param>
			/// <param name="utc">是否使用UTC时间。</param>
			/// <returns>距离纪元时间的秒数。</returns>
			public static long TimeToTimestamp(DateTime timeDate, bool utc = false)
			{
				if (utc) return (long)(timeDate - sr_UtcEpoch).TotalSeconds;
				return (long)(timeDate - sr_UtcEpoch.ToLocalTime()).TotalSeconds;
			}

			/// <summary>
			/// 获取指定时间的时间戳(毫秒)
			/// </summary>
			/// <param name="timeDate">指定时间。</param>
			/// <param name="utc">是否使用UTC时间。</param>
			/// <returns>距离纪元时间的毫秒数。</returns>
			public static long TimeToTimestampMs(DateTime timeDate, bool utc = false)
			{
				if (utc) return (long)(timeDate - sr_UtcEpoch).TotalMilliseconds;
				return (long)(timeDate - sr_UtcEpoch.ToLocalTime()).TotalMilliseconds;
			}

			/// <summary>
			/// Unix时间戳(毫秒)转时间
			/// </summary>
			/// <param name="timestampMs">毫秒时间戳。</param>
			/// <param name="utc">是否使用UTC时间。</param>
			/// <returns>转换后的时间。</returns>
			public static DateTime TimestampMsToTime(long timestampMs, bool utc = false)
			{
				return utc ? sr_UtcEpoch.AddMilliseconds(timestampMs) : sr_UtcEpoch.ToLocalTime().AddMilliseconds(timestampMs);
			}

			/// <summary>
			/// 时间戳(秒)转时间
			/// </summary>
			/// <param name="timestamp">秒时间戳。</param>
			/// <param name="utc">是否使用UTC时间。</param>
			/// <returns>转换后的时间。</returns>
			public static DateTime TimestampToTime(long timestamp, bool utc = false)
			{
				return utc ? sr_UtcEpoch.AddSeconds(timestamp) : sr_UtcEpoch.ToLocalTime().AddSeconds(timestamp);
			}

			/// <summary>
			/// 将秒数转换成TimeSpan时间跨度
			/// </summary>
			/// <param name="seconds">秒</param>
			/// <returns></returns>
			public static TimeSpan SecondsToTimeSpan(int seconds) => TimeSpan.FromSeconds(seconds);

			/// <summary>
			/// 将Unix时间戳转换为相对于当前时间的时间间隔。
			/// 即计算当前时间与给定时间戳表示的时间之间的差值。
			/// </summary>
			/// <param name="timestampMs">Unix时间戳（毫秒）</param>
			/// <returns>从指定时间戳到当前时间的时间间隔</returns>
			public static TimeSpan GetElapsedTimeSince(long timestampMs) => TimeSpan.FromMilliseconds(NowMs() - timestampMs);

			/// <summary>
			/// 将Unix时间戳转换为相对于本地当前时间的时间间隔。
			/// 即计算本地当前时间与给定时间戳表示的时间之间的差值。
			/// </summary>
			/// <param name="timestampMs">Unix时间戳（毫秒）</param>
			/// <returns>从指定时间戳到本地当前时间的时间间隔</returns>
			/// <remarks>时间源为本地系统时钟（可被用户修改）；需要服务器权威时间请使用 <see cref="GetElapsedTimeSince"/>。</remarks>
			public static TimeSpan GetElapsedTimeSinceLocal(long timestampMs)
			{
				var timeSpan = DateTime.Now - TimestampMsToTime(timestampMs);
				return timeSpan;
			}

			#endregion

			#region 当前时间相关

			/// <summary>
			/// 获取当前本地时区的日期，格式为yyyyMMdd的整数
			/// </summary>
			/// <returns>返回一个8位整数，表示当前本地时区的日期。例如：20231225表示2023年12月25日</returns>
			/// <remarks>纯整数运算，无字符串分配与解析，高频调用安全。</remarks>
			public static int NowLocalDate()
			{
				var now = DateTime.Now;
				return now.Year * 10000 + now.Month * 100 + now.Day;
			}

			/// <summary>
			/// 获取当前UTC时区的日期，格式为yyyyMMdd的整数
			/// </summary>
			/// <returns>返回一个8位整数，表示当前UTC时区的日期。例如：20231225表示2023年12月25日</returns>
			/// <remarks>纯整数运算，无字符串分配与解析，高频调用安全。</remarks>
			public static int NowUtcDate()
			{
				var utcNow = GetUtcNow();
				return utcNow.Year * 10000 + utcNow.Month * 100 + utcNow.Day;
			}

			/// <summary>
			/// 获取当前UTC时间，格式为HHmmss的整数
			/// </summary>
			/// <returns>返回一个6位整数，表示当前UTC时间。例如：143045表示14:30:45</returns>
			/// <remarks>纯整数运算，无字符串分配与解析，高频调用安全。</remarks>
			public static int NowUtcTime()
			{
				var utcNow = GetUtcNow();
				return utcNow.Hour * 10000 + utcNow.Minute * 100 + utcNow.Second;
			}

			/// <summary>
			/// 获取当前本地时间，格式为HHmmss的整数
			/// </summary>
			/// <returns>返回一个6位整数，表示当前本地时间。例如：143045表示14:30:45</returns>
			/// <remarks>纯整数运算，无字符串分配与解析，高频调用安全。</remarks>
			public static int NowLocalTime()
			{
				var now = DateTime.Now;
				return now.Hour * 10000 + now.Minute * 100 + now.Second;
			}

			/// <summary>
			/// 获取当前UTC时间，格式为HHmmss的字符串
			/// </summary>
			/// <returns>返回一个6位字符串，表示当前UTC时间。例如：143045表示14:30:45</returns>
			/// <remarks>每次调用分配字符串，高频场景请使用 <see cref="NowUtcTime"/>。</remarks>
			public static string NowUtcTimeStr() => GetUtcNow().ToString("HHmmss");

			/// <summary>
			/// 获取当前本地时间，格式为HHmmss的字符串
			/// </summary>
			/// <returns>返回一个6位字符串，表示当前本地时间。例如：143045表示14:30:45</returns>
			/// <remarks>每次调用分配字符串，高频场景请使用 <see cref="NowLocalTime"/>。</remarks>
			public static string NowLocalTimeStr() => DateTime.Now.ToString("HHmmss");

			/// <summary>
			/// 获取当前本地时区时间的完整格式字符串
			/// </summary>
			/// <returns>返回格式为"yyyy-MM-dd-HH-mm-ss.fff K"的时间字符串，包含年-月-日-时-分-秒.毫秒 时区偏移。例如："2023-12-25-14-30-45.123 +08:00"</returns>
			public static string NowLocalDateTimeStr() => DateTime.Now.ToString("yyyy-MM-dd-HH-mm-ss.fff K");

			/// <summary>
			/// 获取当前UTC时区时间的完整格式字符串
			/// </summary>
			/// <returns>返回格式为"yyyy-MM-dd-HH-mm-ss.fff K"的UTC时间字符串，包含年-月-日-时-分-秒.毫秒 时区偏移。例如："2023-12-25-06-30-45.123 +00:00"</returns>
			public static string NowUtcDateTimeStr() => GetUtcNow().ToString("yyyy-MM-dd-HH-mm-ss.fff K");

			#endregion

			#region 跨越天数相关

			/// <summary>
			/// 获取指定时间戳到当前UTC时间之间跨越的天数。
			/// </summary>
			/// <param name="beginTimestamp">起始时间戳,从1970年1月1日以来经过的秒数。</param>
			/// <param name="hour">小时。</param>
			/// <returns>跨越的天数。</returns>
			public static int GetCrossDaysToNowUtc(long beginTimestamp, int hour = 0)
			{
				var begin = TimestampToTime(beginTimestamp, true);
				return GetCrossDaysToNowUtc(begin, hour);
			}

			/// <summary>
			/// 获取从指定日期到当前UTC日期之间跨越的天数。
			/// </summary>
			/// <param name="startTime">起始日期。</param>
			/// <param name="hour">小时。</param>
			/// <returns>跨越的天数。</returns>
			public static int GetCrossDaysToNowUtc(DateTime startTime, int hour = 0) => GetCrossDays(startTime, GetUtcNow(), hour);

			/// <summary>
			/// 获取两个UTC时间戳之间跨越的天数。
			/// </summary>
			/// <param name="beginTimestamp">开始时间戳(秒)，从1970年1月1日以来经过的秒数。</param>
			/// <param name="afterTimestamp">结束时间戳(秒)，从1970年1月1日以来经过的秒数。</param>
			/// <param name="hour">小时。</param>
			/// <returns>跨越的天数。</returns>
			public static int GetCrossDaysUtc(long beginTimestamp, long afterTimestamp, int hour = 0)
			{
				var begin = TimestampToTime(beginTimestamp, true);
				var after = TimestampToTime(afterTimestamp, true);
				return GetCrossDays(begin, after, hour);
			}


			/// <summary>
			/// 获取从指定日期到当前本地日期之间跨越的天数。
			/// </summary>
			/// <param name="beginTimestamp">起始日期。</param>
			/// <param name="hour">小时。</param>
			/// <returns>跨越的天数。</returns>
			public static int GetCrossDaysToNowLocal(long beginTimestamp, int hour = 0)
			{
				var begin = TimestampToTime(beginTimestamp);
				return GetCrossDaysToNowLocal(begin, hour);
			}

			/// <summary>
			/// 获取从指定日期到当前本地日期之间跨越的天数。
			/// </summary>
			/// <param name="startTime">起始日期。</param>
			/// <param name="hour">小时。</param>
			/// <returns>跨越的天数。</returns>
			public static int GetCrossDaysToNowLocal(DateTime startTime, int hour = 0) => GetCrossDays(startTime, DateTime.Now, hour);

			/// <summary>
			/// 获取两个本地时间戳之间的跨越的天数
			/// </summary>
			/// <param name="startTimestamp">开始时间戳(秒)</param>
			/// <param name="endTimestamp">结束时间戳(秒)</param>
			/// <returns>跨越的天数</returns>
			public static int GetCrossDaysLocal(long startTimestamp, long endTimestamp)
			{
				var startTime = TimestampToTime(startTimestamp);
				var endTime   = TimestampToTime(endTimestamp);
				return GetCrossDays(startTime, endTime);
			}

			/// <summary>
			/// 获取两个日期之间跨越的天数。
			/// </summary>
			/// <param name="startTime">起始日期。</param>
			/// <param name="endTime">结束日期。</param>
			/// <param name="hour">小时。</param>
			/// <returns>跨越的天数。</returns>
			public static int GetCrossDays(DateTime startTime, DateTime endTime, int hour = 0)
			{
				if (hour is < 0 or > 23)
					throw new ArgumentOutOfRangeException(nameof(hour), "小时必须在0-23之间");
				var days = (int)(endTime.Date - startTime.Date).TotalDays;
				if (startTime.Hour < hour) days++;
				if (endTime.Hour   < hour) days--;
				return days;
			}

			#endregion
		}
	}
}

using System;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	public static partial class Utility
	{
		/// <summary>
		/// 时间相关的实用函数：天/周/月/年历法工具（同一天判断、今日/明日、本周/下周、本月/下月、本年、指定日期区间）。
		/// </summary>
		public static partial class Time
		{
			#region 天相关

			/// <summary>
			/// 按照UTC时间判断两个时间戳是否是同一天
			/// </summary>
			/// <param name="timestamp1">时间戳1</param>
			/// <param name="timestamp2">时间戳2</param>
			/// <returns>是否是同一天</returns>
			public static bool IsSameDayByUtc(long timestamp1, long timestamp2)
			{
				var time1 = TimestampToTime(timestamp1, true);
				var time2 = TimestampToTime(timestamp2, true);
				return IsSameDay(time1, time2);
			}

			/// <summary>
			/// 按照本地时间判断两个时间戳是否是同一天
			/// </summary>
			/// <param name="timestamp1">时间戳1</param>
			/// <param name="timestamp2">时间戳2</param>
			/// <returns>是否是同一天</returns>
			public static bool IsSameDayByLocal(long timestamp1, long timestamp2)
			{
				var time1 = TimestampToTime(timestamp1);
				var time2 = TimestampToTime(timestamp2);
				return IsSameDay(time1, time2);
			}

			/// <summary>
			/// 判断两个时间是否是同一天
			/// </summary>
			/// <param name="time1">时间1</param>
			/// <param name="time2">时间2</param>
			/// <returns>是否是同一天</returns>
			public static bool IsSameDay(DateTime time1, DateTime time2)
			{
				return time1.Date.Year == time2.Date.Year && time1.Date.Month == time2.Date.Month && time1.Date.Day == time2.Date.Day;
			}

			/// <summary>
			/// 获取今天开始时间（本地时区）
			/// </summary>
			/// <returns>今天本地零点时间</returns>
			public static DateTime GetTodayStartTime() => GetUtcNow().ToLocalTime().Date;

			/// <summary>
			/// 获取今天开始时间戳（本地时区）
			/// </summary>
			/// <returns>今天本地零点时间戳(秒)</returns>
			public static long GetTodayStartTimestamp() => new DateTimeOffset(GetTodayStartTime()).ToUnixTimeSeconds();

			/// <summary>
			/// 获取今天结束时间（本地时区）
			/// </summary>
			/// <returns>今天本地23:59:59的时间</returns>
			public static DateTime GetTodayEndTime() => GetUtcNow().ToLocalTime().Date.AddDays(1).AddSeconds(-1);

			/// <summary>
			/// 获取今天结束时间戳（本地时区）
			/// </summary>
			/// <returns>今天本地23:59:59的时间戳(秒)</returns>
			public static long GetTodayEndTimestamp() => new DateTimeOffset(GetTodayEndTime()).ToUnixTimeSeconds();

			/// <summary>
			/// 获取明天开始时间（本地时区）
			/// </summary>
			/// <returns>明天本地零点时间</returns>
			public static DateTime GetTomorrowStartTime() => GetUtcNow().ToLocalTime().Date.AddDays(1);

			/// <summary>
			/// 获取明天开始时间戳（本地时区）
			/// </summary>
			/// <returns>明天本地零点时间戳(秒)</returns>
			public static long GetTomorrowStartTimestamp() => new DateTimeOffset(GetTomorrowStartTime()).ToUnixTimeSeconds();

			/// <summary>
			/// 获取明天结束时间（本地时区）
			/// </summary>
			/// <returns>明天本地23:59:59的时间</returns>
			public static DateTime GetTomorrowEndTime() => GetUtcNow().ToLocalTime().Date.AddDays(2).AddSeconds(-1);

			/// <summary>
			/// 获取明天结束时间戳（本地时区）
			/// </summary>
			/// <returns>明天本地23:59:59的时间戳(秒)</returns>
			public static long GetTomorrowEndTimestamp() => new DateTimeOffset(GetTomorrowEndTime()).ToUnixTimeSeconds();

			#endregion

			#region 周相关

			/// <summary>
			/// 判断当前时间是否与指定时间处于同一周。
			/// </summary>
			/// <param name="targetTime">指定时间。</param>
			/// <returns>如果当前时间与指定时间处于同一周，则为 true；否则为 false。</returns>
			public static bool IsSameWeek(long targetTime) => IsSameWeek(new DateTime(targetTime));

			/// <summary>
			/// 判断当前时间是否与指定时间处于同一周。
			/// </summary>
			/// <param name="targetDate">指定时间。</param>
			/// <returns>如果当前时间与指定时间处于同一周，则为 true；否则为 false。</returns>
			public static bool IsSameWeek(DateTime targetDate) => IsSameWeek(targetDate, DateTime.Now);

			/// <summary>
			/// 判断两个时间是否处于同一周。
			/// </summary>
			/// <param name="startDate">起始时间。</param>
			/// <param name="endDate">结束时间。</param>
			/// <returns>如果两个时间处于同一周，则为 true；否则为 false。</returns>
			public static bool IsSameWeek(DateTime startDate, DateTime endDate)
			{
				// 让start是较早的时间
				if (startDate > endDate) (startDate, endDate) = (endDate, startDate);

				var dayOfWeek                                     = (int)startDate.DayOfWeek;
				if (dayOfWeek == (int)DayOfWeek.Sunday) dayOfWeek = 7;

				// 获取较早时间所在周的周天的0点
				var startsWeekLastDate = startDate.AddDays(7 - dayOfWeek).Date;

				// 判断end是否在start所在周
				return startsWeekLastDate >= endDate.Date;
			}

			/// <summary>
			/// 获取在指定日期所在周中指定周几的日期。
			/// 如：传入2022年1月1日，周五，则返回2022年1月5日。
			/// </summary>
			/// <param name="dateTime">指定日期。</param>
			/// <param name="day">周几。</param>
			/// <returns>在指定日期所在周中指定周几的日期。</returns>
			public static DateTime GetDateOfWeek(DateTime dateTime, DayOfWeek day)
			{
				var tempDay               = (int)day;
				if (tempDay == 0) tempDay = 7;

				var dayOfWeek                 = (int)dateTime.DayOfWeek;
				if (dayOfWeek == 0) dayOfWeek = 7;

				return dateTime.AddDays(tempDay - dayOfWeek).Date;
			}

			/// <summary>
			/// 获取当前日期所在周中指定周几的日期。
			/// 如：传入周一，则返回当前日期所在周的周一的日期。
			/// </summary>
			/// <param name="day">周几。</param>
			/// <returns>当前日期所在周中指定周几的日期。</returns>
			public static DateTime GetNowDateOfWeek(DayOfWeek day) => GetDateOfWeek(DateTime.Now, day);

			/// <summary>
			/// 将DayOfWeek转换为中国习惯的星期数字
			/// </summary>
			/// <param name="dayOfWeek">系统星期枚举</param>
			/// <returns>中国星期数字(1=周一，7=周日)</returns>
			private static int GetChinaDayOfWeek(DayOfWeek dayOfWeek)
			{
				return dayOfWeek == DayOfWeek.Sunday ? 7 : (int)dayOfWeek;
			}

			/// <summary>
			/// 获取指定日期在中国对应的星期数字(1-7，1=周一，7=周日)
			/// </summary>
			/// <param name="date">要检查的日期，默认为当前时间</param>
			/// <returns>星期数字(1-7)</returns>
			public static int GetChinaWeekdayNumber(DateTime? date = null)
			{
				var targetDate = date ?? DateTime.Now;
				return GetChinaDayOfWeek(targetDate.DayOfWeek);
			}

			/// <summary>
			/// 获取本周开始时间
			/// </summary>
			/// <returns>本周一零点时间</returns>
			public static DateTime GetStartTimeThisWeek()
			{
				var now       = DateTime.Now;
				var dayOfWeek = (int)now.DayOfWeek;
				dayOfWeek = dayOfWeek == 0 ? 7 : dayOfWeek;
				return now.AddDays(1 - dayOfWeek).Date;
			}

			/// <summary>
			/// 获取本周开始时间戳
			/// </summary>
			/// <returns>本周一零点时间戳(秒)</returns>
			public static long GetStartTimestampThisWeek() => new DateTimeOffset(GetStartTimeThisWeek()).ToUnixTimeSeconds();

			/// <summary>
			/// 获取本周结束时间
			/// </summary>
			/// <returns>本周日23:59:59的时间</returns>
			public static DateTime GetEndTimeThisWeek() => GetStartTimeThisWeek().AddDays(7).AddSeconds(-1);

			/// <summary>
			/// 获取本周结束时间戳
			/// </summary>
			/// <returns>本周日23:59:59的时间戳(秒)</returns>
			public static long GetEndTimestampThisWeek() => new DateTimeOffset(GetEndTimeThisWeek()).ToUnixTimeSeconds();

			/// <summary>
			/// 获取下周开始时间
			/// </summary>
			/// <returns>下周一零点时间</returns>
			public static DateTime GetStartTimeNextWeek() => GetStartTimeThisWeek().AddDays(7);

			/// <summary>
			/// 获取下周开始时间戳
			/// </summary>
			/// <returns>下周一零点时间戳(秒)</returns>
			public static long GetStartTimestampNextWeek() => new DateTimeOffset(GetStartTimeNextWeek()).ToUnixTimeSeconds();

			/// <summary>
			/// 获取下周结束时间
			/// </summary>
			/// <returns>下周日23:59:59的时间</returns>
			public static DateTime GetEndTimeNextWeek() => GetStartTimeNextWeek().AddDays(7).AddSeconds(-1);

			/// <summary>
			/// 获取下周结束时间戳
			/// </summary>
			/// <returns>下周日23:59:59的时间戳(秒)</returns>
			public static long GetEndTimestampNextWeek() => new DateTimeOffset(GetEndTimeNextWeek()).ToUnixTimeSeconds();

			/// <summary>
			/// 获取指定日期所在周的开始时间
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>所在周周一零点时间</returns>
			public static DateTime GetStartTimeOfWeek(DateTime date)
			{
				var dayOfWeek = (int)date.DayOfWeek;
				dayOfWeek = dayOfWeek == 0 ? 7 : dayOfWeek;
				return date.AddDays(1 - dayOfWeek).Date;
			}

			/// <summary>
			/// 获取指定日期所在周的开始时间戳
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>所在周周一零点时间戳(秒)</returns>
			public static long GetStartTimestampOfWeek(DateTime date) => new DateTimeOffset(GetStartTimeOfWeek(date)).ToUnixTimeSeconds();

			/// <summary>
			/// 获取指定日期所在周的结束时间
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>所在周周日23:59:59的时间</returns>
			public static DateTime GetEndTimeOfWeek(DateTime date) => GetStartTimeOfWeek(date).AddDays(7).AddSeconds(-1);

			/// <summary>
			/// 获取指定日期所在周的结束时间戳
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>所在周周日23:59:59的时间戳(秒)</returns>
			public static long GetEndTimestampOfWeek(DateTime date) => new DateTimeOffset(GetEndTimeOfWeek(date)).ToUnixTimeSeconds();

			#endregion

			#region 月相关

			/// <summary>
			/// 获取本月开始时间
			/// </summary>
			/// <returns>本月1号零点时间</returns>
			public static DateTime GetStartTimeThisMonth() => new(DateTime.Now.Year, DateTime.Now.Month, 1);

			/// <summary>
			/// 获取本月开始时间戳
			/// </summary>
			/// <returns>本月1号零点时间戳(秒)</returns>
			public static long GetStartTimestampThisMonth() => new DateTimeOffset(GetStartTimeThisMonth()).ToUnixTimeSeconds();

			/// <summary>
			/// 获取本月结束时间
			/// </summary>
			/// <returns>本月最后一天23:59:59的时间</returns>
			public static DateTime GetEndTimeThisMonth() => GetStartTimeThisMonth().AddMonths(1).AddSeconds(-1);

			/// <summary>
			/// 获取本月结束时间戳
			/// </summary>
			/// <returns>本月最后一天23:59:59的时间戳(秒)</returns>
			public static long GetEndTimestampThisMonth() => new DateTimeOffset(GetEndTimeThisMonth()).ToUnixTimeSeconds();

			/// <summary>
			/// 获取下月开始时间
			/// </summary>
			/// <returns>下月1号零点时间</returns>
			public static DateTime GetStartTimeNextMonth() => GetStartTimeThisMonth().AddMonths(1);

			/// <summary>
			/// 获取下月开始时间戳
			/// </summary>
			/// <returns>下月1号零点时间戳(秒)</returns>
			public static long GetStartTimestampNextMonth() => new DateTimeOffset(GetStartTimeNextMonth()).ToUnixTimeSeconds();

			/// <summary>
			/// 获取下月结束时间
			/// </summary>
			/// <returns>下月最后一天23:59:59的时间</returns>
			public static DateTime GetEndTimeNextMonth() => GetStartTimeNextMonth().AddMonths(1).AddSeconds(-1);

			/// <summary>
			/// 获取下月结束时间戳
			/// </summary>
			/// <returns>下月最后一天23:59:59的时间戳(秒)</returns>
			public static long GetEndTimestampNextMonth() => new DateTimeOffset(GetEndTimeNextMonth()).ToUnixTimeSeconds();

			/// <summary>
			/// 获取指定日期所在月的开始时间
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>所在月1号零点时间</returns>
			public static DateTime GetStartTimeOfMonth(DateTime date) => new(date.Year, date.Month, 1);

			/// <summary>
			/// 获取指定日期所在月的开始时间戳
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>所在月1号零点时间戳(秒)</returns>
			public static long GetStartTimestampOfMonth(DateTime date) => new DateTimeOffset(GetStartTimeOfMonth(date)).ToUnixTimeSeconds();

			/// <summary>
			/// 获取指定日期所在月的结束时间
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>所在月最后一天23:59:59的时间</returns>
			public static DateTime GetEndTimeOfMonth(DateTime date) => GetStartTimeOfMonth(date).AddMonths(1).AddSeconds(-1);

			/// <summary>
			/// 获取指定日期所在月的结束时间戳
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>所在月最后一天23:59:59的时间戳(秒)</returns>
			public static long GetEndTimestampOfMonth(DateTime date) => new DateTimeOffset(GetEndTimeOfMonth(date)).ToUnixTimeSeconds();

			#endregion

			#region 年相关

			/// <summary>
			/// 获取本年开始时间
			/// </summary>
			/// <returns>本年1月1日零点时间</returns>
			public static DateTime GetStartTimeThisYear() => new(DateTime.Now.Year, 1, 1);

			/// <summary>
			/// 获取本年开始时间戳
			/// </summary>
			/// <returns>本年1月1日零点时间戳(秒)</returns>
			public static long GetStartTimestampThisYear() => new DateTimeOffset(GetStartTimeThisYear()).ToUnixTimeSeconds();

			/// <summary>
			/// 获取本年结束时间
			/// </summary>
			/// <returns>本年12月31日23:59:59的时间</returns>
			public static DateTime GetEndTimeThisYear() => GetStartTimeThisYear().AddYears(1).AddSeconds(-1);

			/// <summary>
			/// 获取本年结束时间戳
			/// </summary>
			/// <returns>本年12月31日23:59:59的时间戳(秒)</returns>
			public static long GetEndTimestampThisYear() => new DateTimeOffset(GetEndTimeThisYear()).ToUnixTimeSeconds();

			/// <summary>
			/// 获取指定日期所在年的开始时间
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>所在年1月1日零点时间</returns>
			public static DateTime GetStartTimeOfYear(DateTime date) => new(date.Year, 1, 1);

			/// <summary>
			/// 获取指定日期所在年的开始时间戳
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>所在年1月1日零点时间戳(秒)</returns>
			public static long GetStartTimestampOfYear(DateTime date) => new DateTimeOffset(GetStartTimeOfYear(date)).ToUnixTimeSeconds();

			/// <summary>
			/// 获取指定日期所在年的结束时间
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>所在年12月31日23:59:59的时间</returns>
			public static DateTime GetEndTimeOfYear(DateTime date) => GetStartTimeOfYear(date).AddYears(1).AddSeconds(-1);

			/// <summary>
			/// 获取指定日期所在年的结束时间戳
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>所在年12月31日23:59:59的时间戳(秒)</returns>
			public static long GetEndTimestampOfYear(DateTime date) => new DateTimeOffset(GetEndTimeOfYear(date)).ToUnixTimeSeconds();

			#endregion

			#region 指定日期相关

			/// <summary>
			/// 获取指定日期的开始时间
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>指定日期零点时间</returns>
			public static DateTime GetStartTimeOfDay(DateTime date) => date.Date;

			/// <summary>
			/// 获取指定日期的开始时间戳
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>指定日期零点时间戳(秒)</returns>
			public static long GetStartTimestampOfDay(DateTime date) => new DateTimeOffset(GetStartTimeOfDay(date)).ToUnixTimeSeconds();

			/// <summary>
			/// 获取指定日期的结束时间
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>指定日期23:59:59的时间</returns>
			public static DateTime GetEndTimeOfDay(DateTime date) => date.Date.AddDays(1).AddSeconds(-1);

			/// <summary>
			/// 获取指定日期的结束时间戳
			/// </summary>
			/// <param name="date">指定日期</param>
			/// <returns>指定日期23:59:59的时间戳(秒)</returns>
			public static long GetEndTimestampOfDay(DateTime date) => new DateTimeOffset(GetEndTimeOfDay(date)).ToUnixTimeSeconds();

			/// <summary>
			/// 获取指定时间是否在指定的时间范围内
			/// </summary>
			/// <param name="time">指定时间</param>
			/// <param name="startTime">开始时间</param>
			/// <param name="endTime">结束时间</param>
			/// <returns>是否在范围内</returns>
			public static bool IsTimeInRange(DateTime time, DateTime startTime, DateTime endTime)
			{
				return time >= startTime && time <= endTime;
			}

			/// <summary>
			/// 获取指定时间戳是否在指定的时间戳范围内
			/// </summary>
			/// <param name="timestamp">指定时间戳</param>
			/// <param name="startTimestamp">开始时间戳</param>
			/// <param name="endTimestamp">结束时间戳</param>
			/// <returns>是否在范围内</returns>
			public static bool IsTimestampInRange(long timestamp, long startTimestamp, long endTimestamp)
			{
				return timestamp >= startTimestamp && timestamp <= endTimestamp;
			}

			#endregion
		}
	}
}

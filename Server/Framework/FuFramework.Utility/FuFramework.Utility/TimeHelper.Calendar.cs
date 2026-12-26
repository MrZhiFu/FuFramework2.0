using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 按自然日或指定换日时间比较日期和星期。
/// </summary>
public static partial class TimeHelper
{
	/// <summary>
	/// 以当前协调世界时为终点统计换日次数。
	/// </summary>
	/// <param name="startTime">协调世界时下的起点。</param>
	/// <param name="hour">每天开始新一天的整点小时。</param>
	/// <returns>从起点至今跨过的换日次数。</returns>
	public static int GetCrossDays(DateTime startTime, int hour = 0)
	{
		return GetCrossDays(startTime, DateTime.UtcNow, hour);
	}

	/// <summary>
	/// 以当前本地时间为终点统计换日次数。
	/// </summary>
	/// <param name="startTime">本地时间下的起点。</param>
	/// <param name="hour">每天开始新一天的整点小时。</param>
	/// <returns>从起点至今跨过的换日次数。</returns>
	public static int GetCrossLocalDays(DateTime startTime, int hour = 0)
	{
		return GetCrossDays(startTime, DateTime.Now, hour);
	}

	/// <summary>
	/// 按协调世界时统计给定时刻至今跨过的换日次数。
	/// </summary>
	/// <param name="beginTimestamp">起点的 Unix 秒时间戳。</param>
	/// <param name="hour">每天开始新一天的整点小时。</param>
	/// <returns>从起点至今跨过的换日次数。</returns>
	public static int GetCrossDays(long beginTimestamp, int hour = 0)
	{
		return GetCrossDays(UtcToUtcDateTime(beginTimestamp), hour);
	}

	/// <summary>
	/// 按协调世界时统计两个时刻之间的换日次数。
	/// </summary>
	/// <param name="beginTimestamp">起点的 Unix 秒时间戳。</param>
	/// <param name="afterTimestamp">终点的 Unix 秒时间戳。</param>
	/// <param name="hour">每天开始新一天的整点小时。</param>
	/// <returns>从起点到终点跨过的换日次数。</returns>
	public static int GetCrossDays(long beginTimestamp, long afterTimestamp, int hour = 0)
	{
		var startTime = UtcToUtcDateTime(beginTimestamp);
		var endTime   = UtcToUtcDateTime(afterTimestamp);
		return GetCrossDays(startTime, endTime, hour);
	}

	/// <summary>
	/// 将换日时刻之前的时间归入前一天再计算日期差。
	/// </summary>
	/// <param name="startTime">起始时间。</param>
	/// <param name="endTime">与起点使用相同时区的终止时间。</param>
	/// <param name="hour">每天开始新一天的整点小时。</param>
	/// <returns>按换日规则计算的终止日期减起始日期。</returns>
	public static int GetCrossDays(DateTime startTime, DateTime endTime, int hour = 0)
	{
		var num = (int)(endTime.Date - startTime.Date).TotalDays;
		if (startTime.Hour < hour)
		{
			num++;
		}
		if (endTime.Hour < hour)
		{
			num--;
		}
		return num;
	}

	/// <summary>
	/// 根据本地午夜计算日期差。
	/// </summary>
	/// <param name="startTimestamp">起点的 Unix 秒时间戳。</param>
	/// <param name="endTimestamp">终点的 Unix 秒时间戳。</param>
	/// <returns>本地终止日期减起始日期。</returns>
	public static int GetCrossLocalDays(long startTimestamp, long endTimestamp)
	{
		var startTime = UtcToLocalDateTime(startTimestamp);
		var endTime   = UtcToLocalDateTime(endTimestamp);
		return GetCrossDays(startTime, endTime);
	}

	/// <summary>
	/// 按周一为每周首日判断该时刻是否在本周。
	/// </summary>
	/// <param name="start">按本地日期表示的 DateTime 刻度数，每刻度一百纳秒。</param>
	/// <returns>给定日期与当前本地日期在同一周时为真。</returns>
	public static bool IsNowSameWeek(long start)
	{
		return IsNowSameWeek(new DateTime(start));
	}

	/// <summary>
	/// 判断给定的本地时间是否在本周。
	/// </summary>
	/// <param name="start">待比较的本地时间。</param>
	/// <returns>日期落在本周一到周日之间时为真。</returns>
	public static bool IsNowSameWeek(DateTime start)
	{
		return IsSameWeek(start, DateTime.Now);
	}

	/// <summary>
	/// 按周一至周日划分自然周。
	/// </summary>
	/// <param name="start">第一个日期。</param>
	/// <param name="end">第二个日期。</param>
	/// <returns>两日期属于同一自然周时为真。</returns>
	public static bool IsSameWeek(DateTime start, DateTime end)
	{
		if (start > end) (start, end) = (end, start);
		return GetDayOfWeekTime(start, DayOfWeek.Sunday) >= end.Date;
	}

	/// <summary>
	/// 在指定日期所在的自然周查找某一天。
	/// </summary>
	/// <param name="dateTime">用于确定自然周的日期。</param>
	/// <param name="day">目标星期。</param>
	/// <returns>目标星期当天零点。</returns>
	public static DateTime GetDayOfWeekTime(DateTime dateTime, DayOfWeek day)
	{
		return dateTime.AddDays(GetChinaDayOfWeek(day) - GetChinaDayOfWeek(dateTime.DayOfWeek)).Date;
	}

	/// <summary>
	/// 在本地当前自然周查找某一天。
	/// </summary>
	/// <param name="day">目标星期。</param>
	/// <returns>目标星期当天零点。</returns>
	public static DateTime GetDayOfWeekTime(DayOfWeek day)
	{
		return GetDayOfWeekTime(DateTime.Now, day);
	}

	/// <summary>
	/// 将系统星期编号换为从周一开始的序号。
	/// </summary>
	/// <param name="day">星期枚举值。</param>
	/// <returns>周一到周日依次对应一到七。</returns>
	public static int GetChinaDayOfWeek(DayOfWeek day)
	{
		return day == DayOfWeek.Sunday ? 7 : (int)day;
	}

	/// <summary>
	/// 获取今天在本地自然周中的顺序。
	/// </summary>
	/// <returns>周一到周日依次对应一到七。</returns>
	public static int GetChinaDayOfWeek()
	{
		return GetChinaDayOfWeek(DateTime.Now.DayOfWeek);
	}

	/// <summary>
	/// 按协调世界时判断两个时刻是否在同一天。
	/// </summary>
	/// <param name="timestamp1">第一个时刻的 Unix 秒时间戳。</param>
	/// <param name="timestamp2">第二个时刻的 Unix 秒时间戳。</param>
	/// <returns>协调世界时日期一致时为真。</returns>
	public static bool IsUnixSameDay(long timestamp1, long timestamp2)
	{
		var time  = UtcToUtcDateTime(timestamp1);
		var time2 = UtcToUtcDateTime(timestamp2);
		return IsSameDay(time, time2);
	}

	/// <summary>
	/// 检查时间是否在指定闭区间内。
	/// </summary>
	/// <param name="time">待检查时间。</param>
	/// <param name="startTime">包含在内的起点。</param>
	/// <param name="endTime">包含在内的终点。</param>
	/// <returns>时间位于两端之间或等于任一端点时为真。</returns>
	public static bool IsTimeInRange(DateTime time, DateTime startTime, DateTime endTime)
	{
		return time >= startTime && time <= endTime;
	}

	/// <summary>
	/// 检查时间戳是否在指定闭区间内。
	/// </summary>
	/// <param name="timestamp">待检查的时间戳。</param>
	/// <param name="startTimestamp">使用同一单位的起始时间戳。</param>
	/// <param name="endTimestamp">使用同一单位的结束时间戳。</param>
	/// <returns>时间戳位于两端之间或等于任一端点时为真。</returns>
	public static bool IsTimestampInRange(long timestamp, long startTimestamp, long endTimestamp)
	{
		return timestamp >= startTimestamp && timestamp <= endTimestamp;
	}

	/// <summary>
	/// 按本地时区判断两个时刻是否在同一天。
	/// </summary>
	/// <param name="timestamp1">第一个时刻的 Unix 秒时间戳。</param>
	/// <param name="timestamp2">第二个时刻的 Unix 秒时间戳。</param>
	/// <returns>本地日期一致时为真。</returns>
	public static bool IsLocalSameDay(long timestamp1, long timestamp2)
	{
		var time  = UtcToLocalDateTime(timestamp1);
		var time2 = UtcToLocalDateTime(timestamp2);
		return IsSameDay(time, time2);
	}

	/// <summary>
	/// 忽略时分秒，比较两个日期。
	/// </summary>
	/// <param name="time1">第一个时间。</param>
	/// <param name="time2">第二个时间。</param>
	/// <returns>年月日全部相同时为真。</returns>
	public static bool IsSameDay(DateTime time1, DateTime time2)
	{
		return time1.Date == time2.Date;
	}
}

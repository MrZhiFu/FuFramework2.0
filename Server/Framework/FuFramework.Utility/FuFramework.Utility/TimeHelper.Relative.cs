using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 以本地日期为参照计算当前或下一周期的起止时间。
/// </summary>
public static partial class TimeHelper
{
	/// <summary>
	/// 获取今天起点。
	/// </summary>
	/// <returns>本地时间零点的日期与时间。</returns>
	public static DateTime GetTodayStartTime()
	{
		return DateTime.Today;
	}

	/// <summary>
	/// 获取今天起点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间零点对应的 Unix 秒时间戳。</returns>
	public static long GetTodayStartTimestamp()
	{
		return new DateTimeOffset(GetTodayStartTime()).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取今天终点。
	/// </summary>
	/// <returns>本地时间最后一整秒的日期与时间。</returns>
	public static DateTime GetTodayEndTime()
	{
		return DateTime.Today.AddDays(1.0).AddSeconds(-1.0);
	}

	/// <summary>
	/// 获取今天终点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间最后一整秒对应的 Unix 秒时间戳。</returns>
	public static long GetTodayEndTimestamp()
	{
		return new DateTimeOffset(GetTodayEndTime()).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取本周起点。
	/// </summary>
	/// <returns>本地时间周一零点的日期与时间。</returns>
	public static DateTime GetWeekStartTime()
	{
		return GetStartTimeOfWeek(DateTime.Now);
	}

	/// <summary>
	/// 获取本周起点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间周一零点对应的 Unix 秒时间戳。</returns>
	public static long GetWeekStartTimestamp()
	{
		return new DateTimeOffset(GetWeekStartTime()).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取本周终点。
	/// </summary>
	/// <returns>本地时间周日最后一整秒的日期与时间。</returns>
	public static DateTime GetWeekEndTime()
	{
		return GetWeekStartTime().AddDays(7.0).AddSeconds(-1.0);
	}

	/// <summary>
	/// 获取本周终点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间周日最后一整秒对应的 Unix 秒时间戳。</returns>
	public static long GetWeekEndTimestamp()
	{
		return new DateTimeOffset(GetWeekEndTime()).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取本月起点。
	/// </summary>
	/// <returns>本地时间首日零点的日期与时间。</returns>
	public static DateTime GetMonthStartTime()
	{
		return new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
	}

	/// <summary>
	/// 获取本月起点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间首日零点对应的 Unix 秒时间戳。</returns>
	public static long GetMonthStartTimestamp()
	{
		return new DateTimeOffset(GetMonthStartTime()).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取本月终点。
	/// </summary>
	/// <returns>本地时间最后一天最后一整秒的日期与时间。</returns>
	public static DateTime GetMonthEndTime()
	{
		return GetMonthStartTime().AddMonths(1).AddSeconds(-1.0);
	}

	/// <summary>
	/// 获取本月终点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间最后一天最后一整秒对应的 Unix 秒时间戳。</returns>
	public static long GetMonthEndTimestamp()
	{
		return new DateTimeOffset(GetMonthEndTime()).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取今年起点。
	/// </summary>
	/// <returns>本地时间元旦零点的日期与时间。</returns>
	public static DateTime GetYearStartTime()
	{
		return new DateTime(DateTime.Now.Year, 1, 1);
	}

	/// <summary>
	/// 获取今年起点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间元旦零点对应的 Unix 秒时间戳。</returns>
	public static long GetYearStartTimestamp()
	{
		return new DateTimeOffset(GetYearStartTime()).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取今年终点。
	/// </summary>
	/// <returns>本地时间最后一天最后一整秒的日期与时间。</returns>
	public static DateTime GetYearEndTime()
	{
		return GetYearStartTime().AddYears(1).AddSeconds(-1.0);
	}

	/// <summary>
	/// 获取今年终点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间最后一天最后一整秒对应的 Unix 秒时间戳。</returns>
	public static long GetYearEndTimestamp()
	{
		return new DateTimeOffset(GetYearEndTime()).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取明天起点。
	/// </summary>
	/// <returns>本地时间零点的日期与时间。</returns>
	public static DateTime GetTomorrowStartTime()
	{
		return DateTime.Today.AddDays(1.0);
	}

	/// <summary>
	/// 获取明天起点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间零点对应的 Unix 秒时间戳。</returns>
	public static long GetTomorrowStartTimestamp()
	{
		return new DateTimeOffset(GetTomorrowStartTime()).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取明天终点。
	/// </summary>
	/// <returns>本地时间最后一整秒的日期与时间。</returns>
	public static DateTime GetTomorrowEndTime()
	{
		return DateTime.Today.AddDays(2.0).AddSeconds(-1.0);
	}

	/// <summary>
	/// 获取明天终点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间最后一整秒对应的 Unix 秒时间戳。</returns>
	public static long GetTomorrowEndTimestamp()
	{
		return new DateTimeOffset(GetTomorrowEndTime()).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取下周起点。
	/// </summary>
	/// <returns>本地时间周一零点的日期与时间。</returns>
	public static DateTime GetNextWeekStartTime()
	{
		return GetWeekStartTime().AddDays(7.0);
	}

	/// <summary>
	/// 获取下周起点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间周一零点对应的 Unix 秒时间戳。</returns>
	public static long GetNextWeekStartTimestamp()
	{
		return new DateTimeOffset(GetNextWeekStartTime()).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取下周终点。
	/// </summary>
	/// <returns>本地时间周日最后一整秒的日期与时间。</returns>
	public static DateTime GetNextWeekEndTime()
	{
		return GetNextWeekStartTime().AddDays(7.0).AddSeconds(-1.0);
	}

	/// <summary>
	/// 获取下周终点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间周日最后一整秒对应的 Unix 秒时间戳。</returns>
	public static long GetNextWeekEndTimestamp()
	{
		return new DateTimeOffset(GetNextWeekEndTime()).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取下月起点。
	/// </summary>
	/// <returns>本地时间首日零点的日期与时间。</returns>
	public static DateTime GetNextMonthStartTime()
	{
		return GetMonthStartTime().AddMonths(1);
	}

	/// <summary>
	/// 获取下月起点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间首日零点对应的 Unix 秒时间戳。</returns>
	public static long GetNextMonthStartTimestamp()
	{
		return new DateTimeOffset(GetNextMonthStartTime()).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取下月终点。
	/// </summary>
	/// <returns>本地时间最后一天最后一整秒的日期与时间。</returns>
	public static DateTime GetNextMonthEndTime()
	{
		return GetNextMonthStartTime().AddMonths(1).AddSeconds(-1.0);
	}

	/// <summary>
	/// 获取下月终点的 Unix 秒时间戳。
	/// </summary>
	/// <returns>本地时间最后一天最后一整秒对应的 Unix 秒时间戳。</returns>
	public static long GetNextMonthEndTimestamp()
	{
		return new DateTimeOffset(GetNextMonthEndTime()).ToUnixTimeSeconds();
	}
}

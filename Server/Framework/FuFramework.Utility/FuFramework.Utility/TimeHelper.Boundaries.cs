using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 计算给定日期所在日、周、月、年的起止时间。
/// </summary>
public static partial class TimeHelper
{
	/// <summary>
	/// 获取指定日期当天起点。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>零点的日期与时间。</returns>
	public static DateTime GetStartTimeOfDay(DateTime date)
	{
		return date.Date;
	}

	/// <summary>
	/// 获取指定日期当天起点的 Unix 秒时间戳。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>零点对应的 Unix 秒时间戳。</returns>
	public static long GetStartTimestampOfDay(DateTime date)
	{
		return new DateTimeOffset(GetStartTimeOfDay(date)).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取指定日期当天终点。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>最后一整秒的日期与时间。</returns>
	public static DateTime GetEndTimeOfDay(DateTime date)
	{
		return date.Date.AddDays(1.0).AddSeconds(-1.0);
	}

	/// <summary>
	/// 获取指定日期当天终点的 Unix 秒时间戳。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>最后一整秒对应的 Unix 秒时间戳。</returns>
	public static long GetEndTimestampOfDay(DateTime date)
	{
		return new DateTimeOffset(GetEndTimeOfDay(date)).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取指定日期所在周起点。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>周一零点的日期与时间。</returns>
	public static DateTime GetStartTimeOfWeek(DateTime date)
	{
		return date.AddDays(1 - GetChinaDayOfWeek(date.DayOfWeek)).Date;
	}

	/// <summary>
	/// 获取指定日期所在周起点的 Unix 秒时间戳。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>周一零点对应的 Unix 秒时间戳。</returns>
	public static long GetStartTimestampOfWeek(DateTime date)
	{
		return new DateTimeOffset(GetStartTimeOfWeek(date)).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取指定日期所在周终点。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>周日最后一整秒的日期与时间。</returns>
	public static DateTime GetEndTimeOfWeek(DateTime date)
	{
		return GetStartTimeOfWeek(date).AddDays(7.0).AddSeconds(-1.0);
	}

	/// <summary>
	/// 获取指定日期所在周终点的 Unix 秒时间戳。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>周日最后一整秒对应的 Unix 秒时间戳。</returns>
	public static long GetEndTimestampOfWeek(DateTime date)
	{
		return new DateTimeOffset(GetEndTimeOfWeek(date)).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取指定日期所在月起点。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>首日零点的日期与时间。</returns>
	public static DateTime GetStartTimeOfMonth(DateTime date)
	{
		return new DateTime(date.Year, date.Month, 1);
	}

	/// <summary>
	/// 获取指定日期所在月起点的 Unix 秒时间戳。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>首日零点对应的 Unix 秒时间戳。</returns>
	public static long GetStartTimestampOfMonth(DateTime date)
	{
		return new DateTimeOffset(GetStartTimeOfMonth(date)).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取指定日期所在月终点。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>最后一天最后一整秒的日期与时间。</returns>
	public static DateTime GetEndTimeOfMonth(DateTime date)
	{
		return GetStartTimeOfMonth(date).AddMonths(1).AddSeconds(-1.0);
	}

	/// <summary>
	/// 获取指定日期所在月终点的 Unix 秒时间戳。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>最后一天最后一整秒对应的 Unix 秒时间戳。</returns>
	public static long GetEndTimestampOfMonth(DateTime date)
	{
		return new DateTimeOffset(GetEndTimeOfMonth(date)).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取指定日期所在年起点。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>元旦零点的日期与时间。</returns>
	public static DateTime GetStartTimeOfYear(DateTime date)
	{
		return new DateTime(date.Year, 1, 1);
	}

	/// <summary>
	/// 获取指定日期所在年起点的 Unix 秒时间戳。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>元旦零点对应的 Unix 秒时间戳。</returns>
	public static long GetStartTimestampOfYear(DateTime date)
	{
		return new DateTimeOffset(GetStartTimeOfYear(date)).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 获取指定日期所在年终点。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>最后一天最后一整秒的日期与时间。</returns>
	public static DateTime GetEndTimeOfYear(DateTime date)
	{
		return GetStartTimeOfYear(date).AddYears(1).AddSeconds(-1.0);
	}

	/// <summary>
	/// 获取指定日期所在年终点的 Unix 秒时间戳。
	/// </summary>
	/// <param name="date">用来确定日期范围的时间。</param>
	/// <returns>最后一天最后一整秒对应的 Unix 秒时间戳。</returns>
	public static long GetEndTimestampOfYear(DateTime date)
	{
		return new DateTimeOffset(GetEndTimeOfYear(date)).ToUnixTimeSeconds();
	}
}

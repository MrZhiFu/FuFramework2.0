using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 转换 Unix 时间戳、系统刻度与本地时间。
/// </summary>
public static partial class TimeHelper
{
	/// <summary>
	/// 读取当前时刻的 Unix 秒时间戳。
	/// </summary>
	/// <returns>自 Unix 纪元经过的整秒数。</returns>
	public static long UnixTimeSeconds()
	{
		return new DateTimeOffset(DateTime.UtcNow).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 读取当前时刻的 Unix 毫秒时间戳。
	/// </summary>
	/// <returns>自 Unix 纪元经过的整毫秒数。</returns>
	public static long UnixTimeMilliseconds()
	{
		return new DateTimeOffset(DateTime.UtcNow).ToUnixTimeMilliseconds();
	}

	/// <summary>
	/// 读取当前时刻的 Unix 秒时间戳。
	/// </summary>
	/// <returns>自 Unix 纪元经过的整秒数。</returns>
	public static long TimeSeconds()
	{
		return new DateTimeOffset(DateTime.Now).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 读取当前时刻的 Unix 毫秒时间戳。
	/// </summary>
	/// <returns>自 Unix 纪元经过的整毫秒数。</returns>
	public static long TimeMilliseconds()
	{
		return new DateTimeOffset(DateTime.Now).ToUnixTimeMilliseconds();
	}

	/// <summary>
	/// 将日期时间转换为 Unix 毫秒时间戳。
	/// </summary>
	/// <param name="time">待转换的时间。</param>
	/// <param name="utc">仅在输入未标明时区时生效，为真按协调世界时解释，否则按本地时间解释。</param>
	/// <returns>自 Unix 纪元经过的整毫秒数。</returns>
	public static long TimeToMilliseconds(DateTime time, bool utc = false)
	{
		if (time.Kind == DateTimeKind.Unspecified && utc)
		{
			time = DateTime.SpecifyKind(time, DateTimeKind.Utc);
		}
		return new DateTimeOffset(time).ToUnixTimeMilliseconds();
	}

	/// <summary>
	/// 将日期时间转换为 Unix 秒时间戳。
	/// </summary>
	/// <param name="time">待转换的时间。</param>
	/// <param name="utc">仅在输入未标明时区时生效，为真按协调世界时解释，否则按本地时间解释。</param>
	/// <returns>自 Unix 纪元经过的整秒数。</returns>
	public static long TimeToSecond(DateTime time, bool utc = false)
	{
		if (time.Kind == DateTimeKind.Unspecified && utc)
		{
			time = DateTime.SpecifyKind(time, DateTimeKind.Utc);
		}
		return new DateTimeOffset(time).ToUnixTimeSeconds();
	}

	/// <summary>
	/// 将 Unix 秒时间戳转换为系统刻度。
	/// </summary>
	/// <param name="timestampSeconds">自 Unix 纪元经过的秒数。</param>
	/// <returns>从公元元年元旦零点起算的刻度数，每刻度为一百纳秒。</returns>
	public static long TimestampToTicks(long timestampSeconds)
	{
		return timestampSeconds * TimeSpan.TicksPerSecond + EpochUtc.Ticks;
	}

	/// <summary>
	/// 将 Unix 毫秒时间戳转换为系统刻度。
	/// </summary>
	/// <param name="timestampMillisSeconds">自 Unix 纪元经过的毫秒数。</param>
	/// <returns>从公元元年元旦零点起算的刻度数，每刻度为一百纳秒。</returns>
	public static long TimestampMillisToTicks(long timestampMillisSeconds)
	{
		return timestampMillisSeconds * TimeSpan.TicksPerMillisecond + EpochUtc.Ticks;
	}

	/// <summary>
	/// 按毫秒精度计算给定时刻距今的时间。
	/// </summary>
	/// <param name="timestamp">起点的 Unix 毫秒时间戳。</param>
	/// <returns>当前时刻减去起点，起点在未来时为负。</returns>
	public static TimeSpan TimeSpanWithTimestamp(long timestamp)
	{
		return MillisecondsTimeStampToDateTime(UnixTimeMilliseconds(), utc: true) - MillisecondsTimeStampToDateTime(timestamp, utc: true);
	}

	/// <summary>
	/// 根据当前协调世界时计算给定时刻距今的时间。
	/// </summary>
	/// <param name="timestamp">起点的 Unix 毫秒时间戳。</param>
	/// <returns>保留系统时钟精度的时间差，起点在未来时为负。</returns>
	public static TimeSpan TimeSpanLocalWithTimestamp(long timestamp)
	{
		return DateTime.UtcNow - UtcMillisecondsToUtcDateTime(timestamp);
	}

	/// <summary>
	/// 将 Unix 毫秒时间戳还原为日期时间。
	/// </summary>
	/// <param name="timestamp">自 Unix 纪元经过的毫秒数。</param>
	/// <param name="utc">为真时返回协调世界时，否则返回本地时间。</param>
	/// <returns>指定时区下的日期与时间。</returns>
	public static DateTime MillisecondsTimeStampToDateTime(long timestamp, bool utc = false)
	{
		return utc ? UtcMillisecondsToUtcDateTime(timestamp) : UtcMillisecondsToDateTime(timestamp);
	}

	/// <summary>
	/// 将 Unix 秒时间戳还原为日期时间。
	/// </summary>
	/// <param name="timestamp">自 Unix 纪元经过的秒数。</param>
	/// <param name="utc">为真时返回协调世界时，否则返回本地时间。</param>
	/// <returns>指定时区下的日期与时间。</returns>
	public static DateTime TimestampToDateTime(long timestamp, bool utc = false)
	{
		return utc ? UtcToUtcDateTime(timestamp) : UtcToLocalDateTime(timestamp);
	}

	/// <summary>
	/// 获取当前本地时区的日期，格式为yyyyMMdd的整数
	/// </summary>
	/// <returns>返回一个8位整数，表示当前本地时区的日期。例如：20231225表示2023年12月25日</returns>
	public static int CurrentDateWithDay()
	{
		return Convert.ToInt32(DateTime.Now.ToString(DATE_FORMAT));
	}

	/// <summary>
	/// 获取当前UTC时区的日期，格式为yyyyMMdd的整数
	/// </summary>
	/// <returns>返回一个8位整数，表示当前UTC时区的日期。例如：20231225表示2023年12月25日</returns>
	public static int CurrentDateWithUtcDay()
	{
		return Convert.ToInt32(DateTime.UtcNow.ToString(DATE_FORMAT));
	}

	/// <summary>
	/// 获取当前UTC时间，格式为HHmmss的字符串
	/// </summary>
	/// <returns>返回一个6位字符串，表示当前UTC时间。例如：143045表示14:30:45</returns>
	public static string CurrentTimeWithUtcFullString()
	{
		return DateTime.UtcNow.ToString(TIME_FORMAT);
	}

	/// <summary>
	/// 获取当前本地时间，格式为HHmmss的字符串
	/// </summary>
	/// <returns>返回一个6位字符串，表示当前本地时间。例如：143045表示14:30:45</returns>
	public static string CurrentTimeWithLocalFullString()
	{
		return DateTime.Now.ToString(TIME_FORMAT);
	}

	/// <summary>
	/// 获取当前UTC时间，格式为HHmmss的整数
	/// </summary>
	/// <returns>返回一个6位整数，表示当前UTC时间。例如：143045表示14:30:45</returns>
	public static int CurrentTimeWithUtcTime()
	{
		return Convert.ToInt32(CurrentTimeWithUtcFullString());
	}

	/// <summary>
	/// 获取当前本地时间，格式为HHmmss的整数
	/// </summary>
	/// <returns>返回一个6位整数，表示当前本地时间。例如：143045表示14:30:45</returns>
	public static int CurrentTimeWithLocalTime()
	{
		return Convert.ToInt32(CurrentTimeWithLocalFullString());
	}

	/// <summary>
	/// 生成带毫秒和时区信息的本地时间文本。
	/// </summary>
	/// <returns>按年、月、日、时、分、秒、毫秒和偏移量排列的文本。</returns>
	public static string CurrentDateTimeWithFullString()
	{
		return DateTime.Now.ToString(FULL_FORMAT);
	}

	/// <summary>
	/// 生成带毫秒和时区信息的协调世界时文本。
	/// </summary>
	/// <returns>按年、月、日、时、分、秒、毫秒和时区标记排列的文本。</returns>
	public static string CurrentDateTimeWithUtcFullString()
	{
		return DateTime.UtcNow.ToString(FULL_FORMAT);
	}

	/// <summary>
	/// 将 Unix 秒时间戳还原为协调世界时。
	/// </summary>
	/// <param name="utcTimestamp">自 Unix 纪元经过的秒数。</param>
	/// <returns>对应的协调世界时。</returns>
	public static DateTime UtcToUtcDateTime(long utcTimestamp)
	{
		return DateTimeOffset.FromUnixTimeSeconds(utcTimestamp).UtcDateTime;
	}

	/// <summary>
	/// 将 Unix 毫秒时间戳还原为协调世界时。
	/// </summary>
	/// <param name="utcTimestampMilliseconds">自 Unix 纪元经过的毫秒数。</param>
	/// <returns>对应的协调世界时。</returns>
	public static DateTime UtcMillisecondsToUtcDateTime(long utcTimestampMilliseconds)
	{
		return DateTimeOffset.FromUnixTimeMilliseconds(utcTimestampMilliseconds).UtcDateTime;
	}

	/// <summary>
	/// 将 Unix 秒时间戳还原为本地时间。
	/// </summary>
	/// <param name="utcTimestamp">自 Unix 纪元经过的秒数。</param>
	/// <returns>对应的本地时间。</returns>
	public static DateTime UtcToLocalDateTime(long utcTimestamp)
	{
		return DateTimeOffset.FromUnixTimeSeconds(utcTimestamp).LocalDateTime;
	}

	/// <summary>
	/// 将 Unix 毫秒时间戳还原为本地时间。
	/// </summary>
	/// <param name="utcTimestampMilliseconds">自 Unix 纪元经过的毫秒数。</param>
	/// <returns>对应的本地时间。</returns>
	public static DateTime UtcMillisecondsToDateTime(long utcTimestampMilliseconds)
	{
		return DateTimeOffset.FromUnixTimeMilliseconds(utcTimestampMilliseconds).LocalDateTime;
	}
}

using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 时间换算的纪元和日期显示格式。
/// </summary>
public static partial class TimeHelper
{
	/// <summary>
	/// Unix 纪元在本地时区对应的日期与时间。
	/// </summary>
	public static readonly DateTime EpochLocal = DateTime.UnixEpoch.ToLocalTime();

	/// <summary>
	/// Unix 纪元，即协调世界时 1970 年元旦零点。
	/// </summary>
	public static readonly DateTime EpochUtc = DateTime.UnixEpoch;

	/// <summary>
	/// 用八位数字表示年月日。
	/// </summary>
	private const string DATE_FORMAT = "yyyyMMdd";

	/// <summary>
	/// 用六位数字表示时分秒。
	/// </summary>
	private const string TIME_FORMAT = "HHmmss";

	/// <summary>
	/// 带毫秒和时区信息的日期时间格式。
	/// </summary>
	private const string FULL_FORMAT = "yyyy-MM-dd-HH-mm-ss.fff K";
}

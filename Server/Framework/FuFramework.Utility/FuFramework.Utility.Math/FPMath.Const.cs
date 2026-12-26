// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 角度换算和近似比较使用的定点数值。
/// </summary>
public sealed partial class FPMath
{
	/// <summary>
	/// 定点数表示的圆周率。
	/// </summary>
	public static FP Pi = FP.Pi;

	/// <summary>
	/// 直角对应的弧度值。
	/// </summary>
	public static FP PiOver2 = FP.PiOver2;

	/// <summary>
	/// 一个小值，通常用于判断数值结果是否为零。
	/// </summary>
	public static FP Epsilon = FP.Epsilon;

	/// <summary>
	/// 角度转弧度的乘数。
	/// </summary>
	public static FP Deg2Rad = FP.Deg2Rad;

	/// <summary>
	/// 弧度转角度的常量。
	/// </summary>
	public static FP Rad2Deg = FP.Rad2Deg;

	/// <summary>
	/// 用于表示上界的最大有限定点数。
	/// </summary>
	public static FP Infinity = FP.MaxValue;
}

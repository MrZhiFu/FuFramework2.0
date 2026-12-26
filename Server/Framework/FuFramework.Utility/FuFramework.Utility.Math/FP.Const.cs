// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 定点数的位宽、特殊值与常用换算系数。
/// </summary>
public partial struct FP
{
	/// <summary>
	/// 可写入原始字段的最大整数，表示正无穷。
	/// </summary>
	public const long MAX_VALUE = long.MaxValue;

	/// <summary>
	/// 可写入原始字段的最小整数，表示非数。
	/// </summary>
	public const long MIN_VALUE = long.MinValue;

	/// <summary>
	/// 定点数的位数。
	/// </summary>
	public const int NUM_BITS = 64;

	/// <summary>
	/// 小数位数。
	/// </summary>
	public const int FRACTIONAL_PLACES = 32;

	/// <summary>
	/// 表示 1 的定点数值。
	/// </summary>
	public const long ONE = 4294967296L;

	/// <summary>
	/// 表示 10 的定点数值。
	/// </summary>
	public const long TEN = 42949672960L;

	/// <summary>
	/// 表示 0.5 的定点数值。
	/// </summary>
	public const long HALF = 2147483648L;

	/// <summary>
	/// 表示 2π 的定点数值。
	/// </summary>
	public const long PI_TIMES_2 = 26986075409L;

	/// <summary>
	/// 表示 π 的定点数值。
	/// </summary>
	public const long PI = 13493037704L;

	/// <summary>
	/// 表示 π/2 的定点数值。
	/// </summary>
	public const long PI_OVER_2 = 6746518852L;

	/// <summary>
	/// 自然对数 ln(2) 的原始值。
	/// </summary>
	public const long LN2 = 2977044471L;

	/// <summary>
	/// 以 2 为底的指数上限 31 的原始值。
	/// </summary>
	public const long LOG2MAX = 133143986176L;

	/// <summary>
	/// 以 2 为底的指数下限 -32 的原始值。
	/// </summary>
	public const long LOG2MIN = -137438953472L;

	/// <summary>
	/// 每张三角函数表包含的采样点数。
	/// </summary>
	public const int LUT_SIZE = 205887;

	/// <summary>
	/// 两个相邻定点数相差的十进制数值。
	/// </summary>
	public static readonly decimal Precision = (decimal)new FP(1L);

	/// <summary>
	/// 除去正无穷标记后的最大有限值。
	/// </summary>
	public static readonly FP MaxValue = new(9223372036854775806L);

	/// <summary>
	/// 除去非数和负无穷标记后的最小有限值。
	/// </summary>
	public static readonly FP MinValue = new(-9223372036854775806L);

	/// <summary>
	/// 表示 1 的定点数实例。
	/// </summary>
	public static readonly FP One = new(ONE);

	/// <summary>
	/// 表示 10 的定点数实例。
	/// </summary>
	public static readonly FP Ten = new(TEN);

	/// <summary>
	/// 表示 0.5 的定点数实例。
	/// </summary>
	public static readonly FP Half = new(HALF);

	/// <summary>
	/// 表示 0 的定点数实例。
	/// </summary>
	public static readonly FP Zero = default(FP);

	/// <summary>
	/// 表示正无穷大的定点数实例。
	/// </summary>
	public static readonly FP PositiveInfinity = new(long.MaxValue);

	/// <summary>
	/// 表示负无穷大的定点数实例。
	/// </summary>
	public static readonly FP NegativeInfinity = new(-9223372036854775807L);

	/// <summary>
	/// 表示 NaN 的定点数实例。
	/// </summary>
	public static readonly FP NaN = new(long.MinValue);

	/// <summary>
	/// 表示 0.1 的定点数实例。
	/// </summary>
	public static readonly FP EN1 = One / 10;

	/// <summary>
	/// 表示 0.01 的定点数实例。
	/// </summary>
	public static readonly FP EN2 = One / 100;

	/// <summary>
	/// 表示 0.001 的定点数实例。
	/// </summary>
	public static readonly FP EN3 = One / 1000;

	/// <summary>
	/// 表示 0.0001 的定点数实例。
	/// </summary>
	public static readonly FP EN4 = One / 10000;

	/// <summary>
	/// 表示 0.00001 的定点数实例。
	/// </summary>
	public static readonly FP EN5 = One / 100000;

	/// <summary>
	/// 表示 0.000001 的定点数实例。
	/// </summary>
	public static readonly FP EN6 = One / 1000000;

	/// <summary>
	/// 表示 0.0000001 的定点数实例。
	/// </summary>
	public static readonly FP EN7 = One / 10000000;

	/// <summary>
	/// 表示 0.00000001 的定点数实例。
	/// </summary>
	public static readonly FP EN8 = One / 100000000;

	/// <summary>
	/// 比较定点数时使用的容差，约为千分之一。
	/// </summary>
	public static readonly FP Epsilon = EN3;

	/// <summary>
	/// 表示 π 的定点数实例。
	/// </summary>
	public static readonly FP Pi = new(PI);

	/// <summary>
	/// 表示 π/2 的定点数实例。
	/// </summary>
	public static readonly FP PiOver2 = new(PI_OVER_2);

	/// <summary>
	/// 表示 2π 的定点数实例。
	/// </summary>
	public static readonly FP PiTimes2 = new(PI_TIMES_2);

	/// <summary>
	/// 圆周率的倒数 1/π。
	/// </summary>
	public static readonly FP PiInv = (FP)0.3183098861837906715377675267m;

	/// <summary>
	/// 半圆周率的倒数 2/π。
	/// </summary>
	public static readonly FP PiOver2Inv = (FP)0.6366197723675813430755350535m;

	/// <summary>
	/// 将角度换算成弧度时使用的乘数。
	/// </summary>
	public static readonly FP Deg2Rad = Pi / new FP(180);

	/// <summary>
	/// 将弧度换算成角度时使用的乘数。
	/// </summary>
	public static readonly FP Rad2Deg = new FP(180) / Pi;

	/// <summary>
	/// 将第一象限的弧度换算成查表索引时使用的乘数。
	/// </summary>
	public static readonly FP LutInterval = (LUT_SIZE - 1) / PiOver2;

	/// <summary>
	/// 计算 2 的幂时使用的指数上限。
	/// </summary>
	public static readonly FP Log2Max = new(LOG2MAX);

	/// <summary>
	/// 计算 2 的幂时使用的指数下限。
	/// </summary>
	public static readonly FP Log2Min = new(LOG2MIN);

	/// <summary>
	/// 在二进制对数和自然对数之间换算用的 ln(2)。
	/// </summary>
	public static readonly FP Ln2 = new(LN2);
}

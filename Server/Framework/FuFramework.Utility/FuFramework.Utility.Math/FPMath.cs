// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 定点数的比较、取整、三角函数和幂运算。
/// </summary>
public sealed partial class FPMath
{
	/// <summary>
	/// 获取平方根。
	/// </summary>
	/// <param name="number">要计算平方根的数字。</param>
	/// <returns>返回平方根的值。</returns>
	public static FP Sqrt(FP number)
	{
		return FP.Sqrt(number);
	}

	/// <summary>
	/// 获取两个值中的最大值。
	/// </summary>
	/// <param name="val1">第一个值。</param>
	/// <param name="val2">第二个值。</param>
	/// <returns>返回较大的值。</returns>
	public static FP Max(FP val1, FP val2)
	{
		if (!(val1 > val2))
		{
			return val2;
		}
		return val1;
	}

	/// <summary>
	/// 获取两个值中的最小值。
	/// </summary>
	/// <param name="val1">第一个值。</param>
	/// <param name="val2">第二个值。</param>
	/// <returns>返回较小的值。</returns>
	public static FP Min(FP val1, FP val2)
	{
		if (!(val1 < val2))
		{
			return val2;
		}
		return val1;
	}

	/// <summary>
	/// 获取三个值中的最大值。
	/// </summary>
	/// <param name="val1">第一个值。</param>
	/// <param name="val2">第二个值。</param>
	/// <param name="val3">第三个值。</param>
	/// <returns>返回较大的值。</returns>
	public static FP Max(FP val1, FP val2, FP val3)
	{
		var fP = ((val1 > val2) ? val1 : val2);
		if (!(fP > val3))
		{
			return val3;
		}
		return fP;
	}

	/// <summary>
	/// 返回一个在 [min,max] 范围内的数字。
	/// </summary>
	/// <param name="value">要限制的值。</param>
	/// <param name="min">最小值。</param>
	/// <param name="max">最大值。</param>
	/// <returns>返回限制后的值。</returns>
	public static FP Clamp(FP value, FP min, FP max)
	{
		if (value < min)
		{
			value = min;
			return value;
		}
		if (value > max)
		{
			value = max;
		}
		return value;
	}

	/// <summary>
	/// 返回一个在 [FP.Zero, FP.One] 范围内的数字。
	/// </summary>
	/// <param name="value">要限制的值。</param>
	/// <returns>返回限制后的值。</returns>
	public static FP Clamp01(FP value)
	{
		if (value < FP.Zero)
		{
			return FP.Zero;
		}
		if (value > FP.One)
		{
			return FP.One;
		}
		return value;
	}

	/// <summary>
	/// 取三阶矩阵中每个元素的绝对值。
	/// </summary>
	/// <param name="matrix">原矩阵。</param>
	/// <param name="result">逐元素取绝对值后的矩阵。</param>
	public static void Absolute(ref FPMatrix matrix, out FPMatrix result)
	{
		result.M11 = FP.Abs(matrix.M11);
		result.M12 = FP.Abs(matrix.M12);
		result.M13 = FP.Abs(matrix.M13);
		result.M21 = FP.Abs(matrix.M21);
		result.M22 = FP.Abs(matrix.M22);
		result.M23 = FP.Abs(matrix.M23);
		result.M31 = FP.Abs(matrix.M31);
		result.M32 = FP.Abs(matrix.M32);
		result.M33 = FP.Abs(matrix.M33);
	}

	/// <summary>
	/// 计算正弦。
	/// </summary>
	/// <param name="value">以弧度表示的角。</param>
	/// <returns>该角的正弦值。</returns>
	public static FP Sin(FP value)
	{
		return FP.Sin(value);
	}

	/// <summary>
	/// 计算余弦。
	/// </summary>
	/// <param name="value">以弧度表示的角。</param>
	/// <returns>该角的余弦值。</returns>
	public static FP Cos(FP value)
	{
		return FP.Cos(value);
	}

	/// <summary>
	/// 计算正切。
	/// </summary>
	/// <param name="value">以弧度表示的角。</param>
	/// <returns>该角的正切值。</returns>
	public static FP Tan(FP value)
	{
		return FP.Tan(value);
	}

	/// <summary>
	/// 计算反正弦。
	/// </summary>
	/// <param name="value">范围为负一到一的正弦值。</param>
	/// <returns>以弧度表示的角。</returns>
	public static FP Asin(FP value)
	{
		return FP.Asin(value);
	}

	/// <summary>
	/// 计算反余弦。
	/// </summary>
	/// <param name="value">范围为负一到一的余弦值。</param>
	/// <returns>以弧度表示的角。</returns>
	public static FP Acos(FP value)
	{
		return FP.Acos(value);
	}

	/// <summary>
	/// 计算反正切。
	/// </summary>
	/// <param name="value">正切值。</param>
	/// <returns>以弧度表示的角。</returns>
	public static FP Atan(FP value)
	{
		return FP.Atan(value);
	}

	/// <summary>
	/// 根据坐标求极角。
	/// </summary>
	/// <param name="y">纵坐标。</param>
	/// <param name="x">横坐标。</param>
	/// <returns>从正横轴起算的弧度角。</returns>
	public static FP Atan2(FP y, FP x)
	{
		return FP.Atan2(y, x);
	}

	/// <summary>
	/// 返回小于或等于指定数字的最大整数。
	/// </summary>
	/// <param name="value">要计算的值。</param>
	/// <returns>返回小于或等于指定数字的最大整数。</returns>
	public static FP Floor(FP value)
	{
		return FP.Floor(value);
	}

	/// <summary>
	/// 返回大于或等于指定数字的最小整数。
	/// </summary>
	/// <param name="value">要计算的值。</param>
	/// <returns>返回大于或等于指定数字的最小整数。</returns>
	public static FP Ceiling(FP value)
	{
		return FP.Ceiling(value);
	}

	/// <summary>
	/// 将值四舍五入到最接近的整数值。
	/// 如果值恰好在偶数和奇数之间，则返回偶数值。
	/// </summary>
	/// <param name="value">要四舍五入的值。</param>
	/// <returns>返回四舍五入后的值。</returns>
	public static FP Round(FP value)
	{
		return FP.Round(value);
	}

	/// <summary>
	/// 判断定点数的符号。
	/// </summary>
	/// <param name="value">待判断的定点数。</param>
	/// <returns>正数、零和负数分别返回 1、0 和 -1。</returns>
	public static int Sign(FP value)
	{
		return FP.Sign(value);
	}

	/// <summary>
	/// 计算定点数的绝对值。
	/// </summary>
	/// <param name="value">待取绝对值的定点数。</param>
	/// <returns>原始值为最小长整数时返回最大有限值，其余返回绝对值。</returns>
	public static FP Abs(FP value)
	{
		return FP.Abs(value);
	}

	/// <summary>
	/// 返回两个值之间的距离。
	/// </summary>
	/// <param name="value1">第一个值。</param>
	/// <param name="value2">第二个值。</param>
	/// <returns>返回两个值之间的距离。</returns>
	public static FP Distance(FP value1, FP value2)
	{
		return FP.Abs(value1 - value2);
	}

	/// <summary>
	/// 计算以 2 为底的幂。
	/// </summary>
	/// <param name="x">可以带小数的指数。</param>
	/// <returns>定点数表示的幂值。</returns>
	internal static FP Pow2(FP x)
	{
		return FP.Pow2(x);
	}

	/// <summary>
	/// 计算正数的二进制对数。
	/// </summary>
	/// <param name="x">必须大于零的真数。</param>
	/// <returns>以 2 为底的对数。</returns>
	internal static FP Log2(FP x)
	{
		return FP.Log2(x);
	}

	/// <summary>
	/// 通过二进制对数计算幂，指数为零时直接返回一。
	/// </summary>
	/// <param name="b">非负底数。</param>
	/// <param name="exp">定点指数。</param>
	/// <returns>幂值，零的负次幂按约定返回最大有限值。</returns>
	public static FP Pow(FP b, FP exp)
	{
		if (b == FP.One)
		{
			return FP.One;
		}
		if (exp.RawValue == 0L)
		{
			return FP.One;
		}
		if (b.RawValue == 0L)
		{
			if (exp.RawValue < 0)
			{
				return FP.MaxValue;
			}
			return FP.Zero;
		}
		var fP = Log2(b);
		return Pow2(exp * fP);
	}
}

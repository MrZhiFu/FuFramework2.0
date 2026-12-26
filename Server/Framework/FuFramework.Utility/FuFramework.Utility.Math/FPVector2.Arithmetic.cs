// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 二维向量的分量运算和运算符。
/// </summary>
public partial struct FPVector2
{
	/// <summary>
	/// 计算两个 FPVector2 的和。
	/// </summary>
	/// <param name="value1">第一个 FPVector2。</param>
	/// <param name="value2">第二个 FPVector2。</param>
	/// <returns>两个 FPVector2 的和。</returns>
	public static FPVector2 Add(FPVector2 value1, FPVector2 value2)
	{
		value1.x += value2.x;
		value1.y += value2.y;
		return value1;
	}

	/// <summary>
	/// 计算两个 FPVector2 的和。
	/// </summary>
	/// <param name="value1">第一个 FPVector2。</param>
	/// <param name="value2">第二个 FPVector2。</param>
	/// <param name="result">两个 FPVector2 的和。</param>
	public static void Add(ref FPVector2 value1, ref FPVector2 value2, out FPVector2 result)
	{
		result.x = value1.x + value2.x;
		result.y = value1.y + value2.y;
	}

	/// <summary>
	/// 计算两个向量的除法。
	/// </summary>
	/// <param name="value1">被除数向量。</param>
	/// <param name="value2">除数向量。</param>
	/// <returns>两个向量的除法结果。</returns>
	public static FPVector2 Divide(FPVector2 value1, FPVector2 value2)
	{
		value1.x /= value2.x;
		value1.y /= value2.y;
		return value1;
	}

	/// <summary>
	/// 计算两个向量的除法。
	/// </summary>
	/// <param name="value1">被除数向量。</param>
	/// <param name="value2">除数向量。</param>
	/// <param name="result">两个向量的除法结果。</param>
	public static void Divide(ref FPVector2 value1, ref FPVector2 value2, out FPVector2 result)
	{
		result.x = value1.x / value2.x;
		result.y = value1.y / value2.y;
	}

	/// <summary>
	/// 计算向量与标量的除法。
	/// </summary>
	/// <param name="value1">被除数向量。</param>
	/// <param name="divider">除数标量。</param>
	/// <returns>向量与标量的除法结果。</returns>
	public static FPVector2 Divide(FPVector2 value1, FP divider)
	{
		var fP = 1 / divider;
		value1.x *= fP;
		value1.y *= fP;
		return value1;
	}

	/// <summary>
	/// 计算向量与标量的除法。
	/// </summary>
	/// <param name="value1">被除数向量。</param>
	/// <param name="divider">除数标量。</param>
	/// <param name="result">向量与标量的除法结果。</param>
	public static void Divide(ref FPVector2 value1, FP divider, out FPVector2 result)
	{
		var fP   = 1 / divider;
		result.x = value1.x * fP;
		result.y = value1.y * fP;
	}

	/// <summary>
	/// 按元素缩放向量。
	/// </summary>
	/// <param name="other">缩放因子向量。</param>
	public void Scale(FPVector2 other)
	{
		x *= other.x;
		y *= other.y;
	}

	/// <summary>
	/// 按元素缩放两个向量。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>缩放后的向量。</returns>
	public static FPVector2 Scale(FPVector2 value1, FPVector2 value2)
	{
		var result = default(FPVector2);
		result.x   = value1.x * value2.x;
		result.y   = value1.y * value2.y;
		return result;
	}

	/// <summary>
	/// 按元素乘法操作两个向量。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>乘法结果。</returns>
	public static FPVector2 Multiply(FPVector2 value1, FPVector2 value2)
	{
		value1.x *= value2.x;
		value1.y *= value2.y;
		return value1;
	}

	/// <summary>
	/// 将向量与标量相乘。
	/// </summary>
	/// <param name="value1">向量。</param>
	/// <param name="scaleFactor">标量。</param>
	/// <returns>乘法结果。</returns>
	public static FPVector2 Multiply(FPVector2 value1, FP scaleFactor)
	{
		value1.x *= scaleFactor;
		value1.y *= scaleFactor;
		return value1;
	}

	/// <summary>
	/// 将向量与标量相乘，并将结果存储在输出参数中。
	/// </summary>
	/// <param name="value1">向量。</param>
	/// <param name="scaleFactor">标量。</param>
	/// <param name="result">乘法结果。</param>
	public static void Multiply(ref FPVector2 value1, FP scaleFactor, out FPVector2 result)
	{
		result.x = value1.x * scaleFactor;
		result.y = value1.y * scaleFactor;
	}

	/// <summary>
	/// 按元素乘法操作两个向量，并将结果存储在输出参数中。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <param name="result">乘法结果。</param>
	public static void Multiply(ref FPVector2 value1, ref FPVector2 value2, out FPVector2 result)
	{
		result.x = value1.x * value2.x;
		result.y = value1.y * value2.y;
	}

	/// <summary>
	/// 取向量的负值。
	/// </summary>
	/// <param name="value">输入向量。</param>
	/// <returns>负值向量。</returns>
	public static FPVector2 Negate(FPVector2 value)
	{
		value.x = -value.x;
		value.y = -value.y;
		return value;
	}

	/// <summary>
	/// 取向量的负值，并将结果存储在输出参数中。
	/// </summary>
	/// <param name="value">输入向量。</param>
	/// <param name="result">负值向量。</param>
	public static void Negate(ref FPVector2 value, out FPVector2 result)
	{
		result.x = -value.x;
		result.y = -value.y;
	}

	/// <summary>
	/// 计算两个向量的差。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>两个向量的差。</returns>
	public static FPVector2 Subtract(FPVector2 value1, FPVector2 value2)
	{
		value1.x -= value2.x;
		value1.y -= value2.y;
		return value1;
	}

	/// <summary>
	/// 计算两个向量的差，并将结果存储在输出参数中。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <param name="result">两个向量的差。</param>
	public static void Subtract(ref FPVector2 value1, ref FPVector2 value2, out FPVector2 result)
	{
		result.x = value1.x - value2.x;
		result.y = value1.y - value2.y;
	}

	/// <summary>
	/// 取反运算符，返回一个新的 FPVector2，其 x 和 y 分量为原向量的相反数。
	/// </summary>
	/// <param name="value">要取反的 FPVector2。</param>
	/// <returns>取反后的 FPVector2。</returns>
	public static FPVector2 operator -(FPVector2 value)
	{
		value.x = -value.x;
		value.y = -value.y;
		return value;
	}

	/// <summary>
	/// 判断两个 FPVector2 是否相等。
	/// </summary>
	/// <param name="value1">第一个 FPVector2。</param>
	/// <param name="value2">第二个 FPVector2。</param>
	/// <returns>如果两个 FPVector2 相等，则返回 true；否则返回 false。</returns>
	public static bool operator ==(FPVector2 value1, FPVector2 value2)
	{
		if (value1.x == value2.x)
		{
			return value1.y == value2.y;
		}
		return false;
	}

	/// <summary>
	/// 判断两个 FPVector2 是否不相等。
	/// </summary>
	/// <param name="value1">第一个 FPVector2。</param>
	/// <param name="value2">第二个 FPVector2。</param>
	/// <returns>如果两个 FPVector2 不相等，则返回 true；否则返回 false。</returns>
	public static bool operator !=(FPVector2 value1, FPVector2 value2)
	{
		if (!(value1.x != value2.x))
		{
			return value1.y != value2.y;
		}
		return true;
	}

	/// <summary>
	/// 向量加法运算符，返回两个 FPVector2 的和。
	/// </summary>
	/// <param name="value1">第一个 FPVector2。</param>
	/// <param name="value2">第二个 FPVector2。</param>
	/// <returns>两个 FPVector2 的和。</returns>
	public static FPVector2 operator +(FPVector2 value1, FPVector2 value2)
	{
		value1.x += value2.x;
		value1.y += value2.y;
		return value1;
	}

	/// <summary>
	/// 向量减法运算符，返回两个 FPVector2 的差。
	/// </summary>
	/// <param name="value1">被减数 FPVector2。</param>
	/// <param name="value2">减数 FPVector2。</param>
	/// <returns>两个 FPVector2 的差。</returns>
	public static FPVector2 operator -(FPVector2 value1, FPVector2 value2)
	{
		value1.x -= value2.x;
		value1.y -= value2.y;
		return value1;
	}

	/// <summary>
	/// 计算两个 FPVector2 的点积。
	/// </summary>
	/// <param name="value1">第一个 FPVector2。</param>
	/// <param name="value2">第二个 FPVector2。</param>
	/// <returns>两个 FPVector2 的点积。</returns>
	public static FP operator *(FPVector2 value1, FPVector2 value2)
	{
		return Dot(value1, value2);
	}

	/// <summary>
	/// 按相同比例缩放两个分量。
	/// </summary>
	/// <param name="value">待缩放的向量。</param>
	/// <param name="scaleFactor">缩放倍数。</param>
	/// <returns>缩放后的二维向量。</returns>
	public static FPVector2 operator *(FPVector2 value, FP scaleFactor)
	{
		value.x *= scaleFactor;
		value.y *= scaleFactor;
		return value;
	}

	/// <summary>
	/// 按相同比例缩放两个分量。
	/// </summary>
	/// <param name="scaleFactor">缩放倍数。</param>
	/// <param name="value">待缩放的向量。</param>
	/// <returns>缩放后的二维向量。</returns>
	public static FPVector2 operator *(FP scaleFactor, FPVector2 value)
	{
		value.x *= scaleFactor;
		value.y *= scaleFactor;
		return value;
	}

	/// <summary>
	/// 向量除法运算符，返回一个新的 FPVector2，其 x 和 y 分量分别为原向量与另一个向量对应分量的商。
	/// </summary>
	/// <param name="value1">被除数 FPVector2。</param>
	/// <param name="value2">除数 FPVector2。</param>
	/// <returns>新的 FPVector2。</returns>
	public static FPVector2 operator /(FPVector2 value1, FPVector2 value2)
	{
		value1.x /= value2.x;
		value1.y /= value2.y;
		return value1;
	}

	/// <summary>
	/// 向量与标量的除法运算符，返回一个新的 FPVector2，其 x 和 y 分量分别为原向量与标量的商。
	/// </summary>
	/// <param name="value1">被除数 FPVector2。</param>
	/// <param name="divider">标量。</param>
	/// <returns>新的 FPVector2。</returns>
	public static FPVector2 operator /(FPVector2 value1, FP divider)
	{
		var fP = 1 / divider;
		value1.x *= fP;
		value1.y *= fP;
		return value1;
	}
}

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 向量的算术、归一化及运算符。
/// </summary>
public partial struct FPVector3
{
	/// <summary>
	/// 将两个向量相加。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回两个向量的和。</returns>
	public static FPVector3 Add(FPVector3 value1, FPVector3 value2)
	{
		Add(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 将两个向量相加。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <param name="result">返回两个向量的和。</param>
	public static void Add(ref FPVector3 value1, ref FPVector3 value2, out FPVector3 result)
	{
		var fP   = value1.x + value2.x;
		var fP2  = value1.y + value2.y;
		var fP3  = value1.z + value2.z;
		result.x = fP;
		result.y = fP2;
		result.z = fP3;
	}

	/// <summary>
	/// 将向量除以一个因子。
	/// </summary>
	/// <param name="value1">要除的向量。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <returns>返回缩放后的向量。</returns>
	public static FPVector3 Divide(FPVector3 value1, FP scaleFactor)
	{
		Divide(ref value1, scaleFactor, out var result);
		return result;
	}

	/// <summary>
	/// 将向量除以一个因子。
	/// </summary>
	/// <param name="value1">要除的向量。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <param name="result">返回缩放后的向量。</param>
	public static void Divide(ref FPVector3 value1, FP scaleFactor, out FPVector3 result)
	{
		result.x = value1.x / scaleFactor;
		result.y = value1.y / scaleFactor;
		result.z = value1.z / scaleFactor;
	}

	/// <summary>
	/// 将两个向量相减。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回两个向量的差。</returns>
	public static FPVector3 Subtract(FPVector3 value1, FPVector3 value2)
	{
		Subtract(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 将两个向量相减。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <param name="result">返回两个向量的差。</param>
	public static void Subtract(ref FPVector3 value1, ref FPVector3 value2, out FPVector3 result)
	{
		var fP   = value1.x - value2.x;
		var fP2  = value1.y - value2.y;
		var fP3  = value1.z - value2.z;
		result.x = fP;
		result.y = fP2;
		result.z = fP3;
	}

	/// <summary>
	/// 计算两个向量的叉积。
	/// </summary>
	/// <param name="vector1">第一个向量。</param>
	/// <param name="vector2">第二个向量。</param>
	/// <returns>返回两个向量的叉积。</returns>
	public static FPVector3 Cross(FPVector3 vector1, FPVector3 vector2)
	{
		Cross(ref vector1, ref vector2, out var result);
		return result;
	}

	/// <summary>
	/// 计算两个向量的叉积。
	/// </summary>
	/// <param name="vector1">第一个向量。</param>
	/// <param name="vector2">第二个向量。</param>
	/// <param name="result">返回两个向量的叉积。</param>
	public static void Cross(ref FPVector3 vector1, ref FPVector3 vector2, out FPVector3 result)
	{
		var fP   = vector1.y * vector2.z - vector1.z * vector2.y;
		var fP2  = vector1.z * vector2.x - vector1.x * vector2.z;
		var fP3  = vector1.x * vector2.y - vector1.y * vector2.x;
		result.x = fP;
		result.y = fP2;
		result.z = fP3;
	}

	/// <summary>
	/// 获取向量的哈希码。
	/// </summary>
	/// <returns>返回向量的哈希码。</returns>
	public override int GetHashCode()
	{
		return x.GetHashCode() ^ y.GetHashCode() ^ z.GetHashCode();
	}

	/// <summary>
	/// 反转向量的方向。
	/// </summary>
	public void Negate()
	{
		x = -x;
		y = -y;
		z = -z;
	}

	/// <summary>
	/// 反转向量的方向。
	/// </summary>
	/// <param name="value">要反转的向量。</param>
	/// <returns>返回反转后的向量。</returns>
	public static FPVector3 Negate(FPVector3 value)
	{
		Negate(ref value, out var result);
		return result;
	}

	/// <summary>
	/// 反转向量的方向。
	/// </summary>
	/// <param name="value">要反转的向量。</param>
	/// <param name="result">返回反转后的向量。</param>
	public static void Negate(ref FPVector3 value, out FPVector3 result)
	{
		var fP   = -value.x;
		var fP2  = -value.y;
		var fP3  = -value.z;
		result.x = fP;
		result.y = fP2;
		result.z = fP3;
	}

	/// <summary>
	/// 归一化给定的向量。
	/// </summary>
	/// <param name="value">要归一化的向量。</param>
	/// <returns>返回归一化后的向量。</returns>
	public static FPVector3 Normalize(FPVector3 value)
	{
		Normalize(ref value, out var result);
		return result;
	}

	/// <summary>
	/// 归一化此向量。
	/// </summary>
	public void Normalize()
	{
		var fP  = x * x + y * y + z * z;
		var fP2 = FP.One / FP.Sqrt(fP);
		x *= fP2;
		y *= fP2;
		z *= fP2;
	}

	/// <summary>
	/// 归一化给定的向量。
	/// </summary>
	/// <param name="value">要归一化的向量。</param>
	/// <param name="result">返回归一化后的向量。</param>
	public static void Normalize(ref FPVector3 value, out FPVector3 result)
	{
		var fP   = value.x * value.x + value.y * value.y + value.z * value.z;
		var fP2  = FP.One / FP.Sqrt(fP);
		result.x = value.x * fP2;
		result.y = value.y * fP2;
		result.z = value.z * fP2;
	}

	/// <summary>
	/// 交换两个向量的分量。
	/// </summary>
	/// <param name="vector1">第一个向量。</param>
	/// <param name="vector2">第二个向量。</param>
	public static void Swap(ref FPVector3 vector1, ref FPVector3 vector2)
	{
		var fP    = vector1.x;
		vector1.x = vector2.x;
		vector2.x = fP;
		fP        = vector1.y;
		vector1.y = vector2.y;
		vector2.y = fP;
		fP        = vector1.z;
		vector1.z = vector2.z;
		vector2.z = fP;
	}

	/// <summary>
	/// 将向量与因子相乘。
	/// </summary>
	/// <param name="value1">要乘的向量。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <returns>返回乘积向量。</returns>
	public static FPVector3 Multiply(FPVector3 value1, FP scaleFactor)
	{
		Multiply(ref value1, scaleFactor, out var result);
		return result;
	}

	/// <summary>
	/// 将向量与因子相乘。
	/// </summary>
	/// <param name="value1">要乘的向量。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <param name="result">返回乘积向量。</param>
	public static void Multiply(ref FPVector3 value1, FP scaleFactor, out FPVector3 result)
	{
		result.x = value1.x * scaleFactor;
		result.y = value1.y * scaleFactor;
		result.z = value1.z * scaleFactor;
	}

	/// <summary>
	/// 计算两个向量的叉积。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回两个向量的叉积。</returns>
	public static FPVector3 operator %(FPVector3 value1, FPVector3 value2)
	{
		Cross(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 计算两个向量的点积。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回两个向量的点积。</returns>
	public static FP operator *(FPVector3 value1, FPVector3 value2)
	{
		return Dot(ref value1, ref value2);
	}

	/// <summary>
	/// 将向量与缩放因子相乘。
	/// </summary>
	/// <param name="value1">要缩放的向量。</param>
	/// <param name="value2">缩放因子。</param>
	/// <returns>返回缩放后的向量。</returns>
	public static FPVector3 operator *(FPVector3 value1, FP value2)
	{
		Multiply(ref value1, value2, out var result);
		return result;
	}

	/// <summary>
	/// 将向量与缩放因子相乘。
	/// </summary>
	/// <param name="value2">要缩放的向量。</param>
	/// <param name="value1">缩放因子。</param>
	/// <returns>返回缩放后的向量。</returns>
	public static FPVector3 operator *(FP value1, FPVector3 value2)
	{
		Multiply(ref value2, value1, out var result);
		return result;
	}

	/// <summary>
	/// 将两个向量相减。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回两个向量的差。</returns>
	public static FPVector3 operator -(FPVector3 value1, FPVector3 value2)
	{
		Subtract(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 将两个向量相加。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回两个向量的和。</returns>
	public static FPVector3 operator +(FPVector3 value1, FPVector3 value2)
	{
		Add(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 将向量除以一个因子。
	/// </summary>
	/// <param name="value1">要除的向量。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <returns>返回缩放后的向量。</returns>
	public static FPVector3 operator /(FPVector3 value1, FP scaleFactor)
	{
		Divide(ref value1, scaleFactor, out var result);
		return result;
	}

	/// <summary>
	/// 计算两个向量的叉积。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回两个向量的叉积。</returns>
	public static FPVector3 operator ^(FPVector3 value1, FPVector3 value2)
	{
		var result = default(FPVector3);
		result.x   = value1.y * value2.z - value1.z * value2.y;
		result.y   = value1.z * value2.x - value1.x * value2.z;
		result.z   = value1.x * value2.y - value1.y * value2.x;
		return result;
	}
}

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 向量的算术、归一化及运算符。
/// </summary>
public partial struct FPVector4
{
	/// <summary>
	/// 将两个向量相加。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回两个向量的和。</returns>
	public static FPVector4 Add(FPVector4 value1, FPVector4 value2)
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
	public static void Add(ref FPVector4 value1, ref FPVector4 value2, out FPVector4 result)
	{
		result.x = value1.x + value2.x;
		result.y = value1.y + value2.y;
		result.z = value1.z + value2.z;
		result.w = value1.w + value2.w;
	}

	/// <summary>
	/// 将向量除以一个因子。
	/// </summary>
	/// <param name="value1">要除的向量。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <returns>返回缩放后的向量。</returns>
	public static FPVector4 Divide(FPVector4 value1, FP scaleFactor)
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
	public static void Divide(ref FPVector4 value1, FP scaleFactor, out FPVector4 result)
	{
		result.x = value1.x / scaleFactor;
		result.y = value1.y / scaleFactor;
		result.z = value1.z / scaleFactor;
		result.w = value1.w / scaleFactor;
	}

	/// <summary>
	/// 将两个向量相减。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回两个向量的差。</returns>
	public static FPVector4 Subtract(FPVector4 value1, FPVector4 value2)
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
	public static void Subtract(ref FPVector4 value1, ref FPVector4 value2, out FPVector4 result)
	{
		result.x = value1.x - value2.x;
		result.y = value1.y - value2.y;
		result.z = value1.z - value2.z;
		result.w = value1.w - value2.w;
	}

	/// <summary>
	/// 获取向量的哈希码。
	/// </summary>
	/// <returns>返回向量的哈希码。</returns>
	public override int GetHashCode()
	{
		return x.GetHashCode() ^ y.GetHashCode() ^ z.GetHashCode() ^ w.GetHashCode();
	}

	/// <summary>
	/// 反转向量的方向。
	/// </summary>
	public void Negate()
	{
		x = -x;
		y = -y;
		z = -z;
		w = -w;
	}

	/// <summary>
	/// 反转向量的方向。
	/// </summary>
	/// <param name="value">要反转的向量。</param>
	/// <returns>返回反转后的向量。</returns>
	public static FPVector4 Negate(FPVector4 value)
	{
		Negate(ref value, out var result);
		return result;
	}

	/// <summary>
	/// 反转向量的方向。
	/// </summary>
	/// <param name="value">要反转的向量。</param>
	/// <param name="result">返回反转后的向量。</param>
	public static void Negate(ref FPVector4 value, out FPVector4 result)
	{
		result.x = -value.x;
		result.y = -value.y;
		result.z = -value.z;
		result.w = -value.w;
	}

	/// <summary>
	/// 归一化给定的向量。
	/// </summary>
	/// <param name="value">要归一化的向量。</param>
	/// <returns>返回归一化后的向量。</returns>
	public static FPVector4 Normalize(FPVector4 value)
	{
		Normalize(ref value, out var result);
		return result;
	}

	/// <summary>
	/// 归一化此向量。
	/// </summary>
	public void Normalize()
	{
		var fP  = x * x + y * y + z * z + w * w;
		var fP2 = FP.One / FP.Sqrt(fP);
		x *= fP2;
		y *= fP2;
		z *= fP2;
		w *= fP2;
	}

	/// <summary>
	/// 归一化给定的向量。
	/// </summary>
	/// <param name="value">要归一化的向量。</param>
	/// <param name="result">返回归一化后的向量。</param>
	public static void Normalize(ref FPVector4 value, out FPVector4 result)
	{
		var fP   = value.x * value.x + value.y * value.y + value.z * value.z + value.w * value.w;
		var fP2  = FP.One / FP.Sqrt(fP);
		result.x = value.x * fP2;
		result.y = value.y * fP2;
		result.z = value.z * fP2;
		result.w = value.w * fP2;
	}

	/// <summary>
	/// 交换两个向量的分量。
	/// </summary>
	/// <param name="vector1">第一个向量。</param>
	/// <param name="vector2">第二个向量。</param>
	public static void Swap(ref FPVector4 vector1, ref FPVector4 vector2)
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
		fP        = vector1.w;
		vector1.w = vector2.w;
		vector2.w = fP;
	}

	/// <summary>
	/// 将向量与因子相乘。
	/// </summary>
	/// <param name="value1">要乘的向量。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <returns>返回乘法后的向量。</returns>
	public static FPVector4 Multiply(FPVector4 value1, FP scaleFactor)
	{
		Multiply(ref value1, scaleFactor, out var result);
		return result;
	}

	/// <summary>
	/// 将向量与因子相乘。
	/// </summary>
	/// <param name="value1">要乘的向量。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <param name="result">返回乘法后的向量。</param>
	public static void Multiply(ref FPVector4 value1, FP scaleFactor, out FPVector4 result)
	{
		result.x = value1.x * scaleFactor;
		result.y = value1.y * scaleFactor;
		result.z = value1.z * scaleFactor;
		result.w = value1.w * scaleFactor;
	}

	/// <summary>
	/// 计算两个向量的点积。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回两个向量的点积。</returns>
	public static FP operator *(FPVector4 value1, FPVector4 value2)
	{
		return Dot(ref value1, ref value2);
	}

	/// <summary>
	/// 将向量与缩放因子相乘。
	/// </summary>
	/// <param name="value1">要缩放的向量。</param>
	/// <param name="value2">缩放因子。</param>
	/// <returns>返回缩放后的向量。</returns>
	public static FPVector4 operator *(FPVector4 value1, FP value2)
	{
		Multiply(ref value1, value2, out var result);
		return result;
	}

	/// <summary>
	/// 将缩放因子与向量相乘。
	/// </summary>
	/// <param name="value1">缩放因子。</param>
	/// <param name="value2">要缩放的向量。</param>
	/// <returns>返回缩放后的向量。</returns>
	public static FPVector4 operator *(FP value1, FPVector4 value2)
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
	public static FPVector4 operator -(FPVector4 value1, FPVector4 value2)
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
	public static FPVector4 operator +(FPVector4 value1, FPVector4 value2)
	{
		Add(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 将向量除以因子。
	/// </summary>
	/// <param name="value1">要除的向量。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <returns>返回缩放后的向量。</returns>
	public static FPVector4 operator /(FPVector4 value1, FP scaleFactor)
	{
		Divide(ref value1, scaleFactor, out var result);
		return result;
	}
}

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 四元数的分量运算、乘法和相等判断。
/// </summary>
public partial struct FPQuaternion
{
	/// <summary>
	/// 计算两个四元数的和。
	/// </summary>
	/// <param name="quaternion1">第一个四元数。</param>
	/// <param name="quaternion2">第二个四元数。</param>
	/// <returns>两个四元数的和。</returns>
	public static FPQuaternion Add(FPQuaternion quaternion1, FPQuaternion quaternion2)
	{
		Add(ref quaternion1, ref quaternion2, out var result);
		return result;
	}

	/// <summary>
	/// 计算两个四元数的和。
	/// </summary>
	/// <param name="quaternion1">第一个四元数。</param>
	/// <param name="quaternion2">第二个四元数。</param>
	/// <param name="result">两个四元数的和。</param>
	public static void Add(ref FPQuaternion quaternion1, ref FPQuaternion quaternion2, out FPQuaternion result)
	{
		result.x = quaternion1.x + quaternion2.x;
		result.y = quaternion1.y + quaternion2.y;
		result.z = quaternion1.z + quaternion2.z;
		result.w = quaternion1.w + quaternion2.w;
	}

	/// <summary>
	/// 计算四元数的共轭。
	/// </summary>
	/// <param name="value">要计算共轭的四元数。</param>
	/// <returns>四元数的共轭。</returns>
	public static FPQuaternion Conjugate(FPQuaternion value)
	{
		var result = default(FPQuaternion);
		result.x   = -value.x;
		result.y   = -value.y;
		result.z   = -value.z;
		result.w   = value.w;
		return result;
	}

	/// <summary>
	/// 计算两个四元数的点积。
	/// </summary>
	/// <param name="a">第一个四元数。</param>
	/// <param name="b">第二个四元数。</param>
	/// <returns>两个四元数的点积。</returns>
	public static FP Dot(FPQuaternion a, FPQuaternion b)
	{
		return a.w * b.w + a.x * b.x + a.y * b.y + a.z * b.z;
	}

	/// <summary>
	/// 计算四元数的逆。
	/// </summary>
	/// <param name="rotation">要计算逆的四元数。</param>
	/// <returns>四元数的逆。</returns>
	public static FPQuaternion Inverse(FPQuaternion rotation)
	{
		var scaleFactor = FP.One / (rotation.x * rotation.x + rotation.y * rotation.y + rotation.z * rotation.z + rotation.w * rotation.w);
		return Multiply(Conjugate(rotation), scaleFactor);
	}

	/// <summary>
	/// 计算两个四元数的差。
	/// </summary>
	/// <param name="quaternion1">第一个四元数。</param>
	/// <param name="quaternion2">第二个四元数。</param>
	/// <returns>两个四元数的差。</returns>
	public static FPQuaternion Subtract(FPQuaternion quaternion1, FPQuaternion quaternion2)
	{
		Subtract(ref quaternion1, ref quaternion2, out var result);
		return result;
	}

	/// <summary>
	/// 计算两个四元数的差。
	/// </summary>
	/// <param name="quaternion1">第一个四元数。</param>
	/// <param name="quaternion2">第二个四元数。</param>
	/// <param name="result">两个四元数的差。</param>
	public static void Subtract(ref FPQuaternion quaternion1, ref FPQuaternion quaternion2, out FPQuaternion result)
	{
		result.x = quaternion1.x - quaternion2.x;
		result.y = quaternion1.y - quaternion2.y;
		result.z = quaternion1.z - quaternion2.z;
		result.w = quaternion1.w - quaternion2.w;
	}

	/// <summary>
	/// 计算两个四元数的乘积。
	/// </summary>
	/// <param name="quaternion1">第一个四元数。</param>
	/// <param name="quaternion2">第二个四元数。</param>
	/// <returns>两个四元数的乘积。</returns>
	public static FPQuaternion Multiply(FPQuaternion quaternion1, FPQuaternion quaternion2)
	{
		Multiply(ref quaternion1, ref quaternion2, out var result);
		return result;
	}

	/// <summary>
	/// 计算两个四元数的乘积。
	/// </summary>
	/// <param name="quaternion1">第一个四元数。</param>
	/// <param name="quaternion2">第二个四元数。</param>
	/// <param name="result">两个四元数的乘积。</param>
	public static void Multiply(ref FPQuaternion quaternion1, ref FPQuaternion quaternion2, out FPQuaternion result)
	{
		var fP   = quaternion1.x;
		var fP2  = quaternion1.y;
		var fP3  = quaternion1.z;
		var fP4  = quaternion1.w;
		var fP5  = quaternion2.x;
		var fP6  = quaternion2.y;
		var fP7  = quaternion2.z;
		var fP8  = quaternion2.w;
		var fP9  = fP2 * fP7 - fP3 * fP6;
		var fP10 = fP3 * fP5 - fP * fP7;
		var fP11 = fP * fP6 - fP2 * fP5;
		var fP12 = fP * fP5 + fP2 * fP6 + fP3 * fP7;
		result.x = fP * fP8 + fP5 * fP4 + fP9;
		result.y = fP2 * fP8 + fP6 * fP4 + fP10;
		result.z = fP3 * fP8 + fP7 * fP4 + fP11;
		result.w = fP4 * fP8 - fP12;
	}

	/// <summary>
	/// 计算四元数与缩放因子的乘积。
	/// </summary>
	/// <param name="quaternion1">要缩放的四元数。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <returns>缩放后的四元数。</returns>
	public static FPQuaternion Multiply(FPQuaternion quaternion1, FP scaleFactor)
	{
		Multiply(ref quaternion1, scaleFactor, out var result);
		return result;
	}

	/// <summary>
	/// 缩放一个四元数。
	/// </summary>
	/// <param name="quaternion1">要缩放的四元数。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <param name="result">缩放后的四元数。</param>
	public static void Multiply(ref FPQuaternion quaternion1, FP scaleFactor, out FPQuaternion result)
	{
		result.x = quaternion1.x * scaleFactor;
		result.y = quaternion1.y * scaleFactor;
		result.z = quaternion1.z * scaleFactor;
		result.w = quaternion1.w * scaleFactor;
	}

	/// <summary>
	/// 对当前四元数进行归一化。
	/// </summary>
	/// <remarks>
	/// 归一化会将四元数的模长变为1，确保其表示一个有效的旋转。
	/// </remarks>
	public void Normalize()
	{
		var fP  = x * x + y * y + z * z + w * w;
		var fP2 = 1 / FP.Sqrt(fP);
		x *= fP2;
		y *= fP2;
		z *= fP2;
		w *= fP2;
	}

	/// <summary>
	/// 乘以两个四元数。
	/// </summary>
	/// <param name="value1">第一个四元数。</param>
	/// <param name="value2">第二个四元数。</param>
	/// <returns>两个四元数的乘积。</returns>
	public static FPQuaternion operator *(FPQuaternion value1, FPQuaternion value2)
	{
		Multiply(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 加上两个四元数。
	/// </summary>
	/// <param name="value1">第一个四元数。</param>
	/// <param name="value2">第二个四元数。</param>
	/// <returns>两个四元数的和。</returns>
	public static FPQuaternion operator +(FPQuaternion value1, FPQuaternion value2)
	{
		Add(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 减去两个四元数。
	/// </summary>
	/// <param name="value1">第一个四元数。</param>
	/// <param name="value2">第二个四元数。</param>
	/// <returns>两个四元数的差。</returns>
	public static FPQuaternion operator -(FPQuaternion value1, FPQuaternion value2)
	{
		Subtract(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 使用四元数旋转一个三维向量。
	/// </summary>
	/// <param name="quat">要应用的四元数。</param>
	/// <param name="vec">要旋转的三维向量。</param>
	/// <returns>旋转后的三维向量。</returns>
	public static FPVector3 operator *(FPQuaternion quat, FPVector3 vec)
	{
		var fP     = quat.x * 2 * FP.One;
		var fP2    = quat.y * 2 * FP.One;
		var fP3    = quat.z * 2 * FP.One;
		var fP4    = quat.x * fP;
		var fP5    = quat.y * fP2;
		var fP6    = quat.z * fP3;
		var fP7    = quat.x * fP2;
		var fP8    = quat.x * fP3;
		var fP9    = quat.y * fP3;
		var fP10   = quat.w * fP;
		var fP11   = quat.w * fP2;
		var fP12   = quat.w * fP3;
		var result = default(FPVector3);
		result.x   = (FP.One - (fP5 + fP6)) * vec.x + (fP7 - fP12) * vec.y + (fP8 + fP11) * vec.z;
		result.y   = (fP7 + fP12) * vec.x + (FP.One - (fP4 + fP6)) * vec.y + (fP9 - fP10) * vec.z;
		result.z   = (fP8 - fP11) * vec.x + (fP9 + fP10) * vec.y + (FP.One - (fP4 + fP5)) * vec.z;
		return result;
	}

	/// <summary>
	/// 返回四元数的字符串表示形式。
	/// </summary>
	/// <returns>四元数的字符串表示形式。</returns>
	public override string ToString()
	{
		return $"({x.AsFloat():f5}, {y.AsFloat():f5}, {z.AsFloat():f5}, {w.AsFloat():f5})";
	}

	/// <summary>
	/// 判断两个四元数是否相等。
	/// </summary>
	/// <param name="value1">第一个四元数。</param>
	/// <param name="value2">第二个四元数。</param>
	/// <returns>如果两个四元数相等，则返回 true；否则返回 false。</returns>
	public static bool operator ==(FPQuaternion value1, FPQuaternion value2)
	{
		if (value1.x == value2.x && value1.y == value2.y && value1.z == value2.z)
		{
			return value1.w == value2.w;
		}
		return false;
	}

	/// <summary>
	/// 判断两个四元数是否不相等。
	/// </summary>
	/// <param name="value1">第一个四元数。</param>
	/// <param name="value2">第二个四元数。</param>
	/// <returns>如果两个四元数不相等，则返回 true；否则返回 false。</returns>
	public static bool operator !=(FPQuaternion value1, FPQuaternion value2)
	{
		return !(value1 == value2);
	}

	/// <summary>
	/// 判断当前四元数是否与指定对象相等。
	/// </summary>
	/// <param name="obj">要比较的对象。</param>
	/// <returns>如果当前四元数与指定对象相等，则返回 true；否则返回 false。</returns>
	public override bool Equals(object obj)
	{
		if (!(obj is FPQuaternion fPQuaternion))
		{
			return false;
		}
		if (x == fPQuaternion.x && y == fPQuaternion.y && z == fPQuaternion.z)
		{
			return w == fPQuaternion.w;
		}
		return false;
	}

	/// <summary>
	/// 返回当前四元数的哈希代码。
	/// </summary>
	/// <returns>当前四元数的哈希代码。</returns>
	public override int GetHashCode()
	{
		return x.GetHashCode() ^ y.GetHashCode() ^ z.GetHashCode() ^ w.GetHashCode();
	}
}

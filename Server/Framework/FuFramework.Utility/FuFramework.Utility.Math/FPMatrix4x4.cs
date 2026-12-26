// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 表示三维齐次变换的四阶定点矩阵。
/// </summary>
public partial struct FPMatrix4x4
{
	/// <summary>
	/// 第一行第一列的元素。
	/// </summary>
	public FP M11;

	/// <summary>
	/// 第一行第二列的元素。
	/// </summary>
	public FP M12;

	/// <summary>
	/// 第一行第三列的元素。
	/// </summary>
	public FP M13;

	/// <summary>
	/// 第一行第四列的元素。
	/// </summary>
	public FP M14;

	/// <summary>
	/// 第二行第一列的元素。
	/// </summary>
	public FP M21;

	/// <summary>
	/// 第二行第二列的元素。
	/// </summary>
	public FP M22;

	/// <summary>
	/// 第二行第三列的元素。
	/// </summary>
	public FP M23;

	/// <summary>
	/// 第二行第四列的元素。
	/// </summary>
	public FP M24;

	/// <summary>
	/// 第三行第一列的元素。
	/// </summary>
	public FP M31;

	/// <summary>
	/// 第三行第二列的元素。
	/// </summary>
	public FP M32;

	/// <summary>
	/// 第三行第三列的元素。
	/// </summary>
	public FP M33;

	/// <summary>
	/// 第三行第四列的元素。
	/// </summary>
	public FP M34;

	/// <summary>
	/// 第四行第一列的元素。
	/// </summary>
	public FP M41;

	/// <summary>
	/// 第四行第二列的元素。
	/// </summary>
	public FP M42;

	/// <summary>
	/// 第四行第三列的元素。
	/// </summary>
	public FP M43;

	/// <summary>
	/// 第四行第四列的元素。
	/// </summary>
	public FP M44;

	/// <summary>
	/// 按首行展开求得的行列式。
	/// </summary>
	public FP determinant
	{
		get
		{
			var minor34 = M33 * M44 - M34 * M43;
			var minor24 = M32 * M44 - M34 * M42;
			var minor23 = M32 * M43 - M33 * M42;
			var minor14 = M31 * M44 - M34 * M41;
			var minor13 = M31 * M43 - M33 * M41;
			var minor12 = M31 * M42 - M32 * M41;
			return M11 * (M22 * minor34 - M23 * minor24 + M24 * minor23) - M12 * (M21 * minor34 - M23 * minor14 + M24 * minor13) + M13 * (M21 * minor24 - M22 * minor14 + M24 * minor12) - M14 * (M21 * minor23 - M22 * minor13 + M23 * minor12);
		}
	}

	/// <summary>
	/// 初始化矩阵结构的新实例。
	/// </summary>
	/// <param name="m11">第一行第一列的值。</param>
	/// <param name="m12">第一行第二列的值。</param>
	/// <param name="m13">第一行第三列的值。</param>
	/// <param name="m14">第一行第四列的值。</param>
	/// <param name="m21">第二行第一列的值。</param>
	/// <param name="m22">第二行第二列的值。</param>
	/// <param name="m23">第二行第三列的值。</param>
	/// <param name="m24">第二行第四列的值。</param>
	/// <param name="m31">第三行第一列的值。</param>
	/// <param name="m32">第三行第二列的值。</param>
	/// <param name="m33">第三行第三列的值。</param>
	/// <param name="m34">第三行第四列的值。</param>
	/// <param name="m41">第四行第一列的值。</param>
	/// <param name="m42">第四行第二列的值。</param>
	/// <param name="m43">第四行第三列的值。</param>
	/// <param name="m44">第四行第四列的值。</param>
	public FPMatrix4x4(FP m11, FP m12, FP m13, FP m14, FP m21, FP m22, FP m23, FP m24, FP m31, FP m32, FP m33, FP m34, FP m41, FP m42, FP m43, FP m44)
	{
		M11 = m11;
		M12 = m12;
		M13 = m13;
		M14 = m14;
		M21 = m21;
		M22 = m22;
		M23 = m23;
		M24 = m24;
		M31 = m31;
		M32 = m32;
		M33 = m33;
		M34 = m34;
		M41 = m41;
		M42 = m42;
		M43 = m43;
		M44 = m44;
	}

	/// <summary>
	/// 重载乘法运算符，计算两个矩阵的乘积。
	/// </summary>
	/// <param name="value1">第一个矩阵。</param>
	/// <param name="value2">第二个矩阵。</param>
	/// <returns>两个矩阵的乘积。</returns>
	public static FPMatrix4x4 operator *(FPMatrix4x4 value1, FPMatrix4x4 value2)
	{
		Multiply(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 计算矩阵的迹。
	/// </summary>
	/// <returns>矩阵的迹。</returns>
	public FP Trace()
	{
		return M11 + M22 + M33 + M44;
	}

	/// <summary>
	/// 重载加法运算符，计算两个矩阵的和。
	/// </summary>
	/// <param name="value1">第一个矩阵。</param>
	/// <param name="value2">第二个矩阵。</param>
	/// <returns>两个矩阵的和。</returns>
	public static FPMatrix4x4 operator +(FPMatrix4x4 value1, FPMatrix4x4 value2)
	{
		Add(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 返回给定矩阵的元素取反后的新矩阵。
	/// </summary>
	/// <param name="value">源矩阵。</param>
	/// <returns>取反后的矩阵。</returns>
	public static FPMatrix4x4 operator -(FPMatrix4x4 value)
	{
		var result = default(FPMatrix4x4);
		result.M11 = -value.M11;
		result.M12 = -value.M12;
		result.M13 = -value.M13;
		result.M14 = -value.M14;
		result.M21 = -value.M21;
		result.M22 = -value.M22;
		result.M23 = -value.M23;
		result.M24 = -value.M24;
		result.M31 = -value.M31;
		result.M32 = -value.M32;
		result.M33 = -value.M33;
		result.M34 = -value.M34;
		result.M41 = -value.M41;
		result.M42 = -value.M42;
		result.M43 = -value.M43;
		result.M44 = -value.M44;
		return result;
	}

	/// <summary>
	/// 重载减法运算符，计算两个矩阵的差。
	/// </summary>
	/// <param name="value1">第一个矩阵。</param>
	/// <param name="value2">第二个矩阵。</param>
	/// <returns>两个矩阵的差。</returns>
	public static FPMatrix4x4 operator -(FPMatrix4x4 value1, FPMatrix4x4 value2)
	{
		Multiply(ref value2, -FP.One, out value2);
		Add(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 重载相等运算符，判断两个矩阵是否相等。
	/// </summary>
	/// <param name="value1">第一个矩阵。</param>
	/// <param name="value2">第二个矩阵。</param>
	/// <returns>如果两个矩阵相等，则返回 true；否则返回 false。</returns>
	public static bool operator ==(FPMatrix4x4 value1, FPMatrix4x4 value2)
	{
		if (value1.M11 == value2.M11 && value1.M12 == value2.M12 && value1.M13 == value2.M13 && value1.M14 == value2.M14 && value1.M21 == value2.M21 && value1.M22 == value2.M22 && value1.M23 == value2.M23 && value1.M24 == value2.M24 && value1.M31 == value2.M31 && value1.M32 == value2.M32 && value1.M33 == value2.M33 && value1.M34 == value2.M34 && value1.M41 == value2.M41 && value1.M42 == value2.M42 && value1.M43 == value2.M43)
		{
			return value1.M44 == value2.M44;
		}
		return false;
	}

	/// <summary>
	/// 重载不相等运算符，判断两个矩阵是否不相等。
	/// </summary>
	/// <param name="value1">第一个矩阵。</param>
	/// <param name="value2">第二个矩阵。</param>
	/// <returns>如果两个矩阵不相等，则返回 true；否则返回 false。</returns>
	public static bool operator !=(FPMatrix4x4 value1, FPMatrix4x4 value2)
	{
		if (!(value1.M11 != value2.M11) && !(value1.M12 != value2.M12) && !(value1.M13 != value2.M13) && !(value1.M14 != value2.M14) && !(value1.M21 != value2.M21) && !(value1.M22 != value2.M22) && !(value1.M23 != value2.M23) && !(value1.M24 != value2.M24) && !(value1.M31 != value2.M31) && !(value1.M32 != value2.M32) && !(value1.M33 != value2.M33) && !(value1.M34 != value2.M34) && !(value1.M41 != value2.M41) && !(value1.M42 != value2.M42) && !(value1.M43 != value2.M43))
		{
			return value1.M44 != value2.M44;
		}
		return true;
	}

	/// <summary>
	/// 重写 Equals 方法，判断当前矩阵是否与指定对象相等。
	/// </summary>
	/// <param name="obj">要比较的对象。</param>
	/// <returns>如果当前矩阵与指定对象相等，则返回 true；否则返回 false。</returns>
	public override bool Equals(object obj)
	{
		if (!(obj is FPMatrix4x4 fPMatrix4x))
		{
			return false;
		}
		if (M11 == fPMatrix4x.M11 && M12 == fPMatrix4x.M12 && M13 == fPMatrix4x.M13 && M14 == fPMatrix4x.M14 && M21 == fPMatrix4x.M21 && M22 == fPMatrix4x.M22 && M23 == fPMatrix4x.M23 && M24 == fPMatrix4x.M24 && M31 == fPMatrix4x.M31 && M32 == fPMatrix4x.M32 && M33 == fPMatrix4x.M33 && M34 == fPMatrix4x.M34 && M41 == fPMatrix4x.M41 && M42 == fPMatrix4x.M42 && M43 == fPMatrix4x.M43)
		{
			return M44 == fPMatrix4x.M44;
		}
		return false;
	}

	/// <summary>
	/// 重写 GetHashCode 方法，返回当前矩阵的哈希代码。
	/// </summary>
	/// <returns>当前矩阵的哈希代码。</returns>
	public override int GetHashCode()
	{
		return M11.GetHashCode() ^ M12.GetHashCode() ^ M13.GetHashCode() ^ M14.GetHashCode() ^ M21.GetHashCode() ^ M22.GetHashCode() ^ M23.GetHashCode() ^ M24.GetHashCode() ^ M31.GetHashCode() ^ M32.GetHashCode() ^ M33.GetHashCode() ^ M34.GetHashCode() ^ M41.GetHashCode() ^ M42.GetHashCode() ^ M43.GetHashCode() ^ M44.GetHashCode();
	}

	/// <summary>
	/// 返回矩阵的字符串表示形式。
	/// </summary>
	/// <returns>矩阵的字符串表示形式。</returns>
	public override string ToString()
	{
		return $"{M11.RawValue}|{M12.RawValue}|{M13.RawValue}|{M14.RawValue}|{M21.RawValue}|{M22.RawValue}|{M23.RawValue}|{M24.RawValue}|{M31.RawValue}|{M32.RawValue}|{M33.RawValue}|{M34.RawValue}|{M41.RawValue}|{M42.RawValue}|{M43.RawValue}|{M44.RawValue}";
	}
}

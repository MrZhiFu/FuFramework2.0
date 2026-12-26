// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 三阶定点矩阵及其算术运算。
/// </summary>
public partial struct FPMatrix
{
	/// <summary>
	/// 矩阵的第1行第1列元素。
	/// </summary>
	public FP M11;

	/// <summary>
	/// 矩阵的第1行第2列元素。
	/// </summary>
	public FP M12;

	/// <summary>
	/// 矩阵的第1行第3列元素。
	/// </summary>
	public FP M13;

	/// <summary>
	/// 矩阵的第2行第1列元素。
	/// </summary>
	public FP M21;

	/// <summary>
	/// 矩阵的第2行第2列元素。
	/// </summary>
	public FP M22;

	/// <summary>
	/// 矩阵的第2行第3列元素。
	/// </summary>
	public FP M23;

	/// <summary>
	/// 矩阵的第3行第1列元素。
	/// </summary>
	public FP M31;

	/// <summary>
	/// 矩阵的第3行第2列元素。
	/// </summary>
	public FP M32;

	/// <summary>
	/// 矩阵的第3行第3列元素。
	/// </summary>
	public FP M33;

	/// <summary>
	/// 读取绕三个坐标轴旋转的欧拉角，单位为度。
	/// </summary>
	public FPVector3 eulerAngles
	{
		get
		{
			var fPVector = default(FPVector3);
			fPVector.x   = FPMath.Atan2(M32, M33) * FP.Rad2Deg;
			fPVector.y   = FPMath.Atan2(-M31, FPMath.Sqrt(M32 * M32 + M33 * M33)) * FP.Rad2Deg;
			fPVector.z   = FPMath.Atan2(M21, M11) * FP.Rad2Deg;
			return fPVector * -1;
		}
	}

	/// <summary>
	/// 初始化矩阵结构的新实例。
	/// </summary>
	/// <param name="m11">矩阵的第1行第1列元素。</param>
	/// <param name="m12">矩阵的第1行第2列元素。</param>
	/// <param name="m13">矩阵的第1行第3列元素。</param>
	/// <param name="m21">矩阵的第2行第1列元素。</param>
	/// <param name="m22">矩阵的第2行第2列元素。</param>
	/// <param name="m23">矩阵的第2行第3列元素。</param>
	/// <param name="m31">矩阵的第3行第1列元素。</param>
	/// <param name="m32">矩阵的第3行第2列元素。</param>
	/// <param name="m33">矩阵的第3行第3列元素。</param>
	public FPMatrix(FP m11, FP m12, FP m13, FP m21, FP m22, FP m23, FP m31, FP m32, FP m33)
	{
		M11 = m11;
		M12 = m12;
		M13 = m13;
		M21 = m21;
		M22 = m22;
		M23 = m23;
		M31 = m31;
		M32 = m32;
		M33 = m33;
	}

	/// <summary>
	/// 乘以两个矩阵。注意：矩阵乘法不是可交换的。
	/// </summary>
	/// <param name="matrix1">第一个矩阵。</param>
	/// <param name="matrix2">第二个矩阵。</param>
	/// <returns>两个矩阵的乘积。</returns>
	public static FPMatrix Multiply(FPMatrix matrix1, FPMatrix matrix2)
	{
		Multiply(ref matrix1, ref matrix2, out var result);
		return result;
	}

	/// <summary>
	/// 乘以两个矩阵。注意：矩阵乘法不是可交换的。
	/// </summary>
	/// <param name="matrix1">第一个矩阵。</param>
	/// <param name="matrix2">第二个矩阵。</param>
	/// <param name="result">两个矩阵的乘积。</param>
	public static void Multiply(ref FPMatrix matrix1, ref FPMatrix matrix2, out FPMatrix result)
	{
		var m      = matrix1.M11 * matrix2.M11 + matrix1.M12 * matrix2.M21 + matrix1.M13 * matrix2.M31;
		var m2     = matrix1.M11 * matrix2.M12 + matrix1.M12 * matrix2.M22 + matrix1.M13 * matrix2.M32;
		var m3     = matrix1.M11 * matrix2.M13 + matrix1.M12 * matrix2.M23 + matrix1.M13 * matrix2.M33;
		var m4     = matrix1.M21 * matrix2.M11 + matrix1.M22 * matrix2.M21 + matrix1.M23 * matrix2.M31;
		var m5     = matrix1.M21 * matrix2.M12 + matrix1.M22 * matrix2.M22 + matrix1.M23 * matrix2.M32;
		var m6     = matrix1.M21 * matrix2.M13 + matrix1.M22 * matrix2.M23 + matrix1.M23 * matrix2.M33;
		var m7     = matrix1.M31 * matrix2.M11 + matrix1.M32 * matrix2.M21 + matrix1.M33 * matrix2.M31;
		var m8     = matrix1.M31 * matrix2.M12 + matrix1.M32 * matrix2.M22 + matrix1.M33 * matrix2.M32;
		var m9     = matrix1.M31 * matrix2.M13 + matrix1.M32 * matrix2.M23 + matrix1.M33 * matrix2.M33;
		result.M11 = m;
		result.M12 = m2;
		result.M13 = m3;
		result.M21 = m4;
		result.M22 = m5;
		result.M23 = m6;
		result.M31 = m7;
		result.M32 = m8;
		result.M33 = m9;
	}

	/// <summary>
	/// 矩阵相加。
	/// </summary>
	/// <param name="matrix1">第一个矩阵。</param>
	/// <param name="matrix2">第二个矩阵。</param>
	/// <returns>两个矩阵的和。</returns>
	public static FPMatrix Add(FPMatrix matrix1, FPMatrix matrix2)
	{
		Add(ref matrix1, ref matrix2, out var result);
		return result;
	}

	/// <summary>
	/// 矩阵相加。
	/// </summary>
	/// <param name="matrix1">第一个矩阵。</param>
	/// <param name="matrix2">第二个矩阵。</param>
	/// <param name="result">两个矩阵的和。</param>
	public static void Add(ref FPMatrix matrix1, ref FPMatrix matrix2, out FPMatrix result)
	{
		result.M11 = matrix1.M11 + matrix2.M11;
		result.M12 = matrix1.M12 + matrix2.M12;
		result.M13 = matrix1.M13 + matrix2.M13;
		result.M21 = matrix1.M21 + matrix2.M21;
		result.M22 = matrix1.M22 + matrix2.M22;
		result.M23 = matrix1.M23 + matrix2.M23;
		result.M31 = matrix1.M31 + matrix2.M31;
		result.M32 = matrix1.M32 + matrix2.M32;
		result.M33 = matrix1.M33 + matrix2.M33;
	}

	/// <summary>
	/// 计算给定矩阵的逆矩阵。
	/// </summary>
	/// <param name="matrix">要计算逆的矩阵。</param>
	/// <returns>逆矩阵。</returns>
	public static FPMatrix Inverse(FPMatrix matrix)
	{
		Inverse(ref matrix, out var result);
		return result;
	}

	/// <summary>
	/// 计算矩阵的行列式。
	/// </summary>
	/// <returns>矩阵的行列式。</returns>
	public FP Determinant()
	{
		return M11 * M22 * M33 + M12 * M23 * M31 + M13 * M21 * M32 - M31 * M22 * M13 - M32 * M23 * M11 - M33 * M21 * M12;
	}

	/// <summary>
	/// 计算给定矩阵的逆矩阵。
	/// </summary>
	/// <param name="matrix">要计算逆的矩阵。</param>
	/// <param name="result">逆矩阵。</param>
	public static void Invert(ref FPMatrix matrix, out FPMatrix result)
	{
		var fP     = 1 / matrix.Determinant();
		var m      = (matrix.M22 * matrix.M33 - matrix.M23 * matrix.M32) * fP;
		var m2     = (matrix.M13 * matrix.M32 - matrix.M33 * matrix.M12) * fP;
		var m3     = (matrix.M12 * matrix.M23 - matrix.M22 * matrix.M13) * fP;
		var m4     = (matrix.M23 * matrix.M31 - matrix.M21 * matrix.M33) * fP;
		var m5     = (matrix.M11 * matrix.M33 - matrix.M13 * matrix.M31) * fP;
		var m6     = (matrix.M13 * matrix.M21 - matrix.M11 * matrix.M23) * fP;
		var m7     = (matrix.M21 * matrix.M32 - matrix.M22 * matrix.M31) * fP;
		var m8     = (matrix.M12 * matrix.M31 - matrix.M11 * matrix.M32) * fP;
		var m9     = (matrix.M11 * matrix.M22 - matrix.M12 * matrix.M21) * fP;
		result.M11 = m;
		result.M12 = m2;
		result.M13 = m3;
		result.M21 = m4;
		result.M22 = m5;
		result.M23 = m6;
		result.M31 = m7;
		result.M32 = m8;
		result.M33 = m9;
	}

	/// <summary>
	/// 将行列式和余子式同步放大后求逆，减少定点精度损失。
	/// </summary>
	/// <param name="matrix">待求逆的矩阵。</param>
	/// <param name="result">逆矩阵，行列式为零时各元素均为正无穷。</param>
	public static void Inverse(ref FPMatrix matrix, out FPMatrix result)
	{
		var fP   = 1024 * matrix.M11 * matrix.M22 * matrix.M33 - 1024 * matrix.M11 * matrix.M23 * matrix.M32 - 1024 * matrix.M12 * matrix.M21 * matrix.M33 + 1024 * matrix.M12 * matrix.M23 * matrix.M31 + 1024 * matrix.M13 * matrix.M21 * matrix.M32 - 1024 * matrix.M13 * matrix.M22 * matrix.M31;
		var fP2  = 1024 * matrix.M22 * matrix.M33 - 1024 * matrix.M23 * matrix.M32;
		var fP3  = 1024 * matrix.M13 * matrix.M32 - 1024 * matrix.M12 * matrix.M33;
		var fP4  = 1024 * matrix.M12 * matrix.M23 - 1024 * matrix.M22 * matrix.M13;
		var fP5  = 1024 * matrix.M23 * matrix.M31 - 1024 * matrix.M33 * matrix.M21;
		var fP6  = 1024 * matrix.M11 * matrix.M33 - 1024 * matrix.M31 * matrix.M13;
		var fP7  = 1024 * matrix.M13 * matrix.M21 - 1024 * matrix.M23 * matrix.M11;
		var fP8  = 1024 * matrix.M21 * matrix.M32 - 1024 * matrix.M31 * matrix.M22;
		var fP9  = 1024 * matrix.M12 * matrix.M31 - 1024 * matrix.M32 * matrix.M11;
		var fP10 = 1024 * matrix.M11 * matrix.M22 - 1024 * matrix.M21 * matrix.M12;
		if (fP == 0)
		{
			result.M11 = FP.PositiveInfinity;
			result.M12 = FP.PositiveInfinity;
			result.M13 = FP.PositiveInfinity;
			result.M21 = FP.PositiveInfinity;
			result.M22 = FP.PositiveInfinity;
			result.M23 = FP.PositiveInfinity;
			result.M31 = FP.PositiveInfinity;
			result.M32 = FP.PositiveInfinity;
			result.M33 = FP.PositiveInfinity;
		}
		else
		{
			result.M11 = fP2 / fP;
			result.M12 = fP3 / fP;
			result.M13 = fP4 / fP;
			result.M21 = fP5 / fP;
			result.M22 = fP6 / fP;
			result.M23 = fP7 / fP;
			result.M31 = fP8 / fP;
			result.M32 = fP9 / fP;
			result.M33 = fP10 / fP;
		}
	}

	/// <summary>
	/// 将矩阵乘以一个缩放因子。
	/// </summary>
	/// <param name="matrix1">要缩放的矩阵。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <returns>缩放后的矩阵。</returns>
	public static FPMatrix Multiply(FPMatrix matrix1, FP scaleFactor)
	{
		Multiply(ref matrix1, scaleFactor, out var result);
		return result;
	}

	/// <summary>
	/// 将矩阵乘以一个缩放因子，并将结果输出到指定的矩阵。
	/// </summary>
	/// <param name="matrix1">要缩放的矩阵。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <param name="result">缩放后的矩阵。</param>
	public static void Multiply(ref FPMatrix matrix1, FP scaleFactor, out FPMatrix result)
	{
		result.M11 = matrix1.M11 * scaleFactor;
		result.M12 = matrix1.M12 * scaleFactor;
		result.M13 = matrix1.M13 * scaleFactor;
		result.M21 = matrix1.M21 * scaleFactor;
		result.M22 = matrix1.M22 * scaleFactor;
		result.M23 = matrix1.M23 * scaleFactor;
		result.M31 = matrix1.M31 * scaleFactor;
		result.M32 = matrix1.M32 * scaleFactor;
		result.M33 = matrix1.M33 * scaleFactor;
	}

	/// <summary>
	/// 创建转置矩阵。
	/// </summary>
	/// <param name="matrix">要转置的矩阵。</param>
	/// <returns>转置后的矩阵。</returns>
	public static FPMatrix Transpose(FPMatrix matrix)
	{
		Transpose(ref matrix, out var result);
		return result;
	}

	/// <summary>
	/// 创建转置矩阵。
	/// </summary>
	/// <param name="matrix">要转置的矩阵。</param>
	/// <param name="result">转置后的矩阵。</param>
	public static void Transpose(ref FPMatrix matrix, out FPMatrix result)
	{
		result.M11 = matrix.M11;
		result.M12 = matrix.M21;
		result.M13 = matrix.M31;
		result.M21 = matrix.M12;
		result.M22 = matrix.M22;
		result.M23 = matrix.M32;
		result.M31 = matrix.M13;
		result.M32 = matrix.M23;
		result.M33 = matrix.M33;
	}

	/// <summary>
	/// 乘以两个矩阵。
	/// </summary>
	/// <param name="value1">第一个矩阵。</param>
	/// <param name="value2">第二个矩阵。</param>
	/// <returns>两个矩阵的乘积。</returns>
	public static FPMatrix operator *(FPMatrix value1, FPMatrix value2)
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
		return M11 + M22 + M33;
	}

	/// <summary>
	/// 将两个矩阵相加。
	/// </summary>
	/// <param name="value1">第一个矩阵。</param>
	/// <param name="value2">第二个矩阵。</param>
	/// <returns>两个矩阵的和。</returns>
	public static FPMatrix operator +(FPMatrix value1, FPMatrix value2)
	{
		Add(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 将两个矩阵相减。
	/// </summary>
	/// <param name="value1">第一个矩阵。</param>
	/// <param name="value2">第二个矩阵。</param>
	/// <returns>两个矩阵的差。</returns>
	public static FPMatrix operator -(FPMatrix value1, FPMatrix value2)
	{
		Multiply(ref value2, -FP.One, out value2);
		Add(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 判断两个矩阵是否相等。
	/// </summary>
	/// <param name="value1">第一个矩阵。</param>
	/// <param name="value2">第二个矩阵。</param>
	/// <returns>如果相等则返回true，否则返回false。</returns>
	public static bool operator ==(FPMatrix value1, FPMatrix value2)
	{
		if (value1.M11 == value2.M11 && value1.M12 == value2.M12 && value1.M13 == value2.M13 && value1.M21 == value2.M21 && value1.M22 == value2.M22 && value1.M23 == value2.M23 && value1.M31 == value2.M31 && value1.M32 == value2.M32)
		{
			return value1.M33 == value2.M33;
		}
		return false;
	}

	/// <summary>
	/// 判断两个矩阵是否不相等。
	/// </summary>
	/// <param name="value1">第一个矩阵。</param>
	/// <param name="value2">第二个矩阵。</param>
	/// <returns>如果不相等则返回true，否则返回false。</returns>
	public static bool operator !=(FPMatrix value1, FPMatrix value2)
	{
		if (!(value1.M11 != value2.M11) && !(value1.M12 != value2.M12) && !(value1.M13 != value2.M13) && !(value1.M21 != value2.M21) && !(value1.M22 != value2.M22) && !(value1.M23 != value2.M23) && !(value1.M31 != value2.M31) && !(value1.M32 != value2.M32))
		{
			return value1.M33 != value2.M33;
		}
		return true;
	}

	/// <summary>
	/// 判断当前矩阵是否与指定对象相等。
	/// </summary>
	/// <param name="obj">要比较的对象。</param>
	/// <returns>如果相等则返回true，否则返回false。</returns>
	public override bool Equals(object obj)
	{
		if (!(obj is FPMatrix fPMatrix))
		{
			return false;
		}
		if (M11 == fPMatrix.M11 && M12 == fPMatrix.M12 && M13 == fPMatrix.M13 && M21 == fPMatrix.M21 && M22 == fPMatrix.M22 && M23 == fPMatrix.M23 && M31 == fPMatrix.M31 && M32 == fPMatrix.M32)
		{
			return M33 == fPMatrix.M33;
		}
		return false;
	}

	/// <summary>
	/// 获取当前矩阵的哈希代码。
	/// </summary>
	/// <returns>当前矩阵的哈希代码。</returns>
	public override int GetHashCode()
	{
		return M11.GetHashCode() ^ M12.GetHashCode() ^ M13.GetHashCode() ^ M21.GetHashCode() ^ M22.GetHashCode() ^ M23.GetHashCode() ^ M31.GetHashCode() ^ M32.GetHashCode() ^ M33.GetHashCode();
	}

	/// <summary>
	/// 将矩阵转换为字符串表示形式。
	/// </summary>
	/// <returns>矩阵的字符串表示形式。</returns>
	public override string ToString()
	{
		return $"{M11.RawValue}|{M12.RawValue}|{M13.RawValue}|{M21.RawValue}|{M22.RawValue}|{M23.RawValue}|{M31.RawValue}|{M32.RawValue}|{M33.RawValue}";
	}
}

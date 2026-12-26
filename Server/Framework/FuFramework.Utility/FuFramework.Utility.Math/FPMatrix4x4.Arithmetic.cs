// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 四阶矩阵的算术、转置和求逆。
/// </summary>
public partial struct FPMatrix4x4
{
	/// <summary>
	/// 计算两个矩阵的乘积。注意：矩阵乘法不是交换的。
	/// </summary>
	/// <param name="matrix1">第一个矩阵。</param>
	/// <param name="matrix2">第二个矩阵。</param>
	/// <returns>两个矩阵的乘积。</returns>
	public static FPMatrix4x4 Multiply(FPMatrix4x4 matrix1, FPMatrix4x4 matrix2)
	{
		Multiply(ref matrix1, ref matrix2, out var result);
		return result;
	}

	/// <summary>
	/// 计算两个矩阵的乘积。注意：矩阵乘法不是交换的。
	/// </summary>
	/// <param name="matrix1">第一个矩阵。</param>
	/// <param name="matrix2">第二个矩阵。</param>
	/// <param name="result">两个矩阵的乘积。</param>
	public static void Multiply(ref FPMatrix4x4 matrix1, ref FPMatrix4x4 matrix2, out FPMatrix4x4 result)
	{
		result.M11 = matrix1.M11 * matrix2.M11 + matrix1.M12 * matrix2.M21 + matrix1.M13 * matrix2.M31 + matrix1.M14 * matrix2.M41;
		result.M12 = matrix1.M11 * matrix2.M12 + matrix1.M12 * matrix2.M22 + matrix1.M13 * matrix2.M32 + matrix1.M14 * matrix2.M42;
		result.M13 = matrix1.M11 * matrix2.M13 + matrix1.M12 * matrix2.M23 + matrix1.M13 * matrix2.M33 + matrix1.M14 * matrix2.M43;
		result.M14 = matrix1.M11 * matrix2.M14 + matrix1.M12 * matrix2.M24 + matrix1.M13 * matrix2.M34 + matrix1.M14 * matrix2.M44;
		result.M21 = matrix1.M21 * matrix2.M11 + matrix1.M22 * matrix2.M21 + matrix1.M23 * matrix2.M31 + matrix1.M24 * matrix2.M41;
		result.M22 = matrix1.M21 * matrix2.M12 + matrix1.M22 * matrix2.M22 + matrix1.M23 * matrix2.M32 + matrix1.M24 * matrix2.M42;
		result.M23 = matrix1.M21 * matrix2.M13 + matrix1.M22 * matrix2.M23 + matrix1.M23 * matrix2.M33 + matrix1.M24 * matrix2.M43;
		result.M24 = matrix1.M21 * matrix2.M14 + matrix1.M22 * matrix2.M24 + matrix1.M23 * matrix2.M34 + matrix1.M24 * matrix2.M44;
		result.M31 = matrix1.M31 * matrix2.M11 + matrix1.M32 * matrix2.M21 + matrix1.M33 * matrix2.M31 + matrix1.M34 * matrix2.M41;
		result.M32 = matrix1.M31 * matrix2.M12 + matrix1.M32 * matrix2.M22 + matrix1.M33 * matrix2.M32 + matrix1.M34 * matrix2.M42;
		result.M33 = matrix1.M31 * matrix2.M13 + matrix1.M32 * matrix2.M23 + matrix1.M33 * matrix2.M33 + matrix1.M34 * matrix2.M43;
		result.M34 = matrix1.M31 * matrix2.M14 + matrix1.M32 * matrix2.M24 + matrix1.M33 * matrix2.M34 + matrix1.M34 * matrix2.M44;
		result.M41 = matrix1.M41 * matrix2.M11 + matrix1.M42 * matrix2.M21 + matrix1.M43 * matrix2.M31 + matrix1.M44 * matrix2.M41;
		result.M42 = matrix1.M41 * matrix2.M12 + matrix1.M42 * matrix2.M22 + matrix1.M43 * matrix2.M32 + matrix1.M44 * matrix2.M42;
		result.M43 = matrix1.M41 * matrix2.M13 + matrix1.M42 * matrix2.M23 + matrix1.M43 * matrix2.M33 + matrix1.M44 * matrix2.M43;
		result.M44 = matrix1.M41 * matrix2.M14 + matrix1.M42 * matrix2.M24 + matrix1.M43 * matrix2.M34 + matrix1.M44 * matrix2.M44;
	}

	/// <summary>
	/// 将两个矩阵相加。
	/// </summary>
	/// <param name="matrix1">第一个矩阵。</param>
	/// <param name="matrix2">第二个矩阵。</param>
	/// <returns>两个矩阵的和。</returns>
	public static FPMatrix4x4 Add(FPMatrix4x4 matrix1, FPMatrix4x4 matrix2)
	{
		Add(ref matrix1, ref matrix2, out var result);
		return result;
	}

	/// <summary>
	/// 将两个矩阵相加。
	/// </summary>
	/// <param name="matrix1">第一个矩阵。</param>
	/// <param name="matrix2">第二个矩阵。</param>
	/// <param name="result">两个矩阵的和。</param>
	public static void Add(ref FPMatrix4x4 matrix1, ref FPMatrix4x4 matrix2, out FPMatrix4x4 result)
	{
		result.M11 = matrix1.M11 + matrix2.M11;
		result.M12 = matrix1.M12 + matrix2.M12;
		result.M13 = matrix1.M13 + matrix2.M13;
		result.M14 = matrix1.M14 + matrix2.M14;
		result.M21 = matrix1.M21 + matrix2.M21;
		result.M22 = matrix1.M22 + matrix2.M22;
		result.M23 = matrix1.M23 + matrix2.M23;
		result.M24 = matrix1.M24 + matrix2.M24;
		result.M31 = matrix1.M31 + matrix2.M31;
		result.M32 = matrix1.M32 + matrix2.M32;
		result.M33 = matrix1.M33 + matrix2.M33;
		result.M34 = matrix1.M34 + matrix2.M34;
		result.M41 = matrix1.M41 + matrix2.M41;
		result.M42 = matrix1.M42 + matrix2.M42;
		result.M43 = matrix1.M43 + matrix2.M43;
		result.M44 = matrix1.M44 + matrix2.M44;
	}

	/// <summary>
	/// 计算四阶矩阵的逆。
	/// </summary>
	/// <param name="matrix">待求逆的矩阵。</param>
	/// <returns>逆矩阵，行列式为零时各元素均为正无穷。</returns>
	public static FPMatrix4x4 Inverse(FPMatrix4x4 matrix)
	{
		Inverse(ref matrix, out var result);
		return result;
	}

	/// <summary>
	/// 用伴随矩阵除以行列式求逆。
	/// </summary>
	/// <param name="matrix">待求逆的矩阵。</param>
	/// <param name="result">逆矩阵，行列式为零时各元素均为正无穷。</param>
	public static void Inverse(ref FPMatrix4x4 matrix, out FPMatrix4x4 result)
	{
		var minor34 = matrix.M33 * matrix.M44 - matrix.M34 * matrix.M43;
		var minor24 = matrix.M32 * matrix.M44 - matrix.M34 * matrix.M42;
		var minor23 = matrix.M32 * matrix.M43 - matrix.M33 * matrix.M42;
		var minor14 = matrix.M31 * matrix.M44 - matrix.M34 * matrix.M41;
		var minor13 = matrix.M31 * matrix.M43 - matrix.M33 * matrix.M41;
		var minor12 = matrix.M31 * matrix.M42 - matrix.M32 * matrix.M41;

		var cofactor11 = matrix.M22 * minor34 - matrix.M23 * minor24 + matrix.M24 * minor23;
		var cofactor12 = -(matrix.M21 * minor34 - matrix.M23 * minor14 + matrix.M24 * minor13);
		var cofactor13 = matrix.M21 * minor24 - matrix.M22 * minor14 + matrix.M24 * minor12;
		var cofactor14 = -(matrix.M21 * minor23 - matrix.M22 * minor13 + matrix.M23 * minor12);
		var det        = matrix.M11 * cofactor11 + matrix.M12 * cofactor12 + matrix.M13 * cofactor13 + matrix.M14 * cofactor14;
		if (det == FP.Zero)
		{
			var infinity = FP.PositiveInfinity;
			result = new FPMatrix4x4(
				infinity, infinity, infinity, infinity,
				infinity, infinity, infinity, infinity,
				infinity, infinity, infinity, infinity,
				infinity, infinity, infinity, infinity);
			return;
		}

		// 输入和输出可指向同一个变量，算完所有列再写回。
		var inverse    = default(FPMatrix4x4);
		var inverseDet = FP.One / det;
		inverse.M11    = cofactor11 * inverseDet;
		inverse.M21    = cofactor12 * inverseDet;
		inverse.M31    = cofactor13 * inverseDet;
		inverse.M41    = cofactor14 * inverseDet;
		inverse.M12    = -(matrix.M12 * minor34 - matrix.M13 * minor24 + matrix.M14 * minor23) * inverseDet;
		inverse.M22    = (matrix.M11 * minor34 - matrix.M13 * minor14 + matrix.M14 * minor13) * inverseDet;
		inverse.M32    = -(matrix.M11 * minor24 - matrix.M12 * minor14 + matrix.M14 * minor12) * inverseDet;
		inverse.M42    = (matrix.M11 * minor23 - matrix.M12 * minor13 + matrix.M13 * minor12) * inverseDet;
		FillInverseColumns(in matrix, inverseDet, ref inverse);
		result = inverse;
	}

	/// <summary>
	/// 用第二行与末两行的二阶子式补全逆矩阵的第三、四列。
	/// </summary>
	/// <param name="source">待求逆矩阵。</param>
	/// <param name="inverseDet">行列式的倒数。</param>
	/// <param name="result">已写好前两列的逆矩阵。</param>
	private static void FillInverseColumns(in FPMatrix4x4 source, FP inverseDet, ref FPMatrix4x4 result)
	{
		var rows24Cols34 = source.M23 * source.M44 - source.M24 * source.M43;
		var rows24Cols24 = source.M22 * source.M44 - source.M24 * source.M42;
		var rows24Cols23 = source.M22 * source.M43 - source.M23 * source.M42;
		var rows24Cols14 = source.M21 * source.M44 - source.M24 * source.M41;
		var rows24Cols13 = source.M21 * source.M43 - source.M23 * source.M41;
		var rows24Cols12 = source.M21 * source.M42 - source.M22 * source.M41;
		result.M13       = (source.M12 * rows24Cols34 - source.M13 * rows24Cols24 + source.M14 * rows24Cols23) * inverseDet;
		result.M23       = -(source.M11 * rows24Cols34 - source.M13 * rows24Cols14 + source.M14 * rows24Cols13) * inverseDet;
		result.M33       = (source.M11 * rows24Cols24 - source.M12 * rows24Cols14 + source.M14 * rows24Cols12) * inverseDet;
		result.M43       = -(source.M11 * rows24Cols23 - source.M12 * rows24Cols13 + source.M13 * rows24Cols12) * inverseDet;

		var rows23Cols34 = source.M23 * source.M34 - source.M24 * source.M33;
		var rows23Cols24 = source.M22 * source.M34 - source.M24 * source.M32;
		var rows23Cols23 = source.M22 * source.M33 - source.M23 * source.M32;
		var rows23Cols14 = source.M21 * source.M34 - source.M24 * source.M31;
		var rows23Cols13 = source.M21 * source.M33 - source.M23 * source.M31;
		var rows23Cols12 = source.M21 * source.M32 - source.M22 * source.M31;
		result.M14       = -(source.M12 * rows23Cols34 - source.M13 * rows23Cols24 + source.M14 * rows23Cols23) * inverseDet;
		result.M24       = (source.M11 * rows23Cols34 - source.M13 * rows23Cols14 + source.M14 * rows23Cols13) * inverseDet;
		result.M34       = -(source.M11 * rows23Cols24 - source.M12 * rows23Cols14 + source.M14 * rows23Cols12) * inverseDet;
		result.M44       = (source.M11 * rows23Cols23 - source.M12 * rows23Cols13 + source.M13 * rows23Cols12) * inverseDet;
	}

	/// <summary>
	/// 将矩阵乘以一个缩放因子。
	/// </summary>
	/// <param name="matrix1">要缩放的矩阵。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <returns>缩放后的矩阵。</returns>
	public static FPMatrix4x4 Multiply(FPMatrix4x4 matrix1, FP scaleFactor)
	{
		Multiply(ref matrix1, scaleFactor, out var result);
		return result;
	}

	/// <summary>
	/// 将矩阵乘以一个缩放因子。
	/// </summary>
	/// <param name="matrix1">要缩放的矩阵。</param>
	/// <param name="scaleFactor">缩放因子。</param>
	/// <param name="result">缩放后的矩阵。</param>
	public static void Multiply(ref FPMatrix4x4 matrix1, FP scaleFactor, out FPMatrix4x4 result)
	{
		result.M11 = matrix1.M11 * scaleFactor;
		result.M12 = matrix1.M12 * scaleFactor;
		result.M13 = matrix1.M13 * scaleFactor;
		result.M14 = matrix1.M14 * scaleFactor;
		result.M21 = matrix1.M21 * scaleFactor;
		result.M22 = matrix1.M22 * scaleFactor;
		result.M23 = matrix1.M23 * scaleFactor;
		result.M24 = matrix1.M24 * scaleFactor;
		result.M31 = matrix1.M31 * scaleFactor;
		result.M32 = matrix1.M32 * scaleFactor;
		result.M33 = matrix1.M33 * scaleFactor;
		result.M34 = matrix1.M34 * scaleFactor;
		result.M41 = matrix1.M41 * scaleFactor;
		result.M42 = matrix1.M42 * scaleFactor;
		result.M43 = matrix1.M43 * scaleFactor;
		result.M44 = matrix1.M44 * scaleFactor;
	}

	/// <summary>
	/// 创建转置矩阵。
	/// </summary>
	/// <param name="matrix">要转置的矩阵。</param>
	/// <returns>转置后的矩阵。</returns>
	public static FPMatrix4x4 Transpose(FPMatrix4x4 matrix)
	{
		Transpose(ref matrix, out var result);
		return result;
	}

	/// <summary>
	/// 创建转置矩阵。
	/// </summary>
	/// <param name="matrix">要转置的矩阵。</param>
	/// <param name="result">转置后的矩阵。</param>
	public static void Transpose(ref FPMatrix4x4 matrix, out FPMatrix4x4 result)
	{
		result.M11 = matrix.M11;
		result.M12 = matrix.M21;
		result.M13 = matrix.M31;
		result.M14 = matrix.M41;
		result.M21 = matrix.M12;
		result.M22 = matrix.M22;
		result.M23 = matrix.M32;
		result.M24 = matrix.M42;
		result.M31 = matrix.M13;
		result.M32 = matrix.M23;
		result.M33 = matrix.M33;
		result.M34 = matrix.M43;
		result.M41 = matrix.M14;
		result.M42 = matrix.M24;
		result.M43 = matrix.M34;
		result.M44 = matrix.M44;
	}
}

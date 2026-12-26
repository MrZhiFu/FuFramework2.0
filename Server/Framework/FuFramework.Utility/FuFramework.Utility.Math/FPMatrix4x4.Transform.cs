// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 构造平移、缩放、旋转及其组合矩阵。
/// </summary>
public partial struct FPMatrix4x4
{
	/// <summary>
	/// 根据四元数创建旋转矩阵。
	/// </summary>
	/// <param name="quaternion">用于创建矩阵的四元数。</param>
	/// <returns>表示方向的旋转矩阵。</returns>
	public static FPMatrix4x4 Rotate(FPQuaternion quaternion)
	{
		Rotate(ref quaternion, out var result);
		return result;
	}

	/// <summary>
	/// 根据四元数创建旋转矩阵。
	/// </summary>
	/// <param name="quaternion">用于创建矩阵的四元数。</param>
	/// <param name="result">表示方向的旋转矩阵。</param>
	public static void Rotate(ref FPQuaternion quaternion, out FPMatrix4x4 result)
	{
		var fP     = quaternion.x * 2;
		var fP2    = quaternion.y * 2;
		var fP3    = quaternion.z * 2;
		var fP4    = quaternion.x * fP;
		var fP5    = quaternion.y * fP2;
		var fP6    = quaternion.z * fP3;
		var fP7    = quaternion.x * fP2;
		var fP8    = quaternion.x * fP3;
		var fP9    = quaternion.y * fP3;
		var fP10   = quaternion.w * fP;
		var fP11   = quaternion.w * fP2;
		var fP12   = quaternion.w * fP3;
		result.M11 = FP.One - (fP5 + fP6);
		result.M21 = fP7 + fP12;
		result.M31 = fP8 - fP11;
		result.M41 = FP.Zero;
		result.M12 = fP7 - fP12;
		result.M22 = FP.One - (fP4 + fP6);
		result.M32 = fP9 + fP10;
		result.M42 = FP.Zero;
		result.M13 = fP8 + fP11;
		result.M23 = fP9 - fP10;
		result.M33 = FP.One - (fP4 + fP5);
		result.M43 = FP.Zero;
		result.M14 = FP.Zero;
		result.M24 = FP.Zero;
		result.M34 = FP.Zero;
		result.M44 = FP.One;
	}

	/// <summary>
	/// 创建平移矩阵。
	/// </summary>
	/// <param name="xPosition">在 X 轴上的平移量。</param>
	/// <param name="yPosition">在 Y 轴上的平移量。</param>
	/// <param name="zPosition">在 Z 轴上的平移量。</param>
	/// <returns>平移矩阵。</returns>
	public static FPMatrix4x4 Translate(FP xPosition, FP yPosition, FP zPosition)
	{
		var result = default(FPMatrix4x4);
		result.M11 = FP.One;
		result.M12 = FP.Zero;
		result.M13 = FP.Zero;
		result.M14 = xPosition;
		result.M21 = FP.Zero;
		result.M22 = FP.One;
		result.M23 = FP.Zero;
		result.M24 = yPosition;
		result.M31 = FP.Zero;
		result.M32 = FP.Zero;
		result.M33 = FP.One;
		result.M34 = zPosition;
		result.M41 = FP.Zero;
		result.M42 = FP.Zero;
		result.M43 = FP.Zero;
		result.M44 = FP.One;
		return result;
	}

	/// <summary>
	/// 根据三维向量创建平移矩阵。
	/// </summary>
	/// <param name="translation">平移向量。</param>
	/// <returns>平移矩阵。</returns>
	public static FPMatrix4x4 Translate(FPVector3 translation)
	{
		return Translate(translation.x, translation.y, translation.z);
	}

	/// <summary>
	/// 创建缩放矩阵。
	/// </summary>
	/// <param name="xScale">在 X 轴上的缩放值。</param>
	/// <param name="yScale">在 Y 轴上的缩放值。</param>
	/// <param name="zScale">在 Z 轴上的缩放值。</param>
	/// <returns>缩放矩阵。</returns>
	public static FPMatrix4x4 Scale(FP xScale, FP yScale, FP zScale)
	{
		var result = default(FPMatrix4x4);
		result.M11 = xScale;
		result.M12 = FP.Zero;
		result.M13 = FP.Zero;
		result.M14 = FP.Zero;
		result.M21 = FP.Zero;
		result.M22 = yScale;
		result.M23 = FP.Zero;
		result.M24 = FP.Zero;
		result.M31 = FP.Zero;
		result.M32 = FP.Zero;
		result.M33 = zScale;
		result.M34 = FP.Zero;
		result.M41 = FP.Zero;
		result.M42 = FP.Zero;
		result.M43 = FP.Zero;
		result.M44 = FP.One;
		return result;
	}

	/// <summary>
	/// 创建带有中心点的缩放矩阵。
	/// </summary>
	/// <param name="xScale">在 X 轴上的缩放值。</param>
	/// <param name="yScale">在 Y 轴上的缩放值。</param>
	/// <param name="zScale">在 Z 轴上的缩放值。</param>
	/// <param name="centerPoint">缩放的中心点。</param>
	/// <returns>缩放矩阵。</returns>
	public static FPMatrix4x4 Scale(FP xScale, FP yScale, FP zScale, FPVector3 centerPoint)
	{
		var result = Scale(xScale, yScale, zScale);
		// Transform 按列向量相乘，平移量应写入最后一列。
		result.M14 = centerPoint.x * (FP.One - xScale);
		result.M24 = centerPoint.y * (FP.One - yScale);
		result.M34 = centerPoint.z * (FP.One - zScale);
		return result;
	}

	/// <summary>
	/// 创建缩放矩阵。
	/// </summary>
	/// <param name="scales">包含每个轴的缩放值的向量。</param>
	/// <returns>缩放矩阵。</returns>
	public static FPMatrix4x4 Scale(FPVector3 scales)
	{
		return Scale(scales.x, scales.y, scales.z);
	}

	/// <summary>
	/// 创建带有中心点的缩放矩阵。
	/// </summary>
	/// <param name="scales">包含每个轴的缩放值的向量。</param>
	/// <param name="centerPoint">缩放的中心点。</param>
	/// <returns>缩放矩阵。</returns>
	public static FPMatrix4x4 Scale(FPVector3 scales, FPVector3 centerPoint)
	{
		return Scale(scales.x, scales.y, scales.z, centerPoint);
	}

	/// <summary>
	/// 创建均匀缩放矩阵，使每个轴的缩放相等。
	/// </summary>
	/// <param name="scale">均匀缩放因子。</param>
	/// <returns>缩放矩阵。</returns>
	public static FPMatrix4x4 Scale(FP scale)
	{
		return Scale(scale, scale, scale);
	}

	/// <summary>
	/// 创建均匀缩放矩阵，使每个轴的缩放相等，并指定中心点。
	/// </summary>
	/// <param name="scale">均匀缩放因子。</param>
	/// <param name="centerPoint">缩放的中心点。</param>
	/// <returns>缩放矩阵。</returns>
	public static FPMatrix4x4 Scale(FP scale, FPVector3 centerPoint)
	{
		return Scale(scale, scale, scale, centerPoint);
	}

	/// <summary>
	/// 创建围绕 X 轴旋转的矩阵。
	/// </summary>
	/// <param name="radians">围绕 X 轴旋转的弧度。</param>
	/// <returns>旋转矩阵。</returns>
	public static FPMatrix4x4 RotateX(FP radians)
	{
		var fP     = FPMath.Cos(radians);
		var fP2    = FPMath.Sin(radians);
		var result = default(FPMatrix4x4);
		result.M11 = FP.One;
		result.M12 = FP.Zero;
		result.M13 = FP.Zero;
		result.M14 = FP.Zero;
		result.M21 = FP.Zero;
		result.M22 = fP;
		result.M23 = fP2;
		result.M24 = FP.Zero;
		result.M31 = FP.Zero;
		result.M32 = -fP2;
		result.M33 = fP;
		result.M34 = FP.Zero;
		result.M41 = FP.Zero;
		result.M42 = FP.Zero;
		result.M43 = FP.Zero;
		result.M44 = FP.One;
		return result;
	}

	/// <summary>
	/// 创建围绕 X 轴旋转的矩阵，并指定中心点。
	/// </summary>
	/// <param name="radians">围绕 X 轴旋转的弧度。</param>
	/// <param name="centerPoint">旋转的中心点。</param>
	/// <returns>旋转矩阵。</returns>
	public static FPMatrix4x4 RotateX(FP radians, FPVector3 centerPoint)
	{
		var fP     = FPMath.Cos(radians);
		var fP2    = FPMath.Sin(radians);
		var m      = centerPoint.y * (FP.One - fP) + centerPoint.z * fP2;
		var m2     = centerPoint.z * (FP.One - fP) - centerPoint.y * fP2;
		var result = default(FPMatrix4x4);
		result.M11 = FP.One;
		result.M12 = FP.Zero;
		result.M13 = FP.Zero;
		result.M14 = FP.Zero;
		result.M21 = FP.Zero;
		result.M22 = fP;
		result.M23 = fP2;
		result.M24 = FP.Zero;
		result.M31 = FP.Zero;
		result.M32 = -fP2;
		result.M33 = fP;
		result.M34 = FP.Zero;
		result.M41 = FP.Zero;
		result.M42 = m;
		result.M43 = m2;
		result.M44 = FP.One;
		return result;
	}

	/// <summary>
	/// 创建围绕 Y 轴旋转的矩阵。
	/// </summary>
	/// <param name="radians">围绕 Y 轴旋转的弧度。</param>
	/// <returns>旋转矩阵。</returns>
	public static FPMatrix4x4 RotateY(FP radians)
	{
		var fP     = FPMath.Cos(radians);
		var fP2    = FPMath.Sin(radians);
		var result = default(FPMatrix4x4);
		result.M11 = fP;
		result.M12 = FP.Zero;
		result.M13 = -fP2;
		result.M14 = FP.Zero;
		result.M21 = FP.Zero;
		result.M22 = FP.One;
		result.M23 = FP.Zero;
		result.M24 = FP.Zero;
		result.M31 = fP2;
		result.M32 = FP.Zero;
		result.M33 = fP;
		result.M34 = FP.Zero;
		result.M41 = FP.Zero;
		result.M42 = FP.Zero;
		result.M43 = FP.Zero;
		result.M44 = FP.One;
		return result;
	}

	/// <summary>
	/// 创建围绕 Y 轴旋转的矩阵，并指定中心点。
	/// </summary>
	/// <param name="radians">围绕 Y 轴旋转的弧度。</param>
	/// <param name="centerPoint">旋转的中心点。</param>
	/// <returns>旋转矩阵。</returns>
	public static FPMatrix4x4 RotateY(FP radians, FPVector3 centerPoint)
	{
		var fP     = FPMath.Cos(radians);
		var fP2    = FPMath.Sin(radians);
		var m      = centerPoint.x * (FP.One - fP) - centerPoint.z * fP2;
		var m2     = centerPoint.x * (FP.One - fP) + centerPoint.x * fP2;
		var result = default(FPMatrix4x4);
		result.M11 = fP;
		result.M12 = FP.Zero;
		result.M13 = -fP2;
		result.M14 = FP.Zero;
		result.M21 = FP.Zero;
		result.M22 = FP.One;
		result.M23 = FP.Zero;
		result.M24 = FP.Zero;
		result.M31 = fP2;
		result.M32 = FP.Zero;
		result.M33 = fP;
		result.M34 = FP.Zero;
		result.M41 = m;
		result.M42 = FP.Zero;
		result.M43 = m2;
		result.M44 = FP.One;
		return result;
	}

	/// <summary>
	/// 创建围绕 Z 轴旋转的矩阵。
	/// </summary>
	/// <param name="radians">围绕 Z 轴旋转的弧度。</param>
	/// <returns>旋转矩阵。</returns>
	public static FPMatrix4x4 RotateZ(FP radians)
	{
		var fP     = FPMath.Cos(radians);
		var fP2    = FPMath.Sin(radians);
		var result = default(FPMatrix4x4);
		result.M11 = fP;
		result.M12 = fP2;
		result.M13 = FP.Zero;
		result.M14 = FP.Zero;
		result.M21 = -fP2;
		result.M22 = fP;
		result.M23 = FP.Zero;
		result.M24 = FP.Zero;
		result.M31 = FP.Zero;
		result.M32 = FP.Zero;
		result.M33 = FP.One;
		result.M34 = FP.Zero;
		result.M41 = FP.Zero;
		result.M42 = FP.Zero;
		result.M43 = FP.Zero;
		result.M44 = FP.One;
		return result;
	}

	/// <summary>
	/// 创建围绕 Z 轴旋转的矩阵，并指定中心点。
	/// </summary>
	/// <param name="radians">围绕 Z 轴旋转的弧度。</param>
	/// <param name="centerPoint">旋转的中心点。</param>
	/// <returns>旋转矩阵。</returns>
	public static FPMatrix4x4 RotateZ(FP radians, FPVector3 centerPoint)
	{
		var fP     = FPMath.Cos(radians);
		var fP2    = FPMath.Sin(radians);
		_          = centerPoint.x * (1 - fP) + centerPoint.y * fP2;
		_          = centerPoint.y * (1 - fP) - centerPoint.x * fP2;
		var result = default(FPMatrix4x4);
		result.M11 = fP;
		result.M12 = fP2;
		result.M13 = FP.Zero;
		result.M14 = FP.Zero;
		result.M21 = -fP2;
		result.M22 = fP;
		result.M23 = FP.Zero;
		result.M24 = FP.Zero;
		result.M31 = FP.Zero;
		result.M32 = FP.Zero;
		result.M33 = FP.One;
		result.M34 = FP.Zero;
		result.M41 = FP.Zero;
		result.M42 = FP.Zero;
		result.M43 = FP.Zero;
		result.M44 = FP.One;
		return result;
	}

	/// <summary>
	/// 按轴角构造齐次旋转矩阵。
	/// </summary>
	/// <param name="axis">旋转轴的单位向量。</param>
	/// <param name="angle">旋转角，单位为弧度。</param>
	/// <param name="result">绕指定轴旋转的矩阵。</param>
	public static void AxisAngle(ref FPVector3 axis, FP angle, out FPMatrix4x4 result)
	{
		var x      = axis.x;
		var y      = axis.y;
		var z      = axis.z;
		var fP     = FPMath.Sin(angle);
		var fP2    = FPMath.Cos(angle);
		var fP3    = x * x;
		var fP4    = y * y;
		var fP5    = z * z;
		var fP6    = x * y;
		var fP7    = x * z;
		var fP8    = y * z;
		result.M11 = fP3 + fP2 * (FP.One - fP3);
		result.M12 = fP6 - fP2 * fP6 + fP * z;
		result.M13 = fP7 - fP2 * fP7 - fP * y;
		result.M14 = FP.Zero;
		result.M21 = fP6 - fP2 * fP6 - fP * z;
		result.M22 = fP4 + fP2 * (FP.One - fP4);
		result.M23 = fP8 - fP2 * fP8 + fP * x;
		result.M24 = FP.Zero;
		result.M31 = fP7 - fP2 * fP7 + fP * y;
		result.M32 = fP8 - fP2 * fP8 - fP * x;
		result.M33 = fP5 + fP2 * (FP.One - fP5);
		result.M34 = FP.Zero;
		result.M41 = FP.Zero;
		result.M42 = FP.Zero;
		result.M43 = FP.Zero;
		result.M44 = FP.One;
	}

	/// <summary>
	/// 按轴角构造齐次旋转矩阵。
	/// </summary>
	/// <param name="angle">旋转角，单位为弧度。</param>
	/// <param name="axis">旋转轴的单位向量。</param>
	/// <returns>绕指定轴旋转的矩阵。</returns>
	public static FPMatrix4x4 AngleAxis(FP angle, FPVector3 axis)
	{
		AxisAngle(ref axis, angle, out var result);
		return result;
	}

	/// <summary>
	/// 创建平移、旋转和缩放的组合矩阵。
	/// </summary>
	/// <param name="translation">平移向量。</param>
	/// <param name="rotation">旋转四元数。</param>
	/// <param name="scale">缩放向量。</param>
	/// <param name="matrix">组合后的矩阵。</param>
	public static void TRS(FPVector3 translation, FPQuaternion rotation, FPVector3 scale, out FPMatrix4x4 matrix)
	{
		matrix = Translate(translation) * Rotate(rotation) * Scale(scale);
	}

	/// <summary>
	/// 创建平移、旋转和缩放的组合矩阵。
	/// </summary>
	/// <param name="translation">平移向量。</param>
	/// <param name="rotation">旋转四元数。</param>
	/// <param name="scale">缩放向量。</param>
	/// <returns>组合后的矩阵。</returns>
	public static FPMatrix4x4 TRS(FPVector3 translation, FPQuaternion rotation, FPVector3 scale)
	{
		TRS(translation, rotation, scale, out var matrix);
		return matrix;
	}
}

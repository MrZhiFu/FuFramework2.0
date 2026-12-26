// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 从旋转轴、朝向或四元数构造三阶旋转矩阵。
/// </summary>
public partial struct FPMatrix
{
	/// <summary>
	/// 根据三个轴的旋转弧度创建矩阵。
	/// </summary>
	/// <param name="yaw">绕纵轴的偏航角。</param>
	/// <param name="pitch">绕横轴的俯仰角。</param>
	/// <param name="roll">绕前向轴的滚转角。</param>
	/// <returns>组合旋转矩阵。</returns>
	public static FPMatrix CreateFromYawPitchRoll(FP yaw, FP pitch, FP roll)
	{
		FPQuaternion.CreateFromYawPitchRoll(yaw, pitch, roll, out var result);
		CreateFromQuaternion(ref result, out var result2);
		return result2;
	}

	/// <summary>
	/// 创建绕X轴旋转的矩阵。
	/// </summary>
	/// <param name="radians">旋转角度（弧度）。</param>
	/// <returns>生成的旋转矩阵。</returns>
	public static FPMatrix CreateRotationX(FP radians)
	{
		var fP     = FP.Cos(radians);
		var fP2    = FP.Sin(radians);
		var result = default(FPMatrix);
		result.M11 = FP.One;
		result.M12 = FP.Zero;
		result.M13 = FP.Zero;
		result.M21 = FP.Zero;
		result.M22 = fP;
		result.M23 = fP2;
		result.M31 = FP.Zero;
		result.M32 = -fP2;
		result.M33 = fP;
		return result;
	}

	/// <summary>
	/// 创建绕X轴旋转的矩阵，并将结果输出到指定的矩阵。
	/// </summary>
	/// <param name="radians">旋转角度（弧度）。</param>
	/// <param name="result">输出的旋转矩阵。</param>
	public static void CreateRotationX(FP radians, out FPMatrix result)
	{
		var fP     = FP.Cos(radians);
		var fP2    = FP.Sin(radians);
		result.M11 = FP.One;
		result.M12 = FP.Zero;
		result.M13 = FP.Zero;
		result.M21 = FP.Zero;
		result.M22 = fP;
		result.M23 = fP2;
		result.M31 = FP.Zero;
		result.M32 = -fP2;
		result.M33 = fP;
	}

	/// <summary>
	/// 创建绕Y轴旋转的矩阵。
	/// </summary>
	/// <param name="radians">旋转角度（弧度）。</param>
	/// <returns>生成的旋转矩阵。</returns>
	public static FPMatrix CreateRotationY(FP radians)
	{
		var fP     = FP.Cos(radians);
		var fP2    = FP.Sin(radians);
		var result = default(FPMatrix);
		result.M11 = fP;
		result.M12 = FP.Zero;
		result.M13 = -fP2;
		result.M21 = FP.Zero;
		result.M22 = FP.One;
		result.M23 = FP.Zero;
		result.M31 = fP2;
		result.M32 = FP.Zero;
		result.M33 = fP;
		return result;
	}

	/// <summary>
	/// 创建绕Y轴旋转的矩阵，并将结果输出到指定的矩阵。
	/// </summary>
	/// <param name="radians">旋转角度（弧度）。</param>
	/// <param name="result">输出的旋转矩阵。</param>
	public static void CreateRotationY(FP radians, out FPMatrix result)
	{
		var fP     = FP.Cos(radians);
		var fP2    = FP.Sin(radians);
		result.M11 = fP;
		result.M12 = FP.Zero;
		result.M13 = -fP2;
		result.M21 = FP.Zero;
		result.M22 = FP.One;
		result.M23 = FP.Zero;
		result.M31 = fP2;
		result.M32 = FP.Zero;
		result.M33 = fP;
	}

	/// <summary>
	/// 创建绕Z轴旋转的矩阵。
	/// </summary>
	/// <param name="radians">旋转角度（弧度）。</param>
	/// <returns>生成的旋转矩阵。</returns>
	public static FPMatrix CreateRotationZ(FP radians)
	{
		var fP     = FP.Cos(radians);
		var fP2    = FP.Sin(radians);
		var result = default(FPMatrix);
		result.M11 = fP;
		result.M12 = fP2;
		result.M13 = FP.Zero;
		result.M21 = -fP2;
		result.M22 = fP;
		result.M23 = FP.Zero;
		result.M31 = FP.Zero;
		result.M32 = FP.Zero;
		result.M33 = FP.One;
		return result;
	}

	/// <summary>
	/// 创建绕Z轴旋转的矩阵，并将结果输出到指定的矩阵。
	/// </summary>
	/// <param name="radians">旋转角度（弧度）。</param>
	/// <param name="result">输出的旋转矩阵。</param>
	public static void CreateRotationZ(FP radians, out FPMatrix result)
	{
		var fP     = FP.Cos(radians);
		var fP2    = FP.Sin(radians);
		result.M11 = fP;
		result.M12 = fP2;
		result.M13 = FP.Zero;
		result.M21 = -fP2;
		result.M22 = fP;
		result.M23 = FP.Zero;
		result.M31 = FP.Zero;
		result.M32 = FP.Zero;
		result.M33 = FP.One;
	}

	/// <summary>
	/// 根据位置和目标创建视图矩阵
	/// </summary>
	/// <param name="position">观察者的位置</param>
	/// <param name="target">观察目标的位置</param>
	/// <returns>返回一个新的视图矩阵</returns>
	public static FPMatrix CreateFromLookAt(FPVector3 position, FPVector3 target)
	{
		LookAt(target - position, FPVector3.up, out var result);
		return result;
	}

	/// <summary>
	/// 创建一个观察矩阵。
	/// </summary>
	/// <param name="forward">前向向量。</param>
	/// <param name="upwards">向上向量。</param>
	/// <returns>观察矩阵。</returns>
	public static FPMatrix LookAt(FPVector3 forward, FPVector3 upwards)
	{
		LookAt(forward, upwards, out var result);
		return result;
	}

	/// <summary>
	/// 创建一个观察矩阵。
	/// </summary>
	/// <param name="forward">前向向量。</param>
	/// <param name="upwards">向上向量。</param>
	/// <param name="result">输出的观察矩阵。</param>
	public static void LookAt(FPVector3 forward, FPVector3 upwards, out FPMatrix result)
	{
		var fPVector = forward;
		fPVector.Normalize();
		var vector = FPVector3.Cross(upwards, fPVector);
		vector.Normalize();
		var fPVector2 = FPVector3.Cross(fPVector, vector);
		result.M11    = vector.x;
		result.M21    = fPVector2.x;
		result.M31    = fPVector.x;
		result.M12    = vector.y;
		result.M22    = fPVector2.y;
		result.M32    = fPVector.y;
		result.M13    = vector.z;
		result.M23    = fPVector2.z;
		result.M33    = fPVector.z;
	}

	/// <summary>
	/// 根据四元数创建表示方向的矩阵。
	/// </summary>
	/// <param name="quaternion">用于创建矩阵的四元数。</param>
	/// <returns>表示方向的矩阵。</returns>
	public static FPMatrix CreateFromQuaternion(FPQuaternion quaternion)
	{
		CreateFromQuaternion(ref quaternion, out var result);
		return result;
	}

	/// <summary>
	/// 根据四元数创建表示方向的矩阵。
	/// </summary>
	/// <param name="quaternion">用于创建矩阵的四元数。</param>
	/// <param name="result">表示方向的矩阵。</param>
	public static void CreateFromQuaternion(ref FPQuaternion quaternion, out FPMatrix result)
	{
		var fP     = quaternion.x * quaternion.x;
		var fP2    = quaternion.y * quaternion.y;
		var fP3    = quaternion.z * quaternion.z;
		var fP4    = quaternion.x * quaternion.y;
		var fP5    = quaternion.z * quaternion.w;
		var fP6    = quaternion.z * quaternion.x;
		var fP7    = quaternion.y * quaternion.w;
		var fP8    = quaternion.y * quaternion.z;
		var fP9    = quaternion.x * quaternion.w;
		result.M11 = FP.One - 2 * (fP2 + fP3);
		result.M12 = 2 * (fP4 + fP5);
		result.M13 = 2 * (fP6 - fP7);
		result.M21 = 2 * (fP4 - fP5);
		result.M22 = FP.One - 2 * (fP3 + fP);
		result.M23 = 2 * (fP8 + fP9);
		result.M31 = 2 * (fP6 + fP7);
		result.M32 = 2 * (fP8 - fP9);
		result.M33 = FP.One - 2 * (fP2 + fP);
	}

	/// <summary>
	/// 按轴角构造三阶旋转矩阵。
	/// </summary>
	/// <param name="axis">旋转轴的单位向量。</param>
	/// <param name="angle">旋转角，单位为弧度。</param>
	/// <param name="result">绕指定轴旋转的矩阵。</param>
	public static void CreateFromAxisAngle(ref FPVector3 axis, FP angle, out FPMatrix result)
	{
		var x      = axis.x;
		var y      = axis.y;
		var z      = axis.z;
		var fP     = FP.Sin(angle);
		var fP2    = FP.Cos(angle);
		var fP3    = x * x;
		var fP4    = y * y;
		var fP5    = z * z;
		var fP6    = x * y;
		var fP7    = x * z;
		var fP8    = y * z;
		result.M11 = fP3 + fP2 * (FP.One - fP3);
		result.M12 = fP6 - fP2 * fP6 + fP * z;
		result.M13 = fP7 - fP2 * fP7 - fP * y;
		result.M21 = fP6 - fP2 * fP6 - fP * z;
		result.M22 = fP4 + fP2 * (FP.One - fP4);
		result.M23 = fP8 - fP2 * fP8 + fP * x;
		result.M31 = fP7 - fP2 * fP7 + fP * y;
		result.M32 = fP8 - fP2 * fP8 - fP * x;
		result.M33 = fP5 + fP2 * (FP.One - fP5);
	}

	/// <summary>
	/// 按轴角构造三阶旋转矩阵。
	/// </summary>
	/// <param name="angle">旋转角，单位为弧度。</param>
	/// <param name="axis">旋转轴的单位向量。</param>
	/// <returns>绕指定轴旋转的矩阵。</returns>
	public static FPMatrix AngleAxis(FP angle, FPVector3 axis)
	{
		CreateFromAxisAngle(ref axis, angle, out var result);
		return result;
	}
}

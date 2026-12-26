using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 用四个定点分量表示三维旋转。
/// </summary>
[Serializable]
public partial struct FPQuaternion
{
	/// <summary>
	/// 四元数的 X 分量。
	/// </summary>
	public FP x;

	/// <summary>
	/// 四元数的 Y 分量。
	/// </summary>
	public FP y;

	/// <summary>
	/// 四元数的 Z 分量。
	/// </summary>
	public FP z;

	/// <summary>
	/// 四元数的 W 分量。
	/// </summary>
	public FP w;

	/// <summary>
	/// 从旋转矩阵的对应分量求出的欧拉角，单位为度。
	/// </summary>
	public FPVector3 eulerAngles
	{
		get
		{
			var fPVector = default(FPVector3);
			var fP       = y * y;
			var fP2      = -2 * FP.One * (fP + z * z) + FP.One;
			var fP3      = 2 * FP.One * (x * y - w * z);
			var fP4      = -2 * FP.One * (x * z + w * y);
			var fP5      = 2 * FP.One * (y * z - w * x);
			var fP6      = -2 * FP.One * (x * x + fP) + FP.One;
			fP4          = ((fP4 > FP.One) ? FP.One : fP4);
			fP4          = ((fP4 < -FP.One) ? (-FP.One) : fP4);
			fPVector.x   = FP.Atan2(fP5, fP6) * FP.Rad2Deg;
			fPVector.y   = FP.Asin(fP4) * FP.Rad2Deg;
			fPVector.z   = FP.Atan2(fP3, fP2) * FP.Rad2Deg;
			return fPVector * -1;
		}
	}

	/// <summary>
	/// 直接从四元数分量求出的欧拉角，单位为弧度。
	/// </summary>
	public FPVector3 eulerAnglesNew
	{
		get
		{
			var fP    = 2 * (x * z + w * y);
			var fP2   = w * w - x * x - y * y + z * z;
			var value = -2 * (y * z - w * x);
			var fP3   = 2 * (x * y + w * z);
			return new FPVector3(z: FP.Atan2(fP3, w * w - x * x + y * y - z * z), x: FP.Atan2(fP, fP2), y: FP.Asin(value));
		}
	}

	/// <summary>
	/// 初始化一个新的四元数实例。
	/// </summary>
	/// <param name="x">四元数的 X 分量。</param>
	/// <param name="y">四元数的 Y 分量。</param>
	/// <param name="z">四元数的 Z 分量。</param>
	/// <param name="w">四元数的 W 分量。</param>
	public FPQuaternion(FP x, FP y, FP z, FP w)
	{
		this.x = x;
		this.y = y;
		this.z = z;
		this.w = w;
	}

	/// <summary>
	/// 设置四元数的各个分量。
	/// </summary>
	/// <param name="new_x">新的 X 分量。</param>
	/// <param name="new_y">新的 Y 分量。</param>
	/// <param name="new_z">新的 Z 分量。</param>
	/// <param name="new_w">新的 W 分量。</param>
	public void Set(FP new_x, FP new_y, FP new_z, FP new_w)
	{
		x = new_x;
		y = new_y;
		z = new_z;
		w = new_w;
	}

	/// <summary>
	/// 根据从一个方向到另一个方向的旋转设置四元数。
	/// </summary>
	/// <param name="fromDirection">起始方向。</param>
	/// <param name="toDirection">目标方向。</param>
	public void SetFromToRotation(FPVector3 fromDirection, FPVector3 toDirection)
	{
		var fPQuaternion = FromToRotation(fromDirection, toDirection);
		Set(fPQuaternion.x, fPQuaternion.y, fPQuaternion.z, fPQuaternion.w);
	}

	/// <summary>
	/// 计算两个四元数之间的夹角。
	/// </summary>
	/// <param name="a">第一个四元数。</param>
	/// <param name="b">第二个四元数。</param>
	/// <returns>两个四元数之间的夹角（以度为单位）。</returns>
	public static FP Angle(FPQuaternion a, FPQuaternion b)
	{
		var fPQuaternion = Inverse(a);
		var fP           = FP.Acos((b * fPQuaternion).w) * 2 * FP.Rad2Deg;
		if (fP > 180)
		{
			fP = 360 - fP;
		}
		return fP;
	}

	/// <summary>
	/// 根据指定的前方向量创建一个四元数，使用默认的向上向量。
	/// </summary>
	/// <param name="forward">前方向量。</param>
	/// <returns>表示旋转的四元数。</returns>
	public static FPQuaternion LookRotation(FPVector3 forward)
	{
		return CreateFromMatrix(FPMatrix.LookAt(forward, FPVector3.up));
	}

	/// <summary>
	/// 根据指定的前方向量和向上向量创建一个四元数。
	/// </summary>
	/// <param name="forward">前方向量。</param>
	/// <param name="upwards">向上向量。</param>
	/// <returns>表示旋转的四元数。</returns>
	public static FPQuaternion LookRotation(FPVector3 forward, FPVector3 upwards)
	{
		return CreateFromMatrix(FPMatrix.LookAt(forward, upwards));
	}

	/// <summary>
	/// 在两个四元数之间进行球面线性插值。
	/// </summary>
	/// <param name="from">起始四元数。</param>
	/// <param name="to">目标四元数。</param>
	/// <param name="t">插值参数，范围在 0 到 1 之间。</param>
	/// <returns>插值结果四元数。</returns>
	public static FPQuaternion Slerp(FPQuaternion from, FPQuaternion to, FP t)
	{
		t       = FPMath.Clamp01(t);
		var dot = Dot(from, to);
		if (dot < FP.Zero)
		{
			to  = Multiply(to, -1);
			dot = -dot;
		}

		// 同向时夹角的正弦接近零，改用归一化线性插值避免除零。
		if (dot >= FP.One - FP.EN6) return LerpUnclamped(from, to, t);

		var angle = FP.Acos(dot);
		return Multiply(Multiply(from, FP.Sin((1 - t) * angle)) + Multiply(to, FP.Sin(t * angle)), 1 / FP.Sin(angle));
	}

	/// <summary>
	/// 将一个四元数朝向另一个四元数旋转，但不超过指定的最大角度。
	/// </summary>
	/// <param name="from">起始四元数。</param>
	/// <param name="to">目标四元数。</param>
	/// <param name="maxDegreesDelta">最大旋转角度（以度为单位）。</param>
	/// <returns>旋转后的四元数。</returns>
	public static FPQuaternion RotateTowards(FPQuaternion from, FPQuaternion to, FP maxDegreesDelta)
	{
		var fP = Dot(from, to);
		if (fP < FP.Zero)
		{
			to = Multiply(to, -1);
			fP = -fP;
		}
		var fP2 = FP.Acos(fP);
		var fP3 = fP2 * 2;
		maxDegreesDelta *= FP.Deg2Rad;
		if (maxDegreesDelta >= fP3)
		{
			return to;
		}
		maxDegreesDelta /= fP3;
		return Multiply(Multiply(from, FP.Sin((1 - maxDegreesDelta) * fP2)) + Multiply(to, FP.Sin(maxDegreesDelta * fP2)), 1 / FP.Sin(fP2));
	}

	/// <summary>
	/// 按三个坐标轴的角度合成旋转。
	/// </summary>
	/// <param name="x">绕横轴的度数。</param>
	/// <param name="y">绕纵轴的度数。</param>
	/// <param name="z">绕前向轴的度数。</param>
	/// <returns>合成的旋转四元数。</returns>
	public static FPQuaternion Euler(FP x, FP y, FP z)
	{
		x *= FP.Deg2Rad;
		y *= FP.Deg2Rad;
		z *= FP.Deg2Rad;
		CreateFromYawPitchRoll(y, x, z, out var result);
		return result;
	}

	/// <summary>
	/// 根据以度为单位的欧拉角合成旋转。
	/// </summary>
	/// <param name="eulerAngles">分别绕三个坐标轴旋转的度数。</param>
	/// <returns>合成的旋转四元数。</returns>
	public static FPQuaternion Euler(FPVector3 eulerAngles)
	{
		return Euler(eulerAngles.x, eulerAngles.y, eulerAngles.z);
	}

	/// <summary>
	/// 根据指定的角度和轴创建一个四元数。
	/// </summary>
	/// <param name="angle">旋转角度（以度为单位）。</param>
	/// <param name="axis">旋转轴。</param>
	/// <returns>表示旋转的四元数。</returns>
	public static FPQuaternion AngleAxis(FP angle, FPVector3 axis)
	{
		axis *= FP.Deg2Rad;
		axis.Normalize();
		var fP     = angle * FP.Deg2Rad * FP.Half;
		var fP2    = FP.Sin(fP);
		var result = default(FPQuaternion);
		result.x   = axis.x * fP2;
		result.y   = axis.y * fP2;
		result.z   = axis.z * fP2;
		result.w   = FP.Cos(fP);
		return result;
	}

	/// <summary>
	/// 将偏航、俯仰和滚转合成四元数。
	/// </summary>
	/// <param name="yaw">绕纵轴的弧度。</param>
	/// <param name="pitch">绕横轴的弧度。</param>
	/// <param name="roll">绕前向轴的弧度。</param>
	/// <param name="result">合成的旋转四元数。</param>
	public static void CreateFromYawPitchRoll(FP yaw, FP pitch, FP roll, out FPQuaternion result)
	{
		var fP   = roll * FP.Half;
		var fP2  = FP.Sin(fP);
		var fP3  = FP.Cos(fP);
		var fP4  = pitch * FP.Half;
		var fP5  = FP.Sin(fP4);
		var fP6  = FP.Cos(fP4);
		var fP7  = yaw * FP.Half;
		var fP8  = FP.Sin(fP7);
		var fP9  = FP.Cos(fP7);
		result.x = fP9 * fP5 * fP3 + fP8 * fP6 * fP2;
		result.y = fP8 * fP6 * fP3 - fP9 * fP5 * fP2;
		result.z = fP9 * fP6 * fP2 - fP8 * fP5 * fP3;
		result.w = fP9 * fP6 * fP3 + fP8 * fP5 * fP2;
	}

	/// <summary>
	/// 计算从一个向量到另一个向量的旋转四元数。
	/// </summary>
	/// <param name="fromVector3">起始向量。</param>
	/// <param name="toVector3">目标向量。</param>
	/// <returns>表示从一个向量到另一个向量的旋转的四元数。</returns>
	public static FPQuaternion FromToRotation(FPVector3 fromVector3, FPVector3 toVector3)
	{
		var fPVector = FPVector3.Cross(fromVector3, toVector3);
		var result   = new FPQuaternion(fPVector.x, fPVector.y, fPVector.z, FPVector3.Dot(fromVector3, toVector3));
		result.w += FP.Sqrt(fromVector3.sqrMagnitude * toVector3.sqrMagnitude);
		result.Normalize();
		return result;
	}

	/// <summary>
	/// 在两个四元数之间进行线性插值。
	/// </summary>
	/// <param name="a">起始四元数。</param>
	/// <param name="b">目标四元数。</param>
	/// <param name="t">插值参数，范围在 0 到 1 之间。</param>
	/// <returns>插值结果四元数。</returns>
	public static FPQuaternion Lerp(FPQuaternion a, FPQuaternion b, FP t)
	{
		t = FPMath.Clamp(t, FP.Zero, FP.One);
		return LerpUnclamped(a, b, t);
	}

	/// <summary>
	/// 在两个四元数之间进行线性插值，不进行参数限制。
	/// </summary>
	/// <param name="a">起始四元数。</param>
	/// <param name="b">目标四元数。</param>
	/// <param name="t">插值参数。</param>
	/// <returns>插值结果四元数。</returns>
	public static FPQuaternion LerpUnclamped(FPQuaternion a, FPQuaternion b, FP t)
	{
		var result = Multiply(a, 1 - t) + Multiply(b, t);
		result.Normalize();
		return result;
	}

	/// <summary>
	/// 从轴和角度创建一个四元数。
	/// </summary>
	/// <param name="axis">旋转轴，必须是单位向量。</param>
	/// <param name="angle">旋转角度，以弧度为单位。</param>
	/// <returns>表示旋转的 FPQuaternion。</returns>
	public static FPQuaternion CreateFromAxisAngle(FPVector3 axis, FP angle)
	{
		axis      = axis.normalized;
		var value = angle * FP.Half;
		var fP    = FPMath.Sin(value);
		var fP2   = FPMath.Cos(value);
		return new FPQuaternion(axis.x * fP, axis.y * fP, axis.z * fP, fP2);
	}

	/// <summary>
	/// 从矩阵创建一个四元数。
	/// </summary>
	/// <param name="matrix">表示方向的矩阵。</param>
	/// <returns>表示方向的 FPQuaternion。</returns>
	public static FPQuaternion CreateFromMatrix(FPMatrix matrix)
	{
		CreateFromMatrix(ref matrix, out var result);
		return result;
	}

	/// <summary>
	/// 从矩阵创建一个四元数。
	/// </summary>
	/// <param name="matrix">表示方向的矩阵。</param>
	/// <param name="result">表示方向的 FPQuaternion。</param>
	public static void CreateFromMatrix(ref FPMatrix matrix, out FPQuaternion result)
	{
		var fP = matrix.M11 + matrix.M22 + matrix.M33;
		if (fP > FP.Zero)
		{
			var fP2  = FP.Sqrt(fP + FP.One);
			result.w = fP2 * FP.Half;
			fP2      = FP.Half / fP2;
			result.x = (matrix.M23 - matrix.M32) * fP2;
			result.y = (matrix.M31 - matrix.M13) * fP2;
			result.z = (matrix.M12 - matrix.M21) * fP2;
		}
		else if (matrix.M11 >= matrix.M22 && matrix.M11 >= matrix.M33)
		{
			var fP3  = FP.Sqrt(FP.One + matrix.M11 - matrix.M22 - matrix.M33);
			var fP4  = FP.Half / fP3;
			result.x = FP.Half * fP3;
			result.y = (matrix.M12 + matrix.M21) * fP4;
			result.z = (matrix.M13 + matrix.M31) * fP4;
			result.w = (matrix.M23 - matrix.M32) * fP4;
		}
		else if (matrix.M22 > matrix.M33)
		{
			var fP5  = FP.Sqrt(FP.One + matrix.M22 - matrix.M11 - matrix.M33);
			var fP6  = FP.Half / fP5;
			result.x = (matrix.M21 + matrix.M12) * fP6;
			result.y = FP.Half * fP5;
			result.z = (matrix.M32 + matrix.M23) * fP6;
			result.w = (matrix.M31 - matrix.M13) * fP6;
		}
		else
		{
			var fP7  = FP.Sqrt(FP.One + matrix.M33 - matrix.M11 - matrix.M22);
			var fP8  = FP.Half / fP7;
			result.x = (matrix.M31 + matrix.M13) * fP8;
			result.y = (matrix.M32 + matrix.M23) * fP8;
			result.z = FP.Half * fP7;
			result.w = (matrix.M12 - matrix.M21) * fP8;
		}
	}
}

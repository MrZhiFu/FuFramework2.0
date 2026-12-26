using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 使用定点分量表示的三维向量及其几何运算。
/// </summary>
[Serializable]
public partial struct FPVector3
{
	/// <summary>
	/// 向量的 X 分量。
	/// </summary>
	public FP x;

	/// <summary>
	/// 向量的 Y 分量。
	/// </summary>
	public FP y;

	/// <summary>
	/// 向量的 Z 分量。
	/// </summary>
	public FP z;

	/// <summary>
	/// 获取向量的平方长度。
	/// </summary>
	/// <returns>返回向量的平方长度。</returns>
	public FP sqrMagnitude => x * x + y * y + z * z;

	/// <summary>
	/// 获取向量的长度。
	/// </summary>
	/// <returns>返回向量的长度。</returns>
	public FP magnitude => FP.Sqrt(x * x + y * y + z * z);

	/// <summary>
	/// 获取向量的归一化版本。
	/// </summary>
	/// <returns>返回归一化后的向量。</returns>
	public FPVector3 normalized
	{
		get
		{
			var result = new FPVector3(x, y, z);
			result.Normalize();
			return result;
		}
	}

	/// <summary>
	/// 返回向量的绝对值。
	/// </summary>
	/// <param name="other">要计算绝对值的向量。</param>
	/// <returns>返回绝对值向量。</returns>
	public static FPVector3 Abs(FPVector3 other)
	{
		return new FPVector3(FP.FastAbs(other.x), FP.FastAbs(other.y), FP.FastAbs(other.z));
	}

	/// <summary>
	/// 限制向量的长度。
	/// </summary>
	/// <param name="vector3">要限制的向量。</param>
	/// <param name="maxLength">最大长度。</param>
	/// <returns>返回限制后的向量。</returns>
	public static FPVector3 ClampMagnitude(FPVector3 vector3, FP maxLength)
	{
		if (maxLength <= FP.Zero) return zero;

		var length = vector3.magnitude;
		return length <= maxLength ? vector3 : vector3 * (maxLength / length);
	}

	/// <summary>
	/// 构造函数，初始化结构的新实例。
	/// </summary>
	/// <param name="x">向量的 X 分量。</param>
	/// <param name="y">向量的 Y 分量。</param>
	/// <param name="z">向量的 Z 分量。</param>
	public FPVector3(int x, int y, int z)
	{
		this.x = x;
		this.y = y;
		this.z = z;
	}

	/// <summary>
	/// 构造函数，初始化结构的新实例。
	/// </summary>
	/// <param name="x">向量的 X 分量。</param>
	/// <param name="y">向量的 Y 分量。</param>
	/// <param name="z">向量的 Z 分量。</param>
	public FPVector3(FP x, FP y, FP z)
	{
		this.x = x;
		this.y = y;
		this.z = z;
	}

	/// <summary>
	/// 将向量的每个分量与提供的向量的相应分量相乘。
	/// </summary>
	/// <param name="other">要与之相乘的向量。</param>
	public void Scale(FPVector3 other)
	{
		x *= other.x;
		y *= other.y;
		z *= other.z;
	}

	/// <summary>
	/// 设置向量的所有分量为特定值。
	/// </summary>
	/// <param name="x">向量的 X 分量。</param>
	/// <param name="y">向量的 Y 分量。</param>
	/// <param name="z">向量的 Z 分量。</param>
	public void Set(FP x, FP y, FP z)
	{
		this.x = x;
		this.y = y;
		this.z = z;
	}

	/// <summary>
	/// 构造函数，初始化结构的新实例。
	/// </summary>
	/// <param name="xyz">向量的所有分量都设置为 xyz。</param>
	public FPVector3(FP xyz)
	{
		x = xyz;
		y = xyz;
		z = xyz;
	}

	/// <summary>
	/// 沿起点和终点连线插值，允许越过端点。
	/// </summary>
	/// <param name="from">起点向量。</param>
	/// <param name="to">终点向量。</param>
	/// <param name="percent">从起点到终点的比例，不限制在零到一。</param>
	/// <returns>按比例移动得到的向量。</returns>
	public static FPVector3 Lerp(FPVector3 from, FPVector3 to, FP percent)
	{
		return from + (to - from) * percent;
	}

	/// <summary>
	/// 将向量转换为字符串。
	/// </summary>
	/// <returns>包含所有三个分量的字符串。</returns>
	public override string ToString()
	{
		return $"({x.AsFloat():f5}, {y.AsFloat():f5}, {z.AsFloat():f5})";
	}

	/// <summary>
	/// 测试一个对象是否等于此向量。
	/// </summary>
	/// <param name="obj">要测试的对象。</param>
	/// <returns>如果相等则返回 true，否则返回 false。</returns>
	public override bool Equals(object obj)
	{
		if (!(obj is FPVector3 fPVector))
		{
			return false;
		}
		if (x == fPVector.x && y == fPVector.y)
		{
			return z == fPVector.z;
		}
		return false;
	}

	/// <summary>
	/// 将向量的每个分量与提供的向量的相应分量相乘。
	/// </summary>
	/// <param name="vecA">第一个向量。</param>
	/// <param name="vecB">第二个向量。</param>
	/// <returns>返回乘积向量。</returns>
	public static FPVector3 Scale(FPVector3 vecA, FPVector3 vecB)
	{
		var result = default(FPVector3);
		result.x   = vecA.x * vecB.x;
		result.y   = vecA.y * vecB.y;
		result.z   = vecA.z * vecB.z;
		return result;
	}

	/// <summary>
	/// 反转向量的方向。
	/// </summary>
	/// <param name="value">要反转的向量。</param>
	/// <returns>返回反转后的向量。</returns>
	public static FPVector3 operator -(FPVector3 value)
	{
		value.x = -value.x;
		value.y = -value.y;
		value.z = -value.z;
		return value;
	}

	/// <summary>
	/// 测试两个向量是否相等。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>如果两个向量相等则返回 true，否则返回 false。</returns>
	public static bool operator ==(FPVector3 value1, FPVector3 value2)
	{
		if (value1.x == value2.x && value1.y == value2.y)
		{
			return value1.z == value2.z;
		}
		return false;
	}

	/// <summary>
	/// 测试两个向量是否不相等。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>如果两个向量不相等则返回 true，否则返回 false。</returns>
	public static bool operator !=(FPVector3 value1, FPVector3 value2)
	{
		if (value1.x == value2.x && value1.y == value2.y)
		{
			return value1.z != value2.z;
		}
		return true;
	}

	/// <summary>
	/// 获取两个向量的最小 x、y 和 z 值。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回最小值向量。</returns>
	public static FPVector3 Min(FPVector3 value1, FPVector3 value2)
	{
		Min(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 获取两个向量的最小 x、y 和 z 值。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <param name="result">返回最小值向量。</param>
	public static void Min(ref FPVector3 value1, ref FPVector3 value2, out FPVector3 result)
	{
		result.x = ((value1.x < value2.x) ? value1.x : value2.x);
		result.y = ((value1.y < value2.y) ? value1.y : value2.y);
		result.z = ((value1.z < value2.z) ? value1.z : value2.z);
	}

	/// <summary>
	/// 获取两个向量的最大 x、y 和 z 值。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回最大值向量。</returns>
	public static FPVector3 Max(FPVector3 value1, FPVector3 value2)
	{
		Max(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 计算两个三维向量之间的欧几里得距离。
	/// </summary>
	/// <param name="v1">第一个向量。</param>
	/// <param name="v2">第二个向量。</param>
	/// <returns>返回两个向量之间的距离。</returns>
	public static FP Distance(FPVector3 v1, FPVector3 v2)
	{
		return FP.Sqrt((v1.x - v2.x) * (v1.x - v2.x) + (v1.y - v2.y) * (v1.y - v2.y) + (v1.z - v2.z) * (v1.z - v2.z));
	}

	/// <summary>
	/// 获取两个向量的最大 x、y 和 z 值。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <param name="result">返回最大值向量。</param>
	public static void Max(ref FPVector3 value1, ref FPVector3 value2, out FPVector3 result)
	{
		result.x = ((value1.x > value2.x) ? value1.x : value2.x);
		result.y = ((value1.y > value2.y) ? value1.y : value2.y);
		result.z = ((value1.z > value2.z) ? value1.z : value2.z);
	}

	/// <summary>
	/// 设置向量的长度为零。
	/// </summary>
	public void MakeZero()
	{
		x = FP.Zero;
		y = FP.Zero;
		z = FP.Zero;
	}

	/// <summary>
	/// 检查向量的长度是否为零。
	/// </summary>
	/// <returns>如果向量为零则返回 true，否则返回 false。</returns>
	public bool IsZero()
	{
		return sqrMagnitude == FP.Zero;
	}

	/// <summary>
	/// 检查向量的长度是否接近零。
	/// </summary>
	/// <returns>如果向量接近零则返回 true，否则返回 false。</returns>
	public bool IsNearlyZero()
	{
		return sqrMagnitude < sr_zeroEpsilonSq;
	}

	/// <summary>
	/// 通过给定的矩阵变换向量。
	/// </summary>
	/// <param name="position">要变换的向量。</param>
	/// <param name="matrix">变换矩阵。</param>
	/// <returns>返回变换后的向量。</returns>
	public static FPVector3 Transform(FPVector3 position, FPMatrix matrix)
	{
		Transform(ref position, ref matrix, out var result);
		return result;
	}

	/// <summary>
	/// 通过给定的矩阵变换向量。
	/// </summary>
	/// <param name="position">要变换的向量。</param>
	/// <param name="matrix">变换矩阵。</param>
	/// <param name="result">返回变换后的向量。</param>
	public static void Transform(ref FPVector3 position, ref FPMatrix matrix, out FPVector3 result)
	{
		var fP   = position.x * matrix.M11 + position.y * matrix.M21 + position.z * matrix.M31;
		var fP2  = position.x * matrix.M12 + position.y * matrix.M22 + position.z * matrix.M32;
		var fP3  = position.x * matrix.M13 + position.y * matrix.M23 + position.z * matrix.M33;
		result.x = fP;
		result.y = fP2;
		result.z = fP3;
	}

	/// <summary>
	/// 通过给定矩阵的转置变换向量。
	/// </summary>
	/// <param name="position">要变换的向量。</param>
	/// <param name="matrix">变换矩阵。</param>
	/// <param name="result">返回变换后的向量。</param>
	public static void TransposedTransform(ref FPVector3 position, ref FPMatrix matrix, out FPVector3 result)
	{
		var fP   = position.x * matrix.M11 + position.y * matrix.M12 + position.z * matrix.M13;
		var fP2  = position.x * matrix.M21 + position.y * matrix.M22 + position.z * matrix.M23;
		var fP3  = position.x * matrix.M31 + position.y * matrix.M32 + position.z * matrix.M33;
		result.x = fP;
		result.y = fP2;
		result.z = fP3;
	}

	/// <summary>
	/// 计算两个向量的点积。
	/// </summary>
	/// <param name="vector1">第一个向量。</param>
	/// <param name="vector2">第二个向量。</param>
	/// <returns>返回两个向量的点积。</returns>
	public static FP Dot(FPVector3 vector1, FPVector3 vector2)
	{
		return Dot(ref vector1, ref vector2);
	}

	/// <summary>
	/// 计算两个向量的点积。
	/// </summary>
	/// <param name="vector1">第一个向量。</param>
	/// <param name="vector2">第二个向量。</param>
	/// <returns>返回两个向量的点积。</returns>
	public static FP Dot(ref FPVector3 vector1, ref FPVector3 vector2)
	{
		return vector1.x * vector2.x + vector1.y * vector2.y + vector1.z * vector2.z;
	}

	/// <summary>
	/// 将向量投影到另一个向量上。
	/// </summary>
	/// <param name="vector3">要投影的向量。</param>
	/// <param name="onNormal">投影的基准向量。</param>
	/// <returns>返回投影后的向量。</returns>
	public static FPVector3 Project(FPVector3 vector3, FPVector3 onNormal)
	{
		var fP = Dot(onNormal, onNormal);
		if (fP < FPMath.Epsilon)
		{
			return zero;
		}
		return onNormal * Dot(vector3, onNormal) / fP;
	}

	/// <summary>
	/// 将向量投影到由法线定义的平面上。
	/// </summary>
	/// <param name="vector3">要投影的向量。</param>
	/// <param name="planeNormal">平面的法线。</param>
	/// <returns>返回投影后的向量。</returns>
	public static FPVector3 ProjectOnPlane(FPVector3 vector3, FPVector3 planeNormal)
	{
		return vector3 - Project(vector3, planeNormal);
	}

	/// <summary>
	/// 返回两个向量之间的角度（以度为单位）。
	/// </summary>
	/// <param name="from">起始向量。</param>
	/// <param name="to">目标向量。</param>
	/// <returns>返回两个向量之间的角度。</returns>
	public static FP Angle(FPVector3 from, FPVector3 to)
	{
		return FPMath.Acos(FPMath.Clamp(Dot(from.normalized, to.normalized), -FP.One, FP.One)) * FPMath.Rad2Deg;
	}

	/// <summary>
	/// 按参考轴判断转向并求有向夹角。
	/// </summary>
	/// <param name="from">起始方向。</param>
	/// <param name="to">目标方向。</param>
	/// <param name="axis">决定角度正负的参考轴。</param>
	/// <returns>带符号的夹角，单位为度。</returns>
	public static FP SignedAngle(FPVector3 from, FPVector3 to, FPVector3 axis)
	{
		var vector  = from.normalized;
		var vector2 = to.normalized;
		var fP      = FPMath.Acos(FPMath.Clamp(Dot(vector, vector2), -FP.One, FP.One)) * FPMath.Rad2Deg;
		FP fP2      = FPMath.Sign(Dot(axis, Cross(vector, vector2)));
		return fP * fP2;
	}

	/// <summary>
	/// 丢弃第三个分量。
	/// </summary>
	/// <returns>由横坐标和纵坐标组成的二维向量。</returns>
	public FPVector2 ToFPVector2()
	{
		return new FPVector2(x, y);
	}

	/// <summary>
	/// 将空间点转换为齐次坐标。
	/// </summary>
	/// <returns>第四个分量为一的四维向量。</returns>
	public FPVector4 ToFPVector4()
	{
		return new FPVector4(x, y, z, FP.One);
	}
}

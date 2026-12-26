using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 使用定点分量表示的四维向量及其几何运算。
/// </summary>
[Serializable]
public partial struct FPVector4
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
	/// 向量的 W 分量。
	/// </summary>
	public FP w;

	/// <summary>
	/// 获取向量的平方长度。
	/// </summary>
	/// <returns>返回向量的平方长度。</returns>
	public FP sqrMagnitude => x * x + y * y + z * z + w * w;

	/// <summary>
	/// 获取向量的长度。
	/// </summary>
	/// <returns>返回向量的长度。</returns>
	public FP magnitude => FP.Sqrt(sqrMagnitude);

	/// <summary>
	/// 获取向量的归一化版本。
	/// </summary>
	/// <returns>返回归一化后的向量。</returns>
	public FPVector4 normalized
	{
		get
		{
			var result = new FPVector4(x, y, z, w);
			result.Normalize();
			return result;
		}
	}

	/// <summary>
	/// 返回向量的绝对值。
	/// </summary>
	/// <param name="other">要计算绝对值的向量。</param>
	/// <returns>返回绝对值向量。</returns>
	public static FPVector4 Abs(FPVector4 other)
	{
		return new FPVector4(FP.Abs(other.x), FP.Abs(other.y), FP.Abs(other.z), FP.Abs(other.w));
	}

	/// <summary>
	/// 限制向量的长度。
	/// </summary>
	/// <param name="vector">要限制的向量。</param>
	/// <param name="maxLength">最大长度。</param>
	/// <returns>返回限制后的向量。</returns>
	public static FPVector4 ClampMagnitude(FPVector4 vector, FP maxLength)
	{
		if (maxLength <= FP.Zero) return zero;

		var length = vector.magnitude;
		return length <= maxLength ? vector : vector * (maxLength / length);
	}

	/// <summary>
	/// 构造函数，初始化结构的新实例。
	/// </summary>
	/// <param name="x">向量的 X 分量。</param>
	/// <param name="y">向量的 Y 分量。</param>
	/// <param name="z">向量的 Z 分量。</param>
	/// <param name="w">向量的 W 分量。</param>
	public FPVector4(int x, int y, int z, int w)
	{
		this.x = x;
		this.y = y;
		this.z = z;
		this.w = w;
	}

	/// <summary>
	/// 构造函数，初始化结构的新实例。
	/// </summary>
	/// <param name="x">向量的 X 分量。</param>
	/// <param name="y">向量的 Y 分量。</param>
	/// <param name="z">向量的 Z 分量。</param>
	/// <param name="w">向量的 W 分量。</param>
	public FPVector4(FP x, FP y, FP z, FP w)
	{
		this.x = x;
		this.y = y;
		this.z = z;
		this.w = w;
	}

	/// <summary>
	/// 将向量的每个分量与提供的向量的相应分量相乘。
	/// </summary>
	/// <param name="other">要与之相乘的向量。</param>
	public void Scale(FPVector4 other)
	{
		x *= other.x;
		y *= other.y;
		z *= other.z;
		w *= other.w;
	}

	/// <summary>
	/// 设置向量的所有分量为特定值。
	/// </summary>
	/// <param name="x">向量的 X 分量。</param>
	/// <param name="y">向量的 Y 分量。</param>
	/// <param name="z">向量的 Z 分量。</param>
	/// <param name="w">向量的 W 分量。</param>
	public void Set(FP x, FP y, FP z, FP w)
	{
		this.x = x;
		this.y = y;
		this.z = z;
		this.w = w;
	}

	/// <summary>
	/// 构造函数，初始化结构的新实例。
	/// </summary>
	/// <param name="xyzw">向量的所有分量都设置为 xyzw。</param>
	public FPVector4(FP xyzw)
	{
		x = xyzw;
		y = xyzw;
		z = xyzw;
		w = xyzw;
	}

	/// <summary>
	/// 沿起点和终点连线插值，允许越过端点。
	/// </summary>
	/// <param name="from">起点向量。</param>
	/// <param name="to">终点向量。</param>
	/// <param name="percent">从起点到终点的比例，不限制在零到一。</param>
	/// <returns>按比例移动得到的向量。</returns>
	public static FPVector4 Lerp(FPVector4 from, FPVector4 to, FP percent)
	{
		return from + (to - from) * percent;
	}

	/// <summary>
	/// 将向量转换为字符串。
	/// </summary>
	/// <returns>包含所有四个分量的字符串。</returns>
	public override string ToString()
	{
		return $"({x.AsFloat():f5}, {y.AsFloat():f5}, {z.AsFloat():f5}, {w.AsFloat():f5})";
	}

	/// <summary>
	/// 测试一个对象是否等于此向量。
	/// </summary>
	/// <param name="obj">要测试的对象。</param>
	/// <returns>如果相等则返回 true，否则返回 false。</returns>
	public override bool Equals(object obj)
	{
		if (!(obj is FPVector4 fPVector))
		{
			return false;
		}
		if (x == fPVector.x && y == fPVector.y && z == fPVector.z)
		{
			return w == fPVector.w;
		}
		return false;
	}

	/// <summary>
	/// 将向量的每个分量与提供的向量的相应分量相乘。
	/// </summary>
	/// <param name="vecA">第一个向量。</param>
	/// <param name="vecB">第二个向量。</param>
	/// <returns>返回相乘后的向量。</returns>
	public static FPVector4 Scale(FPVector4 vecA, FPVector4 vecB)
	{
		var result = default(FPVector4);
		result.x   = vecA.x * vecB.x;
		result.y   = vecA.y * vecB.y;
		result.z   = vecA.z * vecB.z;
		result.w   = vecA.w * vecB.w;
		return result;
	}

	/// <summary>
	/// 反转向量的方向。
	/// </summary>
	/// <param name="value">要反转的向量。</param>
	/// <returns>返回反转后的向量。</returns>
	public static FPVector4 operator -(FPVector4 value)
	{
		value.x = -value.x;
		value.y = -value.y;
		value.z = -value.z;
		value.w = -value.w;
		return value;
	}

	/// <summary>
	/// 测试两个向量是否相等。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>如果两个向量相等则返回 true，否则返回 false。</returns>
	public static bool operator ==(FPVector4 value1, FPVector4 value2)
	{
		if (value1.x == value2.x && value1.y == value2.y && value1.z == value2.z)
		{
			return value1.w == value2.w;
		}
		return false;
	}

	/// <summary>
	/// 测试两个向量是否不相等。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>如果两个向量不相等则返回 true，否则返回 false。</returns>
	public static bool operator !=(FPVector4 value1, FPVector4 value2)
	{
		if (value1.x == value2.x && value1.y == value2.y && value1.z == value2.z)
		{
			return value1.w != value2.w;
		}
		return true;
	}

	/// <summary>
	/// 获取两个向量的最小 x、y、z 和 w 值。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回最小值向量。</returns>
	public static FPVector4 Min(FPVector4 value1, FPVector4 value2)
	{
		Min(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 获取两个向量的最小 x、y、z 和 w 值。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <param name="result">返回最小值向量。</param>
	public static void Min(ref FPVector4 value1, ref FPVector4 value2, out FPVector4 result)
	{
		result.x = ((value1.x < value2.x) ? value1.x : value2.x);
		result.y = ((value1.y < value2.y) ? value1.y : value2.y);
		result.z = ((value1.z < value2.z) ? value1.z : value2.z);
		result.w = ((value1.w < value2.w) ? value1.w : value2.w);
	}

	/// <summary>
	/// 获取两个向量的最大 x、y、z 和 w 值。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>返回最大值向量。</returns>
	public static FPVector4 Max(FPVector4 value1, FPVector4 value2)
	{
		Max(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 获取两个向量的最大 x、y、z 和 w 值。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <param name="result">返回最大值向量。</param>
	public static void Max(ref FPVector4 value1, ref FPVector4 value2, out FPVector4 result)
	{
		result.x = ((value1.x > value2.x) ? value1.x : value2.x);
		result.y = ((value1.y > value2.y) ? value1.y : value2.y);
		result.z = ((value1.z > value2.z) ? value1.z : value2.z);
		result.w = ((value1.w > value2.w) ? value1.w : value2.w);
	}

	/// <summary>
	/// 计算两个向量之间的距离。
	/// </summary>
	/// <param name="v1">第一个向量。</param>
	/// <param name="v2">第二个向量。</param>
	/// <returns>返回两个向量之间的距离。</returns>
	public static FP Distance(FPVector4 v1, FPVector4 v2)
	{
		return FP.Sqrt((v1.x - v2.x) * (v1.x - v2.x) + (v1.y - v2.y) * (v1.y - v2.y) + (v1.z - v2.z) * (v1.z - v2.z) + (v1.w - v2.w) * (v1.w - v2.w));
	}

	/// <summary>
	/// 将向量的长度设置为零。
	/// </summary>
	public void MakeZero()
	{
		x = FP.Zero;
		y = FP.Zero;
		z = FP.Zero;
		w = FP.Zero;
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
	/// <returns>变换后的向量。</returns>
	public static FPVector4 Transform(FPVector4 position, FPMatrix4x4 matrix)
	{
		Transform(ref position, ref matrix, out var result);
		return result;
	}

	/// <summary>
	/// 将三维点的齐次分量补为一后进行矩阵变换。
	/// </summary>
	/// <param name="position">待变换的三维点。</param>
	/// <param name="matrix">四阶变换矩阵。</param>
	/// <returns>变换后的四维齐次坐标。</returns>
	public static FPVector4 Transform(FPVector3 position, FPMatrix4x4 matrix)
	{
		Transform(ref position, ref matrix, out var result);
		return result;
	}

	/// <summary>
	/// 将三维点的齐次分量补为一后进行矩阵变换。
	/// </summary>
	/// <param name="vector3">待变换的三维点。</param>
	/// <param name="matrix">四阶变换矩阵。</param>
	/// <param name="result">变换后的四维齐次坐标。</param>
	public static void Transform(ref FPVector3 vector3, ref FPMatrix4x4 matrix, out FPVector4 result)
	{
		result.x = vector3.x * matrix.M11 + vector3.y * matrix.M12 + vector3.z * matrix.M13 + matrix.M14;
		result.y = vector3.x * matrix.M21 + vector3.y * matrix.M22 + vector3.z * matrix.M23 + matrix.M24;
		result.z = vector3.x * matrix.M31 + vector3.y * matrix.M32 + vector3.z * matrix.M33 + matrix.M34;
		result.w = vector3.x * matrix.M41 + vector3.y * matrix.M42 + vector3.z * matrix.M43 + matrix.M44;
	}

	/// <summary>
	/// 通过给定的矩阵变换四维向量。
	/// </summary>
	/// <param name="vector">要变换的四维向量。</param>
	/// <param name="matrix">变换矩阵。</param>
	/// <param name="result">变换后的四维向量。</param>
	public static void Transform(ref FPVector4 vector, ref FPMatrix4x4 matrix, out FPVector4 result)
	{
		result.x = vector.x * matrix.M11 + vector.y * matrix.M12 + vector.z * matrix.M13 + vector.w * matrix.M14;
		result.y = vector.x * matrix.M21 + vector.y * matrix.M22 + vector.z * matrix.M23 + vector.w * matrix.M24;
		result.z = vector.x * matrix.M31 + vector.y * matrix.M32 + vector.z * matrix.M33 + vector.w * matrix.M34;
		result.w = vector.x * matrix.M41 + vector.y * matrix.M42 + vector.z * matrix.M43 + vector.w * matrix.M44;
	}

	/// <summary>
	/// 计算两个向量的点积。
	/// </summary>
	/// <param name="vector1">第一个向量。</param>
	/// <param name="vector2">第二个向量。</param>
	/// <returns>返回两个向量的点积。</returns>
	public static FP Dot(FPVector4 vector1, FPVector4 vector2)
	{
		return Dot(ref vector1, ref vector2);
	}

	/// <summary>
	/// 计算两个向量的点积。
	/// </summary>
	/// <param name="vector1">第一个向量。</param>
	/// <param name="vector2">第二个向量。</param>
	/// <returns>返回两个向量的点积。</returns>
	public static FP Dot(ref FPVector4 vector1, ref FPVector4 vector2)
	{
		return vector1.x * vector2.x + vector1.y * vector2.y + vector1.z * vector2.z + vector1.w * vector2.w;
	}

	/// <summary>
	/// 取出前两个坐标。
	/// </summary>
	/// <returns>由横坐标和纵坐标组成的二维向量。</returns>
	public FPVector2 ToFPVector2()
	{
		return new FPVector2(x, y);
	}

	/// <summary>
	/// 丢弃第四个分量。
	/// </summary>
	/// <returns>保留前三个坐标的三维向量。</returns>
	public FPVector3 ToFPVector()
	{
		return new FPVector3(x, y, z);
	}
}

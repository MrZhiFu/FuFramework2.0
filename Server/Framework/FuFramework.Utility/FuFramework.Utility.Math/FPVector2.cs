using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 使用定点坐标的二维向量及其几何运算。
/// </summary>
[Serializable]
public partial struct FPVector2 : IEquatable<FPVector2>
{
	/// <summary>
	/// 向量的 X 坐标。
	/// </summary>
	public FP x;

	/// <summary>
	/// 向量的 Y 坐标。
	/// </summary>
	public FP y;

	/// <summary>
	/// 获取一个表示零向量 (0, 0) 的静态属性。
	/// </summary>
	public static FPVector2 zero => s_zeroVector;

	/// <summary>
	/// 两个分量均为一的向量。
	/// </summary>
	public static FPVector2 one => sr_oneVector;

	/// <summary>
	/// 获取一个表示右方向向量 (1, 0) 的静态属性。
	/// </summary>
	public static FPVector2 right => sr_rightVector;

	/// <summary>
	/// 获取一个表示左方向向量 (-1, 0) 的静态属性。
	/// </summary>
	public static FPVector2 left => sr_leftVector;

	/// <summary>
	/// 获取一个表示上方向向量 (0, 1) 的静态属性。
	/// </summary>
	public static FPVector2 up => sr_upVector;

	/// <summary>
	/// 获取一个表示下方向向量 (0, -1) 的静态属性。
	/// </summary>
	public static FPVector2 down => sr_downVector;

	/// <summary>
	/// 获取向量的长度（模）。
	/// </summary>
	public FP Magnitude
	{
		get
		{
			DistanceSquared(ref this, ref s_zeroVector, out var result);
			return FP.Sqrt(result);
		}
	}

	/// <summary>
	/// 获取归一化后的向量。
	/// </summary>
	public FPVector2 Normalized
	{
		get
		{
			Normalize(ref this, out var result);
			return result;
		}
	}

	/// <summary>
	/// 按给定坐标创建二维向量。
	/// </summary>
	/// <param name="x">横坐标。</param>
	/// <param name="y">纵坐标。</param>
	public FPVector2(FP x, FP y)
	{
		this.x = x;
		this.y = y;
	}

	/// <summary>
	/// 使用同一数值填充两个坐标。
	/// </summary>
	/// <param name="value">横坐标与纵坐标的公共值。</param>
	public FPVector2(FP value)
	{
		x = value;
		y = value;
	}

	/// <summary>
	/// 设置向量的 X 和 Y 坐标。
	/// </summary>
	/// <param name="x">向量的 X 坐标。</param>
	/// <param name="y">向量的 Y 坐标。</param>
	public void Set(FP x, FP y)
	{
		this.x = x;
		this.y = y;
	}

	/// <summary>
	/// 计算向量在给定法线上的反射向量。
	/// </summary>
	/// <param name="vector">原始向量。</param>
	/// <param name="normal">法线向量。</param>
	/// <param name="result">反射向量。</param>
	public static void Reflect(ref FPVector2 vector, ref FPVector2 normal, out FPVector2 result)
	{
		var fP   = Dot(vector, normal);
		result.x = vector.x - 2 * FP.One * fP * normal.x;
		result.y = vector.y - 2 * FP.One * fP * normal.y;
	}

	/// <summary>
	/// 计算向量在给定法线上的反射向量。
	/// </summary>
	/// <param name="vector">原始向量。</param>
	/// <param name="normal">法线向量。</param>
	/// <returns>反射向量。</returns>
	public static FPVector2 Reflect(FPVector2 vector, FPVector2 normal)
	{
		Reflect(ref vector, ref normal, out var result);
		return result;
	}

	/// <summary>
	/// 将向量限制在指定的最小值和最大值之间。
	/// </summary>
	/// <param name="value1">要限制的向量。</param>
	/// <param name="min">最小值。</param>
	/// <param name="max">最大值。</param>
	/// <returns>限制后的向量。</returns>
	public static FPVector2 Clamp(FPVector2 value1, FPVector2 min, FPVector2 max)
	{
		return new FPVector2(FPMath.Clamp(value1.x, min.x, max.x), FPMath.Clamp(value1.y, min.y, max.y));
	}

	/// <summary>
	/// 将向量限制在指定的最小值和最大值之间。
	/// </summary>
	/// <param name="value1">要限制的向量。</param>
	/// <param name="min">最小值。</param>
	/// <param name="max">最大值。</param>
	/// <param name="result">限制后的向量。</param>
	public static void Clamp(ref FPVector2 value1, ref FPVector2 min, ref FPVector2 max, out FPVector2 result)
	{
		result = new FPVector2(FPMath.Clamp(value1.x, min.x, max.x), FPMath.Clamp(value1.y, min.y, max.y));
	}

	/// <summary>
	/// 计算两个向量之间的距离。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>两个向量之间的距离。</returns>
	public static FP Distance(FPVector2 value1, FPVector2 value2)
	{
		DistanceSquared(ref value1, ref value2, out var result);
		return FP.Sqrt(result);
	}

	/// <summary>
	/// 计算两个向量之间的距离。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <param name="result">两个向量之间的距离。</param>
	public static void Distance(ref FPVector2 value1, ref FPVector2 value2, out FP result)
	{
		DistanceSquared(ref value1, ref value2, out result);
		result = FP.Sqrt(result);
	}

	/// <summary>
	/// 计算两个向量之间的平方距离。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>两个向量之间的平方距离。</returns>
	public static FP DistanceSquared(FPVector2 value1, FPVector2 value2)
	{
		DistanceSquared(ref value1, ref value2, out var result);
		return result;
	}

	/// <summary>
	/// 计算两个向量之间的平方距离。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <param name="result">两个向量之间的平方距离。</param>
	public static void DistanceSquared(ref FPVector2 value1, ref FPVector2 value2, out FP result)
	{
		result = (value1.x - value2.x) * (value1.x - value2.x) + (value1.y - value2.y) * (value1.y - value2.y);
	}

	/// <summary>
	/// 计算两个向量的点积。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>两个向量的点积。</returns>
	public static FP Dot(FPVector2 value1, FPVector2 value2)
	{
		return value1.x * value2.x + value1.y * value2.y;
	}

	/// <summary>
	/// 计算两个向量的点积。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <param name="result">两个向量的点积。</param>
	public static void Dot(ref FPVector2 value1, ref FPVector2 value2, out FP result)
	{
		result = value1.x * value2.x + value1.y * value2.y;
	}

	/// <summary>
	/// 检查对象是否等于当前 FPVector2 实例。
	/// </summary>
	/// <param name="obj">要比较的对象。</param>
	/// <returns>如果对象等于当前实例，则返回 true；否则返回 false。</returns>
	public override bool Equals(object obj)
	{
		if (!(obj is FPVector2))
		{
			return false;
		}
		return this == (FPVector2)obj;
	}

	/// <summary>
	/// 检查另一个 FPVector2 是否等于当前实例。
	/// </summary>
	/// <param name="other">要比较的 FPVector2。</param>
	/// <returns>如果另一个 FPVector2 等于当前实例，则返回 true；否则返回 false。</returns>
	public bool Equals(FPVector2 other)
	{
		return this == other;
	}

	/// <summary>
	/// 获取当前 FPVector2 实例的哈希代码。
	/// </summary>
	/// <returns>当前 FPVector2 实例的哈希代码。</returns>
	public override int GetHashCode()
	{
		return (int)(long)(x + y);
	}

	/// <summary>
	/// 将向量的长度限制在指定的最大值内。
	/// </summary>
	/// <param name="vector">要限制的向量。</param>
	/// <param name="maxLength">最大长度。</param>
	/// <returns>限制后的向量。</returns>
	public static FPVector2 ClampMagnitude(FPVector2 vector, FP maxLength)
	{
		if (maxLength <= FP.Zero) return zero;

		var length = vector.Magnitude;
		return length <= maxLength ? vector : vector * (maxLength / length);
	}

	/// <summary>
	/// 获取向量的平方长度。
	/// </summary>
	/// <returns>向量的平方长度。</returns>
	public FP LengthSquared()
	{
		DistanceSquared(ref this, ref s_zeroVector, out var result);
		return result;
	}

	/// <summary>
	/// 分别取两个向量中较大的横坐标和纵坐标。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>由各分量最大值组成的向量。</returns>
	public static FPVector2 Max(FPVector2 value1, FPVector2 value2)
	{
		return new FPVector2(FPMath.Max(value1.x, value2.x), FPMath.Max(value1.y, value2.y));
	}

	/// <summary>
	/// 分别取两个向量中较大的横坐标和纵坐标。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <param name="result">由各分量最大值组成的向量。</param>
	public static void Max(ref FPVector2 value1, ref FPVector2 value2, out FPVector2 result)
	{
		result.x = FPMath.Max(value1.x, value2.x);
		result.y = FPMath.Max(value1.y, value2.y);
	}

	/// <summary>
	/// 分别取两个向量中较小的横坐标和纵坐标。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <returns>由各分量最小值组成的向量。</returns>
	public static FPVector2 Min(FPVector2 value1, FPVector2 value2)
	{
		return new FPVector2(FPMath.Min(value1.x, value2.x), FPMath.Min(value1.y, value2.y));
	}

	/// <summary>
	/// 分别取两个向量中较小的横坐标和纵坐标。
	/// </summary>
	/// <param name="value1">第一个向量。</param>
	/// <param name="value2">第二个向量。</param>
	/// <param name="result">由各分量最小值组成的向量。</param>
	public static void Min(ref FPVector2 value1, ref FPVector2 value2, out FPVector2 result)
	{
		result.x = FPMath.Min(value1.x, value2.x);
		result.y = FPMath.Min(value1.y, value2.y);
	}

	/// <summary>
	/// 归一化当前向量。
	/// </summary>
	public void Normalize()
	{
		Normalize(ref this, out this);
	}

	/// <summary>
	/// 归一化指定的向量。
	/// </summary>
	/// <param name="value">输入向量。</param>
	/// <returns>归一化后的向量。</returns>
	public static FPVector2 Normalize(FPVector2 value)
	{
		Normalize(ref value, out value);
		return value;
	}

	/// <summary>
	/// 归一化指定的向量，并将结果存储在输出参数中。
	/// </summary>
	/// <param name="value">输入向量。</param>
	/// <param name="result">归一化后的向量。</param>
	public static void Normalize(ref FPVector2 value, out FPVector2 result)
	{
		DistanceSquared(ref value, ref s_zeroVector, out var result2);
		result2  = FP.One / FP.Sqrt(result2);
		result.x = value.x * result2;
		result.y = value.y * result2;
	}

	/// <summary>
	/// 计算两个向量之间的夹角（以度为单位）。
	/// </summary>
	/// <param name="a">第一个向量。</param>
	/// <param name="b">第二个向量。</param>
	/// <returns>两个向量之间的夹角（以度为单位）。</returns>
	public static FP Angle(FPVector2 a, FPVector2 b)
	{
		return FP.Acos(a.Normalized * b.Normalized) * FP.Rad2Deg;
	}

	/// <summary>
	/// 以原点为中心旋转向量。
	/// </summary>
	/// <param name="a">待旋转的向量。</param>
	/// <param name="deg">旋转度数，正值表示顺时针。</param>
	/// <returns>旋转后的二维向量。</returns>
	public static FPVector2 Rotate(FPVector2 a, FP deg)
	{
		var value = FPMath.Deg2Rad * deg;
		var fP    = FPMath.Cos(value);
		var fP2   = FPMath.Sin(value);
		return new FPVector2(a.x * fP + a.y * fP2, a.y * fP - a.x * fP2);
	}

	/// <summary>
	/// 将二维向量转换为三维向量，Z 坐标默认为 0。
	/// </summary>
	/// <returns>转换后的三维向量。</returns>
	public FPVector3 ToFPVector3()
	{
		return new FPVector3(x, y, 0);
	}

	/// <summary>
	/// 返回向量的字符串表示形式。
	/// </summary>
	/// <returns>向量的字符串表示形式。</returns>
	public override string ToString()
	{
		return $"({x.AsFloat():f5}, {y.AsFloat():f5})";
	}
}

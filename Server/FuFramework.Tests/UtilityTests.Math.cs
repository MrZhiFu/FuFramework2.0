using FuFramework.Utility;
using FuFramework.Utility.Math;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 采用手算结果复验定点数、几何变换和固定种子序列。
/// </summary>
public static partial class UtilityTests
{
	/// <summary>
	/// 前导零位数覆盖所有位均为零的输入，取整覆盖正负半单位。
	/// </summary>
	private static void CheckRounding()
	{
		Check(FPMath.Ceiling((FP)1.5m) == 2 && FPMath.Ceiling((FP)(-1.5m)) == -1, "U16 正负小数向上取整");
		Check(FP.CountLeadingZeroes(0) == 64 && FP.CountLeadingZeroes(1UL << 63) == 0 && FP.CountLeadingZeroes(1) == 63, "U16 前导零计数");
	}

	/// <summary>
	/// 任意单分量差异都应判为不等，同向插值保持单位长度。
	/// </summary>
	private static void CheckQuaternion()
	{
		var unit = FPQuaternion.identity;
		var others = new[]
		{
			new FPQuaternion(1, 0, 0, 1),
			new FPQuaternion(0, 1, 0, 1),
			new FPQuaternion(0, 0, 1, 1),
			new FPQuaternion(0, 0, 0, -1)
		};
		foreach (var other in others)
		{
			Check(unit != other && !(unit == other), "U17 单分量差异");
		}

		var half = (FP)0.5m;
		Check(FPQuaternion.Slerp(unit, unit, half) == unit, "U17 同向插值");
		Check(FPQuaternion.Slerp(unit, others[3], half) == unit, "U17 相反符号的相同旋转");
		var middle = FPQuaternion.Slerp(unit, new FPQuaternion(0, 0, 1, 0), half);
		Check(FP.Abs(FPQuaternion.Dot(middle, middle) - FP.One) < FP.EN3, "U17 插值后长度");
	}

	/// <summary>
	/// 二维至四维都只缩短超限向量，非截断插值允许越过两端。
	/// </summary>
	private static void CheckVectors()
	{
		var v2 = new FPVector2(1, 0);
		var v3 = new FPVector3(0, 1, 0);
		var v4 = new FPVector4(0, 0, 0, 1);
		Check(FPVector2.ClampMagnitude(v2, 2) == v2 && FPVector2.ClampMagnitude(v2 * 4, 2) == v2 * 2, "U18 二维限幅");
		Check(FPVector3.ClampMagnitude(v3, 2) == v3 && FPVector3.ClampMagnitude(v3 * 4, 2) == v3 * 2, "U18 三维限幅");
		Check(FPVector4.ClampMagnitude(v4, 2) == v4 && FPVector4.ClampMagnitude(v4 * 4, 2) == v4 * 2, "U18 四维限幅");
		var start = FPVector2.zero;
		Check(FPVector2.LerpUnclamped(start, v2, 2) == v2 * 2 && FPVector2.Lerp(start, v2, 2) == v2, "U18 越过终点");
		FPVector2.LerpUnclamped(ref start, ref v2, -1, out var result);
		Check(result == v2 * -1, "U18 越过起点");
	}

	/// <summary>
	/// 以非原点为中心缩放时，中心不动，偏移按各轴比例变化。
	/// </summary>
	private static void CheckScale()
	{
		var center = new FPVector3(1, 2, -3);
		var matrix = FPMatrix4x4.Scale(2, 3, 4, center);
		Check(FPVector4.Transform(center, matrix) == new FPVector4(1, 2, -3, 1), "U19 缩放改变中心或齐次坐标");
		var point = new FPVector4(2, 3, -2, 1);
		Check(FPVector4.Transform(point, matrix) == new FPVector4(3, 5, 1, 1), "U19 缩放后的偏移错误");
	}

	/// <summary>
	/// 验证四种符号组合、半单位远离零、整除和大数中间值。
	/// </summary>
	private static void CheckDivision()
	{
		foreach (var numerator in new[] { 1, -1 })
		{
			foreach (var denominator in new[] { 1, -1 })
			{
				var expected = numerator * denominator;
				Check(((LNumber)numerator / denominator).Raw == expected * 16384L, "U20 整除偏差");
				Check((LNumber.Create_Row(numerator) / (denominator * 2)).Raw == expected, "U20 半单位舍入");
				Check((LNumber.Create_Row(numerator) / (denominator * 3)).Raw == 0, "U20 小于半单位");
			}
		}

		Check((LNumber.Create_Row(long.MinValue) / 1).Raw == long.MinValue, "U20 负数中间值溢出");
		Check((LNumber.Create_Row(long.MaxValue) / -1).Raw == -long.MaxValue, "U20 正数中间值溢出");
	}

	/// <summary>
	/// 首次访问静态入口时应已初始化，显式种子生成相同序列。
	/// </summary>
	private static void CheckRandom()
	{
		var first = FPRandom.value;
		Check(first >= FP.Zero && first <= FP.One, "U21 默认随机数越界");
		var left  = FPRandom.New(17);
		var right = FPRandom.New(17);
		for (var i = 0; i < 16; i++)
		{
			Check(left.Next() == right.Next(), "U21 同种子序列不同");
		}
	}

	/// <summary>
	/// 验证零权重回退、负权重拒绝和唯一有效候选项。
	/// </summary>
	private static void CheckRandomWeights()
	{
		var rows = new[] { new[] { 10, 0 }, new[] { 20, 0 } };
		Check(RandomHelper.Idx(new[] { 0, 0 }) == 0 && RandomHelper.Idx(rows) == 0, "U23 零权重下标");
		Check(RandomHelper.Ids(rows, 1)[0] == 10 && RandomHelper.Ids(rows, 1, false)[0] == 10, "U23 零权重首项");
		NUnit.Framework.Assert.Throws<System.ArgumentOutOfRangeException>(() => RandomHelper.Idx(new[] { -1 }));
		rows[1][1] = 1;
		Check(RandomHelper.Idx(rows) == 1 && RandomHelper.Ids(rows, 1)[0] == 20, "U23 唯一正权重");
		Check(RandomHelper.RandomSelect(3, 3).SetEquals(new[] { 0, 1, 2 }), "U23 全量不重复抽样");
	}
}

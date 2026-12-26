// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 二维向量的线性插值和曲线插值。
/// </summary>
public partial struct FPVector2
{
	/// <summary>
	/// 计算三个点的重心插值。
	/// </summary>
	/// <param name="value1">第一个点。</param>
	/// <param name="value2">第二个点。</param>
	/// <param name="value3">第三个点。</param>
	/// <param name="amount1">权重1。</param>
	/// <param name="amount2">权重2。</param>
	/// <returns>重心插值结果。</returns>
	public static FPVector2 Barycentric(FPVector2 value1, FPVector2 value2, FPVector2 value3, FP amount1, FP amount2)
	{
		return new FPVector2(FPMath.Barycentric(value1.x, value2.x, value3.x, amount1, amount2), FPMath.Barycentric(value1.y, value2.y, value3.y, amount1, amount2));
	}

	/// <summary>
	/// 计算三个点的重心插值。
	/// </summary>
	/// <param name="value1">第一个点。</param>
	/// <param name="value2">第二个点。</param>
	/// <param name="value3">第三个点。</param>
	/// <param name="amount1">权重1。</param>
	/// <param name="amount2">权重2。</param>
	/// <param name="result">重心插值结果。</param>
	public static void Barycentric(ref FPVector2 value1, ref FPVector2 value2, ref FPVector2 value3, FP amount1, FP amount2, out FPVector2 result)
	{
		result = new FPVector2(FPMath.Barycentric(value1.x, value2.x, value3.x, amount1, amount2), FPMath.Barycentric(value1.y, value2.y, value3.y, amount1, amount2));
	}

	/// <summary>
	/// 计算四个点的 Catmull-Rom 插值。
	/// </summary>
	/// <param name="value1">第一个点。</param>
	/// <param name="value2">第二个点。</param>
	/// <param name="value3">第三个点。</param>
	/// <param name="value4">第四个点。</param>
	/// <param name="amount">插值参数。</param>
	/// <returns>Catmull-Rom 插值结果。</returns>
	public static FPVector2 CatmullRom(FPVector2 value1, FPVector2 value2, FPVector2 value3, FPVector2 value4, FP amount)
	{
		return new FPVector2(FPMath.CatmullRom(value1.x, value2.x, value3.x, value4.x, amount), FPMath.CatmullRom(value1.y, value2.y, value3.y, value4.y, amount));
	}

	/// <summary>
	/// 计算四个点的 Catmull-Rom 插值。
	/// </summary>
	/// <param name="value1">第一个点。</param>
	/// <param name="value2">第二个点。</param>
	/// <param name="value3">第三个点。</param>
	/// <param name="value4">第四个点。</param>
	/// <param name="amount">插值参数。</param>
	/// <param name="result">Catmull-Rom 插值结果。</param>
	public static void CatmullRom(ref FPVector2 value1, ref FPVector2 value2, ref FPVector2 value3, ref FPVector2 value4, FP amount, out FPVector2 result)
	{
		result = new FPVector2(FPMath.CatmullRom(value1.x, value2.x, value3.x, value4.x, amount), FPMath.CatmullRom(value1.y, value2.y, value3.y, value4.y, amount));
	}

	/// <summary>
	/// 根据端点和切向量计算埃尔米特插值。
	/// </summary>
	/// <param name="value1">起点。</param>
	/// <param name="tangent1">起点切向量。</param>
	/// <param name="value2">终点。</param>
	/// <param name="tangent2">终点切向量。</param>
	/// <param name="amount">沿曲线前进的比例。</param>
	/// <returns>曲线上对应位置的向量。</returns>
	public static FPVector2 Hermite(FPVector2 value1, FPVector2 tangent1, FPVector2 value2, FPVector2 tangent2, FP amount)
	{
		Hermite(ref value1, ref tangent1, ref value2, ref tangent2, amount, out var result);
		return result;
	}

	/// <summary>
	/// 根据端点和切向量计算埃尔米特插值。
	/// </summary>
	/// <param name="value1">起点。</param>
	/// <param name="tangent1">起点切向量。</param>
	/// <param name="value2">终点。</param>
	/// <param name="tangent2">终点切向量。</param>
	/// <param name="amount">沿曲线前进的比例。</param>
	/// <param name="result">曲线上对应位置的向量。</param>
	public static void Hermite(ref FPVector2 value1, ref FPVector2 tangent1, ref FPVector2 value2, ref FPVector2 tangent2, FP amount, out FPVector2 result)
	{
		result.x = FPMath.Hermite(value1.x, tangent1.x, value2.x, tangent2.x, amount);
		result.y = FPMath.Hermite(value1.y, tangent1.y, value2.y, tangent2.y, amount);
	}

	/// <summary>
	/// 在两个向量之间进行线性插值，插值参数在 0 到 1 之间。
	/// </summary>
	/// <param name="value1">起始向量。</param>
	/// <param name="value2">结束向量。</param>
	/// <param name="amount">插值参数。</param>
	/// <returns>插值结果。</returns>
	public static FPVector2 Lerp(FPVector2 value1, FPVector2 value2, FP amount)
	{
		amount = FPMath.Clamp(amount, 0, 1);
		return new FPVector2(FPMath.Lerp(value1.x, value2.x, amount), FPMath.Lerp(value1.y, value2.y, amount));
	}

	/// <summary>
	/// 在两个向量之间进行线性插值，插值参数不受限制。
	/// </summary>
	/// <param name="value1">起始向量。</param>
	/// <param name="value2">结束向量。</param>
	/// <param name="amount">插值参数。</param>
	/// <returns>插值结果。</returns>
	public static FPVector2 LerpUnclamped(FPVector2 value1, FPVector2 value2, FP amount)
	{
		return value1 + (value2 - value1) * amount;
	}

	/// <summary>
	/// 在两个向量之间进行线性插值，插值参数不受限制。
	/// </summary>
	/// <param name="value1">起始向量。</param>
	/// <param name="value2">结束向量。</param>
	/// <param name="amount">插值参数。</param>
	/// <param name="result">插值结果。</param>
	public static void LerpUnclamped(ref FPVector2 value1, ref FPVector2 value2, FP amount, out FPVector2 result)
	{
		result = LerpUnclamped(value1, value2, amount);
	}

	/// <summary>
	/// 计算两个向量之间的平滑插值。
	/// </summary>
	/// <param name="value1">起始向量。</param>
	/// <param name="value2">结束向量。</param>
	/// <param name="amount">插值因子，范围在 [0, 1] 之间。</param>
	/// <returns>平滑插值后的向量。</returns>
	public static FPVector2 SmoothStep(FPVector2 value1, FPVector2 value2, FP amount)
	{
		return new FPVector2(FPMath.SmoothStep(value1.x, value2.x, amount), FPMath.SmoothStep(value1.y, value2.y, amount));
	}

	/// <summary>
	/// 计算两个向量之间的平滑插值，并将结果存储在输出参数中。
	/// </summary>
	/// <param name="value1">起始向量。</param>
	/// <param name="value2">结束向量。</param>
	/// <param name="amount">插值因子，范围在 [0, 1] 之间。</param>
	/// <param name="result">平滑插值后的向量。</param>
	public static void SmoothStep(ref FPVector2 value1, ref FPVector2 value2, FP amount, out FPVector2 result)
	{
		result = new FPVector2(FPMath.SmoothStep(value1.x, value2.x, amount), FPMath.SmoothStep(value1.y, value2.y, amount));
	}
}

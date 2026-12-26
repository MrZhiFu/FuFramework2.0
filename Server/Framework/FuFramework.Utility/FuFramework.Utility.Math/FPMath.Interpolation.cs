// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 定点数的插值、角度移动和平滑阻尼。
/// </summary>
public sealed partial class FPMath
{
	/// <summary>
	/// 返回三个值的重心插值。
	/// </summary>
	/// <param name="value1">第一个值。</param>
	/// <param name="value2">第二个值。</param>
	/// <param name="value3">第三个值。</param>
	/// <param name="amount1">第一个权重。</param>
	/// <param name="amount2">第二个权重。</param>
	/// <returns>返回重心插值的结果。</returns>
	public static FP Barycentric(FP value1, FP value2, FP value3, FP amount1, FP amount2)
	{
		return value1 + (value2 - value1) * amount1 + (value3 - value1) * amount2;
	}

	/// <summary>
	/// 返回四个值的 CatmullRom 插值。
	/// </summary>
	/// <param name="value1">第一个值。</param>
	/// <param name="value2">第二个值。</param>
	/// <param name="value3">第三个值。</param>
	/// <param name="value4">第四个值。</param>
	/// <param name="amount">插值量。</param>
	/// <returns>返回 CatmullRom 插值的结果。</returns>
	public static FP CatmullRom(FP value1, FP value2, FP value3, FP value4, FP amount)
	{
		var fP  = amount * amount;
		var fP2 = fP * amount;
		return FP.Half * (2 * FP.One * value2 + (value3 - value1) * amount + (2 * FP.One * value1 - 5 * FP.One * value2 + 4 * FP.One * value3 - value4) * fP + (2 * FP.One * value2 - value1 - 3 * FP.One * value3 + value4) * fP2);
	}

	/// <summary>
	/// 返回两个值的 Hermite 插值。
	/// </summary>
	/// <param name="value1">第一个值。</param>
	/// <param name="tangent1">第一个切线。</param>
	/// <param name="value2">第二个值。</param>
	/// <param name="tangent2">第二个切线。</param>
	/// <param name="amount">插值量。</param>
	/// <returns>返回 Hermite 插值的结果。</returns>
	public static FP Hermite(FP value1, FP tangent1, FP value2, FP tangent2, FP amount)
	{
		var fP  = amount * amount * amount;
		var fP2 = amount * amount;
		if (amount == FP.Zero)
		{
			return value1;
		}
		if (amount == FP.One)
		{
			return value2;
		}
		return (2 * value1 - 2 * value2 + tangent2 + tangent1) * fP + (3 * value2 - 3 * value1 - 2 * tangent1 - tangent2) * fP2 + tangent1 * amount + value1;
	}

	/// <summary>
	/// 将比例限制在零到一后线性插值。
	/// </summary>
	/// <param name="value1">起始值。</param>
	/// <param name="value2">终止值。</param>
	/// <param name="amount">从起点到终点的比例。</param>
	/// <returns>区间内的插值结果。</returns>
	public static FP Lerp(FP value1, FP value2, FP amount)
	{
		return value1 + (value2 - value1) * Clamp01(amount);
	}

	/// <summary>
	/// 计算给定数值在有向区间中的位置。
	/// </summary>
	/// <param name="value1">区间起点。</param>
	/// <param name="value2">区间终点。</param>
	/// <param name="amount">区间中待定位的数值。</param>
	/// <returns>限制在零到一的比例，端点相同时为零。</returns>
	public static FP InverseLerp(FP value1, FP value2, FP amount)
	{
		if (value1 != value2)
		{
			return Clamp01((amount - value1) / (value2 - value1));
		}
		return FP.Zero;
	}

	/// <summary>
	/// 返回两个值的平滑 Hermite 插值。
	/// </summary>
	/// <param name="value1">第一个值。</param>
	/// <param name="value2">第二个值。</param>
	/// <param name="amount">插值量。</param>
	/// <returns>返回平滑 Hermite 插值的结果。</returns>
	public static FP SmoothStep(FP value1, FP value2, FP amount)
	{
		var amount2 = Clamp(amount, FP.Zero, FP.One);
		return Hermite(value1, FP.Zero, value2, FP.Zero, amount2);
	}

	/// <summary>
	/// 按指定步长向目标靠近。
	/// </summary>
	/// <param name="current">当前值。</param>
	/// <param name="target">目标值。</param>
	/// <param name="maxDelta">本次最大步长。</param>
	/// <returns>步长足够时返回目标值，否则返回移动一步后的值。</returns>
	public static FP MoveTowards(FP current, FP target, FP maxDelta)
	{
		if (Abs(target - current) <= maxDelta)
		{
			return target;
		}
		return current + Sign(target - current) * maxDelta;
	}

	/// <summary>
	/// 从输入中扣除完整周期。
	/// </summary>
	/// <param name="t">待折算的数值。</param>
	/// <param name="length">大于零的周期长度。</param>
	/// <returns>从本周期起点算起的偏移量。</returns>
	public static FP Repeat(FP t, FP length)
	{
		return t - Floor(t / length) * length;
	}

	/// <summary>
	/// 求转到目标方向的最短有向角。
	/// </summary>
	/// <param name="current">当前角度，单位为度。</param>
	/// <param name="target">目标角度，单位为度。</param>
	/// <returns>带符号的角度差，正好半圈时取正 180 度。</returns>
	public static FP DeltaAngle(FP current, FP target)
	{
		var fP = Repeat(target - current, 360 * FP.One);
		if (fP > 180 * FP.One)
		{
			fP -= 360 * FP.One;
		}
		return fP;
	}

	/// <summary>
	/// 沿较短的方向向目标角度旋转。
	/// </summary>
	/// <param name="current">起始角度，单位为度。</param>
	/// <param name="target">目标角度，单位为度。</param>
	/// <param name="maxDelta">单次允许旋转的最大度数。</param>
	/// <returns>移动一步后的角度，允许越过整圈。</returns>
	public static FP MoveTowardsAngle(FP current, FP target, FP maxDelta)
	{
		target = current + DeltaAngle(current, target);
		return MoveTowards(current, target, maxDelta);
	}

	/// <summary>
	/// 以百分之一秒为步长计算带速度限制的平滑移动。
	/// </summary>
	/// <param name="current">当前位置。</param>
	/// <param name="target">目标位置。</param>
	/// <param name="currentVelocity">传入当前速度并写回下一步速度。</param>
	/// <param name="smoothTime">逼近目标所需的平滑时间。</param>
	/// <param name="maxSpeed">移动速度上限。</param>
	/// <returns>本步结束时的位置。</returns>
	public static FP SmoothDamp(FP current, FP target, ref FP currentVelocity, FP smoothTime, FP maxSpeed)
	{
		var eN = FP.EN2;
		return SmoothDamp(current, target, ref currentVelocity, smoothTime, maxSpeed, eN);
	}

	/// <summary>
	/// 以百分之一秒为步长计算平滑移动。
	/// </summary>
	/// <param name="current">当前位置。</param>
	/// <param name="target">目标位置。</param>
	/// <param name="currentVelocity">传入当前速度并写回下一步速度。</param>
	/// <param name="smoothTime">逼近目标所需的平滑时间。</param>
	/// <returns>本步结束时的位置。</returns>
	public static FP SmoothDamp(FP current, FP target, ref FP currentVelocity, FP smoothTime)
	{
		var eN       = FP.EN2;
		var maxSpeed = -FP.MaxValue;
		return SmoothDamp(current, target, ref currentVelocity, smoothTime, maxSpeed, eN);
	}

	/// <summary>
	/// 按给定时间步长计算平滑移动并防止越过目标。
	/// </summary>
	/// <param name="current">当前位置。</param>
	/// <param name="target">目标位置。</param>
	/// <param name="currentVelocity">传入当前速度并写回下一步速度。</param>
	/// <param name="smoothTime">逼近目标所需的平滑时间。</param>
	/// <param name="maxSpeed">移动速度上限。</param>
	/// <param name="deltaTime">本步经过的时间。</param>
	/// <returns>本步结束时的位置。</returns>
	public static FP SmoothDamp(FP current, FP target, ref FP currentVelocity, FP smoothTime, FP maxSpeed, FP deltaTime)
	{
		smoothTime      = Max(FP.EN4, smoothTime);
		var fP          = 2 * FP.One / smoothTime;
		var fP2         = fP * deltaTime;
		var fP3         = FP.One / (FP.One + fP2 + 48 * FP.EN2 * fP2 * fP2 + 235 * FP.EN3 * fP2 * fP2 * fP2);
		var value       = current - target;
		var fP4         = target;
		var fP5         = maxSpeed * smoothTime;
		value           = Clamp(value, -fP5, fP5);
		target          = current - value;
		var fP6         = (currentVelocity + fP * value) * deltaTime;
		currentVelocity = (currentVelocity - fP * fP6) * fP3;
		var fP7         = target + (value + fP6) * fP3;
		if (fP4 - current > FP.Zero == fP7 > fP4)
		{
			fP7             = fP4;
			currentVelocity = (fP7 - fP4) / deltaTime;
		}
		return fP7;
	}
}

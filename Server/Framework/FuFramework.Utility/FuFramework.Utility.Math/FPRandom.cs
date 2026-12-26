using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 用相同的种子生成可重复的整数和定点数序列。
/// </summary>
public sealed partial class FPRandom
{
	/// <summary>
	/// 默认种子固定为 1，静态入口首次访问即可生成可重复的序列。
	/// </summary>
	public static FPRandom instance = New(DEFAULT_SEED);

	/// <summary>
	/// 右移一位去掉符号位后的最大整数。
	/// </summary>
	public static int MaxRandomInt => MAX_RAND_INT;

	/// <summary>
	/// 从共享序列中取一个零到一之间的定点数，包含两端。
	/// </summary>
	public static FP value => instance.NextFP();

	/// <summary>
	/// 从共享序列连续取三个分量，各自位于零到一之间，结果未按球面裁剪。
	/// </summary>
	public static FPVector3 insideUnitSphere => new FPVector3(value, value, value);

	/// <summary>
	/// 使用指定的种子初始化一个新的实例。
	/// </summary>
	/// <param name="seed">用于初始化的种子。</param>
	private FPRandom(int seed)
	{
		SeedState((uint)seed);
	}

	/// <summary>
	/// 将静态实例重置回默认种子序列的起点。
	/// </summary>
	internal static void Init()
	{
		instance = New(DEFAULT_SEED);
	}

	/// <summary>
	/// 根据给定的种子生成一个新的实例。
	/// </summary>
	/// <param name="seed">用于生成新实例的种子。</param>
	/// <returns>新的 FPRandom 实例。</returns>
	public static FPRandom New(int seed)
	{
		return new FPRandom(seed);
	}

	/// <summary>
	/// 从当前序列中取出一个非负整数。
	/// </summary>
	/// <returns>范围从零到有符号整数最大值，包含两端。</returns>
	public int Next()
	{
		return (int)(NextUInt32() >> 1);
	}

	/// <summary>
	/// 从共享序列中取出一个非负整数。
	/// </summary>
	/// <returns>范围从零到有符号整数最大值，包含两端。</returns>
	public static int CallNext()
	{
		return instance.Next();
	}

	/// <summary>
	/// 将下一个随机整数映射到指定区间，自动交换颠倒的边界。
	/// </summary>
	/// <param name="minValue">较小边界，包含在结果中。</param>
	/// <param name="maxValue">较大边界，必须与较小边界不同。</param>
	/// <returns>包含较小边界、不含较大边界的整数。</returns>
	public int Next(int minValue, int maxValue)
	{
		if (minValue > maxValue) (minValue, maxValue) = (maxValue, minValue);
		return minValue + Next() % (maxValue - minValue);
	}

	/// <summary>
	/// 将端点换算成千分位整数后取样。
	/// </summary>
	/// <param name="minValue">区间一端。</param>
	/// <param name="maxValue">区间另一端。</param>
	/// <returns>按千分之一递增的定点数，抽到一时可超过上界一步。</returns>
	public FP Next(float minValue, float maxValue)
	{
		var lower = (int)(minValue * RANGE_SCALE);
		var upper = (int)(maxValue * RANGE_SCALE);
		if (lower > upper) (lower, upper) = (upper, lower);
		return FP.Floor((upper - lower + 1) * NextFP() + lower) / RANGE_SCALE;
	}

	/// <summary>
	/// 返回一个介于 minValue [包含] 和 maxValue [不包含] 之间的整数。
	/// </summary>
	/// <param name="minValue">最小值。</param>
	/// <param name="maxValue">最大值。</param>
	/// <returns>生成的随机整数。</returns>
	public static int Range(int minValue, int maxValue)
	{
		return instance.Next(minValue, maxValue);
	}

	/// <summary>
	/// 从共享序列按千分位取样。
	/// </summary>
	/// <param name="minValue">区间一端。</param>
	/// <param name="maxValue">区间另一端。</param>
	/// <returns>按千分之一递增的定点数，抽到一时可超过上界一步。</returns>
	public static FP Range(float minValue, float maxValue)
	{
		return instance.Next(minValue, maxValue);
	}

	/// <summary>
	/// 将随机整数除以整数上限。
	/// </summary>
	/// <returns>零到一之间的定点数，包含两端。</returns>
	public FP NextFP()
	{
		return (FP)Next() / (FP)MaxRandomInt;
	}

	/// <summary>
	/// 使用当前时间的毫秒数初始化随机数生成器。
	/// </summary>
	public void Initialize()
	{
		SeedState((uint)DateTime.Now.Millisecond);
	}

	/// <summary>
	/// 使用指定的种子初始化随机数生成器。
	/// </summary>
	/// <param name="seed">用于初始化的种子。</param>
	public void Initialize(int seed)
	{
		SeedState((uint)seed);
	}

	/// <summary>
	/// 使用指定的初始化数组初始化随机数生成器。
	/// </summary>
	/// <param name="init">初始化数组。</param>
	public void Initialize(int[] init)
	{
		SeedFromArray(init);
	}
}

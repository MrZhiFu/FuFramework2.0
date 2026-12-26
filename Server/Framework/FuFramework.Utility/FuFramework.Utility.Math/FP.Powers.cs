using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 定点数的指数、对数和平方根计算。
/// </summary>
public partial struct FP
{
	/// <summary>
	/// 用整数移位和小数部分的级数计算 2 的幂。
	/// </summary>
	/// <param name="x">可含小数的指数。</param>
	/// <returns>以 2 为底的幂，负指数取对应正指数幂的倒数。</returns>
	internal static FP Pow2(FP x)
	{
		if (x == Zero) return One;

		var negative = x < Zero;
		if (negative)
		{
			x = -x;
		}
		if (x == One) return negative ? One / 2 : 2;
		if (x >= Log2Max) return negative ? One / MaxValue : MaxValue;
		if (x <= Log2Min) return negative ? MaxValue : Zero;

		var shift    = (int)(long)Floor(x);
		var fraction = FromRaw(x.RawValue & uint.MaxValue);
		var sum      = One;
		var term     = One;
		var order    = 1;
		while (term.RawValue != 0)
		{
			term = FastMul(FastMul(fraction, term), Ln2) / order;
			sum += term;
			order++;
		}

		var result = FromRaw(sum.RawValue << shift);
		return negative ? One / result : result;
	}

	/// <summary>
	/// 将正数逐次平方以求出二进制对数的小数位。
	/// </summary>
	/// <param name="x">必须大于零的真数。</param>
	/// <returns>以 2 为底的对数。</returns>
	internal static FP Log2(FP x)
	{
		if (x.RawValue <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(x), "[FP] 对数的真数必须大于零。");
		}
		var num  = HALF;
		var num2 = 0L;
		var num3 = x.RawValue;
		while (num3 < ONE)
		{
			num3 <<= 1;
			num2 -= ONE;
		}
		while (num3 >= 2 * ONE)
		{
			num3 >>= 1;
			num2 += ONE;
		}
		var fP = FromRaw(num3);
		for (var i = 0; i < FRACTIONAL_PLACES; i++)
		{
			fP = FastMul(fP, fP);
			if (fP.RawValue >= 2 * ONE)
			{
				fP = FromRaw(fP.RawValue >> 1);
				num2 += num;
			}
			num >>= 1;
		}
		return FromRaw(num2);
	}

	/// <summary>
	/// 通过二进制对数计算自然对数。
	/// </summary>
	/// <param name="x">必须大于零的真数。</param>
	/// <returns>以自然常数为底的对数。</returns>
	public static FP Ln(FP x)
	{
		return FastMul(Log2(x), Ln2);
	}

	/// <summary>
	/// 分两轮逐位计算定点平方根。
	/// </summary>
	/// <param name="x">非负被开方数。</param>
	/// <returns>舍入后的非负平方根。</returns>
	public static FP Sqrt(FP x)
	{
		if (x.RawValue < 0)
		{
			throw new ArgumentOutOfRangeException(nameof(x), "[FP] 被开方数不能为负数。");
		}

		var remainder = (ulong)x.RawValue;
		var root      = 0UL;
		var bit       = 1UL << (NUM_BITS - 2);
		while (bit > remainder)
		{
			bit >>= 2;
		}

		ExtractRootDigits(ref remainder, ref root, bit);
		// 余数超过 32 位时，先扣除下一试商以免左移后丢失高位。
		if (remainder > uint.MaxValue)
		{
			remainder = ((remainder - root) << FRACTIONAL_PLACES) - (ulong)HALF;
			root      = (root << FRACTIONAL_PLACES) + (ulong)HALF;
		}
		else
		{
			remainder <<= FRACTIONAL_PLACES;
			root <<= FRACTIONAL_PLACES;
		}

		ExtractRootDigits(ref remainder, ref root, 1UL << (FRACTIONAL_PLACES - 2));
		if (remainder > root)
		{
			root++;
		}
		return FromRaw((long)root);
	}

	/// <summary>
	/// 每轮消耗两位被开方数，试出一位平方根。
	/// </summary>
	/// <param name="remainder">尚未开方的余数。</param>
	/// <param name="root">已求出的根，下一轮继续用它试商。</param>
	/// <param name="bit">本轮最高试商位。</param>
	private static void ExtractRootDigits(ref ulong remainder, ref ulong root, ulong bit)
	{
		while (bit != 0)
		{
			if (remainder >= root + bit)
			{
				remainder -= root + bit;
				root = (root >> 1) + bit;
			}
			else
			{
				root >>= 1;
			}

			bit >>= 2;
		}
	}
}

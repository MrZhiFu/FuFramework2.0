using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 定点数的四则运算、取余和溢出处理。
/// </summary>
public partial struct FP
{
	/// <summary>
	/// 相加时直接使用原始值。
	/// </summary>
	/// <param name="x">第一个加数。</param>
	/// <param name="y">第二个加数。</param>
	/// <returns>不检查溢出的和。</returns>
	public static FP operator +(FP x, FP y)
	{
		var result              = default(FP);
		result._serializedValue = x._serializedValue + y._serializedValue;
		return result;
	}

	/// <summary>
	/// 对同号相加导致的溢出进行截断。
	/// </summary>
	/// <param name="x">第一个加数。</param>
	/// <param name="y">第二个加数。</param>
	/// <returns>两数之和，溢出时取对应的长整数边界作为原始值。</returns>
	public static FP OverflowAdd(FP x, FP y)
	{
		var serializedValue  = x._serializedValue;
		var serializedValue2 = y._serializedValue;
		var num              = serializedValue + serializedValue2;
		if ((~(serializedValue ^ serializedValue2) & (serializedValue ^ num) & long.MinValue) != 0L)
		{
			num = ((serializedValue > 0) ? long.MaxValue : long.MinValue);
		}
		var result              = default(FP);
		result._serializedValue = num;
		return result;
	}

	/// <summary>
	/// 相加时直接使用原始值。
	/// </summary>
	/// <param name="x">第一个加数。</param>
	/// <param name="y">第二个加数。</param>
	/// <returns>不检查溢出的和。</returns>
	public static FP FastAdd(FP x, FP y)
	{
		return x + y;
	}

	/// <summary>
	/// 直接计算原始值之差。
	/// </summary>
	/// <param name="x">被减数。</param>
	/// <param name="y">减数。</param>
	/// <returns>不检查溢出的差。</returns>
	public static FP operator -(FP x, FP y)
	{
		var result              = default(FP);
		result._serializedValue = x._serializedValue - y._serializedValue;
		return result;
	}

	/// <summary>
	/// 对异号相减导致的溢出进行截断。
	/// </summary>
	/// <param name="x">被减数。</param>
	/// <param name="y">减数。</param>
	/// <returns>两数之差，溢出时取对应的长整数边界作为原始值。</returns>
	public static FP OverflowSub(FP x, FP y)
	{
		var serializedValue  = x._serializedValue;
		var serializedValue2 = y._serializedValue;
		var num              = serializedValue - serializedValue2;
		if (((serializedValue ^ serializedValue2) & (serializedValue ^ num) & long.MinValue) != 0L)
		{
			num = ((serializedValue < 0) ? long.MinValue : long.MaxValue);
		}
		var result              = default(FP);
		result._serializedValue = num;
		return result;
	}

	/// <summary>
	/// 直接计算原始值之差。
	/// </summary>
	/// <param name="x">被减数。</param>
	/// <param name="y">减数。</param>
	/// <returns>不检查溢出的差。</returns>
	public static FP FastSub(FP x, FP y)
	{
		return x - y;
	}

	/// <summary>
	/// 在累加乘积各分量时记录向符号位的进位。
	/// </summary>
	/// <param name="x">已累加的原始值。</param>
	/// <param name="y">本次要加入的分量。</param>
	/// <param name="overflow">任一步出现进位即置为真。</param>
	/// <returns>累加后的原始值。</returns>
	private static long AddOverflowHelper(long x, long y, ref bool overflow)
	{
		var num = x + y;
		overflow |= ((x ^ y ^ num) & long.MinValue) != 0;
		return num;
	}

	/// <summary>
	/// 将整数部分和小数部分分别相乘后合并。
	/// </summary>
	/// <param name="x">第一个因数。</param>
	/// <param name="y">第二个因数。</param>
	/// <returns>保留 32 位小数的乘积，不检查溢出。</returns>
	public static FP operator *(FP x, FP y)
	{
		var leftLow   = (ulong)(x.RawValue & uint.MaxValue);
		var leftHigh  = x.RawValue >> FRACTIONAL_PLACES;
		var rightLow  = (ulong)(y.RawValue & uint.MaxValue);
		var rightHigh = y.RawValue >> FRACTIONAL_PLACES;

		var fraction = (long)((leftLow * rightLow) >> FRACTIONAL_PLACES);
		var integer  = leftHigh * rightHigh << FRACTIONAL_PLACES;
		return FromRaw(fraction + (long)leftLow * rightHigh + leftHigh * (long)rightLow + integer);
	}

	/// <summary>
	/// 合并乘积各分量并检查高位和符号。
	/// </summary>
	/// <param name="x">第一个因数。</param>
	/// <param name="y">第二个因数。</param>
	/// <returns>检测到溢出时取对应的有限值边界，否则返回乘积。</returns>
	public static FP OverflowMul(FP x, FP y)
	{
		var left        = x.RawValue;
		var right       = y.RawValue;
		var leftLow     = (ulong)(left & uint.MaxValue);
		var leftHigh    = left >> FRACTIONAL_PLACES;
		var rightLow    = (ulong)(right & uint.MaxValue);
		var rightHigh   = right >> FRACTIONAL_PLACES;
		var highProduct = leftHigh * rightHigh;

		var overflow = false;
		var raw      = (long)((leftLow * rightLow) >> FRACTIONAL_PLACES);
		raw          = AddOverflowHelper(raw, (long)leftLow * rightHigh, ref overflow);
		raw          = AddOverflowHelper(raw, leftHigh * (long)rightLow, ref overflow);
		raw          = AddOverflowHelper(raw, highProduct << FRACTIONAL_PLACES, ref overflow);

		var sameSign = ((left ^ right) & long.MinValue) == 0;
		if (sameSign && (raw < 0 || (overflow && left > 0))) return MaxValue;
		if (!sameSign && raw > 0) return MinValue;

		var discarded = highProduct >> FRACTIONAL_PLACES;
		if (discarded != 0 && discarded != -1) return sameSign ? MaxValue : MinValue;

		if (!sameSign)
		{
			// 两个因数的绝对值都大于一时，负积不应比负因数更接近零。
			var positive = System.Math.Max(left, right);
			var negative = System.Math.Min(left, right);
			if (raw > negative && negative < -ONE && positive > ONE) return MinValue;
		}

		return FromRaw(raw);
	}

	/// <summary>
	/// 将整数部分和小数部分分别相乘后合并。
	/// </summary>
	/// <param name="x">第一个因数。</param>
	/// <param name="y">第二个因数。</param>
	/// <returns>保留 32 位小数的乘积，不检查溢出。</returns>
	public static FP FastMul(FP x, FP y)
	{
		return x * y;
	}

	/// <summary>
	/// 从最高位开始统计连续的零位。
	/// </summary>
	/// <param name="x">待检查的无符号整数。</param>
	/// <returns>前导零位数，输入为零时返回 64。</returns>
	public static int CountLeadingZeroes(ulong x)
	{
		return System.Numerics.BitOperations.LeadingZeroCount(x);
	}

	/// <summary>
	/// 多计算一位商用于舍入，再恢复符号。
	/// </summary>
	/// <param name="x">被除数。</param>
	/// <param name="y">除数。</param>
	/// <returns>定点商，除数为零时沿用长整数最大值隐式转换的结果。</returns>
	public static FP operator /(FP x, FP y)
	{
		var serializedValue  = x._serializedValue;
		var serializedValue2 = y._serializedValue;
		if (serializedValue2 == 0L)
		{
			return long.MaxValue;
		}
		var num  = (ulong)((serializedValue >= 0) ? serializedValue : (-serializedValue));
		var num2 = (ulong)((serializedValue2 >= 0) ? serializedValue2 : (-serializedValue2));
		var num3 = 0uL;
		var num4 = 33;
		while ((num2 & 0xF) == 0L && num4 >= 4)
		{
			num2 >>= 4;
			num4 -= 4;
		}
		while (num != 0L && num4 >= 0)
		{
			var num5 = CountLeadingZeroes(num);
			if (num5 > num4)
			{
				num5 = num4;
			}
			num <<= num5;
			num4 -= num5;
			var num6 = num / num2;
			num %= num2;
			num3 += num6 << num4;
			if ((num6 & ~(ulong.MaxValue >> num4)) != 0L)
			{
				if (((serializedValue ^ serializedValue2) & long.MinValue) != 0L)
				{
					return MinValue;
				}
				return MaxValue;
			}
			num <<= 1;
			num4--;
		}
		num3++;
		var num7 = (long)(num3 >> 1);
		if (((serializedValue ^ serializedValue2) & long.MinValue) != 0L)
		{
			num7 = -num7;
		}
		var result              = default(FP);
		result._serializedValue = num7;
		return result;
	}

	/// <summary>
	/// 计算定点余数并处理最小长整数对 -1 取余的情况。
	/// </summary>
	/// <param name="x">被除数。</param>
	/// <param name="y">非零除数。</param>
	/// <returns>原始值取余后构成的定点数。</returns>
	public static FP operator %(FP x, FP y)
	{
		var result              = default(FP);
		result._serializedValue = (((x._serializedValue == long.MinValue) & (y._serializedValue == -1)) ? 0 : (x._serializedValue % y._serializedValue));
		return result;
	}

	/// <summary>
	/// 直接对两个原始值取余。
	/// </summary>
	/// <param name="x">被除数。</param>
	/// <param name="y">非零除数。</param>
	/// <returns>未经溢出保护的定点余数。</returns>
	public static FP FastMod(FP x, FP y)
	{
		var result              = default(FP);
		result._serializedValue = x._serializedValue % y._serializedValue;
		return result;
	}

	/// <summary>
	/// 反转定点数的符号。
	/// </summary>
	/// <param name="x">待取反的数。</param>
	/// <returns>原始值为最小长整数时返回最大有限值，其余返回相反数。</returns>
	public static FP operator -(FP x)
	{
		if (x._serializedValue != long.MinValue)
		{
			return new FP(-x._serializedValue);
		}
		return MaxValue;
	}
}

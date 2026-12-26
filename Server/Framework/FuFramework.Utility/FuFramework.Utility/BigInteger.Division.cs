using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 单字和多字除法共用的商与余数计算。
/// </summary>
public sealed partial class BigInteger
{
	/// <summary>
	/// 使用多字除数按高位试商，同时写入商和余数。
	/// </summary>
	/// <param name="bi1">被除数的绝对值。</param>
	/// <param name="bi2">至少占两个字的除数绝对值。</param>
	/// <param name="outQuotient">接收整数商的对象。</param>
	/// <param name="outRemainder">接收余数的对象。</param>
	private static void MultiByteDivide(BigInteger bi1, BigInteger bi2, BigInteger outQuotient, BigInteger outRemainder)
	{
		var quotient  = new uint[MAX_LENGTH];
		var remainder = new uint[bi1.dataLength + 1];
		var shift     = System.Numerics.BitOperations.LeadingZeroCount(bi2.m_data[bi2.dataLength - 1]);
		Array.Copy(bi1.m_data, remainder, bi1.dataLength);
		ShiftLeft(remainder, shift);
		bi2 <<= shift;

		var width  = bi2.dataLength + 1;
		var window = new uint[width];
		var count  = 0;
		for (var high = remainder.Length - 1; high >= bi2.dataLength; high--)
		{
			var estimate = EstimateQuotient(remainder, high, bi2);
			for (var j = 0; j < width; j++)
			{
				window[j] = remainder[high - j];
			}

			var partial = new BigInteger(window);
			var product = bi2 * (long)estimate;
			while (product > partial)
			{
				product -= bi2;
				estimate--;
			}

			var difference = partial - product;
			for (var k = 0; k < width; k++)
			{
				remainder[high - k] = difference.m_data[bi2.dataLength - k];
			}
			quotient[count++] = (uint)estimate;
		}

		outQuotient.SetQuotient(quotient, count);
		outRemainder.dataLength = ShiftRight(remainder, shift);
		Array.Copy(remainder, outRemainder.m_data, outRemainder.dataLength);
		Array.Clear(outRemainder.m_data, outRemainder.dataLength, MAX_LENGTH - outRemainder.dataLength);
	}

	/// <summary>
	/// 用余数的最高三个字估计当前这一位商。
	/// </summary>
	/// <param name="remainder">左移对齐后的余数。</param>
	/// <param name="high">本轮余数最高字下标。</param>
	/// <param name="divisor">左移对齐后的多字除数。</param>
	/// <returns>待用完整乘积复核的一位商。</returns>
	private static ulong EstimateQuotient(uint[] remainder, int high, BigInteger divisor)
	{
		ulong leading = divisor.m_data[divisor.dataLength - 1];
		ulong second  = divisor.m_data[divisor.dataLength - 2];
		var pair      = ((ulong)remainder[high] << 32) + remainder[high - 1];
		var estimate  = pair / leading;
		var rest      = pair % leading;
		var accepted  = false;
		while (!accepted)
		{
			accepted = true;
			if (estimate == 4294967296L || estimate * second > (rest << 32) + remainder[high - 2])
			{
				estimate--;
				rest += leading;
				if (rest < 4294967296L)
				{
					accepted = false;
				}
			}
		}
		return estimate;
	}

	/// <summary>
	/// 将从高位开始求出的商按内部顺序写入当前对象。
	/// </summary>
	/// <param name="words">高位在前的商。</param>
	/// <param name="count">数组中实际写入的字数。</param>
	private void SetQuotient(uint[] words, int count)
	{
		for (var i = 0; i < count; i++)
		{
			m_data[i] = words[count - 1 - i];
		}

		Array.Clear(m_data, count, MAX_LENGTH - count);
		dataLength = System.Math.Max(count, 1);
		TrimHighZeros();
	}

	/// <summary>
	/// 从高位到低位按一个字的除数计算商和余数。
	/// </summary>
	/// <param name="bi1">被除数的绝对值。</param>
	/// <param name="bi2">占一个字的除数绝对值。</param>
	/// <param name="outQuotient">接收整数商的对象。</param>
	/// <param name="outRemainder">接收余数的对象。</param>
	private static void SingleByteDivide(BigInteger bi1, BigInteger bi2, BigInteger outQuotient, BigInteger outRemainder)
	{
		var words = new uint[MAX_LENGTH];
		var count = 0;
		Array.Copy(bi1.m_data, outRemainder.m_data, MAX_LENGTH);
		outRemainder.dataLength = bi1.dataLength;
		outRemainder.TrimHighZeros();
		ulong divisor = bi2.m_data[0];
		var index     = outRemainder.dataLength - 1;
		ulong partial = outRemainder.m_data[index];
		if (partial >= divisor)
		{
			var leading = partial / divisor;
			words[count++] = (uint)leading;
			outRemainder.m_data[index] = (uint)(partial % divisor);
		}
		index--;
		while (index >= 0)
		{
			partial  = ((ulong)outRemainder.m_data[index + 1] << 32) + outRemainder.m_data[index];
			var next = partial / divisor;
			words[count++] = (uint)next;
			outRemainder.m_data[index + 1] = 0u;
			outRemainder.m_data[index--] = (uint)(partial % divisor);
		}
		outQuotient.SetQuotient(words, count);
		outRemainder.TrimHighZeros();
	}

	/// <summary>
	/// 计算带符号的整数商。
	/// </summary>
	/// <param name="bi1">被除数。</param>
	/// <param name="bi2">非零除数。</param>
	/// <returns>向零截断后的商。</returns>
	public static BigInteger operator /(BigInteger bi1, BigInteger bi2)
	{
		var bigInteger   = new BigInteger();
		var outRemainder = new BigInteger();
		var num          = HIGH_WORD;
		var flag         = false;
		var flag2        = false;
		if ((bi1.m_data[num] & SIGN_MASK) != 0)
		{
			bi1   = -bi1;
			flag2 = true;
		}
		if ((bi2.m_data[num] & SIGN_MASK) != 0)
		{
			bi2  = -bi2;
			flag = true;
		}
		if (bi1 < bi2)
		{
			return bigInteger;
		}
		if (bi2.dataLength == 1)
		{
			SingleByteDivide(bi1, bi2, bigInteger, outRemainder);
		}
		else
		{
			MultiByteDivide(bi1, bi2, bigInteger, outRemainder);
		}
		if (flag2 != flag)
		{
			return -bigInteger;
		}
		return bigInteger;
	}

	/// <summary>
	/// 求带符号的整数余数。
	/// </summary>
	/// <param name="bi1">被除数。</param>
	/// <param name="bi2">非零除数。</param>
	/// <returns>余数为零或与被除数同号。</returns>
	public static BigInteger operator %(BigInteger bi1, BigInteger bi2)
	{
		var outQuotient = new BigInteger();
		var bigInteger  = new BigInteger(bi1);
		var num         = HIGH_WORD;
		var flag        = false;
		if ((bi1.m_data[num] & SIGN_MASK) != 0)
		{
			bi1  = -bi1;
			flag = true;
		}
		if ((bi2.m_data[num] & SIGN_MASK) != 0)
		{
			bi2 = -bi2;
		}
		if (bi1 < bi2)
		{
			return bigInteger;
		}
		if (bi2.dataLength == 1)
		{
			SingleByteDivide(bi1, bi2, outQuotient, bigInteger);
		}
		else
		{
			MultiByteDivide(bi1, bi2, outQuotient, bigInteger);
		}
		if (flag)
		{
			return -bigInteger;
		}
		return bigInteger;
	}
}

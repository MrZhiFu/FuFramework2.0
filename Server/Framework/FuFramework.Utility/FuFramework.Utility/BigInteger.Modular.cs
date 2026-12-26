using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 大整数的模运算、最大公约数和整数平方根。
/// </summary>
public sealed partial class BigInteger
{
	/// <summary>
	/// 模幂运算
	/// </summary>
	/// <param name="exp">指数</param>
	/// <param name="n">模数</param>
	/// <returns>返回模幂运算的结果</returns>
	/// <exception cref="T:System.ArithmeticException">当指数为负时抛出异常</exception>
	public BigInteger ModPow(BigInteger exp, BigInteger n)
	{
		if (exp.IsNegative)
		{
			throw new ArithmeticException("[BigInteger] 指数不可为负数。");
		}
		BigInteger result = 1;
		var negative      = IsNegative;
		var factor        = negative ? -this % n : this % n;
		if (n.IsNegative)
		{
			n = -n;
		}
		var constant  = GetReductionConstant(n);
		var bitCount  = exp.BitCount();
		var processed = 0;
		for (var i = 0; i < exp.dataLength; i++)
		{
			var mask = 1u;
			for (var j = 0; j < 32; j++)
			{
				if ((exp.m_data[i] & mask) != 0)
				{
					result = BarrettReduction(result * factor, n, constant);
				}
				mask <<= 1;
				factor = BarrettReduction(factor * factor, n, constant);
				if (factor.dataLength == 1 && factor.m_data[0] == 1)
				{
					return negative && (exp.m_data[0] & 1) != 0 ? -result : result;
				}
				processed++;
				if (processed == bitCount)
				{
					break;
				}
			}
		}
		if (negative && (exp.m_data[0] & 1) != 0)
		{
			return -result;
		}
		return result;
	}

	/// <summary>
	/// 使用预先计算的常量对乘积取余。
	/// </summary>
	/// <param name="x">待取余的非负乘积。</param>
	/// <param name="n">正模数。</param>
	/// <param name="constant">根据该模数计算出的约减常量。</param>
	/// <returns>乘积除以模数的余数。</returns>
	private BigInteger BarrettReduction(BigInteger x, BigInteger n, BigInteger constant)
	{
		var width            = n.dataLength + 1;
		var high             = x.SkipLowWords(n.dataLength - 1);
		var quotient         = (high * constant).SkipLowWords(width);
		var remainder        = new BigInteger();
		remainder.dataLength = System.Math.Min(x.dataLength, width);
		Array.Copy(x.m_data, remainder.m_data, remainder.dataLength);

		remainder -= MultiplyLowWords(quotient, n, width);
		if (remainder.IsNegative)
		{
			var correction           = new BigInteger();
			correction.m_data[width] = 1u;
			correction.dataLength    = width + 1;
			remainder += correction;
		}

		while (remainder >= n)
		{
			remainder -= n;
		}
		return remainder;
	}

	/// <summary>
	/// 为同一模数的多次取余预先计算约减常量。
	/// </summary>
	/// <param name="modulus">后续取余共用的模数。</param>
	/// <returns>按模数有效字数计算的整数商。</returns>
	private static BigInteger GetReductionConstant(BigInteger modulus)
	{
		var constant           = new BigInteger();
		var index              = modulus.dataLength << 1;
		constant.m_data[index] = 1u;
		constant.dataLength    = index + 1;
		constant /= modulus;
		return constant;
	}

	/// <summary>
	/// 截去低位的整字，保留其余高位用于估算商。
	/// </summary>
	/// <param name="count">跳过的低位字数。</param>
	/// <returns>剩余高位组成的整数，全部跳过时返回零。</returns>
	private BigInteger SkipLowWords(int count)
	{
		var result = new BigInteger();
		if (count >= dataLength) return result;

		result.dataLength = dataLength - count;
		Array.Copy(m_data, count, result.m_data, 0, result.dataLength);
		return result;
	}

	/// <summary>
	/// 计算估计商与模数相乘时需要扣除的低位。
	/// </summary>
	/// <param name="quotient">估计商。</param>
	/// <param name="modulus">模数。</param>
	/// <param name="width">需要保留的低位字数。</param>
	/// <returns>仅含指定低位的乘积。</returns>
	private static BigInteger MultiplyLowWords(BigInteger quotient, BigInteger modulus, int width)
	{
		var product = new BigInteger();
		for (var j = 0; j < quotient.dataLength; j++)
		{
			if (quotient.m_data[j] != 0)
			{
				var carry  = 0uL;
				var index  = j;
				var column = 0;
				while (column < modulus.dataLength && index < width)
				{
					var sum               = (ulong)((long)quotient.m_data[j] * (long)modulus.m_data[column] + product.m_data[index]) + carry;
					product.m_data[index] = (uint)(sum & 0xFFFFFFFFu);
					carry                 = sum >> 32;
					column++;
					index++;
				}
				if (index < width)
				{
					product.m_data[index] = (uint)carry;
				}
			}
		}
		product.dataLength = width;
		product.TrimHighZeros();
		return product;
	}

	/// <summary>
	/// 返回当前对象和指定对象的最大公约数
	/// </summary>
	/// <param name="bi">要比较的对象</param>
	/// <returns>返回最大公约数</returns>
	public BigInteger Gcd(BigInteger bi)
	{
		var bigInteger  = IsNegative ? -this : this;
		var bigInteger2 = (((bi.m_data[HIGH_WORD] & SIGN_MASK) == 0) ? bi : (-bi));
		var bigInteger3 = bigInteger2;
		while (bigInteger.dataLength > 1 || (bigInteger.dataLength == 1 && bigInteger.m_data[0] != 0))
		{
			bigInteger3 = bigInteger;
			bigInteger  = bigInteger2 % bigInteger;
			bigInteger2 = bigInteger3;
		}
		return bigInteger3;
	}

	/// <summary>
	/// 计算整数相对于正奇数的雅可比符号。
	/// </summary>
	/// <param name="a">分子。</param>
	/// <param name="b">作为分母的正奇数。</param>
	/// <returns>对应的符号值，取负一、零或一。</returns>
	public static int Jacobi(BigInteger a, BigInteger b)
	{
		if ((b.m_data[0] & 1) == 0)
		{
			throw new ArgumentException("[BigInteger] 雅可比符号仅定义于奇数。");
		}
		if (a >= b)
		{
			a %= b;
		}
		if (a.dataLength == 1 && a.m_data[0] == 0)
		{
			return 0;
		}
		if (a.dataLength == 1 && a.m_data[0] == 1)
		{
			return 1;
		}
		if (a < 0)
		{
			if (((b - 1).m_data[0] & 2) == 0)
			{
				return Jacobi(-a, b);
			}
			return -Jacobi(-a, b);
		}
		var num        = a.CountTrailingZeros();
		var bigInteger = a >> num;
		var num3       = 1;
		if ((num & 1) != 0 && ((b.m_data[0] & 7) == 3 || (b.m_data[0] & 7) == 5))
		{
			num3 = -1;
		}
		if ((b.m_data[0] & 3) == 3 && (bigInteger.m_data[0] & 3) == 3)
		{
			num3 = -num3;
		}
		if (bigInteger.dataLength == 1 && bigInteger.m_data[0] == 1)
		{
			return num3;
		}
		return num3 * Jacobi(b % bigInteger, bigInteger);
	}

	/// <summary>
	/// 计算当前值对给定模数的乘法逆元。
	/// </summary>
	/// <param name="modulus">与当前值互素的模数。</param>
	/// <returns>与当前值相乘后模该数为一的整数。</returns>
	public BigInteger ModInverse(BigInteger modulus)
	{
		var array      = new BigInteger[] { 0, 1 };
		var array2     = new BigInteger[2];
		var array3     = new BigInteger[] { 0, 0 };
		var num        = 0;
		var bi         = modulus;
		var bigInteger = this;
		while (bigInteger.dataLength > 1 || (bigInteger.dataLength == 1 && bigInteger.m_data[0] != 0))
		{
			var bigInteger2 = new BigInteger();
			var bigInteger3 = new BigInteger();
			if (num > 1)
			{
				var bigInteger4 = (array[0] - array[1] * array2[0]) % modulus;
				array[0]        = array[1];
				array[1]        = bigInteger4;
			}
			if (bigInteger.dataLength == 1)
			{
				SingleByteDivide(bi, bigInteger, bigInteger2, bigInteger3);
			}
			else
			{
				MultiByteDivide(bi, bigInteger, bigInteger2, bigInteger3);
			}
			array2[0]  = array2[1];
			array3[0]  = array3[1];
			array2[1]  = bigInteger2;
			array3[1]  = bigInteger3;
			bi         = bigInteger;
			bigInteger = bigInteger3;
			num++;
		}
		if (array3[0].dataLength > 1 || (array3[0].dataLength == 1 && array3[0].m_data[0] != 1))
		{
			throw new ArithmeticException("[BigInteger] 不存在乘法逆元。");
		}
		var bigInteger5 = (array[0] - array[1] * array2[0]) % modulus;
		if (bigInteger5.IsNegative)
		{
			bigInteger5 += modulus;
		}
		return bigInteger5;
	}

	/// <summary>
	/// 返回与整数平方根等效的值
	/// </summary>
	/// <returns>整数平方根的值</returns>
	public BigInteger Sqrt()
	{
		var num        = (uint)BitCount();
		num            = (((num & 1) == 0) ? (num >> 1) : ((num >> 1) + 1));
		var num2       = num >> 5;
		var b          = (byte)(num & 0x1F);
		var bigInteger = new BigInteger();
		uint num3;
		if (b == 0)
		{
			num3 = SIGN_MASK;
		}
		else
		{
			num3 = (uint)(1 << (int)b);
			num2++;
		}
		bigInteger.dataLength = (int)num2;
		for (var num4 = (int)(num2 - 1); num4 >= 0; num4--)
		{
			while (num3 != 0)
			{
				bigInteger.m_data[num4] ^= num3;
				if (bigInteger * bigInteger > this)
				{
					bigInteger.m_data[num4] ^= num3;
				}
				num3 >>= 1;
			}
			num3 = SIGN_MASK;
		}
		return bigInteger;
	}
}

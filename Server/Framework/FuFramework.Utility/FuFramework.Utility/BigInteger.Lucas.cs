using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 卢卡斯数列和强伪素数测试。
/// </summary>
public sealed partial class BigInteger
{
	/// <summary>
	/// 实现卢卡斯强伪素数测试
	/// </summary>
	/// <returns>通过测试时为真，仍可能是伪素数。</returns>
	public bool LucasStrongTest()
	{
		var bigInteger = IsNegative ? -this : this;
		if (bigInteger.TryClassifyPrime(out var result)) return result;
		return LucasStrongTestHelper(bigInteger);
	}

	/// <summary>
	/// 对已排除小数值和偶数的候选数执行强卢卡斯测试。
	/// </summary>
	/// <param name="thisVal">待判断的正奇数。</param>
	/// <returns>候选数满足强卢卡斯条件时为真。</returns>
	private bool LucasStrongTestHelper(BigInteger thisVal)
	{
		if (!TryGetDiscriminant(thisVal, out var num)) return false;
		var num4        = 1 - num >> 2;
		var bigInteger2 = thisVal + 1;
		var num5        = bigInteger2.CountTrailingZeros();
		var k           = bigInteger2 >> num5;
		var bigInteger3 = GetReductionConstant(thisVal);
		var array       = LucasSequenceHelper(1, num4, k, thisVal, bigInteger3, 0);
		var flag2       = false;
		if ((array[0].dataLength == 1 && array[0].m_data[0] == 0) || (array[1].dataLength == 1 && array[1].m_data[0] == 0))
		{
			flag2 = true;
		}
		for (var l = 1; l < num5; l++)
		{
			if (!flag2)
			{
				array[1] = thisVal.BarrettReduction(array[1] * array[1], thisVal, bigInteger3);
				array[1] = (array[1] - (array[2] << 1)) % thisVal;
				if (array[1].dataLength == 1 && array[1].m_data[0] == 0)
				{
					flag2 = true;
				}
			}
			array[2] = thisVal.BarrettReduction(array[2] * array[2], thisVal, bigInteger3);
		}
		return flag2 && CheckLucasPower(thisVal, num4, array[2]);
	}

	/// <summary>
	/// 为强卢卡斯测试选取判别式，遇到合数时提前返回。
	/// </summary>
	/// <param name="candidate">待测试的正奇数。</param>
	/// <param name="discriminant">满足测试条件的判别式。</param>
	/// <returns>取得可用判别式时为真。</returns>
	private static bool TryGetDiscriminant(BigInteger candidate, out long discriminant)
	{
		discriminant = 5L;
		var sign     = -1L;
		var attempt  = 0L;
		for (var flag = false; !flag; attempt++)
		{
			switch (Jacobi(discriminant, candidate))
			{
			case -1:
				flag = true;
				continue;
			case 0:
				if (System.Math.Abs(discriminant) < candidate)
				{
					return false;
				}
				break;
			}
			if (attempt == 20)
			{
				var root = candidate.Sqrt();
				if (root * root == candidate)
				{
					return false;
				}
			}
			discriminant = (System.Math.Abs(discriminant) + 2) * sign;
			sign         = -sign;
		}
		return true;
	}

	/// <summary>
	/// 核对强卢卡斯测试最终的递推系数幂。
	/// </summary>
	/// <param name="candidate">待测试的正奇数。</param>
	/// <param name="coefficient">递推式的第二个系数。</param>
	/// <param name="power">当前下标对应的系数幂余数。</param>
	/// <returns>无需额外检查或余数符合条件时为真。</returns>
	private static bool CheckLucasPower(BigInteger candidate, long coefficient, BigInteger power)
	{
		var gcd = candidate.Gcd(coefficient);
		if (gcd.dataLength == 1 && gcd.m_data[0] == 1)
		{
			if (power.IsNegative)
			{
				power += candidate;
			}
			var expected = coefficient * Jacobi(coefficient, candidate) % candidate;
			if (expected.IsNegative)
			{
				expected += candidate;
			}
			if (power != expected)
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// 计算给定下标的卢卡斯数列余数。
	/// </summary>
	/// <param name="P">递推式中第 k−1 项的系数。</param>
	/// <param name="Q">递推式中第 k−2 项的减项系数。</param>
	/// <param name="k">非负下标。</param>
	/// <param name="n">取余的模数。</param>
	/// <returns>依次为两列第 k 项和 Q 的 k 次幂对模数的余数。</returns>
	public static BigInteger[] LucasSequence(BigInteger P, BigInteger Q, BigInteger k, BigInteger n)
	{
		if (k.dataLength == 1 && k.m_data[0] == 0)
		{
			return new BigInteger[3]
			{
				0,
				2 % n,
				1 % n
			};
		}
		var bigInteger = GetReductionConstant(n);
		var num2       = k.CountTrailingZeros();
		var k2         = k >> num2;
		return LucasSequenceHelper(P, Q, k2, n, bigInteger, num2);
	}

	/// <summary>
	/// 先计算奇数下标的卢卡斯数列，再依次将下标翻倍。
	/// </summary>
	/// <param name="P">递推式中第 k−1 项的系数。</param>
	/// <param name="Q">递推式中第 k−2 项的减项系数。</param>
	/// <param name="k">去除末尾零位后的奇数下标。</param>
	/// <param name="n">取余的模数。</param>
	/// <param name="constant">与模数对应的约减常量。</param>
	/// <param name="s">为还原原下标所需的翻倍次数。</param>
	/// <returns>依次为两列对应项和对应次幂的余数。</returns>
	private static BigInteger[] LucasSequenceHelper(BigInteger P, BigInteger Q, BigInteger k, BigInteger n, BigInteger constant, int s)
	{
		if ((k.m_data[0] & 1) == 0)
		{
			throw new ArgumentException("[BigInteger] 参数 k 必须是奇数。");
		}
		var bits  = k.BitCount();
		var mask  = (uint)(1 << (bits & 0x1F) - 1);
		var v     = 2 % n;
		var power = 1 % n;
		var nextV = P % n;
		var u     = power;
		var first = true;
		for (var index = k.dataLength - 1; index >= 0; index--)
		{
			while (mask != 0 && (index != 0 || mask != 1))
			{
				if ((k.m_data[index] & mask) != 0)
				{
					u     = u * nextV % n;
					v     = (v * nextV - P * power) % n;
					nextV = n.BarrettReduction(nextV * nextV, n, constant);
					nextV = (nextV - (power * Q << 1)) % n;
					if (!first)
					{
						power = n.BarrettReduction(power * power, n, constant);
					}
					first = false;
					power = power * Q % n;
				}
				else
				{
					u     = (u * v - power) % n;
					nextV = (v * nextV - P * power) % n;
					v     = n.BarrettReduction(v * v, n, constant);
					v     = (v - (power << 1)) % n;
					power = first ? Q % n : n.BarrettReduction(power * power, n, constant);
					first = false;
				}
				mask >>= 1;
			}
			mask = SIGN_MASK;
		}
		u = (u * v - power) % n;
		v = (v * nextV - P * power) % n;
		if (!first)
		{
			power = n.BarrettReduction(power * power, n, constant);
		}
		power = power * Q % n;
		return DoubleLucasIndex(u, v, power, s, n, constant);
	}

	/// <summary>
	/// 按给定次数将卢卡斯数列下标翻倍。
	/// </summary>
	/// <param name="u">当前下标的第一列余数。</param>
	/// <param name="v">当前下标的第二列余数。</param>
	/// <param name="power">递推系数的幂余数。</param>
	/// <param name="count">还需翻倍的次数。</param>
	/// <param name="modulus">数列使用的模数。</param>
	/// <param name="constant">与模数对应的约减常量。</param>
	/// <returns>翻倍后的两列余数及系数幂余数。</returns>
	private static BigInteger[] DoubleLucasIndex(BigInteger u, BigInteger v, BigInteger power, int count, BigInteger modulus, BigInteger constant)
	{
		for (var i = 0; i < count; i++)
		{
			u     = u * v % modulus;
			v     = (v * v - (power << 1)) % modulus;
			power = modulus.BarrettReduction(power * power, modulus, constant);
		}

		return new[] { u, v, power };
	}
}

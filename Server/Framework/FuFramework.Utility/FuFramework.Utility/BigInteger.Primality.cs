using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 大整数的素性判断及随机数生成。
/// </summary>
public sealed partial class BigInteger
{
	/// <summary>
	/// 用指定数量的随机位填充当前对象
	/// </summary>
	/// <param name="bits">要生成的位数</param>
	/// <param name="rand">随机数生成器</param>
	/// <exception cref="T:System.ArithmeticException">当所需位数超过最大长度时抛出异常</exception>
	public void GenRandomBits(int bits, Random rand)
	{
		var num  = bits >> 5;
		var num2 = bits & 0x1F;
		if (num2 != 0)
		{
			num++;
		}
		if (num > MAX_LENGTH)
		{
			throw new ArithmeticException("[BigInteger] 所需位数超过存储上限。");
		}
		for (var i = 0; i < num; i++)
		{
			m_data[i] = (uint)(rand.NextDouble() * 4294967296.0);
		}
		for (var j = num; j < MAX_LENGTH; j++)
		{
			m_data[j] = 0u;
		}
		if (num2 != 0)
		{
			var num3 = (uint)(1 << num2 - 1);
			m_data[num - 1] |= num3;
			num3 = uint.MaxValue >> 32 - num2;
			m_data[num - 1] &= num3;
		}
		else
		{
			m_data[num - 1] |= SIGN_MASK;
		}
		dataLength = num;
		if (dataLength == 0)
		{
			dataLength = 1;
		}
	}

	/// <summary>
	/// 对当前值的绝对值做费马素性测试。
	/// </summary>
	/// <param name="confidence">随机测试的轮数。</param>
	/// <returns>全部轮次通过时为真，仍可能是伪素数。</returns>
	public bool FermatLittleTest(int confidence)
	{
		var bigInteger = IsNegative ? -this : this;
		if (bigInteger.TryClassifyPrime(out var result)) return result;
		var num         = bigInteger.BitCount();
		var bigInteger2 = new BigInteger();
		var exp         = bigInteger - new BigInteger(1L);
		var random      = new Random();
		for (var i = 0; i < confidence; i++)
		{
			bigInteger2.FillTestBase(num, random);
			var bigInteger3 = bigInteger2.Gcd(bigInteger);
			if (bigInteger3.dataLength == 1 && bigInteger3.m_data[0] != 1)
			{
				return false;
			}
			var bigInteger4 = bigInteger2.ModPow(exp, bigInteger);
			var num4        = bigInteger4.dataLength;
			if (num4 > 1 || (num4 == 1 && bigInteger4.m_data[0] != 1))
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// 直接判断小于四的非负整数及偶数，其他候选数交给后续测试。
	/// </summary>
	/// <param name="result">可直接判断时写入是否为素数。</param>
	/// <returns>无需进入后续测试时为真。</returns>
	private bool TryClassifyPrime(out bool result)
	{
		result = dataLength == 1 && (m_data[0] == 2 || m_data[0] == 3);
		return (dataLength == 1 && m_data[0] <= 3) || (m_data[0] & 1) == 0;
	}

	/// <summary>
	/// 按当前候选数的位数抽取本轮测试的底数。
	/// </summary>
	/// <param name="bitCount">候选数的有效位数。</param>
	/// <param name="random">本次素性测试共用的随机源。</param>
	private void FillTestBase(int bitCount, Random random)
	{
		do
		{
			var bits = 0;
			while (bits < 2)
			{
				bits = (int)(random.NextDouble() * bitCount);
			}

			GenRandomBits(bits, random);
		}
		while (dataLength <= 1 && (dataLength != 1 || m_data[0] == 1));
	}

	/// <summary>
	/// 拉宾-米勒素数测试
	/// </summary>
	/// <param name="confidence">置信度，表示随机选择的基数数量</param>
	/// <returns>如果 "this" 是强伪素数则返回 true，否则返回 false</returns>
	public bool RabinMillerTest(int confidence)
	{
		var bigInteger = IsNegative ? -this : this;
		if (bigInteger.TryClassifyPrime(out var result)) return result;
		var bigInteger2 = bigInteger - new BigInteger(1L);
		var num         = bigInteger2.CountTrailingZeros();
		var exp         = bigInteger2 >> num;
		var num3        = bigInteger.BitCount();
		var bigInteger3 = new BigInteger();
		var random      = new Random();
		for (var k = 0; k < confidence; k++)
		{
			bigInteger3.FillTestBase(num3, random);
			var bigInteger4 = bigInteger3.Gcd(bigInteger);
			if (bigInteger4.dataLength == 1 && bigInteger4.m_data[0] != 1)
			{
				return false;
			}
			var bigInteger5 = bigInteger3.ModPow(exp, bigInteger);
			var flag2       = false;
			if (bigInteger5.dataLength == 1 && bigInteger5.m_data[0] == 1)
			{
				flag2 = true;
			}
			var num6 = 0;
			while (!flag2 && num6 < num)
			{
				if (bigInteger5 == bigInteger2)
				{
					flag2 = true;
					break;
				}
				bigInteger5 = bigInteger5 * bigInteger5 % bigInteger;
				num6++;
			}
			if (!flag2)
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// 索洛维-斯特拉森素数测试
	/// </summary>
	/// <param name="confidence">置信度，表示随机选择的基数数量</param>
	/// <returns>如果 "this" 是欧拉伪素数则返回 true，否则返回 false</returns>
	public bool SolovayStrassenTest(int confidence)
	{
		var bigInteger = IsNegative ? -this : this;
		if (bigInteger.TryClassifyPrime(out var result)) return result;
		var num         = bigInteger.BitCount();
		var bigInteger2 = new BigInteger();
		var bigInteger3 = bigInteger - 1;
		var exp         = bigInteger3 >> 1;
		var random      = new Random();
		for (var i = 0; i < confidence; i++)
		{
			bigInteger2.FillTestBase(num, random);
			var bigInteger4 = bigInteger2.Gcd(bigInteger);
			if (bigInteger4.dataLength == 1 && bigInteger4.m_data[0] != 1)
			{
				return false;
			}
			var bigInteger5 = bigInteger2.ModPow(exp, bigInteger);
			if (bigInteger5 == bigInteger3)
			{
				bigInteger5 = -1;
			}
			BigInteger bigInteger6 = Jacobi(bigInteger2, bigInteger);
			if (bigInteger5 != bigInteger6)
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// 确定一个数字是否可能是素数，使用拉宾-米勒的测试
	/// </summary>
	/// <param name="confidence">置信度，表示随机选择的基数数量</param>
	/// <returns>如果数字可能是素数则返回 true，否则返回 false</returns>
	public bool IsProbablePrime(int confidence)
	{
		var bigInteger = IsNegative ? -this : this;
		if (bigInteger.HasSmallPrimeFactor()) return false;
		if (bigInteger.RabinMillerTest(confidence))
		{
			return true;
		}
		return false;
	}

	/// <summary>
	/// 按试除表排除含有较小素因子的候选数。
	/// </summary>
	/// <returns>试除表中存在小于当前数且能将其整除的素数时为真。</returns>
	private bool HasSmallPrimeFactor()
	{
		for (var i = 0; i < primesBelow2000.Length; i++)
		{
			BigInteger divisor = primesBelow2000[i];
			if (divisor >= this)
			{
				break;
			}
			if ((this % divisor).IntValue() == 0)
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// 确定这个 BigInteger 是否可能是素数
	/// </summary>
	/// <returns>如果是可能的素数则返回 true，否则返回 false</returns>
	public bool IsProbablePrime()
	{
		var bigInteger = IsNegative ? -this : this;
		if (bigInteger.TryClassifyPrime(out var result)) return result;
		if (bigInteger.HasSmallPrimeFactor()) return false;
		var bigInteger3 = bigInteger - new BigInteger(1L);
		var num         = bigInteger3.CountTrailingZeros();
		var exp         = bigInteger3 >> num;
		bigInteger.BitCount();
		var bigInteger4 = ((BigInteger)2).ModPow(exp, bigInteger);
		var flag        = false;
		if (bigInteger4.dataLength == 1 && bigInteger4.m_data[0] == 1)
		{
			flag = true;
		}
		var num3 = 0;
		while (!flag && num3 < num)
		{
			if (bigInteger4 == bigInteger3)
			{
				flag = true;
				break;
			}
			bigInteger4 = bigInteger4 * bigInteger4 % bigInteger;
			num3++;
		}
		if (flag)
		{
			flag = LucasStrongTestHelper(bigInteger);
		}
		return flag;
	}

	/// <summary>
	/// 生成一个可能是素数的正 BigInteger。
	/// </summary>
	/// <param name="bits">位数</param>
	/// <param name="confidence">置信度</param>
	/// <param name="rand">随机数生成器</param>
	/// <returns>生成的可能是素数的 BigInteger</returns>
	public static BigInteger GenPseudoPrime(int bits, int confidence, Random rand)
	{
		var bigInteger = new BigInteger();
		var flag       = false;
		while (!flag)
		{
			bigInteger.GenRandomBits(bits, rand);
			bigInteger.m_data[0] |= 1u;
			flag = bigInteger.IsProbablePrime(confidence);
		}
		return bigInteger;
	}

	/// <summary>
	/// 生成一个具有指定位数的随机数，使得 gcd(number, this) = 1
	/// </summary>
	/// <param name="bits">位数</param>
	/// <param name="rand">随机数生成器</param>
	/// <returns>生成的互质的 BigInteger</returns>
	public BigInteger GenCoPrime(int bits, Random rand)
	{
		var flag       = false;
		var bigInteger = new BigInteger();
		while (!flag)
		{
			bigInteger.GenRandomBits(bits, rand);
			var bigInteger2 = bigInteger.Gcd(this);
			if (bigInteger2.dataLength == 1 && bigInteger2.m_data[0] == 1)
			{
				flag = true;
			}
		}
		return bigInteger;
	}
}

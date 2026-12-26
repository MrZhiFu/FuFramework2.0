using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 大整数的加减、取反和乘法。
/// </summary>
public sealed partial class BigInteger
{
	/// <summary>
	/// 逐字相加并检查最高位的符号。
	/// </summary>
	/// <param name="bi1">左侧加数。</param>
	/// <param name="bi2">右侧加数。</param>
	/// <returns>两个大整数的和。</returns>
	public static BigInteger operator +(BigInteger bi1, BigInteger bi2)
	{
		var bigInteger        = new BigInteger();
		bigInteger.dataLength = ((bi1.dataLength > bi2.dataLength) ? bi1.dataLength : bi2.dataLength);
		var num               = 0L;
		for (var i = 0; i < bigInteger.dataLength; i++)
		{
			var num2             = (long)bi1.m_data[i] + (long)bi2.m_data[i] + num;
			num                  = num2 >> 32;
			bigInteger.m_data[i] = (uint)(num2 & 0xFFFFFFFFu);
		}
		if (num != 0L && bigInteger.dataLength < MAX_LENGTH)
		{
			bigInteger.m_data[bigInteger.dataLength] = (uint)num;
			bigInteger.dataLength++;
		}
		bigInteger.TrimHighZeros();
		var num3 = HIGH_WORD;
		if ((bi1.m_data[num3] & SIGN_MASK) == (bi2.m_data[num3] & SIGN_MASK) && (bigInteger.m_data[num3] & SIGN_MASK) != (bi1.m_data[num3] & SIGN_MASK))
		{
			throw new ArithmeticException();
		}
		return bigInteger;
	}

	/// <summary>
	/// 对当前值的副本加一。
	/// </summary>
	/// <param name="bi1">递增前的大整数。</param>
	/// <returns>递增后的大整数。</returns>
	public static BigInteger operator ++(BigInteger bi1)
	{
		var bigInteger = new BigInteger(bi1);
		var num        = 1L;
		var num2       = 0;
		while (num != 0L && num2 < MAX_LENGTH)
		{
			long num3 = bigInteger.m_data[num2];
			num3++;
			bigInteger.m_data[num2] = (uint)(num3 & 0xFFFFFFFFu);
			num                     = num3 >> 32;
			num2++;
		}
		if (num2 > bigInteger.dataLength)
		{
			bigInteger.dataLength = num2;
		}
		else
		{
			bigInteger.TrimHighZeros();
		}
		var num4 = HIGH_WORD;
		if ((bi1.m_data[num4] & SIGN_MASK) == 0 && (bigInteger.m_data[num4] & SIGN_MASK) != (bi1.m_data[num4] & SIGN_MASK))
		{
			throw new ArithmeticException("[BigInteger] 自增溢出。");
		}
		return bigInteger;
	}

	/// <summary>
	/// 逐字相减并传播借位。
	/// </summary>
	/// <param name="bi1">被减数。</param>
	/// <param name="bi2">减数。</param>
	/// <returns>两个大整数的差。</returns>
	public static BigInteger operator -(BigInteger bi1, BigInteger bi2)
	{
		var bigInteger        = new BigInteger();
		bigInteger.dataLength = ((bi1.dataLength > bi2.dataLength) ? bi1.dataLength : bi2.dataLength);
		var num               = 0L;
		for (var i = 0; i < bigInteger.dataLength; i++)
		{
			var num2             = (long)bi1.m_data[i] - (long)bi2.m_data[i] - num;
			bigInteger.m_data[i] = (uint)(num2 & 0xFFFFFFFFu);
			num                  = ((num2 >= 0) ? 0 : 1);
		}
		if (num != 0L)
		{
			for (var j = bigInteger.dataLength; j < MAX_LENGTH; j++)
			{
				bigInteger.m_data[j] = uint.MaxValue;
			}
			bigInteger.dataLength = MAX_LENGTH;
		}
		bigInteger.TrimHighZeros();
		var num3 = HIGH_WORD;
		if ((bi1.m_data[num3] & SIGN_MASK) != (bi2.m_data[num3] & SIGN_MASK) && (bigInteger.m_data[num3] & SIGN_MASK) != (bi1.m_data[num3] & SIGN_MASK))
		{
			throw new ArithmeticException();
		}
		return bigInteger;
	}

	/// <summary>
	/// 对当前值的副本减一。
	/// </summary>
	/// <param name="bi1">递减前的大整数。</param>
	/// <returns>递减后的大整数。</returns>
	public static BigInteger operator --(BigInteger bi1)
	{
		var bigInteger = new BigInteger(bi1);
		var flag       = true;
		var num        = 0;
		while (flag && num < MAX_LENGTH)
		{
			long num2 = bigInteger.m_data[num];
			num2--;
			bigInteger.m_data[num] = (uint)(num2 & 0xFFFFFFFFu);
			if (num2 >= 0)
			{
				flag = false;
			}
			num++;
		}
		if (num > bigInteger.dataLength)
		{
			bigInteger.dataLength = num;
		}
		bigInteger.TrimHighZeros();
		var num3 = HIGH_WORD;
		if ((bi1.m_data[num3] & SIGN_MASK) != 0 && (bigInteger.m_data[num3] & SIGN_MASK) != (bi1.m_data[num3] & SIGN_MASK))
		{
			throw new ArithmeticException("[BigInteger] 自减下溢。");
		}
		return bigInteger;
	}

	/// <summary>
	/// 分开处理两个因数的符号和各字的乘积。
	/// </summary>
	/// <param name="bi1">左侧因数。</param>
	/// <param name="bi2">右侧因数。</param>
	/// <returns>恢复符号后的乘积。</returns>
	public static BigInteger operator *(BigInteger bi1, BigInteger bi2)
	{
		var leftNegative  = bi1.IsNegative;
		var rightNegative = false;
		try
		{
			if (leftNegative)
			{
				bi1 = -bi1;
			}
			rightNegative = bi2.IsNegative;
			if (rightNegative)
			{
				bi2 = -bi2;
			}
		}
		catch (ArithmeticException)
		{
			// 最小负值无法取正，仍用原始位模式相乘，最后检查结果是否可表示。
		}

		var product = new BigInteger();
		try
		{
			MultiplyWords(bi1, bi2, product);
		}
		catch (IndexOutOfRangeException)
		{
			throw new ArithmeticException("[BigInteger] 乘法溢出。");
		}
		product.dataLength = System.Math.Min(bi1.dataLength + bi2.dataLength, MAX_LENGTH);
		product.TrimHighZeros();
		var negative = leftNegative != rightNegative;
		if (product.IsNegative)
		{
			if (negative && product.IsMinimumValue()) return product;
			throw new ArithmeticException("[BigInteger] 乘法溢出。");
		}

		return negative ? -product : product;
	}

	/// <summary>
	/// 最高字的符号位是否已置位。
	/// </summary>
	private bool IsNegative => (m_data[HIGH_WORD] & SIGN_MASK) != 0;

	/// <summary>
	/// 检查乘积是否只有符号位为一。
	/// </summary>
	/// <returns>该位模式能表示最小负值时为真。</returns>
	private bool IsMinimumValue()
	{
		if (m_data[HIGH_WORD] != SIGN_MASK) return false;
		for (var i = 0; i < dataLength - 1; i++)
		{
			if (m_data[i] != 0) return false;
		}

		return true;
	}

	/// <summary>
	/// 逐字累加两个因数的乘积及其进位。
	/// </summary>
	/// <param name="left">左侧因数的位模式。</param>
	/// <param name="right">右侧因数的位模式。</param>
	/// <param name="product">接收乘积的空对象。</param>
	private static void MultiplyWords(BigInteger left, BigInteger right, BigInteger product)
	{
		for (var i = 0; i < left.dataLength; i++)
		{
			if (left.m_data[i] != 0)
			{
				var carry  = 0uL;
				var column = 0;
				var index  = i;
				while (column < right.dataLength)
				{
					var sum               = (ulong)((long)left.m_data[i] * (long)right.m_data[column] + product.m_data[index]) + carry;
					product.m_data[index] = (uint)(sum & 0xFFFFFFFFu);
					carry                 = sum >> 32;
					column++;
					index++;
				}
				if (carry != 0L)
				{
					product.m_data[i + right.dataLength] = (uint)carry;
				}
			}
		}
	}

	/// <summary>
	/// 从有效字数中去掉多余的高位零，保留表示零所需的一个字。
	/// </summary>
	private void TrimHighZeros()
	{
		while (dataLength > 1 && m_data[dataLength - 1] == 0)
		{
			dataLength--;
		}
	}

	/// <summary>
	/// 重载取负运算符（2 的补码）。
	/// </summary>
	/// <param name="bi1">要取负的 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <returns>取负后的 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</returns>
	/// <exception cref="T:System.ArithmeticException">当取负溢出时引发。</exception>
	public static BigInteger operator -(BigInteger bi1)
	{
		if (bi1.dataLength == 1 && bi1.m_data[0] == 0)
		{
			return new BigInteger();
		}
		var bigInteger = new BigInteger(bi1);
		for (var i = 0; i < MAX_LENGTH; i++)
		{
			bigInteger.m_data[i] = ~bi1.m_data[i];
		}
		var num  = 1L;
		var num2 = 0;
		while (num != 0L && num2 < MAX_LENGTH)
		{
			long num3 = bigInteger.m_data[num2];
			num3++;
			bigInteger.m_data[num2] = (uint)(num3 & 0xFFFFFFFFu);
			num                     = num3 >> 32;
			num2++;
		}
		if ((bi1.m_data[HIGH_WORD] & SIGN_MASK) == (bigInteger.m_data[HIGH_WORD] & SIGN_MASK))
		{
			throw new ArithmeticException("[BigInteger] 取负溢出。");
		}
		bigInteger.dataLength = MAX_LENGTH;
		bigInteger.TrimHighZeros();
		return bigInteger;
	}
}

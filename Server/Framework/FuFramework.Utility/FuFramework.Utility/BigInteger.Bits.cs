// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 大整数的按位运算、移位和位数统计。
/// </summary>
public sealed partial class BigInteger
{
	/// <summary>
	/// 重载左移运算符。
	/// </summary>
	/// <param name="bi1">要左移的 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <param name="shiftVal">左移的位数。</param>
	/// <returns>左移后的 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</returns>
	public static BigInteger operator <<(BigInteger bi1, int shiftVal)
	{
		var bigInteger        = new BigInteger(bi1);
		bigInteger.dataLength = ShiftLeft(bigInteger.m_data, shiftVal);
		return bigInteger;
	}

	/// <summary>
	/// 将缓冲区中的位左移指定的位数。
	/// </summary>
	/// <param name="buffer">要左移的缓冲区。</param>
	/// <param name="shiftVal">左移的位数。</param>
	/// <returns>左移后的缓冲区长度。</returns>
	private static int ShiftLeft(uint[] buffer, int shiftVal)
	{
		var num  = 32;
		var num2 = buffer.Length;
		while (num2 > 1 && buffer[num2 - 1] == 0)
		{
			num2--;
		}
		for (var num3 = shiftVal; num3 > 0; num3 -= num)
		{
			if (num3 < num)
			{
				num = num3;
			}
			var num4 = 0uL;
			for (var i = 0; i < num2; i++)
			{
				var num5 = (ulong)buffer[i] << num;
				num5 |= num4;
				buffer[i] = (uint)(num5 & 0xFFFFFFFFu);
				num4      = num5 >> 32;
			}
			if (num4 != 0L && num2 + 1 <= buffer.Length)
			{
				buffer[num2] = (uint)num4;
				num2++;
			}
		}
		return num2;
	}

	/// <summary>
	/// 重载右移运算符。
	/// </summary>
	/// <param name="bi1">要右移的 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <param name="shiftVal">右移的位数。</param>
	/// <returns>右移后的 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</returns>
	public static BigInteger operator >>(BigInteger bi1, int shiftVal)
	{
		var bigInteger        = new BigInteger(bi1);
		bigInteger.dataLength = ShiftRight(bigInteger.m_data, shiftVal);
		if (bi1.IsNegative)
		{
			for (var num = HIGH_WORD; num >= bigInteger.dataLength; num--)
			{
				bigInteger.m_data[num] = uint.MaxValue;
			}
			var num2 = SIGN_MASK;
			for (var i = 0; i < 32; i++)
			{
				if ((bigInteger.m_data[bigInteger.dataLength - 1] & num2) != 0)
				{
					break;
				}
				bigInteger.m_data[bigInteger.dataLength - 1] |= num2;
				num2 >>= 1;
			}
			bigInteger.dataLength = MAX_LENGTH;
		}
		return bigInteger;
	}

	/// <summary>
	/// 将缓冲区中的位右移指定的位数。
	/// </summary>
	/// <param name="buffer">要右移的缓冲区。</param>
	/// <param name="shiftVal">右移的位数。</param>
	/// <returns>右移后的缓冲区长度。</returns>
	private static int ShiftRight(uint[] buffer, int shiftVal)
	{
		var num  = 32;
		var num2 = 0;
		var num3 = buffer.Length;
		while (num3 > 1 && buffer[num3 - 1] == 0)
		{
			num3--;
		}
		for (var num4 = shiftVal; num4 > 0; num4 -= num)
		{
			if (num4 < num)
			{
				num  = num4;
				num2 = 32 - num;
			}
			var num5 = 0uL;
			for (var num6 = num3 - 1; num6 >= 0; num6--)
			{
				var num7 = (ulong)buffer[num6] >> num;
				num7 |= num5;
				num5         = (ulong)buffer[num6] << num2;
				buffer[num6] = (uint)num7;
			}
		}
		while (num3 > 1 && buffer[num3 - 1] == 0)
		{
			num3--;
		}
		return num3;
	}

	/// <summary>
	/// 重载按位取反运算符（1 的补码）。
	/// </summary>
	/// <param name="bi1">要取反的 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <returns>取反后的 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</returns>
	public static BigInteger operator ~(BigInteger bi1)
	{
		var bigInteger = new BigInteger(bi1);
		for (var i = 0; i < MAX_LENGTH; i++)
		{
			bigInteger.m_data[i] = ~bi1.m_data[i];
		}
		bigInteger.dataLength = MAX_LENGTH;
		bigInteger.TrimHighZeros();
		return bigInteger;
	}

	/// <summary>
	/// 重载按位与运算符
	/// </summary>
	/// <param name="bi1">第一个操作数</param>
	/// <param name="bi2">第二个操作数</param>
	/// <returns>返回按位与的结果</returns>
	public static BigInteger operator &(BigInteger bi1, BigInteger bi2)
	{
		var bigInteger = new BigInteger();
		var num        = ((bi1.dataLength > bi2.dataLength) ? bi1.dataLength : bi2.dataLength);
		for (var i = 0; i < num; i++)
		{
			var num2             = bi1.m_data[i] & bi2.m_data[i];
			bigInteger.m_data[i] = num2;
		}
		bigInteger.dataLength = MAX_LENGTH;
		bigInteger.TrimHighZeros();
		return bigInteger;
	}

	/// <summary>
	/// 重载按位或运算符
	/// </summary>
	/// <param name="bi1">第一个操作数</param>
	/// <param name="bi2">第二个操作数</param>
	/// <returns>返回按位或的结果</returns>
	public static BigInteger operator |(BigInteger bi1, BigInteger bi2)
	{
		var bigInteger = new BigInteger();
		var num        = ((bi1.dataLength > bi2.dataLength) ? bi1.dataLength : bi2.dataLength);
		for (var i = 0; i < num; i++)
		{
			var num2             = bi1.m_data[i] | bi2.m_data[i];
			bigInteger.m_data[i] = num2;
		}
		bigInteger.dataLength = MAX_LENGTH;
		bigInteger.TrimHighZeros();
		return bigInteger;
	}

	/// <summary>
	/// 重载按位异或运算符
	/// </summary>
	/// <param name="bi1">第一个操作数</param>
	/// <param name="bi2">第二个操作数</param>
	/// <returns>返回按位异或的结果</returns>
	public static BigInteger operator ^(BigInteger bi1, BigInteger bi2)
	{
		var bigInteger = new BigInteger();
		var num        = ((bi1.dataLength > bi2.dataLength) ? bi1.dataLength : bi2.dataLength);
		for (var i = 0; i < num; i++)
		{
			var num2             = bi1.m_data[i] ^ bi2.m_data[i];
			bigInteger.m_data[i] = num2;
		}
		bigInteger.dataLength = MAX_LENGTH;
		bigInteger.TrimHighZeros();
		return bigInteger;
	}

	/// <summary>
	/// 去掉高位的零字并计算有效位数。
	/// </summary>
	/// <returns>最高非零位的序号加一，数值为零时返回零。</returns>
	public int BitCount()
	{
		TrimHighZeros();
		var num  = m_data[dataLength - 1];
		var num2 = SIGN_MASK;
		var num3 = 32;
		while (num3 > 0 && (num & num2) == 0)
		{
			num3--;
			num2 >>= 1;
		}
		return num3 + (dataLength - 1 << 5);
	}

	/// <summary>
	/// 从低位查找第一个非零位。
	/// </summary>
	/// <returns>最低位起连续零位的个数。</returns>
	private int CountTrailingZeros()
	{
		var count = 0;
		for (var i = 0; i < dataLength; i++)
		{
			var word = m_data[i];
			if (word != 0) return count + System.Numerics.BitOperations.TrailingZeroCount(word);
			count += 32;
		}

		return count;
	}

	/// <summary>
	/// 将指定的位的值设置为 1。最低有效位位置为 0。
	/// </summary>
	/// <param name="bitNum">位编号</param>
	public void SetBit(uint bitNum)
	{
		var num  = bitNum >> 5;
		var b    = (byte)(bitNum & 0x1F);
		var num2 = (uint)(1 << (int)b);
		m_data[num] |= num2;
		if (num >= dataLength)
		{
			dataLength = (int)(num + 1);
		}
	}

	/// <summary>
	/// 将指定的位的值设置为 0。最低有效位位置为 0。
	/// </summary>
	/// <param name="bitNum">位编号</param>
	public void UnsetBit(uint bitNum)
	{
		var num = bitNum >> 5;
		if (num < dataLength)
		{
			var b    = (byte)(bitNum & 0x1F);
			var num2 = (uint)(1 << (int)b);
			var num3 = 0xFFFFFFFFu ^ num2;
			m_data[num] &= num3;
			if (dataLength > 1 && m_data[dataLength - 1] == 0)
			{
				dataLength--;
			}
		}
	}
}

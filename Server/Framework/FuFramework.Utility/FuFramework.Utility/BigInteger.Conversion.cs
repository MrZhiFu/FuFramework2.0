using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 大整数与内置数值、文本、字节数组的转换。
/// </summary>
public sealed partial class BigInteger
{
	/// <summary>
	/// 将 <see cref="T:System.Int64" /> 类型的值隐式转换为 <see cref="T:FuFramework.Utility.BigInteger" />。
	/// </summary>
	/// <param name="value">要转换的 <see cref="T:System.Int64" /> 值。</param>
	/// <returns>转换后的 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</returns>
	public static implicit operator BigInteger(long value)
	{
		return new BigInteger(value);
	}

	/// <summary>
	/// 将 <see cref="T:System.UInt64" /> 类型的值隐式转换为 <see cref="T:FuFramework.Utility.BigInteger" />。
	/// </summary>
	/// <param name="value">要转换的 <see cref="T:System.UInt64" /> 值。</param>
	/// <returns>转换后的 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</returns>
	public static implicit operator BigInteger(ulong value)
	{
		return new BigInteger(value);
	}

	/// <summary>
	/// 将 <see cref="T:System.Int32" /> 类型的值隐式转换为 <see cref="T:FuFramework.Utility.BigInteger" />。
	/// </summary>
	/// <param name="value">要转换的 <see cref="T:System.Int32" /> 值。</param>
	/// <returns>转换后的 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</returns>
	public static implicit operator BigInteger(int value)
	{
		return new BigInteger(value);
	}

	/// <summary>
	/// 将 <see cref="T:System.UInt32" /> 类型的值隐式转换为 <see cref="T:FuFramework.Utility.BigInteger" />。
	/// </summary>
	/// <param name="value">要转换的 <see cref="T:System.UInt32" /> 值。</param>
	/// <returns>转换后的 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</returns>
	public static implicit operator BigInteger(uint value)
	{
		return new BigInteger((ulong)value);
	}

	/// <summary>
	/// 返回表示当前 BigInteger 的十进制字符串
	/// </summary>
	/// <returns>返回十进制字符串</returns>
	public override string ToString()
	{
		return ToString(10);
	}

	/// <summary>
	/// 返回表示当前 BigInteger 在指定基数下的字符串
	/// </summary>
	/// <param name="radix">基数，范围在 2 到 36 之间</param>
	/// <returns>返回指定基数的字符串表示</returns>
	/// <exception cref="T:System.ArgumentException">当基数不在有效范围内时抛出异常</exception>
	public string ToString(int radix)
	{
		if (radix < 2 || radix > 36)
		{
			throw new ArgumentException("[BigInteger] 进制必须在 2 到 36 之间。");
		}
		var text       = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
		var text2      = "";
		var bigInteger = this;
		var flag       = false;
		if (bigInteger.IsNegative)
		{
			flag = true;
			try
			{
				bigInteger = -bigInteger;
			}
			catch (ArithmeticException)
			{
				// 最小负值没有对应正值，保留原始位模式逐字转换。
			}
		}
		var bigInteger2 = new BigInteger();
		var bigInteger3 = new BigInteger();
		var bi          = new BigInteger(radix);
		if (bigInteger.dataLength == 1 && bigInteger.m_data[0] == 0)
		{
			text2 = "0";
		}
		else
		{
			while (bigInteger.dataLength > 1 || (bigInteger.dataLength == 1 && bigInteger.m_data[0] != 0))
			{
				SingleByteDivide(bigInteger, bi, bigInteger2, bigInteger3);
				text2      = ((bigInteger3.m_data[0] >= 10) ? (text[(int)(bigInteger3.m_data[0] - 10)] + text2) : (bigInteger3.m_data[0] + text2));
				bigInteger = bigInteger2;
			}
			if (flag)
			{
				text2 = "-" + text2;
			}
		}
		return text2;
	}

	/// <summary>
	/// 返回表示 BigInteger 内容的十六进制字符串
	/// </summary>
	/// <returns>返回十六进制字符串</returns>
	public string ToHexString()
	{
		var text = m_data[dataLength - 1].ToString("X");
		for (var num = dataLength - 2; num >= 0; num--)
		{
			text += m_data[num].ToString("X8");
		}
		return text;
	}

	/// <summary>
	/// 返回 BigInteger 的最低 4 个字节作为 int。
	/// </summary>
	/// <returns>最低 4 个字节的整数值</returns>
	public int IntValue()
	{
		return (int)m_data[0];
	}

	/// <summary>
	/// 返回 BigInteger 的最低 8 个字节作为 long。
	/// </summary>
	/// <returns>最低 8 个字节的长整型值</returns>
	public long LongValue()
	{
		return (long)((ulong)m_data[1] << 32 | m_data[0]);
	}

	/// <summary>
	/// 返回 BigInteger 的字节数组。最低索引包含 MSB。
	/// </summary>
	/// <returns>字节数组</returns>
	public byte[] GetBytes()
	{
		var num  = BitCount();
		var num2 = num >> 3;
		if ((num & 7) != 0)
		{
			num2++;
		}
		var array = new byte[num2];
		var num3  = 0;
		var num4  = m_data[dataLength - 1];
		uint num5;
		if ((num5 = (num4 >> 24) & 0xFF) != 0)
		{
			array[num3++] = (byte)num5;
		}
		if ((num5 = (num4 >> 16) & 0xFF) != 0)
		{
			array[num3++] = (byte)num5;
		}
		if ((num5 = (num4 >> 8) & 0xFF) != 0)
		{
			array[num3++] = (byte)num5;
		}
		if ((num5 = num4 & 0xFF) != 0)
		{
			array[num3++] = (byte)num5;
		}
		var num6 = dataLength - 2;
		while (num6 >= 0)
		{
			num4 = m_data[num6];
			array[num3 + 3] = (byte)(num4 & 0xFF);
			num4 >>= 8;
			array[num3 + 2] = (byte)(num4 & 0xFF);
			num4 >>= 8;
			array[num3 + 1] = (byte)(num4 & 0xFF);
			num4 >>= 8;
			array[num3] = (byte)(num4 & 0xFF);
			num6--;
			num3 += 4;
		}
		return array;
	}
}

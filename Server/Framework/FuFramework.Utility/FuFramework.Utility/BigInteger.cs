using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 使用固定容量的 32 位字数组保存有符号大整数。
/// </summary>
public sealed partial class BigInteger
{
	/// <summary>
	/// 从低位到高位存放补码，最高字的最高位为符号位。
	/// </summary>
	private readonly uint[] m_data;

	/// <summary>
	/// 当前参与运算的 32 位字数，零也占一个字。
	/// </summary>
	public int dataLength;

	/// <summary>
	/// 初始化一个新的 BigInteger 实例，默认值为 0。
	/// </summary>
	public BigInteger()
	{
		m_data     = new uint[MAX_LENGTH];
		dataLength = 1;
	}

	/// <summary>
	/// 使用指定的 long 值初始化一个新的 BigInteger 实例。
	/// </summary>
	/// <param name="value">要初始化的 long 值。</param>
	/// <exception cref="T:System.ArithmeticException">当发生溢出或下溢时引发。</exception>
	public BigInteger(long value)
	{
		m_data     = new uint[MAX_LENGTH];
		var num    = value;
		dataLength = 0;
		while (value != 0L && dataLength < MAX_LENGTH)
		{
			m_data[dataLength] = (uint)(value & 0xFFFFFFFFu);
			value >>= 32;
			dataLength++;
		}
		if (num > 0)
		{
			if (value != 0L || (m_data[HIGH_WORD] & SIGN_MASK) != 0)
			{
				throw new ArithmeticException("[BigInteger] 构造函数中的正溢出。");
			}
		}
		else if (num < 0 && (value != -1 || (m_data[dataLength - 1] & SIGN_MASK) == 0))
		{
			throw new ArithmeticException("[BigInteger] 构造函数中的负下溢。");
		}
		if (dataLength == 0)
		{
			dataLength = 1;
		}
	}

	/// <summary>
	/// 使用指定的 ulong 值初始化一个新的 BigInteger 实例。
	/// </summary>
	/// <param name="value">要初始化的 ulong 值。</param>
	/// <exception cref="T:System.ArithmeticException">当发生溢出时引发。</exception>
	public BigInteger(ulong value)
	{
		m_data     = new uint[MAX_LENGTH];
		dataLength = 0;
		while (value != 0L && dataLength < MAX_LENGTH)
		{
			m_data[dataLength] = (uint)(value & 0xFFFFFFFFu);
			value >>= 32;
			dataLength++;
		}
		if (value != 0L || (m_data[HIGH_WORD] & SIGN_MASK) != 0)
		{
			throw new ArithmeticException("[BigInteger] 构造函数中的正溢出。");
		}
		if (dataLength == 0)
		{
			dataLength = 1;
		}
	}

	/// <summary>
	/// 使用指定的 BigInteger 实例初始化一个新的 BigInteger 实例。
	/// </summary>
	/// <param name="bi">要复制的 BigInteger 实例。</param>
	public BigInteger(BigInteger bi)
	{
		m_data     = new uint[MAX_LENGTH];
		dataLength = bi.dataLength;
		for (var i = 0; i < dataLength; i++)
		{
			m_data[i] = bi.m_data[i];
		}
	}

	/// <summary>
	/// 按指定进制读取可带负号的整数。
	/// </summary>
	/// <param name="value">待解析的文本，字母表示十及以上的数位。</param>
	/// <param name="radix">每个数位的进制，默认十进制。</param>
	public BigInteger(string value, int radix = 10)
	{
		var bigInteger  = new BigInteger(1L);
		var bigInteger2 = new BigInteger();
		value           = value.ToUpper().Trim();
		var num         = 0;
		if (value[0] == '-')
		{
			num = 1;
		}
		for (var num2 = value.Length - 1; num2 >= num; num2--)
		{
			int num3 = value[num2];
			num3     = ((num3 >= 48 && num3 <= 57) ? (num3 - 48) : ((num3 < 65 || num3 > 90) ? 9999999 : (num3 - 65 + 10)));
			if (num3 >= radix)
			{
				throw new ArithmeticException("[BigInteger] 构造函数中的无效字符串。");
			}
			if (value[0] == '-')
			{
				num3 = -num3;
			}
			bigInteger2 += bigInteger * num3;
			if (num2 - 1 >= num)
			{
				bigInteger *= (BigInteger)radix;
			}
		}
		if (value[0] == '-')
		{
			if ((bigInteger2.m_data[HIGH_WORD] & SIGN_MASK) == 0)
			{
				throw new ArithmeticException("[BigInteger] 构造函数中的负溢出。");
			}
		}
		else if (bigInteger2.IsNegative)
		{
			throw new ArithmeticException("[BigInteger] 构造函数中的正溢出。");
		}
		m_data = new uint[MAX_LENGTH];
		for (var i = 0; i < bigInteger2.dataLength; i++)
		{
			m_data[i] = bigInteger2.m_data[i];
		}
		dataLength = bigInteger2.dataLength;
	}

	/// <summary>
	/// 从高位在前的字节序列创建大整数。
	/// </summary>
	/// <param name="inData">最高有效字节在首位的数组。</param>
	public BigInteger(byte[] inData)
	{
		dataLength = inData.Length >> 2;
		var num    = inData.Length & 3;
		if (num != 0)
		{
			dataLength++;
		}
		if (dataLength > MAX_LENGTH)
		{
			throw new ArithmeticException("[BigInteger] 构造函数中的字节溢出。");
		}
		m_data   = new uint[MAX_LENGTH];
		var num2 = inData.Length - 1;
		var num3 = 0;
		while (num2 >= 3)
		{
			m_data[num3] = (uint)((inData[num2 - 3] << 24) + (inData[num2 - 2] << 16) + (inData[num2 - 1] << 8) + inData[num2]);
			num2 -= 4;
			num3++;
		}
		switch (num)
		{
		case 1:
			m_data[dataLength - 1] = inData[0];
			break;
		case 2:
			m_data[dataLength - 1] = (uint)((inData[0] << 8) + inData[1]);
			break;
		case 3:
			m_data[dataLength - 1] = (uint)((inData[0] << 16) + (inData[1] << 8) + inData[2]);
			break;
		}
		while (dataLength > 1 && m_data[dataLength - 1] == 0)
		{
			dataLength--;
		}
	}

	/// <summary>
	/// 按大端顺序读取数组开头的指定字节数。
	/// </summary>
	/// <param name="inData">最高有效字节在首位的数组。</param>
	/// <param name="inLen">从数组开头读取的字节数。</param>
	public BigInteger(byte[] inData, int inLen)
	{
		dataLength = inLen >> 2;
		var num    = inLen & 3;
		if (num != 0)
		{
			dataLength++;
		}
		if (dataLength > MAX_LENGTH || inLen > inData.Length)
		{
			throw new ArithmeticException("[BigInteger] 构造函数中的字节溢出。");
		}
		m_data   = new uint[MAX_LENGTH];
		var num2 = inLen - 1;
		var num3 = 0;
		while (num2 >= 3)
		{
			m_data[num3] = (uint)((inData[num2 - 3] << 24) + (inData[num2 - 2] << 16) + (inData[num2 - 1] << 8) + inData[num2]);
			num2 -= 4;
			num3++;
		}
		switch (num)
		{
		case 1:
			m_data[dataLength - 1] = inData[0];
			break;
		case 2:
			m_data[dataLength - 1] = (uint)((inData[0] << 8) + inData[1]);
			break;
		case 3:
			m_data[dataLength - 1] = (uint)((inData[0] << 16) + (inData[1] << 8) + inData[2]);
			break;
		}
		if (dataLength == 0)
		{
			dataLength = 1;
		}
		while (dataLength > 1 && m_data[dataLength - 1] == 0)
		{
			dataLength--;
		}
	}

	/// <summary>
	/// 将高位在前的无符号整数数组转为内部存储顺序。
	/// </summary>
	/// <param name="inData">最高有效字在首位的数组。</param>
	public BigInteger(uint[] inData)
	{
		dataLength = inData.Length;
		if (dataLength > MAX_LENGTH)
		{
			throw new ArithmeticException("[BigInteger] 构造函数中的字节溢出。");
		}
		m_data   = new uint[MAX_LENGTH];
		var num  = dataLength - 1;
		var num2 = 0;
		while (num >= 0)
		{
			m_data[num2] = inData[num];
			num--;
			num2++;
		}
		while (dataLength > 1 && m_data[dataLength - 1] == 0)
		{
			dataLength--;
		}
	}
}

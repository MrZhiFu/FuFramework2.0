// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 大整数的相等判断、大小比较和取绝对值。
/// </summary>
public sealed partial class BigInteger
{
	/// <summary>
	/// 比较两个大整数是否相等。
	/// </summary>
	/// <param name="bi1">第一个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <param name="bi2">第二个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <returns>如果两个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例相等，则返回 true；否则返回 false。</returns>
	public static bool operator ==(BigInteger bi1, BigInteger bi2)
	{
		return object.Equals(bi1, bi2);
	}

	/// <summary>
	/// 比较当前 <see cref="T:FuFramework.Utility.BigInteger" /> 实例与另一个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例的大小。
	/// </summary>
	/// <param name="other">要比较的另一个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <returns>如果当前实例大于 <paramref name="other" />，则返回 1；如果小于，则返回 -1；否则返回 0。</returns>
	public int CompareTo(BigInteger other)
	{
		if (this > other)
		{
			return 1;
		}
		if (this < other)
		{
			return -1;
		}
		return 0;
	}

	/// <summary>
	/// 比较两个大整数是否不相等。
	/// </summary>
	/// <param name="bi1">第一个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <param name="bi2">第二个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <returns>如果两个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例不相等，则返回 true；否则返回 false。</returns>
	public static bool operator !=(BigInteger bi1, BigInteger bi2)
	{
		return !(bi1 == bi2);
	}

	/// <summary>
	/// 判断对象是否表示相同的大整数。
	/// </summary>
	/// <param name="o">待比较的对象。</param>
	/// <returns>有效字数和各字内容都相等时为真。</returns>
	public override bool Equals(object o)
	{
		if (o is not BigInteger bigInteger || dataLength != bigInteger.dataLength)
		{
			return false;
		}
		for (var i = 0; i < dataLength; i++)
		{
			if (m_data[i] != bigInteger.m_data[i])
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// 作为默认哈希函数。
	/// </summary>
	/// <returns>当前对象的哈希代码。</returns>
	public override int GetHashCode()
	{
		return ToString().GetHashCode();
	}

	/// <summary>
	/// 重载大于运算符。
	/// </summary>
	/// <param name="bi1">第一个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <param name="bi2">第二个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <returns>如果 <paramref name="bi1" /> 大于 <paramref name="bi2" />，则返回 true；否则返回 false。</returns>
	public static bool operator >(BigInteger bi1, BigInteger bi2)
	{
		if (bi1 is null) return false;
		if (bi2 is null) return true;

		var num = HIGH_WORD;
		if ((bi1.m_data[num] & SIGN_MASK) != 0 && (bi2.m_data[num] & SIGN_MASK) == 0)
		{
			return false;
		}
		if ((bi1.m_data[num] & SIGN_MASK) == 0 && (bi2.m_data[num] & SIGN_MASK) != 0)
		{
			return true;
		}
		num = ((bi1.dataLength > bi2.dataLength) ? bi1.dataLength : bi2.dataLength) - 1;
		while (num >= 0 && bi1.m_data[num] == bi2.m_data[num])
		{
			num--;
		}
		if (num >= 0)
		{
			if (bi1.m_data[num] > bi2.m_data[num])
			{
				return true;
			}
			return false;
		}
		return false;
	}

	/// <summary>
	/// 重载小于运算符。
	/// </summary>
	/// <param name="bi1">第一个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <param name="bi2">第二个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <returns>如果 <paramref name="bi1" /> 小于 <paramref name="bi2" />，则返回 true；否则返回 false。</returns>
	public static bool operator <(BigInteger bi1, BigInteger bi2)
	{
		return bi2 > bi1;
	}

	/// <summary>
	/// 重载大于等于运算符。
	/// </summary>
	/// <param name="bi1">第一个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <param name="bi2">第二个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <returns>如果 <paramref name="bi1" /> 大于或等于 <paramref name="bi2" />，则返回 true；否则返回 false。</returns>
	public static bool operator >=(BigInteger bi1, BigInteger bi2)
	{
		if (!(bi1 == bi2))
		{
			return bi1 > bi2;
		}
		return true;
	}

	/// <summary>
	/// 重载小于等于运算符。
	/// </summary>
	/// <param name="bi1">第一个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <param name="bi2">第二个 <see cref="T:FuFramework.Utility.BigInteger" /> 实例。</param>
	/// <returns>如果 <paramref name="bi1" /> 小于或等于 <paramref name="bi2" />，则返回 true；否则返回 false。</returns>
	public static bool operator <=(BigInteger bi1, BigInteger bi2)
	{
		if (!(bi1 == bi2))
		{
			return bi1 < bi2;
		}
		return true;
	}

	/// <summary>
	/// 返回当前对象和指定对象的较大值
	/// </summary>
	/// <param name="bi">要比较的对象</param>
	/// <returns>返回较大值</returns>
	public BigInteger max(BigInteger bi)
	{
		if (this > bi)
		{
			return new BigInteger(this);
		}
		return new BigInteger(bi);
	}

	/// <summary>
	/// 返回当前对象和指定对象的较小值
	/// </summary>
	/// <param name="bi">要比较的对象</param>
	/// <returns>返回较小值</returns>
	public BigInteger min(BigInteger bi)
	{
		if (this < bi)
		{
			return new BigInteger(this);
		}
		return new BigInteger(bi);
	}

	/// <summary>
	/// 返回当前对象的绝对值
	/// </summary>
	/// <returns>返回绝对值</returns>
	public BigInteger abs()
	{
		if ((m_data[HIGH_WORD] & SIGN_MASK) != 0)
		{
			return -this;
		}
		return new BigInteger(this);
	}
}

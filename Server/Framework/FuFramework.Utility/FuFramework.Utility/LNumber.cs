using System;
using FuFramework.Foundation.Logger;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 使用 14 位二进制小数的有符号定点数。
/// </summary>
public partial struct LNumber : IComparable<LNumber>, IEquatable<LNumber>
{
	/// <summary>
	/// 已按 2 的 14 次幂放大的有符号整数。
	/// </summary>
	public long Raw;

	/// <summary>
	/// 向上取整后的长整数。
	/// </summary>
	public long Ceiling => (Raw + FRACTION_MASK) >> FRACTION_BITS;

	/// <summary>
	/// 向下取整后的长整数。
	/// </summary>
	public long Floor => Raw >> FRACTION_BITS;

	/// <summary>
	/// 将整数和万分位小数组合为定点数。
	/// </summary>
	/// <param name="i">整数部分。</param>
	/// <param name="f">以万分之一为单位的小数部分，超出定点精度的部分截断。</param>
	/// <returns>两部分符号不同时为负数，否则为非负数。</returns>
	public static LNumber Create(long i, long f)
	{
		var sign = (i ^ f) >= 0 ? 1 : -1;
		if (i < 0)
		{
			i = -i;
		}
		if (f < 0)
		{
			f = -f;
		}

		var integer  = i << FRACTION_BITS;
		var fraction = (f << FRACTION_BITS) / (FMax + 1);
		return Create_Row(sign * (integer + fraction));
	}

	/// <summary>
	/// 使用已缩放的值构造定点数。
	/// </summary>
	/// <param name="i">包含 14 位小数的原始整数。</param>
	/// <returns>原始值与输入相同的定点数。</returns>
	public static LNumber Create_Row(long i)
	{
		return new LNumber { Raw = i };
	}

	/// <summary>
	/// 比较两数的原始值以确定顺序。
	/// </summary>
	/// <param name="other">与当前实例比较的定点数。</param>
	/// <returns>当前值较小、相等或较大时分别返回负数、零或正数。</returns>
	public int CompareTo(LNumber other)
	{
		return Raw.CompareTo(other.Raw);
	}

	/// <summary>
	/// 逐位比较两个定点数。
	/// </summary>
	/// <param name="other">与当前实例比较的定点数。</param>
	/// <returns>所有位都相同时为真。</returns>
	public bool Equals(LNumber other)
	{
		return Raw == other.Raw;
	}

	/// <summary>
	/// 比较对象的类型和定点数值。
	/// </summary>
	/// <param name="obj">待比较的对象。</param>
	/// <returns>对象为原始值相同的定点数时为真。</returns>
	public override bool Equals(object obj)
	{
		return obj is LNumber other && Equals(other);
	}

	/// <summary>
	/// 根据完整的原始值计算哈希码。
	/// </summary>
	/// <returns>用于哈希表查找的整数。</returns>
	public override int GetHashCode()
	{
		return Raw.GetHashCode();
	}

	/// <summary>
	/// 按当前区域设置保留四位十进制小数。
	/// </summary>
	/// <returns>保留四位小数的数字文本。</returns>
	public override string ToString()
	{
		return ((double)this).ToString("f4");
	}

	/// <summary>
	/// 按指定格式显示双精度近似值。
	/// </summary>
	/// <param name="str">数字格式字符串。</param>
	/// <returns>按格式生成的数字文本。</returns>
	public string ToString(string str)
	{
		return ((double)this).ToString(str);
	}

	/// <summary>
	/// 计算两个定点数的和。
	/// </summary>
	/// <param name="lhs">第一个加数。</param>
	/// <param name="rhs">第二个加数。</param>
	/// <returns>按原始值相加所得的定点数。</returns>
	public static LNumber operator +(LNumber lhs, LNumber rhs)
	{
		return Create_Row(lhs.Raw + rhs.Raw);
	}

	/// <summary>
	/// 计算两个定点数的差。
	/// </summary>
	/// <param name="lhs">被减数。</param>
	/// <param name="rhs">减数。</param>
	/// <returns>按原始值相减所得的定点数。</returns>
	public static LNumber operator -(LNumber lhs, LNumber rhs)
	{
		return Create_Row(lhs.Raw - rhs.Raw);
	}

	/// <summary>
	/// 乘积加半个最小步长后向下取整。
	/// </summary>
	/// <param name="lhs">第一个因数。</param>
	/// <param name="rhs">第二个因数。</param>
	/// <returns>保留 14 位小数的乘积，越界时截到长整数边界。</returns>
	public static LNumber operator *(LNumber lhs, LNumber rhs)
	{
		var result = default(LNumber);
		if (lhs.Raw > int.MaxValue || rhs.Raw > int.MaxValue || lhs.Raw < int.MinValue || rhs.Raw < int.MinValue)
		{
			BigInteger bigInteger  = lhs.Raw;
			BigInteger bigInteger2 = rhs.Raw;
			var bigInteger3        = bigInteger * bigInteger2 + (FRACTION_RANGE / 2) >> FRACTION_BITS;
			if (bigInteger3 > long.MinValue && bigInteger3 < long.MaxValue)
			{
				result.Raw = bigInteger3.LongValue();
			}
			else if ((lhs > 0 && rhs > 0) || (lhs < 0 && rhs < 0))
			{
				LogHelper.Error("LNumber*已越界>" + bigInteger3);
				result.Raw = long.MaxValue;
			}
			else
			{
				LogHelper.Error("LNumber*已越界>" + bigInteger3);
				result.Raw = long.MinValue;
			}
		}
		else
		{
			result.Raw = lhs.Raw * rhs.Raw + (FRACTION_RANGE / 2) >> FRACTION_BITS;
		}
		return result;
	}

	/// <summary>
	/// 定点除法。最接近的两个表示值等距时，取离零更远的一个。
	/// </summary>
	/// <param name="lhs">被除数。</param>
	/// <param name="rhs">除数，零除数沿用原约定返回零。</param>
	/// <returns>舍入后的定点商，超过原始值范围时取对应边界。</returns>
	public static LNumber operator /(LNumber lhs, LNumber rhs)
	{
		if (rhs.Raw == 0) return zero;

		// 先扩大位宽，避免放大被除数时丢失高位或符号。
		var numerator   = (Int128)lhs.Raw << FRACTION_BITS;
		var denominator = (Int128)rhs.Raw;
		var quotient    = numerator / denominator;
		var remainder   = numerator % denominator;
		if (Int128.Abs(remainder) * 2 >= Int128.Abs(denominator))
		{
			quotient += (numerator < 0) == (denominator < 0) ? 1 : -1;
		}

		return Create_Row((long)Int128.Clamp(quotient, long.MinValue, long.MaxValue));
	}

	/// <summary>
	/// 取定点数的相反数。
	/// </summary>
	/// <param name="x">待取反的定点数。</param>
	/// <returns>原始值取反后的定点数。</returns>
	public static LNumber operator -(LNumber x)
	{
		return Create_Row(-x.Raw);
	}

	/// <summary>
	/// 计算定点余数。
	/// </summary>
	/// <param name="lhs">被除数。</param>
	/// <param name="rhs">非零除数。</param>
	/// <returns>原始值取余后构成的定点数。</returns>
	public static LNumber operator %(LNumber lhs, LNumber rhs)
	{
		return Create_Row(lhs.Raw % rhs.Raw);
	}

	/// <summary>
	/// 比较两个定点数的原始值。
	/// </summary>
	/// <param name="lhs">左侧定点数。</param>
	/// <param name="rhs">右侧定点数。</param>
	/// <returns>左值小于右值时为真。</returns>
	public static bool operator <(LNumber lhs, LNumber rhs)
	{
		return lhs.Raw < rhs.Raw;
	}

	/// <summary>
	/// 比较两个定点数的原始值。
	/// </summary>
	/// <param name="lhs">左侧定点数。</param>
	/// <param name="rhs">右侧定点数。</param>
	/// <returns>左值小于或等于右值时为真。</returns>
	public static bool operator <=(LNumber lhs, LNumber rhs)
	{
		return lhs.Raw <= rhs.Raw;
	}

	/// <summary>
	/// 比较两个定点数的原始值。
	/// </summary>
	/// <param name="lhs">左侧定点数。</param>
	/// <param name="rhs">右侧定点数。</param>
	/// <returns>左值大于右值时为真。</returns>
	public static bool operator >(LNumber lhs, LNumber rhs)
	{
		return lhs.Raw > rhs.Raw;
	}

	/// <summary>
	/// 比较两个定点数的原始值。
	/// </summary>
	/// <param name="lhs">左侧定点数。</param>
	/// <param name="rhs">右侧定点数。</param>
	/// <returns>左值大于或等于右值时为真。</returns>
	public static bool operator >=(LNumber lhs, LNumber rhs)
	{
		return lhs.Raw >= rhs.Raw;
	}

	/// <summary>
	/// 比较两个定点数的原始值。
	/// </summary>
	/// <param name="lhs">左侧定点数。</param>
	/// <param name="rhs">右侧定点数。</param>
	/// <returns>左值等于右值时为真。</returns>
	public static bool operator ==(LNumber lhs, LNumber rhs)
	{
		return lhs.Raw == rhs.Raw;
	}

	/// <summary>
	/// 比较两个定点数的原始值。
	/// </summary>
	/// <param name="lhs">左侧定点数。</param>
	/// <param name="rhs">右侧定点数。</param>
	/// <returns>左值不等于右值时为真。</returns>
	public static bool operator !=(LNumber lhs, LNumber rhs)
	{
		return lhs.Raw != rhs.Raw;
	}

	/// <summary>
	/// 向零截断小数位。
	/// </summary>
	/// <param name="number">待转换的定点数。</param>
	/// <returns>去掉小数部分的长整数。</returns>
	public static explicit operator long(LNumber number)
	{
		if (number.Raw > 0)
		{
			return number.Raw >> FRACTION_BITS;
		}
		return number.Raw + FRACTION_MASK >> FRACTION_BITS;
	}

	/// <summary>
	/// 分别换算整数部分和小数部分。
	/// </summary>
	/// <param name="number">待转换的定点数。</param>
	/// <returns>合并后的双精度值。</returns>
	public static explicit operator double(LNumber number)
	{
		return (double)(number.Raw >> FRACTION_BITS) + (double)(number.Raw & FRACTION_MASK) / FRACTION_RANGE;
	}

	/// <summary>
	/// 将双精度结果转为单精度。
	/// </summary>
	/// <param name="number">待转换的定点数。</param>
	/// <returns>单精度近似值。</returns>
	public static implicit operator float(LNumber number)
	{
		return (float)(double)number;
	}

	/// <summary>
	/// 将整数换算为定点数。
	/// </summary>
	/// <param name="value">待转换的整数。</param>
	/// <returns>小数部分为零的定点数。</returns>
	public static implicit operator LNumber(long value)
	{
		return Create(value, 0L);
	}

	/// <summary>
	/// 将整数换算为定点数。
	/// </summary>
	/// <param name="value">待转换的整数。</param>
	/// <returns>小数部分为零的定点数。</returns>
	public static implicit operator LNumber(int value)
	{
		return Create(value, 0L);
	}
}

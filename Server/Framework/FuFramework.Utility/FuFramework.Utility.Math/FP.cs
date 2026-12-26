using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 有符号 Q31.32 定点数，整数和小数共用一个 64 位原始值。
/// </summary>
[Serializable]
public partial struct FP : IEquatable<FP>, IComparable<FP>
{
	/// <summary>
	/// 序列化时保存的有符号整数，低 32 位为小数部分。
	/// </summary>
	public long _serializedValue;

	/// <summary>
	/// 未去除小数位缩放的 64 位整数。
	/// </summary>
	public long RawValue => _serializedValue;

	/// <summary>
	/// 判断定点数的符号。
	/// </summary>
	/// <param name="value">待判断的数。</param>
	/// <returns>负数返回 -1，零返回 0，正数返回 1。</returns>
	public static int Sign(FP value)
	{
		if (value._serializedValue >= 0)
		{
			return (value._serializedValue > 0) ? 1 : 0;
		}
		return -1;
	}

	/// <summary>
	/// 求绝对值并处理无法直接取反的最小原始值。
	/// </summary>
	/// <param name="value">待求绝对值的数。</param>
	/// <returns>原始值为最小长整数时返回最大有限值，其余返回绝对值。</returns>
	public static FP Abs(FP value)
	{
		if (value._serializedValue == long.MinValue)
		{
			return MaxValue;
		}
		var num                 = value._serializedValue >> 63;
		var result              = default(FP);
		result._serializedValue = (value._serializedValue + num) ^ num;
		return result;
	}

	/// <summary>
	/// 直接用符号位求绝对值。
	/// </summary>
	/// <param name="value">原始值应避开最小长整数。</param>
	/// <returns>不检查取反溢出的绝对值。</returns>
	public static FP FastAbs(FP value)
	{
		var num                 = value._serializedValue >> 63;
		var result              = default(FP);
		result._serializedValue = (value._serializedValue + num) ^ num;
		return result;
	}

	/// <summary>
	/// 清除小数位并向下取整。
	/// </summary>
	/// <param name="value">待取整的定点数。</param>
	/// <returns>不大于输入的最大整数。</returns>
	public static FP Floor(FP value)
	{
		var result              = default(FP);
		result._serializedValue = value._serializedValue & -ONE;
		return result;
	}

	/// <summary>
	/// 将带小数的值向上取整。
	/// </summary>
	/// <param name="value">待取整的定点数。</param>
	/// <returns>不小于输入的最小整数。</returns>
	public static FP Ceiling(FP value)
	{
		if ((value._serializedValue & uint.MaxValue) == 0)
		{
			return value;
		}
		return Floor(value) + One;
	}

	/// <summary>
	/// 舍入到最近的整数，恰好居中时取偶数。
	/// </summary>
	/// <param name="value">待舍入的定点数。</param>
	/// <returns>舍入后的整数。</returns>
	public static FP Round(FP value)
	{
		var num = value._serializedValue & uint.MaxValue;
		var fP  = Floor(value);
		if (num < HALF)
		{
			return fP;
		}
		if (num > HALF)
		{
			return fP + One;
		}
		if ((fP._serializedValue & ONE) != 0L)
		{
			return fP + One;
		}
		return fP;
	}

	/// <summary>
	/// 比较两个定点数并取较大者。
	/// </summary>
	/// <param name="left">第一个候选值。</param>
	/// <param name="right">第二个候选值。</param>
	/// <returns>两个候选值的最大值。</returns>
	public static FP Max(FP left, FP right)
	{
		if (left._serializedValue <= right._serializedValue)
		{
			return right;
		}
		return left;
	}

	/// <summary>
	/// 比较两个定点数并取较小者。
	/// </summary>
	/// <param name="left">第一个候选值。</param>
	/// <param name="right">第二个候选值。</param>
	/// <returns>两个候选值的最小值。</returns>
	public static FP Min(FP left, FP right)
	{
		if (left._serializedValue <= right._serializedValue)
		{
			return left;
		}
		return right;
	}

	/// <summary>
	/// 将定点数限制在闭区间内。
	/// </summary>
	/// <param name="origin">待限制的值。</param>
	/// <param name="min">区间下界。</param>
	/// <param name="max">区间上界。</param>
	/// <returns>区间内保留原值，超出时取相应边界。</returns>
	public static FP Clamp(FP origin, FP min, FP max)
	{
		return Min(Max(origin, min), max);
	}

	/// <summary>
	/// 比较两个定点数的原始值。
	/// </summary>
	/// <param name="x">左侧定点数。</param>
	/// <param name="y">右侧定点数。</param>
	/// <returns>左值等于右值时为真。</returns>
	public static bool operator ==(FP x, FP y)
	{
		return x._serializedValue == y._serializedValue;
	}

	/// <summary>
	/// 比较两个定点数的原始值。
	/// </summary>
	/// <param name="x">左侧定点数。</param>
	/// <param name="y">右侧定点数。</param>
	/// <returns>左值不等于右值时为真。</returns>
	public static bool operator !=(FP x, FP y)
	{
		return x._serializedValue != y._serializedValue;
	}

	/// <summary>
	/// 比较两个定点数的原始值。
	/// </summary>
	/// <param name="x">左侧定点数。</param>
	/// <param name="y">右侧定点数。</param>
	/// <returns>左值大于右值时为真。</returns>
	public static bool operator >(FP x, FP y)
	{
		return x._serializedValue > y._serializedValue;
	}

	/// <summary>
	/// 比较两个定点数的原始值。
	/// </summary>
	/// <param name="x">左侧定点数。</param>
	/// <param name="y">右侧定点数。</param>
	/// <returns>左值小于右值时为真。</returns>
	public static bool operator <(FP x, FP y)
	{
		return x._serializedValue < y._serializedValue;
	}

	/// <summary>
	/// 比较两个定点数的原始值。
	/// </summary>
	/// <param name="x">左侧定点数。</param>
	/// <param name="y">右侧定点数。</param>
	/// <returns>左值大于或等于右值时为真。</returns>
	public static bool operator >=(FP x, FP y)
	{
		return x._serializedValue >= y._serializedValue;
	}

	/// <summary>
	/// 比较两个定点数的原始值。
	/// </summary>
	/// <param name="x">左侧定点数。</param>
	/// <param name="y">右侧定点数。</param>
	/// <returns>左值小于或等于右值时为真。</returns>
	public static bool operator <=(FP x, FP y)
	{
		return x._serializedValue <= y._serializedValue;
	}

	/// <summary>
	/// 将整数左移 32 位以留出小数位。
	/// </summary>
	/// <param name="value">待转换的整数。</param>
	/// <returns>具有相应整数部分的定点数。</returns>
	public static implicit operator FP(long value)
	{
		var result              = default(FP);
		result._serializedValue = value * ONE;
		return result;
	}

	/// <summary>
	/// 算术右移去除小数部分。
	/// </summary>
	/// <param name="value">待转换的定点数。</param>
	/// <returns>向下取整后的长整数。</returns>
	public static explicit operator long(FP value)
	{
		return value._serializedValue >> FRACTIONAL_PLACES;
	}

	/// <summary>
	/// 将原始值按小数位比例换算为单精度数。
	/// </summary>
	/// <param name="value">待转换的定点数。</param>
	/// <returns>单精度近似值。</returns>
	public static explicit operator float(FP value)
	{
		return (float)value._serializedValue / (float)ONE;
	}

	/// <summary>
	/// 将十进制数放大后截断为原始值。
	/// </summary>
	/// <param name="value">待转换的十进制数。</param>
	/// <returns>截断至定点精度的数值。</returns>
	public static explicit operator FP(decimal value)
	{
		var result              = default(FP);
		result._serializedValue = (long)(value * (decimal)ONE);
		return result;
	}

	/// <summary>
	/// 将整数左移 32 位以留出小数位。
	/// </summary>
	/// <param name="value">待转换的整数。</param>
	/// <returns>具有相应整数部分的定点数。</returns>
	public static implicit operator FP(int value)
	{
		var result              = default(FP);
		result._serializedValue = value * ONE;
		return result;
	}

	/// <summary>
	/// 将原始值换算成十进制数。
	/// </summary>
	/// <param name="value">待转换的定点数。</param>
	/// <returns>还原小数位比例后的十进制值。</returns>
	public static explicit operator decimal(FP value)
	{
		return (decimal)value._serializedValue / (decimal)ONE;
	}

	/// <summary>
	/// 按单精度读取当前定点数。
	/// </summary>
	/// <returns>单精度近似值。</returns>
	public float AsFloat()
	{
		return (float)this;
	}

	/// <summary>
	/// 取出有符号整数部分。
	/// </summary>
	/// <returns>向下取整后的 32 位整数。</returns>
	public int AsInt()
	{
		return (int)(long)this;
	}

	/// <summary>
	/// 将整数部分解释为无符号数。
	/// </summary>
	/// <returns>向下取整后转成的 32 位无符号整数。</returns>
	public uint AsUInt()
	{
		return (uint)(long)this;
	}

	/// <summary>
	/// 以长整数读取整数部分。
	/// </summary>
	/// <returns>向下取整后的长整数。</returns>
	public long AsLong()
	{
		return (long)this;
	}

	/// <summary>
	/// 将单精度结果提升为双精度。
	/// </summary>
	/// <returns>由单精度数转换得到的双精度值。</returns>
	public double AsDouble()
	{
		return (float)this;
	}

	/// <summary>
	/// 按十进制读取当前定点数。
	/// </summary>
	/// <returns>还原小数位比例后的十进制值。</returns>
	public decimal AsDecimal()
	{
		return (decimal)this;
	}

	/// <summary>
	/// 读取定点数的单精度近似值。
	/// </summary>
	/// <param name="value">待转换的定点数。</param>
	/// <returns>对应的单精度数。</returns>
	public static float ToFloat(FP value)
	{
		return (float)value;
	}

	/// <summary>
	/// 取出定点数的有符号整数部分。
	/// </summary>
	/// <param name="value">待转换的定点数。</param>
	/// <returns>向下取整后的 32 位整数。</returns>
	public static int ToInt(FP value)
	{
		return (int)(long)value;
	}

	/// <summary>
	/// 将定点数的整数部分转为无符号数。
	/// </summary>
	/// <param name="value">待转换的定点数。</param>
	/// <returns>向下取整后转成的 32 位无符号整数。</returns>
	public static uint ToUInt(FP value)
	{
		return (uint)(long)value;
	}

	/// <summary>
	/// 检查原始值是否为无穷标记。
	/// </summary>
	/// <param name="value">待判断的定点数。</param>
	/// <returns>正无穷或负无穷时为真。</returns>
	public static bool IsInfinity(FP value)
	{
		if (!(value == NegativeInfinity))
		{
			return value == PositiveInfinity;
		}
		return true;
	}

	/// <summary>
	/// 检查原始值是否为非数标记。
	/// </summary>
	/// <param name="value">待判断的定点数。</param>
	/// <returns>与非数标记一致时为真。</returns>
	public static bool IsNaN(FP value)
	{
		return value == NaN;
	}

	/// <summary>
	/// 比较对象的类型与原始值。
	/// </summary>
	/// <param name="obj">待比较的对象。</param>
	/// <returns>对象为原始值相同的定点数时为真。</returns>
	public override bool Equals(object obj)
	{
		if (obj is FP)
		{
			return ((FP)obj)._serializedValue == _serializedValue;
		}
		return false;
	}

	/// <summary>
	/// 从原始值计算哈希码。
	/// </summary>
	/// <returns>用于哈希表查找的整数。</returns>
	public override int GetHashCode()
	{
		return _serializedValue.GetHashCode();
	}

	/// <summary>
	/// 按完整原始值判断定点数是否相等。
	/// </summary>
	/// <param name="other">另一个定点数。</param>
	/// <returns>整数位和小数位都相同时为真。</returns>
	public bool Equals(FP other)
	{
		return _serializedValue == other._serializedValue;
	}

	/// <summary>
	/// 比较两个定点数的原始值。
	/// </summary>
	/// <param name="other">要与当前值比较的定点数。</param>
	/// <returns>当前值较小、相等或较大时分别返回负数、零或正数。</returns>
	public int CompareTo(FP other)
	{
		return _serializedValue.CompareTo(other._serializedValue);
	}

	/// <summary>
	/// 按当前区域设置显示单精度近似值。
	/// </summary>
	/// <returns>格式化后的数字文本。</returns>
	public override string ToString()
	{
		return ((float)this).ToString();
	}

	/// <summary>
	/// 按给定区域设置显示单精度近似值。
	/// </summary>
	/// <param name="provider">提供数字和小数分隔符的格式信息。</param>
	/// <returns>符合该区域设置的数字文本。</returns>
	public string ToString(IFormatProvider provider)
	{
		return ((float)this).ToString(provider);
	}

	/// <summary>
	/// 按指定数字格式显示单精度近似值。
	/// </summary>
	/// <param name="format">单精度数值格式字符串。</param>
	/// <returns>按格式生成的数字文本。</returns>
	public string ToString(string format)
	{
		return ((float)this).ToString(format);
	}

	/// <summary>
	/// 从序列化值恢复定点数，不再缩放。
	/// </summary>
	/// <param name="rawValue">包含 32 位小数的原始整数。</param>
	/// <returns>具有指定原始值的定点数。</returns>
	public static FP FromRaw(long rawValue)
	{
		return new FP(rawValue);
	}

	/// <summary>
	/// 直接保存已缩放的原始整数。
	/// </summary>
	/// <param name="rawValue">包含 32 位小数的原始整数。</param>
	private FP(long rawValue)
	{
		_serializedValue = rawValue;
	}

	/// <summary>
	/// 从整数构造小数部分为零的定点数。
	/// </summary>
	/// <param name="value">待放大的整数。</param>
	public FP(int value)
	{
		_serializedValue = value * ONE;
	}
}

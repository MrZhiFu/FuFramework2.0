using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 校验对象引用和整数的开区间范围。
/// </summary>
public static class ObjectExtension
{
	/// <summary>
	/// 检查对象是否为null
	/// </summary>
	/// <param name="self">待检查的对象引用。</param>
	/// <returns>引用为空时为真。</returns>
	public static bool IsNull(this object self)
	{
		return self == null;
	}

	/// <summary>
	/// 检查对象是否不为null
	/// </summary>
	/// <param name="self">待检查的对象引用。</param>
	/// <returns>引用指向对象时为真。</returns>
	public static bool IsNotNull(this object self)
	{
		return !self.IsNull();
	}

	/// <summary>
	/// 判断参数是否为null
	/// </summary>
	/// <param name="value">参数值</param>
	/// <param name="name">参数名称</param>
	/// <typeparam name="T">待检查的引用类型。</typeparam>
	/// <exception cref="T:System.ArgumentNullException">当参数为null,引发参数为空异常</exception>
	public static void CheckNotNull<T>(this T value, string name) where T : class
	{
		if (value.IsNull())
		{
			throw new ArgumentNullException(name, "[ObjectExtension] 参数不能为空。");
		}
	}

	/// <summary>
	/// 判断参数是否为null
	/// </summary>
	/// <param name="value">参数值</param>
	/// <param name="name">参数名称</param>
	/// <param name="message">错误消息</param>
	/// <typeparam name="T">待检查的引用类型。</typeparam>
	/// <exception cref="T:System.ArgumentNullException">当参数为null,引发参数为空异常</exception>
	public static void CheckNotNull<T>(this T value, string name, string message) where T : class
	{
		if (value.IsNull())
		{
			throw new ArgumentNullException(name, message);
		}
	}

	/// <summary>
	/// 判断参数是否在最大值和最小值之间，不包括两端
	/// </summary>
	/// <param name="value">参数值</param>
	/// <param name="minValue">最小值</param>
	/// <param name="maxValue">最大值</param>
	/// <exception cref="T:System.ArgumentOutOfRangeException">参数未严格落在上下限之间时抛出。</exception>
	public static void CheckRange(this int value, int minValue = 0, int maxValue = int.MaxValue)
	{
		if (value <= minValue || value >= maxValue)
		{
			throw new ArgumentOutOfRangeException(nameof(value));
		}
	}

	/// <summary>
	/// 判断参数是否在最大值和最小值之间，不包括两端
	/// </summary>
	/// <param name="value">参数值</param>
	/// <param name="minValue">最小值</param>
	/// <param name="maxValue">最大值</param>
	/// <returns>值严格大于下限且小于上限时为真。</returns>
	public static bool IsRange(this int value, int minValue = 0, int maxValue = int.MaxValue)
	{
		return value > minValue && value < maxValue;
	}

	/// <summary>
	/// 判断参数是否在最大值和最小值之间，不包括两端
	/// </summary>
	/// <param name="value">参数值</param>
	/// <param name="minValue">最小值</param>
	/// <param name="maxValue">最大值</param>
	/// <returns>值严格大于下限且小于上限时为真。</returns>
	public static bool IsRange(this uint value, uint minValue = 0u, uint maxValue = uint.MaxValue)
	{
		return value > minValue && value < maxValue;
	}

	/// <summary>
	/// 判断参数是否在最大值和最小值之间，不包括两端
	/// </summary>
	/// <param name="value">参数值</param>
	/// <param name="minValue">最小值</param>
	/// <param name="maxValue">最大值</param>
	/// <returns>值严格大于下限且小于上限时为真。</returns>
	public static bool IsRange(this long value, long minValue = 0L, long maxValue = long.MaxValue)
	{
		return value > minValue && value < maxValue;
	}

	/// <summary>
	/// 判断参数是否在最大值和最小值之间，不包括两端
	/// </summary>
	/// <param name="value">参数值</param>
	/// <param name="minValue">最小值</param>
	/// <param name="maxValue">最大值</param>
	/// <returns>值严格大于下限且小于上限时为真。</returns>
	public static bool IsRange(this ulong value, ulong minValue = 0uL, ulong maxValue = ulong.MaxValue)
	{
		return value > minValue && value < maxValue;
	}

	/// <summary>
	/// 判断参数是否在最大值和最小值之间，不包括两端
	/// </summary>
	/// <param name="value">参数值</param>
	/// <param name="minValue">最小值</param>
	/// <param name="maxValue">最大值</param>
	/// <returns>值严格大于下限且小于上限时为真。</returns>
	public static bool IsRange(this short value, short minValue = 0, short maxValue = short.MaxValue)
	{
		return value > minValue && value < maxValue;
	}

	/// <summary>
	/// 判断参数是否在最大值和最小值之间，不包括两端
	/// </summary>
	/// <param name="value">参数值</param>
	/// <param name="minValue">最小值</param>
	/// <param name="maxValue">最大值</param>
	/// <returns>值严格大于下限且小于上限时为真。</returns>
	public static bool IsRange(this ushort value, ushort minValue = 0, ushort maxValue = ushort.MaxValue)
	{
		return value > minValue && value < maxValue;
	}
}

using System;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 计算内存序列的最值和总体标准差。
/// </summary>
public static partial class IEnumerableExtensions
{
	/// <summary>
	/// 获取集合中的最大值，如果集合为空则返回指定的默认值。
	/// </summary>
	/// <typeparam name="TSource">集合中元素的类型。</typeparam>
	/// <typeparam name="TResult">结果的类型。</typeparam>
	/// <param name="source">要查询的集合。</param>
	/// <param name="selector">用于从每个元素中提取值的函数。</param>
	/// <param name="defaultValue">集合为空时返回的默认值。</param>
	/// <returns>集合中的最大值，如果集合为空则返回指定的默认值。</returns>
	public static TResult MaxOrDefault<TSource, TResult>(this IEnumerable<TSource> source, Func<TSource, TResult> selector, TResult defaultValue)
	{
		return FindExtreme(source, selector, defaultValue, true);
	}

	/// <summary>
	/// 获取集合中的最大值，如果集合为空则返回默认值。
	/// </summary>
	/// <typeparam name="TSource">集合中元素的类型。</typeparam>
	/// <typeparam name="TResult">结果的类型。</typeparam>
	/// <param name="source">要查询的集合。</param>
	/// <param name="selector">用于从每个元素中提取值的函数。</param>
	/// <returns>集合中的最大值，如果集合为空则返回默认值。</returns>
	public static TResult MaxOrDefault<TSource, TResult>(this IEnumerable<TSource> source, Func<TSource, TResult> selector)
	{
		return FindExtreme(source, selector, default, true);
	}

	/// <summary>
	/// 获取集合中的最大值，如果集合为空则返回默认值。
	/// </summary>
	/// <typeparam name="TSource">集合中元素的类型。</typeparam>
	/// <param name="source">要查询的集合。</param>
	/// <returns>集合中的最大值，如果集合为空则返回默认值。</returns>
	public static TSource MaxOrDefault<TSource>(this IEnumerable<TSource> source)
	{
		return FindExtreme(source, static item => item, default, true);
	}

	/// <summary>
	/// 获取集合中的最大值，如果集合为空则返回指定的默认值。
	/// </summary>
	/// <typeparam name="TSource">集合中元素的类型。</typeparam>
	/// <param name="source">要查询的集合。</param>
	/// <param name="defaultValue">集合为空时返回的默认值。</param>
	/// <returns>集合中的最大值，如果集合为空则返回指定的默认值。</returns>
	public static TSource MaxOrDefault<TSource>(this IEnumerable<TSource> source, TSource defaultValue)
	{
		return FindExtreme(source, static item => item, defaultValue, true);
	}

	/// <summary>
	/// 获取集合中的最小值，如果集合为空则返回默认值。
	/// </summary>
	/// <typeparam name="TSource">集合中元素的类型。</typeparam>
	/// <typeparam name="TResult">结果的类型。</typeparam>
	/// <param name="source">要查询的集合。</param>
	/// <param name="selector">用于从每个元素中提取值的函数。</param>
	/// <returns>集合中的最小值，如果集合为空则返回默认值。</returns>
	public static TResult MinOrDefault<TSource, TResult>(this IEnumerable<TSource> source, Func<TSource, TResult> selector)
	{
		return FindExtreme(source, selector, default, false);
	}

	/// <summary>
	/// 获取集合中的最小值，如果集合为空则返回指定的默认值。
	/// </summary>
	/// <typeparam name="TSource">集合中元素的类型。</typeparam>
	/// <typeparam name="TResult">结果的类型。</typeparam>
	/// <param name="source">要查询的集合。</param>
	/// <param name="selector">用于从每个元素中提取值的函数。</param>
	/// <param name="defaultValue">集合为空时返回的默认值。</param>
	/// <returns>集合中的最小值，如果集合为空则返回指定的默认值。</returns>
	public static TResult MinOrDefault<TSource, TResult>(this IEnumerable<TSource> source, Func<TSource, TResult> selector, TResult defaultValue)
	{
		return FindExtreme(source, selector, defaultValue, false);
	}

	/// <summary>
	/// 获取序列中的最小值，如果序列为空，则返回默认值。
	/// </summary>
	/// <typeparam name="TSource">序列中元素的类型。</typeparam>
	/// <param name="source">要从中获取最小值的序列。</param>
	/// <returns>序列中的最小值，如果序列为空则返回默认值。</returns>
	public static TSource MinOrDefault<TSource>(this IEnumerable<TSource> source)
	{
		return FindExtreme(source, static item => item, default, false);
	}

	/// <summary>
	/// 获取序列中的最小值，如果序列为空，则返回指定的默认值。
	/// </summary>
	/// <typeparam name="TSource">序列中元素的类型。</typeparam>
	/// <param name="source">要从中获取最小值的序列。</param>
	/// <param name="defaultValue">如果序列为空时返回的默认值。</param>
	/// <returns>序列中的最小值，如果序列为空则返回指定的默认值。</returns>
	public static TSource MinOrDefault<TSource>(this IEnumerable<TSource> source, TSource defaultValue)
	{
		return FindExtreme(source, static item => item, defaultValue, false);
	}

	/// <summary>
	/// 单次遍历选出最值。空序列使用调用方给定值，全为空引用时返回空引用。
	/// </summary>
	/// <param name="source">要比较的元素序列。</param>
	/// <param name="selector">从每个元素提取可比较的值。</param>
	/// <param name="defaultValue">序列没有元素时返回的值。</param>
	/// <param name="maximum">为真时取最大值，为假时取最小值。</param>
	/// <returns>跳过空引用后得到的最大或最小值。</returns>
	private static TResult FindExtreme<TSource, TResult>(IEnumerable<TSource> source, Func<TSource, TResult> selector, TResult defaultValue, bool maximum)
	{
		ArgumentNullException.ThrowIfNull(source);
		ArgumentNullException.ThrowIfNull(selector);
		using var iterator = source.GetEnumerator();
		if (!iterator.MoveNext()) return defaultValue;

		var result = selector(iterator.Current);
		var comparer = Comparer<TResult>.Default;
		while (iterator.MoveNext())
		{
			var value = selector(iterator.Current);
			if (value is null) continue;
			var comparison = comparer.Compare(value, result);
			if (result is null || (maximum ? comparison > 0 : comparison < 0)) result = value;
		}

		return result;
	}

	/// <summary>
	/// 计算总体标准差，少于两个元素时返回零。
	/// </summary>
	/// <param name="source">要计算标准差的双精度浮点数序列。</param>
	/// <returns>序列的标准差。</returns>
	public static double StandardDeviation(this IEnumerable<double> source)
	{
		var values = source as ICollection<double> ?? new List<double>(source);
		if (values.Count < 2) return 0;

		var sum = 0.0;
		foreach (var value in values)
		{
			sum += value;
		}

		var mean = sum / values.Count;
		var squared = 0.0;
		foreach (var value in values)
		{
			var difference = value - mean;
			squared += difference * difference;
		}

		return System.Math.Sqrt(squared / values.Count);
	}
}

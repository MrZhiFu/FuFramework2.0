using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 通过查询提供程序计算最值和筛选数据，支持在内存中打乱序列。
/// </summary>
public static partial class IEnumerableExtensions
{
	/// <summary>
	/// 获取集合中的最大值，如果集合为空则返回默认值。
	/// </summary>
	/// <typeparam name="TSource">集合中元素的类型。</typeparam>
	/// <typeparam name="TResult">结果的类型。</typeparam>
	/// <param name="source">要查询的集合。</param>
	/// <param name="selector">用于从每个元素中提取值的函数。</param>
	/// <returns>集合中的最大值，如果集合为空则返回默认值。</returns>
	public static TResult MaxOrDefault<TSource, TResult>(this IQueryable<TSource> source, Expression<Func<TSource, TResult>> selector)
	{
		return source.Select(selector).DefaultIfEmpty().Max();
	}

	/// <summary>
	/// 获取集合中的最大值，如果集合为空则返回指定的默认值。
	/// </summary>
	/// <typeparam name="TSource">集合中元素的类型。</typeparam>
	/// <typeparam name="TResult">结果的类型。</typeparam>
	/// <param name="source">要查询的集合。</param>
	/// <param name="selector">用于从每个元素中提取值的函数。</param>
	/// <param name="defaultValue">集合为空时返回的默认值。</param>
	/// <returns>集合中的最大值，如果集合为空则返回指定的默认值。</returns>
	public static TResult MaxOrDefault<TSource, TResult>(this IQueryable<TSource> source, Expression<Func<TSource, TResult>> selector, TResult defaultValue)
	{
		return source.Select(selector).DefaultIfEmpty(defaultValue).Max();
	}

	/// <summary>
	/// 获取集合中的最大值，如果集合为空则返回默认值。
	/// </summary>
	/// <typeparam name="TSource">集合中元素的类型。</typeparam>
	/// <param name="source">要查询的集合。</param>
	/// <returns>集合中的最大值，如果集合为空则返回默认值。</returns>
	public static TSource MaxOrDefault<TSource>(this IQueryable<TSource> source)
	{
		return source.DefaultIfEmpty().Max();
	}

	/// <summary>
	/// 获取集合中的最大值，如果集合为空则返回指定的默认值。
	/// </summary>
	/// <typeparam name="TSource">集合中元素的类型。</typeparam>
	/// <param name="source">要查询的集合。</param>
	/// <param name="defaultValue">集合为空时返回的默认值。</param>
	/// <returns>集合中的最大值，如果集合为空则返回指定的默认值。</returns>
	public static TSource MaxOrDefault<TSource>(this IQueryable<TSource> source, TSource defaultValue)
	{
		return source.DefaultIfEmpty(defaultValue).Max();
	}

	/// <summary>
	/// 获取集合中的最小值，如果集合为空则返回默认值。
	/// </summary>
	/// <typeparam name="TSource">集合中元素的类型。</typeparam>
	/// <typeparam name="TResult">结果的类型。</typeparam>
	/// <param name="source">要查询的集合。</param>
	/// <param name="selector">用于从每个元素中提取值的函数。</param>
	/// <returns>集合中的最小值，如果集合为空则返回默认值。</returns>
	public static TResult MinOrDefault<TSource, TResult>(this IQueryable<TSource> source, Expression<Func<TSource, TResult>> selector)
	{
		return source.Select(selector).DefaultIfEmpty().Min();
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
	public static TResult MinOrDefault<TSource, TResult>(this IQueryable<TSource> source, Expression<Func<TSource, TResult>> selector, TResult defaultValue)
	{
		return source.Select(selector).DefaultIfEmpty(defaultValue).Min();
	}

	/// <summary>
	/// 获取集合中的最小值，如果集合为空则返回默认值。
	/// </summary>
	/// <typeparam name="TSource">集合中元素的类型。</typeparam>
	/// <param name="source">要查询的集合。</param>
	/// <returns>集合中的最小值，如果集合为空则返回默认值。</returns>
	public static TSource MinOrDefault<TSource>(this IQueryable<TSource> source)
	{
		return source.DefaultIfEmpty().Min();
	}

	/// <summary>
	/// 获取集合中的最小值，如果集合为空则返回指定的默认值。
	/// </summary>
	/// <typeparam name="TSource">集合中元素的类型。</typeparam>
	/// <param name="source">要查询的集合。</param>
	/// <param name="defaultValue">集合为空时返回的默认值。</param>
	/// <returns>集合中的最小值，如果集合为空则返回指定的默认值。</returns>
	public static TSource MinOrDefault<TSource>(this IQueryable<TSource> source, TSource defaultValue)
	{
		return source.DefaultIfEmpty(defaultValue).Min();
	}

	/// <summary>
	/// 每次遍历时复制输入并随机打乱副本，保留原序列和所有重复项。
	/// </summary>
	/// <typeparam name="T">序列中元素的类型。</typeparam>
	/// <param name="source">需要打乱的序列。</param>
	/// <returns>可重新遍历的随机序列，不提供用于追加排序条件的主键。</returns>
	public static IEnumerable<T> OrderByRandom<T>(this IEnumerable<T> source)
	{
		ArgumentNullException.ThrowIfNull(source);
		return ShuffleIterator(source);
	}

	/// <summary>
	/// 开始枚举后才构造副本，避免多次遍历时复用旧数据。
	/// </summary>
	/// <param name="source">本轮要复制的输入序列。</param>
	/// <returns>按本轮随机顺序逐项返回的元素。</returns>
	private static IEnumerable<T> ShuffleIterator<T>(IEnumerable<T> source)
	{
		var items = new List<T>(source);
		items.Shuffer();
		foreach (var item in items)
		{
			yield return item;
		}
	}

	/// <summary>
	/// 如果满足条件，则执行筛选操作。
	/// </summary>
	/// <typeparam name="T">集合中元素的类型。</typeparam>
	/// <param name="source">要筛选的查询集合。</param>
	/// <param name="condition">决定是否执行筛选的布尔条件。</param>
	/// <param name="where">用于筛选的条件表达式。</param>
	/// <returns>筛选后的查询集合，如果条件不满足则返回原查询集合。</returns>
	public static IQueryable<T> WhereIf<T>(this IQueryable<T> source, bool condition, Expression<Func<T, bool>> where)
	{
		if (!condition)
		{
			return source;
		}
		return source.Where(where);
	}

	/// <summary>
	/// 如果满足条件，则执行筛选操作。
	/// </summary>
	/// <typeparam name="T">集合中元素的类型。</typeparam>
	/// <param name="source">要筛选的查询集合。</param>
	/// <param name="condition">决定是否执行筛选的布尔条件表达式。</param>
	/// <param name="where">用于筛选的条件表达式。</param>
	/// <returns>筛选后的查询集合，如果条件不满足则返回原查询集合。</returns>
	public static IQueryable<T> WhereIf<T>(this IQueryable<T> source, Func<bool> condition, Expression<Func<T, bool>> where)
	{
		return source.WhereIf(condition(), where);
	}
}

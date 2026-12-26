using System;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 按配对条件或键计算交集、差集和去重结果。
/// </summary>
public static partial class IEnumerableExtensions
{
	/// <summary>
	/// 按字段属性判等取交集
	/// </summary>
	/// <typeparam name="TFirst">第一个集合的元素类型</typeparam>
	/// <typeparam name="TSecond">第二个集合的元素类型</typeparam>
	/// <param name="first">第一个集合</param>
	/// <param name="second">第二个集合</param>
	/// <param name="condition">用于判断两个元素是否相等的条件</param>
	/// <returns>返回两个集合中满足条件的交集元素</returns>
	public static IEnumerable<TFirst> IntersectBy<TFirst, TSecond>(this IEnumerable<TFirst> first, IEnumerable<TSecond> second, Func<TFirst, TSecond, bool> condition)
	{
		return MatchPairs(first, second, condition, true);
	}

	/// <summary>
	/// 按字段属性判等取交集
	/// </summary>
	/// <typeparam name="TSource">集合的元素类型</typeparam>
	/// <typeparam name="TKey">键的选择器返回的键类型</typeparam>
	/// <param name="first">第一个集合</param>
	/// <param name="second">第二个集合</param>
	/// <param name="keySelector">用于从每个元素中提取键的函数</param>
	/// <returns>返回两个集合中具有相同键的交集元素</returns>
	public static IEnumerable<TSource> IntersectBy<TSource, TKey>(this IEnumerable<TSource> first, IEnumerable<TSource> second, Func<TSource, TKey> keySelector)
	{
		return first.IntersectBy(second, keySelector, null);
	}

	/// <summary>
	/// 按字段属性判等取交集
	/// </summary>
	/// <typeparam name="TSource">集合的元素类型</typeparam>
	/// <typeparam name="TKey">键的选择器返回的键类型</typeparam>
	/// <param name="first">第一个集合</param>
	/// <param name="second">第二个集合</param>
	/// <param name="keySelector">用于从每个元素中提取键的函数</param>
	/// <param name="comparer">用于比较键的比较器</param>
	/// <returns>返回两个集合中具有相同键的交集元素</returns>
	public static IEnumerable<TSource> IntersectBy<TSource, TKey>(this IEnumerable<TSource> first, IEnumerable<TSource> second, Func<TSource, TKey> keySelector, IEqualityComparer<TKey> comparer)
	{
		ArgumentNullException.ThrowIfNull(first);
		ArgumentNullException.ThrowIfNull(second);
		ArgumentNullException.ThrowIfNull(keySelector);
		return IntersectByIterator(first, second, keySelector, comparer);
	}

	/// <summary>
	/// 先收集第二个序列的键，再按第一个序列的顺序输出匹配项。
	/// </summary>
	/// <param name="first">提供结果元素的序列。</param>
	/// <param name="second">提供匹配键的元素序列。</param>
	/// <param name="keySelector">两个序列共用的取键函数。</param>
	/// <param name="comparer">判断键是否相等的规则。</param>
	/// <returns>每个共有键在第一个序列中首次出现的元素。</returns>
	private static IEnumerable<TSource> IntersectByIterator<TSource, TKey>(IEnumerable<TSource> first, IEnumerable<TSource> second, Func<TSource, TKey> keySelector, IEqualityComparer<TKey> comparer)
	{
		var keys = new HashSet<TKey>(comparer);
		foreach (var item in second)
		{
			keys.Add(keySelector(item));
		}

		foreach (var item in first)
		{
			if (keys.Remove(keySelector(item))) yield return item;
		}
	}

	/// <summary>
	/// 多个集合取交集元素
	/// </summary>
	/// <typeparam name="T">集合的元素类型</typeparam>
	/// <param name="source">多个集合的序列</param>
	/// <returns>返回所有集合的交集元素</returns>
	public static IEnumerable<T> IntersectAll<T>(this IEnumerable<IEnumerable<T>> source)
	{
		return IntersectAll<T, T>(source, static item => item, null);
	}

	/// <summary>
	/// 多个集合取交集元素
	/// </summary>
	/// <typeparam name="TSource">集合的元素类型</typeparam>
	/// <typeparam name="TKey">键的选择器返回的键类型</typeparam>
	/// <param name="source">多个集合的序列</param>
	/// <param name="keySelector">用于从每个元素中提取键的函数</param>
	/// <returns>返回所有集合的交集元素</returns>
	public static IEnumerable<TSource> IntersectAll<TSource, TKey>(this IEnumerable<IEnumerable<TSource>> source, Func<TSource, TKey> keySelector)
	{
		return IntersectAll(source, keySelector, null);
	}

	/// <summary>
	/// 多个集合取交集元素
	/// </summary>
	/// <typeparam name="TSource">集合的元素类型</typeparam>
	/// <typeparam name="TKey">键的选择器返回的键类型</typeparam>
	/// <param name="source">多个集合的序列</param>
	/// <param name="keySelector">用于从每个元素中提取键的函数</param>
	/// <param name="comparer">用于比较键的比较器</param>
	/// <returns>返回所有集合的交集元素</returns>
	public static IEnumerable<TSource> IntersectAll<TSource, TKey>(this IEnumerable<IEnumerable<TSource>> source, Func<TSource, TKey> keySelector, IEqualityComparer<TKey> comparer)
	{
		ArgumentNullException.ThrowIfNull(source);
		using var iterator = source.GetEnumerator();
		if (!iterator.MoveNext()) throw new InvalidOperationException("[IEnumerableExtensions] 至少需要一组数据才能取交集。");

		var result = iterator.Current;
		while (iterator.MoveNext())
		{
			result = IntersectBy<TSource, TKey>(result, iterator.Current, keySelector, comparer);
		}

		return result;
	}

	/// <summary>
	/// 多个集合取交集元素
	/// </summary>
	/// <typeparam name="T">集合的元素类型</typeparam>
	/// <param name="source">多个集合的序列</param>
	/// <param name="comparer">用于比较元素的比较器</param>
	/// <returns>返回所有集合的交集元素</returns>
	public static IEnumerable<T> IntersectAll<T>(this IEnumerable<IEnumerable<T>> source, IEqualityComparer<T> comparer)
	{
		return IntersectAll<T, T>(source, static item => item, comparer);
	}

	/// <summary>
	/// 按字段属性判等取差集
	/// </summary>
	/// <typeparam name="TFirst">第一个集合的元素类型</typeparam>
	/// <typeparam name="TSecond">第二个集合的元素类型</typeparam>
	/// <param name="first">第一个集合</param>
	/// <param name="second">第二个集合</param>
	/// <param name="condition">用于判断两个元素是否相等的条件</param>
	/// <returns>返回第一个集合中不在第二个集合中的元素</returns>
	public static IEnumerable<TFirst> ExceptBy<TFirst, TSecond>(this IEnumerable<TFirst> first, IEnumerable<TSecond> second, Func<TFirst, TSecond, bool> condition)
	{
		return MatchPairs(first, second, condition, false);
	}

	/// <summary>
	/// 按字段去重
	/// </summary>
	/// <typeparam name="TSource">集合的元素类型</typeparam>
	/// <typeparam name="TKey">键的选择器返回的键类型</typeparam>
	/// <param name="source">集合</param>
	/// <param name="keySelector">用于从每个元素中提取键的函数</param>
	/// <returns>返回去重后的集合</returns>
	public static IEnumerable<TSource> DistinctBy<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector)
	{
		ArgumentNullException.ThrowIfNull(source);
		ArgumentNullException.ThrowIfNull(keySelector);
		return ExceptByIterator(source, Array.Empty<TKey>(), keySelector, null);
	}

	/// <summary>
	/// 按字段属性判等取交集
	/// </summary>
	/// <typeparam name="TSource">集合的元素类型</typeparam>
	/// <typeparam name="TKey">键的选择器返回的键类型</typeparam>
	/// <param name="first">第一个集合</param>
	/// <param name="second">第二个集合</param>
	/// <param name="keySelector">用于从每个元素中提取键的函数</param>
	/// <returns>返回两个集合中具有相同键的交集元素</returns>
	public static IEnumerable<TSource> IntersectBy<TSource, TKey>(this IEnumerable<TSource> first, IEnumerable<TKey> second, Func<TSource, TKey> keySelector)
	{
		return first.IntersectBy(second, keySelector, null);
	}

	/// <summary>
	/// 按字段属性判等取交集
	/// </summary>
	/// <typeparam name="TSource">集合的元素类型</typeparam>
	/// <typeparam name="TKey">键的选择器返回的键类型</typeparam>
	/// <param name="first">第一个集合</param>
	/// <param name="second">第二个集合</param>
	/// <param name="keySelector">用于从每个元素中提取键的函数</param>
	/// <param name="comparer">用于比较键的比较器</param>
	/// <returns>返回两个集合中具有相同键的交集元素</returns>
	public static IEnumerable<TSource> IntersectBy<TSource, TKey>(this IEnumerable<TSource> first, IEnumerable<TKey> second, Func<TSource, TKey> keySelector, IEqualityComparer<TKey> comparer)
	{
		ArgumentNullException.ThrowIfNull(first);
		ArgumentNullException.ThrowIfNull(second);
		ArgumentNullException.ThrowIfNull(keySelector);
		return IntersectByIterator(first, second, keySelector, comparer);
	}

	/// <summary>
	/// 每次遍历重新生成候选键，取出共有元素后不再匹配相同键。
	/// </summary>
	/// <param name="first">提供结果元素的序列。</param>
	/// <param name="second">允许出现在结果中的键。</param>
	/// <param name="keySelector">从第一个序列的元素中取键的函数。</param>
	/// <param name="comparer">判断键是否相等的规则。</param>
	/// <returns>每个候选键在第一个序列中首次出现的元素。</returns>
	private static IEnumerable<TSource> IntersectByIterator<TSource, TKey>(IEnumerable<TSource> first, IEnumerable<TKey> second, Func<TSource, TKey> keySelector, IEqualityComparer<TKey> comparer)
	{
		var keys = new HashSet<TKey>(second, comparer);
		foreach (var item in first)
		{
			if (keys.Remove(keySelector(item))) yield return item;
		}
	}

	/// <summary>
	/// 按字段属性判等取差集
	/// </summary>
	/// <typeparam name="TSource">源集合中的元素类型</typeparam>
	/// <typeparam name="TKey">键的选择器返回的类型</typeparam>
	/// <param name="first">第一个集合</param>
	/// <param name="second">第二个集合</param>
	/// <param name="keySelector">从源集合中的每个元素中提取键的函数</param>
	/// <returns>一个包含第一个集合中存在但第二个集合中不存在的元素的新集合</returns>
	public static IEnumerable<TSource> ExceptBy<TSource, TKey>(this IEnumerable<TSource> first, IEnumerable<TKey> second, Func<TSource, TKey> keySelector)
	{
		return first.ExceptBy(second, keySelector, null);
	}

	/// <summary>
	/// 按字段属性判等取差集
	/// </summary>
	/// <typeparam name="TSource">源集合中的元素类型</typeparam>
	/// <typeparam name="TKey">键的选择器返回的类型</typeparam>
	/// <param name="first">第一个集合</param>
	/// <param name="second">第二个集合</param>
	/// <param name="keySelector">从源集合中的每个元素中提取键的函数</param>
	/// <param name="comparer">用于比较键的相等比较器，如果为 null，则使用默认的相等比较器</param>
	/// <returns>一个包含第一个集合中存在但第二个集合中不存在的元素的新集合</returns>
	/// <exception cref="T:System.ArgumentNullException">如果 first、second 或 keySelector 为 null，则抛出此异常</exception>
	public static IEnumerable<TSource> ExceptBy<TSource, TKey>(this IEnumerable<TSource> first, IEnumerable<TKey> second, Func<TSource, TKey> keySelector, IEqualityComparer<TKey> comparer)
	{
		ArgumentNullException.ThrowIfNull(first);
		ArgumentNullException.ThrowIfNull(second);
		ArgumentNullException.ThrowIfNull(keySelector);
		return ExceptByIterator(first, second, keySelector, comparer);
	}

	/// <summary>
	/// 先排除指定的键，遍历时再排除已输出的键。
	/// </summary>
	/// <param name="first">提供待筛选元素的序列。</param>
	/// <param name="second">结果中不应出现的键。</param>
	/// <param name="keySelector">从待筛选元素中取键的函数。</param>
	/// <param name="comparer">判断键是否相等的规则。</param>
	/// <returns>每个未被排除的键对应的第一个元素。</returns>
	private static IEnumerable<TSource> ExceptByIterator<TSource, TKey>(IEnumerable<TSource> first, IEnumerable<TKey> second, Func<TSource, TKey> keySelector, IEqualityComparer<TKey> comparer)
	{
		var excluded = new HashSet<TKey>(second, comparer);
		foreach (var item in first)
		{
			if (excluded.Add(keySelector(item))) yield return item;
		}
	}

	/// <summary>
	/// 根据两个序列之间的匹配条件筛选，保留第一个序列中的重复元素。
	/// </summary>
	/// <param name="first">提供结果元素的序列。</param>
	/// <param name="second">逐项与当前元素比较的序列。</param>
	/// <param name="condition">判断两项能否配对。</param>
	/// <param name="includeMatches">为真时保留能配对的项，为假时保留没有配对的项。</param>
	/// <returns>按原顺序出现的所有符合要求的元素。</returns>
	private static IEnumerable<TFirst> MatchPairs<TFirst, TSecond>(IEnumerable<TFirst> first, IEnumerable<TSecond> second, Func<TFirst, TSecond, bool> condition, bool includeMatches)
	{
		foreach (var item in first)
		{
			var found = false;
			foreach (var other in second)
			{
				if (!condition(item, other)) continue;
				found = true;
				break;
			}

			if (found == includeMatches) yield return item;
		}
	}
}

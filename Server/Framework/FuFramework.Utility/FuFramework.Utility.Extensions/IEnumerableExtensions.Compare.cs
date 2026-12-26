using System;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 比较序列内容和新旧数据差异，并按调用条件筛选结果。
/// </summary>
public static partial class IEnumerableExtensions
{
	/// <summary>
	/// 判断两个序列是否相等，使用自定义的比较条件。
	/// </summary>
	/// <typeparam name="T">序列中元素的类型。</typeparam>
	/// <param name="first">第一个序列。</param>
	/// <param name="second">第二个序列。</param>
	/// <param name="condition">用于比较两个元素的条件。</param>
	/// <returns>如果两个序列相等则返回 true，否则返回 false。</returns>
	public static bool SequenceEqual<T>(this IEnumerable<T> first, IEnumerable<T> second, Func<T, T, bool> condition)
	{
		return SequenceEqual<T, T>(first, second, condition);
	}

	/// <summary>
	/// 判断两个不同类型的序列是否相等，使用自定义的比较条件。
	/// </summary>
	/// <typeparam name="T1">第一个序列中元素的类型。</typeparam>
	/// <typeparam name="T2">第二个序列中元素的类型。</typeparam>
	/// <param name="first">第一个序列。</param>
	/// <param name="second">第二个序列。</param>
	/// <param name="condition">用于比较两个元素的条件。</param>
	/// <returns>如果两个序列相等则返回 true，否则返回 false。</returns>
	public static bool SequenceEqual<T1, T2>(this IEnumerable<T1> first, IEnumerable<T2> second, Func<T1, T2, bool> condition)
	{
		if (first is ICollection<T1> collection && second is ICollection<T2> collection2)
		{
			if (collection.Count != collection2.Count)
			{
				return false;
			}
			if (collection is IList<T1> list && collection2 is IList<T2> list2)
			{
				var count = collection.Count;
				for (var i = 0; i < count; i++)
				{
					if (!condition(list[i], list2[i]))
					{
						return false;
					}
				}
				return true;
			}
		}
		using var enumerator = first.GetEnumerator();
		using var enumerator2 = second.GetEnumerator();
		while (enumerator.MoveNext())
		{
			if (!enumerator2.MoveNext() || !condition(enumerator.Current, enumerator2.Current))
			{
				return false;
			}
		}
		return !enumerator2.MoveNext();
	}

	/// <summary>
	/// 对比两个集合，找出新增的、删除的和修改的项。
	/// </summary>
	/// <typeparam name="T1">第一个集合中元素的类型。</typeparam>
	/// <typeparam name="T2">第二个集合中元素的类型。</typeparam>
	/// <param name="first">第一个集合。</param>
	/// <param name="second">第二个集合。</param>
	/// <param name="condition">用于比较两个元素的条件。</param>
	/// <returns>新增项、删除项及在旧序列中有匹配项的新元素。</returns>
	public static (List<T1> adds, List<T2> remove, List<T1> updates) CompareChanges<T1, T2>(this IEnumerable<T1> first, IEnumerable<T2> second, Func<T1, T2, bool> condition)
	{
		return CompareCore(first, second, condition, static (item, _) => item);
	}

	/// <summary>
	/// 对比两个集合，找出新增的、删除的和修改的项，并返回修改项的详细信息。
	/// </summary>
	/// <typeparam name="T1">第一个集合中元素的类型。</typeparam>
	/// <typeparam name="T2">第二个集合中元素的类型。</typeparam>
	/// <param name="first">第一个集合。</param>
	/// <param name="second">第二个集合。</param>
	/// <param name="condition">用于比较两个元素的条件。</param>
	/// <returns>新增项、删除项及每个新元素与首个匹配旧元素组成的对。</returns>
	public static (List<T1> adds, List<T2> remove, List<(T1 first, T2 second)> updates) CompareChangesPlus<T1, T2>(this IEnumerable<T1> first, IEnumerable<T2> second, Func<T1, T2, bool> condition)
	{
		return CompareCore(first, second, condition, static (item, other) => (item, other));
	}

	/// <summary>
	/// 按给定条件比对新旧数据。一个新元素匹配多个旧元素时仅使用第一项。
	/// </summary>
	/// <param name="first">本次数据，空引用视为空序列。</param>
	/// <param name="second">上次数据，空引用视为空序列。</param>
	/// <param name="condition">判断一对新旧数据是否指向同一项。</param>
	/// <param name="project">选择更新项中需要保存的新旧数据。</param>
	/// <returns>仅本次存在、仅上次存在和两次都存在的元素。</returns>
	private static (List<T1>, List<T2>, List<TResult>) CompareCore<T1, T2, TResult>(IEnumerable<T1> first, IEnumerable<T2> second, Func<T1, T2, bool> condition, Func<T1, T2, TResult> project)
	{
		var previous = second as IList<T2> ?? new List<T2>(second ?? Array.Empty<T2>());
		var matched = new bool[previous.Count];
		var added = new List<T1>();
		var removed = new List<T2>();
		var updated = new List<TResult>();
		foreach (var item in first ?? Array.Empty<T1>())
		{
			var found = false;
			for (var i = 0; i < previous.Count; i++)
			{
				if (!condition(item, previous[i])) continue;
				if (!found) updated.Add(project(item, previous[i]));
				found = true;
				matched[i] = true;
			}

			if (!found) added.Add(item);
		}

		for (var i = 0; i < previous.Count; i++)
		{
			if (!matched[i]) removed.Add(previous[i]);
		}

		return (added, removed, updated);
	}

	/// <summary>
	/// 将列表声明为非空列表，如果列表为 null，则返回一个新的空列表。
	/// </summary>
	/// <typeparam name="T">列表中元素的类型。</typeparam>
	/// <param name="list">要检查的列表。</param>
	/// <returns>非空列表。</returns>
	public static List<T> AsNotNull<T>(this List<T> list)
	{
		return list ?? new List<T>();
	}

	/// <summary>
	/// 将集合声明为非空集合，如果集合为 null，则返回一个新的空集合。
	/// </summary>
	/// <typeparam name="T">集合中元素的类型。</typeparam>
	/// <param name="list">要检查的集合。</param>
	/// <returns>非空集合。</returns>
	public static IEnumerable<T> AsNotNull<T>(this IEnumerable<T> list)
	{
		return list ?? new List<T>();
	}

	/// <summary>
	/// 如果满足条件，则执行筛选操作。
	/// </summary>
	/// <typeparam name="T">集合中元素的类型。</typeparam>
	/// <param name="source">要筛选的集合。</param>
	/// <param name="condition">决定是否执行筛选的布尔条件。</param>
	/// <param name="where">用于筛选的条件表达式。</param>
	/// <returns>筛选后的集合，如果条件不满足则返回原集合。</returns>
	public static IEnumerable<T> WhereIf<T>(this IEnumerable<T> source, bool condition, Func<T, bool> where)
	{
		if (!condition)
		{
			return source;
		}
		ArgumentNullException.ThrowIfNull(source);
		ArgumentNullException.ThrowIfNull(where);
		return Filter(source, where);
	}

	/// <summary>
	/// 如果满足条件，则执行筛选操作。
	/// </summary>
	/// <typeparam name="T">集合中元素的类型。</typeparam>
	/// <param name="source">要筛选的集合。</param>
	/// <param name="condition">决定是否执行筛选的布尔条件表达式。</param>
	/// <param name="where">用于筛选的条件表达式。</param>
	/// <returns>筛选后的集合，如果条件不满足则返回原集合。</returns>
	public static IEnumerable<T> WhereIf<T>(this IEnumerable<T> source, Func<bool> condition, Func<T, bool> where)
	{
		return source.WhereIf(condition(), where);
	}

	/// <summary>
	/// 遍历时才判断每一项是否满足条件，保留原顺序和重复元素。
	/// </summary>
	/// <param name="source">待筛选的输入序列。</param>
	/// <param name="predicate">判断当前元素是否保留。</param>
	/// <returns>通过筛选的所有元素。</returns>
	private static IEnumerable<T> Filter<T>(IEnumerable<T> source, Func<T, bool> predicate)
	{
		foreach (var item in source)
		{
			if (predicate(item)) yield return item;
		}
	}
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 批量更新集合，并按原始位置插入和移动列表元素。
/// </summary>
public static partial class IEnumerableExtensions
{
	/// <summary>
	/// 向集合中添加多个元素
	/// </summary>
	/// <typeparam name="T">集合中的元素类型</typeparam>
	/// <param name="slef">要添加元素的集合</param>
	/// <param name="values">要添加的元素数组</param>
	public static void AddRange<T>(this ICollection<T> slef, params T[] values)
	{
		foreach (var item in values)
		{
			slef.Add(item);
		}
	}

	/// <summary>
	/// 向集合中添加多个元素
	/// </summary>
	/// <typeparam name="T">集合中的元素类型</typeparam>
	/// <param name="self">要添加元素的集合</param>
	/// <param name="values">要添加的元素集合</param>
	public static void AddRange<T>(this ICollection<T> self, IEnumerable<T> values)
	{
		foreach (var value in values)
		{
			self.Add(value);
		}
	}

	/// <summary>
	/// 向并发袋中添加多个元素
	/// </summary>
	/// <typeparam name="T">并发袋中的元素类型</typeparam>
	/// <param name="self">要添加元素的并发袋</param>
	/// <param name="values">要添加的元素数组</param>
	public static void AddRange<T>(this ConcurrentBag<T> self, params T[] values)
	{
		foreach (var item in values)
		{
			self.Add(item);
		}
	}

	/// <summary>
	/// 向并发队列中添加多个元素
	/// </summary>
	/// <typeparam name="T">并发队列中的元素类型</typeparam>
	/// <param name="self">要添加元素的并发队列</param>
	/// <param name="values">要添加的元素数组</param>
	public static void AddRange<T>(this ConcurrentQueue<T> self, params T[] values)
	{
		foreach (var item in values)
		{
			self.Enqueue(item);
		}
	}

	/// <summary>
	/// 向集合中添加符合条件的多个元素
	/// </summary>
	/// <typeparam name="T">集合中的元素类型</typeparam>
	/// <param name="self">要添加元素的集合</param>
	/// <param name="predicate">用于筛选元素的条件函数</param>
	/// <param name="values">要添加的元素数组</param>
	public static void AddRangeIf<T>(this ICollection<T> self, Func<T, bool> predicate, params T[] values)
	{
		ArgumentNullException.ThrowIfNull(predicate);
		foreach (var item in values)
		{
			if (predicate(item)) self.Add(item);
		}
	}

	/// <summary>
	/// 向并发袋中添加符合条件的多个元素
	/// </summary>
	/// <typeparam name="T">并发袋中的元素类型</typeparam>
	/// <param name="self">要添加元素的并发袋</param>
	/// <param name="predicate">用于筛选元素的条件函数</param>
	/// <param name="values">要添加的元素数组</param>
	public static void AddRangeIf<T>(this ConcurrentBag<T> self, Func<T, bool> predicate, params T[] values)
	{
		ArgumentNullException.ThrowIfNull(predicate);
		foreach (var item in values)
		{
			if (predicate(item)) self.Add(item);
		}
	}

	/// <summary>
	/// 向并发队列中添加符合条件的多个元素
	/// </summary>
	/// <typeparam name="T">并发队列中的元素类型</typeparam>
	/// <param name="self">要添加元素的并发队列</param>
	/// <param name="predicate">用于筛选元素的条件函数</param>
	/// <param name="values">要添加的元素数组</param>
	public static void AddRangeIf<T>(this ConcurrentQueue<T> self, Func<T, bool> predicate, params T[] values)
	{
		ArgumentNullException.ThrowIfNull(predicate);
		foreach (var item in values)
		{
			if (predicate(item)) self.Enqueue(item);
		}
	}

	/// <summary>
	/// 向集合中添加不重复的元素
	/// </summary>
	/// <typeparam name="T">集合中的元素类型</typeparam>
	/// <param name="self">要添加元素的集合</param>
	/// <param name="values">要添加的元素数组</param>
	public static void AddRangeIfNotContains<T>(this ICollection<T> self, params T[] values)
	{
		foreach (var item in values)
		{
			if (!self.Contains(item))
			{
				self.Add(item);
			}
		}
	}

	/// <summary>
	/// 从集合中移除符合条件的元素
	/// </summary>
	/// <typeparam name="T">集合中的元素类型</typeparam>
	/// <param name="self">要移除元素的集合</param>
	/// <param name="where">用于筛选要移除的元素的条件函数</param>
	public static void RemoveWhere<T>(this ICollection<T> self, Func<T, bool> where)
	{
		var matches = new List<T>();
		foreach (var item in self)
		{
			if (where(item)) matches.Add(item);
		}

		foreach (var item in matches)
		{
			self.Remove(item);
		}
	}

	/// <summary>
	/// 在满足条件的元素之后添加元素
	/// </summary>
	/// <typeparam name="T">集合中的元素类型</typeparam>
	/// <param name="self">当前集合</param>
	/// <param name="condition">判断条件</param>
	/// <param name="value">要插入的值</param>
	public static void InsertAfter<T>(this IList<T> self, Func<T, bool> condition, T value)
	{
		var matches = new List<int>();
		for (var i = 0; i < self.Count; i++)
		{
			if (condition(self[i])) matches.Add(i);
		}

		// 先按调用方看到的顺序判断，再从后向前插入，以免后面的下标失效。
		for (var i = matches.Count - 1; i >= 0; i--)
		{
			self.InsertAfter(matches[i], value);
		}
	}

	/// <summary>
	/// 在指定索引位置之后添加元素
	/// </summary>
	/// <typeparam name="T">集合中的元素类型</typeparam>
	/// <param name="list">当前集合</param>
	/// <param name="index">索引位置</param>
	/// <param name="value">要插入的值</param>
	public static void InsertAfter<T>(this IList<T> list, int index, T value)
	{
		if ((uint)index >= (uint)list.Count) return;
		if (index == list.Count - 1) list.Add(value);
		else list.Insert(index + 1, value);
	}

	/// <summary>
	/// 将集合转换为HashSet
	/// </summary>
	/// <typeparam name="T">源集合中的元素类型</typeparam>
	/// <typeparam name="TResult">目标HashSet中的元素类型</typeparam>
	/// <param name="source">源集合</param>
	/// <param name="selector">根据输入元素选择需要去重的值。</param>
	/// <returns>转换后的HashSet</returns>
	public static HashSet<TResult> ToHashSet<T, TResult>(this IEnumerable<T> source, Func<T, TResult> selector)
	{
		ArgumentNullException.ThrowIfNull(source);
		ArgumentNullException.ThrowIfNull(selector);
		var result = new HashSet<TResult>();
		foreach (var item in source)
		{
			result.Add(selector(item));
		}

		return result;
	}

	/// <summary>
	/// 遍历IEnumerable集合，并对每个元素执行操作
	/// </summary>
	/// <typeparam name="T">集合中的元素类型</typeparam>
	/// <param name="self">当前集合</param>
	/// <param name="action">要执行的操作</param>
	public static void ForEach<T>(this IEnumerable<T> self, Action<T> action)
	{
		foreach (var item in self)
		{
			action(item);
		}
	}

	/// <summary>
	/// 改变集合中指定元素的索引位置。
	/// </summary>
	/// <typeparam name="T">集合中元素的类型。</typeparam>
	/// <param name="list">要操作的集合。</param>
	/// <param name="item">要改变索引位置的元素。</param>
	/// <param name="index">新的索引位置。</param>
	/// <exception cref="T:System.ArgumentNullException">如果元素为 null，则抛出此异常。</exception>
	/// <returns>操作后的集合。</returns>
	public static IList<T> ChangeIndex<T>(this IList<T> list, T item, int index)
	{
		ArgumentNullException.ThrowIfNull(item);
		ChangeIndexInternal(list, item, index);
		return list;
	}

	/// <summary>
	/// 改变集合中满足条件的元素的索引位置。
	/// </summary>
	/// <typeparam name="T">集合中元素的类型。</typeparam>
	/// <param name="list">要操作的集合。</param>
	/// <param name="condition">用于定位元素的条件表达式。</param>
	/// <param name="index">新的索引位置。</param>
	/// <returns>操作后的集合。</returns>
	public static IList<T> ChangeIndex<T>(this IList<T> list, Func<T, bool> condition, int index)
	{
		ArgumentNullException.ThrowIfNull(condition);
		for (var i = 0; i < list.Count; i++)
		{
			if (!condition(list[i])) continue;
			ChangeIndexInternal(list, list[i], index);
			break;
		}

		return list;
	}

	/// <summary>
	/// 内部方法，用于实际改变元素的索引位置。
	/// </summary>
	/// <typeparam name="T">集合中元素的类型。</typeparam>
	/// <param name="list">要操作的集合。</param>
	/// <param name="item">要改变索引位置的元素。</param>
	/// <param name="index">新的索引位置。</param>
	private static void ChangeIndexInternal<T>(IList<T> list, T item, int index)
	{
		index = System.Math.Max(0, index);
		index = System.Math.Min(list.Count - 1, index);
		list.Remove(item);
		list.Insert(index, item);
	}
}

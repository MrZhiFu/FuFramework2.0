using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 构建保留同键全部数据的分组索引，或在不同字典类型间复制数据。
/// </summary>
public static partial class IDictionaryExtensions
{
	/// <summary>
	/// 按键归组，组内元素保持输入顺序。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出分组键。</param>
	/// <returns>保留全部同键元素的分组索引。</returns>
	public static LookupX<TKey, TSource> ToLookupX<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector)
	{
		return source.ToLookupX(keySelector, static item => item);
	}

	/// <summary>
	/// 按键归组，组内转换后的值保持输入顺序。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出分组键。</param>
	/// <param name="elementSelector">从当前元素计算分组中保存的值。</param>
	/// <returns>保留全部同键元素的分组索引。</returns>
	public static LookupX<TKey, TElement> ToLookupX<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector)
	{
		var groups = new Dictionary<TKey, List<TElement>>();
		foreach (var item in source)
		{
			var key = keySelector(item);
			if (!groups.TryGetValue(key, out var group))
			{
				group = new List<TElement>();
				groups.Add(key, group);
			}

			group.Add(elementSelector(item));
		}

		return new LookupX<TKey, TElement>(groups);
	}

	/// <summary>
	/// 按键归组，组内转换后的值保持输入顺序。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出分组键。</param>
	/// <param name="elementSelector">从当前元素异步计算分组中保存的值。</param>
	/// <returns>保留全部同键元素的分组索引。</returns>
	public static async Task<LookupX<TKey, TElement>> ToLookupAsync<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, Task<TElement>> elementSelector)
	{
		var pairs = await source.SelectAsync(async item => (Key: keySelector(item), Value: await elementSelector(item)));
		return pairs.ToLookupX(pair => pair.Key, pair => pair.Value);
	}

	/// <summary>
	/// 将键值对复制到可用空键的并发字典。
	/// </summary>
	/// <param name="dic">要复制的源字典。</param>
	/// <returns>包含相同键值对、独立存储的可用空键的并发字典。</returns>
	public static NullableConcurrentDictionary<TKey, TValue> AsConcurrentDictionary<TKey, TValue>(this Dictionary<TKey, TValue> dic)
	{
		return dic;
	}

	/// <summary>
	/// 将键值对复制到可用空键的并发字典。
	/// </summary>
	/// <param name="dic">要复制的源字典。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>包含相同键值对、独立存储的可用空键的并发字典。</returns>
	public static NullableConcurrentDictionary<TKey, TValue> AsConcurrentDictionary<TKey, TValue>(this Dictionary<TKey, TValue> dic, TValue defaultValue)
	{
		var result = dic.AsConcurrentDictionary();
		result.FallbackValue = defaultValue;
		return result;
	}

	/// <summary>
	/// 将键值对复制到可用空键的普通字典。
	/// </summary>
	/// <param name="dic">要复制的源字典。</param>
	/// <returns>包含相同键值对、独立存储的可用空键的普通字典。</returns>
	public static NullableDictionary<TKey, TValue> AsDictionary<TKey, TValue>(this ConcurrentDictionary<TKey, TValue> dic)
	{
		return dic;
	}

	/// <summary>
	/// 将键值对复制到可用空键的普通字典。
	/// </summary>
	/// <param name="dic">要复制的源字典。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>包含相同键值对、独立存储的可用空键的普通字典。</returns>
	public static NullableDictionary<TKey, TValue> AsDictionary<TKey, TValue>(this ConcurrentDictionary<TKey, TValue> dic, TValue defaultValue)
	{
		var result = dic.AsDictionary();
		result.FallbackValue = defaultValue;
		return result;
	}
}

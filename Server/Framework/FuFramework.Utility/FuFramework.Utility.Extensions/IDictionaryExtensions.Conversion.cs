using System;
using System.Collections.Generic;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 从序列构建可使用空键的字典，支持并发和显式释放值的容器。
/// </summary>
public static partial class IDictionaryExtensions
{
	/// <summary>
	/// 按输入顺序将原始元素写入支持空键的普通字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <returns>构建完成的支持空键的普通字典，缺键时返回值类型的默认值。</returns>
	public static NullableDictionary<TKey, TSource> ToDictionarySafety<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector)
	{
		return ToDictionarySafety<TSource, TKey, TSource>(source, keySelector, static item => item, default);
	}

	/// <summary>
	/// 按输入顺序将原始元素写入支持空键的普通字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>构建完成的支持空键的普通字典，缺键时返回指定默认值。</returns>
	public static NullableDictionary<TKey, TSource> ToDictionarySafety<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, TSource defaultValue)
	{
		return ToDictionarySafety<TSource, TKey, TSource>(source, keySelector, static item => item, defaultValue);
	}

	/// <summary>
	/// 按输入顺序将转换结果写入支持空键的普通字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素计算字典中保存的值。</param>
	/// <returns>构建完成的支持空键的普通字典，缺键时返回值类型的默认值。</returns>
	public static NullableDictionary<TKey, TElement> ToDictionarySafety<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector)
	{
		return ToDictionarySafety<TSource, TKey, TElement>(source, keySelector, elementSelector, default);
	}

	/// <summary>
	/// 按输入顺序将转换结果写入支持空键的普通字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素计算字典中保存的值。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>构建完成的支持空键的普通字典，缺键时返回指定默认值。</returns>
	public static NullableDictionary<TKey, TElement> ToDictionarySafety<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector, TElement defaultValue)
	{
		var result = new NullableDictionary<TKey, TElement>((source as ICollection<TSource>)?.Count ?? 0)
		{
			FallbackValue = defaultValue
		};
		FillDictionary(source, result, keySelector, elementSelector);
		return result;
	}

	/// <summary>
	/// 按输入顺序将转换结果写入支持空键的普通字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素异步计算字典中保存的值。</param>
	/// <returns>构建完成的支持空键的普通字典，缺键时返回值类型的默认值。</returns>
	public static Task<NullableDictionary<TKey, TElement>> ToDictionarySafetyAsync<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, Task<TElement>> elementSelector)
	{
		return source.ToDictionarySafetyAsync(keySelector, elementSelector, default);
	}

	/// <summary>
	/// 按输入顺序将转换结果写入支持空键的普通字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素异步计算字典中保存的值。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>构建完成的支持空键的普通字典，缺键时返回指定默认值。</returns>
	public static async Task<NullableDictionary<TKey, TElement>> ToDictionarySafetyAsync<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, Task<TElement>> elementSelector, TElement defaultValue)
	{
		var pairs = await source.SelectAsync(async item => (Key: keySelector(item), Value: await elementSelector(item)));
		return pairs.ToDictionarySafety(pair => pair.Key, pair => pair.Value, defaultValue);
	}

	/// <summary>
	/// 按输入顺序将原始元素写入可释放值的普通字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <returns>构建完成的可释放值的普通字典，缺键时返回值类型的默认值。</returns>
	public static DisposableDictionary<TKey, TSource> ToDisposableDictionarySafety<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector) where TSource : IDisposable
	{
		return ToDisposableDictionarySafety<TSource, TKey, TSource>(source, keySelector, static item => item, default);
	}

	/// <summary>
	/// 按输入顺序将原始元素写入可释放值的普通字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>构建完成的可释放值的普通字典，缺键时返回指定默认值。</returns>
	public static DisposableDictionary<TKey, TSource> ToDisposableDictionarySafety<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, TSource defaultValue) where TSource : IDisposable
	{
		return ToDisposableDictionarySafety<TSource, TKey, TSource>(source, keySelector, static item => item, defaultValue);
	}

	/// <summary>
	/// 按输入顺序将转换结果写入可释放值的普通字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素计算字典中保存的值。</param>
	/// <returns>构建完成的可释放值的普通字典，缺键时返回值类型的默认值。</returns>
	public static DisposableDictionary<TKey, TElement> ToDisposableDictionarySafety<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector) where TElement : IDisposable
	{
		return ToDisposableDictionarySafety<TSource, TKey, TElement>(source, keySelector, elementSelector, default);
	}

	/// <summary>
	/// 按输入顺序将转换结果写入可释放值的普通字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素计算字典中保存的值。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>构建完成的可释放值的普通字典，缺键时返回指定默认值。</returns>
	public static DisposableDictionary<TKey, TElement> ToDisposableDictionarySafety<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector, TElement defaultValue) where TElement : IDisposable
	{
		var result = new DisposableDictionary<TKey, TElement>((source as ICollection<TSource>)?.Count ?? 0)
		{
			FallbackValue = defaultValue
		};
		FillDictionary(source, result, keySelector, elementSelector);
		return result;
	}

	/// <summary>
	/// 按输入顺序将转换结果写入可释放值的普通字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素异步计算字典中保存的值。</param>
	/// <returns>构建完成的可释放值的普通字典，缺键时返回值类型的默认值。</returns>
	public static Task<DisposableDictionary<TKey, TElement>> ToDisposableDictionarySafetyAsync<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, Task<TElement>> elementSelector) where TElement : IDisposable
	{
		return source.ToDisposableDictionarySafetyAsync(keySelector, elementSelector, default);
	}

	/// <summary>
	/// 按输入顺序将转换结果写入可释放值的普通字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素异步计算字典中保存的值。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>构建完成的可释放值的普通字典，缺键时返回指定默认值。</returns>
	public static async Task<DisposableDictionary<TKey, TElement>> ToDisposableDictionarySafetyAsync<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, Task<TElement>> elementSelector, TElement defaultValue) where TElement : IDisposable
	{
		var pairs = await source.SelectAsync(async item => (Key: keySelector(item), Value: await elementSelector(item)));
		return pairs.ToDisposableDictionarySafety(pair => pair.Key, pair => pair.Value, defaultValue);
	}

	/// <summary>
	/// 按输入顺序将原始元素写入支持空键的并发字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <returns>构建完成的支持空键的并发字典，缺键时返回值类型的默认值。</returns>
	public static NullableConcurrentDictionary<TKey, TSource> ToConcurrentDictionary<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector)
	{
		return ToConcurrentDictionary<TSource, TKey, TSource>(source, keySelector, static item => item, default);
	}

	/// <summary>
	/// 按输入顺序将原始元素写入支持空键的并发字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>构建完成的支持空键的并发字典，缺键时返回指定默认值。</returns>
	public static NullableConcurrentDictionary<TKey, TSource> ToConcurrentDictionary<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, TSource defaultValue)
	{
		return ToConcurrentDictionary<TSource, TKey, TSource>(source, keySelector, static item => item, defaultValue);
	}

	/// <summary>
	/// 按输入顺序将转换结果写入支持空键的并发字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素计算字典中保存的值。</param>
	/// <returns>构建完成的支持空键的并发字典，缺键时返回值类型的默认值。</returns>
	public static NullableConcurrentDictionary<TKey, TElement> ToConcurrentDictionary<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector)
	{
		return ToConcurrentDictionary<TSource, TKey, TElement>(source, keySelector, elementSelector, default);
	}

	/// <summary>
	/// 按输入顺序将转换结果写入支持空键的并发字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素计算字典中保存的值。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>构建完成的支持空键的并发字典，缺键时返回指定默认值。</returns>
	public static NullableConcurrentDictionary<TKey, TElement> ToConcurrentDictionary<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector, TElement defaultValue)
	{
		var result = new NullableConcurrentDictionary<TKey, TElement>
		{
			FallbackValue = defaultValue
		};
		FillDictionary(source, result, keySelector, elementSelector);
		return result;
	}

	/// <summary>
	/// 按输入顺序将转换结果写入支持空键的并发字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素异步计算字典中保存的值。</param>
	/// <returns>构建完成的支持空键的并发字典，缺键时返回值类型的默认值。</returns>
	public static Task<NullableConcurrentDictionary<TKey, TElement>> ToConcurrentDictionaryAsync<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, Task<TElement>> elementSelector)
	{
		return source.ToConcurrentDictionaryAsync(keySelector, elementSelector, default);
	}

	/// <summary>
	/// 按输入顺序将转换结果写入支持空键的并发字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素异步计算字典中保存的值。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>构建完成的支持空键的并发字典，缺键时返回指定默认值。</returns>
	public static async Task<NullableConcurrentDictionary<TKey, TElement>> ToConcurrentDictionaryAsync<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, Task<TElement>> elementSelector, TElement defaultValue)
	{
		var pairs = await source.SelectAsync(async item => (Key: keySelector(item), Value: await elementSelector(item)));
		return pairs.ToConcurrentDictionary(pair => pair.Key, pair => pair.Value, defaultValue);
	}

	/// <summary>
	/// 按输入顺序将原始元素写入可释放值的并发字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <returns>构建完成的可释放值的并发字典，缺键时返回值类型的默认值。</returns>
	public static DisposableConcurrentDictionary<TKey, TSource> ToDisposableConcurrentDictionary<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector) where TSource : IDisposable
	{
		return ToDisposableConcurrentDictionary<TSource, TKey, TSource>(source, keySelector, static item => item, default);
	}

	/// <summary>
	/// 按输入顺序将原始元素写入可释放值的并发字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>构建完成的可释放值的并发字典，缺键时返回指定默认值。</returns>
	public static DisposableConcurrentDictionary<TKey, TSource> ToDisposableConcurrentDictionary<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, TSource defaultValue) where TSource : IDisposable
	{
		return ToDisposableConcurrentDictionary<TSource, TKey, TSource>(source, keySelector, static item => item, defaultValue);
	}

	/// <summary>
	/// 按输入顺序将转换结果写入可释放值的并发字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素计算字典中保存的值。</param>
	/// <returns>构建完成的可释放值的并发字典，缺键时返回值类型的默认值。</returns>
	public static DisposableConcurrentDictionary<TKey, TElement> ToDisposableConcurrentDictionary<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector) where TElement : IDisposable
	{
		return ToDisposableConcurrentDictionary<TSource, TKey, TElement>(source, keySelector, elementSelector, default);
	}

	/// <summary>
	/// 按输入顺序将转换结果写入可释放值的并发字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素计算字典中保存的值。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>构建完成的可释放值的并发字典，缺键时返回指定默认值。</returns>
	public static DisposableConcurrentDictionary<TKey, TElement> ToDisposableConcurrentDictionary<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector, TElement defaultValue) where TElement : IDisposable
	{
		var result = new DisposableConcurrentDictionary<TKey, TElement>
		{
			FallbackValue = defaultValue
		};
		FillDictionary(source, result, keySelector, elementSelector);
		return result;
	}

	/// <summary>
	/// 按输入顺序将转换结果写入可释放值的并发字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素异步计算字典中保存的值。</param>
	/// <returns>构建完成的可释放值的并发字典，缺键时返回值类型的默认值。</returns>
	public static Task<DisposableConcurrentDictionary<TKey, TElement>> ToDisposableConcurrentDictionaryAsync<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, Task<TElement>> elementSelector) where TElement : IDisposable
	{
		return source.ToDisposableConcurrentDictionaryAsync(keySelector, elementSelector, default);
	}

	/// <summary>
	/// 按输入顺序将转换结果写入可释放值的并发字典，同键时后项覆盖前项。
	/// </summary>
	/// <param name="source">按枚举顺序提供元素的输入序列。</param>
	/// <param name="keySelector">从当前元素中取出字典键。</param>
	/// <param name="elementSelector">从当前元素异步计算字典中保存的值。</param>
	/// <param name="defaultValue">读取不存在的键时返回的值。</param>
	/// <returns>构建完成的可释放值的并发字典，缺键时返回指定默认值。</returns>
	public static async Task<DisposableConcurrentDictionary<TKey, TElement>> ToDisposableConcurrentDictionaryAsync<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, Task<TElement>> elementSelector, TElement defaultValue) where TElement : IDisposable
	{
		var pairs = await source.SelectAsync(async item => (Key: keySelector(item), Value: await elementSelector(item)));
		return pairs.ToDisposableConcurrentDictionary(pair => pair.Key, pair => pair.Value, defaultValue);
	}

	/// <summary>
	/// 依次写入映射结果，同键只保留最后一次写入的值，无需为输入再创建列表。
	/// </summary>
	/// <param name="source">按原始顺序提供元素的序列。</param>
	/// <param name="result">以可空键包装类型存储结果的目标字典。</param>
	/// <param name="keySelector">根据当前元素选择目标键。</param>
	/// <param name="elementSelector">根据当前元素计算要保存的值。</param>
	private static void FillDictionary<TSource, TKey, TElement>(IEnumerable<TSource> source, IDictionary<NullObject<TKey>, TElement> result, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector)
	{
		foreach (var item in source)
		{
			result[keySelector(item)] = elementSelector(item);
		}
	}
}

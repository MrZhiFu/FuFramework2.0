using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 在并发字典中保存空键，缺少键时返回指定的默认值。
/// </summary>
/// <typeparam name="TKey">键的类型</typeparam>
/// <typeparam name="TValue">值的类型</typeparam>
public class NullableConcurrentDictionary<TKey, TValue> : ConcurrentDictionary<NullObject<TKey>, TValue>
{
	/// <summary>
	/// 获取或设置当键不存在时返回的默认值。
	/// </summary>
	internal TValue FallbackValue { get; set; }

	/// <summary>
	/// 获取或设置指定键的值。
	/// </summary>
	/// <param name="key">键。</param>
	public new TValue this[NullObject<TKey> key]
	{
		get
		{
			if (!base.TryGetValue(key, out TValue value))
			{
				return FallbackValue;
			}
			return value;
		}
		set
		{
			base[key] = value;
		}
	}

	/// <summary>
	/// 读取第一个匹配项的值，赋值时更新所有匹配项。
	/// </summary>
	/// <param name="condition">用于判断键值对是否匹配的条件。</param>
	public TValue this[Func<KeyValuePair<TKey, TValue>, bool> condition]
	{
		get
		{
			foreach (var pair in this)
			{
				if (condition(new KeyValuePair<TKey, TValue>(pair.Key.item, pair.Value))) return pair.Value;
			}

			return FallbackValue;
		}
		set
		{
			foreach (var pair in this)
			{
				if (condition(new KeyValuePair<TKey, TValue>(pair.Key.item, pair.Value))) this[pair.Key] = value;
			}
		}
	}

	/// <summary>
	/// 读取第一个匹配项的值，赋值时更新所有匹配项。
	/// </summary>
	/// <param name="condition">用于判断键和值是否匹配的条件。</param>
	public TValue this[Func<TKey, TValue, bool> condition]
	{
		get
		{
			foreach (var pair in this)
			{
				if (condition(pair.Key.item, pair.Value)) return pair.Value;
			}

			return FallbackValue;
		}
		set
		{
			foreach (var pair in this)
			{
				if (condition(pair.Key.item, pair.Value)) this[pair.Key] = value;
			}
		}
	}

	/// <summary>
	/// 读取第一个匹配项的值，赋值时更新所有匹配项。
	/// </summary>
	/// <param name="condition">用于判断键是否匹配的条件。</param>
	public TValue this[Func<TKey, bool> condition]
	{
		get
		{
			foreach (var pair in this)
			{
				if (condition(pair.Key.item)) return pair.Value;
			}

			return FallbackValue;
		}
		set
		{
			foreach (var pair in this)
			{
				if (condition(pair.Key.item)) this[pair.Key] = value;
			}
		}
	}

	/// <summary>
	/// 读取第一个匹配项的值，赋值时更新所有匹配项。
	/// </summary>
	/// <param name="condition">用于判断值是否匹配的条件。</param>
	public TValue this[Func<TValue, bool> condition]
	{
		get
		{
			foreach (var pair in this)
			{
				if (condition(pair.Value)) return pair.Value;
			}

			return FallbackValue;
		}
		set
		{
			foreach (var pair in this)
			{
				if (condition(pair.Value)) this[pair.Key] = value;
			}
		}
	}

	/// <summary>
	/// 获取或设置指定键的值。
	/// </summary>
	/// <param name="key">键。</param>
	public TValue this[TKey key]
	{
		get
		{
			if (!base.TryGetValue(new NullObject<TKey>(key), out TValue value))
			{
				return FallbackValue;
			}
			return value;
		}
		set
		{
			base[new NullObject<TKey>(key)] = value;
		}
	}

	/// <summary>
	/// 初始化一个新的 <see cref="T:FuFramework.Utility.Extensions.NullableConcurrentDictionary`2" /> 实例。
	/// </summary>
	public NullableConcurrentDictionary() { }

	/// <summary>
	/// 使用指定的默认值初始化一个新的 <see cref="T:FuFramework.Utility.Extensions.NullableConcurrentDictionary`2" /> 实例。
	/// </summary>
	/// <param name="fallbackValue">当键不存在时返回的默认值。</param>
	public NullableConcurrentDictionary(TValue fallbackValue)
	{
		FallbackValue = fallbackValue;
	}

	/// <summary>
	/// 使用指定的并发级别和初始容量初始化一个新的 <see cref="T:FuFramework.Utility.Extensions.NullableConcurrentDictionary`2" /> 实例。
	/// </summary>
	/// <param name="concurrencyLevel">并发级别。</param>
	/// <param name="capacity">初始容量。</param>
	public NullableConcurrentDictionary(int concurrencyLevel, int capacity)
		: base(concurrencyLevel, capacity) { }

	/// <summary>
	/// 使用指定的比较器初始化一个新的 <see cref="T:FuFramework.Utility.Extensions.NullableConcurrentDictionary`2" /> 实例。
	/// </summary>
	/// <param name="comparer">用于比较键的比较器。</param>
	public NullableConcurrentDictionary(IEqualityComparer<NullObject<TKey>> comparer)
		: base(comparer) { }

	/// <summary>
	/// 判断字典中是否包含指定的键。
	/// </summary>
	/// <param name="key">键。</param>
	/// <returns>如果包含指定的键，则返回 true；否则返回 false。</returns>
	public bool ContainsKey(TKey key)
	{
		return base.ContainsKey(new NullObject<TKey>(key));
	}

	/// <summary>
	/// 尝试添加一个键值对。
	/// </summary>
	/// <param name="key">键。</param>
	/// <param name="value">值。</param>
	/// <returns>如果成功添加，则返回 true；否则返回 false。</returns>
	public bool TryAdd(TKey key, TValue value)
	{
		return base.TryAdd(new NullObject<TKey>(key), value);
	}

	/// <summary>
	/// 尝试移除一个键值对。
	/// </summary>
	/// <param name="key">键。</param>
	/// <param name="value">移除的值。</param>
	/// <returns>如果成功移除，则返回 true；否则返回 false。</returns>
	public bool TryRemove(TKey key, out TValue value)
	{
		return base.TryRemove(new NullObject<TKey>(key), out value);
	}

	/// <summary>
	/// 尝试更新一个键值对。
	/// </summary>
	/// <param name="key">键。</param>
	/// <param name="value">新的值。</param>
	/// <param name="comparisionValue">比较值。</param>
	/// <returns>如果成功更新，则返回 true；否则返回 false。</returns>
	public bool TryUpdate(TKey key, TValue value, TValue comparisionValue)
	{
		return base.TryUpdate(new NullObject<TKey>(key), value, comparisionValue);
	}

	/// <summary>
	/// 尝试获取指定键的值。
	/// </summary>
	/// <param name="key">键。</param>
	/// <param name="value">获取的值。</param>
	/// <returns>如果成功获取，则返回 true；否则返回 false。</returns>
	public bool TryGetValue(TKey key, out TValue value)
	{
		return base.TryGetValue(new NullObject<TKey>(key), out value);
	}

	/// <summary>
	/// 从 <see cref="T:System.Collections.Generic.Dictionary`2" /> 隐式转换为 <see cref="T:FuFramework.Utility.Extensions.NullableConcurrentDictionary`2" />。
	/// </summary>
	/// <param name="dic">要转换的字典。</param>
	/// <returns>复制全部键值并支持空键的独立字典。</returns>
	public static implicit operator NullableConcurrentDictionary<TKey, TValue>(Dictionary<TKey, TValue> dic)
	{
		var nullableConcurrentDictionary = new NullableConcurrentDictionary<TKey, TValue>();
		foreach (var item in dic)
		{
			nullableConcurrentDictionary[item.Key] = item.Value;
		}
		return nullableConcurrentDictionary;
	}

	/// <summary>
	/// 从 <see cref="T:System.Collections.Concurrent.ConcurrentDictionary`2" /> 隐式转换为 <see cref="T:FuFramework.Utility.Extensions.NullableConcurrentDictionary`2" />。
	/// </summary>
	/// <param name="dic">要转换的并发字典。</param>
	/// <returns>复制全部键值并支持空键的独立字典。</returns>
	public static implicit operator NullableConcurrentDictionary<TKey, TValue>(ConcurrentDictionary<TKey, TValue> dic)
	{
		var nullableConcurrentDictionary = new NullableConcurrentDictionary<TKey, TValue>();
		foreach (var item in dic)
		{
			nullableConcurrentDictionary[item.Key] = item.Value;
		}
		return nullableConcurrentDictionary;
	}

	/// <summary>
	/// 从 <see cref="T:FuFramework.Utility.Extensions.NullableConcurrentDictionary`2" /> 隐式转换为 <see cref="T:System.Collections.Concurrent.ConcurrentDictionary`2" />。
	/// </summary>
	/// <param name="dic">要转换的字典。</param>
	/// <returns>解除键包装后的独立字典，原键必须能作为非空字典键。</returns>
	public static implicit operator ConcurrentDictionary<TKey, TValue>(NullableConcurrentDictionary<TKey, TValue> dic)
	{
		var concurrentDictionary = new ConcurrentDictionary<TKey, TValue>();
		foreach (var item in dic)
		{
			concurrentDictionary[item.Key] = item.Value;
		}
		return concurrentDictionary;
	}
}

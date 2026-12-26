using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 使用包装键保存空键，缺少键时返回指定的默认值。
/// </summary>
/// <typeparam name="TKey">键的类型</typeparam>
/// <typeparam name="TValue">值的类型</typeparam>
public class NullableDictionary<TKey, TValue> : Dictionary<NullObject<TKey>, TValue>
{
	/// <summary>
	/// 索引器查询不到指定键或匹配项时返回的值。
	/// </summary>
	internal TValue FallbackValue { get; set; }

	/// <summary>
	/// 获取或设置指定键的值
	/// </summary>
	/// <param name="key">键</param>
	public new TValue this[NullObject<TKey> key]
	{
		get
		{
			if (!TryGetValue(key, out var value))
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
	/// 获取或设置指定键的值
	/// </summary>
	/// <param name="key">键</param>
	public TValue this[TKey key]
	{
		get
		{
			if (!TryGetValue(new NullObject<TKey>(key), out var value))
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
	/// 初始化一个空的 NullableDictionary 实例
	/// </summary>
	public NullableDictionary() { }

	/// <summary>
	/// 使用指定的默认值初始化 NullableDictionary 实例
	/// </summary>
	/// <param name="fallbackValue">当键不存在时返回的默认值</param>
	public NullableDictionary(TValue fallbackValue)
	{
		FallbackValue = fallbackValue;
	}

	/// <summary>
	/// 使用指定的初始容量初始化 NullableDictionary 实例
	/// </summary>
	/// <param name="capacity">字典的初始容量</param>
	public NullableDictionary(int capacity)
		: base(capacity) { }

	/// <summary>
	/// 使用指定的比较器初始化 NullableDictionary 实例
	/// </summary>
	/// <param name="comparer">用于键的比较器</param>
	public NullableDictionary(IEqualityComparer<NullObject<TKey>> comparer)
		: base(comparer) { }

	/// <summary>
	/// 使用指定的初始容量和比较器初始化 NullableDictionary 实例
	/// </summary>
	/// <param name="capacity">字典的初始容量</param>
	/// <param name="comparer">用于键的比较器</param>
	public NullableDictionary(int capacity, IEqualityComparer<NullObject<TKey>> comparer)
		: base(capacity, comparer) { }

	/// <summary>
	/// 使用指定的字典初始化 NullableDictionary 实例
	/// </summary>
	/// <param name="dictionary">用于初始化字典的键值对集合</param>
	public NullableDictionary(IDictionary<NullObject<TKey>, TValue> dictionary)
		: base(dictionary) { }

	/// <summary>
	/// 使用指定的字典和比较器初始化 NullableDictionary 实例
	/// </summary>
	/// <param name="dictionary">用于初始化字典的键值对集合</param>
	/// <param name="comparer">用于键的比较器</param>
	public NullableDictionary(IDictionary<NullObject<TKey>, TValue> dictionary, IEqualityComparer<NullObject<TKey>> comparer)
		: base(dictionary, comparer) { }

	/// <summary>
	/// 判断字典是否包含指定的键
	/// </summary>
	/// <param name="key">键</param>
	/// <returns>如果包含则返回 true，否则返回 false</returns>
	public bool ContainsKey(TKey key)
	{
		return base.ContainsKey(new NullObject<TKey>(key));
	}

	/// <summary>
	/// 向字典中添加键值对
	/// </summary>
	/// <param name="key">键</param>
	/// <param name="value">值</param>
	public void Add(TKey key, TValue value)
	{
		base.Add(new NullObject<TKey>(key), value);
	}

	/// <summary>
	/// 从字典中移除指定的键
	/// </summary>
	/// <param name="key">键</param>
	/// <returns>如果成功移除则返回 true，否则返回 false</returns>
	public bool Remove(TKey key)
	{
		return base.Remove(new NullObject<TKey>(key));
	}

	/// <summary>
	/// 尝试获取指定键的值
	/// </summary>
	/// <param name="key">键</param>
	/// <param name="value">输出参数，存储找到的值</param>
	/// <returns>如果找到则返回 true，否则返回 false</returns>
	public bool TryGetValue(TKey key, out TValue value)
	{
		return base.TryGetValue(new NullObject<TKey>(key), out value);
	}

	/// <summary>
	/// 从 Dictionary&lt;TKey, TValue&gt; 隐式转换为 NullableDictionary&lt;TKey, TValue&gt;
	/// </summary>
	/// <param name="dic">源字典</param>
	/// <returns>转换后的 NullableDictionary 实例</returns>
	public static implicit operator NullableDictionary<TKey, TValue>(Dictionary<TKey, TValue> dic)
	{
		var nullableDictionary = new NullableDictionary<TKey, TValue>();
		foreach (var item in dic)
		{
			nullableDictionary[item.Key] = item.Value;
		}
		return nullableDictionary;
	}

	/// <summary>
	/// 从 ConcurrentDictionary&lt;TKey, TValue&gt; 隐式转换为 NullableDictionary&lt;TKey, TValue&gt;
	/// </summary>
	/// <param name="dic">源字典</param>
	/// <returns>复制全部键值并支持空键的独立字典。</returns>
	public static implicit operator NullableDictionary<TKey, TValue>(ConcurrentDictionary<TKey, TValue> dic)
	{
		var nullableDictionary = new NullableDictionary<TKey, TValue>();
		foreach (var item in dic)
		{
			nullableDictionary[item.Key] = item.Value;
		}
		return nullableDictionary;
	}

	/// <summary>
	/// 从 NullableDictionary{TKey, TValue} 隐式转换为 Dictionary{TKey, TValue}
	/// </summary>
	/// <param name="dic">源字典</param>
	/// <returns>解除键包装后的独立字典，原键必须能作为非空字典键。</returns>
	public static implicit operator Dictionary<TKey, TValue>(NullableDictionary<TKey, TValue> dic)
	{
		var dictionary = new Dictionary<TKey, TValue>();
		foreach (var item in dic)
		{
			dictionary[item.Key] = item.Value;
		}
		return dictionary;
	}
}

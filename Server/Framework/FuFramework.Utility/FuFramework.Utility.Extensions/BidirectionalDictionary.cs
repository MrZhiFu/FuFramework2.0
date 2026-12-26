using System;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 双向字典，实现键和值的双向映射。
/// </summary>
/// <typeparam name="TKey">键的类型。</typeparam>
/// <typeparam name="TValue">值的类型。</typeparam>
public class BidirectionalDictionary<TKey, TValue>
{
	/// <summary>
	/// 根据原键查找值。
	/// </summary>
	private readonly Dictionary<TKey, TValue> m_forwardDictionary;

	/// <summary>
	/// 根据值反查唯一的原键。
	/// </summary>
	private readonly Dictionary<TValue, TKey> m_reverseDictionary;

	/// <summary>
	/// 初始化 <see cref="T:FuFramework.Utility.Extensions.BidirectionalDictionary`2" /> 类的新实例。
	/// </summary>
	/// <param name="initialCapacity">两个方向的初始容量。</param>
	public BidirectionalDictionary(int initialCapacity = 8)
	{
		m_forwardDictionary = new Dictionary<TKey, TValue>(initialCapacity);
		m_reverseDictionary = new Dictionary<TValue, TKey>(initialCapacity);
	}

	/// <summary>
	/// 尝试根据值获取对应的键。
	/// </summary>
	/// <param name="value">要查找的值。</param>
	/// <param name="key">查找到的键。</param>
	/// <returns>如果成功找到键，则为 true；否则为 false。</returns>
	public bool TryGetKey(TValue value, out TKey key)
	{
		return m_reverseDictionary.TryGetValue(value, out key);
	}

	/// <summary>
	/// 尝试根据键获取对应的值。
	/// </summary>
	/// <param name="key">要查找的键。</param>
	/// <param name="value">查找到的值。</param>
	/// <returns>如果成功找到值，则为 true；否则为 false。</returns>
	public bool TryGetValue(TKey key, out TValue value)
	{
		return m_forwardDictionary.TryGetValue(key, out value);
	}

	/// <summary>
	/// 清空双向字典中的所有键值对。
	/// </summary>
	public void Clear()
	{
		m_forwardDictionary.Clear();
		m_reverseDictionary.Clear();
	}

	/// <summary>
	/// 尝试向双向字典中添加键值对。
	/// </summary>
	/// <param name="key">要添加的键。</param>
	/// <param name="value">要添加的值。</param>
	/// <returns>如果成功添加键值对，则为 true；否则为 false。</returns>
	public bool TryAdd(TKey key, TValue value)
	{
		ArgumentNullException.ThrowIfNull(key);
		ArgumentNullException.ThrowIfNull(value);
		if (m_forwardDictionary.ContainsKey(key) || m_reverseDictionary.ContainsKey(value)) return false;

		m_forwardDictionary.Add(key, value);
		try
		{
			m_reverseDictionary.Add(value, key);
			return true;
		}
		catch
		{
			m_forwardDictionary.Remove(key);
			throw;
		}
	}
}

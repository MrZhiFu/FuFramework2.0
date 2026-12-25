using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	/// <summary>
	/// 双向字典。
	/// 功能：
	///     1. 键值对可以双向查找(即通过键或值进行查找)。
	///     2. 支持通过键或值进行添加、移除、查找等操作。
	/// 实现原理：使用两个字典，一个正向字典(键 -> 值)，一个反向字典(值 -> 键)。
	///         正向字典用于通过键查找值，反向字典用于通过值查找键。
	///
	/// </summary>
	/// <typeparam name="TKey"></typeparam>
	/// <typeparam name="TValue"></typeparam>
	public class FuBidirectionalDictionary<TKey, TValue>
	{
		/// <summary>
		/// 正向字典, 键 -> 值
		/// </summary>
		private readonly Dictionary<TKey, TValue> m_forwardDict;

		/// <summary>
		/// 反向字典, 值 -> 键
		/// </summary>
		private readonly Dictionary<TValue, TKey> m_reverseDict;


		/// <summary>
		/// 键值对数量。
		/// </summary>
		public int Count { get; private set; }

		/// <summary>
		/// 全部值的只读集合（反向字典的键集，遍历用）。
		/// </summary>
		public ICollection<TValue> Values => m_reverseDict.Keys;


		public FuBidirectionalDictionary(int capacity = 8)
		{
			Count         = 0;
			m_forwardDict = new Dictionary<TKey, TValue>(capacity);
			m_reverseDict = new Dictionary<TValue, TKey>(capacity);
		}


		/// <summary>
		/// 尝试通过值获取键。
		/// </summary>
		/// <param name="value"></param>
		/// <param name="key"></param>
		/// <returns></returns>
		public bool TryGetKeyByValue(TValue value, out TKey key) => m_reverseDict.TryGetValue(value, out key);


		/// <summary>
		/// 尝试通过键获取值。
		/// </summary>
		/// <param name="key"></param>
		/// <param name="value"></param>
		/// <returns></returns>
		public bool TryGetValueByKey(TKey key, out TValue value) => m_forwardDict.TryGetValue(key, out value);

		/// <summary>
		/// 尝试添加键值对。
		/// </summary>
		/// <param name="key">要添加的键。</param>
		/// <param name="value">与键对应的值。</param>
		/// <returns>添加成功返回 true，键或值已存在时返回 false。</returns>
		/// <exception cref="System.ArgumentNullException">键为 null，或键不存在且值为 null。</exception>
		public bool TryAdd(TKey key, TValue value)
		{
			if (value is null)
			{
				if (m_forwardDict.ContainsKey(key)) return false;

				throw new System.ArgumentNullException(nameof(value), "[FuBidirectionalDictionary] 值不能为空。");
			}

			if (!m_forwardDict.TryAdd(key, value)) return false;

			// 反向字典可能已被其它 key 占用同一 value：用 TryAdd 而非 Add（不抛异常），
			// 失败时回滚正向写入，保持 Try 语义（不产生半写入状态）
			if (!m_reverseDict.TryAdd(value, key))
			{
				m_forwardDict.Remove(key);
				return false;
			}

			Count++;
			return true;
		}

		/// <summary>
		/// 尝试通过键移除键值对。
		/// </summary>
		/// <param name="key"></param>
		/// <returns></returns>
		public bool TryRemoveByKey(TKey key)
		{
			if (!m_forwardDict.Remove(key, out var value)) return false;
			m_reverseDict.Remove(value);
			Count--;
			return true;
		}

		/// <summary>
		/// 尝试通过值移除键值对。
		/// </summary>
		/// <param name="value"></param>
		/// <returns></returns>
		public bool TryRemoveByValue(TValue value)
		{
			if (!m_reverseDict.Remove(value, out var key)) return false;
			m_forwardDict.Remove(key);
			Count--;
			return true;
		}

		/// <summary>
		/// 清空字典。
		/// </summary>
		public void Clear()
		{
			Count = 0;
			m_forwardDict.Clear();
			m_reverseDict.Clear();
		}
	}
}

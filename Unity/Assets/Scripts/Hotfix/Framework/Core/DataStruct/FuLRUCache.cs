using System;
using System.Collections.Generic;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace 禁用命名空间检查
// ReSharper disable once InconsistentNaming 禁用命名风格检查
namespace Hotfix.Framework.Core
{
	/// <summary>
	/// 泛型 LRU（最近最少使用）缓存器。
	/// 功能：
	///     1. 提供泛型 LRU 缓存机制，支持任意 Key/Value 类型。
	///     2. 支持设置最大容量，超出容量时自动淘汰最少使用的项。
	///     3. 通过构造函数注入驱逐回调，由调用方自行处理资源释放。
	///     4. 支持清空全部缓存并触发驱逐回调。
	/// </summary>
	/// <typeparam name="TKey">缓存键类型</typeparam>
	/// <typeparam name="TValue">缓存值类型</typeparam>
	public sealed class FuLRUCache<TKey, TValue>
	{
		/// <summary>
		/// 缓存项
		/// </summary>
		private sealed class CacheItem
		{
			/// <summary>
			/// 缓存的 Key
			/// </summary>
			public readonly TKey m_Key;

			/// <summary>
			/// 缓存的 Value
			/// </summary>
			public TValue m_Value;

			public CacheItem(TKey key, TValue value)
			{
				m_Key   = key;
				m_Value = value;
			}
		}

		/// <summary>
		/// 默认最大容量
		/// </summary>
		private const int DEFAULT_CAPACITY = 64;

		/// <summary>
		/// 最大容量
		/// </summary>
		private readonly int m_capacity;

		/// <summary>
		/// 缓存字典，Key 为缓存键，Value 为链表节点（实现 O(1) 查找 + O(1) 链表移动）
		/// </summary>
		private readonly Dictionary<TKey, LinkedListNode<CacheItem>> m_cacheDict;

		/// <summary>
		/// 最近使用列表（链表头为最近使用，链表尾为最少使用）
		/// </summary>
		private readonly LinkedList<CacheItem> m_lruList;

		/// <summary>
		/// 驱逐回调，参数为（被驱逐的 Key, 被驱逐的 Value）
		/// </summary>
		private readonly Action<TKey, TValue> m_onEvict;

		/// <summary>
		/// 当前缓存数量
		/// </summary>
		public int Count => m_cacheDict.Count;

		/// <summary>
		/// 最大容量
		/// </summary>
		public int Capacity => m_capacity;

		/// <summary>
		/// 初始化 LRU 缓存器的新实例。
		/// </summary>
		/// <param name="capacity">最大容量，默认为 64，必须大于 0</param>
		/// <param name="onEvict">缓存更新后用旧键值通知调用方释放资源。单项回调异常会记录日志，不向外传播或中断后续通知。</param>
		/// <exception cref="ArgumentOutOfRangeException">maxCapacity 小于等于 0 时抛出</exception>
		public FuLRUCache(int capacity = DEFAULT_CAPACITY, Action<TKey, TValue> onEvict = null)
		{
			if (capacity <= 0)
				throw new ArgumentOutOfRangeException(nameof(capacity), "最大容量必须大于 0");

			m_capacity  = capacity;
			m_cacheDict = new Dictionary<TKey, LinkedListNode<CacheItem>>(capacity);
			m_lruList   = new LinkedList<CacheItem>();
			m_onEvict   = onEvict;
		}

		/// <summary>
		/// 尝试获取缓存的值，并将该项移动到最近使用位置。
		/// </summary>
		/// <param name="key">缓存键</param>
		/// <param name="value">获取到的值，未找到时为 default</param>
		/// <returns>找到返回 true，否则返回 false</returns>
		public bool TryGet(TKey key, out TValue value)
		{
			if (!m_cacheDict.TryGetValue(key, out var node))
			{
				value = default;
				return false;
			}

			// 移动到最近使用的位置
			m_lruList.Remove(node);
			m_lruList.AddFirst(node);
			value = node.Value.m_Value;
			return true;
		}

		/// <summary>
		/// 获取缓存的值，并将该项移动到最近使用位置。
		/// 未找到时返回 default(TValue)。
		/// 注意：对于值类型，无法区分"未找到"和"值为 default"，推荐使用 TryGet。
		/// </summary>
		/// <param name="key">缓存键</param>
		/// <returns>缓存的值，未找到时返回 default(TValue)</returns>
		public TValue Get(TKey key)
		{
			TryGet(key, out var value);
			return value;
		}

		/// <summary>
		/// 添加或更新缓存项。
		/// 如果 Key 已存在，则先更新为新值并移到最近使用位置，最后再触发旧值的 onEvict。
		/// 如果 Key 不存在且缓存已满，则先移除最少使用的项并添加新项，最后再触发被移除项的 onEvict。
		/// </summary>
		/// <param name="key">缓存键</param>
		/// <param name="value">缓存值</param>
		public void Put(TKey key, TValue value)
		{
			if (m_cacheDict.TryGetValue(key, out var existingNode))
			{
				// 替换已有项：先完成状态更新（改值 + 移到链表头），最后再回调驱逐旧值。
				// 若先回调，回调内对同 Key 再次 Remove/Put 时 existingNode 已被移出链表，随后的 Remove 会抛 InvalidOperationException。
				var cacheItem = existingNode.Value;
				var oldValue  = cacheItem.m_Value;
				cacheItem.m_Value = value;
				m_lruList.Remove(existingNode);
				m_lruList.AddFirst(existingNode);
				NotifyEvicted(key, oldValue);
			}
			else
			{
				// 回调可能重入 Put，必须等新项入缓存后再通知。
				CacheItem evicted = null;
				if (m_cacheDict.Count >= m_capacity)
				{
					var lastNode = m_lruList.Last;
					evicted = lastNode.Value;
					m_lruList.Remove(lastNode);
					m_cacheDict.Remove(evicted.m_Key);
				}

				// 添加新项
				var newItem = new CacheItem(key, value);
				var newNode = m_lruList.AddFirst(newItem);
				m_cacheDict[key] = newNode;
				if (evicted != null) NotifyEvicted(evicted.m_Key, evicted.m_Value);
			}
		}

		/// <summary>
		/// 移除指定 Key 的缓存项，并触发驱逐回调。
		/// </summary>
		/// <param name="key">缓存键</param>
		/// <returns>成功移除返回 true，Key 不存在返回 false</returns>
		public bool Remove(TKey key)
		{
			if (!m_cacheDict.TryGetValue(key, out var node))
				return false;

			var cacheItem = node.Value;
			m_lruList.Remove(node);
			m_cacheDict.Remove(key);
			NotifyEvicted(cacheItem.m_Key, cacheItem.m_Value);
			return true;
		}

		/// <summary>
		/// 清空全部缓存，对每个缓存项触发驱逐回调。
		/// </summary>
		public void Clear()
		{
			if (m_onEvict == null || m_lruList.Count == 0)
			{
				m_cacheDict.Clear();
				m_lruList.Clear();
				return;
			}

			// 先快照、再清空、最后回调：OnEvict 可能重入（回调里再 Put/Clear），
			// 原实现边遍历链表边回调，重入即抛 InvalidOperationException 且 m_cacheDict.Clear() 永不执行
			var snapshot = new CacheItem[m_lruList.Count];
			m_lruList.CopyTo(snapshot, 0);

			m_cacheDict.Clear();
			m_lruList.Clear();

			for (var i = 0; i < snapshot.Length; i++)
			{
				NotifyEvicted(snapshot[i].m_Key, snapshot[i].m_Value);
			}
		}

		/// <summary>
		/// 隔离单项驱逐回调异常，避免中断后续通知。
		/// </summary>
		/// <param name="key">驱逐键。</param>
		/// <param name="value">驱逐前的值。</param>
		private void NotifyEvicted(TKey key, TValue value)
		{
			try
			{
				m_onEvict?.Invoke(key, value);
			}
			catch (Exception e)
			{
				FuLogger.LogError($"缓存驱逐回调异常：{e}");
			}
		}
	}
}
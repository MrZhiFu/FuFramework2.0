using System;
using System.Collections.Generic;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Config;
using Hotfix.Framework.Core;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.RedDot
{
	/// <summary>
	/// RedDotModule 公开 API
	/// </summary>
	public partial class RedDotModule
	{
		/// <summary>
		/// SyncDynamicNode 的复用缓存：本次同步收集到的"新增 id"集合。
		/// 列表类红点高频刷新时复用同一实例，避免每次调用分配 HashSet 造成高频 GC。
		/// 仅由 SyncDynamicNode 单线程使用，调用前先 Clear。
		/// </summary>
		private readonly HashSet<long> m_syncNewIdSet = new();

		/// <summary>
		/// SyncDynamicNode 的复用缓存：本次同步待移除的 id 列表（复用避免每次分配 List）。
		/// </summary>
		private readonly List<long> m_syncRemovedIdList = new();

		#region 注册

		/// <summary>
		/// 注册红点
		/// </summary>
		/// <param name="key">红点节点 Key</param>
		/// <param name="calculator">返回红点数量的计算函数</param>
		/// <param name="triggerEvents">触发重算的事件参数类型列表(可变参数，如 typeof(BagChangedEventArgs))</param>
		public void Register(RedDotKey key, Func<int> calculator, params Type[] triggerEvents)
		{
			if (!sr_nodeDict.TryGetValue(key, out var node))
			{
				FuLogger.LogError($"Register 未找到节点: {key}");
				return;
			}

			if (node.GetChildren().Count > 0)
			{
				FuLogger.LogError($"Register 只能给叶子节点注册 Calculator: {key}");
				return;
			}

			RegisterInternal(node, calculator, triggerEvents);
		}

		/// <summary>
		/// 注销红点
		/// </summary>
		/// <param name="key">红点节点 Key</param>
		public void Unregister(RedDotKey key)
		{
			if (!sr_nodeDict.TryGetValue(key, out var node)) return;
			UnregisterInternal(node);
		}

		#endregion

		#region 状态查询

		/// <summary>
		/// 查询节点状态
		/// </summary>
		/// <param name="key">红点节点 Key</param>
		/// <returns>节点的 RedDotState，未找到时返回 Empty</returns>
		public RedDotState GetState(RedDotKey key)
		{
			if (!sr_nodeDict.TryGetValue(key, out var node)) return RedDotState.sr_Empty;

			return new RedDotState
			{
				m_Count       = node.GetFinalCount(),
				m_IsActive    = node.IsActive,
				m_DisplayMode = node.DisplayMode
			};
		}

		/// <summary>
		/// 是否存在节点
		/// </summary>
		/// <param name="key">红点节点 Key</param>
		/// <returns>存在返回 true，否则返回 false</returns>
		public bool HasNode(RedDotKey key) => sr_nodeDict.ContainsKey(key);

		/// <summary>
		/// 获取所有节点（调试用）
		/// </summary>
		/// <returns>所有红点节点的只读集合</returns>
		public IReadOnlyCollection<RedDotNode> GetAllNodes() => sr_nodeDict.Values;

		#endregion

		#region 动态节点

		/// <summary>
		/// 同步动态红点集合：比对增删，新增时自动创建节点 + 注册计算红点的函数
		/// </summary>
		/// <param name="parentKey">父节点 Key</param>
		/// <param name="ids">当前活跃的 id 列表</param>
		/// <param name="calculateFun">根据 id 返回红点数量的计算函数</param>
		public void SyncDynamicNode(RedDotKey parentKey, IReadOnlyList<long> ids, Func<long, int> calculateFun)
		{
			if (!sr_nodeDict.TryGetValue(parentKey, out var parentNode))
			{
				FuLogger.LogError($"SyncDynamicNode 未找到父节点: {parentKey}");
				return;
			}

			if (!m_dynamicIdDict.TryGetValue(parentKey, out var existing))
			{
				existing                   = new HashSet<long>();
				m_dynamicIdDict[parentKey] = existing;
			}

			// 收集新增 id（复用模块级缓存，避免每次调用分配 2×HashSet + 1×List 引起高频 GC）
			var newIds = m_syncNewIdSet;
			newIds.Clear();
			foreach (var id in ids)
			{
				newIds.Add(id);
			}

			// 找出待移除的 id
			var removedIds = m_syncRemovedIdList;
			removedIds.Clear();
			foreach (var id in existing)
			{
				if (newIds.Contains(id)) continue;
				removedIds.Add(id);
			}

			// 阶段1: 移除(跳过单次 parent 重算，最后统一重算)
			foreach (var id in removedIds)
			{
				var childKey = FormatDynamicKey(parentKey, id);
				if (sr_nodeDict.TryGetValue(childKey, out var node))
				{
					UnregisterInternal(node);
					parentNode.RemoveChild(node);
					sr_nodeDict.Remove(childKey);
					ReferencePool.Recycle(node);
				}

				existing.Remove(id);
			}

			// 阶段2: 新增(用 SetCountSilent 跳过单次 parent 重算)
			foreach (var id in ids)
			{
				if (existing.Contains(id)) continue;

				var dynamicKey = FormatDynamicKey(parentKey, id);
				var idCapture  = id; // 避免闭包捕获循环变量

				var node = AddDynamicChild(parentKey, dynamicKey);
				if (node == null) continue;

				RegisterInternal(node, () => calculateFun(idCapture), null);
				var count              = calculateFun(idCapture);
				if (node.IsRead) count = 0;
				node.SetCountSilent(count);
				existing.Add(id);
			}

			// 阶段3: 一次性重算父节点并向上传播
			parentNode.ForceRecalculate();
		}

		#endregion

		#region 已读持久化

		/// <summary>
		/// 标记红点已读(计数归零 + 持久化，仅静态键持久化)
		/// </summary>
		/// <param name="key">红点节点 Key</param>
		public void MarkRead(RedDotKey key)
		{
			if (!sr_nodeDict.TryGetValue(key, out var node)) return;

			// 非叶子节点禁止 MarkRead：只清自身 RawCount 不会让 TotalCount 归零（子节点计数仍在），
			// 会表现为“已读但仍显示红点”。业务应逐叶子标记；如产品需要“全部已读”，另行设计递归语义。
			if (node.GetChildren().Count > 0)
			{
				FuLogger.LogWarning($"[RedDot] 非叶子节点 '{key}' 不支持 MarkRead，请逐叶子标记");
				return;
			}

			node.IsRead = true;
			node.SetCount(0);

			// 仅静态枚举键进行持久化(通过 RedDotNode.IsStatic 标记判断)
			if (node.IsStatic && key.TryGetEnumValue(out var enumValue))
			{
				m_readSet.Add(enumValue);
				SaveReadState();
				BroadcastChangedKeys();
			}
		}

		/// <summary>
		/// 检查是否已读
		/// </summary>
		/// <param name="key">红点节点 Key</param>
		/// <returns>已读返回 true，否则返回 false</returns>
		public bool IsRead(RedDotKey key)
		{
			// 静态键检查持久化集合
			if (sr_nodeDict.TryGetValue(key, out var node) && node.IsStatic && key.TryGetEnumValue(out var enumValue))
				return m_readSet.Contains(enumValue);

			// 动态键检查节点自身标记
			return sr_nodeDict.TryGetValue(key, out node) && node.IsRead;
		}

		/// <summary>
		/// 用给定已读枚举值集合覆盖当前静态红点的已读状态（调试面板写回用）。
		/// 旧已读节点先恢复未读并重新入脏，由下一帧 OnUpdate 按计算器重算计数；持久化由调用方负责（本方法不写盘）。
		/// </summary>
		/// <param name="readKeys">已读红点枚举值集合（可为 null；无效枚举值记日志并跳过）。</param>
		public void ApplyReadState(IReadOnlyList<int> readKeys)
		{
			// 1. 清旧：把已读的静态节点恢复未读，并交回下一帧 OnUpdate 按计算器重算计数
			foreach (var node in sr_nodeDict.Values)
			{
				if (!node.IsStatic || !node.IsRead) continue;

				node.IsRead = false;
				if (node.Calculator != null) m_dirtyNodeSet.Add(node);
			}

			m_readSet.Clear();
			if (readKeys == null) return;

			// 2. 应用新集合：与 LoadReadState 相同的枚举合法性校验
			for (var i = 0; i < readKeys.Count; i++)
			{
				var id = readKeys[i];
				if (!Enum.IsDefined(typeof(ERedDotKey), id))
				{
					FuLogger.LogWarning($"已读状态中存在无效的枚举值: {id}，已跳过");
					continue;
				}

				RedDotKey key = (ERedDotKey)id;
				if (sr_nodeDict.TryGetValue(key, out var node) && node.GetChildren().Count > 0)
				{
					FuLogger.LogWarning($"红点 {key} 存在子节点，仅叶子节点可标记已读，已跳过");
					continue;
				}

				m_readSet.Add(id);
				if (node == null) continue;

				node.IsRead = true;
				node.SetCount(0);
			}
		}

		#endregion

		#region 清理策略

		/// <summary>
		/// 尝试自动清除红点(仅对 ViewAutoClean 策略的节点生效)
		/// </summary>
		/// <param name="key">红点节点 Key</param>
		public void TryAutoClean(RedDotKey key)
		{
			if (!sr_nodeDict.TryGetValue(key, out var node)) return;
			if (node.CleanStrategy != ERedDotCleanStrategy.ViewAutoClean) return;
			CleanNodeRecursive(node);
		}

		#endregion
	}
}

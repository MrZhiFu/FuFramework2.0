using System.Collections.Generic;
using AOT.Framework.Core.Log;
using Hotfix.Game.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	public sealed partial class GuideModule
	{
		/// <summary>队列中是否已有该引导组。</summary>
		private bool IsInPendingQueue(int guideId)
		{
			for (var i = 0; i < m_pendingQueue.Count; i++)
			{
				if (m_pendingQueue[i].Config.Id == guideId) return true;
			}
			return false;
		}

		/// <summary>队列是否有数据。</summary>
		private bool HasPending => m_pendingQueue.Count > 0;

		/// <summary>查看队首。</summary>
		private GuideRuntimeData Peek()
		{
			return m_pendingQueue.Count > 0 ? m_pendingQueue[0] : null;
		}

		/// <summary>取出队首。</summary>
		private GuideRuntimeData Dequeue()
		{
			if (m_pendingQueue.Count == 0) return null;
			var first = m_pendingQueue[0];
			m_pendingQueue.RemoveAt(0);
			return first;
		}

		/// <summary>入队：Priority 降序、同级 Id 升序二分插入；跳过开关单点拦截。</summary>
		private void Enqueue(GuideRuntimeData data)
		{
			if (IsAllGuideSkipped()) return;
			if (data == null) return;
			if (IsInPendingQueue(data.Config.Id)) return;
			var lo = 0;
			var hi = m_pendingQueue.Count;
			while (lo < hi)
			{
				var mid = (lo + hi) >> 1;
				var cur = m_pendingQueue[mid].Config;
				var before = cur.Priority < data.Config.Priority ||
				             (cur.Priority == data.Config.Priority && cur.Id > data.Config.Id);
				if (before) hi = mid;
				else lo = mid + 1;
			}
			m_pendingQueue.Insert(lo, data);
		}

		/// <summary>按引导组 Id 入队。</summary>
		private bool TryTriggerGuide(int guideId)
		{
			var table = m_configModule?.GetConfig<TbGuideGroup>();
			var group = table?.Get(guideId);
			if (group == null)
			{
				FuLogger.LogWarning($"引导组配置不存在：{guideId}");
				return false;
			}
			if (IsInPendingQueue(guideId)) return true;
			Enqueue(new GuideRuntimeData { Config = group });
			return IsInPendingQueue(guideId);
		}
	}
}

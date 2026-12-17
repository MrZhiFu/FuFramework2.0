using AOT.Framework.ModuleSetting.Runtime;
using Hotfix.Framework.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	public sealed partial class GuideModule
	{
		/// <summary>
		/// 全局跳过开关（沿用 GameSetting.OpenGuide）。
		/// </summary>
		/// <returns>全局跳过引导开关关闭时返回 true。</returns>
		private bool IsAllGuideSkipped()
		{
			return GameSetting.Instance != null && !GameSetting.Instance.OpenGuide;
		}

		/// <summary>
		/// 事件入口统一调用的标记方法（两帧双缓冲的第一相）。
		/// </summary>
		/// <param name="type">触发类型。</param>
		/// <param name="subKey">触发目标键。</param>
		private void MarkTriggerDirty(EGuideTriggerType type, string subKey)
		{
			if (IsAllGuideSkipped()) return;
			m_dirtyAccum.Add((type, subKey ?? string.Empty));
		}

		/// <summary>
		/// 瞬态触发类型返回自身（判定时该条件视为已满足）；状态型返回 null。
		/// 本期 4 种均为状态型；后续新增瞬态类型在 switch 中登记。
		/// </summary>
		/// <param name="type">触发类型。</param>
		/// <returns>瞬态类型返回该类型本身；状态型返回 null。</returns>
		private static EGuideTriggerType? GetSkipType(EGuideTriggerType type)
		{
			switch (type)
			{
				default:
					return null;
			}
		}

		/// <summary>
		/// 帧末统一检查上一帧记下的触发键，并交换双缓冲集合。
		/// </summary>
		private void FlushPendingTriggers()
		{
			var ready = m_dirtyReady;
			var accum = m_dirtyAccum;
			if (ready.Count > 0)
			{
				foreach (var key in ready)
				{
					OnGuideEvent(key.Item1, key.Item2, GetSkipType(key.Item1));
				}
				ready.Clear();
			}
			m_dirtyReady = accum;
			m_dirtyAccum = ready;
		}

		/// <summary>
		/// 某触发键命中后，逐个校验候选引导组并入队。
		/// </summary>
		/// <param name="type">触发类型。</param>
		/// <param name="subKey">触发目标键。</param>
		/// <param name="skipType">事件驱动时视为已满足的瞬态类型，无则 null。</param>
		private void OnGuideEvent(EGuideTriggerType type, string subKey, EGuideTriggerType? skipType)
		{
			if (IsAllGuideSkipped()) return;
			var entries = FindEntries(type, subKey);
			if (entries == null) return;
			for (var i = 0; i < entries.Count; i++)
			{
				var entry = entries[i];
				if (m_currentGuide != null && m_currentGuide.Config.Id == entry.GuideId) continue;
				if (IsInPendingQueue(entry.GuideId)) continue;
				if (!IsTriggerMatch(entry.GuideId, skipType, false)) continue;
				TryTriggerGuide(entry.GuideId);
			}
		}
	}
}

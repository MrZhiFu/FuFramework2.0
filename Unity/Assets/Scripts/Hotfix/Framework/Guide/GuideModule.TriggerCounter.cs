using Hotfix.Game.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	public sealed partial class GuideModule
	{
		/// <summary>
		/// 计数型触发入口：先递增 (类型, subKey) 计数再置脏。
		/// 无候选索引桶时直接返回，避免无意义累计。
		/// </summary>
		private void RecordCounterTrigger(EGuideTriggerType type, string subKey)
		{
			if (IsAllGuideSkipped()) return;
			if (FindEntries(type, subKey) == null) return;
			var key = (type, subKey ?? string.Empty);
			m_triggerCounters.TryGetValue(key, out var count);
			m_triggerCounters[key] = count + 1;
			MarkTriggerDirty(type, subKey);
		}

		/// <summary>获取当前计数。</summary>
		private int GetTriggerCounter(EGuideTriggerType type, string subKey)
		{
			m_triggerCounters.TryGetValue((type, subKey ?? string.Empty), out var count);
			return count;
		}

		/// <summary>清理某个引导组所有触发条件对应的计数器。</summary>
		private void ClearCountersForGuide(int guideId)
		{
			var table = m_configModule?.GetConfig<TbGuideGroup>();
			var group = table?.Get(guideId);
			if (group == null) return;
			ClearCounters(group.Trigger);
			ClearCounters(group.TriggerOr);
		}

		/// <summary>清理一组触发条件的计数器。</summary>
		private void ClearCounters(GuideTrigger[] triggers)
		{
			if (triggers == null) return;
			for (var i = 0; i < triggers.Length; i++)
			{
				var trigger = triggers[i];
				m_triggerCounters.Remove((trigger.Type, trigger.TargetId ?? string.Empty));
			}
		}
	}
}

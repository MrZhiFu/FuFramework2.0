using System.Collections.Generic;
using AOT.Framework.Core.Log;
using Hotfix.Game.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	public sealed partial class GuideModule
	{
		/// <summary>
		/// 建立触发索引与引导组首步骤索引。
		/// </summary>
		private void BuildTriggerIndex()
		{
			var table = m_configModule?.GetConfig<TbGuideGroup>();
			if (table == null)
			{
				FuLogger.LogError("引导组表 TbGuideGroup 未加载，引导系统不可用");
				return;
			}
			var groups = table.All;
			for (var i = 0; i < groups.Length; i++)
			{
				var group = groups[i];
				IndexTriggerArray(group.Id, group.Trigger);
				IndexTriggerArray(group.Id, group.TriggerOr);
			}
			BuildGroupFirstSteps();
		}

		/// <summary>
		/// 把一组触发条件按 (类型, TargetId) 分桶索引。
		/// </summary>
		/// <param name="guideId">引导组 Id。</param>
		/// <param name="triggers">要加入索引的触发条件数组。</param>
		private void IndexTriggerArray(int guideId, GuideTrigger[] triggers)
		{
			if (triggers == null) return;
			for (var i = 0; i < triggers.Length; i++)
			{
				var trigger = triggers[i];
				if (!m_typedIndex.TryGetValue(trigger.Type, out var byKey))
				{
					byKey = new Dictionary<string, List<GuideTriggerEntry>>();
					m_typedIndex[trigger.Type] = byKey;
				}
				var key = trigger.TargetId ?? string.Empty;
				if (!byKey.TryGetValue(key, out var list))
				{
					list = new List<GuideTriggerEntry>();
					byKey[key] = list;
				}
				var exists = false;
				for (var j = 0; j < list.Count; j++)
				{
					if (list[j].GuideId != guideId) continue;
					exists = true;
					break;
				}
				if (!exists)
				{
					list.Add(new GuideTriggerEntry { GuideId = guideId, Trigger = trigger });
				}
			}
		}

		/// <summary>
		/// 推导每个引导组的首步骤（未被任何 NextId 引用的步骤）。
		/// </summary>
		private void BuildGroupFirstSteps()
		{
			m_groupFirstStep.Clear();
			var stepTable = GetStepTable();
			if (stepTable == null) return;
			var steps = stepTable.All;
			var referenced = new HashSet<int>();
			for (var i = 0; i < steps.Length; i++)
			{
				var nextId = steps[i].NextId;
				if (nextId.HasValue) referenced.Add(nextId.Value);
			}
			for (var i = 0; i < steps.Length; i++)
			{
				var step = steps[i];
				if (referenced.Contains(step.Id)) continue;
				if (!m_groupFirstStep.ContainsKey(step.GuideId))
				{
					m_groupFirstStep[step.GuideId] = step.Id;
				}
			}
		}

		/// <summary>
		/// 查询某触发桶的候选引导条目。
		/// </summary>
		/// <param name="type">触发类型。</param>
		/// <param name="subKey">触发目标键。</param>
		/// <returns>该桶下的候选条目列表；没有对应桶返回 null。</returns>
		private List<GuideTriggerEntry> FindEntries(EGuideTriggerType type, string subKey)
		{
			if (m_typedIndex.TryGetValue(type, out var byKey) && byKey.TryGetValue(subKey ?? string.Empty, out var list))
				return list;
			return null;
		}

		/// <summary>
		/// 把引导组从触发索引移出。
		/// </summary>
		/// <param name="guideId">要从索引移除的引导组 Id。</param>
		private void RemoveFromTriggerIndex(int guideId)
		{
			foreach (var byKey in m_typedIndex.Values)
			{
				foreach (var list in byKey.Values)
				{
					for (var i = list.Count - 1; i >= 0; i--)
					{
						if (list[i].GuideId == guideId) list.RemoveAt(i);
					}
				}
			}
		}

		/// <summary>
		/// 把已完成且不可重复的引导组批量移出触发索引。
		/// </summary>
		private void RemoveCompletedFromTriggerIndex()
		{
			var table = m_configModule?.GetConfig<TbGuideGroup>();
			if (table == null) return;
			var groups = table.All;
			for (var i = 0; i < groups.Length; i++)
			{
				var group = groups[i];
				if (!group.IsRepeatable && m_completedGuideIds.Contains(group.Id))
				{
					RemoveFromTriggerIndex(group.Id);
				}
			}
		}

		/// <summary>
		/// 引导组是否无任何触发条件（仅手动触发）。
		/// </summary>
		/// <param name="group">引导组配置。</param>
		/// <returns>Trigger 与 TriggerOr 都为空返回 true（只能手动触发）。</returns>
		private static bool IsUnconditionalConfig(GuideGroup group)
		{
			var hasAnd = group.Trigger != null && group.Trigger.Length > 0;
			var hasOr = group.TriggerOr != null && group.TriggerOr.Length > 0;
			return !hasAnd && !hasOr;
		}
	}
}

using System.Collections.Generic;
using Hotfix.Game.Config;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	public sealed partial class GuideModule
	{
		/// <summary>
		/// 注入存档接口并恢复进度（HotfixLauncher 调用）。
		/// </summary>
		/// <param name="persistence">Game 层注入的存档实现。</param>
		public void SetPersistence(IGuidePersistence persistence)
		{
			m_persistence = persistence;
			if (persistence == null) return;
			if (persistence.Load(out var completedGuideIds, out var finishedSteps))
			{
				ApplyProgress(completedGuideIds, finishedSteps);
			}
		}

		/// <summary>
		/// 应用一份进度快照（初始化加载 / 存档编辑器写回共用）。
		/// </summary>
		/// <param name="completedGuideIds">已完成的引导组 Id 列表。</param>
		/// <param name="finishedSteps">已完成的步骤 Id 列表。</param>
		public void ApplyProgress(IReadOnlyCollection<int> completedGuideIds, IReadOnlyCollection<int> finishedSteps)
		{
			m_completedGuideIds.Clear();
			m_finishedSteps.Clear();
			if (completedGuideIds != null)
			{
				foreach (var id in completedGuideIds)
					m_completedGuideIds.Add(id);
			}
			if (finishedSteps != null)
			{
				foreach (var id in finishedSteps)
					m_finishedSteps.Add(id);
			}
			m_typedIndex.Clear();
			m_groupFirstStep.Clear();
			BuildTriggerIndex();
			RemoveCompletedFromTriggerIndex();
		}

		/// <summary>
		/// 引导组是否已完成（已跳过引导时恒为 true）。
		/// </summary>
		/// <param name="guideId">引导组 Id。</param>
		/// <returns>已完成返回 true（全局跳过引导时恒为 true）。</returns>
		public bool IsGuideCompleted(int guideId)
		{
			if (IsAllGuideSkipped()) return true;
			return m_completedGuideIds.Contains(guideId);
		}

		/// <summary>
		/// 步骤是否已完成（已跳过引导时恒为 true）。
		/// </summary>
		/// <param name="stepId">步骤 Id。</param>
		/// <returns>已完成返回 true（全局跳过引导时恒为 true）。</returns>
		public bool IsStepFinished(int stepId)
		{
			if (IsAllGuideSkipped()) return true;
			return m_finishedSteps.Contains(stepId);
		}

		/// <summary>
		/// 记录步骤完成进度（PerStep 存档组）。
		/// </summary>
		/// <param name="group">步骤所属的引导组配置。</param>
		/// <param name="step">已完成的步骤配置。</param>
		private void RecordStepFinished(GuideGroup group, GuideStep step)
		{
			if (group.SaveType != EGuideSaveType.PerStep || group.IsRepeatable) return;
			if (m_finishedSteps.Add(step.Id))
			{
				NotifyPersistenceDirty();
			}
		}

		/// <summary>
		/// 把可存档的进度标记为等待写入本地存档（只传可存档的进度）。
		/// </summary>
		private void NotifyPersistenceDirty()
		{
			if (m_persistence == null) return;
			var groupTable = m_configModule?.GetConfig<TbGuideGroup>();
			var stepTable = GetStepTable();
			var persistGuides = new List<int>();
			if (groupTable != null)
			{
				foreach (var guideId in m_completedGuideIds)
				{
					var group = groupTable.Get(guideId);
					if (group != null && !group.IsRepeatable && group.SaveType != EGuideSaveType.None)
						persistGuides.Add(guideId);
				}
			}
			var persistSteps = new List<int>();
			if (groupTable != null && stepTable != null)
			{
				foreach (var stepId in m_finishedSteps)
				{
					var step = stepTable.Get(stepId);
					if (step == null) continue;
					var group = groupTable.Get(step.GuideId);
					if (group != null && !group.IsRepeatable && group.SaveType == EGuideSaveType.PerStep)
						persistSteps.Add(stepId);
				}
			}
			m_persistence.MarkDirty(persistGuides, persistSteps);
		}

		/// <summary>
		/// 获取引导组起始步骤 Id（PerStep 存档组按已完成步骤续播）。
		/// </summary>
		/// <param name="group">引导组配置。</param>
		/// <returns>起始步骤 Id；没有可执行步骤返回 0。</returns>
		private int GetStartStepId(GuideGroup group)
		{
			if (!m_groupFirstStep.TryGetValue(group.Id, out var firstStepId) || firstStepId == 0) return 0;
			if (group.SaveType != EGuideSaveType.PerStep) return firstStepId;
			var stepTable = GetStepTable();
			var maxIterations = stepTable?.Count ?? 0;
			var iterations = 0;
			var currentId = firstStepId;
			while (currentId != 0)
			{
				// 步骤链成环保护：遍历次数超过表行数即判定异常链，避免死循环
				if (++iterations > maxIterations)
				{
					FuLogger.LogWarning($"引导步骤链存在环，引导组 {group.Id} 起始步骤 {firstStepId}");
					return 0;
				}
				if (!m_finishedSteps.Contains(currentId)) return currentId;
				var step = stepTable?.Get(currentId);
				if (step == null || !step.NextId.HasValue) return 0;
				currentId = step.NextId.Value;
			}
			return 0;
		}

		/// <summary>
		/// 获取步骤表。
		/// </summary>
		/// <returns>引导步骤表；配置模块不可用时返回 null。</returns>
		private TbGuideStep GetStepTable()
		{
			return m_configModule?.GetConfig<TbGuideStep>();
		}
	}
}

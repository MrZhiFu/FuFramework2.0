using System.Collections.Generic;
using Hotfix.Framework.Config;
using Hotfix.Framework.Guide;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Config
{
	/// <summary>
	/// 引导配置提供者（Game 层实现）：把引导组表与引导步骤表映射为框架侧契约。
	/// </summary>
	public sealed class GuideConfigProvider : IGuideConfigProvider
	{
		/// <summary>
		/// 全部引导组配置。
		/// </summary>
		private readonly IGuideGroupConfig[] m_groups;

		/// <summary>
		/// 按引导组 Id 索引的配置。
		/// </summary>
		private readonly Dictionary<int, IGuideGroupConfig> m_groupDict = new();

		/// <summary>
		/// 全部引导步骤配置。
		/// </summary>
		private readonly IGuideStepConfig[] m_steps;

		/// <summary>
		/// 按步骤 Id 索引的配置。
		/// </summary>
		private readonly Dictionary<int, IGuideStepConfig> m_stepDict = new();

		/// <summary>
		/// 用引导配置表构造提供者。
		/// </summary>
		/// <param name="groupTable">引导组表（可为 null）。</param>
		/// <param name="stepTable">引导步骤表（可为 null）。</param>
		public GuideConfigProvider(TbGuideGroup groupTable, TbGuideStep stepTable)
		{
			var groupRows = groupTable?.All ?? System.Array.Empty<GuideGroup>();
			m_groups = new IGuideGroupConfig[groupRows.Length];
			for (var i = 0; i < groupRows.Length; i++)
			{
				var entry = new GuideGroupEntry(groupRows[i]);
				m_groups[i] = entry;
				m_groupDict[entry.Id] = entry;
			}

			var stepRows = stepTable?.All ?? System.Array.Empty<GuideStep>();
			m_steps = new IGuideStepConfig[stepRows.Length];
			for (var i = 0; i < stepRows.Length; i++)
			{
				var entry = new GuideStepEntry(stepRows[i]);
				m_steps[i] = entry;
				m_stepDict[entry.Id] = entry;
			}
		}

		/// <summary>
		/// 全部引导组配置。
		/// </summary>
		public IGuideGroupConfig[] Groups => m_groups;

		/// <summary>
		/// 按引导组 Id 获取配置。
		/// </summary>
		/// <param name="guideId">引导组 Id。</param>
		/// <returns>引导组配置；不存在时返回 null。</returns>
		public IGuideGroupConfig GetGroup(int guideId)
		{
			return m_groupDict.TryGetValue(guideId, out var config) ? config : null;
		}

		/// <summary>
		/// 全部引导步骤配置。
		/// </summary>
		public IGuideStepConfig[] Steps => m_steps;

		/// <summary>
		/// 按步骤 Id 获取配置。
		/// </summary>
		/// <param name="stepId">步骤 Id。</param>
		/// <returns>引导步骤配置；不存在时返回 null。</returns>
		public IGuideStepConfig GetStep(int stepId)
		{
			return m_stepDict.TryGetValue(stepId, out var config) ? config : null;
		}

		/// <summary>
		/// 引导触发条件配置项：包装配置表 bean。
		/// </summary>
		private sealed class GuideTriggerEntry : IGuideTriggerConfig
		{
			/// <summary>
			/// 配置表 bean。
			/// </summary>
			private readonly GuideTrigger m_row;

			/// <summary>
			/// 构造触发条件配置项。
			/// </summary>
			/// <param name="row">配置表 bean。</param>
			public GuideTriggerEntry(GuideTrigger row) => m_row = row;

			/// <summary>
			/// 触发类型。
			/// </summary>
			public EGuideTriggerType Type => m_row.Type;

			/// <summary>
			/// 触发目标键。
			/// </summary>
			public string TargetId => m_row.TargetId;

			/// <summary>
			/// 目标计数。
			/// </summary>
			public int TargetCount => m_row.TargetCount;
		}

		/// <summary>
		/// 引导组配置项：包装配置表行。
		/// </summary>
		private sealed class GuideGroupEntry : IGuideGroupConfig
		{
			/// <summary>
			/// 配置表行。
			/// </summary>
			private readonly GuideGroup m_row;

			/// <summary>
			/// 触发条件（AND 组合）。
			/// </summary>
			private readonly IGuideTriggerConfig[] m_trigger;

			/// <summary>
			/// 或触发条件（AND 组合）。
			/// </summary>
			private readonly IGuideTriggerConfig[] m_triggerOr;

			/// <summary>
			/// 构造引导组配置项。
			/// </summary>
			/// <param name="row">配置表行。</param>
			public GuideGroupEntry(GuideGroup row)
			{
				m_row       = row;
				m_trigger   = ConvertTriggers(row.Trigger);
				m_triggerOr = ConvertTriggers(row.TriggerOr);
			}

			/// <summary>
			/// 引导组 Id。
			/// </summary>
			public int Id => m_row.Id;

			/// <summary>
			/// 引导组名称。
			/// </summary>
			public string Name => m_row.Name;

			/// <summary>
			/// 引导类型。
			/// </summary>
			public EGuideType GuideType => m_row.GuideType;

			/// <summary>
			/// 优先级。
			/// </summary>
			public int Priority => m_row.Priority;

			/// <summary>
			/// 触发条件（AND 组合）。
			/// </summary>
			public IGuideTriggerConfig[] Trigger => m_trigger;

			/// <summary>
			/// 或触发条件（AND 组合）。
			/// </summary>
			public IGuideTriggerConfig[] TriggerOr => m_triggerOr;

			/// <summary>
			/// 存档类型。
			/// </summary>
			public EGuideSaveType SaveType => m_row.SaveType;

			/// <summary>
			/// 是否可重复触发。
			/// </summary>
			public bool IsRepeatable => m_row.IsRepeatable;

			/// <summary>
			/// 把配置表触发条件数组映射为框架侧配置数组。
			/// </summary>
			/// <param name="rows">配置表触发条件数组（可为 null）。</param>
			/// <returns>映射后的数组；入参为 null 时返回 null。</returns>
			private static IGuideTriggerConfig[] ConvertTriggers(GuideTrigger[] rows)
			{
				if (rows == null) return null;
				var result = new IGuideTriggerConfig[rows.Length];
				for (var i = 0; i < rows.Length; i++)
				{
					result[i] = new GuideTriggerEntry(rows[i]);
				}
				return result;
			}
		}

		/// <summary>
		/// 引导步骤配置项：包装配置表行。
		/// </summary>
		private sealed class GuideStepEntry : IGuideStepConfig
		{
			/// <summary>
			/// 配置表行。
			/// </summary>
			private readonly GuideStep m_row;

			/// <summary>
			/// 构造引导步骤配置项。
			/// </summary>
			/// <param name="row">配置表行。</param>
			public GuideStepEntry(GuideStep row) => m_row = row;

			/// <summary>
			/// 步骤 Id。
			/// </summary>
			public int Id => m_row.Id;

			/// <summary>
			/// 所属引导组 Id。
			/// </summary>
			public int GuideId => m_row.GuideId;

			/// <summary>
			/// 步骤名称。
			/// </summary>
			public string Name => m_row.Name;

			/// <summary>
			/// 行为树资产路径。
			/// </summary>
			public string BehaviorTree => m_row.BehaviorTree;

			/// <summary>
			/// 下一步骤 Id。
			/// </summary>
			public int? NextId => m_row.NextId;
		}
	}
}

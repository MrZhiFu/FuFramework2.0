using Hotfix.Game.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 引导运行时数据（队列项与当前引导共用）。
	/// </summary>
	internal sealed class GuideRuntimeData
	{
		/// <summary>
		/// 引导组配置行。
		/// </summary>
		public GuideGroup Config;

		/// <summary>
		/// 当前步骤 Id。
		/// </summary>
		public int CurrentStepId;
	}

	/// <summary>
	/// 触发索引条目。
	/// </summary>
	internal sealed class GuideTriggerEntry
	{
		/// <summary>
		/// 引导组 Id。
		/// </summary>
		public int GuideId;

		/// <summary>
		/// 触发条件。
		/// </summary>
		public GuideTrigger Trigger;
	}
}

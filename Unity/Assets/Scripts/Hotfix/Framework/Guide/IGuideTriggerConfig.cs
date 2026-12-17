using Hotfix.Framework.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 引导触发条件配置（框架侧契约）：由 Game 层从配置表映射后经 <see cref="IGuideConfigProvider"/> 提供。
	/// </summary>
	public interface IGuideTriggerConfig
	{
		/// <summary>
		/// 触发类型。
		/// </summary>
		EGuideTriggerType Type { get; }

		/// <summary>
		/// 触发目标键（场景名 / 界面名 / 引导 Id / 空串）。
		/// </summary>
		string TargetId { get; }

		/// <summary>
		/// 目标计数（如 PlayerIdle 的等待秒数）。
		/// </summary>
		int TargetCount { get; }
	}
}

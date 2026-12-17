using Hotfix.Framework.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 引导组配置（框架侧契约）：由 Game 层从配置表映射后经 <see cref="IGuideConfigProvider"/> 提供。
	/// </summary>
	public interface IGuideGroupConfig
	{
		/// <summary>
		/// 引导组 Id。
		/// </summary>
		int Id { get; }

		/// <summary>
		/// 引导组名称。
		/// </summary>
		string Name { get; }

		/// <summary>
		/// 引导类型（强制/弱）。
		/// </summary>
		EGuideType GuideType { get; }

		/// <summary>
		/// 优先级（越大越先执行）。
		/// </summary>
		int Priority { get; }

		/// <summary>
		/// 触发条件（AND 组合）。
		/// </summary>
		IGuideTriggerConfig[] Trigger { get; }

		/// <summary>
		/// 或触发条件（AND 组合，与 Trigger 二选一满足即可）。
		/// </summary>
		IGuideTriggerConfig[] TriggerOr { get; }

		/// <summary>
		/// 存档类型。
		/// </summary>
		EGuideSaveType SaveType { get; }

		/// <summary>
		/// 是否可重复触发。
		/// </summary>
		bool IsRepeatable { get; }
	}
}

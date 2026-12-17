// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 引导步骤配置（框架侧契约）：由 Game 层从配置表映射后经 <see cref="IGuideConfigProvider"/> 提供。
	/// </summary>
	public interface IGuideStepConfig
	{
		/// <summary>
		/// 步骤 Id。
		/// </summary>
		int Id { get; }

		/// <summary>
		/// 所属引导组 Id。
		/// </summary>
		int GuideId { get; }

		/// <summary>
		/// 步骤名称。
		/// </summary>
		string Name { get; }

		/// <summary>
		/// 行为树资产路径。
		/// </summary>
		string BehaviorTree { get; }

		/// <summary>
		/// 下一步骤 Id。
		/// </summary>
		int? NextId { get; }
	}
}

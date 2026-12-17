// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 引导配置提供者（框架定义，Game 层实现并在启动时注入）：提供引导组与引导步骤配置。
	/// </summary>
	public interface IGuideConfigProvider
	{
		/// <summary>
		/// 全部引导组配置。
		/// </summary>
		IGuideGroupConfig[] Groups { get; }

		/// <summary>
		/// 按引导组 Id 获取配置。
		/// </summary>
		/// <param name="guideId">引导组 Id。</param>
		/// <returns>引导组配置；不存在时返回 null。</returns>
		IGuideGroupConfig GetGroup(int guideId);

		/// <summary>
		/// 全部引导步骤配置。
		/// </summary>
		IGuideStepConfig[] Steps { get; }

		/// <summary>
		/// 按步骤 Id 获取配置。
		/// </summary>
		/// <param name="stepId">步骤 Id。</param>
		/// <returns>引导步骤配置；不存在时返回 null。</returns>
		IGuideStepConfig GetStep(int stepId);
	}
}

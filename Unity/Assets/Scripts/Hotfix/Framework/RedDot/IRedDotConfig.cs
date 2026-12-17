using Hotfix.Framework.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.RedDot
{
	/// <summary>
	/// 红点节点配置（框架侧契约）：由 Game 层从配置表映射后经 <see cref="IRedDotConfigProvider"/> 提供。
	/// </summary>
	public interface IRedDotConfig
	{
		/// <summary>
		/// 节点标识。
		/// </summary>
		ERedDotKey Id { get; }

		/// <summary>
		/// 父节点标识（null 表示根节点）。
		/// </summary>
		ERedDotKey? ParentId { get; }

		/// <summary>
		/// 显示模式。
		/// </summary>
		ERedDotDisplayMode DisplayMode { get; }

		/// <summary>
		/// 清理策略。
		/// </summary>
		ERedDotCleanStrategy CleanStrategy { get; }

		/// <summary>
		/// 子节点聚合逻辑。
		/// </summary>
		ERedDotLogicType LogicType { get; }

		/// <summary>
		/// 是否激活（false 时总数永远为 0）。
		/// </summary>
		bool IsActive { get; }
	}
}

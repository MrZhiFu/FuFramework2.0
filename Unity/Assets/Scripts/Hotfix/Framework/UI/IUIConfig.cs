using Hotfix.Framework.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.UI
{
	/// <summary>
	/// 界面配置数据（框架侧契约）：由 Game 层从配置表映射后经 <see cref="IUIConfigProvider"/> 提供给 UI 模块。
	/// </summary>
	public interface IUIConfig
	{
		/// <summary>
		/// 界面名称（主键）。
		/// </summary>
		string Name { get; }

		/// <summary>
		/// 界面层级。
		/// </summary>
		EUILayer Layer { get; }

		/// <summary>
		/// 动画类型。
		/// </summary>
		EUITweenType TweenType { get; }

		/// <summary>
		/// 动画时长（秒）。
		/// </summary>
		float TweenDuration { get; }

		/// <summary>
		/// 是否适配刘海。
		/// </summary>
		bool AdjustNotch { get; }

		/// <summary>
		/// 被覆盖时是否暂停。
		/// </summary>
		bool PauseCoveredUI { get; }

		/// <summary>
		/// 是否模糊。
		/// </summary>
		bool Blur { get; }
	}
}

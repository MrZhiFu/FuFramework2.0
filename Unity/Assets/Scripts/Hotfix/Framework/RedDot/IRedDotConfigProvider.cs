// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.RedDot
{
	/// <summary>
	/// 红点节点配置提供者（框架定义，Game 层实现并在启动时注入）。
	/// </summary>
	public interface IRedDotConfigProvider
	{
		/// <summary>
		/// 全部红点节点配置。
		/// </summary>
		IRedDotConfig[] All { get; }
	}
}

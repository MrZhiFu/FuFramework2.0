// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.UI
{
	/// <summary>
	/// 界面配置提供者（框架定义，Game 层实现并在启动时注入）：按界面名查界面配置。
	/// </summary>
	public interface IUIConfigProvider
	{
		/// <summary>
		/// 按界面名称获取界面配置。
		/// </summary>
		/// <param name="winName">界面名称。</param>
		/// <returns>界面配置；不存在时返回 null。</returns>
		IUIConfig Get(string winName);
	}
}

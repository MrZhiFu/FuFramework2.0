// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Sound
{
	/// <summary>
	/// 声音组配置提供者（框架定义，Game 层实现并在启动时注入）。
	/// </summary>
	public interface ISoundConfigProvider
	{
		/// <summary>
		/// 全部声音组配置。
		/// </summary>
		ISoundGroupConfig[] All { get; }
	}
}

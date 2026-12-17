// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Entity
{
	/// <summary>
	/// 实体组配置提供者（框架定义，Game 层实现并在启动时注入）。
	/// </summary>
	public interface IEntityConfigProvider
	{
		/// <summary>
		/// 全部实体组配置。
		/// </summary>
		IEntityGroupConfig[] All { get; }
	}
}

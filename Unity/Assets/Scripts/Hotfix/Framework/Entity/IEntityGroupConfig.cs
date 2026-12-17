using Hotfix.Framework.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Entity
{
	/// <summary>
	/// 实体组配置（框架侧契约）：由 Game 层从配置表映射后经 <see cref="IEntityConfigProvider"/> 提供。
	/// </summary>
	public interface IEntityGroupConfig
	{
		/// <summary>
		/// 实体组标识（同时用作组名）。
		/// </summary>
		EEntityGroup Id { get; }

		/// <summary>
		/// 对象池自动检测间隔。
		/// </summary>
		float PoolAutoDisposeCheckInterval { get; }

		/// <summary>
		/// 对象池容量。
		/// </summary>
		int PoolCapacity { get; }

		/// <summary>
		/// 对象空闲多久后过期（秒）。
		/// </summary>
		float PoolExpireTimeAfterIdle { get; }

		/// <summary>
		/// 对象池优先级。
		/// </summary>
		int PoolPriority { get; }
	}
}

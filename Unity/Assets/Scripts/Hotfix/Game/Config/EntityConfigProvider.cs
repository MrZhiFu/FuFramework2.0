using Hotfix.Framework.Config;
using Hotfix.Framework.Entity;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Config
{
	/// <summary>
	/// 实体组配置提供者（Game 层实现）：把实体组配置表映射为框架侧契约。
	/// </summary>
	public sealed class EntityConfigProvider : IEntityConfigProvider
	{
		/// <summary>
		/// 全部实体组配置。
		/// </summary>
		private readonly IEntityGroupConfig[] m_all;

		/// <summary>
		/// 用实体组配置表构造提供者。
		/// </summary>
		/// <param name="table">实体组配置表（可为 null）。</param>
		public EntityConfigProvider(TbEntityGroup table)
		{
			var rows = table?.All ?? System.Array.Empty<EntityGroup>();
			m_all = new IEntityGroupConfig[rows.Length];
			for (var i = 0; i < rows.Length; i++)
			{
				m_all[i] = new EntityGroupConfigEntry(rows[i]);
			}
		}

		/// <summary>
		/// 全部实体组配置。
		/// </summary>
		public IEntityGroupConfig[] All => m_all;

		/// <summary>
		/// 实体组配置项：包装配置表行。
		/// </summary>
		private sealed class EntityGroupConfigEntry : IEntityGroupConfig
		{
			/// <summary>
			/// 配置表行。
			/// </summary>
			private readonly EntityGroup m_row;

			/// <summary>
			/// 构造实体组配置项。
			/// </summary>
			/// <param name="row">配置表行。</param>
			public EntityGroupConfigEntry(EntityGroup row) => m_row = row;

			/// <summary>
			/// 实体组标识。
			/// </summary>
			public EEntityGroup Id => m_row.Id;

			/// <summary>
			/// 对象池自动检测间隔。
			/// </summary>
			public float PoolAutoDisposeCheckInterval => m_row.PoolAutoDisposeCheckInterval;

			/// <summary>
			/// 对象池容量。
			/// </summary>
			public int PoolCapacity => m_row.PoolCapacity;

			/// <summary>
			/// 对象空闲多久后过期（秒）。
			/// </summary>
			public float PoolExpireTimeAfterIdle => m_row.PoolExpireTimeAfterIdle;

			/// <summary>
			/// 对象池优先级。
			/// </summary>
			public int PoolPriority => m_row.PoolPriority;
		}
	}
}

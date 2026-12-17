using Hotfix.Framework.Config;
using Hotfix.Framework.RedDot;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Config
{
	/// <summary>
	/// 红点节点配置提供者（Game 层实现）：把红点配置表映射为框架侧契约。
	/// </summary>
	public sealed class RedDotConfigProvider : IRedDotConfigProvider
	{
		/// <summary>
		/// 全部红点节点配置。
		/// </summary>
		private readonly IRedDotConfig[] m_all;

		/// <summary>
		/// 用红点配置表构造提供者。
		/// </summary>
		/// <param name="table">红点配置表（可为 null）。</param>
		public RedDotConfigProvider(TbRedDot table)
		{
			var rows = table?.All ?? System.Array.Empty<RedDot>();
			m_all = new IRedDotConfig[rows.Length];
			for (var i = 0; i < rows.Length; i++)
			{
				m_all[i] = new RedDotConfigEntry(rows[i]);
			}
		}

		/// <summary>
		/// 全部红点节点配置。
		/// </summary>
		public IRedDotConfig[] All => m_all;

		/// <summary>
		/// 红点节点配置项：包装配置表行。
		/// </summary>
		private sealed class RedDotConfigEntry : IRedDotConfig
		{
			/// <summary>
			/// 配置表行。
			/// </summary>
			private readonly RedDot m_row;

			/// <summary>
			/// 构造红点节点配置项。
			/// </summary>
			/// <param name="row">配置表行。</param>
			public RedDotConfigEntry(RedDot row) => m_row = row;

			/// <summary>
			/// 节点标识。
			/// </summary>
			public ERedDotKey Id => m_row.Id;

			/// <summary>
			/// 父节点标识。
			/// </summary>
			public ERedDotKey? ParentId => m_row.ParentId;

			/// <summary>
			/// 显示模式。
			/// </summary>
			public ERedDotDisplayMode DisplayMode => m_row.DisplayMode;

			/// <summary>
			/// 清理策略。
			/// </summary>
			public ERedDotCleanStrategy CleanStrategy => m_row.CleanStrategy;

			/// <summary>
			/// 子节点聚合逻辑。
			/// </summary>
			public ERedDotLogicType LogicType => m_row.LogicType;

			/// <summary>
			/// 是否激活。
			/// </summary>
			public bool IsActive => m_row.IsActive;
		}
	}
}

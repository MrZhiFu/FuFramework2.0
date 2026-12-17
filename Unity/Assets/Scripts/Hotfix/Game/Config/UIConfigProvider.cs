using System.Collections.Generic;
using Hotfix.Framework.Config;
using Hotfix.Framework.UI;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Config
{
	/// <summary>
	/// 界面配置提供者（Game 层实现）：把 UIConfig 配置表映射为框架侧契约。
	/// </summary>
	public sealed class UIConfigProvider : IUIConfigProvider
	{
		/// <summary>
		/// 按界面名索引的配置项（构造时一次性映射）。
		/// </summary>
		private readonly Dictionary<string, IUIConfig> m_configs = new();

		/// <summary>
		/// 用界面配置表构造提供者。
		/// </summary>
		/// <param name="table">界面配置表（可为 null，表示表未加载）。</param>
		public UIConfigProvider(TbUIConfig table)
		{
			if (table == null) return;
			var rows = table.All;
			for (var i = 0; i < rows.Length; i++)
			{
				var row = rows[i];
				m_configs[row.Name] = new UIConfigEntry(row);
			}
		}

		/// <summary>
		/// 按界面名称获取界面配置。
		/// </summary>
		/// <param name="winName">界面名称。</param>
		/// <returns>界面配置；不存在时返回 null。</returns>
		public IUIConfig Get(string winName)
		{
			return m_configs.TryGetValue(winName, out var config) ? config : null;
		}

		/// <summary>
		/// 界面配置项：包装配置表行。
		/// </summary>
		private sealed class UIConfigEntry : IUIConfig
		{
			/// <summary>
			/// 配置表行。
			/// </summary>
			private readonly UIConfig m_row;

			/// <summary>
			/// 构造界面配置项。
			/// </summary>
			/// <param name="row">配置表行。</param>
			public UIConfigEntry(UIConfig row) => m_row = row;

			/// <summary>
			/// 界面名称。
			/// </summary>
			public string Name => m_row.Name;

			/// <summary>
			/// 界面层级。
			/// </summary>
			public EUILayer Layer => m_row.Layer;

			/// <summary>
			/// 动画类型。
			/// </summary>
			public EUITweenType TweenType => m_row.TweenType;

			/// <summary>
			/// 动画时长（秒）。
			/// </summary>
			public float TweenDuration => m_row.TweenDuration;

			/// <summary>
			/// 是否适配刘海。
			/// </summary>
			public bool AdjustNotch => m_row.AdjustNotch;

			/// <summary>
			/// 被覆盖时是否暂停。
			/// </summary>
			public bool PauseCoveredUI => m_row.PauseCoveredUI;

			/// <summary>
			/// 是否模糊。
			/// </summary>
			public bool Blur => m_row.Blur;
		}
	}
}

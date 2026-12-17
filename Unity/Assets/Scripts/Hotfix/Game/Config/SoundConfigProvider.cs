using Hotfix.Framework.Config;
using Hotfix.Framework.Sound;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Config
{
	/// <summary>
	/// 声音组配置提供者（Game 层实现）：把声音组配置表映射为框架侧契约。
	/// </summary>
	public sealed class SoundConfigProvider : ISoundConfigProvider
	{
		/// <summary>
		/// 全部声音组配置。
		/// </summary>
		private readonly ISoundGroupConfig[] m_all;

		/// <summary>
		/// 用声音组配置表构造提供者。
		/// </summary>
		/// <param name="table">声音组配置表（可为 null）。</param>
		public SoundConfigProvider(TbSoundGroup table)
		{
			var rows = table?.All ?? System.Array.Empty<SoundGroup>();
			m_all = new ISoundGroupConfig[rows.Length];
			for (var i = 0; i < rows.Length; i++)
			{
				m_all[i] = new SoundGroupConfigEntry(rows[i]);
			}
		}

		/// <summary>
		/// 全部声音组配置。
		/// </summary>
		public ISoundGroupConfig[] All => m_all;

		/// <summary>
		/// 声音组配置项：包装配置表行。
		/// </summary>
		private sealed class SoundGroupConfigEntry : ISoundGroupConfig
		{
			/// <summary>
			/// 配置表行。
			/// </summary>
			private readonly SoundGroup m_row;

			/// <summary>
			/// 构造声音组配置项。
			/// </summary>
			/// <param name="row">配置表行。</param>
			public SoundGroupConfigEntry(SoundGroup row) => m_row = row;

			/// <summary>
			/// 声音组标识。
			/// </summary>
			public ESoundGroup Id => m_row.Id;

			/// <summary>
			/// 默认是否静音。
			/// </summary>
			public bool Mute => m_row.Mute;

			/// <summary>
			/// 默认音量。
			/// </summary>
			public float Volume => m_row.Volume;

			/// <summary>
			/// 声音代理数量。
			/// </summary>
			public int AgentCount => m_row.AgentCount;

			/// <summary>
			/// 是否允许被同优先级声音替换。
			/// </summary>
			public bool AllowBeReplacedBySamePriority => m_row.AllowBeReplacedBySamePriority;
		}
	}
}

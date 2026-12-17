using Hotfix.Framework.Localization;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Config
{
	/// <summary>
	/// 多语言表适配器（Game 层实现）：包装生成的 TbLocalization 表为框架侧契约。
	/// </summary>
	public sealed class LocalizationTableAdapter : ILocalizationTable
	{
		/// <summary>
		/// 多语言配置表。
		/// </summary>
		private readonly TbLocalization m_table;

		/// <summary>
		/// 包装多语言配置表。
		/// </summary>
		/// <param name="table">多语言配置表（可为 null）。</param>
		public LocalizationTableAdapter(TbLocalization table)
		{
			m_table = table;
		}

		/// <summary>
		/// 按 key 取译文。
		/// </summary>
		/// <param name="key">多语言 key。</param>
		/// <returns>译文；行缺失返回 null（空串表示译文为空）。</returns>
		public string GetValue(string key)
		{
			var row = m_table?.Get(key);
			return row == null ? null : row.Value;
		}
	}
}

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Localization
{
	/// <summary>
	/// 多语言表（框架侧契约）：由 Game 层包装配置表后注入，供取词与英语兜底使用。
	/// </summary>
	public interface ILocalizationTable
	{
		/// <summary>
		/// 按 key 取译文。
		/// </summary>
		/// <param name="key">多语言 key。</param>
		/// <returns>译文；行缺失返回 null（空串表示该行存在但译文为空）。</returns>
		string GetValue(string key);
	}
}

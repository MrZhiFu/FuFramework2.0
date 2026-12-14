// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Save
{
	/// <summary>
	/// 存档读取结果状态。
	/// </summary>
	public enum ELoadStatus
	{
		/// <summary>
		/// 主文件读取成功。
		/// </summary>
		Loaded = 0,

		/// <summary>
		/// 主文件不可用，从上一份备份读取成功。
		/// </summary>
		LoadedFromBackup = 1,

		/// <summary>
		/// 存档不存在。
		/// </summary>
		Missing = 2,

		/// <summary>
		/// 主文件与备份均损坏，已隔离为 .corrupt。
		/// </summary>
		Corrupt = 3,
	}
}

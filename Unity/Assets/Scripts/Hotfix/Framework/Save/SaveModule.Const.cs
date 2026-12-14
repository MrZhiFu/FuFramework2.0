// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Save
{
	/// <summary>
	/// 存档模块——常量分部：目录、扩展名、文件后缀（单一事实源）。
	/// </summary>
	public sealed partial class SaveModule
	{
		/// <summary>
		/// 存档目录（persistentDataPath 下）。
		/// </summary>
		public const string DIR_SAVE = "LocalData";

		/// <summary>
		/// 存档文件扩展名。
		/// </summary>
		public const string FILE_EXT = ".data";

		/// <summary>
		/// 临时文件后缀。
		/// </summary>
		public const string TEMP_SUFFIX = ".tmp";

		/// <summary>
		/// 上一份存档的后缀。
		/// </summary>
		public const string BACKUP_SUFFIX = ".bak";

		/// <summary>
		/// 损坏文件隔离后缀。
		/// </summary>
		public const string CORRUPT_SUFFIX = ".corrupt";

		/// <summary>
		/// 自动保存间隔（秒）：存在脏数据时按这个间隔异步落盘。
		/// </summary>
		public const float AUTO_SAVE_INTERVAL_SECONDS = 60f;
	}
}

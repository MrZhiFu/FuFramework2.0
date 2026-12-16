// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Save
{
	/// <summary>
	/// 游戏业务存档键（磁盘文件名为 键 + ".data"）。
	/// </summary>
	public static class SaveKeys
	{
		/// <summary>
		/// 语言设置。
		/// </summary>
		public const string Language = "Language";

		/// <summary>
		/// 声音设置。
		/// </summary>
		public const string Sound = "Sound";

		/// <summary>
		/// 红点数据。
		/// </summary>
		public const string RedDot = "RedDot";

		/// <summary>
		/// 玩家数据。
		/// </summary>
		public const string Player = "Player";

		/// <summary>
		/// 背包数据。
		/// </summary>
		public const string Inventory = "Inventory";

		/// <summary>
		/// 新手引导进度存档键（本地存档 LocalData/Guide.data）。
		/// </summary>
		public const string Guide = "Guide";
	}
}

namespace Hotfix.Game.UI
{
	/// <summary>
	/// 飞道具常量：飞行数量、时长与表现参数。
	/// </summary>
	public static class FlyItemConst
	{
		/// <summary>
		/// 一次飞行最少生成的图标个数
		/// </summary>
		public const int FLY_ITEM_MIN = 3;

		/// <summary>
		/// 一次飞行最多生成的图标个数
		/// </summary>
		public const int FLY_ITEM_MAX = 10;

		/// <summary>
		/// 数量归一化上限（数量达到该值时按最多图标个数飞）
		/// </summary>
		public const int FLY_ITEM_NUMBER_MAX = 100;

		/// <summary>
		/// 相邻图标出发间隔（秒）
		/// </summary>
		public const float FLY_ITEM_STEP_TIME = 0.03f;

		/// <summary>
		/// 单个图标飞行总时长（秒）
		/// </summary>
		public const float FLY_ITEM_FLY_TIME = 1f;

		/// <summary>
		/// 贝塞尔控制点随机半径（像素）
		/// </summary>
		public const float FLY_ITEM_FLY_RADIUS = 400f;

		/// <summary>
		/// 每颗飞行图标跟的残影个数
		/// </summary>
		public const int FLY_GHOST_COUNT = 2;

		/// <summary>
		/// 相邻残影之间的延迟时间（秒）
		/// </summary>
		public const float FLY_GHOST_DELAY = 0.06f;

		/// <summary>
		/// 第一层残影的基准透明度（越靠后越淡）
		/// </summary>
		public const float FLY_GHOST_BASE_ALPHA = 0.35f;

		/// <summary>
		/// 相邻残影之间的缩放递减步长（越靠后越小）
		/// </summary>
		public const float FLY_GHOST_SCALE_STEP = 0.15f;

		/// <summary>
		/// 残影最小缩放（防止残影个数调大后缩放变成负数）
		/// </summary>
		public const float FLY_GHOST_MIN_SCALE = 0.2f;

		/// <summary>
		/// 到达脉冲的放大倍率
		/// </summary>
		public const float ARRIVAL_PULSE_SCALE = 1.1f;

		/// <summary>
		/// 到达脉冲单程时长（秒）
		/// </summary>
		public const float ARRIVAL_PULSE_DURATION = 0.08f;
	}
}

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 引导模块常量。
	/// </summary>
	public sealed partial class GuideModule
	{
		/// <summary>
		/// 行为树 Runner 的 Tick 间隔（秒）。
		/// </summary>
		private const float RUNNER_TICK_INTERVAL = 0.1f;

		/// <summary>
		/// 玩家空闲轮询间隔（秒）。
		/// </summary>
		private const float IDLE_POLL_INTERVAL = 0.5f;

		/// <summary>
		/// 主界面窗口名（PlayerIdle 门控用）。
		/// </summary>
		private const string MAIN_WIN_NAME = "WinMain";

		/// <summary>
		/// 引导专属窗口名（完成/中断时统一关闭）。
		/// </summary>
		private static readonly string[] sr_guideRelatedWinNames = { "WinGuidance", "WinDialogue" };
	}
}

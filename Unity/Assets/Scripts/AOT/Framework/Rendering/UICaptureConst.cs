// ReSharper disable once CheckNamespace
namespace AOT.Framework.Rendering
{
	/// <summary>
	/// UI 抓图使用的渲染资源约定。
	/// </summary>
	public static class UICaptureConst
	{
		/// <summary>
		/// 离屏相机使用独立渲染器，避免改写主相机栈的共享颜色附件。
		/// </summary>
		public const int OFFSCREEN_RENDERER = 2;

		/// <summary>
		/// 渐入时同时采样未处理的背景。
		/// </summary>
		public const string FADE_KEYWORD = "BLUR_FADE";

		/// <summary>
		/// 覆盖在本帧渲染点之后才请求截屏的情况，缺失渲染通道时允许正常开窗。
		/// </summary>
		internal const int CAPTURE_WAIT_FRAMES = 3;

		/// <summary>
		/// 离屏相机物体名称。
		/// </summary>
		internal const string OFFSCREEN_CAMERA_NAME = "UI Capture Camera";

		/// <summary>
		/// 抓屏命令缓冲区的性能采样名称。
		/// </summary>
		internal const string SAMPLE_NAME = "UI backdrop capture";
	}
}

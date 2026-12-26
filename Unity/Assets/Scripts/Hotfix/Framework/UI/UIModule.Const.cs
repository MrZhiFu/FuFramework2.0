using UnityEngine;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.UI
{
	/// <summary>
	/// 界面管理模块——常量分部：窗口池与背景模糊运行时参数（单一事实源）。
	/// </summary>
	public sealed partial class UIModule
	{
		#region 窗口对象池默认参数

		/// <summary>
		/// 界面实例对象池自动销毁检查的间隔秒数。
		/// </summary>
		private const float DEFAULT_AUTO_DISPOSE_CHECK_INTERVAL = 60f;

		/// <summary>
		/// 界面实例对象池的容量。
		/// </summary>
		private const int DEFAULT_POOL_CAPACITY = 16;

		/// <summary>
		/// 界面实例对象池对象过期秒数。
		/// </summary>
		private const float DEFAULT_POOL_EXPIRE_TIME_AFTER_IDLE = 60f;

		#endregion

		#region 背景模糊

		/// <summary>
		/// 模糊 Shader 资源名称。
		/// </summary>
		private const string BLUR_SHADER_NAME = "UIBlurBackground";

		/// <summary>
		/// 普通界面和低画质最多降到屏幕宽高的八分之一。
		/// </summary>
		private const int BLUR_NORMAL_LEVELS = 2;

		/// <summary>
		/// 中高画质的弹窗多降一级，弱化下层界面的文字和按钮。
		/// </summary>
		private const int BLUR_WINDOW_LEVELS = 3;

		/// <summary>
		/// 普通界面的背景压暗强度。
		/// </summary>
		private const float BLUR_NORMAL_MASK = 0.30f;

		/// <summary>
		/// 弹窗及以上层级的背景压暗强度。
		/// </summary>
		private const float BLUR_WINDOW_MASK = 0.35f;

		/// <summary>
		/// 普通界面的背景渐入秒数。
		/// </summary>
		private const float BLUR_NORMAL_DURATION = 0.25f;

		/// <summary>
		/// 弹窗及以上层级的背景渐入秒数。
		/// </summary>
		private const float BLUR_WINDOW_DURATION = 0.20f;

		/// <summary>
		/// 在最后一次升采样时保留的色彩饱和度。
		/// </summary>
		private const float BLUR_SATURATION = 0.85f;

		/// <summary>
		/// 每边缩小一半，保持屏幕宽高比。
		/// </summary>
		private const int BLUR_DOWNSAMPLE = 2;

		/// <summary>
		/// 离屏绘制 UI 时为模板遮罩申请的深度位数。
		/// </summary>
		private const int BLUR_STENCIL_DEPTH = 24;

		/// <summary>
		/// Dual Kawase 降采样通道索引，显示通道在前。
		/// </summary>
		private const int BLUR_DOWN_PASS = 1;

		/// <summary>
		/// Dual Kawase 升采样通道索引。
		/// </summary>
		private const int BLUR_UP_PASS = 2;

		/// <summary>
		/// 背板节点名。
		/// </summary>
		private const string BLUR_IMAGE_NAME = "__UIBlurBackground";

		/// <summary>
		/// 未压暗的背景原图。
		/// </summary>
		private static readonly int sr_blurRawTex = Shader.PropertyToID("_BlurRawTex");

		/// <summary>
		/// 已计算的模糊图。
		/// </summary>
		private static readonly int sr_blurBgTex = Shader.PropertyToID("_BlurBGTex");

		/// <summary>
		/// 升采样输出的色彩饱和度。
		/// </summary>
		private static readonly int sr_blurSaturation = Shader.PropertyToID("_BlurSaturation");

		/// <summary>
		/// 背板的压暗强度。
		/// </summary>
		private static readonly int sr_maskPower = Shader.PropertyToID("_MaskPower");

		/// <summary>
		/// 模糊渐入进度。
		/// </summary>
		private static readonly int sr_blurProgress = Shader.PropertyToID("_BlurProgress");

		#endregion

		#region 池缓存根节点

		/// <summary>
		/// UI 对象池回收根节点名称
		/// </summary>
		private const string CACHE_POOL_NODE_NAME = "CachePool";

		#endregion
	}
}

// ReSharper disable once CheckNamespace

namespace FuFramework.Core.Editor
{
	/// <summary>
	/// FuFramework 编辑器菜单优先级——构建段（partial 拆分，控制主文件行数）。
	/// 平台组基准间隔 20，保证 Unity 在同一父菜单下自动插入分隔线。
	/// </summary>
	public static partial class FuMenuPriority
	{
		#region 构建

		/// <summary>
		/// 单窗口构建段基准值（排在构建设置段之前）。
		/// </summary>
		private const int BUILD_WINDOW_BASE = 180;

		/// <summary>
		/// 打开单窗口构建入口。
		/// </summary>
		public const int BUILD_WINDOW = BUILD_WINDOW_BASE + 0;

		/// <summary>
		/// 构建设置窗口段基准值。
		/// </summary>
		private const int BUILD_SETTINGS_BASE = 200;

		/// <summary>
		/// 打开构建设置窗口。
		/// </summary>
		public const int BUILD_SETTINGS = BUILD_SETTINGS_BASE + 0;

		/// <summary>
		/// 打开渠道与签名窗口。
		/// </summary>
		public const int BUILD_CATALOG = BUILD_SETTINGS_BASE + 1;

		/// <summary>
		/// 构建订单段基准值。
		/// </summary>
		private const int BUILD_REQUEST_BASE = BUILD_SETTINGS_BASE + 10;

		/// <summary>
		/// 选择 JSON 构建订单并执行。
		/// </summary>
		public const int BUILD_REQUEST = BUILD_REQUEST_BASE + 0;

		/// <summary>
		/// Android 构建段基准值。
		/// </summary>
		private const int BUILD_ANDROID_BASE = 220;

		/// <summary>
		/// 重建 Android 资源包。
		/// </summary>
		public const int BUILD_ANDROID_RESOURCE_BUNDLE = BUILD_ANDROID_BASE + 0;

		/// <summary>
		/// 构建 Android Debug 包。
		/// </summary>
		public const int BUILD_ANDROID_DEBUG = BUILD_ANDROID_BASE + 1;

		/// <summary>
		/// 构建 Android Release 包。
		/// </summary>
		public const int BUILD_ANDROID_RELEASE = BUILD_ANDROID_BASE + 2;

		/// <summary>
		/// iOS 构建段基准值。
		/// </summary>
		private const int BUILD_IOS_BASE = 240;

		/// <summary>
		/// 重建 iOS 资源包。
		/// </summary>
		public const int BUILD_IOS_RESOURCE_BUNDLE = BUILD_IOS_BASE + 0;

		/// <summary>
		/// 构建 iOS Debug 工程。
		/// </summary>
		public const int BUILD_IOS_DEBUG = BUILD_IOS_BASE + 1;

		/// <summary>
		/// 构建 iOS Release 工程。
		/// </summary>
		public const int BUILD_IOS_RELEASE = BUILD_IOS_BASE + 2;

		/// <summary>
		/// Windows 构建段基准值。
		/// </summary>
		private const int BUILD_WINDOWS_BASE = 260;

		/// <summary>
		/// 重建 Windows 资源包。
		/// </summary>
		public const int BUILD_WINDOWS_RESOURCE_BUNDLE = BUILD_WINDOWS_BASE + 0;

		/// <summary>
		/// 构建 Windows Debug 包。
		/// </summary>
		public const int BUILD_WINDOWS_DEBUG = BUILD_WINDOWS_BASE + 1;

		/// <summary>
		/// 构建 Windows Release 包。
		/// </summary>
		public const int BUILD_WINDOWS_RELEASE = BUILD_WINDOWS_BASE + 2;

		/// <summary>
		/// WebGL 构建段基准值。
		/// </summary>
		private const int BUILD_WEBGL_BASE = 280;

		/// <summary>
		/// 重建 WebGL 资源包。
		/// </summary>
		public const int BUILD_WEBGL_RESOURCE_BUNDLE = BUILD_WEBGL_BASE + 0;

		/// <summary>
		/// 构建 WebGL Debug 工程。
		/// </summary>
		public const int BUILD_WEBGL_DEBUG = BUILD_WEBGL_BASE + 1;

		/// <summary>
		/// 构建 WebGL Release 工程。
		/// </summary>
		public const int BUILD_WEBGL_RELEASE = BUILD_WEBGL_BASE + 2;

		/// <summary>
		/// 微信小游戏构建段基准值。
		/// </summary>
		private const int BUILD_WECHAT_BASE = 300;

		/// <summary>
		/// 重建微信小游戏资源包。
		/// </summary>
		public const int BUILD_WECHAT_RESOURCE_BUNDLE = BUILD_WECHAT_BASE + 0;

		/// <summary>
		/// 构建微信小游戏 Debug 产物。
		/// </summary>
		public const int BUILD_WECHAT_DEBUG = BUILD_WECHAT_BASE + 1;

		/// <summary>
		/// 构建微信小游戏 Release 产物。
		/// </summary>
		public const int BUILD_WECHAT_RELEASE = BUILD_WECHAT_BASE + 2;

		/// <summary>
		/// 抖音小游戏构建段基准值。
		/// </summary>
		private const int BUILD_DOUYIN_BASE = 320;

		/// <summary>
		/// 重建抖音小游戏资源包。
		/// </summary>
		public const int BUILD_DOUYIN_RESOURCE_BUNDLE = BUILD_DOUYIN_BASE + 0;

		/// <summary>
		/// 构建抖音小游戏 Debug 产物。
		/// </summary>
		public const int BUILD_DOUYIN_DEBUG = BUILD_DOUYIN_BASE + 1;

		/// <summary>
		/// 构建抖音小游戏 Release 产物。
		/// </summary>
		public const int BUILD_DOUYIN_RELEASE = BUILD_DOUYIN_BASE + 2;

		/// <summary>
		/// 构建热更段基准值（热更代码 DLL 处理）。
		/// </summary>
		private const int BUILD_HOTFIX_BASE = 340;

		/// <summary>
		/// 编译热更 DLL 并复制产物（CompileDll + 两个 Copy 的合并入口）。
		/// </summary>
		public const int BUILD_HOTFIX_COMPILE_AND_COPY = BUILD_HOTFIX_BASE + 0;

		/// <summary>
		/// 复制热更新代码 DLL 到 Assets/Bundles/Code。
		/// </summary>
		public const int BUILD_HOTFIX_COPY_HOTFIX_CODE = BUILD_HOTFIX_BASE + 1;

		/// <summary>
		/// 复制 AOT 代码 DLL 到 Assets/Bundles/AOTCode。
		/// </summary>
		public const int BUILD_HOTFIX_COPY_AOT_CODE = BUILD_HOTFIX_BASE + 2;

		/// <summary>
		/// 构建程序集标记段基准值（HotFix.asmdef 编辑器兼容标记）。
		/// </summary>
		private const int BUILD_ASMDEF_BASE = 400;

		/// <summary>
		/// 标记 HotFix.asmdef 程序集在 Editor 环境下也可使用。
		/// </summary>
		public const int BUILD_ASMDEF_MARK_EDITOR_AVAILABLE = BUILD_ASMDEF_BASE + 0;

		/// <summary>
		/// 标记 HotFix.asmdef 程序集仅在非 Editor 环境（运行时）下使用。
		/// </summary>
		public const int BUILD_ASMDEF_MARK_RUNTIME_ONLY = BUILD_ASMDEF_BASE + 1;

		#endregion
	}
}

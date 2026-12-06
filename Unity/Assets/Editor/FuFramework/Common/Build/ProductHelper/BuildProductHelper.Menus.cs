using UnityEditor;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产品帮助类——菜单入口部分：各平台×模式构建、各平台资源包重建、一键热更链。
	/// 菜单分组与顺序由 FuMenuPriority 统一管理。
	/// </summary>
	public static partial class BuildProductHelper
	{
		#region 热更链

		/// <summary>
		/// 编译热更DLL并复制产物：HybridCLR/Compile → Copy Hotfix Code → Copy AOT Code。
		/// </summary>
		[MenuItem("FuFramework/Build/Compile And Copy Hotfix(编译热更DLL并复制产物)", false, FuMenuPriority.BUILD_HOTFIX_COMPILE_AND_COPY)]
		public static void CompileAndCopyHotfix()
		{
			CompileAndCopyHotfixInternal();
		}

		#endregion

		#region Android

		/// <summary>
		/// 重建 Android 资源包。
		/// </summary>
		[MenuItem("FuFramework/Build/Android/构建资源包", false, FuMenuPriority.BUILD_ANDROID_RESOURCE_BUNDLE)]
		public static void BuildAndroidResourceBundle()
		{
			BuildResourceBundleForPlatform(BuildTarget.Android);
		}

		/// <summary>
		/// 构建 Android Debug 包。
		/// </summary>
		[MenuItem("FuFramework/Build/Android/Debug", false, FuMenuPriority.BUILD_ANDROID_DEBUG)]
		public static void BuildAndroidDebug()
		{
			BuildPlatform(EBuildPlatform.Android, EBuildMode.Debug);
		}

		/// <summary>
		/// 构建 Android Release 包。
		/// </summary>
		[MenuItem("FuFramework/Build/Android/Release", false, FuMenuPriority.BUILD_ANDROID_RELEASE)]
		public static void BuildAndroidRelease()
		{
			BuildPlatform(EBuildPlatform.Android, EBuildMode.Release);
		}

		#endregion

		#region iOS

		/// <summary>
		/// 重建 iOS 资源包。
		/// </summary>
		[MenuItem("FuFramework/Build/iOS/构建资源包", false, FuMenuPriority.BUILD_IOS_RESOURCE_BUNDLE)]
		public static void BuildIosResourceBundle()
		{
			BuildResourceBundleForPlatform(BuildTarget.iOS);
		}

		/// <summary>
		/// 构建 iOS Debug 工程。
		/// </summary>
		[MenuItem("FuFramework/Build/iOS/Debug", false, FuMenuPriority.BUILD_IOS_DEBUG)]
		public static void BuildIosDebug()
		{
			BuildPlatform(EBuildPlatform.Ios, EBuildMode.Debug);
		}

		/// <summary>
		/// 构建 iOS Release 工程。
		/// </summary>
		[MenuItem("FuFramework/Build/iOS/Release", false, FuMenuPriority.BUILD_IOS_RELEASE)]
		public static void BuildIosRelease()
		{
			BuildPlatform(EBuildPlatform.Ios, EBuildMode.Release);
		}

		#endregion

		#region Windows

		/// <summary>
		/// 重建 Windows 资源包。
		/// </summary>
		[MenuItem("FuFramework/Build/Windows/构建资源包", false, FuMenuPriority.BUILD_WINDOWS_RESOURCE_BUNDLE)]
		public static void BuildWindowsResourceBundle()
		{
			BuildResourceBundleForPlatform(BuildTarget.StandaloneWindows64);
		}

		/// <summary>
		/// 构建 Windows Debug 包。
		/// </summary>
		[MenuItem("FuFramework/Build/Windows/Debug", false, FuMenuPriority.BUILD_WINDOWS_DEBUG)]
		public static void BuildWindowsDebug()
		{
			BuildPlatform(EBuildPlatform.Windows, EBuildMode.Debug);
		}

		/// <summary>
		/// 构建 Windows Release 包。
		/// </summary>
		[MenuItem("FuFramework/Build/Windows/Release", false, FuMenuPriority.BUILD_WINDOWS_RELEASE)]
		public static void BuildWindowsRelease()
		{
			BuildPlatform(EBuildPlatform.Windows, EBuildMode.Release);
		}

		#endregion

		#region WebGL

		/// <summary>
		/// 重建 WebGL 资源包。
		/// </summary>
		[MenuItem("FuFramework/Build/WebGL/构建资源包", false, FuMenuPriority.BUILD_WEBGL_RESOURCE_BUNDLE)]
		public static void BuildWebGLResourceBundle()
		{
			BuildResourceBundleForPlatform(BuildTarget.WebGL);
		}

		/// <summary>
		/// 构建 WebGL Debug 工程。
		/// </summary>
		[MenuItem("FuFramework/Build/WebGL/Debug", false, FuMenuPriority.BUILD_WEBGL_DEBUG)]
		public static void BuildWebGLDebug()
		{
			BuildPlatform(EBuildPlatform.WebGL, EBuildMode.Debug);
		}

		/// <summary>
		/// 构建 WebGL Release 工程。
		/// </summary>
		[MenuItem("FuFramework/Build/WebGL/Release", false, FuMenuPriority.BUILD_WEBGL_RELEASE)]
		public static void BuildWebGLRelease()
		{
			BuildPlatform(EBuildPlatform.WebGL, EBuildMode.Release);
		}

		#endregion

		#region 小游戏资源包

		/// <summary>
		/// 重建微信小游戏资源包（WebGL 资源，小游戏转换前使用）。
		/// </summary>
		[MenuItem("FuFramework/Build/WeChat/构建资源包", false, FuMenuPriority.BUILD_WECHAT_RESOURCE_BUNDLE)]
		public static void BuildWeChatResourceBundle()
		{
			BuildResourceBundleForPlatform(BuildTarget.WebGL);
		}

		/// <summary>
		/// 重建抖音小游戏资源包（WebGL 资源，小游戏转换前使用）。
		/// </summary>
		[MenuItem("FuFramework/Build/Douyin/构建资源包", false, FuMenuPriority.BUILD_DOUYIN_RESOURCE_BUNDLE)]
		public static void BuildDouyinResourceBundle()
		{
			BuildResourceBundleForPlatform(BuildTarget.WebGL);
		}

		#endregion

		/// <summary>
		/// 平台守卫后按当前 activeBuildTarget 重建资源包（资源包构建依赖 activeBuildTarget）。
		/// </summary>
		/// <param name="target">期望的构建目标</param>
		private static void BuildResourceBundleForPlatform(BuildTarget target)
		{
			if (!EnsureActiveBuildTarget(target)) return;
			BuildResourceBundle();
		}
	}
}

using System.IO;
using UnityEditor;
using UnityEngine;
using BuildCatalog = FuFramework.Core.Editor.BuildCatalog;
using BuildChannelIdentity = FuFramework.Core.Editor.BuildChannelIdentity;

// ReSharper disable once CheckNamespace
namespace Unity.Editor
{
	/// <summary>
	/// 项目 ProjectSettingEditor，用于编辑器启动时自动统一项目设置。
	///
	/// 设计意图：
	/// 虽然 ProjectSettings.asset 在版本控制中，但实际开发中经常有人在本地临时调整设置
	/// （如切换平台、改 Bundle ID 调试等），事后容易忘记还原，导致提交时带入了非预期的改动。
	/// 使用 [InitializeOnLoadMethod] 在每次编辑器启动时强制覆盖这些关键设置，作为一道安全网，
	/// 确保核心构建配置不会被意外修改。
	///
	/// 此外还负责自动生成必要的 Bundle 相关目录，YooAsset构建管线依赖这些目录。
	///
	/// 注意：这意味着如果你手动修改了以下任何设置，下次打开编辑器时会被重置。这是有意为之的约束。
	/// </summary>
	internal static class ProjectSettingEditor
	{
		/// <summary>
		/// 编辑器启动时自动执行，统一关键 PlayerSettings 并创建必需的 Bundle 目录
		/// </summary>
		[InitializeOnLoadMethod]
		private static void Start()
		{
			// ========== 项目身份（default 渠道统一基线） ==========
			// default 渠道是包名 / 应用名 / 图标 / 签名的唯一事实源；构建结束也恢复到它。
			// 延后到启动后的 update：InitializeOnLoad 阶段资源库尚未就绪，此时 EnsureCatalog
			// 会把已有资产读成 null 并重建，写出的资产 m_Script 为 0，导致每次启动都重建一遍。
			ScheduleApplyDefaultIdentity();

			// ========== 启动画面 ==========
			// 不在这里强制关闭 Splash：Unity Personal 许可证下该写入会被引擎静默忽略并反复改写序列化值，
			// 导致仓库 0↔1 的无意义 diff。Pro 环境如需关闭（用 FairyGUI 自定义启动界面替代），
			// 请恢复下面两行或直接在 Player Settings 手动关闭：
			// PlayerSettings.SplashScreen.show          = false;
			// PlayerSettings.SplashScreen.showUnityLogo = false;

			// ========== 项目信息 ==========
			PlayerSettings.companyName = "FuStudio"; // 公司名称

			// ========== 屏幕方向(只允许横屏) ==========
			PlayerSettings.defaultInterfaceOrientation           = UIOrientation.AutoRotation; // 默认方向设为自动旋转
			PlayerSettings.allowedAutorotateToPortrait           = false;                      // 禁止竖屏
			PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;                      // 禁止倒置竖屏
			PlayerSettings.allowedAutorotateToLandscapeLeft      = true;                       // 允许左横屏
			PlayerSettings.allowedAutorotateToLandscapeRight     = true;                       // 允许右横屏

			// ========== 音频 ==========
			PlayerSettings.muteOtherAudioSources = false; // 不静音其他应用音频（允许后台音乐播放）

			// ========== 窗口与全屏 ==========
			PlayerSettings.statusBarHidden = true;                               // 隐藏系统状态栏
			PlayerSettings.fullScreenMode  = FullScreenMode.ExclusiveFullScreen; // 独占全屏模式（避免窗口化导致的输入延迟）

			// ========== 输入处理 ==========
			// 项目输入链路只依赖旧版 Input（FairyGUI 未启用 FAIRYGUI_INPUT_SYSTEM、SRDebugger 快捷键读 Input.*）。
			// Both 会被 Unity 判定为 Android 不受支持并弹模态警告框阻塞自动化打包，故强制为 Input Manager (Old)。
			// 该设置变更会触发脚本重编译，延后到启动初始化完成后再应用。
			ScheduleEnsureLegacyInputHandler();

#if UNITY_ANDROID
			// ========== Android 平台设置 ==========
			PlayerSettings.Android.renderOutsideSafeArea = true;                                              // 允许渲染到安全区之外（刘海屏适配）
			PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);     // 脚本后端 IL2CPP
			PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Android, ApiCompatibilityLevel.NET_4_6); // API 兼容级别 .NET 4.x
			if (EditorUserBuildSettings.development)
			{
				PlayerSettings.SetIl2CppCompilerConfiguration(BuildTargetGroup.Android, Il2CppCompilerConfiguration.Debug); // Development 模式 Debug 编译（便于排查）
			}
			else
			{
				PlayerSettings.SetIl2CppCompilerConfiguration(BuildTargetGroup.Android, Il2CppCompilerConfiguration.Release); // Release 模式 Release 编译（性能最优）
			}

			PlayerSettings.Android.targetArchitectures    = AndroidArchitecture.ARM64; // 目标 CPU 架构仅 ARM64
			PlayerSettings.Android.androidTVCompatibility = false;                     // 关闭 Android TV 兼容模式
#endif

#if UNITY_IOS
			// ========== iOS 平台设置 ==========
			PlayerSettings.iOS.appleDeveloperTeamID = "XXXXXX";      // Apple Developer Team ID（需替换为实际 ID）
			PlayerSettings.iOS.appleEnableAutomaticSigning = true;   // 启用自动签名
			PlayerSettings.iOS.hideHomeButton = true;                // 隐藏 Home 指示条（全屏沉浸体验）
			PlayerSettings.SetArchitecture(BuildTargetGroup.iOS, 1); // CPU 架构 ARM64
#endif

			// ========== Bundle 目录创建(YooAsset构建管线依赖这些目录) ==========
			var folderList = new[]
			{
				"Assets/StreamingAssets",
				"Assets/Bundles/AOTCode",
				"Assets/Bundles/Code",
				"Assets/Bundles/Shader",
				"Assets/Bundles/Textures",
				"Assets/Bundles/Sprites",
				"Assets/Bundles/Config",
				"Assets/Bundles/Sound",
				"Assets/Bundles/UI"
			};
			foreach (var folder in folderList)
			{
				if (Directory.Exists(folder)) continue;
				Directory.CreateDirectory(folder);
			}

			// 保存设置，确保本次初始化的修改立即写入磁盘
			AssetDatabase.SaveAssets();
		}

		/// <summary>
		/// 强制 Active Input Handling 为 Input Manager (Old)。
		/// 取值：0=Input Manager (Old)、1=Input System Package (New)、2=Both。
		/// PlayerSettings 无公开 API，经 SerializedObject 直接写 ProjectSettings.asset 的 activeInputHandler；
		/// 仅当当前值非 0 时修改，避免无谓的脚本重编译。
		/// </summary>
		private static void EnsureLegacyInputHandler()
		{
			var projectSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
			if (projectSettings == null || projectSettings.Length == 0) return;

			var serializedObject = new SerializedObject(projectSettings[0]);
			var property         = serializedObject.FindProperty("activeInputHandler");
			if (property == null || property.intValue == 0) return;

			property.intValue = 0;
			serializedObject.ApplyModifiedProperties();
			AssetDatabase.SaveAssets();
		}

		/// <summary>
		/// 等待构建数据资产可读的最长帧数；超时仍读不到才按「资产缺失」重建。
		/// </summary>
		private const int IDENTITY_WAIT_MAX_FRAMES = 600;

		/// <summary>
		/// 已等待的帧数。
		/// </summary>
		private static int s_identityWaitFrames;

		/// <summary>
		/// default 渠道身份的一次性 update 回调槽位；资源库就绪后再读构建数据资产。
		/// </summary>
		private static EditorApplication.CallbackFunction s_identityTick;

		/// <summary>
		/// 把 default 渠道身份应用排到资源库就绪后的 update 执行（去重；执行前先移除自身）。
		/// </summary>
		private static void ScheduleApplyDefaultIdentity()
		{
			if (s_identityTick != null) return;
			s_identityTick = () =>
			{
				// 资源库仍在导入/编译时读不到已有资产，此时重建会写出 m_Script 为 0 的坏资产。
				if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
				if (AssetDatabase.LoadAssetAtPath<BuildCatalog>(BuildCatalog.ASSET_PATH) == null &&
				    s_identityWaitFrames++                                               < IDENTITY_WAIT_MAX_FRAMES) return;

				EditorApplication.update -= s_identityTick;
				s_identityTick           =  null;
				s_identityWaitFrames     =  0;
				BuildChannelIdentity.ApplyDefaultIdentity();
			};
			EditorApplication.update += s_identityTick;
		}

		/// <summary>
		/// Input 设置的一次性 update 回调槽位；后台也会 tick，避免依赖编辑器聚焦。
		/// </summary>
		private static EditorApplication.CallbackFunction s_inputHandlerTick;

		/// <summary>
		/// 把 Input 设置应用排到下一次编辑器 update 执行（去重；执行前先移除自身）。
		/// </summary>
		private static void ScheduleEnsureLegacyInputHandler()
		{
			if (s_inputHandlerTick != null) return;
			s_inputHandlerTick = () =>
			{
				EditorApplication.update -= s_inputHandlerTick;
				s_inputHandlerTick       =  null;
				EnsureLegacyInputHandler();
			};
			EditorApplication.update += s_inputHandlerTick;
		}
	}
}

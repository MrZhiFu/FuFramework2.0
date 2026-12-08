using System.IO;
using UnityEditor;
using UnityEngine;
using BuildBaseConfig = FuFramework.Core.Editor.BuildBaseConfig;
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
		/// 公司名称。
		/// </summary>
		private const string COMPANY_NAME = "FuStudio";

		/// <summary>
		/// iOS 开发团队 ID 占位；接入真实签名后替换。
		/// </summary>
		private const string IOS_TEAM_ID = "XXXXXX";

		/// <summary>
		/// 工程设置资产路径。
		/// </summary>
		private const string PROJECT_SETTINGS_ASSET_PATH = "ProjectSettings/ProjectSettings.asset";

		/// <summary>
		/// YooAsset 构建管线依赖的目录清单。
		/// </summary>
		private static readonly string[] sr_bundleFolders =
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

		/// <summary>
		/// 编辑器启动时自动执行：依次应用渠道身份、通用/平台 PlayerSettings，补齐 Bundle 目录，最后落盘。
		/// </summary>
		[InitializeOnLoadMethod]
		private static void Start()
		{
			ApplyCommonPlayerSettings();
			ApplyPlatformSettings();
			EnsureBundleFolders();

			ScheduleApplyDefaultIdentity();
			ScheduleEnsureLegacyInputHandler();

			// 保存设置，确保本次初始化的修改立即写入磁盘
			AssetDatabase.SaveAssets();
		}

		/// <summary>
		/// 应用与平台无关的 PlayerSettings（项目信息、屏幕方向、音频、窗口与全屏）。
		/// 不强制关闭 Splash：Unity Personal 下写入会被静默忽略并反复改写序列化值，导致仓库 0↔1 的无意义 diff；
		/// Pro 环境如需关闭，恢复下面注释的两行或手动关闭。
		/// </summary>
		private static void ApplyCommonPlayerSettings()
		{
			// Pro 环境如需关闭 Splash，恢复以下两行：
			// PlayerSettings.SplashScreen.show          = false;
			// PlayerSettings.SplashScreen.showUnityLogo = false;

			PlayerSettings.companyName = COMPANY_NAME;

			// 屏幕方向：只允许横屏
			PlayerSettings.defaultInterfaceOrientation           = UIOrientation.AutoRotation;
			PlayerSettings.allowedAutorotateToPortrait           = false;
			PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
			PlayerSettings.allowedAutorotateToLandscapeLeft      = true;
			PlayerSettings.allowedAutorotateToLandscapeRight     = true;

			PlayerSettings.muteOtherAudioSources = false;
			PlayerSettings.statusBarHidden       = true;
			PlayerSettings.fullScreenMode        = FullScreenMode.ExclusiveFullScreen;
		}

		/// <summary>
		/// 应用各平台的 PlayerSettings；未启用的平台由编译宏裁掉。
		/// </summary>
		private static void ApplyPlatformSettings()
		{
#if UNITY_ANDROID
			PlayerSettings.Android.renderOutsideSafeArea = true;
			PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
			PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Android, ApiCompatibilityLevel.NET_4_6);
			PlayerSettings.SetIl2CppCompilerConfiguration(BuildTargetGroup.Android,
				EditorUserBuildSettings.development
					? Il2CppCompilerConfiguration.Debug
					: Il2CppCompilerConfiguration.Release);
			PlayerSettings.Android.targetArchitectures    = AndroidArchitecture.ARM64;
			PlayerSettings.Android.androidTVCompatibility = false;
#endif

#if UNITY_IOS
			PlayerSettings.iOS.appleDeveloperTeamID        = IOS_TEAM_ID;
			PlayerSettings.iOS.appleEnableAutomaticSigning = true;
			PlayerSettings.iOS.hideHomeButton              = true;
			PlayerSettings.SetArchitecture(BuildTargetGroup.iOS, 1);
#endif
		}

		/// <summary>
		/// 创建 YooAsset 构建管线依赖的目录。
		/// </summary>
		private static void EnsureBundleFolders()
		{
			foreach (var folder in sr_bundleFolders)
			{
				if (Directory.Exists(folder)) continue;
				Directory.CreateDirectory(folder);
			}
		}

		/// <summary>
		/// 强制 Active Input Handling 为 Input Manager (Old)。
		/// 取值：0=Input Manager (Old)、1=Input System Package (New)、2=Both。
		/// PlayerSettings 无公开 API，经 SerializedObject 直接写 ProjectSettings.asset 的 activeInputHandler；
		/// 仅当当前值非 0 时修改，避免无谓的脚本重编译。
		/// </summary>
		private static void EnsureLegacyInputHandler()
		{
			var projectSettings = AssetDatabase.LoadAllAssetsAtPath(PROJECT_SETTINGS_ASSET_PATH);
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
		/// InitializeOnLoad 阶段资产库尚未就绪，此时 EnsureBaseConfig 会把已有资产读成 null 并重建，
		/// 写出 m_Script 为 0 的坏资产；因此等资产可读或超时后再应用。
		/// </summary>
		private static void ScheduleApplyDefaultIdentity()
		{
			if (s_identityTick != null) return;
			s_identityTick = () =>
			{
				if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
				// 资产暂时读不到时先等待导入完成；超时才按「缺失」处理。
				if (AssetDatabase.LoadAssetAtPath<BuildBaseConfig>(BuildBaseConfig.ASSET_PATH) == null && s_identityWaitFrames++ < IDENTITY_WAIT_MAX_FRAMES) return;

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
		/// 该设置变更会触发脚本重编译，必须等启动初始化完成后再写入。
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

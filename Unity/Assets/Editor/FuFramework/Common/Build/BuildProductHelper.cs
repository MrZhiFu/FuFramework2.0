using System;
using System.Diagnostics;
using System.IO;
using HybridCLR.Editor.Commands;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;
using Debug = UnityEngine.Debug;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产品帮助类（统一打包入口）。
	/// 功能：
	///     1. 构建各平台 Player 产品（Windows/MacOS/APK/AAB/WebGL/Xcode）。
	///     2. 一键热更链：编译热更 DLL → 复制热更产物 → 重建资源包 → 打 APK（对应 fu-device-build 全流程）。
	///     3. 发布后自动递增版本号。
	/// 热更产物取源约定见 BuildHotfixHelper：热更 DLL 取 HybridCLRData/HotUpdateDlls，AOT 元数据按
	/// AOTGenericReferences.PatchedAOTAssemblyList 清单复制。
	/// </summary>
	public static class BuildProductHelper
	{
		/// <summary>
		/// Android 签名密钥文件路径（相对 Unity 工程根；Unity 会以 {inproject} 形式持久化，不绑定本机绝对路径。
		/// Tools 位于 Unity 工程根上一级，故需 ../。测试签名随仓库分发；正式发布前须换钥）
		/// </summary>
		private const string ANDROID_KEYSTORE_PATH = "../Tools/Keystore/user.keystore";

		/// <summary>
		/// Android 签名密钥别名
		/// </summary>
		private const string ANDROID_KEY_ALIAS = "fukey";

		/// <summary>
		/// Android 签名密钥库密码
		/// </summary>
		private const string ANDROID_KEYSTORE_PASS = "123456";

		/// <summary>
		/// Android 签名密钥别名密码
		/// </summary>
		private const string ANDROID_KEY_ALIAS_PASS = "123456";

		/// <summary>
		/// 构建导出根目录
		/// </summary>
		private static string BuildRootPath => $"{GetProjectPath()}/Builds";

		/// <summary>
		/// 构建时间
		/// </summary>
		private static string s_buildTime;

		static BuildProductHelper()
		{
			UpdateBuildTime();
		}

		// ---------------- 一键热更链 ----------------

		/// <summary>
		/// 编译热更DLL并复制产物：HybridCLR/Compile → Copy Hotfix Code → Copy AOT Code。
		/// 对应手动三步的合并入口；产物新鲜度由 Compile 保证。
		/// </summary>
		[MenuItem("FuFramework/Build/Compile And Copy Hotfix(编译热更DLL并复制产物)", false, FuMenuPriority.BUILD_HOTFIX_COMPILE_AND_COPY)]
		public static void CompileAndCopyHotfix()
		{
			CompileAndCopyHotfixInternal();
		}

		/// <summary>
		/// 编译热更DLL并复制产物的实现；任一步失败即返回 false（供一键链中止）。
		/// </summary>
		/// <returns>是否全部成功</returns>
		internal static bool CompileAndCopyHotfixInternal()
		{
			// CompileDll 按 Player 规则编译（UNITY_EDITOR 未定义），热更 DLL 输出到 HotUpdateDlls/{平台}
			CompileDllCommand.CompileDll(EditorUserBuildSettings.activeBuildTarget);

			if (!BuildHotfixHelper.CopyHotfixCode())
			{
				Debug.LogError("[BuildProductHelper] 复制热更 DLL 失败，中止热更链。");
				return false;
			}

			if (!BuildHotfixHelper.CopyAOTCode())
			{
				Debug.LogError("[BuildProductHelper] 复制 AOT 补充元数据失败，中止热更链。");
				return false;
			}

			return true;
		}

		/// <summary>
		/// 一键构建 Android Development 包（完整热更链）：编译热更DLL → 复制产物 → 重建资源包 → 打 APK。
		/// 对应 fu-device-build 全流程；Development 模式保证设备端探针等服务不被剔除。
		/// </summary>
		[MenuItem("FuFramework/Build/Android Dev Full(一键热更链打包Android Development APK)", false, FuMenuPriority.BUILD_PRODUCT_ANDROID_DEV_FULL)]
		public static void BuildAndroidDevFull()
		{
			var previousDevelopment = EditorUserBuildSettings.development;
			try
			{
				if (!CompileAndCopyHotfixInternal())
				{
					Debug.LogError("[BuildProductHelper] 热更产物准备失败，中止一键打包。");
					return;
				}

				// 资源包必须在热更产物复制之后重建（DLL → 资源包顺序铁律）
				if (!BuildResourceBundle())
				{
					Debug.LogError("[BuildProductHelper] 资源包构建失败，中止一键打包。");
					return;
				}

				EditorUserBuildSettings.development = true;
				BuildPlayer(BuildTarget.Android, EPlayerOutput.Apk);
			}
			finally
			{
				EditorUserBuildSettings.development = previousDevelopment;
			}
		}

		// ---------------- 各平台构建 ----------------

		/// <summary>
		/// 发布 Windows X64 平台
		/// </summary>
		[MenuItem("FuFramework/Build/Windows X64", false, FuMenuPriority.BUILD_PRODUCT_WINDOWS_X64)]
		public static void BuildToWindows64()
		{
			BuildPlayer(BuildTarget.StandaloneWindows64, EPlayerOutput.Exe);
		}

		/// <summary>
		/// 发布 MacOS 平台
		/// </summary>
		[MenuItem("FuFramework/Build/MacOS", false, FuMenuPriority.BUILD_PRODUCT_MACOS)]
		public static void BuildToMacOS()
		{
			BuildPlayer(BuildTarget.StandaloneOSX, EPlayerOutput.App);
		}

		/// <summary>
		/// 发布 APK
		/// </summary>
		[MenuItem("FuFramework/Build/Apk", false, FuMenuPriority.BUILD_PRODUCT_APK)]
		public static void BuildToAndroidApk()
		{
			BuildPlayer(BuildTarget.Android, EPlayerOutput.Apk);
		}

		/// <summary>
		/// 发布 AAB
		/// </summary>
		[MenuItem("FuFramework/Build/AAB", false, FuMenuPriority.BUILD_PRODUCT_AAB)]
		public static void BuildToAndroidAab()
		{
			BuildPlayer(BuildTarget.Android, EPlayerOutput.Aab);
		}

		/// <summary>
		/// 发布 WebGL
		/// </summary>
		[MenuItem("FuFramework/Build/WebGL", false, FuMenuPriority.BUILD_PRODUCT_WEBGL)]
		public static void BuildToWebGL()
		{
			BuildPlayer(BuildTarget.WebGL, EPlayerOutput.Directory);
		}

		/// <summary>
		/// 发布 Xcode Debug 工程
		/// </summary>
		[MenuItem("FuFramework/Build/Xcode Project Debug", false, FuMenuPriority.BUILD_PRODUCT_XCODE_DEBUG)]
		public static void BuildToXcodeDebug()
		{
			var previousDevelopment = EditorUserBuildSettings.development;
			try
			{
				EditorUserBuildSettings.development = true;
				BuildPlayer(BuildTarget.iOS, EPlayerOutput.Directory);
			}
			finally
			{
				EditorUserBuildSettings.development = previousDevelopment;
			}
		}

		/// <summary>
		/// 发布 Xcode Release 工程
		/// </summary>
		[MenuItem("FuFramework/Build/Xcode Project Release", false, FuMenuPriority.BUILD_PRODUCT_XCODE_RELEASE)]
		public static void BuildToXcodeRelease()
		{
			var previousDevelopment = EditorUserBuildSettings.development;
			try
			{
				EditorUserBuildSettings.development = false;
				BuildPlayer(BuildTarget.iOS, EPlayerOutput.Directory);
			}
			finally
			{
				EditorUserBuildSettings.development = previousDevelopment;
			}
		}

		// ---------------- 构建核心 ----------------

		/// <summary>
		/// Player 产物形态
		/// </summary>
		private enum EPlayerOutput
		{
			/// <summary>
			/// 可执行文件（productName.exe）
			/// </summary>
			Exe,

			/// <summary>
			/// 应用包（productName.app）
			/// </summary>
			App,

			/// <summary>
			/// 单文件安装包（*.apk）
			/// </summary>
			Apk,

			/// <summary>
			/// 应用包（*.aab）
			/// </summary>
			Aab,

			/// <summary>
			/// 目录产物（WebGL/Xcode 工程）
			/// </summary>
			Directory,
		}

		/// <summary>
		/// 统一构建核心：平台守卫 → 签名守卫 → 构建设置 → BuildPlayer → 清理后备目录 → 复制Steam配置 → 打开产物。
		/// 所有平台入口共用；构建失败不产生"构建成功"日志，也不打开产物目录。
		/// 热更程序集由 HybridCLR 的 FilterHotFixAssemblies 构建钩子自动排除出 Player，无需改 asmdef。
		/// </summary>
		/// <param name="target">目标平台</param>
		/// <param name="outputKind">产物形态</param>
		private static void BuildPlayer(BuildTarget target, EPlayerOutput outputKind)
		{
			if (!EnsureActiveBuildTarget(target)) return;
			if ((target == BuildTarget.Android) && !EnsureLegacyInputHandlerForBuild()) return;
			if ((target == BuildTarget.Android) && !EnsureAndroidSigning()) return;

			UpdateBuildTime();

			// 构建设置：Splash 由 ProjectSettingEditor 启动时统一重置，此处不再重复设置
			if (target == BuildTarget.Android)
			{
				EditorUserBuildSettings.buildAppBundle               = outputKind == EPlayerOutput.Aab;
				EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
				if (outputKind == EPlayerOutput.Aab) EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;
			}

			AssetDatabase.SaveAssets();

			var outputPath = BuildOutputPath(target);
			var buildPath  = GetPlayerBuildPath(outputPath, outputKind);
			EnsureOutputContainer(outputPath, outputKind);

			// 执行构建：构建窗口的 Development/AllowDebugging 设置需显式转成 BuildOptions（API 构建不会自动沿用）
			var buildOptions = BuildOptions.None;
			if (EditorUserBuildSettings.development)
			{
				buildOptions |= BuildOptions.Development;
				if (EditorUserBuildSettings.allowDebugging) buildOptions |= BuildOptions.AllowDebugging;
			}

			var buildReport = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, buildPath, target, buildOptions);
			if (buildReport.summary.result != BuildResult.Succeeded)
			{
				Debug.LogError($"[BuildProductHelper] 构建失败：{target} → {buildPath}（result={buildReport.summary.result}, errors={buildReport.summary.totalErrors}）");
				return;
			}

			// 删除 BackUpThisFolder_ButDontShipItWithYourGame 备份文件夹。
			// 该文件夹是 IL2CPP 中间生成结果（C# 翻译的 cpp 及编译出的 dll），存在只为下次打包提速
			RemoveIl2CppBackupFolder(outputPath);

			// 复制 Steam AppId.txt 配置到构建目录（仅 Standalone 桌面平台）
			if (target == BuildTarget.StandaloneWindows64 || target == BuildTarget.StandaloneWindows || target == BuildTarget.StandaloneOSX)
			{
				CopySteamWorksConfig(new DirectoryInfo(outputPath));
			}

			Debug.Log($"[BuildProductHelper] 构建成功:{buildPath}");

			// 构建完成后自动打开产物所在目录
			EditorUtility.RevealInFinder(File.Exists(buildPath) || Directory.Exists(buildPath) ? buildPath : outputPath);
		}

		/// <summary>
		/// 平台守卫：当前 activeBuildTarget 必须与目标一致（避免用错误的平台参数构建）
		/// </summary>
		/// <param name="target">目标平台</param>
		/// <returns>是否通过</returns>
		private static bool EnsureActiveBuildTarget(BuildTarget target)
		{
			if (EditorUserBuildSettings.activeBuildTarget == target) return true;
			Debug.LogError($"[BuildProductHelper] 当前构建目标平台是 {EditorUserBuildSettings.activeBuildTarget}, 请先切换到 {target} 平台!");
			return false;
		}

		/// <summary>
		/// Android 构建的输入处理预检：Both(2) 会触发 Unity 模态警告框阻塞打包，提前报错中止。
		/// 正常情况下 ProjectSettingEditor 已在编辑器启动时强制为 Input Manager (Old)(0)。
		/// </summary>
		/// <returns>是否通过</returns>
		private static bool EnsureLegacyInputHandlerForBuild()
		{
			var projectSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
			if (projectSettings == null || projectSettings.Length == 0) return true;

			var property = new SerializedObject(projectSettings[0]).FindProperty("activeInputHandler");
			if (property == null || property.intValue != 2) return true;

			Debug.LogError("[BuildProductHelper] Active Input Handling 为 Both，Android 构建会弹模态警告框阻塞打包。请改为 Input Manager (Old)（编辑器重启时 ProjectSettingEditor 会自动修正）。");
			return false;
		}

		/// <summary>
		/// Android 签名守卫：构建前自动填入签名四项（密码经 PlayerSettings API 设置只驻留编辑器会话，不落盘），再校验齐全。
		/// 密钥文件与密码来源 Tools/Keystore/（测试签名，随仓库分发；正式发布前须换钥）。
		/// </summary>
		/// <returns>是否通过</returns>
		private static bool EnsureAndroidSigning()
		{
			if (string.IsNullOrEmpty(PlayerSettings.Android.keystoreName)) PlayerSettings.Android.keystoreName = ANDROID_KEYSTORE_PATH;
			if (string.IsNullOrEmpty(PlayerSettings.Android.keyaliasName)) PlayerSettings.Android.keyaliasName = ANDROID_KEY_ALIAS;
			if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass)) PlayerSettings.Android.keystorePass = ANDROID_KEYSTORE_PASS;
			if (string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass)) PlayerSettings.Android.keyaliasPass = ANDROID_KEY_ALIAS_PASS;

			var hasSigning = !string.IsNullOrEmpty(PlayerSettings.Android.keystoreName)
			                 && !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasName)
			                 && !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass)
			                 && !string.IsNullOrEmpty(PlayerSettings.Android.keystorePass);
			if (hasSigning) return true;
			Debug.LogError("[BuildProductHelper] 签名密钥不完整,取消打包Android产物");
			return false;
		}

		/// <summary>
		/// 获取 Player 构建目标路径（BuildOutputPath 按产物形态补全文件名/扩展名）
		/// </summary>
		/// <param name="outputPath">构建输出目录</param>
		/// <param name="outputKind">产物形态</param>
		/// <returns>传给 BuildPlayer 的路径</returns>
		private static string GetPlayerBuildPath(string outputPath, EPlayerOutput outputKind)
		{
			switch (outputKind)
			{
				case EPlayerOutput.Exe:       return Path.Combine(outputPath, $"{PlayerSettings.productName}.exe");
				case EPlayerOutput.App:       return Path.Combine(outputPath, $"{PlayerSettings.productName}.app");
				case EPlayerOutput.Apk:       return $"{outputPath}.apk";
				case EPlayerOutput.Aab:       return $"{outputPath}.aab";
				case EPlayerOutput.Directory: return outputPath;
				default:                      return outputPath;
			}
		}

		/// <summary>
		/// 按产物形态创建输出容器：APK/AAB 的产物是旁挂文件（{目录}.apk），只建父目录；
		/// exe/app/目录类产物建自身目录。避免产生永远为空的构建目录。
		/// </summary>
		/// <param name="outputPath">构建输出目录</param>
		/// <param name="outputKind">产物形态</param>
		private static void EnsureOutputContainer(string outputPath, EPlayerOutput outputKind)
		{
			var directory = outputKind == EPlayerOutput.Apk || outputKind == EPlayerOutput.Aab
				? Path.GetDirectoryName(outputPath)
				: outputPath;
			if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);
		}

		/// <summary>
		/// 删除 IL2CPP 后备目录（目录名含 BackUpThisFolder_ButDontShipItWithYourGame）
		/// </summary>
		/// <param name="outputPath">构建输出目录</param>
		private static void RemoveIl2CppBackupFolder(string outputPath)
		{
			var buildDirectory = new DirectoryInfo(outputPath);
			if (!buildDirectory.Exists) return;
			foreach (var directoryInfo in buildDirectory.GetDirectories())
			{
				if (directoryInfo.Name.Contains("BackUpThisFolder_ButDontShipItWithYourGame"))
				{
					directoryInfo.Delete(true);
					break;
				}
			}
		}

		/// <summary>
		/// 获取工程路径
		/// </summary>
		/// <returns>工程根目录（含结尾分隔符）</returns>
		private static string GetProjectPath() => Application.dataPath.Replace("Assets", string.Empty);

		/// <summary>
		/// 更新构建时间
		/// </summary>
		private static void UpdateBuildTime() => s_buildTime = DateTime.Now.ToString("yyyy-MM-dd-HH-mm-ss");

		/// <summary>
		/// 计算发布导出路径：Builds/目标平台/应用标识Identifier/应用版本Version/平台特定命名（只计算，不创建目录；
		/// 容器由 EnsureOutputContainer 按产物形态创建）
		/// </summary>
		/// <param name="target">目标平台</param>
		/// <returns>构建输出目录</returns>
		private static string BuildOutputPath(BuildTarget target)
		{
			// 平台特定命名：Android/iOS 带各自 versionCode，桌面带应用版本
			string pathName;
			switch (target)
			{
				case BuildTarget.Android:
					pathName = $"{s_buildTime}_v_{PlayerSettings.bundleVersion}_code_{PlayerSettings.Android.bundleVersionCode}";
					break;
				case BuildTarget.iOS:
					pathName = $"{s_buildTime}_v_{PlayerSettings.bundleVersion}_code_{PlayerSettings.iOS.buildNumber}";
					break;
				case BuildTarget.StandaloneWindows:
				case BuildTarget.StandaloneWindows64:
				case BuildTarget.StandaloneOSX:
					pathName = $"{s_buildTime}_v_{PlayerSettings.bundleVersion}";
					break;
				case BuildTarget.WebGL:
					pathName = $"{s_buildTime}_v_{PlayerSettings.bundleVersion}";
					break;
				default:
					pathName = $"{s_buildTime}_v_{PlayerSettings.bundleVersion}";
					break;
			}

			return Path.Combine(BuildRootPath, target.ToString(), Application.identifier, Application.version, pathName);
		}

		/// <summary>
		/// 复制 SteamWorks 配置（steam_appid.txt）到构建目录
		/// </summary>
		/// <param name="buildDirectory">目标目录</param>
		private static void CopySteamWorksConfig(DirectoryInfo buildDirectory)
		{
#if STEAMWORKS_NET
			var projectDirectoryInfo = new DirectoryInfo(Application.dataPath);
			var steamAppidPath = Path.Combine(projectDirectoryInfo.Parent.FullName, "steam_appid.txt");
			if (File.Exists(steamAppidPath))
			{
				File.Copy(steamAppidPath, Path.Combine(buildDirectory.FullName, "steam_appid.txt"), true);
			}
#endif
		}

		// ---------------- 资源包构建 ----------------

		/// <summary>
		/// 重建 YooAsset 资源包（DefaultPackage，ScriptableBuildPipeline）。
		/// 参数复用 Bundle Builder 窗口的持久化设置（BundleBuilderSetting）；版本号自动取时间戳。
		/// </summary>
		/// <returns>构建是否成功</returns>
		public static bool BuildResourceBundle()
		{
			return BuildResourceBundleInternal(DateTime.Now.ToString("yyyy-MM-dd-HHmm"));
		}

		/// <summary>
		/// 资源包构建实现
		/// </summary>
		/// <param name="packageVersion">资源包版本号</param>
		/// <returns>构建是否成功</returns>
		private static bool BuildResourceBundleInternal(string packageVersion)
		{
			var packageName  = "DefaultPackage";
			var pipelineName = YooAsset.Editor.BundleBuilderSetting.GetPackageBuildPipeline(packageName);
			var buildTarget  = EditorUserBuildSettings.activeBuildTarget;

			var buildParameters = new YooAsset.Editor.ScriptableBuildParameters
			{
				BuildOutputRoot      = YooAsset.Editor.BundleBuilderHelper.GetDefaultBuildOutputRoot(),
				BundledFileRoot      = YooAsset.Editor.BundleBuilderHelper.GetStreamingAssetsRoot(),
				BuildPipeline        = pipelineName,
				BuildBundleType      = (int)YooAsset.EBundleType.AssetBundle,
				BuildTarget          = buildTarget,
				PackageName          = packageName,
				PackageVersion       = packageVersion,
				EnableSharePackRule  = true,
				VerifyBuildingResult = true,
				FileNameStyle        = YooAsset.Editor.BundleBuilderSetting.GetPackageFileNameStyle(packageName, pipelineName),
				BundledCopyOption    = YooAsset.Editor.BundleBuilderSetting.GetPackageBundledCopyOption(packageName, pipelineName),
				BundledCopyParams    = YooAsset.Editor.BundleBuilderSetting.GetPackageBundledCopyParams(packageName, pipelineName),
				CompressOption       = YooAsset.Editor.BundleBuilderSetting.GetPackageCompressOption(packageName, pipelineName),
				ClearBuildCacheFiles = YooAsset.Editor.BundleBuilderSetting.GetPackageClearBuildCache(packageName, pipelineName),
				UseAssetDependencyDB = YooAsset.Editor.BundleBuilderSetting.GetPackageUseAssetDependencyDB(packageName, pipelineName),
			};

			var pipeline    = new YooAsset.Editor.ScriptableBuildPipeline();
			var buildResult = pipeline.Run(buildParameters, true);
			if (!buildResult.Success)
			{
				Debug.LogError($"[BuildProductHelper] 资源包构建失败：{packageName} {packageVersion}（{buildResult.ErrorInfo}）");
				return false;
			}

			Debug.Log($"[BuildProductHelper] 资源包构建成功：{packageName} {packageVersion} → {buildResult.OutputPackageDirectory}");
			AssetDatabase.Refresh();
			return true;
		}

		/// <summary>
		/// 手动重建资源包菜单（版本号自动取时间戳）
		/// </summary>
		[MenuItem("FuFramework/Build/Resource Bundle(重建YooAsset资源包)", false, FuMenuPriority.BUILD_PRODUCT_RESOURCE_BUNDLE)]
		public static void BuildResourceBundleMenu()
		{
			BuildResourceBundle();
		}

		// ---------------- 发布后版本号自增 ----------------

		/// <summary>
		/// 发布后版本号自动更新（Android versionCode / iOS buildNumber）
		/// </summary>
		/// <param name="target">构建目标平台</param>
		/// <param name="path">产物路径</param>
		[PostProcessBuild(999)]
		public static void OnPostProcessBuild(BuildTarget target, string path)
		{
			if (target == BuildTarget.Android)
			{
				PlayerSettings.Android.bundleVersionCode += 1;
			}

			if (target == BuildTarget.iOS && int.TryParse(PlayerSettings.iOS.buildNumber, out var buildNumber))
			{
				PlayerSettings.iOS.buildNumber = (buildNumber + 1).ToString();
			}
		}
	}
}

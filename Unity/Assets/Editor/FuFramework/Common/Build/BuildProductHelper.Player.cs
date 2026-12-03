using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;
using Debug = UnityEngine.Debug;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产品帮助类——Player 产物部分：统一构建核心、平台/输入/签名守卫、路径与产物容器处理、
	/// IL2CPP 备份目录清理、Steam 配置复制、发布后版本号自增。
	/// </summary>
	public static partial class BuildProductHelper
	{
		/// <summary>
		/// 统一构建核心：平台守卫 → 签名守卫 → 构建设置 → BuildPlayer → 清理后备目录 → 复制Steam配置 → 打开产物。
		/// 所有平台入口共用；构建失败不产生"构建成功"日志，也不打开产物目录。
		/// 热更程序集由 HybridCLR 的 FilterHotFixAssemblies 构建钩子自动排除出 Player，无需改 asmdef。
		/// </summary>
		/// <param name="target">目标平台</param>
		/// <param name="outputKind">产物形态</param>
		/// <param name="mode">构建模式（用于输出路径中的模式段）</param>
		private static void BuildPlayer(BuildTarget target, EPlayerOutput outputKind, EBuildMode mode)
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

			var outputPath = BuildOutputPath(target, mode);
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
		/// 获取 Player 构建目标路径（按产物形态补全文件名/扩展名）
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

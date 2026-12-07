using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产品帮助类——Player 产物部分：统一构建核心、平台/输入/签名守卫、路径与产物容器处理、
	/// IL2CPP 备份目录清理、Android 中间 APK 清理、Steam 配置复制、发布后版本号自增。
	/// </summary>
	public static partial class BuildProductHelper
	{
		/// <summary>
		/// Android Gradle 工程中间产物目录（相对 Unity 工程根）：构建前清理其 build/outputs/apk，
		/// 避免增量构建复用旧 APK；实际目录形如 Library/Bee/Android/Prj/IL2CPP/Gradle/。
		/// </summary>
		private const string ANDROID_GRADLE_PRJ_ROOT = "Library/Bee/Android/Prj";

		/// <summary>
		/// 菜单路径的 Player 构建入口：按模式生成输出目录，再交给统一构建核心。
		/// </summary>
		/// <param name="target">目标平台</param>
		/// <param name="outputKind">产物形态</param>
		/// <param name="mode">构建模式（用于输出路径中的模式段）</param>
		private static void BuildPlayer(BuildTarget target, EPlayerOutput outputKind, EBuildMode mode)
		{
			UpdateBuildTime();
			var outputPath = BuildOutputPath(target, mode);
			var buildPath  = GetPlayerBuildPath(outputPath, outputKind);

			// 菜单路径没有构建订单：按模式选择环境（Debug→test，Release→production）烘焙启动配置，
			// 与订单路径保持一致；否则真机会缺少 EnvironmentConfig（CDN/分类）。
			var catalog       = BuildCatalog.EnsureCatalog();
			var environmentId = mode == EBuildMode.Debug ? "test" : "production";
			var environment   = catalog.FindEnvironment(environmentId);
			if (environment == null)
			{
				FuLogger.LogError($"菜单构建的环境不存在：{environmentId}");
				return;
			}

			if (!BuildEnvironmentConfigWriter.TryWrite(environment, out var environmentError))
			{
				FuLogger.LogError($"菜单构建启动环境配置失败：{environmentError}");
				return;
			}

			try
			{
				BuildPlayerAtPath(target, outputKind, buildPath, out _);
			}
			finally
			{
				BuildEnvironmentConfigWriter.Delete();
			}
		}

		/// <summary>
		/// 构建订单路径的 Player 构建入口：使用调用方给定的产物路径。
		/// </summary>
		/// <param name="target">目标平台</param>
		/// <param name="outputKindName">产物形态名称（Apk / Aab / Exe / Directory）。</param>
		/// <param name="buildPath">产物路径。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否成功。</returns>
		internal static bool BuildPlayerForRequest(BuildTarget target, string outputKindName, string buildPath, out string error)
		{
			error = null;
			if (!Enum.TryParse(outputKindName, true, out EPlayerOutput outputKind))
			{
				error = $"未知的产物形态：{outputKindName}";
				return false;
			}

			try
			{
				return BuildPlayerAtPath(target, outputKind, buildPath, out error);
			}
			catch (Exception e)
			{
				error = $"构建 Player 异常：{e.Message}";
				FuLogger.LogError(error);
				return false;
			}
		}

		/// <summary>
		/// 统一构建核心：平台守卫 → 签名守卫 → 构建设置 → BuildPlayer → 清理后备目录 → 复制Steam配置。
		/// 构建失败不产生"构建成功"日志，也不打开产物目录。
		/// 热更程序集由 HybridCLR 的 FilterHotFixAssemblies 构建钩子自动排除出 Player，无需改 asmdef。
		/// </summary>
		/// <param name="target">目标平台</param>
		/// <param name="outputKind">产物形态</param>
		/// <param name="buildPath">传给 BuildPlayer 的产物路径。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否成功。</returns>
		private static bool BuildPlayerAtPath(BuildTarget target, EPlayerOutput outputKind, string buildPath, out string error)
		{
			error = null;
			if (!EnsureActiveBuildTarget(target))
			{
				error = $"当前构建目标平台不是 {target}";
				return false;
			}

			if (target == BuildTarget.Android)
			{
				if (!EnsureLegacyInputHandlerForBuild())
				{
					error = "Active Input Handling 为 Both，Android 构建会弹模态警告框";
					return false;
				}

				if (!EnsureAndroidSigning())
				{
					error = "Android 签名不完整";
					return false;
				}
			}

			// 构建设置：Splash 由 ProjectSettingEditor 启动时统一重置，此处不再重复设置
			if (target == BuildTarget.Android)
			{
				EditorUserBuildSettings.buildAppBundle               = outputKind == EPlayerOutput.Aab;
				EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
				if (outputKind == EPlayerOutput.Aab) EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;
			}

			AssetDatabase.SaveAssets();

			var outputPath = ResolveOutputPath(buildPath, outputKind);
			EnsureOutputContainer(outputPath, outputKind);

			// 执行构建：构建窗口的 Development/AllowDebugging 设置需显式转成 BuildOptions（API 构建不会自动沿用）
			var buildOptions = BuildOptions.None;
			if (EditorUserBuildSettings.development)
			{
				buildOptions |= BuildOptions.Development;
				if (EditorUserBuildSettings.allowDebugging) buildOptions |= BuildOptions.AllowDebugging;
			}

			// Android 增量构建会复用旧的中间 APK：资源集合变化时旧产物留下大量未引用死区，构建前清理强制重构建。
			if (target == BuildTarget.Android) CleanAndroidPackagingOutputs();

			var buildReport = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, buildPath, target, buildOptions);
			if (buildReport.summary.result != BuildResult.Succeeded)
			{
				error = $"构建失败：{target} → {buildPath}（result={buildReport.summary.result}, errors={buildReport.summary.totalErrors}）";
				FuLogger.LogError(error);
				return false;
			}

			// 删除 BackUpThisFolder_ButDontShipItWithYourGame 备份文件夹。
			// 该文件夹是 IL2CPP 中间生成结果（C# 翻译的 cpp 及编译出的 dll），存在只为下次构建提速
			RemoveIl2CppBackupFolder(outputPath);

			// 复制 Steam AppId.txt 配置到构建目录（仅 Standalone 桌面平台）
			if (target == BuildTarget.StandaloneWindows64 || target == BuildTarget.StandaloneWindows || target == BuildTarget.StandaloneOSX)
			{
				CopySteamWorksConfig(new DirectoryInfo(outputPath));
			}

			FuLogger.LogInfo($"构建成功:{buildPath}");

			// 构建完成后自动打开产物所在目录（批处理模式不打开）
			if (!Application.isBatchMode)
				EditorUtility.RevealInFinder(File.Exists(buildPath) || Directory.Exists(buildPath) ? buildPath : outputPath);
			return true;
		}

		/// <summary>
		/// 删除 Android Gradle 构建的中间 APK，避免增量构建在资源集合变化时复用旧产物、
		/// 留下大量未被引用的死区（表现为 APK 体积异常膨胀）。
		/// </summary>
		private static void CleanAndroidPackagingOutputs()
		{
			var gradlePrjRoot = Path.Combine(BuildStateStore.ProjectRoot, ANDROID_GRADLE_PRJ_ROOT);
			if (!Directory.Exists(gradlePrjRoot)) return;

			// 中间产物：Library/Bee/Android/Prj/<后端>/Gradle/<模块>/build/outputs/apk/**
			var outputs = Directory.GetDirectories(gradlePrjRoot, "outputs", SearchOption.AllDirectories);
			for (var i = 0; i < outputs.Length; i++)
			{
				if (!string.Equals(Path.GetFileName(Path.GetDirectoryName(outputs[i])), "build", StringComparison.OrdinalIgnoreCase)) continue;
				var apkDir = Path.Combine(outputs[i], "apk");
				if (Directory.Exists(apkDir))
				{
					try { Directory.Delete(apkDir, true); }
					catch (Exception e) { FuLogger.LogWarning($"清理中间 APK 失败：{apkDir}（{e.Message}）"); }
				}
			}
		}

		/// <summary>
		/// 从产物路径反推用于清理/复制配置的输出目录。
		/// </summary>
		/// <param name="buildPath">产物路径。</param>
		/// <param name="outputKind">产物形态。</param>
		/// <returns>输出目录。</returns>
		private static string ResolveOutputPath(string buildPath, EPlayerOutput outputKind)
		{
			switch (outputKind)
			{
				case EPlayerOutput.Apk:
				case EPlayerOutput.Aab:
					return Path.ChangeExtension(buildPath, null) ?? buildPath;
				case EPlayerOutput.Exe:
				case EPlayerOutput.App:
					return Path.GetDirectoryName(buildPath) ?? buildPath;
				case EPlayerOutput.Directory:
				default:
					return buildPath;
			}
		}

		/// <summary>
		/// 平台守卫：当前 activeBuildTarget 必须与目标一致（避免用错误的平台参数构建）
		/// </summary>
		/// <param name="target">目标平台</param>
		/// <returns>是否通过</returns>
		private static bool EnsureActiveBuildTarget(BuildTarget target)
		{
			if (EditorUserBuildSettings.activeBuildTarget == target) return true;
			FuLogger.LogError($"当前构建目标平台是 {EditorUserBuildSettings.activeBuildTarget}, 请先切换到 {target} 平台!");
			return false;
		}

		/// <summary>
		/// Android 构建的输入处理预检：Both(2) 会触发 Unity 模态警告框阻塞构建，提前报错中止。
		/// 正常情况下 ProjectSettingEditor 已在编辑器启动时强制为 Input Manager (Old)(0)。
		/// </summary>
		/// <returns>是否通过</returns>
		private static bool EnsureLegacyInputHandlerForBuild()
		{
			var projectSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
			if (projectSettings == null || projectSettings.Length == 0) return true;

			var property = new SerializedObject(projectSettings[0]).FindProperty("activeInputHandler");
			if (property == null || property.intValue != 2) return true;

			FuLogger.LogError("Active Input Handling 为 Both，Android 构建会弹模态警告框阻塞构建。请改为 Input Manager (Old)（编辑器重启时 ProjectSettingEditor 会自动修正）。");
			return false;
		}

		/// <summary>
		/// Android 签名校验：签名四项由渠道身份在 player 前应用；此处只检查是否齐全。
		/// </summary>
		/// <returns>是否通过。</returns>
		private static bool EnsureAndroidSigning()
		{
			var hasSigning = !string.IsNullOrEmpty(PlayerSettings.Android.keystoreName)
			                 && !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasName)
			                 && !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass)
			                 && !string.IsNullOrEmpty(PlayerSettings.Android.keystorePass);
			if (hasSigning) return true;
			FuLogger.LogError("Android 签名不完整：请确认渠道签名档案存在、default 身份已应用、密码环境变量已设置。");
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

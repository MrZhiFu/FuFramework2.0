using System;
using UnityEditor;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建请求命令行入口：读取 -buildRequest 指定的 JSON，交给 BuildRunner。
	/// 支持编辑器在线与 batchmode：需要域重载时由 Pending 机制在重载后续跑并写入退出码
	/// （batchmode 不能带 -quit，否则方法返回即被 Unity 杀掉，续跑不会发生）。
	/// </summary>
	public static class BuildEntry
	{
		/// <summary>
		/// 构建请求文件参数。
		/// </summary>
		private const string REQUEST_ARG = "-buildRequest";

		/// <summary>
		/// 构建编号参数（续跑）。
		/// </summary>
		private const string BUILD_ID_ARG = "-buildId";

		/// <summary>
		/// Unity 批处理退出开关；带它会让 Unity 在 executeMethod 返回后直接退出，域重载续跑无法发生。
		/// </summary>
		private const string QUIT_ARG = "-quit";

		/// <summary>
		/// 发布版本参数（回滚到指定资源版本）。
		/// </summary>
		private const string PUBLISH_VERSION_ARG = "-publishVersion";

		/// <summary>
		/// 平台参数。
		/// </summary>
		private const string PLATFORM_ARG = "-platform";

		/// <summary>
		/// 环境参数。
		/// </summary>
		private const string ENVIRONMENT_ARG = "-environment";

		/// <summary>
		/// 发布状态参数（release / gray / disabled，默认 release）。
		/// </summary>
		private const string PUBLISH_STATUS_ARG = "-publishStatus";

		/// <summary>
		/// 灰度比例参数（0-100）。
		/// </summary>
		private const string GRAY_RATIO_ARG = "-grayRatio";

		/// <summary>
		/// 灰度盐值参数。
		/// </summary>
		private const string GRAY_SALT_ARG = "-graySalt";

		/// <summary>
		/// 灰度白名单参数（分号/逗号分隔）。
		/// </summary>
		private const string GRAY_WHITELIST_ARG = "-grayWhitelist";

		/// <summary>
		/// 命令行入口：-executeMethod FuFramework.Core.Editor.BuildEntry.BuildFromCommandLine -buildRequest path。
		/// </summary>
		public static void BuildFromCommandLine()
		{
			var requestPath = GetArgument(REQUEST_ARG);
			if (string.IsNullOrEmpty(requestPath))
			{
				FuLogger.LogError($"缺少 {REQUEST_ARG} 参数（构建请求 JSON 路径）。");
				ExitIfBatchmode(EBuildRunResult.Failed);
				return;
			}

			var result = BuildFromRequestFile(requestPath);

			// batchmode：需要域重载时不能退出——重编译会中断本次调用，
			// 续跑由 Pending 机制在重载后完成并写退出码。带 -quit 会被 Unity 直接杀掉进程，
			// 续跑不会发生，因此明确失败并提示去掉 -quit。
			if (Application.isBatchMode && result == EBuildRunResult.ReloadScheduled)
			{
				if (HasArgument(QUIT_ARG))
				{
					FuLogger.LogError("batchmode 构建需要域重载，不能带 -quit：Unity 会在方法返回后直接退出，Pending 续跑不会发生。请去掉 -quit 重试。");
					EditorApplication.Exit(2);
					return;
				}

				FuLogger.LogInfo("构建已应用模式设置，等待域重载后续跑（完成后自动退出）。");
				return;
			}

			ExitIfBatchmode(result);
		}

		/// <summary>
		/// 命令行入口：按 buildId 续跑。
		/// </summary>
		public static void ResumeFromCommandLine()
		{
			var buildId = GetArgument(BUILD_ID_ARG);
			if (string.IsNullOrEmpty(buildId))
			{
				FuLogger.LogError($"缺少 {BUILD_ID_ARG} 参数。");
				ExitIfBatchmode(EBuildRunResult.Failed);
				return;
			}

			var result = BuildRunner.Resume(buildId);
			ExitIfBatchmode(result);
		}

		/// <summary>
		/// 命令行入口：发布指定资源版本（回滚）。
		/// 用法：-executeMethod FuFramework.Core.Editor.BuildEntry.PublishFromCommandLine -publishVersion 版本 -platform 平台 -environment 环境。
		/// </summary>
		public static void PublishFromCommandLine()
		{
			var version       = GetArgument(PUBLISH_VERSION_ARG);
			var platformId    = GetArgument(PLATFORM_ARG);
			var environmentId = GetArgument(ENVIRONMENT_ARG);
			if (string.IsNullOrEmpty(version) || string.IsNullOrEmpty(platformId) || string.IsNullOrEmpty(environmentId))
			{
				FuLogger.LogError($"发布命令缺少参数：需要 {PUBLISH_VERSION_ARG} <版本> {PLATFORM_ARG} <平台> {ENVIRONMENT_ARG} <环境>。");
				ExitIfBatchmode(EBuildRunResult.Failed);
				return;
			}

			var catalog  = BuildBaseConfig.EnsureBaseConfig();
			var platform = catalog.FindPlatform(platformId);
			if (platform == null)
			{
				FuLogger.LogError($"构建数据中不存在平台：{platformId}");
				ExitIfBatchmode(EBuildRunResult.Failed);
				return;
			}

			var environment = catalog.FindEnvironment(environmentId);
			if (environment == null)
			{
				FuLogger.LogError($"构建数据中不存在环境：{environmentId}");
				ExitIfBatchmode(EBuildRunResult.Failed);
				return;
			}

			var publishStatus = GetArgument(PUBLISH_STATUS_ARG);
			if (string.IsNullOrEmpty(publishStatus)) publishStatus = BuildUploader.PUBLISH_STATUS_RELEASE;
			if (!BuildUploader.IsValidPublishStatus(publishStatus))
			{
				FuLogger.LogError($"发布状态 {publishStatus} 无效（支持 release / gray / disabled）。");
				ExitIfBatchmode(EBuildRunResult.Failed);
				return;
			}

			var grayRatioText = GetArgument(GRAY_RATIO_ARG);
			var grayRatio     = 0;
			if (!string.IsNullOrEmpty(grayRatioText) && !int.TryParse(grayRatioText, out grayRatio))
			{
				FuLogger.LogError($"灰度比例不是整数：{grayRatioText}");
				ExitIfBatchmode(EBuildRunResult.Failed);
				return;
			}

			var graySalt      = GetArgument(GRAY_SALT_ARG) ?? string.Empty;
			var grayWhitelist = GetArgument(GRAY_WHITELIST_ARG) ?? string.Empty;
			var error = BuildUploader.PublishVersionById(environment, platform.PlatformId, version,
				PlayerSettings.bundleVersion, publishStatus, grayRatio, graySalt, grayWhitelist);
			if (!string.IsNullOrEmpty(error))
			{
				FuLogger.LogError($"发布版本 {version} 失败：{error}");
				ExitIfBatchmode(EBuildRunResult.Failed);
				return;
			}

			FuLogger.LogInfo($"发布版本 {version} 完成（平台 {platform.PlatformId}，环境 {environment.EnvironmentId}，状态 {publishStatus}，灰度比例 {grayRatio}）。");
			ExitIfBatchmode(EBuildRunResult.Succeeded);
		}

		/// <summary>
		/// 从 JSON 文件执行构建（编辑器在线时可经 eval/脚本直接调用）。
		/// </summary>
		/// <param name="path">构建请求 JSON 路径。</param>
		/// <returns>执行结果。</returns>
		public static EBuildRunResult BuildFromRequestFile(string path)
		{
			try
			{
				var request = BuildRequest.Load(path);
				return BuildRunner.Run(request);
			}
			catch (Exception e)
			{
				FuLogger.LogError($"读取/执行构建请求失败：{e.Message}");
				return EBuildRunResult.Failed;
			}
		}

		/// <summary>
		/// 批处理模式下按结果设置进程退出码；编辑器在线时不退出。
		/// </summary>
		/// <param name="result">构建结果。</param>
		private static void ExitIfBatchmode(EBuildRunResult result)
		{
			if (!Application.isBatchMode) return;
			EditorApplication.Exit(result == EBuildRunResult.Succeeded ? 0 : 1);
		}

		/// <summary>
		/// 读取命令行参数值。
		/// </summary>
		/// <param name="name">参数名。</param>
		/// <returns>参数值；不存在时返回 null。</returns>
		private static string GetArgument(string name)
		{
			var args = Environment.GetCommandLineArgs();
			for (var i = 0; i < args.Length - 1; i++)
			{
				if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
			}

			return null;
		}

		/// <summary>
		/// 判断命令行是否包含指定开关（大小写不敏感）。
		/// </summary>
		/// <param name="name">开关名（如 -quit）。</param>
		/// <returns>是否存在。</returns>
		private static bool HasArgument(string name)
		{
			var args = Environment.GetCommandLineArgs();
			for (var i = 0; i < args.Length; i++)
			{
				if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return true;
			}

			return false;
		}
	}
}

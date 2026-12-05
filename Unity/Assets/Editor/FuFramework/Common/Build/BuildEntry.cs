using System;
using UnityEditor;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建订单命令行入口：读取 -buildRequest 指定的 JSON，交给 BuildRunner。
	/// 里程碑 1 面向"编辑器在线"使用；batchmode 完整分步续跑留到 CI 里程碑。
	/// </summary>
	public static class BuildEntry
	{
		/// <summary>
		/// 菜单入口：选择 JSON 构建订单并执行。构建期间 Unity 会短暂无响应，属正常现象。
		/// </summary>
		[MenuItem("FuFramework/Build/构建订单（JSON）…", false, FuMenuPriority.BUILD_REQUEST)]
		private static void OpenRequestFile()
		{
			var path = EditorUtility.OpenFilePanel("选择构建订单 JSON", BuildStateStore.ProjectRoot, "json");
			if (string.IsNullOrEmpty(path)) return;
			BuildFromRequestFile(path);
		}

		/// <summary>
		/// 构建订单文件参数。
		/// </summary>
		private const string REQUEST_ARG = "-buildRequest";

		/// <summary>
		/// 构建编号参数（续跑）。
		/// </summary>
		private const string BUILD_ID_ARG = "-buildId";

		/// <summary>
		/// 命令行入口：-executeMethod FuFramework.Core.Editor.BuildEntry.BuildFromCommandLine -buildRequest path。
		/// </summary>
		public static void BuildFromCommandLine()
		{
			var requestPath = GetArgument(REQUEST_ARG);
			if (string.IsNullOrEmpty(requestPath))
			{
				FuLogger.LogError($"缺少 {REQUEST_ARG} 参数（构建订单 JSON 路径）。");
				ExitIfBatchmode(EBuildRunResult.Failed);
				return;
			}

			var result = BuildFromRequestFile(requestPath);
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
		/// 从 JSON 文件执行构建（编辑器在线时可经 eval/脚本直接调用）。
		/// </summary>
		/// <param name="path">构建订单 JSON 路径。</param>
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
				FuLogger.LogError($"读取/执行构建订单失败：{e.Message}");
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
	}
}

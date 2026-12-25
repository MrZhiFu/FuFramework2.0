using System.IO;
using System.Diagnostics;
using System.Text;
using AOT.Framework.Core.Log;
using UnityEngine;
using UnityEditor;
using ExternalProcessRunner = FuFramework.Core.Editor.ExternalProcessRunner;
using FuMenuPriority = FuFramework.Core.Editor.FuMenuPriority;

// ReSharper disable once CheckNamespace
namespace FuFramework.Localization.Editor
{
	/// <summary>
	/// 多语言配置表清理器。
	/// 功能：
	///     1. 预览：执行清理脚本（报告模式），列出所有 代码/配置数据/FGUI 中未引用的多语言 key。
	///     2. 执行：删除 Excel 中未引用 key 行（仅修改 Excel，不导表）。
	/// 动态拼接 key（如 "common_" + x）静态分析不可检测，执行前须先预览人工确认。
	/// 控制台分别保留标准输出和标准错误的末尾内容，完整报告可通过「打开现存问题报告」查看。
	/// </summary>
	public static class L10nKeysCleaner
	{
		/// <summary>
		/// 单次预览或清理脚本的超时时间（毫秒）。
		/// </summary>
		private const int SCRIPT_TIMEOUT_MILLISECONDS = 5 * 60 * 1000;

		/// <summary>
		/// 预览未引用的多语言 key（只输出报告，不修改 Excel）
		/// </summary>
		[MenuItem("FuFramework/多语言检查/生成现存问题报告", false, FuMenuPriority.L10N_GENERATE_ISSUE_REPORT)]
		public static void Preview()
		{
			Run("clean-l10n-keys-preview.bat", true);
		}

		/// <summary>
		/// 清理未引用的多语言 key（删除 Excel 行，不导表）
		/// </summary>
		[MenuItem("FuFramework/多语言检查/清理多语言配置表", false, FuMenuPriority.L10N_CLEAN_TABLE)]
		public static void Apply()
		{
			if (!EditorUtility.DisplayDialog("清理多语言配置表",
											 "将删除所有未被代码/配置数据/FGUI引用的多语言key。\n\n"                       +
											 "注意：动态拼接的 key（如 \"common_\" + x）无法静态检测，请先执行「生成现存问题报告」人工确认清单。\n" +
											 "清理完成后请重新导表。\n\n确定执行？",
											 "执行清理", "取消"))
			{
				return;
			}

			Run("clean-l10n-keys-apply.bat", false);
		}

		/// <summary>
		/// 打开上次生成的健康检查报告文件（多语言配置报告.txt）
		/// </summary>
		[MenuItem("FuFramework/多语言检查/打开现存问题报告", false, FuMenuPriority.L10N_OPEN_ISSUE_REPORT)]
		public static void OpenReport()
		{
			var reportPath = Path.Combine(GetToolsPath(), "多语言配置报告.txt");
			if (!File.Exists(reportPath))
			{
				EditorUtility.DisplayDialog("提示", "尚未生成报告，请先执行「生成现存问题报告」或「清理多语言配置表」。", "确定");
				return;
			}

			EditorUtility.RevealInFinder(reportPath);
		}

		/// <summary>
		/// 执行清理批处理脚本，并把执行结果打印到 Unity 控制台。
		/// </summary>
		/// <param name="scriptName">Tools 目录下的脚本文件名</param>
		/// <param name="isPreview">是否为预览模式，预览模式下脚本会输出报告而不修改 Excel</param>
		private static void Run(string scriptName, bool isPreview)
		{
			var toolsDir   = GetToolsPath();
			var scriptPath = Path.Combine(toolsDir, scriptName);
			if (!File.Exists(scriptPath))
			{
				EditorUtility.DisplayDialog("失败", $"清理脚本不存在：{scriptPath}", "确定");
				return;
			}

			var stopwatch = Stopwatch.StartNew();
			var (success, output) = RunScript(scriptPath, toolsDir);

			AssetDatabase.Refresh();

			FuLogger.LogInfo($"{scriptName} 执行{(success ? "完成" : "失败")}，" +
					  $"耗时 {stopwatch.Elapsed.TotalSeconds:F2}s，输出：\n{output}");

			var operationStr = isPreview ? "预览冗余多语言 key" : "执行清理冗余多语言 key";
			var msgContent   = success ? $"{operationStr}完成，耗时 {stopwatch.Elapsed.TotalSeconds:F2}s，详见控制台日志。" : $"{operationStr}失败，详见控制台日志。";
			EditorUtility.DisplayDialog(success ? "成功" : "失败", msgContent, "确定");
		}

		/// <summary>
		/// 运行批处理脚本并标明哪些输出已被截断。
		/// stdout/stderr 与脚本约定为 UTF-8（脚本侧对管道输出 reconfigure 为 UTF-8，控制台直跑仍为系统编码）。
		/// </summary>
		/// <param name="scriptPath">脚本完整路径</param>
		/// <param name="workDir">工作目录</param>
		/// <returns>(是否成功退出, 合并后的输出)</returns>
		private static (bool success, string output) RunScript(string scriptPath, string workDir)
		{
			var startInfo = new ProcessStartInfo("cmd.exe", "/C \"" + scriptPath + "\"")
			{
				UseShellExecute        = false,
				CreateNoWindow         = true,
				WorkingDirectory       = workDir,
				RedirectStandardOutput = true,
				RedirectStandardError  = true,
				RedirectStandardInput  = true, // 执行器关闭输入，跳过批处理末尾的 pause。
				StandardOutputEncoding = Encoding.UTF8,
				StandardErrorEncoding  = Encoding.UTF8,
			};

			var result  = ExternalProcessRunner.Run(startInfo, SCRIPT_TIMEOUT_MILLISECONDS, ExternalProcessRunner.EOutputMode.Both);
			var builder = new StringBuilder();
			if (result.OutputTruncated) builder.AppendLine("[标准输出已截断，仅保留末尾内容]");
			if (!string.IsNullOrEmpty(result.StandardOutput)) builder.AppendLine(result.StandardOutput);
			if (result.ErrorTruncated) builder.AppendLine("[标准错误已截断，仅保留末尾内容]");
			if (!string.IsNullOrEmpty(result.StandardError)) builder.AppendLine(result.StandardError);

			if (result.Status == ExternalProcessRunner.EStatus.TimedOut)
				builder.AppendLine("脚本执行超时，可能已部分写入，请检查执行结果。");
			if (result.Status != ExternalProcessRunner.EStatus.Completed)
				builder.AppendLine(result.ErrorMessage);

			return (result.Status == ExternalProcessRunner.EStatus.Completed && result.ExitCode == 0, builder.ToString().TrimEnd());
		}

		/// <summary>
		/// 获取清理工具目录路径, 如 D:\_WorkSpace\Unity\FuFramework2.0\Tools\CleanL10nKeys
		/// </summary>
		private static string GetToolsPath()
		{
			// Assets 的上级即项目根目录（如 FuFramework2.0/Unity），再上一级即为 FuFramework2.0
			var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
			var repoRoot    = Path.GetFullPath(Path.Combine(projectRoot,          ".."));

			return Path.Combine(repoRoot, "Tools", "CleanL10nKeys");
		}
	}
}

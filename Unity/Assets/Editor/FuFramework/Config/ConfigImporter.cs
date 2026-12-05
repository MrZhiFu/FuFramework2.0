using System;
using System.IO;
using System.Diagnostics;
using UnityEngine;
using UnityEditor;
using FuFramework.Core.Editor;

// ReSharper disable once CheckNamespace
namespace FuFramework.Config.Editor
{
	/// <summary>
	/// 配置表导入器。
	/// 功能：
	///     1. 在 Unity Editor 中直接执行导表脚本，导出 bin（`.bytes`）格式的配置表。
	/// </summary>
	public static class ConfigImporter
	{
		/// <summary>
		/// 导出配置表（bin 唯一数据变体：.bytes + ByteBuf）
		/// </summary>
		[MenuItem("FuFramework/配置表/导出配置表", false, FuMenuPriority.CONFIG_EXPORT)]
		public static void ExportConfig()
		{
			var configDir = GetConfigPath();
			var stopwatch = Stopwatch.StartNew();

			var scriptName = Application.platform == RuntimePlatform.WindowsEditor
				? "gen-client-bin.bat"
				: "gen-client-bin.sh";
			var scriptPath = Path.Combine(configDir, scriptName);

			// 记录本轮开始时间，供产物校验判断文件是否由本轮导出刷新
			var runStartedUtc = DateTime.UtcNow;

			// 执行批处理命令
			var success = BatchRunner.RunBatch(scriptPath, configDir);

			// 脚本缺少 errorlevel 检查，Luban 失败仍可能返回 0，必须同时核验本轮 C# 产物再判定成功
			var outputFresh = success && HasFreshOutput(GetTableCodeDir(), runStartedUtc);

			if (outputFresh)
			{
				// 刷新并保存Unity资源
				AssetDatabase.Refresh();
				AssetDatabase.SaveAssets();
				EditorUtility.DisplayDialog("成功", $"配置表导入成功, 耗时{stopwatch.Elapsed.TotalSeconds:F2}s", "确定");
			}
			else
			{
				EditorUtility.DisplayDialog("失败", "配置表导入失败（脚本执行失败或产物未刷新），请查看控制台日志", "确定");
			}
		}

		/// <summary>
		/// 校验本轮产物的目录：目录存在，且目录内至少有一个文件的修改时间不早于本轮开始时间。
		/// </summary>
		/// <param name="dir">产物目录</param>
		/// <param name="runStartedUtc">本轮导出开始时间（UTC）</param>
		/// <returns>目录内的文件是否已由本轮导出刷新</returns>
		private static bool HasFreshOutput(string dir, DateTime runStartedUtc)
		{
			if (!Directory.Exists(dir)) return false;

			var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
			foreach (var file in files)
			{
				if (File.GetLastWriteTimeUtc(file) >= runStartedUtc) return true;
			}

			return false;
		}

		/// <summary>
		/// 获取表代码产物目录（cs-bin 生成物）：Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate
		/// </summary>
		/// <returns>表代码产物目录</returns>
		private static string GetTableCodeDir()
		{
			return Path.Combine(Application.dataPath, "Scripts", "Hotfix", "Game", "AutoGen", "Tables", "Generate");
		}

		/// <summary>
		/// 获取与项目根目录同级的 Config 目录路径, 如 D:\_WorkSpace\Unity\FuFramework2.0\Config
		/// </summary>
		private static string GetConfigPath()
		{
			// Assets 的上级即项目根目录（如 FuFramework2.0/Unity），再上一级即为 FuFramework2.0
			var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
			var repoRoot    = Path.GetFullPath(Path.Combine(projectRoot,          ".."));

			return Path.Combine(repoRoot, "Config");
		}
	}
}

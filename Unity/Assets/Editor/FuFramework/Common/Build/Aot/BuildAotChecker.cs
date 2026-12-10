using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AOT.Framework.Core.Log;
using HybridCLR.Editor.Commands;
using UnityEditor;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// AOT 补充元数据检查：判断 HybridCLR 裁剪出的 AOT 补充元数据是否缺失、且是否比当前代码旧。
	/// 这些文件存放在 HybridCLRData/AssembliesPostIl2CppStrip/{平台}/，只在构建 Player 后更新；
	/// 构建热更资源时会把它们复制进资源包，若比当前代码旧，资源包就和主包对不上。
	/// </summary>
	public static class BuildAotChecker
	{
		/// <summary>
		/// AOT 补充元数据目录（相对 Unity 工程根）。
		/// </summary>
		private const string AOT_POOL_ROOT = "HybridCLRData/AssembliesPostIl2CppStrip";

		/// <summary>
		/// 链接配置（相对 Unity 工程根）。
		/// </summary>
		private const string LINK_XML_PATH = "Assets/link.xml";

		/// <summary>
		/// AOT 脚本目录（相对 Unity 工程根）。
		/// </summary>
		private const string AOT_SCRIPT_ROOT = "Assets/Scripts/AOT";

		/// <summary>
		/// HybridCLR 设置文件（相对 Unity 工程根）。
		/// </summary>
		private const string HYBRIDCLR_SETTINGS_PATH = "ProjectSettings/HybridCLRSettings.asset";

		/// <summary>
		/// AOT 补充元数据文件匹配模式。
		/// </summary>
		private const string DLL_PATTERN = "*.dll";

		/// <summary>
		/// C# 脚本匹配模式。
		/// </summary>
		private const string CS_PATTERN = "*.cs";

		/// <summary>
		/// 时间展示格式。
		/// </summary>
		private const string TIME_FORMAT = "yyyy-MM-dd HH:mm:ss";

		/// <summary>
		/// 检查 AOT 补充元数据：目录缺失或为空返回「必须生成」；文件比输入旧返回说明；新鲜返回 null。
		/// </summary>
		/// <param name="target">目标平台。</param>
		/// <returns>成功（新鲜）返回 null，否则返回错误描述。</returns>
		public static string Check(BuildTarget target)
		{
			var poolDir = PoolDirectory(target);
			if (!Directory.Exists(poolDir))
				return $"找不到 AOT 补充元数据目录：{poolDir}";

			var poolFiles = Directory.GetFiles(poolDir, DLL_PATTERN, SearchOption.TopDirectoryOnly);
			if (poolFiles.Length == 0)
				return $"AOT 补充元数据目录是空的：{poolDir}";

			var poolTime = DateTime.MinValue;
			for (var i = 0; i < poolFiles.Length; i++)
			{
				var writeTime = File.GetLastWriteTime(poolFiles[i]);
				if (writeTime > poolTime) poolTime = writeTime;
			}

			var inputFiles = CollectInputFiles();
			var newerNames = new List<string>();
			for (var i = 0; i < inputFiles.Count; i++)
			{
				var writeTime = File.GetLastWriteTime(inputFiles[i]);
				if (writeTime > poolTime) newerNames.Add(Path.GetFileName(inputFiles[i]));
			}

			if (newerNames.Count == 0) return null;

			var builder = new StringBuilder();
			for (var i = 0; i < newerNames.Count; i++)
			{
				if (builder.Length > 0) builder.Append(", ");
				builder.Append(newerNames[i]);
			}

			return $"AOT 补充元数据比当前代码旧（生成于 {poolTime.ToString(TIME_FORMAT)}，之后改过：{builder}）";
		}

		/// <summary>
		/// 重新生成 AOT 补充元数据：确认当前激活平台与目标一致后执行 HybridCLR/Generate/All。
		/// </summary>
		/// <param name="target">目标平台。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		public static string Generate(BuildTarget target)
		{
			if (EditorUserBuildSettings.activeBuildTarget != target)
				return $"重新生成 AOT 补充元数据需要当前激活平台为 {target}，实际为 {EditorUserBuildSettings.activeBuildTarget}。";

			FuLogger.LogInfo($"开始重新生成 AOT 补充元数据（HybridCLR/Generate/All，平台 {target}），需要几分钟，请耐心等待……");
			try
			{
				PrebuildCommand.GenerateAll();
			}
			catch (Exception e)
			{
				return $"重新生成 AOT 补充元数据失败：{e.Message}";
			}

			FuLogger.LogInfo($"AOT 补充元数据已重新生成（平台 {target}）：{PoolDirectory(target)}");
			return null;
		}

		/// <summary>
		/// AOT 补充元数据目录。
		/// </summary>
		/// <param name="target">目标平台。</param>
		/// <returns>目录绝对路径。</returns>
		private static string PoolDirectory(BuildTarget target)
		{
			return Path.Combine(BuildStateStore.ProjectRoot, AOT_POOL_ROOT, target.ToString());
		}

		/// <summary>
		/// 收集 AOT 输入文件：link.xml、AOT 脚本目录下所有 .cs、HybridCLR 设置。
		/// </summary>
		/// <returns>输入文件绝对路径列表（仅存在的文件）。</returns>
		private static List<string> CollectInputFiles()
		{
			var files = new List<string>();

			var linkXml = Path.Combine(BuildStateStore.ProjectRoot, LINK_XML_PATH);
			if (File.Exists(linkXml)) files.Add(linkXml);

			var settings = Path.Combine(BuildStateStore.ProjectRoot, HYBRIDCLR_SETTINGS_PATH);
			if (File.Exists(settings)) files.Add(settings);

			var scriptRoot = Path.Combine(BuildStateStore.ProjectRoot, AOT_SCRIPT_ROOT);
			if (Directory.Exists(scriptRoot))
			{
				var scripts = Directory.GetFiles(scriptRoot, CS_PATTERN, SearchOption.AllDirectories);
				for (var i = 0; i < scripts.Length; i++) files.Add(scripts[i]);
			}

			return files;
		}
	}
}

using System;
using System.Collections.Generic;
using System.IO;
using AOT.Framework.Core.Log;
using Newtonsoft.Json;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建状态读写：每次构建一个 buildId，状态写入 Logs/{buildId}/state.json。
	/// </summary>
	public static class BuildStateStore
	{
		/// <summary>
		/// 状态文件名。
		/// </summary>
		private const string STATE_FILE_NAME = "state.json";

		/// <summary>
		/// 构建日志根目录名（工程根下的 Logs）。
		/// </summary>
		private const string LOGS_DIRECTORY_NAME = "Logs";

		/// <summary>
		/// Unity 工程根目录。
		/// </summary>
		public static string ProjectRoot => Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;

		/// <summary>
		/// 创建一次新构建的状态并落盘。
		/// </summary>
		/// <param name="request">构建请求。</param>
		/// <param name="gitCode">当前 git 提交。</param>
		/// <returns>构建编号。</returns>
		public static string Create(BuildRequest request, string gitCode)
		{
			var buildId = NewBuildId();
			var state = new BuildState
			{
				BuildId   = buildId,
				Request   = request,
				GitCode   = gitCode,
				Status    = "running",
				StartedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
				Steps     = new List<BuildStepState>
				{
					new() { Name = BuildStepNames.Prepare },
					new() { Name = BuildStepNames.ChannelSdk },
					new() { Name = BuildStepNames.Aot },
					new() { Name = BuildStepNames.Hotfix },
					new() { Name = BuildStepNames.Resource },
					new() { Name = BuildStepNames.Player },
					new() { Name = BuildStepNames.Manifest },
					new() { Name = BuildStepNames.Upload },
					new() { Name = BuildStepNames.Publish },
				},
			};
			Save(state);
			return buildId;
		}

		/// <summary>
		/// 读取构建状态。
		/// </summary>
		/// <param name="buildId">构建编号。</param>
		/// <returns>构建状态。</returns>
		public static BuildState Load(string buildId)
		{
			var path = StatePath(buildId);
			if (!File.Exists(path))
				throw new FileNotFoundException($"构建状态不存在：{path}", path);

			return JsonConvert.DeserializeObject<BuildState>(File.ReadAllText(path))
			       ?? throw new InvalidDataException($"构建状态反序列化为空：{path}");
		}

		/// <summary>
		/// 枚举全部构建状态；单个状态文件缺失、读取或解析失败时跳过该条。
		/// </summary>
		/// <returns>构建状态列表；Logs 目录不存在时返回空列表。</returns>
		public static List<BuildState> LoadAll()
		{
			var result   = new List<BuildState>();
			var logsRoot = Path.Combine(ProjectRoot, LOGS_DIRECTORY_NAME);
			if (!Directory.Exists(logsRoot)) return result;

			var directories = Directory.GetDirectories(logsRoot);
			for (var i = 0; i < directories.Length; i++)
			{
				var path = Path.Combine(directories[i], STATE_FILE_NAME);
				if (!File.Exists(path)) continue;

				try
				{
					var state = JsonConvert.DeserializeObject<BuildState>(File.ReadAllText(path));
					if (state != null) result.Add(state);
				}
				catch (Exception e)
				{
					FuLogger.LogWarning($"读取构建状态失败，已跳过：{path}（{e.Message}）");
				}
			}

			return result;
		}

		/// <summary>
		/// 原子写入构建状态。
		/// </summary>
		/// <param name="state">构建状态。</param>
		public static void Save(BuildState state)
		{
			var directory = BuildDirectory(state.BuildId);
			if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);

			var path = Path.Combine(directory, STATE_FILE_NAME);
			var temp = path + ".tmp";
			File.WriteAllText(temp, JsonConvert.SerializeObject(state, Formatting.Indented));

			if (File.Exists(path))
				File.Replace(temp, path, null);
			else
				File.Move(temp, path);
		}

		/// <summary>
		/// 构建目录。
		/// </summary>
		/// <param name="buildId">构建编号。</param>
		/// <returns>目录路径。</returns>
		public static string BuildDirectory(string buildId) => Path.Combine(ProjectRoot, LOGS_DIRECTORY_NAME, buildId);

		/// <summary>
		/// state.json 路径。
		/// </summary>
		/// <param name="buildId">构建编号。</param>
		/// <returns>文件路径。</returns>
		private static string StatePath(string buildId) => Path.Combine(BuildDirectory(buildId), STATE_FILE_NAME);

		/// <summary>
		/// 生成不重复的构建编号。
		/// </summary>
		/// <returns>构建编号。</returns>
		private static string NewBuildId()
		{
			var baseId = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
			var buildId = baseId;
			var suffix = 1;
			while (Directory.Exists(BuildDirectory(buildId)))
			{
				buildId = $"{baseId}-{suffix++}";
			}

			return buildId;
		}
	}
}

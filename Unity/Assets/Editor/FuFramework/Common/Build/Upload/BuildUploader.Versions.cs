using System;
using System.Collections.Generic;
using System.IO;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public static partial class BuildUploader
	{
		/// <summary>
		/// 罗列本地构建目录下含版本指针（线上版本号）的资源版本，按目录最后写入时间倒序。
		/// </summary>
		/// <param name="platform">平台编号。</param>
		/// <returns>版本条目列表；目录不存在时返回空列表。</returns>
		public static List<BuildVersionEntry> ListLocalVersions(string platform)
		{
			var result = new List<BuildVersionEntry>();
			if (string.IsNullOrEmpty(platform)) return result;

			var root = Path.Combine(BuildStateStore.ProjectRoot, BUNDLE_ROOT, platform, PACKAGE_NAME);
			if (!Directory.Exists(root)) return result;

			var directories = Directory.GetDirectories(root);
			for (var i = 0; i < directories.Length; i++)
			{
				var pointer = Path.Combine(directories[i], VERSION_POINTER_FILE);
				if (!File.Exists(pointer)) continue;

				string content;
				try
				{
					content = File.ReadAllText(pointer).Trim();
				}
				catch (Exception e)
				{
					FuLogger.LogWarning($"读取版本指针（线上版本号）失败：{pointer}（{e.Message}）");
					continue;
				}

				var version = string.IsNullOrEmpty(content) ? Path.GetFileName(directories[i]) : content;
				result.Add(new BuildVersionEntry
				{
					Version   = version,
					Directory = directories[i],
					Time      = Directory.GetLastWriteTime(directories[i]),
				});
			}

			result.Sort(CompareVersionEntryDesc);
			return result;
		}

		/// <summary>
		/// 罗列本地已上传的资源版本：只保留存在「upload 步骤 = done」构建状态、且属于当前环境的版本，供回滚面板安全发布。
		/// </summary>
		/// <param name="env">当前构建环境；为空时返回空列表。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号（决定 versions.json 所在目录）。</param>
		/// <returns>已上传的版本条目列表，按目录最后写入时间倒序；没有匹配项时返回空列表。</returns>
		public static List<BuildVersionEntry> ListUploadedVersions(BuildEnvironmentDefinition env, string platform, string appVersion)
		{
			var result = new List<BuildVersionEntry>();
			if (env == null || string.IsNullOrEmpty(env.EnvironmentId)) return result;

			var versions = ListLocalVersions(platform);
			if (versions.Count == 0) return versions;

			// 先在构建状态里收集该平台 + 该环境「上传成功过」的资源版本号，再过滤本地版本目录。
			var uploaded = new HashSet<string>(StringComparer.Ordinal);
			var states   = BuildStateStore.LoadAll();
			for (var i = 0; i < states.Count; i++)
			{
				var state = states[i];
				if (state.Request == null) continue;
				if (!string.Equals(state.Request.Platform, platform, StringComparison.OrdinalIgnoreCase)) continue;
				if (!string.Equals(state.Request.EnvironmentId, env.EnvironmentId, StringComparison.OrdinalIgnoreCase)) continue;

				var uploadStep = state.FindStep(BuildStepNames.Upload);
				if (uploadStep == null || uploadStep.Status != BuildStepStatus.Done) continue;

				if (state.Artifacts == null) continue;
				if (!state.Artifacts.TryGetValue("resourceVersion", out var version)) continue;
				if (!string.IsNullOrEmpty(version)) uploaded.Add(version);
			}

			var disabled = LoadDisabledVersions(env, platform, appVersion);
			for (var i = 0; i < versions.Count; i++)
			{
				if (!uploaded.Contains(versions[i].Version)) continue;
				if (disabled.Contains(versions[i].Version)) continue;
				result.Add(versions[i]);
			}

			return result;
		}

		/// <summary>
		/// 判断版本是否有「上传成功」记录，并且没有被标记为 disabled。
		/// </summary>
		/// <param name="env">当前构建环境。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="version">资源版本号。</param>
		/// <returns>是否允许发布。</returns>
		private static bool IsUploadedVersion(BuildEnvironmentDefinition env, string platform, string appVersion, string version)
		{
			var versions = ListUploadedVersions(env, platform, appVersion);
			for (var i = 0; i < versions.Count; i++)
			{
				if (string.Equals(versions[i].Version, version, StringComparison.Ordinal)) return true;
			}

			return false;
		}

		/// <summary>
		/// 判断版本是否在目标环境被标记为 disabled。
		/// </summary>
		/// <param name="env">当前构建环境。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="version">资源版本号。</param>
		/// <returns>是否已禁用。</returns>
		private static bool IsVersionDisabled(BuildEnvironmentDefinition env, string platform, string appVersion, string version)
		{
			if (env == null || env.BundleUploadMode != EBundleUploadMode.LocalDirectory) return false;
			var target = ResolveTargetDirectory(env, platform, appVersion);
			if (string.IsNullOrEmpty(target)) return false;

			var records = LoadVersionHistory(Path.Combine(target, VERSIONS_FILE));
			for (var i = 0; i < records.Count; i++)
			{
				if (!string.Equals(records[i].Version, version, StringComparison.Ordinal)) continue;
				return string.Equals(records[i].Status, PUBLISH_STATUS_DISABLED, StringComparison.OrdinalIgnoreCase);
			}

			return false;
		}

		/// <summary>
		/// 读取目标环境 versions.json 中标记为 disabled 的版本集合。
		/// </summary>
		/// <param name="env">当前构建环境。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <returns>disabled 版本集合；非本地目录模式返回空集合。</returns>
		private static HashSet<string> LoadDisabledVersions(BuildEnvironmentDefinition env, string platform, string appVersion)
		{
			var result = new HashSet<string>(StringComparer.Ordinal);
			if (env == null || env.BundleUploadMode != EBundleUploadMode.LocalDirectory) return result;

			var target = ResolveTargetDirectory(env, platform, appVersion);
			if (string.IsNullOrEmpty(target)) return result;

			var records = LoadVersionHistory(Path.Combine(target, VERSIONS_FILE));
			for (var i = 0; i < records.Count; i++)
			{
				if (string.Equals(records[i].Status, PUBLISH_STATUS_DISABLED, StringComparison.OrdinalIgnoreCase))
					result.Add(records[i].Version);
			}

			return result;
		}

	}
}

using System;
using System.Diagnostics;
using System.IO;
using AOT.Framework.Core.Log;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 资源包体积条目（按体积倒序取前 N）。
	/// </summary>
	public sealed class BuildManifestBundleSize
	{
		/// <summary>
		/// 资源包文件名。
		/// </summary>
		[JsonProperty("name")]
		public string Name { get; set; } = string.Empty;

		/// <summary>
		/// 文件字节数。
		/// </summary>
		[JsonProperty("size")]
		public long Size { get; set; }
	}

	/// <summary>
	/// 产物出生证明：记录构建编号、git 提交、渠道/环境、资源版本、产物哈希与体积。
	/// </summary>
	public sealed class BuildManifest
	{
		/// <summary>
		/// 构建编号。
		/// </summary>
		[JsonProperty("buildId")]
		public string BuildId { get; set; } = string.Empty;

		/// <summary>
		/// git 提交。
		/// </summary>
		[JsonProperty("gitCode")]
		public string GitCode { get; set; } = string.Empty;

		/// <summary>
		/// Unity 版本。
		/// </summary>
		[JsonProperty("unityVersion")]
		public string UnityVersion { get; set; } = string.Empty;

		/// <summary>
		/// 平台。
		/// </summary>
		[JsonProperty("platform")]
		public string Platform { get; set; } = string.Empty;

		/// <summary>
		/// 构建范围。
		/// </summary>
		[JsonProperty("scope")]
		public string Scope { get; set; } = string.Empty;

		/// <summary>
		/// 变体。
		/// </summary>
		[JsonProperty("variant")]
		public string Variant { get; set; } = string.Empty;

		/// <summary>
		/// 渠道编号。
		/// </summary>
		[JsonProperty("channelId")]
		public int ChannelId { get; set; }

		/// <summary>
		/// 渠道名。
		/// </summary>
		[JsonProperty("channelName")]
		public string ChannelName { get; set; } = string.Empty;

		/// <summary>
		/// 本次构建生效的包名。
		/// </summary>
		[JsonProperty("applicationId")]
		public string ApplicationId { get; set; } = string.Empty;

		/// <summary>
		/// 本次构建生效的应用名。
		/// </summary>
		[JsonProperty("productName")]
		public string ProductName { get; set; } = string.Empty;

		/// <summary>
		/// 渠道图标路径（空表示无图标）。
		/// </summary>
		[JsonProperty("iconPath")]
		public string IconPath { get; set; } = string.Empty;

		/// <summary>
		/// 渠道签名档案编号。
		/// </summary>
		[JsonProperty("signingProfileId")]
		public string SigningProfileId { get; set; } = string.Empty;

		/// <summary>
		/// 渠道显式脚本宏（不含密码）。
		/// </summary>
		[JsonProperty("defines")]
		public string[] Defines { get; set; } = Array.Empty<string>();

		/// <summary>
		/// 本次注入的渠道 SDK 包路径（与哈希同序）。
		/// </summary>
		[JsonProperty("sdkPackages")]
		public string[] SdkPackages { get; set; } = Array.Empty<string>();

		/// <summary>
		/// 渠道 SDK 包 SHA256（与路径同序）。
		/// </summary>
		[JsonProperty("sdkSha256")]
		public string[] SdkSha256 { get; set; } = Array.Empty<string>();

		/// <summary>
		/// 环境编号。
		/// </summary>
		[JsonProperty("environmentId")]
		public string EnvironmentId { get; set; } = string.Empty;

		/// <summary>
		/// 应用版本。
		/// </summary>
		[JsonProperty("appVersion")]
		public string AppVersion { get; set; } = string.Empty;

		/// <summary>
		/// 构建号（Android versionCode / iOS buildNumber）。
		/// </summary>
		[JsonProperty("buildNumber")]
		public string BuildNumber { get; set; } = string.Empty;

		/// <summary>
		/// 资源版本。
		/// </summary>
		[JsonProperty("resourceVersion")]
		public string ResourceVersion { get; set; } = string.Empty;

		/// <summary>
		/// 产物路径。
		/// </summary>
		[JsonProperty("artifactPath")]
		public string ArtifactPath { get; set; } = string.Empty;

		/// <summary>
		/// 产物 SHA256（目录产物为空）。
		/// </summary>
		[JsonProperty("artifactSha256")]
		public string ArtifactSha256 { get; set; } = string.Empty;

		/// <summary>
		/// 产物体积（目录产物为空）。
		/// </summary>
		[JsonProperty("artifactSize")]
		public long ArtifactSize { get; set; }

		/// <summary>
		/// 资源目录路径（本次是否产出 CDN 资源目录；无则空）。
		/// </summary>
		[JsonProperty("resourcePath")]
		public string ResourcePath { get; set; } = string.Empty;

		/// <summary>
		/// 资源目录内文件字节合计（无资源目录为 0）。
		/// </summary>
		[JsonProperty("resourceSize")]
		public long ResourceSize { get; set; }

		/// <summary>
		/// 资源目录内文件个数（无资源目录为 0）。
		/// </summary>
		[JsonProperty("resourceFileCount")]
		public int ResourceFileCount { get; set; }

		/// <summary>
		/// 构建耗时（毫秒，从 prepare 开始到写 manifest）。
		/// </summary>
		[JsonProperty("durationMs")]
		public long DurationMs { get; set; }

		/// <summary>
		/// 体积最大的资源包（最多 20 个）。
		/// </summary>
		[JsonProperty("topBundles")]
		public BuildManifestBundleSize[] TopBundles { get; set; } = Array.Empty<BuildManifestBundleSize>();

		/// <summary>
		/// 构建时间。
		/// </summary>
		[JsonProperty("builtAt")]
		public string BuiltAt { get; set; } = string.Empty;
	}

	/// <summary>
	/// manifest 写出与 git 查询。
	/// </summary>
	public static class BuildManifestWriter
	{
		/// <summary>
		/// 查询 Git 提交号的超时时间（毫秒）。
		/// </summary>
		private const int GIT_TIMEOUT_MILLISECONDS = 3 * 1000;

		/// <summary>
		/// 读取当前 git 提交；失败时返回 unknown。
		/// </summary>
		/// <returns>git 提交哈希。</returns>
		public static string GetGitCommit()
		{
			try
			{
				var startInfo = new ProcessStartInfo("git", "rev-parse HEAD")
				{
					WorkingDirectory       = BuildStateStore.ProjectRoot,
					UseShellExecute        = false,
					RedirectStandardOutput = true,
					RedirectStandardError  = true,
					CreateNoWindow         = true,
				};

				var result = ExternalProcessRunner.Run(startInfo, GIT_TIMEOUT_MILLISECONDS, ExternalProcessRunner.EOutputMode.StandardOutput);
				if (result.Status != ExternalProcessRunner.EStatus.Completed || result.ExitCode != 0 || result.OutputTruncated) return "unknown";

				var output = result.StandardOutput?.Trim();
				return string.IsNullOrEmpty(output) ? "unknown" : output;
			}
			catch (Exception)
			{
				return "unknown";
			}
		}

		/// <summary>
		/// 在产物旁写 manifest.json。
		/// </summary>
		/// <param name="artifactPath">产物路径（文件或目录）。</param>
		/// <param name="state">构建状态。</param>
		public static void Write(string artifactPath, BuildState state)
		{
			var directory = Directory.Exists(artifactPath) ? artifactPath : Path.GetDirectoryName(artifactPath);
			if (string.IsNullOrEmpty(directory)) return;
			Directory.CreateDirectory(directory);

			var resourcePath = ReadArtifact(state, "resourcePath");
			GetDirectoryStats(resourcePath, out var resourceFileCount, out var resourceSize);
			var topBundles = GetTopBundles(resourcePath);
			var isResOnly  = string.Equals(state.Request.Scope, BuildRequest.SCOPE_RES_ONLY, StringComparison.OrdinalIgnoreCase);
			var durationMs = GetDurationMs(state.StartedAt);

			var manifest = new BuildManifest
			{
				BuildId         = state.BuildId,
				GitCode         = state.GitCode,
				UnityVersion    = Application.unityVersion,
				Platform        = state.Request.Platform,
				Scope           = state.Request.Scope,
				Variant         = state.Request.Variant,
				ChannelId       = state.Request.ChannelId,
				ChannelName     = state.Artifacts.TryGetValue("channelName", out var channelName) ? channelName : string.Empty,
				ApplicationId    = ReadArtifact(state, "applicationId"),
				ProductName      = ReadArtifact(state, "productName"),
				IconPath         = ReadArtifact(state, "iconPath"),
				SigningProfileId = ReadArtifact(state, "signingProfileId"),
				Defines          = SplitSemicolon(ReadArtifact(state, "defines")),
				SdkPackages      = SplitSemicolon(ReadArtifact(state, "sdkPackages")),
				SdkSha256        = SplitHashes(ReadArtifact(state, "sdkHashes")),
				EnvironmentId   = state.Request.EnvironmentId,
				AppVersion      = isResOnly ? string.Empty : (state.Artifacts.TryGetValue("appVersion", out var appVersion) ? appVersion : PlayerSettings.bundleVersion),
				BuildNumber     = isResOnly ? string.Empty : (state.Artifacts.TryGetValue("buildNumber", out var buildNumber) ? buildNumber : GetBuildNumber()),
				ResourceVersion = state.Artifacts.TryGetValue("resourceVersion", out var resourceVersion) ? resourceVersion : string.Empty,
				ArtifactPath    = artifactPath,
				ArtifactSha256  = File.Exists(artifactPath) ? BuildHashUtility.GetSha256(artifactPath) : string.Empty,
				ArtifactSize    = File.Exists(artifactPath) ? new FileInfo(artifactPath).Length : 0,
				ResourcePath      = resourcePath,
				ResourceSize      = resourceSize,
				ResourceFileCount = resourceFileCount,
				DurationMs        = durationMs,
				TopBundles        = topBundles,
				BuiltAt           = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
			};

			File.WriteAllText(Path.Combine(directory, "manifest.json"),
				JsonConvert.SerializeObject(manifest, Formatting.Indented));
		}

		/// <summary>
		/// 读取构建产物字典中的值。
		/// </summary>
		/// <param name="state">构建状态。</param>
		/// <param name="key">键。</param>
		/// <returns>值；不存在时返回空串。</returns>
		private static string ReadArtifact(BuildState state, string key)
		{
			return state.Artifacts.TryGetValue(key, out var value) ? value : string.Empty;
		}

		/// <summary>
		/// 把分号串拆成数组。
		/// </summary>
		/// <param name="value">分号串。</param>
		/// <returns>数组；空串返回空数组。</returns>
		private static string[] SplitSemicolon(string value)
		{
			if (string.IsNullOrEmpty(value)) return Array.Empty<string>();
			return value.Split(';');
		}

		/// <summary>
		/// 把 `path=sha256;...` 拆成哈希数组（与路径同序）。
		/// </summary>
		/// <param name="value">分号串。</param>
		/// <returns>哈希数组；空串返回空数组。</returns>
		private static string[] SplitHashes(string value)
		{
			if (string.IsNullOrEmpty(value)) return Array.Empty<string>();
			var parts  = value.Split(';');
			var result = new string[parts.Length];
			for (var i = 0; i < parts.Length; i++)
			{
				var index = parts[i].LastIndexOf('=');
				result[i] = index >= 0 ? parts[i].Substring(index + 1) : parts[i];
			}

			return result;
		}

		/// <summary>
		/// 统计目录内文件个数与字节合计（不存在或空串返回 0）。
		/// </summary>
		/// <param name="directory">目录路径。</param>
		/// <param name="fileCount">文件个数。</param>
		/// <param name="totalBytes">字节合计。</param>
		private static void GetDirectoryStats(string directory, out int fileCount, out long totalBytes)
		{
			fileCount  = 0;
			totalBytes = 0;
			if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return;

			try
			{
				var files = Directory.GetFiles(directory, "*", SearchOption.AllDirectories);
				fileCount = files.Length;
				for (var i = 0; i < files.Length; i++)
				{
					totalBytes += new FileInfo(files[i]).Length;
				}
			}
			catch (Exception e)
			{
				fileCount  = 0;
				totalBytes = 0;
				FuLogger.LogWarning($"统计资源目录失败，按 0 处理：{directory}（{e.Message}）");
			}
		}

		/// <summary>
		/// 计算从构建开始到现在经过的毫秒数；开始时间解析失败时返回 0。
		/// </summary>
		/// <param name="startedAt">开始时间字符串。</param>
		/// <returns>耗时毫秒。</returns>
		private static long GetDurationMs(string startedAt)
		{
			if (string.IsNullOrEmpty(startedAt)) return 0;
			if (!DateTime.TryParse(startedAt, out var started)) return 0;
			var elapsed = (DateTime.Now - started).TotalMilliseconds;
			return elapsed < 0 ? 0 : (long)elapsed;
		}

		/// <summary>
		/// 取资源目录下体积最大的前 20 个 bundle。
		/// </summary>
		/// <param name="resourcePath">资源目录。</param>
		/// <returns>体积条目数组。</returns>
		private static BuildManifestBundleSize[] GetTopBundles(string resourcePath)
		{
			if (string.IsNullOrEmpty(resourcePath) || !Directory.Exists(resourcePath))
				return Array.Empty<BuildManifestBundleSize>();

			try
			{
				var files = Directory.GetFiles(resourcePath, "*.bundle", SearchOption.TopDirectoryOnly);
				if (files.Length == 0) return Array.Empty<BuildManifestBundleSize>();

				var infos = new FileInfo[files.Length];
				for (var i = 0; i < files.Length; i++) infos[i] = new FileInfo(files[i]);
				Array.Sort(infos, (left, right) => right.Length.CompareTo(left.Length));

				var count  = Math.Min(20, infos.Length);
				var result = new BuildManifestBundleSize[count];
				for (var i = 0; i < count; i++)
				{
					result[i] = new BuildManifestBundleSize { Name = infos[i].Name, Size = infos[i].Length };
				}

				return result;
			}
			catch (Exception e)
			{
				FuLogger.LogWarning($"统计 bundle 体积失败，按空处理：{resourcePath}（{e.Message}）");
				return Array.Empty<BuildManifestBundleSize>();
			}
		}

		/// <summary>
		/// 当前平台的构建号。
		/// </summary>
		/// <returns>构建号字符串。</returns>
		private static string GetBuildNumber()
		{
			if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
				return PlayerSettings.Android.bundleVersionCode.ToString();
			if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS)
				return PlayerSettings.iOS.buildNumber;
			return string.Empty;
		}

	}
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using AOT.Framework.Core.Log;
using AOT.Framework.ModuleSetting.Runtime;
using Newtonsoft.Json;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产物上传与发布：把资源目录里的 bundle 与清单上传到环境配置的目标，并维护版本指针（线上版本号）与发布记录。
	/// 全部同步实现：成功返回 null，失败返回中文错误信息。
	/// </summary>
	public static class BuildUploader
	{
		/// <summary>
		/// 资源包名（唯一，运行时/构建/上传共用）。
		/// </summary>
		private const string PACKAGE_NAME = GameSetting.DEFAULT_PACKAGE_NAME;

		/// <summary>
		/// 版本指针（线上版本号）文件名（内容=当前生效资源版本号）。
		/// </summary>
		private const string VERSION_POINTER_FILE = PACKAGE_NAME + ".version";

		/// <summary>
		/// 资源产物根目录（相对 Unity 工程根）。
		/// </summary>
		private const string BUNDLE_ROOT = "Bundles";

		/// <summary>
		/// bundle 文件匹配模式。
		/// </summary>
		private const string BUNDLE_PATTERN = "*.bundle";

		/// <summary>
		/// 清单文件匹配模式。
		/// </summary>
		private const string MANIFEST_PATTERN = PACKAGE_NAME + "_*.bytes";

		/// <summary>
		/// 清单哈希文件匹配模式。
		/// </summary>
		private const string MANIFEST_HASH_PATTERN = PACKAGE_NAME + "_*.hash";

		/// <summary>
		/// 发布记录文件名。
		/// </summary>
		private const string VERSIONS_FILE = "versions.json";

		/// <summary>
		/// 远端更新配置文件名（客户端启动第一跳请求）。
		/// </summary>
		private const string REMOTE_CONFIG_FILE = "RemoteUpdateConfig.json";

		/// <summary>
		/// 缺少版本信息时的兜底版本号。
		/// </summary>
		private const string DEFAULT_VERSION = "0.0";

		/// <summary>
		/// 命令模板占位符：单个文件的绝对路径。
		/// </summary>
		private const string PARAM_FILE = "{file}";

		/// <summary>
		/// 命令模板占位符：源目录。
		/// </summary>
		private const string PARAM_SOURCE = "{source}";

		/// <summary>
		/// 命令模板占位符：目标目录。
		/// </summary>
		private const string PARAM_TARGET = "{target}";

		/// <summary>
		/// 命令模板占位符：平台编号。
		/// </summary>
		private const string PARAM_PLATFORM = "{platform}";

		/// <summary>
		/// 命令模板占位符：完整 App 版本号。
		/// </summary>
		private const string PARAM_VERSION = "{version}";

		/// <summary>
		/// 命令模板占位符：App 主.次版本号。
		/// </summary>
		private const string PARAM_APP = "{app}";

		/// <summary>
		/// 本地版本条目：供窗口罗列并可回滚发布。
		/// </summary>
		public sealed class BuildVersionEntry
		{
			/// <summary>
			/// 资源版本号。
			/// </summary>
			public string Version;

			/// <summary>
			/// 该版本的本地目录绝对路径。
			/// </summary>
			public string Directory;

			/// <summary>
			/// 版本目录的最后写入时间（用于按时间倒序）。
			/// </summary>
			public DateTime Time;
		}

		/// <summary>
		/// 发布记录条目（写入目标目录的 versions.json）。
		/// </summary>
		private sealed class VersionHistoryRecord
		{
			/// <summary>
			/// 资源版本号。
			/// </summary>
			[JsonProperty("version")] public string Version { get; set; } = string.Empty;

			/// <summary>
			/// 发布时间。
			/// </summary>
			[JsonProperty("publishedAt")] public string PublishedAt { get; set; } = string.Empty;

			/// <summary>
			/// 发布时的 App 版本号。
			/// </summary>
			[JsonProperty("appVersion")] public string AppVersion { get; set; } = string.Empty;
		}

		/// <summary>
		/// 发布时生成的远端更新配置（字段与运行期 RemoteUpdateConfig 对应）。
		/// </summary>
		private sealed class RemoteUpdateConfigRecord
		{
			/// <summary>
			/// 是否强制更新。
			/// </summary>
			[JsonProperty("ForceUpdate")] public bool ForceUpdate { get; set; }

			/// <summary>
			/// 是否显示更新提示。
			/// </summary>
			[JsonProperty("ShowUpdateTips")] public bool ShowUpdateTips { get; set; }

			/// <summary>
			/// 更新公告。
			/// </summary>
			[JsonProperty("UpdateAnnouncement")] public string UpdateAnnouncement { get; set; } = string.Empty;

			/// <summary>
			/// App 下载地址。
			/// </summary>
			[JsonProperty("AppDownloadUrl")] public string AppDownloadUrl { get; set; } = string.Empty;

			/// <summary>
			/// 资源下载地址（含 {0} 占位）。
			/// </summary>
			[JsonProperty("ResDownloadUrl")] public string ResDownloadUrl { get; set; } = string.Empty;

			/// <summary>
			/// 资源下载备用地址。
			/// </summary>
			[JsonProperty("ResDownloadBackupUrl")] public string ResDownloadBackupUrl { get; set; } = string.Empty;
		}

		/// <summary>
		/// 解析本地上传目标目录（仅本地目录模式）；无效配置返回 null。
		/// 路径结构：{BundleUploadTarget}/{平台}/v{主.次}。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <returns>目标目录；非本地模式或配置无效时返回 null。</returns>
		public static string ResolveTargetDirectory(BuildEnvironmentDefinition env, string platform, string appVersion)
		{
			if (env == null || env.BundleUploadMode != EBundleUploadMode.LocalDirectory) return null;
			if (string.IsNullOrEmpty(env.BundleUploadTarget) || string.IsNullOrEmpty(platform)) return null;
			return Path.Combine(env.BundleUploadTarget, platform, "v" + MajorMinor(appVersion));
		}

		/// <summary>
		/// 上传资源目录：仅上传 bundle 与清单（不含版本指针（线上版本号） DefaultPackage.version，发布时才传）。
		/// 本地模式只覆盖同名文件，不删除旧文件（回滚依赖旧文件保留）；外部命令模式按模板逐文件或整体执行。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="resourceDir">资源产物目录（绝对路径）。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		public static string UploadResourceDirectory(BuildEnvironmentDefinition env, string platform, string appVersion,
		                                             string resourceDir)
		{
			if (env == null) return "构建环境为空，无法上传资源。";
			if (env.BundleUploadMode == EBundleUploadMode.None) return "当前环境未配置上传方式（BundleUploadMode=None），无法上传资源。";
			if (string.IsNullOrEmpty(resourceDir) || !Directory.Exists(resourceDir))
				return $"资源目录不存在：{resourceDir}";

			var files = CollectUploadFiles(resourceDir);
			if (files.Count == 0) return $"资源目录中没有可上传的文件（bundle/清单）：{resourceDir}";

			if (env.BundleUploadMode == EBundleUploadMode.LocalDirectory)
				return UploadToLocalDirectory(env, platform, appVersion, files);

			return UploadByExternalCommand(env, platform, appVersion, resourceDir, files);
		}

		/// <summary>
		/// 发布版本指针（线上版本号）：把指定版本目录的 DefaultPackage.version 上传到目标（覆盖线上版本号）。
		/// 发布前校验清单与清单哈希与指针版本一致，防止把缺文件的版本切为线上。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="versionDirToPublish">待发布的资源版本目录（本地绝对路径）。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		public static string PublishVersion(BuildEnvironmentDefinition env, string platform, string appVersion,
		                                    string versionDirToPublish)
		{
			if (env == null) return "构建环境为空，无法发布。";
			if (env.BundleUploadMode == EBundleUploadMode.None) return "当前环境未配置上传方式（BundleUploadMode=None），无法发布。";
			if (string.IsNullOrEmpty(versionDirToPublish) || !Directory.Exists(versionDirToPublish))
				return $"待发布版本目录不存在：{versionDirToPublish}";

			var pointerPath = Path.Combine(versionDirToPublish, VERSION_POINTER_FILE);
			if (!File.Exists(pointerPath)) return $"待发布目录缺少版本指针（线上版本号）文件：{pointerPath}";

			var resourceVersion = File.ReadAllText(pointerPath).Trim();
			if (string.IsNullOrEmpty(resourceVersion)) return $"版本指针（线上版本号）文件内容为空：{pointerPath}";

			var manifestPath = Path.Combine(versionDirToPublish, $"{PACKAGE_NAME}_{resourceVersion}.bytes");
			var hashPath     = Path.Combine(versionDirToPublish, $"{PACKAGE_NAME}_{resourceVersion}.hash");
			if (!File.Exists(manifestPath)) return $"版本不一致：缺少清单 {manifestPath}";
			if (!File.Exists(hashPath)) return $"版本不一致：缺少清单哈希 {hashPath}";

			var publishError = env.BundleUploadMode == EBundleUploadMode.LocalDirectory
				? PublishToLocalDirectory(env, platform, appVersion, pointerPath, resourceVersion)
				: PublishByExternalCommand(env, platform, appVersion, versionDirToPublish, pointerPath, resourceVersion);
			if (!string.IsNullOrEmpty(publishError)) return publishError;

			// 指针切换成功后写更新配置（客户端启动第一跳）；失败即发布失败。
			return PublishRemoteUpdateConfig(env, platform, appVersion);
		}

		/// <summary>
		/// 发布指定的历史版本（回滚入口）：按版本号在本地构建目录找到版本目录后发布。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="version">资源版本号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		public static string PublishVersionById(BuildEnvironmentDefinition env, string platform, string version,
		                                        string appVersion)
		{
			if (string.IsNullOrEmpty(version)) return "发布版本号为空。";

			var root   = Path.Combine(BuildStateStore.ProjectRoot, BUNDLE_ROOT, platform, PACKAGE_NAME);
			var direct = Path.Combine(root, version);
			if (Directory.Exists(direct)) return PublishVersion(env, platform, appVersion, direct);

			// 目录名与指针内容不一致时，按指针内容兜底查找真实目录。
			var versions = ListLocalVersions(platform);
			for (var i = 0; i < versions.Count; i++)
			{
				if (!string.Equals(versions[i].Version, version, StringComparison.Ordinal)) continue;
				return PublishVersion(env, platform, appVersion, versions[i].Directory);
			}

			var builder = new StringBuilder();
			for (var i = 0; i < versions.Count; i++)
			{
				if (builder.Length > 0) builder.Append(", ");
				builder.Append(versions[i].Version);
			}

			var available = builder.Length == 0 ? "(无)" : builder.ToString();
			return $"本地不存在资源版本目录：{version}（平台 {platform}）。可用版本：{available}";
		}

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
		/// 罗列本地已上传的资源版本：只保留存在「upload 步骤 = done」构建状态的版本，供回滚面板安全发布。
		/// </summary>
		/// <param name="platform">平台编号。</param>
		/// <returns>已上传的版本条目列表，按目录最后写入时间倒序；没有匹配项时返回空列表。</returns>
		public static List<BuildVersionEntry> ListUploadedVersions(string platform)
		{
			var versions = ListLocalVersions(platform);
			if (versions.Count == 0) return versions;

			// 先在构建状态里收集该平台上「上传成功过」的资源版本号，再过滤本地版本目录。
			var uploaded = new HashSet<string>(StringComparer.Ordinal);
			var states   = BuildStateStore.LoadAll();
			for (var i = 0; i < states.Count; i++)
			{
				var state = states[i];
				if (state.Request == null) continue;
				if (!string.Equals(state.Request.Platform, platform, StringComparison.OrdinalIgnoreCase)) continue;

				var uploadStep = state.FindStep(BuildStepNames.Upload);
				if (uploadStep == null || uploadStep.Status != BuildStepStatus.Done) continue;

				if (state.Artifacts == null) continue;
				if (!state.Artifacts.TryGetValue("resourceVersion", out var version)) continue;
				if (!string.IsNullOrEmpty(version)) uploaded.Add(version);
			}

			var result = new List<BuildVersionEntry>();
			for (var i = 0; i < versions.Count; i++)
			{
				if (uploaded.Contains(versions[i].Version)) result.Add(versions[i]);
			}

			return result;
		}

		/// <summary>
		/// 本地目录模式上传：创建目标目录后逐文件覆盖复制，不删除旧文件。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="files">待上传文件列表（绝对路径）。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string UploadToLocalDirectory(BuildEnvironmentDefinition env, string platform, string appVersion,
		                                             List<string> files)
		{
			var target = ResolveTargetDirectory(env, platform, appVersion);
			if (string.IsNullOrEmpty(target)) return "本地上传目标解析失败：请检查环境的 BundleUploadTarget 与平台编号。";

			try
			{
				Directory.CreateDirectory(target);
			}
			catch (Exception e)
			{
				return $"创建上传目标目录失败：{target}（{e.Message}）";
			}

			for (var i = 0; i < files.Count; i++)
			{
				var destination = Path.Combine(target, Path.GetFileName(files[i]));
				try
				{
					File.Copy(files[i], destination, true);
				}
				catch (Exception e)
				{
					return $"复制资源文件失败：{files[i]} → {destination}（{e.Message}）";
				}
			}

			FuLogger.LogInfo($"资源上传完成（本地目录）：{files.Count} 个文件 → {target}");
			return null;
		}

		/// <summary>
		/// 外部命令模式上传：模板含 {file} 时逐文件执行，否则整体执行一次。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="resourceDir">资源目录。</param>
		/// <param name="files">待上传文件列表。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string UploadByExternalCommand(BuildEnvironmentDefinition env, string platform, string appVersion,
		                                              string resourceDir, List<string> files)
		{
			var template = env.BundleUploadTarget;
			if (string.IsNullOrEmpty(template)) return "外部命令上传模式缺少命令模板（BundleUploadTarget 为空）。";

			var commandTarget = ResolveTargetForCommand(env, platform, appVersion);
			if (template.Contains(PARAM_FILE))
			{
				for (var i = 0; i < files.Count; i++)
				{
					var error = RunExternalCommand(template, files[i], resourceDir, commandTarget, platform, appVersion);
					if (!string.IsNullOrEmpty(error)) return error;
				}
			}
			else
			{
				var error = RunExternalCommand(template, string.Empty, resourceDir, commandTarget, platform, appVersion);
				if (!string.IsNullOrEmpty(error)) return error;
			}

			FuLogger.LogInfo($"资源上传完成（外部命令）：{files.Count} 个文件，模板：{template}");
			return null;
		}

		/// <summary>
		/// 本地目录模式发布：覆盖目标目录的版本指针（线上版本号），并更新 versions.json 发布记录。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="pointerPath">本地版本指针（线上版本号）文件路径。</param>
		/// <param name="resourceVersion">资源版本号。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string PublishToLocalDirectory(BuildEnvironmentDefinition env, string platform, string appVersion,
		                                              string pointerPath, string resourceVersion)
		{
			var target = ResolveTargetDirectory(env, platform, appVersion);
			if (string.IsNullOrEmpty(target)) return "本地发布目标解析失败：请检查环境的 BundleUploadTarget 与平台编号。";

			try
			{
				Directory.CreateDirectory(target);
			}
			catch (Exception e)
			{
				return $"创建发布目标目录失败：{target}（{e.Message}）";
			}

			try
			{
				File.Copy(pointerPath, Path.Combine(target, VERSION_POINTER_FILE), true);
			}
			catch (Exception e)
			{
				return $"发布版本指针（线上版本号）失败：{target}（{e.Message}）";
			}

			WriteVersionHistory(target, resourceVersion, appVersion);
			FuLogger.LogInfo($"发布完成（本地目录）：资源版本 {resourceVersion} → {target}");
			return null;
		}

		/// <summary>
		/// 外部命令模式发布：把指针内容写入临时文件后按模板上传，用后删除临时文件。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="versionDirToPublish">待发布版本目录。</param>
		/// <param name="pointerPath">本地版本指针（线上版本号）文件路径。</param>
		/// <param name="resourceVersion">资源版本号。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string PublishByExternalCommand(BuildEnvironmentDefinition env, string platform, string appVersion,
		                                               string versionDirToPublish, string pointerPath, string resourceVersion)
		{
			var template = env.BundleUploadTarget;
			if (string.IsNullOrEmpty(template)) return "外部命令发布模式缺少命令模板（BundleUploadTarget 为空）。";

			var commandTarget = ResolveTargetForCommand(env, platform, appVersion);
			// 临时文件放进唯一子目录，并保持文件名 DefaultPackage.version：
			// 外部命令上传时保留文件名，远端才能得到正确的指针文件（线上版本号文件）。
			var tempDir  = Path.Combine(Path.GetTempPath(), $"fubuild-version-{DateTime.Now.Ticks}");
			var tempPath = Path.Combine(tempDir, VERSION_POINTER_FILE);
			try
			{
				Directory.CreateDirectory(tempDir);
				File.Copy(pointerPath, tempPath, true);
				var error = RunExternalCommand(template, tempPath, versionDirToPublish, commandTarget, platform, appVersion);
				if (!string.IsNullOrEmpty(error)) return error;
			}
			catch (Exception e)
			{
				return $"发布版本指针（线上版本号）失败：{e.Message}";
			}
			finally
			{
				try
				{
					if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
				}
				catch (Exception)
				{
					// 临时目录删除失败不影响发布结果。
				}
			}

			FuLogger.LogInfo($"发布完成（外部命令）：资源版本 {resourceVersion}，模板：{template}");
			return null;
		}

		/// <summary>
		/// 生成并上传远端更新配置 RemoteUpdateConfig.json（客户端启动第一跳）。
		/// 资源下载地址由环境 CDN 根 + 平台自动拼成含 {0} 占位的形式（运行期替换为 v{主.次}）。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string PublishRemoteUpdateConfig(BuildEnvironmentDefinition env, string platform, string appVersion)
		{
			if (string.IsNullOrEmpty(env.CdnRoot)) return "发布更新配置失败：环境缺少 CDN 根地址（CdnRoot）。";

			var cdnRoot = env.CdnRoot;
			if (!cdnRoot.EndsWith("/")) cdnRoot += "/";
			// 运行期用 string.Format(ResDownloadUrl, "v{主.次}") 替换 {0}，所以这里只写 {0}，不写 v{0}。
			var resUrl = $"{cdnRoot}{platform}/{{0}}/";

			var record = new RemoteUpdateConfigRecord
			{
				ForceUpdate          = env.ForceUpdate,
				ShowUpdateTips       = env.ShowUpdateTips,
				UpdateAnnouncement   = env.UpdateAnnouncement,
				AppDownloadUrl       = env.AppDownloadUrl,
				ResDownloadUrl       = resUrl,
				ResDownloadBackupUrl = resUrl,
			};
			var json = JsonConvert.SerializeObject(record, Formatting.Indented);

			if (env.BundleUploadMode == EBundleUploadMode.LocalDirectory)
			{
				if (string.IsNullOrEmpty(env.BundleUploadTarget)) return "本地上传目标为空：请检查环境的 BundleUploadTarget。";
				var platformDir = Path.Combine(env.BundleUploadTarget, platform);
				try
				{
					Directory.CreateDirectory(platformDir);
					File.WriteAllText(Path.Combine(platformDir, REMOTE_CONFIG_FILE), json);
				}
				catch (Exception e)
				{
					return $"写入更新配置失败：{platformDir}（{e.Message}）";
				}

				FuLogger.LogInfo($"更新配置已写入：{Path.Combine(platformDir, REMOTE_CONFIG_FILE)}");
				return null;
			}

			var template = env.BundleUploadTarget;
			if (string.IsNullOrEmpty(template)) return "外部命令上传模式缺少命令模板（BundleUploadTarget 为空）。";

			// 临时文件保持 RemoteUpdateConfig.json 文件名，远端文件名才正确。
			var tempDir  = Path.Combine(Path.GetTempPath(), $"fubuild-update-config-{DateTime.Now.Ticks}");
			var tempPath = Path.Combine(tempDir, REMOTE_CONFIG_FILE);
			try
			{
				Directory.CreateDirectory(tempDir);
				File.WriteAllText(tempPath, json);
				// {target} 用平台目录（配置文件放在 {平台}/ 下，不在 v{主.次}/ 里）。
				var error = RunExternalCommand(template, tempPath, platform, platform, platform, appVersion);
				if (!string.IsNullOrEmpty(error)) return error;
			}
			catch (Exception e)
			{
				return $"上传更新配置失败：{e.Message}";
			}
			finally
			{
				try
				{
					if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
				}
				catch (Exception)
				{
					// 临时目录删除失败不影响发布结果。
				}
			}

			FuLogger.LogInfo($"更新配置已上传：{platform}/{REMOTE_CONFIG_FILE}");
			return null;
		}

		/// <summary>
		/// 计算外部命令占位符用的目标字符串：本地模式为绝对目录，外部模式为「平台/v主.次」相对路径。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <returns>目标字符串。</returns>
		private static string ResolveTargetForCommand(BuildEnvironmentDefinition env, string platform, string appVersion)
		{
			if (env.BundleUploadMode == EBundleUploadMode.LocalDirectory)
				return ResolveTargetDirectory(env, platform, appVersion);

			return Path.Combine(platform, "v" + MajorMinor(appVersion));
		}

		/// <summary>
		/// 执行一次外部命令，捕获输出并写日志；退出码非 0 视为失败。
		/// </summary>
		/// <param name="template">命令模板。</param>
		/// <param name="file">单文件绝对路径（无则空串）。</param>
		/// <param name="source">源目录。</param>
		/// <param name="target">目标字符串。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string RunExternalCommand(string template, string file, string source, string target,
		                                         string platform, string appVersion)
		{
			var command = ApplyPlaceholders(template, file, source, target, platform, appVersion);
			if (string.IsNullOrEmpty(command)) return "外部上传命令为空。";

			FuLogger.LogInfo($"执行上传命令：{command}");
			try
			{
				var startInfo = Application.platform == RuntimePlatform.WindowsEditor
					? new ProcessStartInfo("cmd.exe", "/c " + command)
					: new ProcessStartInfo("/bin/sh", "-c " + command);
				startInfo.UseShellExecute        = false;
				startInfo.RedirectStandardOutput = true;
				startInfo.RedirectStandardError  = true;
				startInfo.CreateNoWindow         = true;
				startInfo.WorkingDirectory       = BuildStateStore.ProjectRoot;

				using (var process = Process.Start(startInfo))
				{
					if (process == null) return "外部上传命令启动失败。";
					var standardOutput = process.StandardOutput.ReadToEnd();
					var standardError  = process.StandardError.ReadToEnd();
					process.WaitForExit();

					if (!string.IsNullOrEmpty(standardOutput)) FuLogger.LogInfo(standardOutput);
					if (!string.IsNullOrEmpty(standardError)) FuLogger.LogWarning(standardError);
					if (process.ExitCode != 0) return $"外部上传命令失败（退出码 {process.ExitCode}）：{command}";
				}

				return null;
			}
			catch (Exception e)
			{
				return $"外部上传命令执行异常：{e.Message}";
			}
		}

		/// <summary>
		/// 把命令模板里的占位符替换为实际值。
		/// </summary>
		/// <param name="template">命令模板。</param>
		/// <param name="file">单文件绝对路径。</param>
		/// <param name="source">源目录。</param>
		/// <param name="target">目标字符串。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <returns>替换后的命令。</returns>
		private static string ApplyPlaceholders(string template, string file, string source, string target,
		                                        string platform, string appVersion)
		{
			var result = template;
			result = result.Replace(PARAM_FILE, file ?? string.Empty);
			result = result.Replace(PARAM_SOURCE, source ?? string.Empty);
			result = result.Replace(PARAM_TARGET, target ?? string.Empty);
			result = result.Replace(PARAM_PLATFORM, platform ?? string.Empty);
			result = result.Replace(PARAM_VERSION, appVersion ?? string.Empty);
			result = result.Replace(PARAM_APP, MajorMinor(appVersion));
			return result;
		}

		/// <summary>
		/// 收集上传白名单文件：bundle、清单、清单哈希（排除版本指针（线上版本号）、report、buildlogtep、link.xml）。
		/// </summary>
		/// <param name="resourceDir">资源目录。</param>
		/// <returns>白名单文件绝对路径列表。</returns>
		private static List<string> CollectUploadFiles(string resourceDir)
		{
			var files = new List<string>();
			AddFiles(files, resourceDir, BUNDLE_PATTERN);
			AddFiles(files, resourceDir, MANIFEST_PATTERN);
			AddFiles(files, resourceDir, MANIFEST_HASH_PATTERN);
			return files;
		}

		/// <summary>
		/// 按模式把目录下的文件加入列表（仅顶层，不递归）。
		/// </summary>
		/// <param name="result">结果列表。</param>
		/// <param name="directory">目录。</param>
		/// <param name="pattern">匹配模式。</param>
		private static void AddFiles(List<string> result, string directory, string pattern)
		{
			var found = Directory.GetFiles(directory, pattern, SearchOption.TopDirectoryOnly);
			for (var i = 0; i < found.Length; i++) result.Add(found[i]);
		}

		/// <summary>
		/// 写入/更新发布记录 versions.json（同版本覆盖，保留历史）。
		/// </summary>
		/// <param name="targetDir">目标目录。</param>
		/// <param name="version">资源版本号。</param>
		/// <param name="appVersion">App 版本号。</param>
		private static void WriteVersionHistory(string targetDir, string version, string appVersion)
		{
			var path    = Path.Combine(targetDir, VERSIONS_FILE);
			var records = LoadVersionHistory(path);
			var now     = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

			var replaced = false;
			for (var i = 0; i < records.Count; i++)
			{
				if (!string.Equals(records[i].Version, version, StringComparison.Ordinal)) continue;
				records[i] = new VersionHistoryRecord { Version = version, PublishedAt = now, AppVersion = appVersion };
				replaced = true;
				break;
			}

			if (!replaced)
				records.Add(new VersionHistoryRecord { Version = version, PublishedAt = now, AppVersion = appVersion });

			try
			{
				File.WriteAllText(path, JsonConvert.SerializeObject(records, Formatting.Indented));
			}
			catch (Exception e)
			{
				FuLogger.LogWarning($"写发布版本记录失败（不影响发布结果）：{path}（{e.Message}）");
			}
		}

		/// <summary>
		/// 读取发布记录；文件缺失或损坏时返回空列表。
		/// </summary>
		/// <param name="path">versions.json 路径。</param>
		/// <returns>发布记录列表。</returns>
		private static List<VersionHistoryRecord> LoadVersionHistory(string path)
		{
			if (!File.Exists(path)) return new List<VersionHistoryRecord>();

			try
			{
				var records = JsonConvert.DeserializeObject<List<VersionHistoryRecord>>(File.ReadAllText(path));
				return records ?? new List<VersionHistoryRecord>();
			}
			catch (Exception e)
			{
				FuLogger.LogWarning($"读取发布版本记录失败，将重建：{path}（{e.Message}）");
				return new List<VersionHistoryRecord>();
			}
		}

		/// <summary>
		/// 取版本号前两段（主.次）；不足两段时原样返回，空值返回兜底版本。
		/// </summary>
		/// <param name="appVersion">App 版本号。</param>
		/// <returns>主.次版本号。</returns>
		private static string MajorMinor(string appVersion)
		{
			if (string.IsNullOrEmpty(appVersion)) return DEFAULT_VERSION;
			var parts = appVersion.Split('.');
			if (parts.Length >= 2) return $"{parts[0]}.{parts[1]}";
			return parts[0];
		}

		/// <summary>
		/// 版本条目按时间倒序排序的比较器。
		/// </summary>
		/// <param name="left">左值。</param>
		/// <param name="right">右值。</param>
		/// <returns>比较结果。</returns>
		private static int CompareVersionEntryDesc(BuildVersionEntry left, BuildVersionEntry right)
		{
			return right.Time.CompareTo(left.Time);
		}
	}
}

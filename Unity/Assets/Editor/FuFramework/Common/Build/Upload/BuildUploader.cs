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
	public static partial class BuildUploader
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
		/// 发布状态：正式。
		/// </summary>
		public const string PUBLISH_STATUS_RELEASE = "release";

		/// <summary>
		/// 发布状态：灰度（当前仅记录，客户端不读取）。
		/// </summary>
		public const string PUBLISH_STATUS_GRAY = "gray";

		/// <summary>
		/// 发布状态：禁用。
		/// </summary>
		public const string PUBLISH_STATUS_DISABLED = "disabled";

		/// <summary>
		/// 判断发布状态是否合法。
		/// </summary>
		/// <param name="status">发布状态。</param>
		/// <returns>是否合法。</returns>
		public static bool IsValidPublishStatus(string status)
		{
			return string.Equals(status, PUBLISH_STATUS_RELEASE, StringComparison.OrdinalIgnoreCase) ||
			       string.Equals(status, PUBLISH_STATUS_GRAY, StringComparison.OrdinalIgnoreCase) ||
			       string.Equals(status, PUBLISH_STATUS_DISABLED, StringComparison.OrdinalIgnoreCase);
		}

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

			/// <summary>
			/// 灰度资源版本号；为空表示不开启灰度。
			/// </summary>
			[JsonProperty("GrayResVersion")] public string GrayResVersion { get; set; } = string.Empty;

			/// <summary>
			/// 灰度比例（0-100）。
			/// </summary>
			[JsonProperty("GrayRatio")] public int GrayRatio { get; set; }

			/// <summary>
			/// 灰度分桶盐值。
			/// </summary>
			[JsonProperty("GraySalt")] public string GraySalt { get; set; } = string.Empty;

			/// <summary>
			/// 灰度白名单（设备 ID）。
			/// </summary>
			[JsonProperty("GrayWhitelist")] public string[] GrayWhitelist { get; set; } = Array.Empty<string>();
		}

		/// <summary>
		/// 发布版本指针（线上版本号）：把指定版本目录的 DefaultPackage.version 上传到目标（覆盖线上版本号）。
		/// 发布前校验清单与清单哈希与指针版本一致，防止把缺文件的版本切为线上。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="versionDirToPublish">待发布的资源版本目录（本地绝对路径）。</param>
		/// <param name="status">发布状态（release / gray / disabled）。</param>
		/// <param name="grayRatio">灰度比例（0-100）。</param>
		/// <param name="graySalt">灰度分桶盐值。</param>
		/// <param name="grayWhitelist">灰度白名单（分号/逗号分隔）。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		public static string PublishVersion(BuildEnvironmentDefinition env, string platform, string appVersion,
		                                    string versionDirToPublish, string status = PUBLISH_STATUS_RELEASE,
		                                    int grayRatio = 0, string graySalt = "", string grayWhitelist = "")
		{
			if (env == null) return "构建环境为空，无法发布。";
			if (env.BundleUploadMode == EBundleUploadMode.None) return "当前环境未配置上传方式（BundleUploadMode=None），无法发布。";
			if (!IsValidPublishStatus(status))
				return $"发布状态 {status} 无效（支持 release / gray / disabled）。";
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

			var isGray         = string.Equals(status, PUBLISH_STATUS_GRAY, StringComparison.OrdinalIgnoreCase);
			var isDisabledStatus = string.Equals(status, PUBLISH_STATUS_DISABLED, StringComparison.OrdinalIgnoreCase);
			if (!isDisabledStatus && IsVersionDisabled(env, platform, appVersion, resourceVersion))
				return $"资源版本 {resourceVersion} 已被标记为 disabled，不能再次发布；如需恢复请先手动清理目标环境 versions.json。";

			if (isGray)
			{
				if (grayRatio < 0 || grayRatio > 100)
					return $"灰度比例必须在 0-100 之间，当前：{grayRatio}";
				if (grayRatio > 0 && string.IsNullOrEmpty(graySalt))
					return "灰度比例大于 0 时必须填写灰度 salt。";

				return PublishGrayVersion(env, platform, appVersion, resourceVersion, grayRatio, graySalt, grayWhitelist);
			}

			if (isDisabledStatus)
				return RecordDisabledVersion(env, platform, appVersion, resourceVersion);

			// 先清空灰度配置，再切主指针：避免指针已切换、配置失败时线上新旧版本分裂。
			var configError = PublishRemoteUpdateConfig(env, platform, appVersion, string.Empty, 0, string.Empty, string.Empty);
			if (!string.IsNullOrEmpty(configError)) return configError;

			var publishError = env.BundleUploadMode == EBundleUploadMode.LocalDirectory
				? PublishToLocalDirectory(env, platform, appVersion, pointerPath, resourceVersion, status)
				: PublishByExternalCommand(env, platform, appVersion, versionDirToPublish, pointerPath, resourceVersion);
			if (!string.IsNullOrEmpty(publishError)) return publishError;

			// 外部命令模式可配置 CDN 清理命令；本地目录模式没有 CDN，跳过。
			return RunPurgeCommand(env, platform, appVersion);
		}

		/// <summary>
		/// 发布指定的历史版本（回滚入口）：按版本号在本地构建目录找到版本目录后发布。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="version">资源版本号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="status">发布状态（release / gray / disabled）。</param>
		/// <param name="grayRatio">灰度比例（0-100）。</param>
		/// <param name="graySalt">灰度分桶盐值。</param>
		/// <param name="grayWhitelist">灰度白名单。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		public static string PublishVersionById(BuildEnvironmentDefinition env, string platform, string version,
		                                        string appVersion, string status = PUBLISH_STATUS_RELEASE,
		                                        int grayRatio = 0, string graySalt = "", string grayWhitelist = "")
		{
			if (string.IsNullOrEmpty(version)) return "发布版本号为空。";

			// 与窗口回滚列表保持一致：只允许发布「当前环境上传成功过」且未被禁用的版本。
			if (!IsUploadedVersion(env, platform, appVersion, version))
				return $"资源版本 {version} 没有当前环境的上传成功记录（或已被禁用），不能发布；请回到构建窗口确认上传记录。";

			var root   = Path.Combine(BuildStateStore.ProjectRoot, BUNDLE_ROOT, platform, PACKAGE_NAME);
			var direct = Path.Combine(root, version);
			if (Directory.Exists(direct))
				return PublishVersion(env, platform, appVersion, direct, status, grayRatio, graySalt, grayWhitelist);

			// 目录名与指针内容不一致时，按指针内容兜底查找真实目录。
			var versions = ListLocalVersions(platform);
			for (var i = 0; i < versions.Count; i++)
			{
				if (!string.Equals(versions[i].Version, version, StringComparison.Ordinal)) continue;
				return PublishVersion(env, platform, appVersion, versions[i].Directory, status, grayRatio, graySalt, grayWhitelist);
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
		/// 本地目录模式发布：覆盖目标目录的版本指针（线上版本号），并更新 versions.json 发布记录。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="pointerPath">本地版本指针（线上版本号）文件路径。</param>
		/// <param name="resourceVersion">资源版本号。</param>
		/// <param name="status">发布状态。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string PublishToLocalDirectory(BuildEnvironmentDefinition env, string platform, string appVersion,
		                                              string pointerPath, string resourceVersion, string status)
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

			// 先写发布记录再切指针：记录失败就不切换，避免「指针已切、审计缺失」。
			var historyPath     = Path.Combine(target, VERSIONS_FILE);
			var previousHistory = File.Exists(historyPath) ? File.ReadAllText(historyPath) : null;
			var historyError    = WriteVersionHistory(historyPath, resourceVersion, appVersion, status, 0, string.Empty);
			if (!string.IsNullOrEmpty(historyError)) return historyError;

			try
			{
				File.Copy(pointerPath, Path.Combine(target, VERSION_POINTER_FILE), true);
			}
			catch (Exception e)
			{
				// 指针切换失败时回滚发布记录，保持「记录与线上一致」。
				RestoreVersionHistory(historyPath, previousHistory);
				return $"发布版本指针（线上版本号）失败：{target}（{e.Message}）";
			}

			FuLogger.LogInfo($"发布完成（本地目录）：资源版本 {resourceVersion}（{status}） → {target}");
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

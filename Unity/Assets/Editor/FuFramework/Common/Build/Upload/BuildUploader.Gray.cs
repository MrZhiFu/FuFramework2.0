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
		/// 灰度发布：只写更新配置里的灰度字段与发布记录，绝不动主版本指针。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="resourceVersion">资源版本号。</param>
		/// <param name="grayRatio">灰度比例。</param>
		/// <param name="graySalt">灰度盐值。</param>
		/// <param name="grayWhitelist">灰度白名单。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string PublishGrayVersion(BuildEnvironmentDefinition env, string platform, string appVersion,
		                                         string resourceVersion, int grayRatio, string graySalt, string grayWhitelist)
		{
			string historyPath     = null;
			string previousHistory = null;
			if (env.BundleUploadMode == EBundleUploadMode.LocalDirectory)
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

				historyPath     = Path.Combine(target, VERSIONS_FILE);
				previousHistory = File.Exists(historyPath) ? File.ReadAllText(historyPath) : null;
				var historyError = WriteVersionHistory(historyPath, resourceVersion, appVersion, PUBLISH_STATUS_GRAY, grayRatio, graySalt);
				if (!string.IsNullOrEmpty(historyError)) return historyError;
			}

			var configError = PublishRemoteUpdateConfig(env, platform, appVersion, resourceVersion, grayRatio, graySalt, grayWhitelist);
			if (!string.IsNullOrEmpty(configError))
			{
				// 配置写入失败时回滚发布记录，保持记录与线上一致。
				if (historyPath != null) RestoreVersionHistory(historyPath, previousHistory);
				return configError;
			}

			FuLogger.LogInfo($"灰度发布完成：{resourceVersion}（{grayRatio}%）");
			return RunPurgeCommand(env, platform, appVersion);
		}

		/// <summary>
		/// 禁用发布：只记录状态，不改主指针与灰度配置；停止灰度请发布 gray 且 ratio=0。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="resourceVersion">资源版本号。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string RecordDisabledVersion(BuildEnvironmentDefinition env, string platform, string appVersion,
		                                             string resourceVersion)
		{
			if (env.BundleUploadMode != EBundleUploadMode.LocalDirectory)
			{
				FuLogger.LogInfo($"禁用版本 {resourceVersion}：外部命令模式没有本地 versions.json，仅构建侧记录。");
				return null;
			}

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

			var historyError = WriteVersionHistory(Path.Combine(target, VERSIONS_FILE), resourceVersion, appVersion,
				PUBLISH_STATUS_DISABLED, 0, string.Empty);
			return historyError;
		}

		/// <summary>
		/// 把分号/逗号/换行分隔的白名单拆成数组。
		/// </summary>
		/// <param name="value">白名单字符串。</param>
		/// <returns>设备 ID 数组。</returns>
		private static string[] SplitWhitelist(string value)
		{
			if (string.IsNullOrEmpty(value)) return Array.Empty<string>();
			var parts = value.Replace('，', ';').Replace(',', ';').Replace('\r', ';').Replace('\n', ';').Split(';');
			var list  = new List<string>();
			for (var i = 0; i < parts.Length; i++)
			{
				var item = parts[i].Trim();
				if (item.Length > 0) list.Add(item);
			}

			return list.ToArray();
		}

	}
}

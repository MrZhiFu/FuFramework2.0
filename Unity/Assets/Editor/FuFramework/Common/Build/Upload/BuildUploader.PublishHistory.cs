using System;
using System.Collections.Generic;
using System.IO;
using AOT.Framework.Core.Log;
using Newtonsoft.Json;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public static partial class BuildUploader
	{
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

			/// <summary>
			/// 发布状态（release / gray / disabled）。
			/// </summary>
			[JsonProperty("status")] public string Status { get; set; } = PUBLISH_STATUS_RELEASE;

			/// <summary>
			/// 灰度比例（0-100）。
			/// </summary>
			[JsonProperty("grayRatio")] public int GrayRatio { get; set; }

			/// <summary>
			/// 灰度盐值。
			/// </summary>
			[JsonProperty("graySalt")] public string GraySalt { get; set; } = string.Empty;
		}

		/// <summary>
		/// 写入/更新发布记录 versions.json（同版本覆盖，保留历史）。
		/// </summary>
		/// <param name="path">versions.json 路径。</param>
		/// <param name="version">资源版本号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="status">发布状态。</param>
		/// <param name="grayRatio">灰度比例。</param>
		/// <param name="graySalt">灰度盐值。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string WriteVersionHistory(string path, string version, string appVersion, string status,
		                                          int grayRatio, string graySalt)
		{
			var records = LoadVersionHistory(path);
			var now     = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

			var replaced = false;
			for (var i = 0; i < records.Count; i++)
			{
				if (!string.Equals(records[i].Version, version, StringComparison.Ordinal)) continue;
				records[i] = new VersionHistoryRecord
				{
					Version = version, PublishedAt = now, AppVersion = appVersion, Status = status,
					GrayRatio = grayRatio, GraySalt = graySalt ?? string.Empty,
				};
				replaced = true;
				break;
			}

			if (!replaced)
			{
				records.Add(new VersionHistoryRecord
				{
					Version = version, PublishedAt = now, AppVersion = appVersion, Status = status,
					GrayRatio = grayRatio, GraySalt = graySalt ?? string.Empty,
				});
			}

			try
			{
				File.WriteAllText(path, JsonConvert.SerializeObject(records, Formatting.Indented));
				return null;
			}
			catch (Exception e)
			{
				return $"写发布版本记录失败：{path}（{e.Message}）";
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
		/// 发布记录写入失败时恢复到发布前的文件内容。
		/// </summary>
		/// <param name="path">versions.json 路径。</param>
		/// <param name="previousContent">发布前内容；null 表示文件原本不存在。</param>
		private static void RestoreVersionHistory(string path, string previousContent)
		{
			try
			{
				if (previousContent == null)
				{
					if (File.Exists(path)) File.Delete(path);
					return;
				}

				File.WriteAllText(path, previousContent);
			}
			catch (Exception e)
			{
				FuLogger.LogWarning($"恢复发布版本记录失败：{path}（{e.Message}）");
			}
		}
	}
}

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
		/// 回读校验本次上传的文件：数量、长度逐项比对，清单与哈希文件再比对 SHA-256。
		/// </summary>
		/// <param name="target">目标目录。</param>
		/// <param name="files">源文件列表。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string VerifyUploadedFiles(string target, List<string> files)
		{
			for (var i = 0; i < files.Count; i++)
			{
				var source      = files[i];
				var destination = Path.Combine(target, Path.GetFileName(source));
				if (!File.Exists(destination))
					return $"上传校验失败：目标文件缺失 {destination}";

				var sourceLength      = new FileInfo(source).Length;
				var destinationLength = new FileInfo(destination).Length;
				if (sourceLength != destinationLength)
					return $"上传校验失败：文件长度不一致 {destination}（本地 {sourceLength}，目标 {destinationLength}）";

				if (!IsManifestOrHashFile(source)) continue;
				var sourceHash      = BuildHashUtility.GetSha256(source);
				var destinationHash = BuildHashUtility.GetSha256(destination);
				if (!string.Equals(sourceHash, destinationHash, StringComparison.OrdinalIgnoreCase))
					return $"上传校验失败：文件哈希不一致 {destination}";
			}

			return null;
		}

		/// <summary>
		/// 判断是否资源清单或清单哈希文件（这两类必须逐字节校验）。
		/// </summary>
		/// <param name="path">文件路径。</param>
		/// <returns>是否清单/哈希文件。</returns>
		private static bool IsManifestOrHashFile(string path)
		{
			var name = Path.GetFileName(path);
			if (!name.StartsWith(PACKAGE_NAME + "_", StringComparison.Ordinal)) return false;
			return name.EndsWith(".bytes", StringComparison.OrdinalIgnoreCase) ||
			       name.EndsWith(".hash", StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// 发布成功后执行 CDN 清理命令（仅外部命令上传模式且模板非空）。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string RunPurgeCommand(BuildEnvironmentDefinition env, string platform, string appVersion)
		{
			if (env.BundleUploadMode != EBundleUploadMode.ExternalCommand) return null;
			if (string.IsNullOrEmpty(env.BundlePurgeCommand)) return null;

			// 清理命令只认 {platform}/{version}/{app}；{file}/{source}/{target} 传空，避免误用文件级占位符。
			var error = RunExternalCommand(env.BundlePurgeCommand, string.Empty, string.Empty, platform, platform, appVersion);
			if (!string.IsNullOrEmpty(error)) return $"发布后 CDN 清理失败：{error}";

			FuLogger.LogInfo($"发布后 CDN 清理完成：{env.BundlePurgeCommand}");
			return null;
		}
	}
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using AOT.Framework.Core.Log;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public static partial class BuildUploader
	{
		/// <summary>
		/// 每条外部上传命令的超时时间（毫秒）。
		/// </summary>
		private const int UPLOAD_TIMEOUT_MILLISECONDS = 30 * 60 * 1000;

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

			// 复制完成后再读回校验：网络盘/同步盘可能部分落盘，不能只信复制调用没抛异常。
			var verifyError = VerifyUploadedFiles(target, files);
			if (!string.IsNullOrEmpty(verifyError)) return verifyError;

			FuLogger.LogInfo($"资源上传完成（本地目录）：{files.Count} 个文件 → {target}（已回读校验）");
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

			FuLogger.LogInfo($"资源上传完成（外部命令）：{files.Count} 个文件。");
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
		/// 执行一次外部命令，避免命令和工具输出中的凭据进入日志及构建记录。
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
			try
			{
				var command = ApplyPlaceholders(template, file, source, target, platform, appVersion);
				if (string.IsNullOrEmpty(command)) return "外部上传命令为空。";

				ProcessStartInfo startInfo;
				if (Application.platform == RuntimePlatform.WindowsEditor)
				{
					startInfo = new ProcessStartInfo("cmd.exe", "/c " + command);
				}
				else
				{
					startInfo = new ProcessStartInfo("/bin/sh");
					startInfo.ArgumentList.Add("-c");
					startInfo.ArgumentList.Add(command);
				}

				startInfo.UseShellExecute        = false;
				startInfo.RedirectStandardOutput = true;
				startInfo.RedirectStandardError  = true;
				startInfo.CreateNoWindow         = true;
				startInfo.WorkingDirectory       = BuildStateStore.ProjectRoot;

				var result = ExternalProcessRunner.Run(startInfo, UPLOAD_TIMEOUT_MILLISECONDS, ExternalProcessRunner.EOutputMode.Discard);
				if (result.Status == ExternalProcessRunner.EStatus.TimedOut)
					return $"外部上传命令超时，请核对远端实际状态。{result.ErrorMessage}";
				if (result.Status != ExternalProcessRunner.EStatus.Completed)
					return $"外部上传命令执行失败：{result.ErrorMessage}";
				if (result.ExitCode != 0) return $"外部上传命令失败（退出码 {result.ExitCode}）。";

				return null;
			}
			catch (Exception e)
			{
				return $"外部上传命令执行异常（错误码 0x{e.HResult:X8}）。";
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

	}
}

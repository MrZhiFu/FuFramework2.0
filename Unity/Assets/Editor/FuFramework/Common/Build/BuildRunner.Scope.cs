using System;
using System.IO;
using UnityEditor;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public static partial class BuildRunner
	{
		/// <summary>
		/// 判断订单范围是否等于期望值（大小写不敏感）。
		/// </summary>
		/// <param name="scope">订单中的范围。</param>
		/// <param name="expected">期望的范围常量。</param>
		/// <returns>是否相等。</returns>
		private static bool IsScope(string scope, string expected)
		{
			return string.Equals(scope, expected, StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// 把步骤标记为不适用（本次构建范围不产出该步骤）；已完成的步骤不改写。
		/// </summary>
		/// <param name="state">构建状态。</param>
		/// <param name="name">步骤名称。</param>
		private static void MarkSkipped(BuildState state, string name)
		{
			var step = state.FindStep(name);
			if (step == null)
			{
				step = new BuildStepState { Name = name };
				state.Steps.Add(step);
			}

			if (step.Status == BuildStepStatus.Done) return;
			step.Status  = BuildStepStatus.Skipped;
			step.Message = string.Empty;
		}

		/// <summary>
		/// 把订单锁定的构建号写入 PlayerSettings（Android versionCode / iOS buildNumber）。
		/// </summary>
		/// <param name="target">目标平台。</param>
		/// <param name="buildNumber">锁定的构建号（大于 0）。</param>
		private static void ApplyBuildNumber(BuildTarget target, int buildNumber)
		{
			if (target == BuildTarget.Android) PlayerSettings.Android.bundleVersionCode = buildNumber;
			if (target == BuildTarget.iOS) PlayerSettings.iOS.buildNumber = buildNumber.ToString();
		}

		/// <summary>
		/// 资源步骤实现：按范围选拷贝选项，记录产物路径；PkgOnly 删除 CDN 版本目录。
		/// </summary>
		/// <param name="state">构建状态。</param>
		/// <param name="isResOnly">是否只出资源。</param>
		/// <param name="isPkgOnly">是否只出包。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string BuildResourceStep(BuildState state, bool isResOnly, bool isPkgOnly)
		{
			var copyOption = isResOnly
				? YooAsset.Editor.EBundledCopyOption.None
				: YooAsset.Editor.EBundledCopyOption.ClearAndCopyAll;
			var succeeded = BuildProductHelper.BuildResourceBundleWithVersion(out var version,
				out var outputDirectory, copyOption);
			if (!succeeded) return "资源包构建失败";

			state.Artifacts["resourceVersion"] = version;
			if (isPkgOnly)
			{
				// PkgOnly 只出安装包：删除 CDN 版本目录（保留 OutputCache），删除失败即步骤失败。
				try
				{
					if (Directory.Exists(outputDirectory)) Directory.Delete(outputDirectory, true);
				}
				catch (Exception e)
				{
					return $"删除资源目录失败：{outputDirectory}（{e.Message}）";
				}
			}
			else
			{
				state.Artifacts["resourcePath"] = outputDirectory;
			}

			return null;
		}

		/// <summary>
		/// 计算构建产物的完整路径。
		/// </summary>
		/// <param name="request">构建订单。</param>
		/// <param name="platform">平台定义。</param>
		/// <param name="applicationId">本次渠道生效的包名。</param>
		/// <returns>产物路径。</returns>
		private static string BuildPlayerPath(BuildRequest request, BuildPlatformDefinition platform, string applicationId)
		{
			var root = string.IsNullOrEmpty(request.OutputRoot) ? "Builds" : request.OutputRoot;
			var rootFull = Path.IsPathRooted(root) ? root : Path.Combine(BuildStateStore.ProjectRoot, root);
			var version = string.IsNullOrEmpty(request.Version) ? PlayerSettings.bundleVersion : request.Version;
			var stamp   = DateTime.Now.ToString("yyyy-MM-dd-HHmmss");
			var directory = Path.Combine(rootFull, SanitizePathSegment(platform.PlatformId),
				SanitizePathSegment(request.Scope), SanitizePathSegment(request.Variant),
				SanitizePathSegment(applicationId), SanitizePathSegment(version), stamp);

			switch (platform.OutputKind)
			{
				case EBuildOutputKind.Apk: return $"{directory}.apk";
				case EBuildOutputKind.Aab: return $"{directory}.aab";
				case EBuildOutputKind.Exe: return Path.Combine(directory, $"{PlayerSettings.productName}.exe");
				case EBuildOutputKind.Directory:
				default: return directory;
			}
		}
	}
}

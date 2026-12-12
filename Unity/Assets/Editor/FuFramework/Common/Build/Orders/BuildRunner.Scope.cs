using System;
using System.Collections.Generic;
using System.IO;
using AOT.Framework.Core.Log;
using UnityEditor;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public static partial class BuildRunner
	{
		/// <summary>
		/// EmptyPkg 空包的哨兵 tag：项目内任何收集组都不得使用，否则空包会重新带上资源。
		/// </summary>
		private const string EMPTY_PKG_BUNDLE_TAG = BuildProductHelper.EMPTY_PKG_BUNDLE_TAG;

		/// <summary>
		/// 判断请求范围是否等于期望值（大小写不敏感）。
		/// </summary>
		/// <param name="scope">请求中的范围。</param>
		/// <param name="expected">期望的范围常量。</param>
		/// <returns>是否相等。</returns>
		private static bool IsScope(string scope, string expected)
		{
			return string.Equals(scope, expected, StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// 规范化首包标签串：逗号/中文逗号统一为分号，去掉空白项；没有有效标签时返回 null。
		/// </summary>
		/// <param name="value">原始标签串。</param>
		/// <returns>分号分隔的标签串；空输入或无有效项时返回 null。</returns>
		private static string NormalizeTags(string value)
		{
			if (string.IsNullOrEmpty(value)) return null;

			var parts = value.Replace('，', ';').Replace(',', ';').Split(';');
			var tags  = new List<string>();
			for (var i = 0; i < parts.Length; i++)
			{
				var tag = parts[i].Trim();
				if (tag.Length > 0) tags.Add(tag);
			}

			return tags.Count == 0 ? null : string.Join(";", tags);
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
		/// 把请求锁定的构建号写入 PlayerSettings（Android versionCode / iOS buildNumber）。
		/// </summary>
		/// <param name="target">目标平台。</param>
		/// <param name="buildNumber">锁定的构建号（大于 0）。</param>
		private static void ApplyBuildNumber(BuildTarget target, int buildNumber)
		{
			if (target == BuildTarget.Android) PlayerSettings.Android.bundleVersionCode = buildNumber;
			if (target == BuildTarget.iOS) PlayerSettings.iOS.buildNumber = buildNumber.ToString();
		}

		/// <summary>
		/// 把渠道宏与构建范围宏合并成一份列表；重复项由符号合并逻辑统一去重。
		/// </summary>
		/// <param name="channelDefines">渠道显式宏。</param>
		/// <param name="scope">构建范围。</param>
		/// <returns>合并后的宏列表。</returns>
		private static IReadOnlyList<string> BuildScopeDefines(IReadOnlyList<string> channelDefines, string scope)
		{
			var result = new List<string>();
			if (channelDefines != null)
			{
				for (var i = 0; i < channelDefines.Count; i++) result.Add(channelDefines[i]);
			}

			if (IsScope(scope, BuildRequest.SCOPE_EMPTY_PKG)) result.Add(BuildProductHelper.EMPTY_PKG_DEFINE);
			// PkgAndRes 内置完整首包同时接 CDN 热更：注入宏让 GameSetting 在设备上走 HostPlay。
			if (IsScope(scope, BuildRequest.SCOPE_PKG_AND_RES)) result.Add(BuildProductHelper.PKG_AND_RES_DEFINE);
			return result;
		}

		/// <summary>
		/// 资源步骤实现：按范围选拷贝选项，记录产物路径；PkgOnly 删除 CDN 版本目录，EmptyPkg 保留并记录。
		/// </summary>
		/// <param name="state">构建状态。</param>
		/// <param name="isResOnly">是否只出资源。</param>
		/// <param name="isPkgOnly">是否只出包。</param>
		/// <param name="isEmptyPkg">是否 EmptyPkg 空包。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string BuildResourceStep(BuildState state, BuildPlatformDefinition platform,
		                                        bool isResOnly, bool isPkgOnly, bool isEmptyPkg)
		{
			// 部分首包：只有 PkgAndRes（内置部分资源 + HostPlay 热更）支持按标签裁剪首包。
			var isPkgAndRes  = IsScope(state.Request?.Scope, BuildRequest.SCOPE_PKG_AND_RES);
			var wantsPartial = isPkgAndRes && state.Request != null && state.Request.FirstPackagePartial;
			if (!isPkgAndRes && state.Request != null &&
			    (state.Request.FirstPackagePartial || !string.IsNullOrEmpty(state.Request.FirstPackageTags)))
				return "首包内容只支持 PkgAndRes；其他范围缺的资源无法热更或首包为空，请改选 PkgAndRes。";

			var firstPackageTags = wantsPartial ? NormalizeTags(state.Request.FirstPackageTags) : null;
			if (wantsPartial && string.IsNullOrEmpty(firstPackageTags))
				return "PkgAndRes 选择了「部分首包」，但首包标签为空；请填写收集组 tag（分号分隔，如 core）。";

			// 标签拼写错误会让首包实际为空；打空包前也要确认哨兵标签没被收集器占用。
			if (wantsPartial && !BuildProductHelper.TryValidateFirstPackageTags(firstPackageTags, out var tagError))
				return tagError;
			if (isEmptyPkg && !BuildProductHelper.TryValidateEmptyPkgSentinel(out var sentinelError))
				return sentinelError;

			// ClearAndCopyByTags 会清空首包目录、拷版本/清单/hash，只拷命中 tag 的 bundle。
			// 哨兵 tag 无任何收集组使用，因此不会拷入 bundle，随后生成的 BuiltinCatalog.Entries 为空。
			// 严禁把 __EMPTY_PKG__ 用作任何收集组的 tag，否则空包会重新带上资源。
			var copyOption = isResOnly
				? YooAsset.Editor.EBundledCopyOption.None
				: isEmptyPkg
					? YooAsset.Editor.EBundledCopyOption.ClearAndCopyByTags
					: string.IsNullOrEmpty(firstPackageTags)
						? YooAsset.Editor.EBundledCopyOption.ClearAndCopyAll
						: YooAsset.Editor.EBundledCopyOption.ClearAndCopyByTags;
			var copyParams = isEmptyPkg ? EMPTY_PKG_BUNDLE_TAG : firstPackageTags;
			var succeeded = BuildProductHelper.BuildResourceBundleWithVersion(out var version,
				out var outputDirectory, copyOption, copyParams, platform.EncryptResources);
			if (!succeeded) return "资源包构建失败";

			if (!string.IsNullOrEmpty(firstPackageTags))
				FuLogger.LogInfo($"PkgAndRes 部分首包：只内置标签 {firstPackageTags} 命中的 bundle，其余资源由 CDN 热更。");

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
				// ResOnly 缺省不更新本地首包（StreamingAssets 保持上一版），明确提示避免误以为已刷新。
				if (isResOnly)
				{
					FuLogger.LogInfo($"ResOnly：本次只产出 CDN 资源目录 {outputDirectory}，未更新本地首包 StreamingAssets；下次出安装包时会自动刷新。");
				}
			}

			return null;
		}

		/// <summary>
		/// 计算构建产物的完整路径。
		/// </summary>
		/// <param name="request">构建请求。</param>
		/// <param name="platform">平台定义。</param>
		/// <param name="applicationId">本次渠道生效的包名。</param>
		/// <param name="outputKind">本次生效的产物形态（Apk / Aab / Exe / Directory）。</param>
		/// <returns>产物路径。</returns>
		private static string BuildPlayerPath(BuildRequest request, BuildPlatformDefinition platform, string applicationId, string outputKind)
		{
			var root = string.IsNullOrEmpty(request.OutputRoot) ? "Builds" : request.OutputRoot;
			var rootFull = Path.IsPathRooted(root) ? root : Path.Combine(BuildStateStore.ProjectRoot, root);
			var version = string.IsNullOrEmpty(request.Version) ? PlayerSettings.bundleVersion : request.Version;
			var stamp   = DateTime.Now.ToString("yyyy-MM-dd-HHmmss");
			var directory = Path.Combine(rootFull, SanitizePathSegment(platform.PlatformId),
				SanitizePathSegment(request.Scope), SanitizePathSegment(request.Variant),
				SanitizePathSegment(applicationId), SanitizePathSegment(version), stamp);

			if (string.Equals(outputKind, nameof(EBuildOutputKind.Apk), StringComparison.OrdinalIgnoreCase))
				return $"{directory}.apk";
			if (string.Equals(outputKind, nameof(EBuildOutputKind.Aab), StringComparison.OrdinalIgnoreCase))
				return $"{directory}.aab";
			if (string.Equals(outputKind, nameof(EBuildOutputKind.Exe), StringComparison.OrdinalIgnoreCase))
				return Path.Combine(directory, $"{PlayerSettings.productName}.exe");
			return directory;
		}

		/// <summary>
		/// AOT 补充元数据步骤：新鲜时跳过；缺失或比当前代码旧时自动执行 HybridCLR/Generate/All 重新生成。
		/// </summary>
		/// <param name="target">目标平台。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string RunAotStep(BuildTarget target)
		{
			var check = BuildAotChecker.Check(target);
			if (check == null) return null;

			FuLogger.LogInfo($"AOT 补充元数据需要更新：{check}。开始自动重新生成……");
			return BuildAotChecker.Generate(target);
		}

		/// <summary>
		/// 上传步骤：把本次资源目录的 bundle 与清单上传到环境配置的目标。
		/// </summary>
		/// <param name="state">构建状态。</param>
		/// <param name="platformId">平台编号。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string RunUploadStep(BuildState state, string platformId)
		{
			var environment = BuildBaseConfig.EnsureBaseConfig().FindEnvironment(state.Request.EnvironmentId);
			if (environment == null) return $"构建数据中不存在环境：{state.Request.EnvironmentId}";
			if (!state.Artifacts.TryGetValue("resourcePath", out var resourcePath) || string.IsNullOrEmpty(resourcePath))
				return "缺少资源产物路径，无法上传";
			return BuildUploader.UploadResourceDirectory(environment, platformId, ResolveAppVersion(state), resourcePath);
		}

		/// <summary>
		/// 发布步骤：把本次资源目录的版本指针（线上版本号，即 DefaultPackage.version）上传到目标。
		/// </summary>
		/// <param name="state">构建状态。</param>
		/// <param name="platformId">平台编号。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string RunPublishStep(BuildState state, string platformId)
		{
			var environment = BuildBaseConfig.EnsureBaseConfig().FindEnvironment(state.Request.EnvironmentId);
			if (environment == null) return $"构建数据中不存在环境：{state.Request.EnvironmentId}";
			if (!state.Artifacts.TryGetValue("resourcePath", out var resourcePath) || string.IsNullOrEmpty(resourcePath))
				return "缺少资源产物路径，无法发布";
			return BuildUploader.PublishVersion(environment, platformId, ResolveAppVersion(state), resourcePath,
				state.Request.PublishStatus, state.Request.GrayRatio, state.Request.GraySalt, state.Request.GrayWhitelist);
		}

		/// <summary>
		/// 解析本次用于上传/发布分目录的 App 版本号：优先构建快照，其次请求值，最后 PlayerSettings。
		/// </summary>
		/// <param name="state">构建状态。</param>
		/// <returns>App 版本号。</returns>
		private static string ResolveAppVersion(BuildState state)
		{
			if (state.Artifacts.TryGetValue("appVersion", out var appVersion) && !string.IsNullOrEmpty(appVersion))
				return appVersion;
			if (!string.IsNullOrEmpty(state.Request.Version)) return state.Request.Version;
			return PlayerSettings.bundleVersion;
		}
	}
}

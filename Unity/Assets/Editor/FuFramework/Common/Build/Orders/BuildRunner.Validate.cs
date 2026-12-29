using System;
using System.Collections.Generic;
using UnityEditor;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public static partial class BuildRunner
	{
		/// <summary>
		/// 校验请求与目录数据。
		/// </summary>
		/// <param name="request">构建请求。</param>
		/// <param name="platform">平台定义。</param>
		/// <param name="environment">环境定义。</param>
		/// <param name="channel">渠道定义。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否通过。</returns>
		private static bool ValidateRequest(BuildRequest request, out BuildPlatformDefinition platform,
		                                    out BuildEnvironmentDefinition environment, out BuildChannelDefinition channel,
		                                    out string error)
		{
			platform    = null;
			environment = null;
			channel     = null;
			error       = null;

			if (!IsScope(request.Scope, BuildRequest.SCOPE_PKG_ONLY) &&
			    !IsScope(request.Scope, BuildRequest.SCOPE_PKG_AND_RES) &&
			    !IsScope(request.Scope, BuildRequest.SCOPE_RES_ONLY) &&
			    !IsScope(request.Scope, BuildRequest.SCOPE_EMPTY_PKG))
			{
				error = $"不支持的构建范围：{request.Scope}（支持 PkgOnly / PkgAndRes / ResOnly / EmptyPkg）";
				return false;
			}

			if (request.BuildNumber < 0)
			{
				error = $"buildNumber 不能为负数：{request.BuildNumber}";
				return false;
			}

			var mode = BuildModeConfig.EnsureModeConfig().FindMode(request.Variant);
			if (mode == null)
			{
				error = $"构建配置中不存在模式：{request.Variant}（内置 dev / release，或构建模式配置窗口的自定义模式）。";
				return false;
			}

			if (string.IsNullOrEmpty(request.EnvironmentId))
			{
				error = "构建请求缺少 environmentId。";
				return false;
			}

			var catalog = BuildBaseConfig.EnsureBaseConfig();
			platform = catalog.FindPlatform(request.Platform);
			if (platform == null)
			{
				error = $"构建数据中不存在平台：{request.Platform}";
				return false;
			}

			if (!TryValidateOutputKind(platform.BuildTarget, request.OutputKind, out var outputKindError))
			{
				error = outputKindError;
				return false;
			}

			channel = catalog.FindChannel(request.ChannelId);
			if (channel == null)
			{
				error = $"构建数据中不存在渠道：{request.ChannelId}";
				return false;
			}

			if (channel.ValidPlatforms.Count > 0 && !ContainsPlatform(channel.ValidPlatforms, platform.PlatformId))
			{
				error = $"渠道 {channel.ChannelId} 不允许平台 {platform.PlatformId}";
				return false;
			}

			environment = catalog.FindEnvironment(request.EnvironmentId);
			if (environment == null)
			{
				error = $"构建数据中不存在环境：{request.EnvironmentId}";
				return false;
			}

			if (CountEnvironments(catalog, request.EnvironmentId) > 1)
			{
				error = $"环境编号 {request.EnvironmentId} 重复，请在构建基础配置中改为唯一编号。";
				return false;
			}

			if (string.IsNullOrEmpty(environment.CdnRoot))
			{
				error = $"环境 {environment.EnvironmentId} 缺少资源 CDN 根地址。";
				return false;
			}

			if (!IsScope(request.Scope, BuildRequest.SCOPE_RES_ONLY) &&
			    !BuildEnvironmentConfigWriter.TryGetGatewayRoot(environment, mode.Development, out _, out error))
				return false;

			// 资源加密：平台开启后必须能从环境变量读到合法密钥，避免构建到一半才失败。
			if (platform.EncryptResources &&
			    !catalog.TryGetResourceEncryptionKey(out _, out _, out var encryptionKeyError))
			{
				error = $"平台 {platform.PlatformId} 已启用资源加密，但{encryptionKeyError}";
				return false;
			}

			if (platform.EncryptSaves &&
			    !catalog.TryGetSaveEncryptionKey(out _, out var saveEncryptionKeyError))
			{
				error = $"平台 {platform.PlatformId} 已启用存档加密，但{saveEncryptionKeyError}";
				return false;
			}

			if (request.Publish && !BuildUploader.IsValidPublishStatus(request.PublishStatus))
			{
				error = $"发布状态 {request.PublishStatus} 无效（支持 release / gray / disabled）。";
				return false;
			}

			if (request.Publish && string.Equals(request.PublishStatus, BuildUploader.PUBLISH_STATUS_GRAY, StringComparison.OrdinalIgnoreCase))
			{
				if (request.GrayRatio < 0 || request.GrayRatio > 100)
				{
					error = $"灰度比例必须在 0-100 之间，当前：{request.GrayRatio}";
					return false;
				}

				if (request.GrayRatio > 0 && string.IsNullOrEmpty(request.GraySalt))
				{
					error = "灰度比例大于 0 时必须填写 graySalt，保证同一设备每次分桶一致。";
					return false;
				}
			}

			// 发布隐含需要上传：发布只是在上传后把版本指针（线上版本号）切过去。
			if (request.Publish && !request.Upload)
			{
				error = "publish 需要同时勾选 upload（发布是在上传之后更新版本指针，即线上版本号）。";
				return false;
			}

			// PkgOnly 构建会删除资源目录，此时上传/发布必然失败，直接拦下。
			if ((request.Upload || request.Publish) && IsScope(request.Scope, BuildRequest.SCOPE_PKG_ONLY))
			{
				error = "PkgOnly 会删除资源目录，不能同时上传/发布；请改选 PkgAndRes 或 ResOnly。";
				return false;
			}

			if ((request.Upload || request.Publish) && environment.BundleUploadMode == EBundleUploadMode.None)
			{
				error = $"环境 {environment.EnvironmentId} 未配置上传方式（BundleUploadMode=None），请到构建基础配置中设置上传方式与目标。";
				return false;
			}

			if ((request.Upload || request.Publish) && environment.BundleUploadMode != EBundleUploadMode.None &&
			    string.IsNullOrWhiteSpace(environment.BundleUploadTarget))
			{
				error = $"环境 {environment.EnvironmentId} 的上传目标为空，请到构建基础配置中设置 BundleUploadTarget。";
				return false;
			}

			// 包名一致性：收集器必须包含运行时/构建统一使用的包名，避免包名多处维护后断链。
			if (!BuildProductHelper.TryValidatePackageConfiguration(out error)) return false;

			return true;
		}

		/// <summary>
		/// 解析本次构建的产物形态：请求显式值优先；为空时用平台定义中的默认产物形态。
		/// </summary>
		/// <param name="request">构建请求。</param>
		/// <param name="platform">平台定义。</param>
		/// <returns>产物形态名称（Apk / Aab / Exe / Directory）。</returns>
		private static string ResolveOutputKind(BuildRequest request, BuildPlatformDefinition platform)
		{
			var explicitKind = request.OutputKind?.Trim();
			return !string.IsNullOrEmpty(explicitKind) ? explicitKind : platform.OutputKind.ToString();
		}

		/// <summary>
		/// 校验请求显式产物形态与平台匹配；为空表示跟随默认。
		/// </summary>
		/// <param name="target">Unity 构建目标。</param>
		/// <param name="outputKind">请求中的产物形态。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否通过。</returns>
		private static bool TryValidateOutputKind(BuildTarget target, string outputKind, out string error)
		{
			error = null;
			var value = outputKind?.Trim();
			if (string.IsNullOrEmpty(value)) return true;

			if (target == BuildTarget.Android)
			{
				if (string.Equals(value, nameof(EBuildOutputKind.Apk), StringComparison.OrdinalIgnoreCase) ||
				    string.Equals(value, nameof(EBuildOutputKind.Aab), StringComparison.OrdinalIgnoreCase))
					return true;

				error = $"Android 产物形态只支持 Apk / Aab，当前：{outputKind}";
				return false;
			}

			if (target == BuildTarget.StandaloneWindows64)
			{
				if (string.Equals(value, nameof(EBuildOutputKind.Exe), StringComparison.OrdinalIgnoreCase)) return true;
				error = $"Windows 产物形态只支持 Exe，当前：{outputKind}";
				return false;
			}

			if (string.Equals(value, nameof(EBuildOutputKind.Directory), StringComparison.OrdinalIgnoreCase)) return true;
			error = $"{target} 的产物形态只支持 Directory，当前：{outputKind}";
			return false;
		}

		/// <summary>
		/// 统计构建数据中与环境编号同名的环境数量。
		/// </summary>
		/// <param name="catalog">构建数据。</param>
		/// <param name="environmentId">环境编号。</param>
		/// <returns>数量。</returns>
		private static int CountEnvironments(BuildBaseConfig catalog, string environmentId)
		{
			var count = 0;
			var environments = catalog.Environments;
			for (var i = 0; i < environments.Count; i++)
			{
				if (string.Equals(environments[i].EnvironmentId, environmentId, StringComparison.OrdinalIgnoreCase))
					count++;
			}

			return count;
		}

		/// <summary>
		/// 判断渠道是否允许某平台。
		/// </summary>
		/// <param name="validPlatforms">允许的平台列表。</param>
		/// <param name="platformId">平台编号。</param>
		/// <returns>是否允许。</returns>
		private static bool ContainsPlatform(System.Collections.Generic.IReadOnlyList<string> validPlatforms, string platformId)
		{
			for (var i = 0; i < validPlatforms.Count; i++)
			{
				if (string.Equals(validPlatforms[i], platformId, StringComparison.OrdinalIgnoreCase)) return true;
			}

			return false;
		}

		/// <summary>
		/// 把渠道宏列表拼成分号串（manifest 记录用）。
		/// </summary>
		/// <param name="defines">渠道宏列表。</param>
		/// <returns>分号串；空列表返回空串。</returns>
		private static string JoinDefines(System.Collections.Generic.IReadOnlyList<string> defines)
		{
			if (defines == null || defines.Count == 0) return string.Empty;
			var builder = new System.Text.StringBuilder();
			for (var i = 0; i < defines.Count; i++)
			{
				if (string.IsNullOrEmpty(defines[i])) continue;
				if (builder.Length > 0) builder.Append(';');
				builder.Append(defines[i]);
			}

			return builder.ToString();
		}

	}
}

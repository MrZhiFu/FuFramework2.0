using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public sealed partial class BuildWindow
	{
		/// <summary>
		/// 按当前参数校验请求，把错误填进 <see cref="m_errors"/>。
		/// </summary>
		private void CollectErrors()
		{
			m_errors.Clear();

			if (m_baseConfig == null)
			{
				m_errors.Add("构建数据资产未加载。");
				return;
			}

			var platform = m_baseConfig.FindPlatform(m_request.Platform);
			if (platform == null) m_errors.Add($"构建数据中不存在平台：{m_request.Platform}");

			var channel = m_baseConfig.FindChannel(m_request.ChannelId);
			if (channel == null)
				m_errors.Add($"构建数据中不存在渠道：{m_request.ChannelId}");
			else if (platform != null && !IsChannelValidForPlatform(channel, platform))
				m_errors.Add($"渠道 {channel.ChannelId} 不允许平台 {platform.PlatformId}。");

			var environment = m_baseConfig.FindEnvironment(m_request.EnvironmentId);
			if (environment == null)
				m_errors.Add($"构建数据中不存在环境：{m_request.EnvironmentId}");
			else if (string.IsNullOrEmpty(environment.CdnRoot))
				m_errors.Add($"环境 {environment.EnvironmentId} 缺少资源 CDN 根地址。");

			if (!IsValidScope(m_request.Scope)) m_errors.Add($"构建范围不合法：{m_request.Scope}。");
			var mode = m_modeConfig?.FindMode(m_request.Variant);
			if (mode == null)
				m_errors.Add($"构建模式不存在：{m_request.Variant}（请在构建模式配置中检查）。");

			if (environment != null && mode != null &&
			    !string.Equals(m_request.Scope, BuildRequest.SCOPE_RES_ONLY, StringComparison.OrdinalIgnoreCase) &&
			    !BuildEnvironmentConfigWriter.TryGetGatewayRoot(environment, mode.Development, out _, out var gatewayError))
				m_errors.Add(gatewayError);

			// 环境编号重复时按编号查找只会命中第一个，构建请求指向不确定。
			if (environment != null && CountEnvironments(environment.EnvironmentId) > 1)
				m_errors.Add($"环境编号 {environment.EnvironmentId} 重复，请在构建基础配置中改为唯一编号。");
			if (platform != null && platform.EncryptResources &&
			    !m_baseConfig.TryGetResourceEncryptionKey(out _, out _, out var encryptionError))
				m_errors.Add($"平台 {platform.PlatformId} 已启用资源加密，但{encryptionError}");
			if (platform != null && platform.EncryptSaves &&
			    !m_baseConfig.TryGetSaveEncryptionKey(out _, out var saveEncryptionError))
				m_errors.Add($"平台 {platform.PlatformId} 已启用存档加密，但{saveEncryptionError}");
			if (platform != null && !IsOutputKindAllowed(platform.BuildTarget, m_request.OutputKind))
				m_errors.Add($"产物形态与平台不匹配：{m_request.OutputKind} / {platform.BuildTarget}。");
			if (m_request.BuildNumber < 0) m_errors.Add($"构建号不能为负数：{m_request.BuildNumber}。");
			if (string.IsNullOrEmpty(m_request.OutputRoot)) m_errors.Add("输出根目录不能为空。");

			// 上传/发布的前置校验：与 BuildRunner.ValidateRequest 保持一致，避免绿色按钮放行后被管线拒绝。
			if (m_request.Publish && !m_request.Upload)
				m_errors.Add("「上传后发布」需要先勾选「构建后上传资源」。");
			if ((m_request.Upload || m_request.Publish) &&
			    string.Equals(m_request.Scope, BuildRequest.SCOPE_PKG_ONLY, StringComparison.OrdinalIgnoreCase))
				m_errors.Add("PkgOnly 会删除资源目录，不能同时上传/发布。");
			if ((m_request.Upload || m_request.Publish) && environment != null &&
			    environment.BundleUploadMode == EBundleUploadMode.None)
				m_errors.Add($"环境 {environment.EnvironmentId} 未配置上传方式（BundleUploadMode=None）。");
			if ((m_request.Upload || m_request.Publish) && environment != null &&
			    environment.BundleUploadMode != EBundleUploadMode.None &&
			    string.IsNullOrWhiteSpace(environment.BundleUploadTarget))
				m_errors.Add($"环境 {environment.EnvironmentId} 的上传目标为空，请到构建基础配置中填写。");

			if (m_request.Publish && string.Equals(m_request.PublishStatus, BuildUploader.PUBLISH_STATUS_GRAY, StringComparison.OrdinalIgnoreCase))
			{
				if (m_request.GrayRatio < 0 || m_request.GrayRatio > 100)
					m_errors.Add($"灰度比例必须在 0-100 之间，当前：{m_request.GrayRatio}");
				else if (m_request.GrayRatio > 0 && string.IsNullOrEmpty(m_request.GraySalt))
					m_errors.Add("灰度比例大于 0 时必须填写 graySalt。");
			}

			// 首包内容：只有 PkgAndRes 支持「部分首包」；选部分必须填标签，避免误出空首包。
			var isPkgAndRes = string.Equals(m_request.Scope, BuildRequest.SCOPE_PKG_AND_RES, StringComparison.OrdinalIgnoreCase);
			if (!isPkgAndRes && (m_request.FirstPackagePartial || !string.IsNullOrEmpty(m_request.FirstPackageTags)))
				m_errors.Add("首包内容（全量/部分）只支持 PkgAndRes。");
			else if (isPkgAndRes && m_request.FirstPackagePartial &&
			         string.IsNullOrWhiteSpace(m_request.FirstPackageTags))
				m_errors.Add("PkgAndRes 选择了「部分首包」，请填写首包标签（分号分隔，如 core）。");

			if (!string.IsNullOrEmpty(m_packageConfigError)) m_errors.Add(m_packageConfigError);
		}

		/// <summary>
		/// 统计指定环境编号在构建数据中出现的次数。
		/// </summary>
		/// <param name="environmentId">环境编号。</param>
		/// <returns>出现次数。</returns>
		private int CountEnvironments(string environmentId)
		{
			var count = 0;
			var list  = m_baseConfig.Environments;
			for (var i = 0; i < list.Count; i++)
			{
				if (string.Equals(list[i].EnvironmentId, environmentId, StringComparison.Ordinal)) count++;
			}

			return count;
		}

	}
}

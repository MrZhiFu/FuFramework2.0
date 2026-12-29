using System;
using AOT.Launch.Encryption;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.ModuleSetting.Runtime
{
	/// <summary>
	/// 启动期环境配置（构建期生成，AOT 在 YooAsset 初始化前经 Resources 加载）：
	/// 资源 CDN 根地址、网关入口、环境编号、下载调参及加密配置。
	/// </summary>
	public sealed class EnvironmentConfig : ScriptableObject
	{
		/// <summary>
		/// 资源 CDN 根地址。
		/// </summary>
		[SerializeField] private string m_cdnRoot = string.Empty;

		/// <summary>
		/// 网关根地址，区服列表和入场票据均从此入口获取。
		/// </summary>
		[SerializeField] private string m_gatewayRoot = string.Empty;

		/// <summary>
		/// 当前服务器分类（local / test / pre / production）。
		/// </summary>
		[SerializeField] private string m_activeCategory = string.Empty;

		/// <summary>
		/// 资源下载最大并发数量（构建期按平台烘焙）。
		/// </summary>
		[SerializeField] private int m_downloadingMaxNum = GameSetting.DEFAULT_DOWNLOADING_MAX_NUM;

		/// <summary>
		/// 资源下载失败重试次数（构建期按平台烘焙）。
		/// </summary>
		[SerializeField] private int m_failedTryAgainNum = GameSetting.DEFAULT_FAILED_TRY_AGAIN_NUM;

		/// <summary>
		/// YooAsset 异步系统每帧最大时间切片（毫秒，构建期按平台烘焙）。
		/// </summary>
		[SerializeField] private int m_asyncSystemMaxSlicePerFrame = GameSetting.DEFAULT_ASYNC_SYSTEM_MAX_SLICE_PER_FRAME;

		/// <summary>
		/// 资源加密算法（构建期按平台烘焙）。
		/// </summary>
		[SerializeField] private EResourceEncryptionAlgorithm m_resourceEncryptionAlgorithm;

		/// <summary>
		/// 资源加密密钥（Base64，构建期烘焙；随客户端下发，属混淆级防护）。
		/// </summary>
		[SerializeField] private string m_resourceEncryptionKey = string.Empty;

		/// <summary>
		/// 本地存档加密密钥（构建期烘焙；为空表示不加密；随客户端下发，属混淆级防护）。
		/// </summary>
		[SerializeField] private string m_saveEncryptionKey = string.Empty;

		/// <summary>
		/// 资源 CDN 根地址。
		/// </summary>
		public string CdnRoot => m_cdnRoot;

		/// <summary>
		/// 当前环境的网关根地址。
		/// </summary>
		public string GatewayRoot => m_gatewayRoot;

		/// <summary>
		/// 当前服务器分类。
		/// </summary>
		public string ActiveCategory => m_activeCategory;

		/// <summary>
		/// 资源下载最大并发数量。
		/// </summary>
		public int DownloadingMaxNum => m_downloadingMaxNum;

		/// <summary>
		/// 资源下载失败重试次数。
		/// </summary>
		public int FailedTryAgainNum => m_failedTryAgainNum;

		/// <summary>
		/// YooAsset 异步系统每帧最大时间切片（毫秒）。
		/// </summary>
		public int AsyncSystemMaxSlicePerFrame => m_asyncSystemMaxSlicePerFrame;

		/// <summary>
		/// 资源加密算法。
		/// </summary>
		public EResourceEncryptionAlgorithm ResourceEncryptionAlgorithm => m_resourceEncryptionAlgorithm;

		/// <summary>
		/// 资源加密密钥（Base64）。
		/// </summary>
		public string ResourceEncryptionKey => m_resourceEncryptionKey;

		/// <summary>
		/// 本地存档加密密钥；为空表示不加密。
		/// </summary>
		public string SaveEncryptionKey => m_saveEncryptionKey;

		/// <summary>
		/// 构建和运行时共用同一套入口检查，防止提交账号时使用了错误的地址。
		/// </summary>
		/// <param name="value">网关根地址，不含接口路径或凭证。</param>
		/// <param name="category">构建环境编号。</param>
		/// <param name="development">是否为编辑器或开发构建。</param>
		/// <param name="root">规范化后的根地址，不含末尾斜杠。</param>
		/// <returns>入口是否适用于当前环境。</returns>
		public static bool TryNormalizeGatewayRoot(string value, string category, bool development, out string root)
		{
			root = null;
			if (string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(value)) return false;
			var input = value.Trim();
			if (!Uri.TryCreate(input, UriKind.Absolute, out var uri) || !uri.IsWellFormedOriginalString() ||
			    uri.Scheme is not ("http" or "https") || uri.Host.Length == 0 || uri.Port <= 0 ||
			    uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
			    uri.AbsolutePath != "/" || input.IndexOf('@') >= 0)
				return false;

			// Uri 会折叠 /./ 和 /../，仍需确认用户输入的原文只有根路径。
			var pathStart = input.IndexOf('/', uri.Scheme.Length + Uri.SchemeDelimiter.Length);
			if (pathStart >= 0 && pathStart != input.Length - 1) return false;

			if ((!development || string.Equals(category.Trim(), "production", StringComparison.OrdinalIgnoreCase)) &&
			    (uri.Scheme != Uri.UriSchemeHttps || uri.IsLoopback)) return false;

			root = uri.GetLeftPart(UriPartial.Authority);
			return true;
		}

		/// <summary>
		/// 构建期写入当前环境配置。
		/// </summary>
		/// <param name="cdnRoot">资源 CDN 根地址。</param>
		/// <param name="gatewayRoot">网关根地址。</param>
		/// <param name="activeCategory">当前环境编号。</param>
		/// <param name="downloadingMaxNum">资源下载最大并发数量。</param>
		/// <param name="failedTryAgainNum">资源下载失败重试次数。</param>
		/// <param name="asyncSystemMaxSlicePerFrame">异步系统每帧最大时间切片（毫秒）。</param>
		/// <param name="resourceEncryptionAlgorithm">资源加密算法。</param>
		/// <param name="resourceEncryptionKey">资源加密密钥（Base64）。</param>
		/// <param name="saveEncryptionKey">本地存档加密密钥；为空表示不加密。</param>
		public void Configure(string cdnRoot, string gatewayRoot, string activeCategory,
		                      int downloadingMaxNum, int failedTryAgainNum, int asyncSystemMaxSlicePerFrame,
		                      EResourceEncryptionAlgorithm resourceEncryptionAlgorithm, string resourceEncryptionKey,
		                      string saveEncryptionKey)
		{
			m_cdnRoot                       = cdnRoot ?? string.Empty;
			m_gatewayRoot                   = gatewayRoot ?? string.Empty;
			m_activeCategory                = activeCategory ?? string.Empty;
			m_downloadingMaxNum             = downloadingMaxNum;
			m_failedTryAgainNum             = failedTryAgainNum;
			m_asyncSystemMaxSlicePerFrame   = asyncSystemMaxSlicePerFrame;
			m_resourceEncryptionAlgorithm   = resourceEncryptionAlgorithm;
			m_resourceEncryptionKey         = resourceEncryptionKey ?? string.Empty;
			m_saveEncryptionKey             = saveEncryptionKey ?? string.Empty;
		}
	}
}

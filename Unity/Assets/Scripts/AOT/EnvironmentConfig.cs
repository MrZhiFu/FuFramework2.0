using AOT.Launch.Encryption;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.ModuleSetting.Runtime
{
	/// <summary>
	/// 运行期选服策略。
	/// </summary>
	public enum EBuildSelectionPolicy
	{
		/// <summary>
		/// 构建期固定一台服务器。
		/// </summary>
		Fixed,

		/// <summary>
		/// 包内带服务器列表，运行期可选。
		/// </summary>
		RuntimeSelectable,
	}

	/// <summary>
	/// 启动期环境配置（构建期生成，AOT 在 YooAsset 初始化前经 Resources 加载）：
	/// 资源 CDN 根地址、当前服务器分类、选服策略、下载调参、资源/存档加密配置。
	/// 服务器列表在 Hotfix 的 TbServer 表中，按当前分类过滤。
	/// </summary>
	public sealed class EnvironmentConfig : ScriptableObject
	{
		/// <summary>
		/// 资源 CDN 根地址。
		/// </summary>
		[SerializeField] private string m_cdnRoot = string.Empty;

		/// <summary>
		/// 当前服务器分类（local / test / pre / production）。
		/// </summary>
		[SerializeField] private string m_activeCategory = string.Empty;

		/// <summary>
		/// 选服策略。
		/// </summary>
		[SerializeField] private EBuildSelectionPolicy m_selectionPolicy;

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
		/// 当前服务器分类。
		/// </summary>
		public string ActiveCategory => m_activeCategory;

		/// <summary>
		/// 选服策略。
		/// </summary>
		public EBuildSelectionPolicy SelectionPolicy => m_selectionPolicy;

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
		/// 构建期写入当前环境配置。
		/// </summary>
		/// <param name="cdnRoot">资源 CDN 根地址。</param>
		/// <param name="activeCategory">当前服务器分类。</param>
		/// <param name="selectionPolicy">选服策略。</param>
		/// <param name="downloadingMaxNum">资源下载最大并发数量。</param>
		/// <param name="failedTryAgainNum">资源下载失败重试次数。</param>
		/// <param name="asyncSystemMaxSlicePerFrame">异步系统每帧最大时间切片（毫秒）。</param>
		/// <param name="resourceEncryptionAlgorithm">资源加密算法。</param>
		/// <param name="resourceEncryptionKey">资源加密密钥（Base64）。</param>
		/// <param name="saveEncryptionKey">本地存档加密密钥；为空表示不加密。</param>
		public void Configure(string cdnRoot, string activeCategory, EBuildSelectionPolicy selectionPolicy,
		                      int downloadingMaxNum, int failedTryAgainNum, int asyncSystemMaxSlicePerFrame,
		                      EResourceEncryptionAlgorithm resourceEncryptionAlgorithm, string resourceEncryptionKey,
		                      string saveEncryptionKey)
		{
			m_cdnRoot                       = cdnRoot ?? string.Empty;
			m_activeCategory                = activeCategory ?? string.Empty;
			m_selectionPolicy               = selectionPolicy;
			m_downloadingMaxNum             = downloadingMaxNum;
			m_failedTryAgainNum             = failedTryAgainNum;
			m_asyncSystemMaxSlicePerFrame   = asyncSystemMaxSlicePerFrame;
			m_resourceEncryptionAlgorithm   = resourceEncryptionAlgorithm;
			m_resourceEncryptionKey         = resourceEncryptionKey ?? string.Empty;
			m_saveEncryptionKey             = saveEncryptionKey ?? string.Empty;
		}
	}
}

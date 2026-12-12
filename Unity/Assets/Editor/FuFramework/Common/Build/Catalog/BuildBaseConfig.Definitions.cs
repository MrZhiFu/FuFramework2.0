using System;
using System.Collections.Generic;
using AOT.Framework.ModuleSetting.Runtime;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产物形态。
	/// </summary>
	public enum EBuildOutputKind
	{
		/// <summary>
		/// Android APK。
		/// </summary>
		Apk,

		/// <summary>
		/// Android AAB。
		/// </summary>
		Aab,

		/// <summary>
		/// Windows 可执行文件。
		/// </summary>
		Exe,

		/// <summary>
		/// 目录产物（WebGL / Xcode 工程等）。
		/// </summary>
		Directory,
	}

	/// <summary>
	/// 上传方式：环境维度决定资源目录如何上传。
	/// </summary>
	public enum EBundleUploadMode
	{
		/// <summary>
		/// 不上传（环境未配置上传通道）。
		/// </summary>
		None,

		/// <summary>
		/// 复制到本地目录（本地/挂载盘/网盘同步目录）。
		/// </summary>
		LocalDirectory,

		/// <summary>
		/// 执行外部命令（如 scp / rclone），命令模板里用占位符拼出具体参数。
		/// </summary>
		ExternalCommand,
	}

	/// <summary>
	/// 环境定义：资源 CDN、选服策略等构建期环境信息。服务器列表由 Luban 的 TbServer 表维护。
	/// </summary>
	[Serializable]
	public sealed class BuildEnvironmentDefinition
	{
		/// <summary>
		/// 环境编号（test / pre / production）。
		/// </summary>
		[Tooltip("环境编号，填英文标识（如 test / pre / production）；构建时按它选环境")]
		[SerializeField] private string m_environmentId = string.Empty;

		/// <summary>
		/// 环境显示名。
		/// </summary>
		[Tooltip("环境显示名，填中文名（如 测试环境），仅用于窗口展示")]
		[SerializeField] private string m_displayName = string.Empty;

		/// <summary>
		/// 资源 CDN 根地址。
		/// </summary>
		[Tooltip("资源 CDN 根地址，填完整 URL 且以 / 结尾（如 http://127.0.0.1:8080/CDN/）")]
		[SerializeField] private string m_cdnRoot = string.Empty;

		/// <summary>
		/// 选服策略。
		/// </summary>
		[Tooltip("选服策略，下拉选择：固定服务器，或运行期让玩家选")]
		[SerializeField] private EBuildSelectionPolicy m_selectionPolicy;

		/// <summary>
		/// 上传方式：None 不上传 / LocalDirectory 复制到本地目录 / ExternalCommand 执行外部命令。
		/// </summary>
		[Tooltip("上传方式，下拉选择：不上传 / 本地目录 / 外部命令(远程CDN)")]
		[SerializeField] private EBundleUploadMode m_bundleUploadMode;

		/// <summary>
		/// 上传目标：本地模式为目标目录路径；外部命令模式为命令模板（支持 {file}/{source}/{target}/{platform}/{version}/{app} 占位符）。
		/// </summary>
		[Tooltip("本地目录：填目标根目录（如 D:/cdn）；外部命令：填命令模板（如 ossutil cp \"{file}\" oss://bucket/CDN/{target}/）")]
		[SerializeField] private string m_bundleUploadTarget = string.Empty;

		/// <summary>
		/// 发布时写入 RemoteUpdateConfig.json 的强制更新开关。
		/// </summary>
		[Tooltip("发布时写入更新配置：true=强制更新（弹公告并跳 App 下载页）")]
		[SerializeField] private bool m_forceUpdate;

		/// <summary>
		/// 发布时写入 RemoteUpdateConfig.json 的是否显示更新提示。
		/// </summary>
		[Tooltip("发布时写入更新配置：需要下载新资源时是否弹「发现新版本」确认框；自动化验收环境建议关闭")]
		[SerializeField] private bool m_showUpdateTips = true;

		/// <summary>
		/// 发布时写入 RemoteUpdateConfig.json 的更新公告文本。
		/// </summary>
		[Tooltip("发布时写入更新配置：强更或更新提示里显示的公告文本")]
		[SerializeField] private string m_updateAnnouncement = string.Empty;

		/// <summary>
		/// 发布时写入 RemoteUpdateConfig.json 的 App 下载地址。
		/// </summary>
		[Tooltip("发布时写入更新配置：强更时打开的安装包下载页地址（可留空）")]
		[SerializeField] private string m_appDownloadUrl = string.Empty;

		/// <summary>
		/// 创建一个空的环境定义（供 Unity 序列化使用）。
		/// </summary>
		public BuildEnvironmentDefinition() { }

		/// <summary>
		/// 创建环境定义。
		/// </summary>
		/// <param name="environmentId">环境编号。</param>
		/// <param name="displayName">显示名。</param>
		/// <param name="cdnRoot">CDN 根地址。</param>
		/// <param name="selectionPolicy">选服策略。</param>
		/// <param name="bundleUploadMode">上传方式（默认不上传）。</param>
		/// <param name="bundleUploadTarget">上传目标（本地目录或外部命令模板，默认空）。</param>
		/// <param name="forceUpdate">发布时写入更新配置的强制更新开关。</param>
		/// <param name="showUpdateTips">发布时写入更新配置的是否显示更新提示。</param>
		/// <param name="updateAnnouncement">发布时写入更新配置的更新公告。</param>
		/// <param name="appDownloadUrl">发布时写入更新配置的 App 下载地址。</param>
		public BuildEnvironmentDefinition(string environmentId, string displayName, string cdnRoot,
		                                  EBuildSelectionPolicy selectionPolicy,
		                                  EBundleUploadMode bundleUploadMode = EBundleUploadMode.None,
		                                  string bundleUploadTarget = "",
		                                  bool forceUpdate = false,
		                                  bool showUpdateTips = true,
		                                  string updateAnnouncement = "",
		                                  string appDownloadUrl = "")
		{
			m_environmentId   = environmentId;
			m_displayName     = displayName;
			m_cdnRoot         = cdnRoot;
			m_selectionPolicy = selectionPolicy;
			m_bundleUploadMode      = bundleUploadMode;
			m_bundleUploadTarget    = bundleUploadTarget ?? string.Empty;
			m_forceUpdate           = forceUpdate;
			m_showUpdateTips        = showUpdateTips;
			m_updateAnnouncement    = updateAnnouncement ?? string.Empty;
			m_appDownloadUrl        = appDownloadUrl ?? string.Empty;
		}

		/// <summary>
		/// 环境编号。
		/// </summary>
		public string EnvironmentId => m_environmentId;

		/// <summary>
		/// 环境显示名。
		/// </summary>
		public string DisplayName => m_displayName;

		/// <summary>
		/// 资源 CDN 根地址。
		/// </summary>
		public string CdnRoot => m_cdnRoot;

		/// <summary>
		/// 选服策略。
		/// </summary>
		public EBuildSelectionPolicy SelectionPolicy => m_selectionPolicy;

		/// <summary>
		/// 上传方式。
		/// </summary>
		public EBundleUploadMode BundleUploadMode => m_bundleUploadMode;

		/// <summary>
		/// 上传目标（本地目录或外部命令模板）。
		/// </summary>
		public string BundleUploadTarget => m_bundleUploadTarget;

		/// <summary>
		/// 发布时写入更新配置的强制更新开关。
		/// </summary>
		public bool ForceUpdate => m_forceUpdate;

		/// <summary>
		/// 发布时写入更新配置的是否显示更新提示。
		/// </summary>
		public bool ShowUpdateTips => m_showUpdateTips;

		/// <summary>
		/// 发布时写入更新配置的更新公告。
		/// </summary>
		public string UpdateAnnouncement => m_updateAnnouncement;

		/// <summary>
		/// 发布时写入更新配置的 App 下载地址。
		/// </summary>
		public string AppDownloadUrl => m_appDownloadUrl;
	}

	/// <summary>
	/// 渠道定义：分发入口、包身份与渠道 SDK。
	/// </summary>
	[Serializable]
	public sealed class BuildChannelDefinition
	{
		/// <summary>
		/// 渠道编号（全链路唯一）。
		/// </summary>
		[Tooltip("渠道编号，自动生成、全链路唯一；0 是 default 渠道（不能删除）")]
		[SerializeField] private int m_channelId;

		/// <summary>
		/// 渠道名（允许重名）。
		/// </summary>
		[Tooltip("渠道名，填英文标识（如 default / huawei），允许重名，仅用于区分")]
		[SerializeField] private string m_channelName = string.Empty;

		/// <summary>
		/// 包名；为空表示沿用 PlayerSettings。
		/// </summary>
		[Tooltip("Android 包名，填 com.xxx.yyy（如 com.example.game）；留空沿用 PlayerSettings")]
		[SerializeField] private string m_applicationId = string.Empty;

		/// <summary>
		/// 应用名；为空表示沿用 PlayerSettings。
		/// </summary>
		[Tooltip("应用显示名，填游戏名（如 MyGame）；留空沿用 PlayerSettings")]
		[SerializeField] private string m_productName = string.Empty;

		/// <summary>
		/// 图标资源路径；为空表示沿用 PlayerSettings。
		/// </summary>
		[Tooltip("渠道图标资源路径，填 Assets/... 下的图片路径（也可用上方图标选择器）；留空沿用 PlayerSettings")]
		[SerializeField] private string m_iconPath = string.Empty;

		/// <summary>
		/// 签名配置编号。
		/// </summary>
		[Tooltip("签名档案，下拉选择已有档案；留空使用 default 渠道的签名档案")]
		[SerializeField] private string m_signingProfileId = string.Empty;

		/// <summary>
		/// 渠道 SDK 压缩包清单（相对仓库根，绝对路径也支持）。
		/// 逐个解压到 Assets/Plugins/Android/ChannelSDK/，同名文件后者覆盖前者。
		/// </summary>
		[Tooltip("渠道 SDK 压缩包清单，填相对仓库根的路径（如 Tools/ChannelSdk/TestSdk/huawei-test.zip），每行一个；构建时解压注入，结束自动回滚")]
		[SerializeField] private List<string> m_sdkPackages = new();

		/// <summary>
		/// 与 m_sdkPackages 同序的期望 SHA-256（小写十六进制）；对应项为空表示该包未锁定。
		/// 构建预检与注入前按此比对实际文件哈希，不符即失败。
		/// </summary>
		[Tooltip("与 SDK 清单同序的 SHA-256（十六进制），可用下方按钮自动计算；对应项留空表示不校验")]
		[SerializeField] private List<string> m_sdkPackageHashes = new();

		/// <summary>
		/// 该渠道允许的平台编号。
		/// </summary>
		[Tooltip("勾选该渠道允许的平台；全不勾表示不限平台")]
		[SerializeField] private List<string> m_validPlatforms = new();

		/// <summary>
		/// 该渠道显式附加的脚本宏（如 CHANNEL_HUAWEI），与变体宏合并后生效。
		/// </summary>
		[Tooltip("该渠道额外的脚本宏，填宏名（如 CHANNEL_HUAWEI），每行一个")]
		[SerializeField] private List<string> m_defines = new();

		/// <summary>
		/// 创建一个空的渠道定义（供 Unity 序列化使用）。
		/// </summary>
		public BuildChannelDefinition() { }

		/// <summary>
		/// 创建渠道定义。
		/// </summary>
		/// <param name="channelId">渠道编号。</param>
		/// <param name="channelName">渠道名。</param>
		/// <param name="applicationId">包名。</param>
		/// <param name="productName">应用名。</param>
		/// <param name="iconPath">图标路径。</param>
		/// <param name="signingProfileId">签名配置编号。</param>
		/// <param name="sdkPackages">SDK 来源清单。</param>
		/// <param name="validPlatforms">允许的平台编号。</param>
		/// <param name="defines">渠道显式脚本宏。</param>
		/// <param name="sdkPackageHashes">与 SDK 来源清单同序的期望 SHA-256；null 表示不锁定。</param>
		public BuildChannelDefinition(int channelId, string channelName, string applicationId, string productName,
		                              string iconPath, string signingProfileId,
		                              IReadOnlyList<string> sdkPackages, IReadOnlyList<string> validPlatforms,
		                              IReadOnlyList<string> defines, IReadOnlyList<string> sdkPackageHashes = null)
		{
			m_channelId        = channelId;
			m_channelName      = channelName;
			m_applicationId    = applicationId;
			m_productName      = productName;
			m_iconPath         = iconPath;
			m_signingProfileId = signingProfileId;
			m_sdkPackages      = CopyList(sdkPackages);
			m_sdkPackageHashes = CopyList(sdkPackageHashes);
			m_validPlatforms   = CopyList(validPlatforms);
			m_defines          = CopyList(defines);
		}

		/// <summary>
		/// 渠道编号。
		/// </summary>
		public int ChannelId => m_channelId;

		/// <summary>
		/// 渠道名。
		/// </summary>
		public string ChannelName => m_channelName;

		/// <summary>
		/// 包名。
		/// </summary>
		public string ApplicationId => m_applicationId;

		/// <summary>
		/// 应用名。
		/// </summary>
		public string ProductName => m_productName;

		/// <summary>
		/// 图标路径。
		/// </summary>
		public string IconPath => m_iconPath;

		/// <summary>
		/// 签名配置编号。
		/// </summary>
		public string SigningProfileId => m_signingProfileId;

		/// <summary>
		/// SDK 来源清单。
		/// </summary>
		public IReadOnlyList<string> SdkPackages => m_sdkPackages;

		/// <summary>
		/// 与 SDK 来源清单同序的期望 SHA-256；对应项为空表示未锁定。
		/// </summary>
		public IReadOnlyList<string> SdkPackageHashes => m_sdkPackageHashes;

		/// <summary>
		/// 允许的平台编号。
		/// </summary>
		public IReadOnlyList<string> ValidPlatforms => m_validPlatforms;

		/// <summary>
		/// 渠道显式脚本宏。
		/// </summary>
		public IReadOnlyList<string> Defines => m_defines;

		/// <summary>
		/// 复制字符串列表，避免外部修改配置资产内部列表。
		/// </summary>
		/// <param name="source">源列表。</param>
		/// <returns>新的列表。</returns>
		private static List<string> CopyList(IReadOnlyList<string> source)
		{
			var result = new List<string>();
			if (source == null) return result;
			for (var i = 0; i < source.Count; i++)
			{
				result.Add(source[i]);
			}

			return result;
		}
	}

	/// <summary>
	/// 平台定义：Unity 构建目标与产物形态。
	/// </summary>
	[Serializable]
	public sealed class BuildPlatformDefinition
	{
		/// <summary>
		/// 平台编号（由 Build Target 自动生成，与运行时 PlatformName 一致；窗口内只读）。
		/// </summary>
		[Tooltip("平台编号由 Build Target 自动生成，必须与运行时 PlatformName 一致（Android/iOS/Windows/WebGL/MacOs），不可手改")]
		[SerializeField] private string m_platformId = string.Empty;

		/// <summary>
		/// Unity 构建目标。
		/// </summary>
		[Tooltip("Unity 构建目标，下拉选择要打包到的平台")]
		[SerializeField] private BuildTarget m_buildTarget;

		/// <summary>
		/// 产物形态。
		/// </summary>
		[Tooltip("该平台默认产物形态，下拉选择 APK / AAB / Exe / 目录")]
		[SerializeField] private EBuildOutputKind m_outputKind;

		/// <summary>
		/// 平台适配器名称（里程碑 1 仅记录）。
		/// </summary>
		[Tooltip("平台适配器标识（预留字段，当前构建流程不读取）：用于区分同一 BuildTarget 下的不同打包方式。典型场景：WebGL 目标可对应 WebGL（普通网页）、WeChat（微信小游戏）、Douyin（抖音小游戏），三者都走 BuildTarget.WebGL，但需要不同的小游戏转换流程；接入转换后按此字段选择适配器。")]
		[SerializeField] private string m_adapter = string.Empty;

		/// <summary>
		/// 资源下载最大并发数量（构建期按平台烘焙进启动配置）。
		/// </summary>
		[Tooltip("资源下载最大并发数量（>=1）；构建时按所选平台烘焙进StreamingAssets中的启动配置(EnvironmentConfig)。建议：Android/iOS 8~10，Windows 10~16，WebGL/微信/抖音 3~6")]
		[Min(1)]
		[SerializeField] private int m_downloadingMaxNum = GameSetting.DEFAULT_DOWNLOADING_MAX_NUM;

		/// <summary>
		/// 资源下载失败重试次数（构建期按平台烘焙进启动配置）。
		/// </summary>
		[Tooltip("资源下载失败重试次数（>=0）；构建时按所选平台烘焙进StreamingAssets中的启动配置(EnvironmentConfig)。建议：各平台 3（弱网小游戏可 3~5，不宜过高）")]
		[Min(0)]
		[SerializeField] private int m_failedTryAgainNum = GameSetting.DEFAULT_FAILED_TRY_AGAIN_NUM;

		/// <summary>
		/// YooAsset 异步系统每帧最大时间切片（毫秒，构建期按平台烘焙进启动配置）。
		/// </summary>
		[Tooltip("异步系统每帧最大时间切片（毫秒，>=10；YooAsset 最小切片为 10ms）；构建时按所选平台烘焙进StreamingAssets中的启动配置(EnvironmentConfig)。建议：Android/iOS 16~30，Windows 30~50，WebGL/微信/抖音 10~16")]
		[Min(10)]
		[SerializeField] private int m_asyncSystemMaxSlicePerFrame = GameSetting.DEFAULT_ASYNC_SYSTEM_MAX_SLICE_PER_FRAME;

		/// <summary>
		/// 创建一个空的平台定义（供 Unity 序列化使用）。
		/// </summary>
		public BuildPlatformDefinition() { }

		/// <summary>
		/// 创建平台定义。
		/// </summary>
		/// <param name="platformId">平台编号。</param>
		/// <param name="buildTarget">Unity 构建目标。</param>
		/// <param name="outputKind">产物形态。</param>
		/// <param name="adapter">适配器名称。</param>
		public BuildPlatformDefinition(string platformId, BuildTarget buildTarget, EBuildOutputKind outputKind, string adapter)
		{
			m_platformId  = platformId;
			m_buildTarget = buildTarget;
			m_outputKind = outputKind;
			m_adapter    = adapter;
		}

		/// <summary>
		/// 平台编号。
		/// </summary>
		public string PlatformId => m_platformId;

		/// <summary>
		/// Unity 构建目标。
		/// </summary>
		public BuildTarget BuildTarget => m_buildTarget;

		/// <summary>
		/// 产物形态。
		/// </summary>
		public EBuildOutputKind OutputKind => m_outputKind;

		/// <summary>
		/// 适配器名称。
		/// </summary>
		public string Adapter => m_adapter;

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
	}
}

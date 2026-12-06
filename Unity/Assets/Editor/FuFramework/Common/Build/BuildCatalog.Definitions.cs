using System;
using System.Collections.Generic;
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
	/// 服务器定义：环境里的一台具体游戏世界。
	/// </summary>
	[Serializable]
	public sealed class BuildServerDefinition
	{
		/// <summary>
		/// 服务器编号。
		/// </summary>
		[SerializeField] private int m_id;

		/// <summary>
		/// 服务器显示名。
		/// </summary>
		[SerializeField] private string m_name = string.Empty;

		/// <summary>
		/// 服务器地址。
		/// </summary>
		[SerializeField] private string m_serverUrl = string.Empty;

		/// <summary>
		/// 创建一个空的服务器定义（供 Unity 序列化使用）。
		/// </summary>
		public BuildServerDefinition() { }

		/// <summary>
		/// 创建服务器定义。
		/// </summary>
		/// <param name="id">服务器编号。</param>
		/// <param name="name">显示名。</param>
		/// <param name="serverUrl">服务器地址。</param>
		public BuildServerDefinition(int id, string name, string serverUrl)
		{
			m_id        = id;
			m_name      = name;
			m_serverUrl = serverUrl;
		}

		/// <summary>
		/// 服务器编号。
		/// </summary>
		public int Id => m_id;

		/// <summary>
		/// 服务器显示名。
		/// </summary>
		public string Name => m_name;

		/// <summary>
		/// 服务器地址。
		/// </summary>
		public string ServerUrl => m_serverUrl;
	}

	/// <summary>
	/// 环境定义：一整套基础设施（服务器列表 + CDN + 配置 + 网关）。
	/// </summary>
	[Serializable]
	public sealed class BuildEnvironmentDefinition
	{
		/// <summary>
		/// 环境编号（test / pre / production）。
		/// </summary>
		[SerializeField] private string m_environmentId = string.Empty;

		/// <summary>
		/// 环境显示名。
		/// </summary>
		[SerializeField] private string m_displayName = string.Empty;

		/// <summary>
		/// 资源 CDN 根地址。
		/// </summary>
		[SerializeField] private string m_cdnRoot = string.Empty;

		/// <summary>
		/// 选服策略。
		/// </summary>
		[SerializeField] private EBuildSelectionPolicy m_selectionPolicy;

		/// <summary>
		/// 默认服务器编号。
		/// </summary>
		[SerializeField] private int m_defaultServerId;

		/// <summary>
		/// 登录网关编号（0 表示未配置）。
		/// </summary>
		[SerializeField] private int m_gatewayId;

		/// <summary>
		/// 该环境对应的 GameSettingConfig 资产路径（可为空）。
		/// </summary>
		[SerializeField] private string m_gameSettingConfigPath = string.Empty;

		/// <summary>
		/// 服务器列表。
		/// </summary>
		[SerializeField] private List<BuildServerDefinition> m_servers = new();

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
		/// <param name="defaultServerId">默认服务器编号。</param>
		/// <param name="gatewayId">登录网关编号。</param>
		/// <param name="gameSettingConfigPath">GameSettingConfig 资产路径。</param>
		/// <param name="servers">服务器列表。</param>
		public BuildEnvironmentDefinition(string environmentId, string displayName, string cdnRoot,
		                                  EBuildSelectionPolicy selectionPolicy, int defaultServerId, int gatewayId,
		                                  string gameSettingConfigPath, IReadOnlyList<BuildServerDefinition> servers)
		{
			m_environmentId         = environmentId;
			m_displayName           = displayName;
			m_cdnRoot               = cdnRoot;
			m_selectionPolicy       = selectionPolicy;
			m_defaultServerId       = defaultServerId;
			m_gatewayId             = gatewayId;
			m_gameSettingConfigPath = gameSettingConfigPath;
			m_servers               = new List<BuildServerDefinition>();
			if (servers == null) return;
			for (var i = 0; i < servers.Count; i++)
			{
				m_servers.Add(servers[i]);
			}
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
		/// 默认服务器编号。
		/// </summary>
		public int DefaultServerId => m_defaultServerId;

		/// <summary>
		/// 登录网关编号。
		/// </summary>
		public int GatewayId => m_gatewayId;

		/// <summary>
		/// GameSettingConfig 资产路径。
		/// </summary>
		public string GameSettingConfigPath => m_gameSettingConfigPath;

		/// <summary>
		/// 服务器列表。
		/// </summary>
		public IReadOnlyList<BuildServerDefinition> Servers => m_servers;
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
		[SerializeField] private int m_channelId;

		/// <summary>
		/// 渠道名（允许重名）。
		/// </summary>
		[SerializeField] private string m_channelName = string.Empty;

		/// <summary>
		/// 包名；为空表示沿用 PlayerSettings。
		/// </summary>
		[SerializeField] private string m_applicationId = string.Empty;

		/// <summary>
		/// 应用名；为空表示沿用 PlayerSettings。
		/// </summary>
		[SerializeField] private string m_productName = string.Empty;

		/// <summary>
		/// 图标资源路径；为空表示沿用 PlayerSettings。
		/// </summary>
		[SerializeField] private string m_iconPath = string.Empty;

		/// <summary>
		/// 签名配置编号。
		/// </summary>
		[SerializeField] private string m_signingProfileId = string.Empty;

		/// <summary>
		/// 该渠道的资源 CDN 子目录。
		/// </summary>
		[SerializeField] private string m_cdnSubdir = string.Empty;

		/// <summary>
		/// 渠道 SDK 压缩包清单（相对仓库根，绝对路径也支持）。
		/// 逐个解压到 Assets/Plugins/Android/ChannelSDK/，同名文件后者覆盖前者。
		/// </summary>
		[SerializeField] private List<string> m_sdkPackages = new();

		/// <summary>
		/// 与 m_sdkPackages 同序的期望 SHA-256（小写十六进制）；对应项为空表示该包未锁定。
		/// 构建预检与注入前按此比对实际文件哈希，不符即失败。
		/// </summary>
		[SerializeField] private List<string> m_sdkPackageHashes = new();

		/// <summary>
		/// 该渠道允许的平台编号。
		/// </summary>
		[SerializeField] private List<string> m_validPlatforms = new();

		/// <summary>
		/// 该渠道显式附加的脚本宏（如 CHANNEL_HUAWEI），与变体宏合并后生效。
		/// </summary>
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
		/// <param name="cdnSubdir">CDN 子目录。</param>
		/// <param name="sdkPackages">SDK 来源清单。</param>
		/// <param name="validPlatforms">允许的平台编号。</param>
		/// <param name="defines">渠道显式脚本宏。</param>
		/// <param name="sdkPackageHashes">与 SDK 来源清单同序的期望 SHA-256；null 表示不锁定。</param>
		public BuildChannelDefinition(int channelId, string channelName, string applicationId, string productName,
		                              string iconPath, string signingProfileId, string cdnSubdir,
		                              IReadOnlyList<string> sdkPackages, IReadOnlyList<string> validPlatforms,
		                              IReadOnlyList<string> defines, IReadOnlyList<string> sdkPackageHashes = null)
		{
			m_channelId        = channelId;
			m_channelName      = channelName;
			m_applicationId    = applicationId;
			m_productName      = productName;
			m_iconPath         = iconPath;
			m_signingProfileId = signingProfileId;
			m_cdnSubdir        = cdnSubdir;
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
		/// CDN 子目录。
		/// </summary>
		public string CdnSubdir => m_cdnSubdir;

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
		/// 平台编号（Android / iOS / WebGL 等）。
		/// </summary>
		[SerializeField] private string m_platformId = string.Empty;

		/// <summary>
		/// Unity 构建目标。
		/// </summary>
		[SerializeField] private BuildTarget m_buildTarget;

		/// <summary>
		/// 产物形态。
		/// </summary>
		[SerializeField] private EBuildOutputKind m_outputKind;

		/// <summary>
		/// 平台适配器名称（里程碑 1 仅记录）。
		/// </summary>
		[SerializeField] private string m_adapter = string.Empty;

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
	}
}

using System;
using System.Collections.Generic;
using System.IO;
using AOT.Framework.Core.Log;
using AOT.Launch.Encryption;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建平台、渠道和环境配置，每个环境独立指定 CDN 和网关。
	/// </summary>
	public sealed class BuildBaseConfig : ScriptableObject
	{
		/// <summary>
		/// 本机工作台的默认网关，仅供编辑器本地环境和初始测试环境使用。
		/// </summary>
		internal const string LOCAL_GATEWAY_ROOT = "http://127.0.0.1:28100";

		/// <summary>
		/// 数据资产路径（相对 Unity 工程根）。
		/// </summary>
		internal const string ASSET_PATH = "Assets/Editor/FuFramework/Common/Build/Data/BuildBaseConfig.asset";

		/// <summary>
		/// 入库测试 SDK（Tools/ChannelSdk/TestSdk/huawei-test.zip）的锁定哈希。
		/// 仅用于「资产缺失时重建默认数据」；仓库内的 BuildBaseConfig.asset 是权威值。
		/// </summary>
		private const string HUAWEI_TEST_SDK_SHA256 = "383a5b6e97fc28460775b1c50e854fddb25cc7c859214954143316ff9c935dbe";

		/// <summary>
		/// 平台列表。
		/// </summary>
		[SerializeField] private List<BuildPlatformDefinition> m_platforms = new();

		/// <summary>
		/// 渠道列表。
		/// </summary>
		[SerializeField] private List<BuildChannelDefinition> m_channels = new();

		/// <summary>
		/// 签名档案列表。
		/// </summary>
		[SerializeField] private List<BuildSigningProfileDefinition> m_signingProfiles = new();

		/// <summary>
		/// 环境列表。
		/// </summary>
		[SerializeField] private List<BuildEnvironmentDefinition> m_environments = new();

		/// <summary>
		/// 资源加密密钥的环境变量名（密钥值不写入资产）。
		/// </summary>
		public const string DEFAULT_RESOURCE_ENCRYPTION_KEY_ENV = "FU_RESOURCE_ENCRYPTION_KEY";

		/// <summary>
		/// 资源加密密钥的环境变量名（密钥值放构建机/CI 环境变量，不写入资产）。
		/// </summary>
		[Tooltip("资源加密密钥的环境变量名；密钥值放在构建机/CI 环境变量里，不写入资产。默认 FU_RESOURCE_ENCRYPTION_KEY")]
		[SerializeField] private string m_resourceEncryptionKeyEnv = DEFAULT_RESOURCE_ENCRYPTION_KEY_ENV;

		/// <summary>
		/// 本地存档加密密钥的环境变量名（密钥值不写入资产）。
		/// </summary>
		public const string DEFAULT_SAVE_ENCRYPTION_KEY_ENV = "FU_SAVE_ENCRYPTION_KEY";

		/// <summary>
		/// 本地存档加密密钥的环境变量名（密钥值放构建机/CI 环境变量，不写入资产）。
		/// </summary>
		[Tooltip("本地存档加密密钥的环境变量名；密钥值放在构建机/CI 环境变量里，不写入资产。默认 FU_SAVE_ENCRYPTION_KEY")]
		[SerializeField] private string m_saveEncryptionKeyEnv = DEFAULT_SAVE_ENCRYPTION_KEY_ENV;

		/// <summary>
		/// 平台列表。
		/// </summary>
		public IReadOnlyList<BuildPlatformDefinition> Platforms => m_platforms;

		/// <summary>
		/// 渠道列表。
		/// </summary>
		public IReadOnlyList<BuildChannelDefinition> Channels => m_channels;

		/// <summary>
		/// 签名档案列表。
		/// </summary>
		public IReadOnlyList<BuildSigningProfileDefinition> SigningProfiles => m_signingProfiles;

		/// <summary>
		/// 环境列表。
		/// </summary>
		public IReadOnlyList<BuildEnvironmentDefinition> Environments => m_environments;

		/// <summary>
		/// 资源加密密钥的环境变量名；未配置时回退默认值。
		/// </summary>
		public string ResourceEncryptionKeyEnv =>
			string.IsNullOrEmpty(m_resourceEncryptionKeyEnv) ? DEFAULT_RESOURCE_ENCRYPTION_KEY_ENV : m_resourceEncryptionKeyEnv;

		/// <summary>
		/// 本地存档加密密钥的环境变量名；未配置时回退默认值。
		/// </summary>
		public string SaveEncryptionKeyEnv =>
			string.IsNullOrEmpty(m_saveEncryptionKeyEnv) ? DEFAULT_SAVE_ENCRYPTION_KEY_ENV : m_saveEncryptionKeyEnv;

		/// <summary>
		/// 从环境变量读取本地存档加密密钥（非空即可；密钥随客户端下发，属混淆级防护）。
		/// </summary>
		/// <param name="key">环境变量中的密钥文本，供烘焙进启动配置。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否读取成功。</returns>
		public bool TryGetSaveEncryptionKey(out string key, out string error)
		{
			key   = null;
			error = null;

			var envName = SaveEncryptionKeyEnv;
			var value   = System.Environment.GetEnvironmentVariable(envName);
			if (string.IsNullOrWhiteSpace(value))
			{
				error = $"环境变量 {envName} 未设置或为空（密钥值放在构建机/CI 环境变量，不写入资产）。";
				return false;
			}

			key = value;
			return true;
		}

		/// <summary>
		/// 从环境变量读取并校验资源加密密钥。
		/// </summary>
		/// <param name="key">解析出的 32 字节密钥。</param>
		/// <param name="keyBase64">环境变量中的 Base64 原文，供烘焙进启动配置。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否读取成功。</returns>
		public bool TryGetResourceEncryptionKey(out byte[] key, out string keyBase64, out string error)
		{
			key       = null;
			keyBase64 = null;
			error     = null;

			var envName = ResourceEncryptionKeyEnv;
			var value   = System.Environment.GetEnvironmentVariable(envName);
			if (string.IsNullOrEmpty(value))
			{
				error = $"环境变量 {envName} 未设置或为空（密钥值放在构建机/CI 环境变量，不写入资产）。";
				return false;
			}

			if (!ResourceEncryption.TryParseKey(value, out key, out error))
			{
				error = $"环境变量 {envName} 的值无效：{error}";
				return false;
			}

			keyBase64 = value;
			return true;
		}

		/// <summary>
		/// 构建数据脚本路径（相对 Unity 工程根），用于创建资产前确认资源库已识别脚本。
		/// </summary>
		private const string SCRIPT_PATH = "Assets/Editor/FuFramework/Common/Build/Catalog/BuildBaseConfig.cs";

		/// <summary>
		/// 查找或创建构建数据资产。
		/// 资产文件存在但暂时读不到时不覆盖重建，避免写出 m_Script 为 0 的坏资产。
		/// </summary>
		/// <returns>构建数据资产（必定非空）。</returns>
		public static BuildBaseConfig EnsureBaseConfig()
		{
			var catalog = AssetDatabase.LoadAssetAtPath<BuildBaseConfig>(ASSET_PATH);
			if (catalog != null) return catalog;

			// 文件在磁盘上但读不到：先重新导入一次；仍失败且脚本已就绪时才按坏资产重建。
			if (File.Exists(ASSET_PATH))
			{
				AssetDatabase.ImportAsset(ASSET_PATH, ImportAssetOptions.ForceUpdate);
				catalog = AssetDatabase.LoadAssetAtPath<BuildBaseConfig>(ASSET_PATH);
				if (catalog != null) return catalog;
			}

			// 资源库尚未识别脚本时 CreateAsset 会把 m_Script 写成 0；此阶段只给内存默认数据，不落盘。
			if (!IsScriptReady())
			{
				FuLogger.LogWarning($"资源库尚未就绪，暂用内存默认构建数据，不写入资产：{ASSET_PATH}");
				return CreateDefaultBaseConfig();
			}

			catalog = CreateDefaultBaseConfig();
			var directory = Path.GetDirectoryName(ASSET_PATH);
			if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);

			AssetDatabase.CreateAsset(catalog, ASSET_PATH);
			AssetDatabase.SaveAssets();
			FuLogger.LogInfo($"已创建构建数据资产：{ASSET_PATH}");
			return catalog;
		}

		/// <summary>
		/// 判断资源库是否已把脚本识别为 <see cref="BuildBaseConfig"/>。
		/// </summary>
		/// <returns>脚本可解析时为 true。</returns>
		private static bool IsScriptReady()
		{
			var script = AssetDatabase.LoadAssetAtPath<MonoScript>(SCRIPT_PATH);
			return script != null && script.GetClass() == typeof(BuildBaseConfig);
		}

		/// <summary>
		/// 生成一份不落盘的默认构建数据。
		/// </summary>
		/// <returns>内存中的默认构建数据。</returns>
		private static BuildBaseConfig CreateDefaultBaseConfig()
		{
			var catalog = CreateInstance<BuildBaseConfig>();
			catalog.m_resourceEncryptionKeyEnv = DEFAULT_RESOURCE_ENCRYPTION_KEY_ENV;
			catalog.m_saveEncryptionKeyEnv     = DEFAULT_SAVE_ENCRYPTION_KEY_ENV;
			catalog.m_platforms.Add(new BuildPlatformDefinition("Android", BuildTarget.Android, EBuildOutputKind.Apk, "Android"));
			catalog.m_platforms.Add(new BuildPlatformDefinition("iOS", BuildTarget.iOS, EBuildOutputKind.Directory, "iOS"));
			catalog.m_platforms.Add(new BuildPlatformDefinition("Windows", BuildTarget.StandaloneWindows64, EBuildOutputKind.Exe, "Windows"));
			catalog.m_platforms.Add(new BuildPlatformDefinition("WebGL", BuildTarget.WebGL, EBuildOutputKind.Directory, "WebGL"));

			catalog.m_signingProfiles.Add(new BuildSigningProfileDefinition(
				"default", "../Tools/Keystore/user.keystore", "fukey", "FU_KEYSTORE_PASS", "FU_KEYALIAS_PASS"));
			catalog.m_signingProfiles.Add(new BuildSigningProfileDefinition(
				"huawei", "../Tools/Keystore/huawei.keystore", "huaweikey", "FU_KEYSTORE_PASS", "FU_KEYALIAS_PASS"));

			catalog.m_channels.Add(new BuildChannelDefinition(0, "default",
				"com.fustudio.frameworkDemo", "FuFrameworkDemo",
				"Assets/Editor/FuFramework/Common/Build/Data/ChannelIcons/default.png", "default",
				null, null, null));
			catalog.m_channels.Add(new BuildChannelDefinition(1, "huawei",
				"com.fustudio.frameworkDemo.huawei", "FuFrameworkDemo-Huawei",
				"Assets/Editor/FuFramework/Common/Build/Data/ChannelIcons/huawei.png", "huawei",
				new[] { "Tools/ChannelSdk/TestSdk/huawei-test.zip" }, new[] { "Android" }, new[] { "CHANNEL_HUAWEI" },
				new[] { HUAWEI_TEST_SDK_SHA256 }));

			catalog.m_environments.Add(new BuildEnvironmentDefinition("test", "测试环境", "http://127.0.0.1:8080/CDN/", LOCAL_GATEWAY_ROOT));
			catalog.m_environments.Add(new BuildEnvironmentDefinition("pre", "预发布环境", "https://cdn.pre.fu/", string.Empty));
			catalog.m_environments.Add(new BuildEnvironmentDefinition("production", "正式环境", "https://cdn.production.fu/", string.Empty));
			return catalog;
		}

		/// <summary>
		/// 按编号查找平台。
		/// </summary>
		/// <param name="platformId">平台编号。</param>
		/// <returns>平台定义；不存在时返回 null。</returns>
		public BuildPlatformDefinition FindPlatform(string platformId)
		{
			for (var i = 0; i < m_platforms.Count; i++)
			{
				if (string.Equals(m_platforms[i].PlatformId, platformId, StringComparison.OrdinalIgnoreCase))
					return m_platforms[i];
			}

			return null;
		}

		/// <summary>
		/// 按编号查找渠道；0 返回默认渠道。
		/// </summary>
		/// <param name="channelId">渠道编号。</param>
		/// <returns>渠道定义；不存在时返回 null。</returns>
		public BuildChannelDefinition FindChannel(int channelId)
		{
			for (var i = 0; i < m_channels.Count; i++)
			{
				if (m_channels[i].ChannelId == channelId) return m_channels[i];
			}

			return null;
		}

		/// <summary>
		/// 按编号查找签名档案。
		/// </summary>
		/// <param name="profileId">档案编号。</param>
		/// <returns>签名档案；不存在时返回 null。</returns>
		public BuildSigningProfileDefinition FindSigningProfile(string profileId)
		{
			if (string.IsNullOrEmpty(profileId)) return null;
			for (var i = 0; i < m_signingProfiles.Count; i++)
			{
				if (string.Equals(m_signingProfiles[i].ProfileId, profileId, StringComparison.Ordinal))
					return m_signingProfiles[i];
			}

			return null;
		}

		/// <summary>
		/// 收集全部渠道的显式宏（去重），用于构建前清掉上一渠道遗留的宏。
		/// </summary>
		/// <returns>宏列表。</returns>
		public List<string> GetAllChannelDefines()
		{
			var result = new List<string>();
			for (var i = 0; i < m_channels.Count; i++)
			{
				var defines = m_channels[i].Defines;
				for (var j = 0; j < defines.Count; j++)
				{
					var symbol = defines[j];
					if (string.IsNullOrEmpty(symbol) || result.Contains(symbol)) continue;
					result.Add(symbol);
				}
			}

			return result;
		}

		/// <summary>
		/// 按编号查找环境。
		/// </summary>
		/// <param name="environmentId">环境编号。</param>
		/// <returns>环境定义；不存在时返回 null。</returns>
		public BuildEnvironmentDefinition FindEnvironment(string environmentId)
		{
			for (var i = 0; i < m_environments.Count; i++)
			{
				if (string.Equals(m_environments[i].EnvironmentId, environmentId, StringComparison.OrdinalIgnoreCase))
					return m_environments[i];
			}

			return null;
		}
	}
}

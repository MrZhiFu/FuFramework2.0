using AOT.Framework.Core.Log;
using AOT.Framework.ModuleSetting.Runtime;
using AOT.Launch.Encryption;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建期生成启动期环境配置：资源 CDN 根地址、网关入口与环境编号。
	/// 生成到 Resources/EnvironmentConfig/EnvironmentConfig.asset；
	/// player 构建完成后删除，避免一次构建的环境配置污染后续编辑器 Play。
	/// </summary>
	internal static class BuildEnvironmentConfigWriter
	{
		/// <summary>
		/// 生成资产路径（相对 Unity 工程根）。
		/// </summary>
		private const string CONFIG_ASSET_PATH = "Assets/Resources/EnvironmentConfig/EnvironmentConfig.asset";

		/// <summary>
		/// 生成目录。
		/// </summary>
		private const string GENERATED_FOLDER = "Assets/Resources/EnvironmentConfig";

		/// <summary>
		/// 窗口、命令行和实际写包共用入口校验，错误信息不输出用户误填的凭证。
		/// </summary>
		/// <param name="environment">构建环境。</param>
		/// <param name="development">本次是否启用开发构建。</param>
		/// <param name="root">规范化后的网关根地址。</param>
		/// <param name="error">面向构建人员的配置提示。</param>
		/// <returns>网关地址是否可用于当前构建。</returns>
		internal static bool TryGetGatewayRoot(BuildEnvironmentDefinition environment, bool development, out string root, out string error)
		{
			error = null;
			if (EnvironmentConfig.TryNormalizeGatewayRoot(environment.GatewayRoot, environment.EnvironmentId, development, out root))
				return true;

			error = $"请在构建基础配置中填写环境 {environment.EnvironmentId} 的网关根地址。仅填写协议、主机和可选端口，正式环境和非开发包须使用非回环 HTTPS 地址。";
			return false;
		}

		/// <summary>
		/// 写入启动期环境配置，已存在则覆盖。
		/// </summary>
		/// <param name="environment">本次构建的环境定义。</param>
		/// <param name="platform">本次构建的平台定义（按平台烘焙资源下载参数）。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否成功。</returns>
		public static bool TryWrite(BuildEnvironmentDefinition environment, BuildPlatformDefinition platform, out string error)
		{
			error = null;
			if (environment == null)
			{
				error = "环境定义为空，无法生成启动期环境配置。";
				return false;
			}

			if (platform == null)
			{
				error = "平台定义为空，无法生成启动期环境配置。";
				return false;
			}

			if (string.IsNullOrEmpty(environment.CdnRoot))
			{
				error = $"环境 {environment.EnvironmentId} 没有资源 CDN 根地址，无法生成启动期环境配置。";
				return false;
			}

			if (!TryGetGatewayRoot(environment, EditorUserBuildSettings.development, out var gatewayRoot, out error))
				return false;

			// 夹紧到合法范围：YooAsset 最小时间切片为 10ms，并发/重试不允许负数
			var downloadingMaxNum = Mathf.Max(1, platform.DownloadingMaxNum);
			var failedTryAgainNum = Mathf.Max(0, platform.FailedTryAgainNum);
			var maxTimeSlice      = Mathf.Max(10, platform.AsyncSystemMaxSlicePerFrame);

			var baseConfig = BuildBaseConfig.EnsureBaseConfig();

			// 资源加密：WebGL 没有可用的 BCL AES，自动回退到纯托管异或流；其他平台用 AES。
			var encryptionAlgorithm = EResourceEncryptionAlgorithm.Disabled;
			var encryptionKey       = string.Empty;
			if (platform.EncryptResources)
			{
				if (!baseConfig.TryGetResourceEncryptionKey(out _, out var keyBase64, out var keyError))
				{
					error = $"平台 {platform.PlatformId} 已启用资源加密，但{keyError}";
					return false;
				}

				encryptionAlgorithm = platform.BuildTarget == BuildTarget.WebGL
					? EResourceEncryptionAlgorithm.XorStream
					: EResourceEncryptionAlgorithm.AesCbc;
				encryptionKey = keyBase64;
			}

			// 本地存档加密：平台启用后从环境变量读取密钥并烘焙进启动配置。
			var saveEncryptionKey = string.Empty;
			if (platform.EncryptSaves)
			{
				if (!baseConfig.TryGetSaveEncryptionKey(out saveEncryptionKey, out var saveKeyError))
				{
					error = $"平台 {platform.PlatformId} 已启用存档加密，但{saveKeyError}";
					return false;
				}
			}

			EnsureFolder();
			var config = AssetDatabase.LoadAssetAtPath<EnvironmentConfig>(CONFIG_ASSET_PATH);
			if (config == null)
			{
				config = ScriptableObject.CreateInstance<EnvironmentConfig>();
				AssetDatabase.CreateAsset(config, CONFIG_ASSET_PATH);
			}

			config.Configure(environment.CdnRoot, gatewayRoot, environment.EnvironmentId,
				downloadingMaxNum, failedTryAgainNum, maxTimeSlice, encryptionAlgorithm, encryptionKey, saveEncryptionKey);
			EditorUtility.SetDirty(config);
			AssetDatabase.SaveAssets();
			FuLogger.LogInfo($"已生成启动环境配置：环境={environment.EnvironmentId}，平台={platform.PlatformId}，CDN={environment.CdnRoot}，网关={gatewayRoot}，并发={downloadingMaxNum}，重试={failedTryAgainNum}，切片={maxTimeSlice}ms，加密={encryptionAlgorithm}，存档加密={(!string.IsNullOrEmpty(saveEncryptionKey) ? "启用" : "未启用")}");
			return true;
		}

		/// <summary>
		/// 删除生成的启动期环境配置（player 构建完成后调用）。
		/// </summary>
		public static void Delete()
		{
			if (AssetDatabase.LoadAssetAtPath<EnvironmentConfig>(CONFIG_ASSET_PATH) == null) return;
			AssetDatabase.DeleteAsset(CONFIG_ASSET_PATH);
			AssetDatabase.SaveAssets();
		}

		/// <summary>
		/// 编辑器启动时清理中断构建残留的启动环境配置；构建进行中跳过，避免误删正在使用的烘焙资产。
		/// </summary>
		[InitializeOnLoadMethod]
		private static void CleanupStaleGeneratedConfig()
		{
			if (BuildPipeline.isBuildingPlayer) return;
			if (AssetDatabase.LoadAssetAtPath<EnvironmentConfig>(CONFIG_ASSET_PATH) == null) return;
			AssetDatabase.DeleteAsset(CONFIG_ASSET_PATH);
			FuLogger.LogWarning($"检测到残留的启动环境配置，已删除：{CONFIG_ASSET_PATH}");
		}

		/// <summary>
		/// 确保生成目录存在。
		/// </summary>
		private static void EnsureFolder()
		{
			if (AssetDatabase.IsValidFolder(GENERATED_FOLDER)) return;

			if (!AssetDatabase.IsValidFolder("Assets/Resources"))
			{
				AssetDatabase.CreateFolder("Assets", "Resources");
			}

			if (!AssetDatabase.IsValidFolder("Assets/Resources/EnvironmentConfig"))
			{
				AssetDatabase.CreateFolder("Assets/Resources", "EnvironmentConfig");
			}
		}
	}
}

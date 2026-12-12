using System;
using System.Collections.Generic;
using UnityEditor;
using AOT.Framework.Core.Log;
using AOT.Framework.ModuleSetting.Runtime;
using AOT.Launch.Encryption;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产品帮助类——资源包部分：按当前 activeBuildTarget 重建 YooAsset 资源包（ScriptableBuildPipeline）。
	/// </summary>
	public static partial class BuildProductHelper
	{
		/// <summary>
		/// 资源收集器配置路径（YooAsset 包定义的唯一来源）。
		/// </summary>
		private const string COLLECTOR_SETTING_PATH = "Assets/AssetBundleCollectorSetting.asset";

		/// <summary>
		/// EmptyPkg 空包的哨兵 tag：项目内任何收集组都不得使用。
		/// </summary>
		internal const string EMPTY_PKG_BUNDLE_TAG = "__EMPTY_PKG__";

		/// <summary>
		/// 校验首包标签是否存在于资源收集器（防止拼写错误导致首包为空）。
		/// </summary>
		/// <param name="tags">分号分隔的标签串。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否全部存在。</returns>
		internal static bool TryValidateFirstPackageTags(string tags, out string error)
		{
			error = null;
			if (string.IsNullOrEmpty(tags))
			{
				error = "首包标签为空。";
				return false;
			}

			var setting = AssetDatabase.LoadAssetAtPath<YooAsset.Editor.BundleCollectorSetting>(COLLECTOR_SETTING_PATH);
			if (setting == null)
			{
				error = $"找不到资源收集器配置：{COLLECTOR_SETTING_PATH}";
				return false;
			}

			var available = new HashSet<string>(StringComparer.Ordinal);
			CollectAssetTags(setting, available);

			var parts = tags.Split(';');
			for (var i = 0; i < parts.Length; i++)
			{
				var tag = parts[i].Trim();
				if (tag.Length == 0) continue;
				if (available.Contains(tag)) continue;

				var builder = new System.Text.StringBuilder();
				foreach (var item in available)
				{
					if (builder.Length > 0) builder.Append(", ");
					builder.Append(item);
				}

				error = $"首包标签 {tag} 不存在于资源收集器。可用标签：{(builder.Length == 0 ? "(无)" : builder.ToString())}";
				return false;
			}

			return true;
		}

		/// <summary>
		/// 校验收集器没有使用 EmptyPkg 哨兵标签（否则空包会重新带上资源）。
		/// </summary>
		/// <param name="error">失败原因。</param>
		/// <returns>是否未使用哨兵标签。</returns>
		internal static bool TryValidateEmptyPkgSentinel(out string error)
		{
			error = null;
			var setting = AssetDatabase.LoadAssetAtPath<YooAsset.Editor.BundleCollectorSetting>(COLLECTOR_SETTING_PATH);
			if (setting == null)
			{
				error = $"找不到资源收集器配置：{COLLECTOR_SETTING_PATH}";
				return false;
			}

			var available = new HashSet<string>(StringComparer.Ordinal);
			CollectAssetTags(setting, available);
			if (available.Contains(EMPTY_PKG_BUNDLE_TAG))
			{
				error = $"资源收集器使用了 EmptyPkg 哨兵标签 {EMPTY_PKG_BUNDLE_TAG}；请删除该标签后再打空包。";
				return false;
			}

			return true;
		}

		/// <summary>
		/// 收集收集器与分组上的全部 AssetTags。
		/// </summary>
		/// <param name="setting">资源收集器配置。</param>
		/// <param name="result">标签集合。</param>
		private static void CollectAssetTags(YooAsset.Editor.BundleCollectorSetting setting, HashSet<string> result)
		{
			for (var p = 0; p < setting.Packages.Count; p++)
			{
				var package = setting.Packages[p];
				if (package == null) continue;
				for (var g = 0; g < package.Groups.Count; g++)
				{
					var group = package.Groups[g];
					if (group == null) continue;
					AddTags(group.AssetTags, result);
					for (var c = 0; c < group.Collectors.Count; c++)
					{
						AddTags(group.Collectors[c].AssetTags, result);
					}
				}
			}
		}

		/// <summary>
		/// 把分号串拆进集合。
		/// </summary>
		/// <param name="tags">分号分隔的标签串。</param>
		/// <param name="result">标签集合。</param>
		private static void AddTags(string tags, HashSet<string> result)
		{
			if (string.IsNullOrEmpty(tags)) return;
			var parts = tags.Split(';');
			for (var i = 0; i < parts.Length; i++)
			{
				var tag = parts[i].Trim();
				if (tag.Length > 0) result.Add(tag);
			}
		}

		/// <summary>
		/// 校验资源收集器包含运行时/构建统一使用的包名；构建只处理这一个包，多出的包不会被构建。
		/// </summary>
		/// <param name="error">失败原因。</param>
		/// <returns>是否通过。</returns>
		internal static bool TryValidatePackageConfiguration(out string error)
		{
			error = null;

			var setting = AssetDatabase.LoadAssetAtPath<YooAsset.Editor.BundleCollectorSetting>(COLLECTOR_SETTING_PATH);
			if (setting == null)
			{
				error = $"找不到资源收集器配置：{COLLECTOR_SETTING_PATH}";
				return false;
			}

			var found = false;
			for (var i = 0; i < setting.Packages.Count; i++)
			{
				var package = setting.Packages[i];
				if (package == null) continue;
				if (!string.Equals(package.PackageName, GameSetting.DEFAULT_PACKAGE_NAME, StringComparison.Ordinal)) continue;
				found = true;
				break;
			}

			if (!found)
			{
				error = $"资源收集器缺少包 {GameSetting.DEFAULT_PACKAGE_NAME}；运行时、构建、上传/回滚统一使用该包名，请在 Bundle Collector 中补上。";
				return false;
			}

			if (setting.Packages.Count > 1)
				FuLogger.LogWarning($"资源收集器包含 {setting.Packages.Count} 个包，但当前构建/运行时只处理 {GameSetting.DEFAULT_PACKAGE_NAME}，其他包不会被构建。");

			return true;
		}

		/// <summary>
		/// 重建 YooAsset 资源包（DefaultPackage，ScriptableBuildPipeline）。
		/// 参数复用 Bundle Builder 窗口的持久化设置（BundleBuilderSetting）；版本号自动取时间戳（精确到毫秒，避免同一分钟内重复构建撞同一版本目录）。
		/// </summary>
		/// <returns>构建是否成功</returns>
		public static bool BuildResourceBundle()
		{
			return BuildResourceBundleWithVersion(out _);
		}

		/// <summary>
		/// 重建资源包，并返回本次使用的资源版本号（菜单路径，沿用窗口持久化的首包拷贝设置）。
		/// </summary>
		/// <param name="packageVersion">本次资源版本号。</param>
		/// <returns>构建是否成功</returns>
		internal static bool BuildResourceBundleWithVersion(out string packageVersion)
		{
			packageVersion = DateTime.Now.ToString("yyyy-MM-dd-HHmmssfff");
			return BuildResourceBundleInternal(packageVersion, null, null, false, out _);
		}

		/// <summary>
		/// 重建资源包，返回版本号与产物目录，并显式指定首包拷贝选项（构建请求路径，不受窗口设置影响；显式 copyOption 时不清空包根目录）。
		/// </summary>
		/// <param name="packageVersion">本次资源版本号。</param>
		/// <param name="outputDirectory">本次资源输出目录（Bundles/{平台}/DefaultPackage/{版本}）；失败时为空串。</param>
		/// <param name="copyOption">首包资源拷贝选项：ClearAndCopyAll 写 StreamingAssets，None 不触碰。</param>
		/// <returns>构建是否成功</returns>
		internal static bool BuildResourceBundleWithVersion(out string packageVersion, out string outputDirectory,
		                                                    YooAsset.Editor.EBundledCopyOption copyOption)
		{
			packageVersion = DateTime.Now.ToString("yyyy-MM-dd-HHmmssfff");
			return BuildResourceBundleInternal(packageVersion, copyOption, null, false, out outputDirectory);
		}

		/// <summary>
		/// 重建资源包，返回版本号与产物目录，并显式指定首包拷贝选项与拷贝参数（构建请求路径）。
		/// </summary>
		/// <param name="packageVersion">本次资源版本号。</param>
		/// <param name="outputDirectory">本次资源输出目录（Bundles/{平台}/DefaultPackage/{版本}）；失败时为空串。</param>
		/// <param name="copyOption">首包资源拷贝选项。</param>
		/// <param name="bundledCopyParams">首包拷贝参数；ClearAndCopyByTags 时为分号分隔的 tag 列表，null 表示沿用窗口持久化设置。</param>
		/// <returns>构建是否成功</returns>
		internal static bool BuildResourceBundleWithVersion(out string packageVersion, out string outputDirectory,
		                                                    YooAsset.Editor.EBundledCopyOption copyOption,
		                                                    string bundledCopyParams)
		{
			packageVersion = DateTime.Now.ToString("yyyy-MM-dd-HHmmssfff");
			return BuildResourceBundleInternal(packageVersion, copyOption, bundledCopyParams, false, out outputDirectory);
		}

		/// <summary>
		/// 重建资源包，显式指定首包拷贝选项、标签与是否加密（构建请求路径）。
		/// </summary>
		/// <param name="packageVersion">本次资源版本号。</param>
		/// <param name="outputDirectory">本次资源输出目录；失败时为空串。</param>
		/// <param name="copyOption">首包资源拷贝选项。</param>
		/// <param name="bundledCopyParams">首包拷贝参数；ClearAndCopyByTags 时为分号分隔的 tag 列表。</param>
		/// <param name="encryptResources">是否对资源包与清单加密。</param>
		/// <returns>构建是否成功。</returns>
		internal static bool BuildResourceBundleWithVersion(out string packageVersion, out string outputDirectory,
		                                                    YooAsset.Editor.EBundledCopyOption copyOption,
		                                                    string bundledCopyParams, bool encryptResources)
		{
			packageVersion = DateTime.Now.ToString("yyyy-MM-dd-HHmmssfff");
			return BuildResourceBundleInternal(packageVersion, copyOption, bundledCopyParams, encryptResources, out outputDirectory);
		}

		/// <summary>
		/// 资源包构建实现；显式 copyOption 时不清空包根目录，保留历史版本目录与 OutputCache。
		/// </summary>
		/// <param name="packageVersion">资源包版本号</param>
		/// <param name="copyOption">显式首包拷贝选项；为 null 时沿用窗口持久化设置。</param>
		/// <param name="bundledCopyParams">显式首包拷贝参数；为 null 时沿用窗口持久化设置。</param>
		/// <param name="outputDirectory">成功后的输出目录；失败时为空串。</param>
		/// <returns>构建是否成功</returns>
		private static bool BuildResourceBundleInternal(string packageVersion,
		                                                 YooAsset.Editor.EBundledCopyOption? copyOption,
		                                                 string bundledCopyParams,
		                                                 bool encryptResources,
		                                                 out string outputDirectory)
		{
			outputDirectory = string.Empty;
			var packageName  = GameSetting.DEFAULT_PACKAGE_NAME;
			var pipelineName = YooAsset.Editor.BundleBuilderSetting.GetPackageBuildPipeline(packageName);
			var buildTarget  = EditorUserBuildSettings.activeBuildTarget;

			var buildParameters = new YooAsset.Editor.ScriptableBuildParameters
			{
				BuildOutputRoot      = YooAsset.Editor.BundleBuilderHelper.GetDefaultBuildOutputRoot(),
				BundledFileRoot      = YooAsset.Editor.BundleBuilderHelper.GetStreamingAssetsRoot(),
				BuildPipeline        = pipelineName,
				BuildBundleType      = (int)YooAsset.EBundleType.AssetBundle,
				BuildTarget          = buildTarget,
				PackageName          = packageName,
				PackageVersion       = packageVersion,
				EnableSharePackRule  = true,
				VerifyBuildingResult = true,
				// 内容寻址：文件名带 Hash，版本更新不会覆盖旧 bundle，旧版本文件保留即可回滚；
				// 不读本机 EditorPrefs，保证各机器/CI 构建产物命名一致。
				FileNameStyle        = YooAsset.EFileNameStyle.BundleName_HashName,
				BundledCopyOption    = copyOption
					?? YooAsset.Editor.BundleBuilderSetting.GetPackageBundledCopyOption(packageName, pipelineName),
				BundledCopyParams    = bundledCopyParams
					?? YooAsset.Editor.BundleBuilderSetting.GetPackageBundledCopyParams(packageName, pipelineName),
				CompressOption       = YooAsset.Editor.BundleBuilderSetting.GetPackageCompressOption(packageName, pipelineName),
				// 请求路径（显式 copyOption）不清空包根目录，保留历史版本目录与 OutputCache；
				// 菜单路径（null）沿用窗口持久化设置。
				ClearBuildCacheFiles = copyOption.HasValue
					? false
					: YooAsset.Editor.BundleBuilderSetting.GetPackageClearBuildCache(packageName, pipelineName),
				UseAssetDependencyDB = YooAsset.Editor.BundleBuilderSetting.GetPackageUseAssetDependencyDB(packageName, pipelineName),
			};

			// 资源加密：密钥从构建基础配置读取；WebGL 自动回退到纯托管异或流。
			if (encryptResources)
			{
				var baseConfig = BuildBaseConfig.EnsureBaseConfig();
				if (!baseConfig.TryGetResourceEncryptionKey(out var key, out _, out var keyError))
				{
					FuLogger.LogError($"资源加密已启用，但{keyError}");
					outputDirectory = string.Empty;
					return false;
				}

				var algorithm = buildTarget == BuildTarget.WebGL
					? EResourceEncryptionAlgorithm.XorStream
					: EResourceEncryptionAlgorithm.AesCbc;
				buildParameters.BundleEncryptor   = new ResourceBundleBuildEncryptor(key, algorithm);
				buildParameters.ManifestEncryptor = new ResourceManifestBuildEncryptor(key, algorithm);
			}

			var pipeline    = new YooAsset.Editor.ScriptableBuildPipeline();
			var buildResult = pipeline.Run(buildParameters, true);
			if (!buildResult.Success)
			{
				FuLogger.LogError($"资源包构建失败：{packageName} {packageVersion}（{buildResult.ErrorInfo}）");
				return false;
			}

			outputDirectory = buildResult.OutputPackageDirectory;
			FuLogger.LogInfo($"资源包构建成功：{packageName} {packageVersion} → {outputDirectory}");
			AssetDatabase.Refresh();
			return true;
		}
	}
}

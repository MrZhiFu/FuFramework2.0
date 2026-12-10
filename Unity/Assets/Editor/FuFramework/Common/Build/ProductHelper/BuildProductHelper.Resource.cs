using System;
using UnityEditor;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产品帮助类——资源包部分：按当前 activeBuildTarget 重建 YooAsset 资源包（ScriptableBuildPipeline）。
	/// </summary>
	public static partial class BuildProductHelper
	{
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
			return BuildResourceBundleInternal(packageVersion, null, null, out _);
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
			return BuildResourceBundleInternal(packageVersion, copyOption, null, out outputDirectory);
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
			return BuildResourceBundleInternal(packageVersion, copyOption, bundledCopyParams, out outputDirectory);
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
		                                                 out string outputDirectory)
		{
			outputDirectory = string.Empty;
			var packageName  = "DefaultPackage";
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

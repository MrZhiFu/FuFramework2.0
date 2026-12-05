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
		/// 重建资源包，并返回本次使用的资源版本号。
		/// </summary>
		/// <param name="packageVersion">本次资源版本号。</param>
		/// <returns>构建是否成功</returns>
		internal static bool BuildResourceBundleWithVersion(out string packageVersion)
		{
			packageVersion = DateTime.Now.ToString("yyyy-MM-dd-HHmmssfff");
			return BuildResourceBundleInternal(packageVersion);
		}

		/// <summary>
		/// 资源包构建实现
		/// </summary>
		/// <param name="packageVersion">资源包版本号</param>
		/// <returns>构建是否成功</returns>
		private static bool BuildResourceBundleInternal(string packageVersion)
		{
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
				FileNameStyle        = YooAsset.Editor.BundleBuilderSetting.GetPackageFileNameStyle(packageName, pipelineName),
				BundledCopyOption    = YooAsset.Editor.BundleBuilderSetting.GetPackageBundledCopyOption(packageName, pipelineName),
				BundledCopyParams    = YooAsset.Editor.BundleBuilderSetting.GetPackageBundledCopyParams(packageName, pipelineName),
				CompressOption       = YooAsset.Editor.BundleBuilderSetting.GetPackageCompressOption(packageName, pipelineName),
				ClearBuildCacheFiles = YooAsset.Editor.BundleBuilderSetting.GetPackageClearBuildCache(packageName, pipelineName),
				UseAssetDependencyDB = YooAsset.Editor.BundleBuilderSetting.GetPackageUseAssetDependencyDB(packageName, pipelineName),
			};

			var pipeline    = new YooAsset.Editor.ScriptableBuildPipeline();
			var buildResult = pipeline.Run(buildParameters, true);
			if (!buildResult.Success)
			{
				FuLogger.LogError($"资源包构建失败：{packageName} {packageVersion}（{buildResult.ErrorInfo}）");
				return false;
			}

			FuLogger.LogInfo($"资源包构建成功：{packageName} {packageVersion} → {buildResult.OutputPackageDirectory}");
			AssetDatabase.Refresh();
			return true;
		}
	}
}

using System;
using AOT.Framework.ModuleSetting.Runtime;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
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
		/// 是否对资源包与资源清单加密（构建期按平台烘焙；WebGL 自动使用 XorStream）。
		/// </summary>
		[Tooltip("是否对资源包与资源清单加密；密钥在「资源加密」区填写。WebGL 不支持 AES，会自动使用异或流（混淆级）")]
		[SerializeField] private bool m_encryptResources;

		/// <summary>
		/// 是否对本地存档加密（构建期按平台烘焙存档加密密钥；密钥从环境变量读取）。
		/// </summary>
		[Tooltip("是否对本地存档（LocalData/*.data）加密；密钥在「存档加密」区配置，从构建机/CI 环境变量读取，不写入资产")]
		[SerializeField] private bool m_encryptSaves;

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

		/// <summary>
		/// 是否对资源包与资源清单加密。
		/// </summary>
		public bool EncryptResources => m_encryptResources;

		/// <summary>
		/// 是否对本地存档加密。
		/// </summary>
		public bool EncryptSaves => m_encryptSaves;
	}

}

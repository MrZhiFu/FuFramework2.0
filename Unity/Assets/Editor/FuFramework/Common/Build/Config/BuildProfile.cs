using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 单次构建的模式设置（Debug / Release 各一份）。
	/// 由 <see cref="BuildProfile"/> 持有，构建设置窗口编辑，构建管线构建前后应用与恢复。
	/// </summary>
	[Serializable]
	public sealed class BuildModeSettings
	{
		/// <summary>
		/// 是否开启 Development 构建。
		/// </summary>
		[SerializeField] private bool m_development;

		/// <summary>
		/// 是否允许脚本调试。
		/// </summary>
		[SerializeField] private bool m_allowDebugging;

		/// <summary>
		/// IL2CPP 编译配置。
		/// </summary>
		[SerializeField] private Il2CppCompilerConfiguration m_il2CppCompiler;

		/// <summary>
		/// 托管代码裁剪级别。
		/// </summary>
		[SerializeField] private ManagedStrippingLevel m_managedStripping;

		/// <summary>
		/// 额外脚本宏：构建时追加到受管宏集合之外，其余宏（如 ENABLE_UI_FAIRYGUI）保留。
		/// </summary>
		[SerializeField] private string[] m_extraDefineSymbols = Array.Empty<string>();

		/// <summary>
		/// 是否开启 Development 构建。
		/// </summary>
		public bool Development
		{
			get => m_development;
			set => m_development = value;
		}

		/// <summary>
		/// 是否允许脚本调试。
		/// </summary>
		public bool AllowDebugging
		{
			get => m_allowDebugging;
			set => m_allowDebugging = value;
		}

		/// <summary>
		/// IL2CPP 编译配置。
		/// </summary>
		public Il2CppCompilerConfiguration Il2CppCompiler
		{
			get => m_il2CppCompiler;
			set => m_il2CppCompiler = value;
		}

		/// <summary>
		/// 托管代码裁剪级别。
		/// </summary>
		public ManagedStrippingLevel ManagedStripping
		{
			get => m_managedStripping;
			set => m_managedStripping = value;
		}

		/// <summary>
		/// 额外脚本宏。
		/// </summary>
		public string[] ExtraDefineSymbols
		{
			get => m_extraDefineSymbols;
			set => m_extraDefineSymbols = value;
		}
	}

	/// <summary>
	/// 构建配置资产：集中保存各平台通用的构建选项与 Debug / Release 两套模式设置。
	/// 资产路径固定为 Assets/Editor/FuFramework/Common/Build/Data/BuildProfile.asset，由 <see cref="EnsureProfile"/> 查找或创建。
	/// </summary>
	public sealed class BuildProfile : ScriptableObject
	{
		/// <summary>
		/// 构建配置资产路径（相对 Unity 工程根）。
		/// </summary>
		private const string ASSET_PATH = "Assets/Editor/FuFramework/Common/Build/Data/BuildProfile.asset";

		/// <summary>
		/// Android 产物是否使用 AAB（关闭时产出 APK）。
		/// </summary>
		[SerializeField] private bool m_androidBuildAab;

		/// <summary>
		/// 构建 Player 前是否先重建资源包。
		/// </summary>
		[SerializeField] private bool m_buildResourceBundleBeforePlayer = true;

		/// <summary>
		/// Debug 模式设置。
		/// </summary>
		[SerializeField] private BuildModeSettings m_debug = new();

		/// <summary>
		/// Release 模式设置。
		/// </summary>
		[SerializeField] private BuildModeSettings m_release = new();

		/// <summary>
		/// Android 产物是否使用 AAB。
		/// </summary>
		public bool AndroidBuildAab
		{
			get => m_androidBuildAab;
			set => m_androidBuildAab = value;
		}

		/// <summary>
		/// 构建 Player 前是否先重建资源包。
		/// </summary>
		public bool BuildResourceBundleBeforePlayer
		{
			get => m_buildResourceBundleBeforePlayer;
			set => m_buildResourceBundleBeforePlayer = value;
		}

		/// <summary>
		/// Debug 模式设置。
		/// </summary>
		public BuildModeSettings Debug
		{
			get => m_debug;
			set => m_debug = value;
		}

		/// <summary>
		/// Release 模式设置。
		/// </summary>
		public BuildModeSettings Release
		{
			get => m_release;
			set => m_release = value;
		}

		/// <summary>
		/// 查找构建配置资产；不存在则按推荐默认值创建。
		/// </summary>
		/// <returns>构建配置资产（必定非空）</returns>
		public static BuildProfile EnsureProfile()
		{
			var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(ASSET_PATH);
			if (profile != null) return profile;

			profile         = CreateInstance<BuildProfile>();
			profile.m_debug = CreateDebugDefaults();
			profile.m_release = CreateReleaseDefaults();

			var directory = Path.GetDirectoryName(ASSET_PATH);
			if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);

			AssetDatabase.CreateAsset(profile, ASSET_PATH);
			AssetDatabase.SaveAssets();
			FuLogger.LogInfo($"已创建构建配置资产:{ASSET_PATH}");
			return profile;
		}

		/// <summary>
		/// 创建 Debug 模式的推荐默认值：Development + 全量调试日志 + 测试服宏。
		/// </summary>
		/// <returns>Debug 模式设置</returns>
		private static BuildModeSettings CreateDebugDefaults()
		{
			return new BuildModeSettings
			{
				Development       = true,
				AllowDebugging    = true,
				Il2CppCompiler    = Il2CppCompilerConfiguration.Debug,
				ManagedStripping  = ManagedStrippingLevel.Medium,
				ExtraDefineSymbols = new[]
				{
					"ENABLE_LOG",
					"ENABLE_NETWORK_REQ_LOG",
					"ENABLE_NETWORK_RSP_LOG",
					"ENABLE_SRDEBUGGER",
					"BUILD_ENV_TEST",
				},
			};
		}

		/// <summary>
		/// 创建 Release 模式的推荐默认值：关闭 Development、仅错误及以上日志 + 正式服宏。
		/// </summary>
		/// <returns>Release 模式设置</returns>
		private static BuildModeSettings CreateReleaseDefaults()
		{
			return new BuildModeSettings
			{
				Development       = false,
				AllowDebugging    = false,
				Il2CppCompiler    = Il2CppCompilerConfiguration.Master,
				ManagedStripping  = ManagedStrippingLevel.Medium,
				ExtraDefineSymbols = new[]
				{
					"ENABLE_ERROR_AND_ABOVE_LOG",
					"BUILD_ENV_RELEASE",
				},
			};
		}
	}
}

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 单个构建模式的设置（内置 Debug / Release 或自定义模式各一份）。
	/// 由 <see cref="BuildModeConfig"/> 持有，构建模式配置窗口编辑，构建管线构建前后应用与恢复。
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
	/// 自定义构建模式：模式 ID（写入 BuildRequest.variant）+ 显示名 + 模式设置。
	/// </summary>
	[Serializable]
	public sealed class BuildModeDefinition
	{
		/// <summary>
		/// 模式 ID（BuildRequest.variant 使用）。
		/// </summary>
		[SerializeField] private string m_modeId = string.Empty;

		/// <summary>
		/// 窗口显示名。
		/// </summary>
		[SerializeField] private string m_displayName = string.Empty;

		/// <summary>
		/// 模式设置。
		/// </summary>
		[SerializeField] private BuildModeSettings m_settings = new();

		/// <summary>
		/// 模式 ID。
		/// </summary>
		public string ModeId => m_modeId;

		/// <summary>
		/// 显示名。
		/// </summary>
		public string DisplayName => m_displayName;

		/// <summary>
		/// 模式设置。
		/// </summary>
		public BuildModeSettings Settings => m_settings;
	}

	/// <summary>
	/// 构建配置资产：集中保存内置 Debug / Release 与自定义模式设置。
	/// 资产路径固定为 Assets/Editor/FuFramework/Common/Build/Data/BuildModeConfig.asset，由 <see cref="EnsureModeConfig"/> 查找或创建。
	/// </summary>
	public sealed class BuildModeConfig : ScriptableObject
	{
		/// <summary>
		/// 内置 Debug 模式 ID。
		/// </summary>
		public const string MODE_DEV = "dev";

		/// <summary>
		/// 内置 Release 模式 ID。
		/// </summary>
		public const string MODE_RELEASE = "release";

		/// <summary>
		/// 构建配置资产路径（相对 Unity 工程根）。
		/// </summary>
		private const string ASSET_PATH = "Assets/Editor/FuFramework/Common/Build/Data/BuildModeConfig.asset";

		/// <summary>
		/// Debug 模式设置。
		/// </summary>
		[SerializeField] private BuildModeSettings m_debug = new();

		/// <summary>
		/// Release 模式设置。
		/// </summary>
		[SerializeField] private BuildModeSettings m_release = new();

		/// <summary>
		/// 自定义模式列表（内置 dev / release 之外）。
		/// </summary>
		[SerializeField] private List<BuildModeDefinition> m_extraModes = new();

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
		/// 自定义模式列表。
		/// </summary>
		public IReadOnlyList<BuildModeDefinition> ExtraModes => m_extraModes;

		/// <summary>
		/// 可选模式总数（内置 2 个 + 自定义）。
		/// </summary>
		public int ModeCount => 2 + m_extraModes.Count;

		/// <summary>
		/// 按模式 ID 查找设置；不存在时返回 null。
		/// </summary>
		/// <param name="modeId">模式 ID。</param>
		/// <returns>模式设置；不存在时 null。</returns>
		public BuildModeSettings FindMode(string modeId)
		{
			if (string.Equals(modeId, MODE_DEV, StringComparison.OrdinalIgnoreCase)) return m_debug;
			if (string.Equals(modeId, MODE_RELEASE, StringComparison.OrdinalIgnoreCase)) return m_release;

			for (var i = 0; i < m_extraModes.Count; i++)
			{
				if (string.Equals(m_extraModes[i].ModeId, modeId, StringComparison.OrdinalIgnoreCase))
					return m_extraModes[i].Settings;
			}

			return null;
		}

		/// <summary>
		/// 按序号取模式 ID（0=dev，1=release，其后为自定义）。
		/// </summary>
		/// <param name="index">模式序号。</param>
		/// <returns>模式 ID。</returns>
		public string GetModeId(int index)
		{
			if (index == 0) return MODE_DEV;
			if (index == 1) return MODE_RELEASE;
			return m_extraModes[index - 2].ModeId;
		}

		/// <summary>
		/// 按序号取显示名。
		/// </summary>
		/// <param name="index">模式序号。</param>
		/// <returns>显示名。</returns>
		public string GetModeDisplayName(int index)
		{
			return GetModeDisplayName(GetModeId(index));
		}

		/// <summary>
		/// 按模式 ID 取显示名；自定义模式显示名留空时回退模式 ID。
		/// </summary>
		/// <param name="modeId">模式 ID。</param>
		/// <returns>显示名。</returns>
		public string GetModeDisplayName(string modeId)
		{
			if (string.Equals(modeId, MODE_DEV, StringComparison.OrdinalIgnoreCase)) return "开发版(Dev)";
			if (string.Equals(modeId, MODE_RELEASE, StringComparison.OrdinalIgnoreCase)) return "正式版(Release)";

			for (var i = 0; i < m_extraModes.Count; i++)
			{
				if (!string.Equals(m_extraModes[i].ModeId, modeId, StringComparison.OrdinalIgnoreCase)) continue;
				return string.IsNullOrEmpty(m_extraModes[i].DisplayName) ? m_extraModes[i].ModeId : m_extraModes[i].DisplayName;
			}

			return modeId;
		}

		/// <summary>
		/// 构建配置脚本路径（相对 Unity 工程根），用于创建资产前确认资源库已识别脚本。
		/// </summary>
		private const string SCRIPT_PATH = "Assets/Editor/FuFramework/Common/Build/Config/BuildModeConfig.cs";

		/// <summary>
		/// 查找构建配置资产；不存在则按推荐默认值创建。
		/// 资产文件存在但暂时读不到时不覆盖重建，避免写出 m_Script 为 0 的坏资产。
		/// </summary>
		/// <returns>构建配置资产（必定非空）</returns>
		public static BuildModeConfig EnsureModeConfig()
		{
			var profile = AssetDatabase.LoadAssetAtPath<BuildModeConfig>(ASSET_PATH);
			if (profile != null) return profile;

			// 文件在磁盘上但读不到：先重新导入一次；仍失败且脚本已就绪时才按坏资产重建。
			if (File.Exists(ASSET_PATH))
			{
				AssetDatabase.ImportAsset(ASSET_PATH, ImportAssetOptions.ForceUpdate);
				profile = AssetDatabase.LoadAssetAtPath<BuildModeConfig>(ASSET_PATH);
				if (profile != null) return profile;
			}

			// 资源库尚未识别脚本时 CreateAsset 会把 m_Script 写成 0；此阶段只给内存默认值，不落盘。
			if (!IsScriptReady())
			{
				FuLogger.LogWarning($"资源库尚未就绪，暂用内存默认构建配置，不写入资产：{ASSET_PATH}");
				return CreateDefaultModeConfig();
			}

			profile = CreateDefaultModeConfig();
			var directory = Path.GetDirectoryName(ASSET_PATH);
			if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);

			AssetDatabase.CreateAsset(profile, ASSET_PATH);
			AssetDatabase.SaveAssets();
			FuLogger.LogInfo($"已创建构建配置资产:{ASSET_PATH}");
			return profile;
		}

		/// <summary>
		/// 判断资源库是否已把脚本识别为 <see cref="BuildModeConfig"/>。
		/// </summary>
		/// <returns>脚本可解析时为 true。</returns>
		private static bool IsScriptReady()
		{
			var script = AssetDatabase.LoadAssetAtPath<MonoScript>(SCRIPT_PATH);
			return script != null && script.GetClass() == typeof(BuildModeConfig);
		}

		/// <summary>
		/// 生成一份不落盘的默认构建配置。
		/// </summary>
		/// <returns>内存中的默认配置。</returns>
		private static BuildModeConfig CreateDefaultModeConfig()
		{
			var profile = CreateInstance<BuildModeConfig>();
			profile.m_debug   = CreateDebugDefaults();
			profile.m_release = CreateReleaseDefaults();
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

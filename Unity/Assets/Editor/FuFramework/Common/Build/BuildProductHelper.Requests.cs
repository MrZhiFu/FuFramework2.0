using System;
using System.Collections.Generic;
using UnityEditor;
using AOT.Framework.Core.Log;
using GameSettingConfig = AOT.Framework.ModuleSetting.Runtime.GameSettingConfig;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产品帮助类——构建订单接入部分：把现有私有构建能力以最小 internal 接口暴露给 BuildRunner。
	/// </summary>
	public static partial class BuildProductHelper
	{
		/// <summary>
		/// 构建前保存的原始工程设置，构建结束后用于还原。
		/// </summary>
		internal readonly struct BuildOriginalSettings
		{
			/// <summary>
			/// 创建原始设置快照。
			/// </summary>
			/// <param name="group">构建分组。</param>
			/// <param name="symbols">脚本宏。</param>
			/// <param name="compiler">IL2CPP 编译配置。</param>
			/// <param name="stripping">裁剪级别。</param>
			/// <param name="development">Development 开关。</param>
			/// <param name="allowDebugging">AllowDebugging 开关。</param>
			public BuildOriginalSettings(BuildTargetGroup group, string symbols, Il2CppCompilerConfiguration compiler,
			                             ManagedStrippingLevel stripping, bool development, bool allowDebugging)
			{
				Group          = group;
				Symbols        = symbols;
				Compiler       = compiler;
				Stripping      = stripping;
				Development    = development;
				AllowDebugging = allowDebugging;
			}

			/// <summary>
			/// 构建分组。
			/// </summary>
			public BuildTargetGroup Group { get; }

			/// <summary>
			/// 脚本宏。
			/// </summary>
			public string Symbols { get; }

			/// <summary>
			/// IL2CPP 编译配置。
			/// </summary>
			public Il2CppCompilerConfiguration Compiler { get; }

			/// <summary>
			/// 裁剪级别。
			/// </summary>
			public ManagedStrippingLevel Stripping { get; }

			/// <summary>
			/// Development 开关。
			/// </summary>
			public bool Development { get; }

			/// <summary>
			/// AllowDebugging 开关。
			/// </summary>
			public bool AllowDebugging { get; }
		}

		/// <summary>
		/// 是否已有待续跑构建，防止重复触发。
		/// </summary>
		/// <returns>是否存在待续跑构建。</returns>
		internal static bool HasPendingBuild() => SessionState.GetBool(PENDING_BUILD_KEY, false);

		/// <summary>
		/// Android 构建预检：只检查 Input Handling。签名在 player 步骤前按渠道身份应用并校验。
		/// </summary>
		/// <returns>是否通过。</returns>
		internal static bool CheckAndroidBuildPrerequisites()
		{
			return EnsureLegacyInputHandlerForBuild();
		}

		/// <summary>
		/// 按变体应用构建设置，并把渠道 defines 与变体宏合并；若脚本宏变化需要域重载，则写入 Pending 并返回 reloadRequired=true。
		/// </summary>
		/// <param name="target">目标平台。</param>
		/// <param name="variant">变体（dev / release）。</param>
		/// <param name="buildId">构建编号。</param>
		/// <param name="channelDefines">渠道显式宏。</param>
		/// <param name="original">无重载时返回原始设置，供构建后还原。</param>
		/// <param name="reloadRequired">是否需要等待域重载后续跑。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否成功应用。</returns>
		internal static bool ApplyVariantSettings(BuildTarget target, string variant, string buildId,
		                                          IReadOnlyList<string> channelDefines,
		                                          out BuildOriginalSettings original, out bool reloadRequired,
		                                          out string error)
		{
			original       = default;
			reloadRequired = false;
			error          = null;

			EBuildMode mode;
			if (string.Equals(variant, "dev", StringComparison.OrdinalIgnoreCase))
				mode = EBuildMode.Debug;
			else if (string.Equals(variant, "release", StringComparison.OrdinalIgnoreCase))
				mode = EBuildMode.Release;
			else
			{
				error = $"里程碑 1 暂不支持变体：{variant}（仅 dev / release）";
				return false;
			}

			if (!TryGetBuildPlatform(target, out var platform))
			{
				error = $"里程碑 1 暂不支持平台：{target}";
				return false;
			}

			if (!EnsureActiveBuildTarget(target))
			{
				error = $"当前构建目标平台不是 {target}";
				return false;
			}

			if (target == BuildTarget.Android && !CheckAndroidBuildPrerequisites())
			{
				error = "Android 构建预检未通过（Input Handling）";
				return false;
			}

			var profile  = BuildProfile.EnsureProfile();
			var settings = mode == EBuildMode.Debug ? profile.Debug : profile.Release;
			var group    = BuildPipeline.GetBuildTargetGroup(target);

			var originalSymbols        = PlayerSettings.GetScriptingDefineSymbolsForGroup(group);
			var originalCompiler       = PlayerSettings.GetIl2CppCompilerConfiguration(group);
			var originalStripping      = PlayerSettings.GetManagedStrippingLevel(group);
			var originalDevelopment    = EditorUserBuildSettings.development;
			var originalAllowDebugging = EditorUserBuildSettings.allowDebugging;
			var desiredSymbols         = ComposeSymbolString(originalSymbols, settings, channelDefines);

			if (desiredSymbols != originalSymbols)
			{
				SavePendingBuild(platform, mode, originalSymbols, originalCompiler, originalStripping,
					originalDevelopment, originalAllowDebugging, buildId);
				ApplyModeSettings(group, desiredSymbols, settings);
				// 宏 / IL2CPP / Development 必须落盘，避免后台重载前只存在于内存。
				AssetDatabase.SaveAssets();

				// 命令行/脚本触发时 Unity 不一定会立刻发现 define 变化；
				// 显式请求一次脚本重编译，确保域重载后 Pending 能续跑。
				UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
				reloadRequired = true;
				return true;
			}

			ApplyModeSettings(group, desiredSymbols, settings);
			// 宏 / IL2CPP / Development 必须落盘，避免后台重载前只存在于内存。
			AssetDatabase.SaveAssets();
			original = new BuildOriginalSettings(group, originalSymbols, originalCompiler, originalStripping,
				originalDevelopment, originalAllowDebugging);
			return true;
		}

		/// <summary>
		/// 还原变体设置。
		/// </summary>
		/// <param name="original">原始设置。</param>
		internal static void RestoreVariantSettings(BuildOriginalSettings original)
		{
			RestoreModeSettings(original.Group, original.Symbols, original.Compiler, original.Stripping,
				original.Development, original.AllowDebugging);
		}

		/// <summary>
		/// EmptyPkg 预检：按变体对应的运行期配置（dev→Test，release→Release）读取资源 CDN 根地址，
		/// 为空则构建前失败。通过 SerializedObject 读私有序列化字段，不修改资产。
		/// </summary>
		/// <param name="variant">构建变体（dev / release）。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否通过。</returns>
		internal static bool TryValidateEmptyPkgRuntimeConfig(string variant, out string error)
		{
			error = null;
			var isDev  = string.Equals(variant, "dev", StringComparison.OrdinalIgnoreCase);
			var path   = isDev ? GAME_SETTING_TEST_PATH : GAME_SETTING_RELEASE_PATH;
			var config = AssetDatabase.LoadAssetAtPath<GameSettingConfig>(path);
			if (config == null)
			{
				error = $"EmptyPkg 构建缺少运行期配置：{path}";
				return false;
			}

			var property = new SerializedObject(config).FindProperty("m_resCdnRootUrl");
			if (property == null)
			{
				error = $"运行期配置缺少 m_resCdnRootUrl 字段：{path}";
				return false;
			}

			if (string.IsNullOrEmpty(property.stringValue))
			{
				var configName = System.IO.Path.GetFileNameWithoutExtension(path);
				error = $"EmptyPkg 构建的 {configName}.m_resCdnRootUrl 为空：包内没有 bundle，资源必须从 CDN 下载。";
				return false;
			}

			return true;
		}

		/// <summary>
		/// 把 Unity 构建目标映射为内部平台枚举。
		/// </summary>
		/// <param name="target">Unity 构建目标。</param>
		/// <param name="platform">内部平台枚举。</param>
		/// <returns>是否支持。</returns>
		private static bool TryGetBuildPlatform(BuildTarget target, out EBuildPlatform platform)
		{
			switch (target)
			{
				case BuildTarget.Android:
					platform = EBuildPlatform.Android;
					return true;
				case BuildTarget.iOS:
					platform = EBuildPlatform.Ios;
					return true;
				case BuildTarget.StandaloneWindows64:
					platform = EBuildPlatform.Windows;
					return true;
				case BuildTarget.WebGL:
					platform = EBuildPlatform.WebGL;
					return true;
				default:
					platform = default;
					return false;
			}
		}
	}
}

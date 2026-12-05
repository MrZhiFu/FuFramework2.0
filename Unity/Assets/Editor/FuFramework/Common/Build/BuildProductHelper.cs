using System;
using System.Collections.Generic;
using System.IO;
using HybridCLR.Editor.Commands;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using GameSettingConfig = AOT.Framework.ModuleSetting.Runtime.GameSettingConfig;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产品帮助类（统一打包入口）。
	/// 功能：
	///     1. 按平台×模式（Debug / Release）执行完整打包管线：平台守卫 → 运行时配置校验 → 应用模式设置 → 热更链 → 资源包 → Player。
	///     2. 构建前后保存并恢复脚本宏、IL2CPP 编译配置、裁剪级别与 Development 开关，避免污染工程设置。
	///     3. 菜单入口见 BuildProductHelper.Menus.cs；小游戏骨架见 BuildProductHelper.MiniGame.cs；
	///        Player 产物核心见 BuildProductHelper.Player.cs；资源包构建见 BuildProductHelper.Resource.cs。
	/// 热更产物取源约定见 BuildHotfixHelper：热更 DLL 取 HybridCLRData/HotUpdateDlls，AOT 元数据按
	/// AOTGenericReferences.PatchedAOTAssemblyList 清单复制。
	/// </summary>
	public static partial class BuildProductHelper
	{
		/// <summary>
		/// Android 签名密钥文件路径（相对 Unity 工程根；Unity 会以 {inproject} 形式持久化，不绑定本机绝对路径。
		/// Tools 位于 Unity 工程根上一级，故需 ../。测试签名随仓库分发；正式发布前须换钥）
		/// </summary>
		private const string ANDROID_KEYSTORE_PATH = "../Tools/Keystore/user.keystore";

		/// <summary>
		/// Android 签名密钥别名
		/// </summary>
		private const string ANDROID_KEY_ALIAS = "fukey";

		/// <summary>
		/// Android 签名密钥库密码
		/// </summary>
		private const string ANDROID_KEYSTORE_PASS = "123456";

		/// <summary>
		/// Android 签名密钥别名密码
		/// </summary>
		private const string ANDROID_KEY_ALIAS_PASS = "123456";

		/// <summary>
		/// Release 模式运行时配置资产路径（正式服）。
		/// </summary>
		private const string GAME_SETTING_RELEASE_PATH = "Assets/Resources/GameSetting/GameSettingConfig_Release.asset";

		/// <summary>
		/// Debug 模式运行时配置资产路径（测试服）。
		/// </summary>
		private const string GAME_SETTING_TEST_PATH = "Assets/Resources/GameSetting/GameSettingConfig_Test.asset";

		/// <summary>
		/// 构建导出根目录
		/// </summary>
		private static string BuildRootPath => $"{GetProjectPath()}/Builds";

		/// <summary>
		/// 构建时间
		/// </summary>
		private static string s_buildTime;

		/// <summary>
		/// 受管脚本宏集合：构建时先全部移除，再追加当前模式宏。
		/// 含全部日志宏、网络请求/响应日志宏、SRDebugger 宏与环境宏；其余宏（如 ENABLE_UI_FAIRYGUI、MOREMOUNTAINS_*）保留不动。
		/// </summary>
		private static readonly string[] sr_managedSymbols =
		{
			"ENABLE_LOG",
			"ENABLE_INFO_AND_ABOVE_LOG",
			"ENABLE_DEBUG_AND_ABOVE_LOG",
			"ENABLE_WARNING_AND_ABOVE_LOG",
			"ENABLE_ERROR_AND_ABOVE_LOG",
			"ENABLE_FATAL_AND_ABOVE_LOG",
			"ENABLE_INFO_LOG",
			"ENABLE_DEBUG_LOG",
			"ENABLE_WARNING_LOG",
			"ENABLE_ERROR_LOG",
			"ENABLE_FATAL_LOG",
			"ENABLE_NETWORK_REQ_LOG",
			"ENABLE_NETWORK_RSP_LOG",
			"ENABLE_SRDEBUGGER",
			"BUILD_ENV_TEST",
			"BUILD_ENV_RELEASE",
		};

		static BuildProductHelper()
		{
			UpdateBuildTime();
		}

		/// <summary>
		/// 构建平台（内部枚举）。WeChat / Douyin 走小游戏骨架，其余走完整打包管线。
		/// </summary>
		private enum EBuildPlatform
		{
			/// <summary>
			/// Android
			/// </summary>
			Android,

			/// <summary>
			/// iOS
			/// </summary>
			Ios,

			/// <summary>
			/// Windows（StandaloneWindows64）
			/// </summary>
			Windows,

			/// <summary>
			/// WebGL
			/// </summary>
			WebGL,

			/// <summary>
			/// 微信小游戏
			/// </summary>
			WeChat,

			/// <summary>
			/// 抖音小游戏
			/// </summary>
			Douyin,
		}

		/// <summary>
		/// 构建模式。
		/// </summary>
		private enum EBuildMode
		{
			/// <summary>
			/// 调试模式
			/// </summary>
			Debug,

			/// <summary>
			/// 正式模式
			/// </summary>
			Release,
		}

		/// <summary>
		/// Player 产物形态
		/// </summary>
		private enum EPlayerOutput
		{
			/// <summary>
			/// 可执行文件（productName.exe）
			/// </summary>
			Exe,

			/// <summary>
			/// 应用包（productName.app）
			/// </summary>
			App,

			/// <summary>
			/// 单文件安装包（*.apk）
			/// </summary>
			Apk,

			/// <summary>
			/// 应用包（*.aab）
			/// </summary>
			Aab,

			/// <summary>
			/// 目录产物（WebGL/Xcode 工程）
			/// </summary>
			Directory,
		}

		/// <summary>
		/// 平台×模式构建入口：守卫 → 运行时配置校验 → 若需改脚本宏则记录待续跑请求并应用模式设置（改宏触发域重载会中断调用）→ 否则应用模式设置并直接执行管线。
		/// </summary>
		/// <param name="platform">目标平台</param>
		/// <param name="mode">构建模式</param>
		private static void BuildPlatform(EBuildPlatform platform, EBuildMode mode)
		{
			// 已有待续跑构建（等待域重载续跑或正在执行）时拒绝重复触发，避免 CLI 超时重发 / 连点产生双份产物。
			// 注：域重载后的续跑走 ExecutePendingBuild，不经过本入口，不会在此被误拦。
			if (SessionState.GetBool(PENDING_BUILD_KEY, false))
			{
				Debug.LogWarning("[BuildProductHelper] 已存在进行中的构建请求，本次触发已忽略，避免重复打包。");
				return;
			}

			var target = GetBuildTarget(platform);
			if (!EnsureActiveBuildTarget(target)) return;

			if (platform == EBuildPlatform.Android)
			{
				if (!EnsureLegacyInputHandlerForBuild()) return;
				if (!EnsureAndroidSigning()) return;
			}

			if (!ValidateRuntimeConfig(mode)) return;

			var profile  = BuildProfile.EnsureProfile();
			var settings = mode == EBuildMode.Debug ? profile.Debug : profile.Release;
			var group    = BuildPipeline.GetBuildTargetGroup(target);

			// 保存原设置，构建结束后恢复，避免污染工程（finally 保证异常路径也恢复）
			var originalSymbols        = PlayerSettings.GetScriptingDefineSymbolsForGroup(group);
			var originalCompiler       = PlayerSettings.GetIl2CppCompilerConfiguration(group);
			var originalStripping      = PlayerSettings.GetManagedStrippingLevel(group);
			var originalDevelopment    = EditorUserBuildSettings.development;
			var originalAllowDebugging = EditorUserBuildSettings.allowDebugging;

			var desiredSymbols = ComposeSymbolString(originalSymbols, settings);

			// 修改脚本宏会触发脚本重编译与域重载，当前调用会被中断：记录待执行请求，
			// 应用设置后由 ResumePendingBuild 在重载完成后续跑构建。
			if (desiredSymbols != originalSymbols)
			{
				SavePendingBuild(platform, mode, originalSymbols, originalCompiler, originalStripping, originalDevelopment, originalAllowDebugging);
				ApplyModeSettings(group, desiredSymbols, settings);
				return;
			}

			try
			{
				// 宏串未变化，不会触发域重载：此处直接应用模式设置，否则宏相等时 IL2CPP/裁剪/Development 从不生效。
				// 传入的 desiredSymbols 与原宏相同，写回不改变宏、不触发重编译；finally 负责构建后恢复。
				ApplyModeSettings(group, desiredSymbols, settings);
				ExecuteBuildPipeline(platform, mode, profile);
			}
			finally
			{
				RestoreModeSettings(group, originalSymbols, originalCompiler, originalStripping, originalDevelopment, originalAllowDebugging);
			}
		}

		/// <summary>
		/// 执行构建管线：热更产物 → 资源包 → Player（平台守卫与 Android 签名在此复检，供跨重载续跑路径使用）。
		/// </summary>
		/// <param name="platform">目标平台</param>
		/// <param name="mode">构建模式</param>
		/// <param name="profile">构建配置</param>
		private static void ExecuteBuildPipeline(EBuildPlatform platform, EBuildMode mode, BuildProfile profile)
		{
			var target = GetBuildTarget(platform);
			if (!EnsureActiveBuildTarget(target)) return;
			if (platform == EBuildPlatform.Android)
			{
				if (!EnsureLegacyInputHandlerForBuild()) return;
				if (!EnsureAndroidSigning()) return;
			}

			// 热更产物必须在资源包之前重建（DLL → 资源包顺序铁律）
			if (!CompileAndCopyHotfixInternal())
			{
				Debug.LogError("[BuildProductHelper] 热更产物准备失败，中止打包。");
				return;
			}

			if (profile.BuildResourceBundleBeforePlayer && !BuildResourceBundle())
			{
				Debug.LogError("[BuildProductHelper] 资源包构建失败，中止打包。");
				return;
			}

			BuildPlayer(target, ResolveOutputKind(platform), mode);
		}

		/// <summary>
		/// 计算应用模式设置后的脚本宏串：移除受管宏后追加当前模式宏，非受管宏保持不变。
		/// </summary>
		/// <param name="currentSymbols">当前脚本宏串</param>
		/// <param name="settings">模式设置</param>
		/// <returns>应用后的脚本宏串</returns>
		private static string ComposeSymbolString(string currentSymbols, BuildModeSettings settings)
		{
			var symbols = new List<string>(currentSymbols.Split(';'));

			// 先移除全部受管宏（含空串），保留 ENABLE_UI_FAIRYGUI、MOREMOUNTAINS_* 等非受管宏
			for (var i = symbols.Count - 1; i >= 0; i--)
			{
				if (string.IsNullOrEmpty(symbols[i]) || IsManagedSymbol(symbols[i])) symbols.RemoveAt(i);
			}

			var extraSymbols = settings.ExtraDefineSymbols;
			if (extraSymbols != null)
			{
				foreach (var symbol in extraSymbols)
				{
					if (string.IsNullOrEmpty(symbol) || symbols.Contains(symbol)) continue;
					symbols.Add(symbol);
				}
			}

			return string.Join(";", symbols);
		}

		/// <summary>
		/// 应用模式设置：写入脚本宏、IL2CPP 编译配置、裁剪级别与 Development 开关。
		/// </summary>
		/// <param name="group">目标平台的构建分组</param>
		/// <param name="symbols">应用后的脚本宏串</param>
		/// <param name="settings">模式设置</param>
		private static void ApplyModeSettings(BuildTargetGroup group, string symbols, BuildModeSettings settings)
		{
			PlayerSettings.SetScriptingDefineSymbolsForGroup(group, symbols);
			PlayerSettings.SetIl2CppCompilerConfiguration(group, settings.Il2CppCompiler);
			PlayerSettings.SetManagedStrippingLevel(group, settings.ManagedStripping);
			EditorUserBuildSettings.development    = settings.Development;
			EditorUserBuildSettings.allowDebugging = settings.AllowDebugging;
		}


		/// <summary>
		/// 恢复构建前的模式设置。
		/// </summary>
		/// <param name="group">目标平台的构建分组</param>
		/// <param name="symbols">原脚本宏串</param>
		/// <param name="compiler">原 IL2CPP 编译配置</param>
		/// <param name="stripping">原托管代码裁剪级别</param>
		/// <param name="development">原 Development 开关</param>
		/// <param name="allowDebugging">原脚本调试开关</param>
		private static void RestoreModeSettings(BuildTargetGroup group, string symbols, Il2CppCompilerConfiguration compiler, ManagedStrippingLevel stripping, bool development, bool allowDebugging)
		{
			PlayerSettings.SetScriptingDefineSymbolsForGroup(group, symbols);
			PlayerSettings.SetIl2CppCompilerConfiguration(group, compiler);
			PlayerSettings.SetManagedStrippingLevel(group, stripping);
			EditorUserBuildSettings.development    = development;
			EditorUserBuildSettings.allowDebugging = allowDebugging;
		}

		/// <summary>
		/// 判断是否属于构建管线的受管脚本宏。
		/// </summary>
		/// <param name="symbol">脚本宏</param>
		/// <returns>是否受管</returns>
		private static bool IsManagedSymbol(string symbol)
		{
			foreach (var managed in sr_managedSymbols)
			{
				if (managed == symbol) return true;
			}

			return false;
		}

		/// <summary>
		/// 校验运行时配置：Release 要求正式服配置存在且地址非空（不满足中止）；Debug 仅警告（不阻断）。
		/// </summary>
		/// <param name="mode">构建模式</param>
		/// <returns>是否通过</returns>
		private static bool ValidateRuntimeConfig(EBuildMode mode)
		{
			if (mode == EBuildMode.Release)
			{
				var releaseConfig = AssetDatabase.LoadAssetAtPath<GameSettingConfig>(GAME_SETTING_RELEASE_PATH);
				if (releaseConfig == null)
				{
					Debug.LogError($"[BuildProductHelper] Release 构建缺少正式服运行时配置:{GAME_SETTING_RELEASE_PATH}，已中止。请先创建并填写正式服配置。");
					return false;
				}

				if (string.IsNullOrEmpty(releaseConfig.ServerUrl) || string.IsNullOrEmpty(releaseConfig.ResCdnRootUrl))
				{
					Debug.LogError("[BuildProductHelper] Release 构建的正式服配置 ServerUrl / ResCdnRootUrl 不能为空，已中止。");
					return false;
				}

				return true;
			}

			var testConfig = AssetDatabase.LoadAssetAtPath<GameSettingConfig>(GAME_SETTING_TEST_PATH);
			if (testConfig == null)
			{
				Debug.LogWarning($"[BuildProductHelper] Debug 构建缺少测试服运行时配置:{GAME_SETTING_TEST_PATH}，将继续构建。");
				return true;
			}

			if (string.IsNullOrEmpty(testConfig.ServerUrl))
			{
				Debug.LogWarning("[BuildProductHelper] Debug 构建的测试服配置 ServerUrl 为空，将继续构建。");
			}

			return true;
		}

		/// <summary>
		/// 编译热更DLL并复制产物：HybridCLR/Compile → Copy Hotfix Code → Copy AOT Code。
		/// </summary>
		/// <returns>是否全部成功</returns>
		internal static bool CompileAndCopyHotfixInternal()
		{
			// CompileDll 按 Player 规则编译（UNITY_EDITOR 未定义），热更 DLL 输出到 HotUpdateDlls/{平台}
			CompileDllCommand.CompileDll(EditorUserBuildSettings.activeBuildTarget);

			if (!BuildHotfixHelper.CopyHotfixCode())
			{
				Debug.LogError("[BuildProductHelper] 复制热更 DLL 失败，中止热更链。");
				return false;
			}

			if (!BuildHotfixHelper.CopyAOTCode())
			{
				Debug.LogError("[BuildProductHelper] 复制 AOT 补充元数据失败，中止热更链。");
				return false;
			}

			return true;
		}

		/// <summary>
		/// 平台枚举映射到 Unity BuildTarget。
		/// </summary>
		/// <param name="platform">平台枚举</param>
		/// <returns>Unity 构建目标</returns>
		private static BuildTarget GetBuildTarget(EBuildPlatform platform)
		{
			switch (platform)
			{
				case EBuildPlatform.Android: return BuildTarget.Android;
				case EBuildPlatform.Ios:     return BuildTarget.iOS;
				case EBuildPlatform.Windows: return BuildTarget.StandaloneWindows64;
				case EBuildPlatform.WebGL:   return BuildTarget.WebGL;
				case EBuildPlatform.WeChat:
				case EBuildPlatform.Douyin:  return BuildTarget.WebGL;
				default:                     return BuildTarget.NoTarget;
			}
		}

		/// <summary>
		/// 按平台解析产物形态：Android 由配置的 AAB 开关决定，Windows 为 exe，其余为目录产物。
		/// </summary>
		/// <param name="platform">平台枚举</param>
		/// <returns>产物形态</returns>
		private static EPlayerOutput ResolveOutputKind(EBuildPlatform platform)
		{
			switch (platform)
			{
				case EBuildPlatform.Android:
					return BuildProfile.EnsureProfile().AndroidBuildAab ? EPlayerOutput.Aab : EPlayerOutput.Apk;
				case EBuildPlatform.Windows:
					return EPlayerOutput.Exe;
				default:
					return EPlayerOutput.Directory;
			}
		}

		/// <summary>
		/// 获取工程路径
		/// </summary>
		/// <returns>工程根目录（含结尾分隔符）</returns>
		private static string GetProjectPath() => Application.dataPath.Replace("Assets", string.Empty);

		/// <summary>
		/// 更新构建时间
		/// </summary>
		private static void UpdateBuildTime() => s_buildTime = DateTime.Now.ToString("yyyy-MM-dd-HH-mm-ss");

		/// <summary>
		/// 计算发布导出路径：Builds/目标平台/模式/应用标识Identifier/应用版本Version/平台特定命名（只计算，不创建目录；
		/// 容器由 EnsureOutputContainer 按产物形态创建）。
		/// </summary>
		/// <param name="target">目标平台</param>
		/// <param name="mode">构建模式</param>
		/// <returns>构建输出目录</returns>
		private static string BuildOutputPath(BuildTarget target, EBuildMode mode)
		{
			// 平台特定命名：Android/iOS 带各自 versionCode，桌面带应用版本
			string pathName;
			switch (target)
			{
				case BuildTarget.Android:
					pathName = $"{s_buildTime}_v_{PlayerSettings.bundleVersion}_code_{PlayerSettings.Android.bundleVersionCode}";
					break;
				case BuildTarget.iOS:
					pathName = $"{s_buildTime}_v_{PlayerSettings.bundleVersion}_code_{PlayerSettings.iOS.buildNumber}";
					break;
				case BuildTarget.StandaloneWindows:
				case BuildTarget.StandaloneWindows64:
				case BuildTarget.StandaloneOSX:
				case BuildTarget.WebGL:
				default:
					pathName = $"{s_buildTime}_v_{PlayerSettings.bundleVersion}";
					break;
			}

			return Path.Combine(BuildRootPath, target.ToString(), mode.ToString(), Application.identifier, Application.version, pathName);
		}
	}
}

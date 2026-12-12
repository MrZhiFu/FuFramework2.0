using HybridCLR.Editor.Commands;
using UnityEditor;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产品帮助类（编辑器构建的公共步骤）。
	/// 完整构建管线由 <see cref="BuildRunner"/> 执行；本类提供：
	///     1. 模式设置应用 / 恢复（脚本宏、IL2CPP 编译配置、裁剪级别、Development）。
	///     2. 热更产物准备与资源包 / Player 构建的公共能力。
	/// 单窗口入口见 Build/Window/BuildWindow.cs；Player 产物见 BuildProductHelper.Player.cs；
	/// 资源包构建见 BuildProductHelper.Resource.cs。热更产物取源约定见 BuildHotfixHelper。
	/// </summary>
	public static partial class BuildProductHelper
	{
		/// <summary>
		/// EmptyPkg 空包脚本宏：让 AOT 的 GameSetting 在非编辑器、非 WebGL 构建下强制 HostPlay。
		/// 属于受管宏，构建结束随变体设置还原，不会残留到后续包。
		/// </summary>
		internal const string EMPTY_PKG_DEFINE = "BUILD_SCOPE_EMPTY_PKG";

		/// <summary>
		/// PkgAndRes 包 + 资源脚本宏：内置首包作为基线，启动时检查 CDN 版本并热更。
		/// 属于受管宏，构建结束随变体设置还原，不会残留到后续包。
		/// </summary>
		internal const string PKG_AND_RES_DEFINE = "BUILD_SCOPE_PKG_AND_RES";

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
			"BUILD_SCOPE_EMPTY_PKG",
		};

		/// <summary>
		/// 构建平台（内部枚举）。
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
			/// 微信小游戏（骨架，暂无窗口入口）
			/// </summary>
			WeChat,

			/// <summary>
			/// 抖音小游戏（骨架，暂无窗口入口）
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

			// PlayerSettings 的修改需要落盘，否则编辑器重启后会读到构建期间的临时值。
			AssetDatabase.SaveAssets();
		}

		/// <summary>
		/// 编译热更 DLL 并复制产物：HybridCLR/Compile → 复制 Hotfix → 复制 AOT。
		/// </summary>
		/// <returns>是否全部成功</returns>
		internal static bool CompileAndCopyHotfixInternal()
		{
			// CompileDll 按 Player 规则编译（UNITY_EDITOR 未定义），热更 DLL 输出到 HotUpdateDlls/{平台}
			CompileDllCommand.CompileDll(EditorUserBuildSettings.activeBuildTarget);

			if (!BuildHotfixHelper.CopyHotfixCode())
			{
				FuLogger.LogError("复制热更 DLL 失败，中止热更链。");
				return false;
			}

			if (!BuildHotfixHelper.CopyAOTCode())
			{
				FuLogger.LogError("复制 AOT 补充元数据失败，中止热更链。");
				return false;
			}

			return true;
		}

		/// <summary>
		/// 更新热更代码产物（编译 + 复制 Hotfix/AOT），不执行资源包与 Player；供构建窗口的热更工具调用。
		/// </summary>
		/// <returns>是否全部成功</returns>
		public static bool CompileAndCopyHotfix()
		{
			return CompileAndCopyHotfixInternal();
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

	}
}

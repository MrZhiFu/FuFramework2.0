using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产品帮助类——跨域重载续跑部分。
	/// 修改脚本宏会触发脚本重编译与域重载，并中断正在执行的菜单调用；
	/// 因此构建入口在改宏前把请求写入 SessionState，重载完成后由 ResumePendingBuild 续跑构建。
	/// </summary>
	public static partial class BuildProductHelper
	{
		/// <summary>
		/// 待续跑构建请求标记（SessionState，跨域重载保留；修改脚本宏会触发域重载并中断当前调用）。
		/// </summary>
		private const string PENDING_BUILD_KEY = "FuFramework.Build.Pending";

		/// <summary>
		/// 待续跑构建请求：平台。
		/// </summary>
		private const string PENDING_PLATFORM_KEY = "FuFramework.Build.Pending.Platform";

		/// <summary>
		/// 待续跑构建请求：模式。
		/// </summary>
		private const string PENDING_MODE_KEY = "FuFramework.Build.Pending.Mode";

		/// <summary>
		/// 待续跑构建请求：原脚本宏。
		/// </summary>
		private const string PENDING_SYMBOLS_KEY = "FuFramework.Build.Pending.OriginalSymbols";

		/// <summary>
		/// 待续跑构建请求：原 IL2CPP 编译配置。
		/// </summary>
		private const string PENDING_COMPILER_KEY = "FuFramework.Build.Pending.OriginalCompiler";

		/// <summary>
		/// 待续跑构建请求：原裁剪级别。
		/// </summary>
		private const string PENDING_STRIPPING_KEY = "FuFramework.Build.Pending.OriginalStripping";

		/// <summary>
		/// 待续跑构建请求：原 Development 开关。
		/// </summary>
		private const string PENDING_DEVELOPMENT_KEY = "FuFramework.Build.Pending.OriginalDevelopment";

		/// <summary>
		/// 待续跑构建请求：原 AllowDebugging 开关。
		/// </summary>
		private const string PENDING_ALLOW_DEBUGGING_KEY = "FuFramework.Build.Pending.OriginalAllowDebugging";

		/// <summary>
		/// 记录待续跑构建请求（改宏触发域重载后由 ResumePendingBuild 读取）。
		/// </summary>
		/// <param name="platform">目标平台</param>
		/// <param name="mode">构建模式</param>
		/// <param name="symbols">原脚本宏串</param>
		/// <param name="compiler">原 IL2CPP 编译配置</param>
		/// <param name="stripping">原裁剪级别</param>
		/// <param name="development">原 Development 开关</param>
		/// <param name="allowDebugging">原 AllowDebugging 开关</param>
		private static void SavePendingBuild(EBuildPlatform platform, EBuildMode mode, string symbols, Il2CppCompilerConfiguration compiler, ManagedStrippingLevel stripping, bool development, bool allowDebugging)
		{
			SessionState.SetBool(PENDING_BUILD_KEY, true);
			SessionState.SetInt(PENDING_PLATFORM_KEY, (int)platform);
			SessionState.SetInt(PENDING_MODE_KEY, (int)mode);
			SessionState.SetString(PENDING_SYMBOLS_KEY, symbols);
			SessionState.SetInt(PENDING_COMPILER_KEY, (int)compiler);
			SessionState.SetInt(PENDING_STRIPPING_KEY, (int)stripping);
			SessionState.SetBool(PENDING_DEVELOPMENT_KEY, development);
			SessionState.SetBool(PENDING_ALLOW_DEBUGGING_KEY, allowDebugging);
		}

		/// <summary>
		/// 清除待续跑构建请求。
		/// </summary>
		private static void ClearPendingBuild()
		{
			SessionState.EraseBool(PENDING_BUILD_KEY);
			SessionState.EraseInt(PENDING_PLATFORM_KEY);
			SessionState.EraseInt(PENDING_MODE_KEY);
			SessionState.EraseString(PENDING_SYMBOLS_KEY);
			SessionState.EraseInt(PENDING_COMPILER_KEY);
			SessionState.EraseInt(PENDING_STRIPPING_KEY);
			SessionState.EraseBool(PENDING_DEVELOPMENT_KEY);
			SessionState.EraseBool(PENDING_ALLOW_DEBUGGING_KEY);
		}

		/// <summary>
		/// 域重载后恢复在线时，若存在待续跑构建请求则调度执行。
		/// </summary>
		[InitializeOnLoadMethod]
		private static void ResumePendingBuild()
		{
			if (!SessionState.GetBool(PENDING_BUILD_KEY, false)) return;

			EditorApplication.delayCall -= ExecutePendingBuild;
			EditorApplication.delayCall += ExecutePendingBuild;
		}

		/// <summary>
		/// 执行待续跑构建：等待编译/资源更新结束后执行管线，完成或中止后恢复原设置。
		/// </summary>
		private static void ExecutePendingBuild()
		{
			if (!SessionState.GetBool(PENDING_BUILD_KEY, false)) return;

			// 重载后可能仍在编译或导入资源，等空闲后再继续
			if (EditorApplication.isCompiling || EditorApplication.isUpdating)
			{
				EditorApplication.delayCall += ExecutePendingBuild;
				return;
			}

			var platform       = (EBuildPlatform)SessionState.GetInt(PENDING_PLATFORM_KEY, (int)EBuildPlatform.Android);
			var mode           = (EBuildMode)SessionState.GetInt(PENDING_MODE_KEY, (int)EBuildMode.Debug);
			var symbols        = SessionState.GetString(PENDING_SYMBOLS_KEY, string.Empty);
			var compiler       = (Il2CppCompilerConfiguration)SessionState.GetInt(PENDING_COMPILER_KEY, (int)Il2CppCompilerConfiguration.Release);
			var stripping      = (ManagedStrippingLevel)SessionState.GetInt(PENDING_STRIPPING_KEY, (int)ManagedStrippingLevel.Medium);
			var development    = SessionState.GetBool(PENDING_DEVELOPMENT_KEY, false);
			var allowDebugging = SessionState.GetBool(PENDING_ALLOW_DEBUGGING_KEY, false);

			var target = GetBuildTarget(platform);
			var group  = BuildPipeline.GetBuildTargetGroup(target);

			// 先清请求再执行，避免失败时重复触发
			ClearPendingBuild();

			try
			{
				if (EditorApplication.isPlaying)
				{
					Debug.LogError("[BuildProductHelper] 待续跑构建时编辑器处于 Play 模式，已中止。");
					return;
				}

				ExecuteBuildPipeline(platform, mode, BuildProfile.EnsureProfile());
			}
			finally
			{
				RestoreModeSettings(group, symbols, compiler, stripping, development, allowDebugging);
			}
		}
	}
}

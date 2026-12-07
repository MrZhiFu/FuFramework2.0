using System;
using UnityEditor;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产品帮助类——跨域重载续跑部分。
	/// 修改脚本宏会触发脚本重编译与域重载，并中断正在执行的菜单调用；
	/// 因此构建入口在改宏前把请求同时写入 SessionState（跨域重载）与 EditorPrefs（跨编辑器重启），
	/// 重载完成后由 ResumePendingBuild 续跑构建；若编辑器在待构建期间被关闭，下次启动时按 EditorPrefs 恢复原设置。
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
		/// 待续跑构建请求：构建编号（构建订单入口使用；为空表示旧菜单路径）。
		/// </summary>
		private const string PENDING_BUILD_ID_KEY = "FuFramework.Build.Pending.BuildId";

		/// <summary>
		/// 当前待续跑构建的编号；旧菜单路径或没有待续跑构建时为空串，供构建窗口显示。
		/// </summary>
		internal static string CurrentPendingBuildId => SessionState.GetString(PENDING_BUILD_ID_KEY, string.Empty);

		/// <summary>
		/// EditorPrefs 键后缀：是否存在待续跑构建请求标记（跨编辑器重启保留，用于判断上次是否在待构建期间关闭）。
		/// </summary>
		private const string PENDING_PREFS_FLAG_SUFFIX = "Flag";

		/// <summary>
		/// EditorPrefs 键后缀：目标平台。
		/// </summary>
		private const string PENDING_PREFS_PLATFORM_SUFFIX = "Platform";

		/// <summary>
		/// EditorPrefs 键后缀：原脚本宏。
		/// </summary>
		private const string PENDING_PREFS_SYMBOLS_SUFFIX = "OriginalSymbols";

		/// <summary>
		/// EditorPrefs 键后缀：原 IL2CPP 编译配置。
		/// </summary>
		private const string PENDING_PREFS_COMPILER_SUFFIX = "OriginalCompiler";

		/// <summary>
		/// EditorPrefs 键后缀：原裁剪级别。
		/// </summary>
		private const string PENDING_PREFS_STRIPPING_SUFFIX = "OriginalStripping";

		/// <summary>
		/// EditorPrefs 键后缀：原 Development 开关。
		/// </summary>
		private const string PENDING_PREFS_DEVELOPMENT_SUFFIX = "OriginalDevelopment";

		/// <summary>
		/// EditorPrefs 键后缀：原 AllowDebugging 开关。
		/// </summary>
		private const string PENDING_PREFS_ALLOW_DEBUGGING_SUFFIX = "OriginalAllowDebugging";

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
		/// <param name="buildId">构建订单编号；旧菜单路径传空串</param>
		private static void SavePendingBuild(EBuildPlatform platform, EBuildMode mode, string symbols, Il2CppCompilerConfiguration compiler, ManagedStrippingLevel stripping, bool development, bool allowDebugging, string buildId = "")
		{
			SessionState.SetBool(PENDING_BUILD_KEY, true);
			SessionState.SetInt(PENDING_PLATFORM_KEY, (int)platform);
			SessionState.SetInt(PENDING_MODE_KEY, (int)mode);
			SessionState.SetString(PENDING_SYMBOLS_KEY, symbols);
			SessionState.SetInt(PENDING_COMPILER_KEY, (int)compiler);
			SessionState.SetInt(PENDING_STRIPPING_KEY, (int)stripping);
			SessionState.SetBool(PENDING_DEVELOPMENT_KEY, development);
			SessionState.SetBool(PENDING_ALLOW_DEBUGGING_KEY, allowDebugging);
			SessionState.SetString(PENDING_BUILD_ID_KEY, buildId ?? string.Empty);

			// 同时写 EditorPrefs：SessionState 只活到编辑器关闭，中途退出编辑器会丢失原设置，
			// 导致宏 / IL2CPP / Development 被永久遗留；EditorPrefs 跨重启保留，供下次启动恢复。
			EditorPrefs.SetBool(PendingPrefsKey(PENDING_PREFS_FLAG_SUFFIX), true);
			EditorPrefs.SetInt(PendingPrefsKey(PENDING_PREFS_PLATFORM_SUFFIX), (int)platform);
			EditorPrefs.SetString(PendingPrefsKey(PENDING_PREFS_SYMBOLS_SUFFIX), symbols);
			EditorPrefs.SetInt(PendingPrefsKey(PENDING_PREFS_COMPILER_SUFFIX), (int)compiler);
			EditorPrefs.SetInt(PendingPrefsKey(PENDING_PREFS_STRIPPING_SUFFIX), (int)stripping);
			EditorPrefs.SetBool(PendingPrefsKey(PENDING_PREFS_DEVELOPMENT_SUFFIX), development);
			EditorPrefs.SetBool(PendingPrefsKey(PENDING_PREFS_ALLOW_DEBUGGING_SUFFIX), allowDebugging);
		}

		/// <summary>
		/// 清除待续跑构建请求（SessionState 与 EditorPrefs 一并清除）。
		/// </summary>
		private static void ClearPendingBuild()
		{
			ClearPendingSessionState();
			ClearPendingPrefs();
		}

		/// <summary>
		/// 只清除 SessionState 中的待续跑请求，保留 EditorPrefs 的原设置备份。
		/// 构建订单续跑期间编辑器被杀掉时，下次启动仍能恢复原设置。
		/// </summary>
		private static void ClearPendingSessionState()
		{
			SessionState.EraseBool(PENDING_BUILD_KEY);
			SessionState.EraseInt(PENDING_PLATFORM_KEY);
			SessionState.EraseInt(PENDING_MODE_KEY);
			SessionState.EraseString(PENDING_SYMBOLS_KEY);
			SessionState.EraseInt(PENDING_COMPILER_KEY);
			SessionState.EraseInt(PENDING_STRIPPING_KEY);
			SessionState.EraseBool(PENDING_DEVELOPMENT_KEY);
			SessionState.EraseBool(PENDING_ALLOW_DEBUGGING_KEY);
			SessionState.EraseString(PENDING_BUILD_ID_KEY);
		}

		/// <summary>
		/// 清除 EditorPrefs 中的原设置备份。
		/// </summary>
		private static void ClearPendingPrefs()
		{
			EditorPrefs.DeleteKey(PendingPrefsKey(PENDING_PREFS_FLAG_SUFFIX));
			EditorPrefs.DeleteKey(PendingPrefsKey(PENDING_PREFS_PLATFORM_SUFFIX));
			EditorPrefs.DeleteKey(PendingPrefsKey(PENDING_PREFS_SYMBOLS_SUFFIX));
			EditorPrefs.DeleteKey(PendingPrefsKey(PENDING_PREFS_COMPILER_SUFFIX));
			EditorPrefs.DeleteKey(PendingPrefsKey(PENDING_PREFS_STRIPPING_SUFFIX));
			EditorPrefs.DeleteKey(PendingPrefsKey(PENDING_PREFS_DEVELOPMENT_SUFFIX));
			EditorPrefs.DeleteKey(PendingPrefsKey(PENDING_PREFS_ALLOW_DEBUGGING_SUFFIX));
		}

		/// <summary>
		/// 待续跑构建的一次性 update 回调槽位；后台也会 tick，避免依赖编辑器聚焦。
		/// </summary>
		private static EditorApplication.CallbackFunction s_pendingTick;

		/// <summary>
		/// 把待续跑构建排到下一次编辑器 update 执行（去重；执行前先移除自身）。
		/// </summary>
		private static void SchedulePendingTick()
		{
			if (s_pendingTick != null) return;
			s_pendingTick = () =>
			{
				EditorApplication.update -= s_pendingTick;
				s_pendingTick = null;
				ExecutePendingBuild();
			};
			EditorApplication.update += s_pendingTick;
		}

		/// <summary>
		/// 域重载后恢复在线时，按标记来源决定续跑或恢复：
		///     SessionState 有标记 → 域重载（编辑器未关闭），按原逻辑调度续跑构建；
		///     仅 EditorPrefs 有标记 → 编辑器曾在待构建期间关闭后重启，恢复原设置并清理，不自动续跑。
		/// </summary>
		[InitializeOnLoadMethod]
		private static void ResumePendingBuild()
		{
			var hasSessionPending = SessionState.GetBool(PENDING_BUILD_KEY, false);
			if (hasSessionPending)
			{
				SchedulePendingTick();
				return;
			}

			if (!EditorPrefs.GetBool(PendingPrefsKey(PENDING_PREFS_FLAG_SUFFIX), false)) return;

			// 编辑器重启后 SessionState 已清空，项目仍停留在构建时写入的模式设置，需还原原设置。
			FuLogger.LogWarning("检测到上次在待构建期间关闭了编辑器，已恢复构建前的脚本宏 / IL2CPP / Development 设置；本次不会自动续跑构建。");
			RestorePersistedPendingSettings();
			ClearPendingBuild();
		}

		/// <summary>
		/// 生成带工程区分的 EditorPrefs 键：同机多工程共用一份 EditorPrefs，需避免键互相覆盖。
		/// </summary>
		/// <param name="suffix">键后缀</param>
		/// <returns>带工程哈希前缀的 EditorPrefs 键</returns>
		private static string PendingPrefsKey(string suffix)
		{
			// FNV-1a 稳定哈希工程路径：不用 string.GetHashCode（可能按进程随机化，跨重启不稳定）。
			var projectPath = Application.dataPath;
			var hash        = 2166136261u;
			unchecked
			{
				for (var i = 0; i < projectPath.Length; i++)
				{
					hash ^= (uint)projectPath[i];
					hash *= 16777619u;
				}
			}

			return $"FuFramework.Build.Pending.{hash:X8}.{suffix}";
		}

		/// <summary>
		/// 按 EditorPrefs 中保存的原设置恢复工程配置（编辑器重启后调用），不续跑构建。
		/// </summary>
		private static void RestorePersistedPendingSettings()
		{
			var platform       = (EBuildPlatform)EditorPrefs.GetInt(PendingPrefsKey(PENDING_PREFS_PLATFORM_SUFFIX), (int)EBuildPlatform.Android);
			var symbols        = EditorPrefs.GetString(PendingPrefsKey(PENDING_PREFS_SYMBOLS_SUFFIX), string.Empty);
			var compiler       = (Il2CppCompilerConfiguration)EditorPrefs.GetInt(PendingPrefsKey(PENDING_PREFS_COMPILER_SUFFIX), (int)Il2CppCompilerConfiguration.Release);
			var stripping      = (ManagedStrippingLevel)EditorPrefs.GetInt(PendingPrefsKey(PENDING_PREFS_STRIPPING_SUFFIX), (int)ManagedStrippingLevel.Medium);
			var development    = EditorPrefs.GetBool(PendingPrefsKey(PENDING_PREFS_DEVELOPMENT_SUFFIX), false);
			var allowDebugging = EditorPrefs.GetBool(PendingPrefsKey(PENDING_PREFS_ALLOW_DEBUGGING_SUFFIX), false);

			var target = GetBuildTarget(platform);
			var group  = BuildPipeline.GetBuildTargetGroup(target);

			RestoreModeSettings(group, symbols, compiler, stripping, development, allowDebugging);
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
				SchedulePendingTick();
				return;
			}

			var platform       = (EBuildPlatform)SessionState.GetInt(PENDING_PLATFORM_KEY, (int)EBuildPlatform.Android);
			var mode           = (EBuildMode)SessionState.GetInt(PENDING_MODE_KEY, (int)EBuildMode.Debug);
			var symbols        = SessionState.GetString(PENDING_SYMBOLS_KEY, string.Empty);
			var compiler       = (Il2CppCompilerConfiguration)SessionState.GetInt(PENDING_COMPILER_KEY, (int)Il2CppCompilerConfiguration.Release);
			var stripping      = (ManagedStrippingLevel)SessionState.GetInt(PENDING_STRIPPING_KEY, (int)ManagedStrippingLevel.Medium);
			var development    = SessionState.GetBool(PENDING_DEVELOPMENT_KEY, false);
			var allowDebugging = SessionState.GetBool(PENDING_ALLOW_DEBUGGING_KEY, false);
			var buildId        = SessionState.GetString(PENDING_BUILD_ID_KEY, string.Empty);

			var target = GetBuildTarget(platform);
			var group  = BuildPipeline.GetBuildTargetGroup(target);

			// 构建订单路径：只清 SessionState，保留 EditorPrefs 的原设置备份。
			// 续跑期间编辑器被杀掉时，下次启动仍能按 EditorPrefs 恢复原设置。
			if (!string.IsNullOrEmpty(buildId))
			{
				ClearPendingSessionState();
				var resumed = EBuildRunResult.Failed;
				try
				{
					if (EditorApplication.isPlaying)
					{
						FuLogger.LogError("待续跑构建时编辑器处于 Play 模式，已中止。");
					}
					else
					{
						resumed = BuildRunner.Resume(buildId);
						if (resumed != EBuildRunResult.Succeeded)
							FuLogger.LogError($"构建订单续跑未成功：{buildId}（{resumed}）");
					}
				}
				catch (Exception e)
				{
					FuLogger.LogError($"构建订单续跑异常：{buildId}（{e.Message}）");
				}
				finally
				{
					ClearPendingPrefs();
					RestoreModeSettings(group, symbols, compiler, stripping, development, allowDebugging);
				}

				// batchmode：续跑结束即写退出码（CI 依赖）；在线编辑器不退出。
				if (Application.isBatchMode)
					EditorApplication.Exit(resumed == EBuildRunResult.Succeeded ? 0 : 1);
				return;
			}

			// 旧菜单路径：先清 SessionState 避免失败时重复触发；EditorPrefs 的原设置备份必须保留到构建结束，
			// 构建中编辑器被杀掉时，下次启动仍能按 EditorPrefs 恢复原设置（与构建订单路径一致）。
			ClearPendingSessionState();
			try
			{
				if (EditorApplication.isPlaying)
				{
					FuLogger.LogError("待续跑构建时编辑器处于 Play 模式，已中止。");
					return;
				}

				ExecuteBuildPipeline(platform, mode, BuildProfile.EnsureProfile());
			}
			finally
			{
				RestoreModeSettings(group, symbols, compiler, stripping, development, allowDebugging);
				ClearPendingPrefs();
			}
		}
	}
}

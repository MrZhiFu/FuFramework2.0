using System;
using System.IO;
using AOT.Framework.Core.Log;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public sealed partial class BuildWindow
	{
		/// <summary>
		/// 绘制热更工具区：更新热更代码产物或单独复制，不执行资源包与 Player。
		/// </summary>
		private void DrawHotfixTools()
		{
			EditorGUILayout.Space(16f);
			m_showHotfixTools = BuildEditorGui.DrawFoldoutHeader(m_showHotfixTools, "热更工具（排障）");
			if (!m_showHotfixTools) return;

			var active = EditorUserBuildSettings.activeBuildTarget;
			EditorGUILayout.HelpBox($"使用当前激活平台 {active}；不会执行资源包与 Player。", MessageType.Info);

			var blockers = CollectBlockers();
			var canRun   = blockers.Count == 0;
			using (new EditorGUI.DisabledScope(!canRun))
			{
				if (GUILayout.Button("更新热更代码产物 -> Bundle目录（编译 + 复制HotfixDLL + 复制补充元数据AotDLL）"))
					RunHotfixTool(BuildProductHelper.CompileAndCopyHotfix, "热更产物");
				if (GUILayout.Button("仅复制HotfixDLL -> Bundle目录"))
					RunHotfixTool(BuildHotfixHelper.CopyHotfixCode, "热更 DLL");
				if (GUILayout.Button("仅复制补充元数据AotDLL -> Bundle目录"))
					RunHotfixTool(BuildHotfixHelper.CopyAOTCode, "AOT DLL");
			}

			if (!canRun) EditorGUILayout.HelpBox(JoinLines(blockers), MessageType.Warning);
		}

		/// <summary>
		/// 执行一个热更工具并提示结果。
		/// </summary>
		/// <param name="action">工具方法；返回是否成功。</param>
		/// <param name="name">工具名称。</param>
		private static void RunHotfixTool(Func<bool> action, string name)
		{
			try
			{
				var succeeded = action();
				if (succeeded)
				{
					FuLogger.LogInfo($"{name}更新完成。");
					EditorUtility.DisplayDialog("完成", $"{name}已更新。", "确定");
					return;
				}

				FuLogger.LogError($"{name}更新失败。");
				EditorUtility.DisplayDialog("失败", $"{name}更新失败，详见 Console。", "确定");
			}
			catch (Exception e)
			{
				FuLogger.LogError($"{name}更新异常：{e.Message}");
				EditorUtility.DisplayDialog("失败", $"{name}更新异常：{e.Message}", "确定");
			}
		}

		/// <summary>
		/// 拼接预计输出目录（仅展示，实际时间戳目录由 BuildRunner 生成）。
		/// </summary>
		/// <returns>预计输出目录文本。</returns>
		private string BuildExpectedOutputPreview()
		{
			var root     = string.IsNullOrEmpty(m_request.OutputRoot) ? "Builds" : m_request.OutputRoot;
			var rootFull = Path.IsPathRooted(root) ? root : Path.Combine(BuildStateStore.ProjectRoot, root);

			var platform   = CurrentPlatform;
			var platformId = platform != null ? platform.PlatformId : m_request.Platform;

			// ResOnly 不出 Player，产物是资源目录（Bundles/{BuildTarget}/DefaultPackage/{版本}）。
			if (string.Equals(m_request.Scope, BuildRequest.SCOPE_RES_ONLY, StringComparison.OrdinalIgnoreCase))
			{
				var buildTargetName = platform != null ? platform.BuildTarget.ToString() : m_request.Platform;
				return Path.Combine(BuildStateStore.ProjectRoot, "Bundles", buildTargetName, "DefaultPackage", "（时间戳）");
			}

			var channel = CurrentChannel;
			var applicationId = channel != null && !string.IsNullOrEmpty(channel.ApplicationId)
				? channel.ApplicationId
				: platform != null
					? PlayerSettings.GetApplicationIdentifier(BuildPipeline.GetBuildTargetGroup(platform.BuildTarget))
					: "-";

			var version   = string.IsNullOrEmpty(m_request.Version) ? PlayerSettings.bundleVersion : m_request.Version;
			var directory = Path.Combine(rootFull, platformId, m_request.Scope, m_request.Variant, applicationId, version);
			return Path.Combine(directory, "（时间戳）");
		}

		/// <summary>
		/// 计算本次构建实际使用的构建号：填了锁定值用锁定值，否则取当前平台 PlayerSettings 的值。
		/// </summary>
		/// <returns>构建号文本；平台没有构建号时返回「-」。</returns>
		private string ResolveSummaryBuildNumber()
		{
			if (m_request.BuildNumber > 0) return m_request.BuildNumber.ToString();

			var platform = CurrentPlatform;
			if (platform == null) return "-";

			switch (platform.BuildTarget)
			{
				case BuildTarget.Android:
					return PlayerSettings.Android.bundleVersionCode.ToString();
				case BuildTarget.iOS:
					return string.IsNullOrEmpty(PlayerSettings.iOS.buildNumber) ? "-" : PlayerSettings.iOS.buildNumber;
				default:
					return "-";
			}
		}

	}
}

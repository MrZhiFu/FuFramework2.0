using System;
using UnityEditor;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public sealed partial class BuildWindow
	{
		/// <summary>
		/// 回滚发布状态显示文案（与值数组同序）。
		/// </summary>
		private static readonly string[] sr_rollbackStatusLabels = { "release（正式）", "gray（灰度）", "disabled（禁用）" };

		/// <summary>
		/// 回滚发布状态值（与文案数组同序）。
		/// </summary>
		private static readonly string[] sr_rollbackStatusValues =
		{
			BuildUploader.PUBLISH_STATUS_RELEASE,
			BuildUploader.PUBLISH_STATUS_GRAY,
			BuildUploader.PUBLISH_STATUS_DISABLED,
		};

		/// <summary>
		/// 绘制回滚面板：罗列本地已上传的历史资源版本，可发布所选版本更新线上版本号（未上传的版本不列出）。
		/// </summary>
		private void DrawRollbackPanel()
		{
			BuildEditorGui.DrawSectionHeader("发布指定版本（回滚）");

			var platform = CurrentPlatform;
			if (platform == null)
			{
				EditorGUILayout.LabelField("(当前没有可用平台)");
				return;
			}

			var environment = CurrentEnvironment;
			var appVersion  = string.IsNullOrEmpty(m_request.Version) ? PlayerSettings.bundleVersion : m_request.Version;
			var envId       = environment != null ? environment.EnvironmentId : string.Empty;
			EnsureVersionOptions(platform.PlatformId, envId, appVersion);

			EditorGUILayout.BeginHorizontal();
			if (GUILayout.Button("刷新本地版本列表", GUILayout.Width(160f)))
				RefreshVersionOptions(environment, platform.PlatformId, appVersion);
			EditorGUILayout.EndHorizontal();

			if (m_versionOptions.Count == 0)
			{
				EditorGUILayout.LabelField("本地没有已上传、可发布的资源版本目录。");
				return;
			}

			var labels = new string[m_versionOptions.Count];
			for (var i = 0; i < labels.Length; i++)
				labels[i] = $"{m_versionOptions[i].Version}（{m_versionOptions[i].Time:yyyy-MM-dd HH:mm:ss}）";

			if (m_selectedVersionIndex >= m_versionOptions.Count) m_selectedVersionIndex = 0;
			m_selectedVersionIndex = EditorGUILayout.Popup("资源版本", m_selectedVersionIndex, labels);

			// 环境变化时清空灰度参数，避免把测试环境的 salt/白名单带到正式环境。
			var rollbackEnvId = environment != null ? environment.EnvironmentId : string.Empty;
			if (!string.Equals(m_rollbackGrayEnvironment, rollbackEnvId, StringComparison.Ordinal))
			{
				m_rollbackGrayEnvironment = rollbackEnvId;
				m_rollbackGrayRatio       = 0;
				m_rollbackGraySalt        = string.Empty;
				m_rollbackGrayWhitelist   = string.Empty;
			}

			// release 切主指针；gray 只写灰度配置、不动主指针；disabled 只记录。
			if (m_rollbackStatusIndex >= sr_rollbackStatusLabels.Length) m_rollbackStatusIndex = 0;
			m_rollbackStatusIndex = EditorGUILayout.Popup("发布状态", m_rollbackStatusIndex, sr_rollbackStatusLabels);

			var isGray = string.Equals(sr_rollbackStatusValues[m_rollbackStatusIndex], BuildUploader.PUBLISH_STATUS_GRAY,
				StringComparison.OrdinalIgnoreCase);
			using (new EditorGUI.DisabledScope(!isGray))
			{
				m_rollbackGrayRatio     = EditorGUILayout.IntSlider("灰度比例", m_rollbackGrayRatio, 0, 100);
				m_rollbackGraySalt      = EditorGUILayout.TextField("灰度 Salt", m_rollbackGraySalt);
				m_rollbackGrayWhitelist = EditorGUILayout.TextField("灰度白名单", m_rollbackGrayWhitelist);
			}

			var canPublish  = environment != null && environment.BundleUploadMode != EBundleUploadMode.None;
			if (!canPublish) EditorGUILayout.HelpBox("当前环境未配置上传方式，无法发布。", MessageType.Warning);

			using (new EditorGUI.DisabledScope(!canPublish))
			{
				if (GUILayout.Button("发布所选版本")) PublishSelectedVersion(platform, environment);
			}
		}

		/// <summary>
		/// 平台/环境/App 版本未变时复用缓存；任一变化时重新扫描本地版本。
		/// </summary>
		/// <param name="platformId">平台编号。</param>
		/// <param name="environmentId">环境编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		private void EnsureVersionOptions(string platformId, string environmentId, string appVersion)
		{
			if (string.Equals(m_versionListPlatform, platformId, StringComparison.Ordinal) &&
			    string.Equals(m_versionListEnvironment, environmentId, StringComparison.Ordinal) &&
			    string.Equals(m_versionListAppVersion, appVersion, StringComparison.Ordinal)) return;
			RefreshVersionOptions(CurrentEnvironment, platformId, appVersion);
		}

		/// <summary>
		/// 重新扫描当前平台/环境的本地资源版本目录，只保留已上传且未禁用的版本。
		/// </summary>
		/// <param name="environment">当前环境。</param>
		/// <param name="platformId">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		private void RefreshVersionOptions(BuildEnvironmentDefinition environment, string platformId, string appVersion)
		{
			m_versionOptions.Clear();
			var versions = BuildUploader.ListUploadedVersions(environment, platformId, appVersion);
			for (var i = 0; i < versions.Count; i++) m_versionOptions.Add(versions[i]);
			m_versionListPlatform    = platformId;
			m_versionListEnvironment = environment != null ? environment.EnvironmentId : string.Empty;
			m_versionListAppVersion  = appVersion;
			if (m_selectedVersionIndex >= m_versionOptions.Count) m_selectedVersionIndex = 0;
		}

		/// <summary>
		/// 发布回滚面板当前选中的版本，并用弹窗反馈结果。
		/// </summary>
		/// <param name="platform">平台定义。</param>
		/// <param name="environment">环境定义。</param>
		private void PublishSelectedVersion(BuildPlatformDefinition platform, BuildEnvironmentDefinition environment)
		{
			if (environment == null || m_versionOptions.Count == 0) return;

			var entry      = m_versionOptions[m_selectedVersionIndex];
			var appVersion = string.IsNullOrEmpty(m_request.Version) ? PlayerSettings.bundleVersion : m_request.Version;
			var status     = sr_rollbackStatusValues[m_rollbackStatusIndex];
			var error      = BuildUploader.PublishVersionById(environment, platform.PlatformId, entry.Version, appVersion,
				status, m_rollbackGrayRatio, m_rollbackGraySalt, m_rollbackGrayWhitelist);
			if (string.IsNullOrEmpty(error))
			{
				FuLogger.LogInfo($"已发布资源版本 {entry.Version}（平台 {platform.PlatformId}，状态 {status}）。");
				EditorUtility.DisplayDialog("发布完成", $"已发布资源版本 {entry.Version}（{status}）。", "确定");
				return;
			}

			FuLogger.LogError($"发布资源版本 {entry.Version} 失败：{error}");
			EditorUtility.DisplayDialog("发布失败", error, "确定");
		}
	}
}

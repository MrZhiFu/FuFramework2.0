using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public sealed partial class BuildWindow
	{
		/// <summary>
		/// 仅允许主动展开的环境显示上传模板。
		/// </summary>
		[System.NonSerialized] private BuildEnvironmentDefinition m_visibleUploadEnvironment;

		/// <summary>
		/// 展开模板时选择的平台。
		/// </summary>
		[System.NonSerialized] private string m_visibleUploadPlatform;

		/// <summary>
		/// 绘制只读摘要：模式设置、环境、渠道、范围与平台一致性。
		/// </summary>
		private void DrawSummary()
		{
			EditorGUILayout.Space(24f);
			BuildEditorGui.DrawSectionHeader("本次构建摘要(只读)");

			var mode      = m_modeConfig.FindMode(m_request.Variant);
			var modeLabel = m_modeConfig.GetModeDisplayName(m_request.Variant);

			EditorGUILayout.LabelField("构建模式", modeLabel);
			if (mode == null)
			{
				EditorGUILayout.HelpBox("当前模式的构建模式配置缺失，请到构建模式配置窗口检查。", MessageType.Warning);
			}
			else
			{
				EditorGUI.indentLevel++;
				EditorGUILayout.LabelField("Development", mode.Development ? "开" : "关");
				EditorGUILayout.LabelField("允许调试",        mode.AllowDebugging ? "开" : "关");
				EditorGUILayout.LabelField("IL2CPP 编译配置", mode.Il2CppCompiler.ToString());
				EditorGUILayout.LabelField("托管裁剪",        mode.ManagedStripping.ToString());
				DrawWrappedField("额外宏", JoinSymbols(mode.ExtraDefineSymbols));
				EditorGUI.indentLevel--;
			}

			EditorGUILayout.Space(6f);
			var environment = CurrentEnvironment;
			if (environment == null || environment.BundleUploadMode != EBundleUploadMode.ExternalCommand ||
			    !ReferenceEquals(m_visibleUploadEnvironment, environment) || m_visibleUploadPlatform != m_request.Platform)
			{
				m_visibleUploadEnvironment = null;
				m_visibleUploadPlatform    = null;
			}

			EditorGUILayout.LabelField("环境", environment == null
				                           ? "(未找到)"
				                           : $"{environment.DisplayName}({environment.EnvironmentId})");
			if (environment != null)
			{
				EditorGUI.indentLevel++;
				DrawWrappedField("CDN 根", string.IsNullOrEmpty(environment.CdnRoot) ? "(空)" : environment.CdnRoot);
				if (mode != null && !string.Equals(m_request.Scope, BuildRequest.SCOPE_RES_ONLY, System.StringComparison.OrdinalIgnoreCase))
				{
					var valid = BuildEnvironmentConfigWriter.TryGetGatewayRoot(environment, mode.Development, out var gatewayRoot, out _);
					DrawWrappedField("网关入口", valid ? gatewayRoot : "未配置或地址无效");
				}
				DrawWrappedField("上传方式",  UploadModeText(environment.BundleUploadMode));
				DrawUploadTarget(environment);
				EditorGUI.indentLevel--;
			}

			EditorGUILayout.Space(6f);
			var channel = CurrentChannel;
			EditorGUILayout.LabelField("渠道", channel == null
				                           ? "(未找到)"
				                           : $"{channel.ChannelId} - {channel.ChannelName}");
			if (channel != null)
			{
				EditorGUI.indentLevel++;
				DrawWrappedField("包名", string.IsNullOrEmpty(channel.ApplicationId)
					                 ? "(沿用 PlayerSettings)"
					                 : channel.ApplicationId);
				EditorGUI.indentLevel--;
			}

			EditorGUILayout.Space(6f);
			DrawWrappedField("版本号", string.IsNullOrEmpty(m_request.Version)
				                 ? $"沿用 PlayerSettings({PlayerSettings.bundleVersion})"
				                 : m_request.Version);
			EditorGUILayout.LabelField("构建号", ResolveSummaryBuildNumber());
			DrawWrappedField("预计输出", BuildExpectedOutputPreview());
		}

		/// <summary>
		/// 本地目录直接展示，外部命令只在用户展开时显示原文。
		/// </summary>
		/// <param name="environment">当前构建环境。</param>
		private void DrawUploadTarget(BuildEnvironmentDefinition environment)
		{
			if (environment.BundleUploadMode != EBundleUploadMode.ExternalCommand || string.IsNullOrEmpty(environment.BundleUploadTarget))
			{
				DrawWrappedField("上传目标", ResolveUploadTargetText(environment));
				return;
			}

			var visible = ReferenceEquals(m_visibleUploadEnvironment, environment);
			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField("上传目标", visible ? "已配置" : ResolveUploadTargetText(environment));
			if (GUILayout.Button(visible ? "隐藏" : "显示", EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
			{
				m_visibleUploadEnvironment = visible ? null : environment;
				m_visibleUploadPlatform    = visible ? null : m_request.Platform;
				Repaint();
			}
			EditorGUILayout.EndHorizontal();

			if (visible) DrawWrappedField("命令模板", ResolveUploadTargetText(environment));
		}
	}
}

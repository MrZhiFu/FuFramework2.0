using System;
using System.IO;
using AOT.Framework.Core.Log;
using AOT.Framework.ModuleSetting.Runtime;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 单窗口构建入口——参数绘制与只读摘要部分。
	/// </summary>
	public sealed partial class BuildWindow
	{
		/// <summary>
		/// 构建范围下拉的内部值。
		/// </summary>
		private static readonly string[] sr_scopeValues =
		{
			BuildRequest.SCOPE_PKG_ONLY,
			BuildRequest.SCOPE_PKG_AND_RES,
			BuildRequest.SCOPE_EMPTY_PKG,
			BuildRequest.SCOPE_RES_ONLY,
		};

		/// <summary>
		/// 构建范围下拉的中文标签。
		/// </summary>
		private static readonly string[] sr_scopeLabels =
		{
			"只出安装包(PkgOnly)---资源全部打进安装包，不保留 CDN 资源目录",
			"安装包+资源包(PkgAndRes)---资源打进安装包，同时保留 CDN 资源目录",
			"空安装包(EmptyPkg)---安装包不含任何资源包，资源全从 CDN 下载",
			"只出资源包(ResOnly)---不出安装包，只产出 CDN 资源目录",
		};

		/// <summary>
		/// 首包内容下拉的标签（PkgAndRes 专用）：全量 / 按标签部分。
		/// </summary>
		private static readonly string[] sr_firstPackageLabels =
		{
			"全量（全部资源进首包）",
			"部分（按标签，其余走 CDN 热更）",
		};

		/// <summary>
		/// Android 产物形态下拉的内部值。
		/// </summary>
		private static readonly string[] sr_androidOutputValues =
		{
			nameof(EBuildOutputKind.Apk),
			nameof(EBuildOutputKind.Aab),
		};

		/// <summary>
		/// Android 产物形态下拉的标签。
		/// </summary>
		private static readonly string[] sr_androidOutputLabels = { "APK", "AAB" };

		/// <summary>
		/// 绘制可编辑的构建参数。
		/// </summary>
		private void DrawRequestFields()
		{
			BuildEditorGui.DrawSectionHeader("构建参数");

			EditorGUILayout.LabelField("基础参数", EditorStyles.miniBoldLabel);
			DrawPlatformField();
			DrawVariantField();
			DrawEnvironmentField();
			DrawChannelField();

			EditorGUILayout.Space(6f);
			EditorGUILayout.LabelField("产物参数", EditorStyles.miniBoldLabel);

			m_request.Version = EditorGUILayout.TextField(new GUIContent("版本号", "留空沿用 PlayerSettings.bundleVersion"), m_request.Version);

			EditorGUILayout.BeginHorizontal();
			m_request.BuildNumber = Mathf.Max(0, EditorGUILayout.IntField(new GUIContent("构建号", "0=不自增，沿用构建前的值。商店要求新包的 versionCode 必须比线上包大，否则无法上传/覆盖安装。"), m_request.BuildNumber));
			GUILayout.Label(m_request.BuildNumber > 0 ? "锁定" : $"自动（当前 {ResolveSummaryBuildNumber()}）", EditorStyles.miniLabel, GUILayout.Width(140f));
			EditorGUILayout.EndHorizontal();

			DrawScopeField();
			DrawOutputKindField();
			m_request.OutputRoot = EditorGUILayout.TextField(new GUIContent("输出根目录", "相对路径按 Unity 工程根路径解析，绝对路径原样使用，默认 Builds。"), m_request.OutputRoot);

			EditorGUILayout.Space(6f);
			EditorGUILayout.LabelField("上传与发布", EditorStyles.miniBoldLabel);

			// 当前环境未配置上传方式 / 当前范围不允许上传时直接禁用勾选，避免勾完构建才被拦下。
			var environment      = CurrentEnvironment;
			var uploadConfigured = environment != null && environment.BundleUploadMode != EBundleUploadMode.None;
			var isPkgOnly        = string.Equals(m_request.Scope, BuildRequest.SCOPE_PKG_ONLY, StringComparison.OrdinalIgnoreCase);
			var uploadAllowed    = uploadConfigured && !isPkgOnly;
			if (!uploadAllowed)
			{
				// 强制取消勾选，避免残留状态导致构建被校验拦下。
				m_request.Upload  = false;
				m_request.Publish = false;
			}

			using (new EditorGUI.DisabledScope(!uploadAllowed))
			{
				m_request.Upload = EditorGUILayout.ToggleLeft(new GUIContent("构建后上传资源", "上传 bundle 与清单到环境配置的目标（不含版本指针（线上版本号） DefaultPackage.version）。"), m_request.Upload);
			}

			if (!uploadConfigured)
			{
				EditorGUILayout.HelpBox(
					$"当前环境 {(environment != null ? environment.EnvironmentId : "(未选择)")} 未配置上传方式。" +
					"请点下方「打开构建基础配置」，在环境里设置 Bundle Upload Mode 与 Bundle Upload Target。",
					MessageType.Warning);
			}
			else if (isPkgOnly)
			{
				EditorGUILayout.HelpBox("PkgOnly 会删除 CDN 资源目录，不能上传/发布；需要上传请选 PkgAndRes 或 ResOnly。", MessageType.Warning);
			}

			// 发布依赖上传：未勾上传时强制取消发布，避免留下非法组合。
			if (!m_request.Upload) m_request.Publish = false;
			using (new EditorGUI.DisabledScope(!m_request.Upload))
			{
				m_request.Publish = EditorGUILayout.ToggleLeft(new GUIContent("上传后发布（更新版本指针，即线上版本号）", "上传成功后把 DefaultPackage.version 切到本次资源版本。"), m_request.Publish);
			}
		}

		/// <summary>
		/// 绘制平台下拉；平台变化时夹紧渠道与产物形态。
		/// </summary>
		private void DrawPlatformField()
		{
			var platforms = m_baseConfig.Platforms;
			if (platforms.Count == 0)
			{
				EditorGUILayout.LabelField("平台", "(构建数据中没有平台)");
				return;
			}

			var labels = new string[platforms.Count];
			var index  = 0;
			var found  = false;
			for (var i = 0; i < platforms.Count; i++)
			{
				labels[i] = platforms[i].PlatformId;
				if (!string.Equals(platforms[i].PlatformId, m_request.Platform, StringComparison.OrdinalIgnoreCase))
					continue;
				index = i;
				found = true;
			}

			if (!found)
			{
				m_request.Platform = platforms[0].PlatformId;
				ClampChannel(platforms[0]);
				ClampOutputKind(platforms[0]);
			}

			var newIndex = EditorGUILayout.Popup("平台", index, labels);
			if (newIndex == index) return;

			m_request.Platform = platforms[newIndex].PlatformId;
			ClampChannel(platforms[newIndex]);
			ClampOutputKind(platforms[newIndex]);
		}

		/// <summary>
		/// 绘制变体下拉（内置 Dev / Release + 自定义模式）。
		/// </summary>
		private void DrawVariantField()
		{
			var labels = new string[m_modeConfig.ModeCount];
			var index  = 0;
			var found  = false;
			for (var i = 0; i < labels.Length; i++)
			{
				var id = m_modeConfig.GetModeId(i);
				labels[i] = m_modeConfig.GetModeDisplayName(i);
				if (!string.Equals(id, m_request.Variant, StringComparison.OrdinalIgnoreCase)) continue;
				index = i;
				found = true;
			}

			if (!found)
			{
				m_request.Variant = m_modeConfig.GetModeId(0);
				index             = 0;
			}

			var newIndex                             = EditorGUILayout.Popup("变体", index, labels);
			if (newIndex != index) m_request.Variant = m_modeConfig.GetModeId(newIndex);
		}

		/// <summary>
		/// 绘制环境下拉。
		/// </summary>
		private void DrawEnvironmentField()
		{
			var environments = m_baseConfig.Environments;
			if (environments.Count == 0)
			{
				EditorGUILayout.LabelField("环境", "(构建数据中没有环境)");
				return;
			}

			var labels = new string[environments.Count];
			var index  = 0;
			var found  = false;
			for (var i = 0; i < environments.Count; i++)
			{
				labels[i] = $"{environments[i].DisplayName}({environments[i].EnvironmentId})";
				if (!string.Equals(environments[i].EnvironmentId, m_request.EnvironmentId,
				                   StringComparison.OrdinalIgnoreCase))
					continue;
				index = i;
				found = true;
			}

			if (!found) m_request.EnvironmentId = environments[0].EnvironmentId;

			var newIndex                                   = EditorGUILayout.Popup("环境", index, labels);
			if (newIndex != index) m_request.EnvironmentId = environments[newIndex].EnvironmentId;
		}

		/// <summary>
		/// 绘制渠道下拉；只显示允许当前平台的渠道。
		/// </summary>
		private void DrawChannelField()
		{
			RebuildChannelOptions();
			if (m_channelOptions.Count == 0)
			{
				EditorGUILayout.LabelField("渠道", "(当前平台没有可用渠道)");
				return;
			}

			var labels = new string[m_channelOptions.Count];
			var index  = 0;
			var found  = false;
			for (var i = 0; i < m_channelOptions.Count; i++)
			{
				labels[i] = $"{m_channelOptions[i].ChannelId} - {m_channelOptions[i].ChannelName}";
				if (m_channelOptions[i].ChannelId != m_request.ChannelId) continue;
				index = i;
				found = true;
			}

			if (!found) m_request.ChannelId = m_channelOptions[0].ChannelId;

			var newIndex                               = EditorGUILayout.Popup("渠道", index, labels);
			if (newIndex != index) m_request.ChannelId = m_channelOptions[newIndex].ChannelId;
		}

		/// <summary>
		/// 按当前平台重建可选渠道列表。
		/// </summary>
		private void RebuildChannelOptions()
		{
			m_channelOptions.Clear();
			var platform = CurrentPlatform;
			for (var i = 0; i < m_baseConfig.Channels.Count; i++)
			{
				if (IsChannelValidForPlatform(m_baseConfig.Channels[i], platform))
					m_channelOptions.Add(m_baseConfig.Channels[i]);
			}
		}

		/// <summary>
		/// 绘制高级区的构建范围下拉。
		/// </summary>
		private void DrawScopeField()
		{
			var index = 1;
			for (var i = 0; i < sr_scopeValues.Length; i++)
			{
				if (!string.Equals(sr_scopeValues[i], m_request.Scope, StringComparison.OrdinalIgnoreCase)) continue;
				index = i;
				break;
			}

			var newIndex = EditorGUILayout.Popup("构建范围", index, sr_scopeLabels);
			m_request.Scope = sr_scopeValues[newIndex];

			// 首包内容：只有 PkgAndRes（HostPlay）支持「按标签只内置部分资源」，其余走 CDN 热更。
			if (string.Equals(m_request.Scope, BuildRequest.SCOPE_PKG_AND_RES, StringComparison.OrdinalIgnoreCase))
			{
				var partialIndex = m_request.FirstPackagePartial ? 1 : 0;
				partialIndex = EditorGUILayout.Popup("首包内容", partialIndex, sr_firstPackageLabels);
				m_request.FirstPackagePartial = partialIndex == 1;

				if (m_request.FirstPackagePartial)
				{
					m_request.FirstPackageTags = EditorGUILayout.TextField(
						new GUIContent("首包标签", "分号分隔的 YooAsset 收集组 tag（如 core）；未内置的资源运行时从 CDN 热更。选了「部分」必须至少填一个标签。"),
						m_request.FirstPackageTags ?? string.Empty);
				}
				else
				{
					m_request.FirstPackageTags = string.Empty;
				}
			}
			else
			{
				// 切到其他范围时清空，避免残留值触发校验失败。
				m_request.FirstPackagePartial = false;
				m_request.FirstPackageTags    = string.Empty;
			}
		}

		/// <summary>
		/// 绘制高级区的产物形态下拉；非 Android 平台固定不可改。
		/// </summary>
		private void DrawOutputKindField()
		{
			var platform = CurrentPlatform;
			var target   = platform != null ? platform.BuildTarget : BuildTarget.Android;

			if (target == BuildTarget.Android)
			{
				var index = string.Equals(m_request.OutputKind, nameof(EBuildOutputKind.Aab),
				                          StringComparison.OrdinalIgnoreCase)
					? 1
					: 0;
				var newIndex = EditorGUILayout.Popup("产物形态", index, sr_androidOutputLabels);
				m_request.OutputKind = sr_androidOutputValues[newIndex];
				return;
			}

			var kind = platform != null ? platform.OutputKind.ToString() : nameof(EBuildOutputKind.Directory);
			EditorGUILayout.LabelField("产物形态", kind + "(固定)");
			m_request.OutputKind = kind;
		}

		/// <summary>
		/// 绘制当前激活平台与目标平台是否一致的提示。
		/// </summary>
		private void DrawPlatformConsistency()
		{
			var platform = CurrentPlatform;
			if (platform == null) return;

			var active = EditorUserBuildSettings.activeBuildTarget;
			var target = platform.BuildTarget;
			if (active == target) return;

			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.HelpBox($"当前激活平台是 {active}，目标构建平台是 {target}。", MessageType.Warning, true);

			var canSwitch = !BuildProductHelper.HasPendingBuild()
			                && !BuildPipeline.isBuildingPlayer
			                && !EditorApplication.isPlaying
			                && !EditorApplication.isCompiling
			                && !EditorApplication.isUpdating;
			var previous = GUI.enabled;
			GUI.enabled = canSwitch;
			if (GUILayout.Button("切换到目标平台", GUILayout.Width(140f),
			                     GUILayout.Height(EditorGUIUtility.singleLineHeight * 2f))) SwitchToTarget(target);
			GUI.enabled = previous;
			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 保存当前选择并引导切换到目标构建平台。
		/// </summary>
		/// <param name="target">目标构建平台。</param>
		private void SwitchToTarget(BuildTarget target)
		{
			SaveRequest();
			PromptSwitchBuildTarget(BuildPipeline.GetBuildTargetGroup(target), target);
		}

		/// <summary>
		/// 变体与环境明显不匹配时给出提示；只提示，不阻止构建。
		/// </summary>
		private void DrawVariantEnvironmentWarning()
		{
			var environment = CurrentEnvironment;
			if (environment == null) return;

			var isDev        = IsDev(m_request.Variant);
			var isProduction = string.Equals(environment.EnvironmentId, "production", StringComparison.OrdinalIgnoreCase);
			var isTest       = string.Equals(environment.EnvironmentId, "test",       StringComparison.OrdinalIgnoreCase);

			if (isDev && isProduction)
				EditorGUILayout.HelpBox("当前是开发版，但环境是 production，请确认。", MessageType.Warning);
			else if (!isDev && isTest)
				EditorGUILayout.HelpBox("当前是正式版，但环境是 test，请确认。", MessageType.Warning);
			else if (!IsDev(m_request.Variant) && !IsRelease(m_request.Variant) && isProduction)
				EditorGUILayout.HelpBox($"当前是自定义模式（{m_request.Variant}），但环境是 production，请确认。", MessageType.Warning);
		}

		/// <summary>
		/// 把环境选服策略翻成中文说明。
		/// </summary>
		/// <param name="policy">选服策略。</param>
		/// <returns>中文说明。</returns>
		private static string SelectionPolicyText(EBuildSelectionPolicy policy)
		{
			return policy == EBuildSelectionPolicy.Fixed ? "固定一台服务器" : "包内服务器列表，运行期可选";
		}

		/// <summary>
		/// 绘制一行“标签 + 可换行的值”，避免窄窗口下长值被截断。
		/// </summary>
		/// <param name="label">标签。</param>
		/// <param name="value">值。</param>
		private static void DrawWrappedField(string label, string value)
		{
			EditorGUILayout.LabelField(label, value, EditorStyles.wordWrappedLabel);
		}

		/// <summary>
		/// 用分号把宏列表拼成一行文本。
		/// </summary>
		/// <param name="symbols">宏列表。</param>
		/// <returns>分号串；空列表返回「(无)」。</returns>
		private static string JoinSymbols(string[] symbols)
		{
			if (symbols == null || symbols.Length == 0) return "(无)";

			var builder = new System.Text.StringBuilder();
			for (var i = 0; i < symbols.Length; i++)
			{
				if (string.IsNullOrEmpty(symbols[i])) continue;
				if (builder.Length > 0) builder.Append(" | ");
				builder.Append(symbols[i]);
			}

			return builder.Length == 0 ? "(无)" : builder.ToString();
		}

		/// <summary>
		/// 把上传方式翻成中文说明。
		/// </summary>
		/// <param name="mode">上传方式。</param>
		/// <returns>中文说明。</returns>
		private static string UploadModeText(EBundleUploadMode mode)
		{
			switch (mode)
			{
				case EBundleUploadMode.LocalDirectory:
					return "本地目录";
				case EBundleUploadMode.ExternalCommand:
					return "外部命令";
				default:
					return "未配置（不上传）";
			}
		}

		/// <summary>
		/// 解析并展示上传目标：本地模式显示实际目标目录，外部命令模式默认隐藏命令模板。
		/// </summary>
		/// <param name="environment">环境定义。</param>
		/// <returns>上传目标文本。</returns>
		private string ResolveUploadTargetText(BuildEnvironmentDefinition environment)
		{
			if (environment            == null) return "(未找到环境)";
			if (environment.BundleUploadMode == EBundleUploadMode.None) return "(未配置)";
			if (environment.BundleUploadMode == EBundleUploadMode.ExternalCommand)
			{
				if (string.IsNullOrEmpty(environment.BundleUploadTarget)) return "未配置";
				return ReferenceEquals(m_visibleUploadEnvironment, environment) && m_visibleUploadPlatform == m_request.Platform
					? environment.BundleUploadTarget
					: "已配置（已隐藏）";
			}

			var appVersion = string.IsNullOrEmpty(m_request.Version) ? PlayerSettings.bundleVersion : m_request.Version;
			var platformId = CurrentPlatform != null ? CurrentPlatform.PlatformId : m_request.Platform;
			var target     = BuildUploader.ResolveTargetDirectory(environment, platformId, appVersion);
			return string.IsNullOrEmpty(target) ? "(目标目录解析失败，请检查上传目标)" : target;
		}

	}
}

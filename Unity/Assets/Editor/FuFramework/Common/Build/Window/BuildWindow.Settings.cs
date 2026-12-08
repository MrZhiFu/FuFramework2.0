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
			BuildRequest.SCOPE_RES_ONLY,
			BuildRequest.SCOPE_EMPTY_PKG,
		};

		/// <summary>
		/// 构建范围下拉的中文标签。
		/// </summary>
		private static readonly string[] sr_scopeLabels =
		{
			"只出安装包(PkgOnly)",
			"安装包+资源包(PkgAndRes)",
			"只出资源包(ResOnly)",
			"空安装包(EmptyPkg)",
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

			m_request.Version = EditorGUILayout.TextField(
				new GUIContent("版本号", "留空沿用 PlayerSettings.bundleVersion"), m_request.Version);

			EditorGUILayout.BeginHorizontal();
			m_request.BuildNumber = Mathf.Max(0, EditorGUILayout.IntField(
				new GUIContent("构建号", "0=不自增，沿用构建前的值。商店要求新包的versionCode必须比线上包大，否则无法上传/覆盖安装。"),
				m_request.BuildNumber));
			GUILayout.Label(m_request.BuildNumber > 0 ? "锁定" : $"自动（当前 {ResolveSummaryBuildNumber()}）",
				EditorStyles.miniLabel, GUILayout.Width(140f));
			EditorGUILayout.EndHorizontal();

			DrawScopeField();
			DrawOutputKindField();
			m_request.OutputRoot = EditorGUILayout.TextField(
				new GUIContent("输出根目录", "相对路径按Unity工程根路径解析，绝对路径原样使用，默认Builds。"),
				m_request.OutputRoot);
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

			var newIndex = EditorGUILayout.Popup("变体", index, labels);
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

			var newIndex = EditorGUILayout.Popup("环境", index, labels);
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

			var newIndex = EditorGUILayout.Popup("渠道", index, labels);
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
					StringComparison.OrdinalIgnoreCase) ? 1 : 0;
				var newIndex = EditorGUILayout.Popup("产物形态", index, sr_androidOutputLabels);
				m_request.OutputKind = sr_androidOutputValues[newIndex];
				return;
			}

			var kind = platform != null ? platform.OutputKind.ToString() : nameof(EBuildOutputKind.Directory);
			EditorGUILayout.LabelField("产物形态", kind + "(固定)");
			m_request.OutputKind = kind;
		}

		/// <summary>
		/// 绘制只读摘要：模式设置、环境、渠道、范围与平台一致性。
		/// </summary>
		private void DrawSummary()
		{
			EditorGUILayout.Space(8f);
			EditorGUILayout.Space(8f);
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
				EditorGUILayout.LabelField("允许调试", mode.AllowDebugging ? "开" : "关");
				EditorGUILayout.LabelField("IL2CPP 编译配置", mode.Il2CppCompiler.ToString());
				EditorGUILayout.LabelField("托管裁剪", mode.ManagedStripping.ToString());
				DrawWrappedField("额外宏", JoinSymbols(mode.ExtraDefineSymbols));
				EditorGUI.indentLevel--;
			}

			EditorGUILayout.Space(6f);
			var environment = CurrentEnvironment;
			EditorGUILayout.LabelField("环境", environment == null
				? "(未找到)"
				: $"{environment.DisplayName}({environment.EnvironmentId})");
			if (environment != null)
			{
				EditorGUI.indentLevel++;
				DrawWrappedField("CDN 根", string.IsNullOrEmpty(environment.CdnRoot) ? "(空)" : environment.CdnRoot);
				DrawWrappedField("选服策略", SelectionPolicyText(environment.SelectionPolicy));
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
			var root = string.IsNullOrEmpty(m_request.OutputRoot) ? "Builds" : m_request.OutputRoot;
			var rootFull = Path.IsPathRooted(root) ? root : Path.Combine(BuildStateStore.ProjectRoot, root);

			var platform = CurrentPlatform;
			var platformId = platform != null ? platform.PlatformId : m_request.Platform;

			var channel = CurrentChannel;
			var applicationId = channel != null && !string.IsNullOrEmpty(channel.ApplicationId)
				? channel.ApplicationId
				: platform != null
					? PlayerSettings.GetApplicationIdentifier(BuildPipeline.GetBuildTargetGroup(platform.BuildTarget))
					: "-";

			var version = string.IsNullOrEmpty(m_request.Version) ? PlayerSettings.bundleVersion : m_request.Version;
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
			var isTest       = string.Equals(environment.EnvironmentId, "test", StringComparison.OrdinalIgnoreCase);

			if (isDev && isProduction)
				EditorGUILayout.HelpBox("当前是开发版，但环境是 production，请确认。", MessageType.Warning);
			else if (!isDev && isTest)
				EditorGUILayout.HelpBox("当前是正式版，但环境是 test，请确认。", MessageType.Warning);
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
	}
}

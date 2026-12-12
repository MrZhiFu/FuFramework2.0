using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AOT.Framework.Core.Log;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 单窗口构建入口：选好本次构建参数，拼成 <see cref="BuildRequest"/> 交给 <see cref="BuildRunner"/> 执行构建管线。
	/// 旧平台菜单已移除；构建模式配置、构建基础配置、请求导入导出、热更工具全部收在本窗口。
	/// </summary>
	public sealed partial class BuildWindow : EditorWindow
	{
		/// <summary>
		/// 上次选择在 EditorPrefs 中的键（保存的是一个 <see cref="BuildRequest"/> 的 JSON 文本）。
		/// </summary>
		private const string REQUEST_PREFS_KEY = "FuFramework.Build.Window.Request";

		/// <summary>
		/// 当前编辑的构建请求。
		/// </summary>
		private BuildRequest m_request;

		/// <summary>
		/// 构建数据资产（平台 / 渠道 / 环境）。
		/// </summary>
		private BuildBaseConfig m_baseConfig;

		/// <summary>
		/// 构建配置资产（Debug / Release 两套模式设置）。
		/// </summary>
		private BuildModeConfig m_modeConfig;

		/// <summary>
		/// 窗口滚动位置。
		/// </summary>
		private Vector2 m_scroll;

		/// <summary>
		/// 是否展开热更工具区（更新热更代码产物 / 单独复制）。
		/// </summary>
		private bool m_showHotfixTools;

		/// <summary>
		/// 当前构建参数校验错误；每帧重算。
		/// </summary>
		private readonly List<string> m_errors = new();

		/// <summary>
		/// 收集器包名配置错误缓存；窗口获得焦点或重新加载资产时刷新（不逐帧加载资产）。
		/// </summary>
		private string m_packageConfigError;

		/// <summary>
		/// 当前平台下可选的渠道（按 ValidPlatforms 过滤）。
		/// </summary>
		private readonly List<BuildChannelDefinition> m_channelOptions = new();

		/// <summary>
		/// 本地可发布的资源版本缓存（按平台按需刷新，避免每帧扫描磁盘）。
		/// </summary>
		private readonly List<BuildUploader.BuildVersionEntry> m_versionOptions = new();

		/// <summary>
		/// 回滚面板当前选中的版本下标。
		/// </summary>
		private int m_selectedVersionIndex;

		/// <summary>
		/// 版本缓存对应的平台编号；与当前平台不一致时重新扫描。
		/// </summary>
		private string m_versionListPlatform;

		/// <summary>
		/// 当前选中的平台定义。
		/// </summary>
		private BuildPlatformDefinition CurrentPlatform =>
			m_baseConfig == null ? null : m_baseConfig.FindPlatform(m_request.Platform);

		/// <summary>
		/// 当前选中的渠道定义。
		/// </summary>
		private BuildChannelDefinition CurrentChannel =>
			m_baseConfig == null ? null : m_baseConfig.FindChannel(m_request.ChannelId);

		/// <summary>
		/// 当前选中的环境定义。
		/// </summary>
		private BuildEnvironmentDefinition CurrentEnvironment =>
			m_baseConfig == null ? null : m_baseConfig.FindEnvironment(m_request.EnvironmentId);

		/// <summary>
		/// 打开单窗口构建入口。
		/// </summary>
		[MenuItem("FuFramework/Build", false, FuMenuPriority.BUILD_WINDOW)]
		public static void Open()
		{
			var window = GetWindow<BuildWindow>(false, "构建", true);
			window.minSize = new Vector2(1000f, 800f);
			window.position = new Rect(window.position.x, window.position.y, 1186f, 1040f);
			window.Show();
		}

		/// <summary>
		/// 窗口启用时加载资产并恢复上次选择。
		/// </summary>
		private void OnEnable()
		{
			ReloadAssets();
			LoadRequest();
		}

		/// <summary>
		/// 窗口关闭时把本次选择写回 EditorPrefs，下次打开沿用。
		/// </summary>
		private void OnDisable()
		{
			SaveRequest();
		}

		/// <summary>
		/// 窗口重新获得焦点且资产丢失时重新加载。
		/// </summary>
		private void OnFocus()
		{
			if (m_baseConfig == null || m_modeConfig == null) ReloadAssets();
			else RefreshPackageConfigError();
		}

		/// <summary>
		/// 加载构建数据与构建配置资产。
		/// </summary>
		private void ReloadAssets()
		{
			m_baseConfig = BuildBaseConfig.EnsureBaseConfig();
			m_modeConfig = BuildModeConfig.EnsureModeConfig();
			RefreshPackageConfigError();
		}

		/// <summary>
		/// 刷新收集器包名一致性校验结果；只在加载资产/窗口获得焦点时调用，避免逐帧加载资产。
		/// </summary>
		private void RefreshPackageConfigError()
		{
			m_packageConfigError = BuildProductHelper.TryValidatePackageConfiguration(out var error) ? null : error;
		}

		/// <summary>
		/// 绘制窗口内容。
		/// </summary>
		private void OnGUI()
		{
			if (m_baseConfig == null || m_modeConfig == null) ReloadAssets();
			if (m_request == null) LoadRequest();

			CollectErrors();

			// 停靠时窗口可能很窄：按实际视图宽度收窄标签列，避免长标签把输入框挤没。
			var previousLabelWidth = EditorGUIUtility.labelWidth;
			EditorGUIUtility.labelWidth = Mathf.Clamp(EditorGUIUtility.currentViewWidth * 0.4f, 110f, 170f);

			// 上方内容可滚动；底部按钮固定在窗口底部，不随摘要滚动。
			m_scroll = EditorGUILayout.BeginScrollView(m_scroll, GUILayout.ExpandHeight(true));

			DrawHeader();
			DrawPendingBuild();
			DrawRequestFields();
			DrawSummary();

			EditorGUILayout.EndScrollView();

			// 平台一致性提示与底部按钮一起固定，不随摘要滚动。
			EditorGUILayout.Space(8f);
			DrawPlatformConsistency();
			DrawVariantEnvironmentWarning();

			EditorGUILayout.Space(8f);
			DrawStartButton();

			EditorGUILayout.Space(8f);
			DrawAuxButtons();

			// 回滚：发布本地历史版本，独立于主构建流程。
			EditorGUILayout.Space(8f);
			DrawRollbackPanel();

			// 排障工具放在窗口最底部，不参与主构建流程。
			DrawHotfixTools();
			EditorGUILayout.Space(8f);

			EditorGUIUtility.labelWidth = previousLabelWidth;
		}

		/// <summary>
		/// 绘制顶部标题与校验错误。
		/// </summary>
		private void DrawHeader()
		{
			if (m_errors.Count > 0)
				EditorGUILayout.HelpBox(JoinLines(m_errors), MessageType.Error);
		}

		/// <summary>
		/// 绘制进行中构建的状态摘要。
		/// </summary>
		private void DrawPendingBuild()
		{
			if (!BuildProductHelper.HasPendingBuild()) return;

			var buildId = BuildProductHelper.CurrentPendingBuildId;
			var text    = "有进行中的构建。";
			if (!string.IsNullOrEmpty(buildId))
			{
				text += $"\n构建编号：{buildId}";
				try
				{
					var state = BuildStateStore.Load(buildId);
					text += $"\n状态：{state.Status}    当前步骤：{state.CurrentStep}";
				}
				catch (Exception)
				{
					// 状态文件尚未落盘（例如刚触发域重载）时只显示编号，不打断窗口。
				}
			}

			EditorGUILayout.HelpBox(text, MessageType.Warning);
		}

		/// <summary>
		/// 绘制绿色开始构建按钮；参数有误或编辑器忙时禁用并说明原因。
		/// </summary>
		private void DrawStartButton()
		{
			var blockers = CollectBlockers();
			if (blockers.Count > 0)
				EditorGUILayout.HelpBox(JoinLines(blockers), MessageType.Warning);

			var canStart  = m_errors.Count == 0 && blockers.Count == 0;
			var prevGui   = GUI.enabled;
			var prevColor = GUI.backgroundColor;

			GUI.enabled         = canStart;
			GUI.backgroundColor = Color.green;
			if (GUILayout.Button("开始构建", GUILayout.Height(48f))) StartBuild();
			GUI.backgroundColor = prevColor;
			GUI.enabled         = prevGui;
		}

		/// <summary>
		/// 绘制底部辅助按钮（打开配置、导出 JSON、打开构建状态 Logs）。
		/// </summary>
		private void DrawAuxButtons()
		{
			// 配置入口按钮比普通按钮高一些，便于点击。
			const float configButtonHeight = 30f;

			var width = EditorGUIUtility.currentViewWidth;

			// 窄窗口逐行铺满；其余宽度：配置入口一行、请求/日志一行。
			if (width < 460f)
			{
				if (GUILayout.Button("打开构建基础配置（BuildBaseConfig.asset）", GUILayout.Height(configButtonHeight))) BuildBaseConfigWindow.Open();
				if (GUILayout.Button("打开构建模式配置（BuildModeConfig.asset）", GUILayout.Height(configButtonHeight))) BuildModeWindow.Open();
				if (GUILayout.Button("导入构建请求")) ImportRequestJson();
				if (GUILayout.Button("导出构建请求")) ExportRequestJson();
				if (GUILayout.Button("打开构建状态Logs目录")) RevealLogsDirectory();
				return;
			}

			EditorGUILayout.BeginHorizontal();
			if (GUILayout.Button("打开构建基础配置（BuildBaseConfig.asset）", GUILayout.Height(configButtonHeight))) BuildBaseConfigWindow.Open();
			if (GUILayout.Button("打开构建模式配置（BuildModeConfig.asset）", GUILayout.Height(configButtonHeight))) BuildModeWindow.Open();
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.BeginHorizontal();
			if (GUILayout.Button("导入构建请求")) ImportRequestJson();
			if (GUILayout.Button("导出构建请求")) ExportRequestJson();
			if (GUILayout.Button("打开构建状态Logs目录")) RevealLogsDirectory();
			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 收集绿色按钮禁用的外部原因（构建中 / Play / 编译 / 导入）。
		/// </summary>
		/// <returns>阻断原因列表；为空表示可以开始。</returns>
		private List<string> CollectBlockers()
		{
			var blockers = new List<string>();
			if (BuildProductHelper.HasPendingBuild()) blockers.Add("已有进行中的构建，请等待完成。");
			if (BuildPipeline.isBuildingPlayer) blockers.Add("Unity 正在构建 Player。");
			if (EditorApplication.isPlaying) blockers.Add("编辑器处于 Play 模式，请先停止。");
			if (EditorApplication.isCompiling) blockers.Add("正在编译脚本，请稍候。");
			if (EditorApplication.isUpdating) blockers.Add("正在导入资源，请稍候。");
			return blockers;
		}

		/// <summary>
		/// 按当前参数校验请求，把错误填进 <see cref="m_errors"/>。
		/// </summary>
		private void CollectErrors()
		{
			m_errors.Clear();

			if (m_baseConfig == null)
			{
				m_errors.Add("构建数据资产未加载。");
				return;
			}

			var platform = m_baseConfig.FindPlatform(m_request.Platform);
			if (platform == null) m_errors.Add($"构建数据中不存在平台：{m_request.Platform}");

			var channel = m_baseConfig.FindChannel(m_request.ChannelId);
			if (channel == null)
				m_errors.Add($"构建数据中不存在渠道：{m_request.ChannelId}");
			else if (platform != null && !IsChannelValidForPlatform(channel, platform))
				m_errors.Add($"渠道 {channel.ChannelId} 不允许平台 {platform.PlatformId}。");

			var environment = m_baseConfig.FindEnvironment(m_request.EnvironmentId);
			if (environment == null)
				m_errors.Add($"构建数据中不存在环境：{m_request.EnvironmentId}");
			else if (string.IsNullOrEmpty(environment.CdnRoot))
				m_errors.Add($"环境 {environment.EnvironmentId} 缺少资源 CDN 根地址。");

			if (!IsValidScope(m_request.Scope)) m_errors.Add($"构建范围不合法：{m_request.Scope}。");
			if (m_modeConfig == null || m_modeConfig.FindMode(m_request.Variant) == null)
				m_errors.Add($"构建模式不存在：{m_request.Variant}（请在构建模式配置中检查）。");

			// 环境编号重复时按编号查找只会命中第一个，构建请求指向不确定。
			if (environment != null && CountEnvironments(environment.EnvironmentId) > 1)
				m_errors.Add($"环境编号 {environment.EnvironmentId} 重复，请在构建基础配置中改为唯一编号。");
			if (platform != null && !IsOutputKindAllowed(platform.BuildTarget, m_request.OutputKind))
				m_errors.Add($"产物形态与平台不匹配：{m_request.OutputKind} / {platform.BuildTarget}。");
			if (m_request.BuildNumber < 0) m_errors.Add($"构建号不能为负数：{m_request.BuildNumber}。");
			if (string.IsNullOrEmpty(m_request.OutputRoot)) m_errors.Add("输出根目录不能为空。");

			// 上传/发布的前置校验：与 BuildRunner.ValidateRequest 保持一致，避免绿色按钮放行后被管线拒绝。
			if (m_request.Publish && !m_request.Upload)
				m_errors.Add("「上传后发布」需要先勾选「构建后上传资源」。");
			if ((m_request.Upload || m_request.Publish) &&
			    string.Equals(m_request.Scope, BuildRequest.SCOPE_PKG_ONLY, StringComparison.OrdinalIgnoreCase))
				m_errors.Add("PkgOnly 会删除资源目录，不能同时上传/发布。");
			if ((m_request.Upload || m_request.Publish) && environment != null &&
			    environment.BundleUploadMode == EBundleUploadMode.None)
				m_errors.Add($"环境 {environment.EnvironmentId} 未配置上传方式（BundleUploadMode=None）。");
			if ((m_request.Upload || m_request.Publish) && environment != null &&
			    environment.BundleUploadMode != EBundleUploadMode.None &&
			    string.IsNullOrWhiteSpace(environment.BundleUploadTarget))
				m_errors.Add($"环境 {environment.EnvironmentId} 的上传目标为空，请到构建基础配置中填写。");

			// 首包内容：只有 PkgAndRes 支持「部分首包」；选部分必须填标签，避免误出空首包。
			var isPkgAndRes = string.Equals(m_request.Scope, BuildRequest.SCOPE_PKG_AND_RES, StringComparison.OrdinalIgnoreCase);
			if (!isPkgAndRes && (m_request.FirstPackagePartial || !string.IsNullOrEmpty(m_request.FirstPackageTags)))
				m_errors.Add("首包内容（全量/部分）只支持 PkgAndRes。");
			else if (isPkgAndRes && m_request.FirstPackagePartial &&
			         string.IsNullOrWhiteSpace(m_request.FirstPackageTags))
				m_errors.Add("PkgAndRes 选择了「部分首包」，请填写首包标签（分号分隔，如 core）。");

			if (!string.IsNullOrEmpty(m_packageConfigError)) m_errors.Add(m_packageConfigError);
		}

		/// <summary>
		/// 统计指定环境编号在构建数据中出现的次数。
		/// </summary>
		/// <param name="environmentId">环境编号。</param>
		/// <returns>出现次数。</returns>
		private int CountEnvironments(string environmentId)
		{
			var count = 0;
			var list  = m_baseConfig.Environments;
			for (var i = 0; i < list.Count; i++)
			{
				if (string.Equals(list[i].EnvironmentId, environmentId, StringComparison.Ordinal)) count++;
			}

			return count;
		}

		/// <summary>
		/// 开始构建：校验平台、必要时引导切换平台，然后交给 <see cref="BuildRunner"/>。
		/// </summary>
		private void StartBuild()
		{
			// 按钮所在帧的 SetErrors 发生在本帧字段绘制之前，点击时重新校验，避免用上一帧的旧结果放行。
			CollectErrors();
			var blockers = CollectBlockers();
			if (m_errors.Count > 0 || blockers.Count > 0)
			{
				var problems = new List<string>();
				problems.AddRange(m_errors);
				problems.AddRange(blockers);
				EditorUtility.DisplayDialog("无法开始构建", JoinLines(problems), "确定");
				return;
			}

			var platform = CurrentPlatform;
			if (platform == null)
			{
				EditorUtility.DisplayDialog("参数有误", "平台不存在，请重新选择。", "确定");
				return;
			}

			// 平台切换可能触发导入/域重载，先把本次选择落盘，重载后仍能恢复。
			SaveRequest();

			var target = platform.BuildTarget;
			var group  = BuildPipeline.GetBuildTargetGroup(target);
			if (EditorUserBuildSettings.activeBuildTarget != target)
			{
				PromptSwitchBuildTarget(group, target);
				return;
			}

			try
			{
				var result = BuildRunner.Run(m_request);
				switch (result)
				{
					case EBuildRunResult.Succeeded:
						EditorUtility.DisplayDialog("构建完成", "构建已完成，产物与构建状态见 Logs 目录。", "确定");
						break;
					case EBuildRunResult.Failed:
						FuLogger.LogError("构建失败，详见 Console / Logs 构建状态。");
						EditorUtility.DisplayDialog("构建失败", "构建失败，详见 Console / Logs 构建状态。", "确定");
						break;
					case EBuildRunResult.ReloadScheduled:
						EditorUtility.DisplayDialog("等待域重载", "已应用设置，等待域重载后续跑构建。", "确定");
						break;
				}
			}
			catch (Exception e)
			{
				FuLogger.LogError($"构建执行异常：{e.Message}");
				EditorUtility.DisplayDialog("构建失败", $"构建执行异常：{e.Message}", "确定");
			}
		}

		/// <summary>
		/// 提示并引导切换当前激活的构建平台；不支持时说明原因。
		/// </summary>
		/// <param name="group">目标构建分组。</param>
		/// <param name="target">目标构建平台。</param>
		private static void PromptSwitchBuildTarget(BuildTargetGroup group, BuildTarget target)
		{
			var active = EditorUserBuildSettings.activeBuildTarget;
			var switchConfirmed = EditorUtility.DisplayDialog("平台不匹配",
			                                                  $"当前激活的平台是 {active}，目标构建平台是 {target}。是否切换到 {target}？切换完成后请再次点击构建。",
			                                                  "确定", "取消");
			if (!switchConfirmed) return;

			if (!BuildPipeline.IsBuildTargetSupported(group, target))
			{
				EditorUtility.DisplayDialog("平台不支持",
				                            $"当前编辑器未安装 {target} 构建支持，请在 Unity Hub 安装对应模块后重试。", "确定");
				return;
			}

			if (EditorUserBuildSettings.SwitchActiveBuildTarget(group, target)) return;

			FuLogger.LogError($"切换到构建目标 {target} 失败。");
			EditorUtility.DisplayDialog("切换平台失败", $"切换到 {target} 失败，请检查 Console。", "确定");
		}

		/// <summary>
		/// 从 JSON 文件导入构建请求到窗口，不立即执行。
		/// </summary>
		private void ImportRequestJson()
		{
			var path = EditorUtility.OpenFilePanel("导入构建请求 JSON", BuildStateStore.ProjectRoot, "json");
			if (string.IsNullOrEmpty(path)) return;

			try
			{
				m_request = BuildRequest.Load(path);
				ClampRequest();
				SaveRequest();
				EditorUtility.DisplayDialog("导入完成", "已载入请求参数，确认后点击「开始构建」。", "确定");
			}
			catch (Exception e)
			{
				FuLogger.LogError($"导入构建请求失败：{e.Message}");
				EditorUtility.DisplayDialog("导入失败", e.Message, "确定");
			}
		}

		/// <summary>
		/// 把当前请求导出为 JSON 文件。
		/// </summary>
		private void ExportRequestJson()
		{
			var path = EditorUtility.SaveFilePanel("导出构建请求 JSON", BuildStateStore.ProjectRoot,
			                                       "build-request.json", "json");
			if (string.IsNullOrEmpty(path)) return;

			try
			{
				File.WriteAllText(path, m_request.ToJson());
			}
			catch (Exception e)
			{
				FuLogger.LogError($"导出构建请求失败：{e.Message}");
				EditorUtility.DisplayDialog("导出失败", e.Message, "确定");
			}
		}

		/// <summary>
		/// 在文件管理器中打开 Logs 目录。
		/// </summary>
		private static void RevealLogsDirectory()
		{
			var logs = Path.Combine(BuildStateStore.ProjectRoot, "Logs");
			if (!Directory.Exists(logs)) Directory.CreateDirectory(logs);
			OpenFolder.Open(logs);
		}

		/// <summary>
		/// 把多行字符串拼成 HelpBox 文本。
		/// </summary>
		/// <param name="lines">文本行。</param>
		/// <returns>用换行符连接后的文本。</returns>
		private static string JoinLines(List<string> lines)
		{
			var builder = new StringBuilder();
			for (var i = 0; i < lines.Count; i++)
			{
				if (builder.Length > 0) builder.Append('\n');
				builder.Append(lines[i]);
			}

			return builder.ToString();
		}
	}
}

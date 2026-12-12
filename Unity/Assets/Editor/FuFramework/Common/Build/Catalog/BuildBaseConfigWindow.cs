using System;
using System.Collections.Generic;
using System.IO;
using AOT.Framework.ModuleSetting.Runtime;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建基础配置窗口：编辑 BuildBaseConfig 中的平台、环境、渠道与签名档案列表。
	/// 修改先留在内存并标记未保存，点「保存」才写盘；关闭时提示 Yes/No。
	/// default 渠道（编号 0）是身份基线，不允许删除；被渠道引用的签名档案不允许删除。
	/// </summary>
	public sealed class BuildBaseConfigWindow : EditorWindow
	{
		/// <summary>
		/// 磁盘上的真实构建数据资产；只在保存时写入。
		/// </summary>
		private BuildBaseConfig m_asset;

		/// <summary>
		/// 当前编辑的内存副本；所有编辑只改它。
		/// </summary>
		private BuildBaseConfig m_baseConfig;

		/// <summary>
		/// 构建数据的序列化包装。
		/// </summary>
		private SerializedObject m_serializedBaseConfig;

		/// <summary>
		/// 窗口滚动位置。
		/// </summary>
		private Vector2 m_scroll;

		/// <summary>
		/// 平台区是否展开。
		/// </summary>
		private bool m_platformsExpanded = true;

		/// <summary>
		/// 环境区是否展开。
		/// </summary>
		private bool m_environmentsExpanded = true;

		/// <summary>
		/// 渠道区是否展开。
		/// </summary>
		private bool m_channelsExpanded = true;

		/// <summary>
		/// 签名档案区是否展开。
		/// </summary>
		private bool m_signingProfilesExpanded = true;

		/// <summary>
		/// 待删除的平台下标；-1 表示无。
		/// </summary>
		private int m_deletePlatformIndex = -1;

		/// <summary>
		/// 待删除的环境下标；-1 表示无。
		/// </summary>
		private int m_deleteEnvironmentIndex = -1;

		/// <summary>
		/// 待删除的渠道下标；-1 表示无。
		/// </summary>
		private int m_deleteChannelIndex = -1;

		/// <summary>
		/// 待删除的签名档案下标；-1 表示无。
		/// </summary>
		private int m_deleteProfileIndex = -1;

		/// <summary>
		/// 是否请求新增平台。
		/// </summary>
		private bool m_addPlatform;

		/// <summary>
		/// 是否请求新增环境。
		/// </summary>
		private bool m_addEnvironment;

		/// <summary>
		/// 是否请求新增渠道。
		/// </summary>
		private bool m_addChannel;

		/// <summary>
		/// 是否请求新增签名档案。
		/// </summary>
		private bool m_addProfile;

		/// <summary>
		/// 是否有未写盘的修改。
		/// </summary>
		private bool m_dirty;

		/// <summary>
		/// 渠道 SDK 列表是否有增删改；这些操作不经过 PropertyField，需单独标记。
		/// </summary>
		private bool m_channelListChanged;


		/// <summary>
		/// 最近一次加载或保存时的资产快照；关闭时选 No 用它回滚。
		/// </summary>
		private string m_snapshot;

		/// <summary>
		/// 打开构建基础配置窗口。
		/// </summary>
		public static void Open()
		{
			var window = GetWindow<BuildBaseConfigWindow>(false, "构建基础配置", true);
			window.titleContent = new GUIContent("构建基础配置", "BuildBaseConfig.asset");
			window.minSize = new Vector2(900f, 760f);
			window.position = new Rect(window.position.x, window.position.y, 1164f, 1000f);
			window.Show();
		}

		/// <summary>
		/// 窗口启用时加载资产。
		/// </summary>
		private void OnEnable()
		{
			Undo.undoRedoPerformed += HandleUndoRedo;
			Reload();
		}

		/// <summary>
		/// 窗口停用时解除 Undo 回调。
		/// </summary>
		private void OnDisable()
		{
			Undo.undoRedoPerformed -= HandleUndoRedo;
		}

		/// <summary>
		/// 撤销/重做后重新同步序列化对象并刷新未保存状态。
		/// </summary>
		private void HandleUndoRedo()
		{
			if (m_serializedBaseConfig == null) return;
			m_serializedBaseConfig.Update();
			RefreshDirtyState();
			Repaint();
		}

		/// <summary>
		/// 窗口重新获得焦点且资产丢失时重新加载。
		/// </summary>
		private void OnFocus()
		{
			if (m_baseConfig == null) Reload();
		}

		/// <summary>
		/// 加载构建数据并重建序列化包装。
		/// </summary>
		private void Reload()
		{
			m_asset = BuildBaseConfig.EnsureBaseConfig();
			m_baseConfig = Instantiate(m_asset);
			m_baseConfig.name = m_asset.name;
			m_baseConfig.hideFlags = HideFlags.DontSave;
			m_serializedBaseConfig = new SerializedObject(m_baseConfig);
			ExpandAll(m_serializedBaseConfig.FindProperty("m_platforms"));
			ExpandAll(m_serializedBaseConfig.FindProperty("m_environments"));
			ExpandAll(m_serializedBaseConfig.FindProperty("m_channels"));
			ExpandAll(m_serializedBaseConfig.FindProperty("m_signingProfiles"));
			m_snapshot = EditorJsonUtility.ToJson(m_baseConfig);
			m_dirty    = false;
		}

		/// <summary>
		/// 展开数组中的全部元素；只在窗口加载与新元素创建时调用，逐帧绘制不得强制展开。
		/// </summary>
		/// <param name="arrayProperty">数组属性。</param>
		private static void ExpandAll(SerializedProperty arrayProperty)
		{
			for (var i = 0; i < arrayProperty.arraySize; i++)
			{
				arrayProperty.GetArrayElementAtIndex(i).isExpanded = true;
			}
		}

		/// <summary>
		/// 绘制窗口内容。
		/// </summary>
		private void OnGUI()
		{
			if (m_baseConfig == null) Reload();

			m_serializedBaseConfig.Update();

			DrawSaveBar();

			EditorGUI.BeginChangeCheck();

			m_scroll = EditorGUILayout.BeginScrollView(m_scroll);
			DrawPlatforms();
			EditorGUILayout.Space(10f);
			DrawEnvironments();
			EditorGUILayout.Space(10f);
			DrawChannels();
			EditorGUILayout.Space(10f);
			DrawSigningProfiles();
			EditorGUILayout.EndScrollView();

			var changed = EditorGUI.EndChangeCheck();
			if (m_channelListChanged) { m_channelListChanged = false; changed = true; }

			// 增删只在布局结束后执行，避免 GUILayout 组序列错位。
			if (m_addPlatform) { AddPlatform(); m_addPlatform = false; changed = true; }
			if (m_addEnvironment) { AddEnvironment(); m_addEnvironment = false; changed = true; }
			if (m_addChannel) { AddChannel(); m_addChannel = false; changed = true; }
			if (m_addProfile) { AddSigningProfile(); m_addProfile = false; changed = true; }
			if (m_deletePlatformIndex >= 0) { DeletePlatform(m_deletePlatformIndex); m_deletePlatformIndex = -1; changed = true; }
			if (m_deleteEnvironmentIndex >= 0) { DeleteEnvironment(m_deleteEnvironmentIndex); m_deleteEnvironmentIndex = -1; changed = true; }
			if (m_deleteChannelIndex >= 0) { DeleteChannel(m_deleteChannelIndex); m_deleteChannelIndex = -1; changed = true; }
			if (m_deleteProfileIndex >= 0) { DeleteSigningProfile(m_deleteProfileIndex); m_deleteProfileIndex = -1; changed = true; }

			if (!changed) return;

			Undo.RecordObject(m_baseConfig, "编辑渠道与签名");
			m_serializedBaseConfig.ApplyModifiedProperties();
			RefreshDirtyState();
		}

		/// <summary>
		/// 按当前内容与快照是否一致刷新未保存状态；一致时清除 dirty。
		/// </summary>
		private void RefreshDirtyState()
		{
			m_dirty = EditorJsonUtility.ToJson(m_baseConfig) != m_snapshot;
		}

		/// <summary>
		/// 四个根分区是否全部展开。
		/// </summary>
		private bool AllSectionsExpanded =>
			m_platformsExpanded && m_environmentsExpanded && m_channelsExpanded && m_signingProfilesExpanded;

		/// <summary>
		/// 设置四个根分区的展开状态。
		/// </summary>
		/// <param name="expanded">是否展开。</param>
		private void SetAllSectionsExpanded(bool expanded)
		{
			m_platformsExpanded      = expanded;
			m_environmentsExpanded   = expanded;
			m_channelsExpanded       = expanded;
			m_signingProfilesExpanded = expanded;
		}

		/// <summary>
		/// 绘制顶部操作栏：左侧全部收起/展开，右侧保存，无未保存修改时禁用。
		/// </summary>
		private void DrawSaveBar()
		{
			EditorGUILayout.BeginHorizontal();
			if (GUILayout.Button(AllSectionsExpanded ? "全部收起" : "全部展开", GUILayout.Width(100f)))
				SetAllSectionsExpanded(!AllSectionsExpanded);

			GUILayout.FlexibleSpace();
			if (m_dirty)
			{
				BuildEditorGui.DrawDirtyLabel();
				GUILayout.Space(6f);
			}

			using (new EditorGUI.DisabledScope(!m_dirty))
			{
				if (GUILayout.Button("保存", GUILayout.Width(120f))) SaveChanges();
			}
			EditorGUILayout.EndHorizontal();
		}

		// Unity 2022.3 起 EditorWindow 自带 public virtual 的 SaveChanges()，这里有意用 new 遮蔽，不参与其未保存变更机制。
		/// <summary>
		/// 把当前修改写入磁盘并刷新快照。
		/// </summary>
		private new void SaveChanges()
		{
			if (m_asset == null || !AssetDatabase.Contains(m_asset))
			{
				EditorUtility.DisplayDialog("保存失败", "构建数据资产尚未导入完成，请稍后重试。", "确定");
				return;
			}

			m_serializedBaseConfig.ApplyModifiedProperties();
			EditorUtility.CopySerialized(m_baseConfig, m_asset);
			EditorUtility.SetDirty(m_asset);
			AssetDatabase.SaveAssets();
			m_snapshot = EditorJsonUtility.ToJson(m_baseConfig);
			m_dirty    = false;
		}

		// 同上，EditorWindow 自带 public virtual 的 DiscardChanges()，这里有意用 new 遮蔽。
		/// <summary>
		/// 放弃未保存的修改，把资产恢复到最近一次加载或保存时的状态。
		/// </summary>
		private new void DiscardChanges()
		{
			if (!string.IsNullOrEmpty(m_snapshot)) EditorJsonUtility.FromJsonOverwrite(m_snapshot, m_baseConfig);
			m_serializedBaseConfig.Update();
			m_dirty = false;
		}

		/// <summary>
		/// 窗口关闭时若有未保存修改，提示是否保存；域重载/资源导入期间不弹框。
		/// </summary>
		private void OnDestroy()
		{
			if (m_dirty && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
			{
				var save = EditorUtility.DisplayDialog("未保存的修改",
					$"「{titleContent.text}」有未保存的修改，是否保存？", "Yes", "No");
				if (save) SaveChanges();
			}

			if (m_baseConfig != null) DestroyImmediate(m_baseConfig);
		}

		/// <summary>
		/// 绘制平台列表。
		/// </summary>
		private void DrawPlatforms()
		{
			m_platformsExpanded = BuildEditorGui.DrawFoldoutHeader(m_platformsExpanded, "平台");
			if (!m_platformsExpanded) return;

			var platforms = m_serializedBaseConfig.FindProperty("m_platforms");

			for (var i = 0; i < platforms.arraySize; i++)
			{
				var element = platforms.GetArrayElementAtIndex(i);
				var id      = element.FindPropertyRelative("m_platformId").stringValue;

				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField($"平台 {i} - {id}", EditorStyles.boldLabel);
				if (GUILayout.Button("删除", GUILayout.Width(60f))) m_deletePlatformIndex = i;
				EditorGUILayout.EndHorizontal();

				var platformIdProperty = element.FindPropertyRelative("m_platformId");
				EditorGUILayout.LabelField(new GUIContent("Platform Id", "平台编号由 Build Target 自动生成，必须与运行时 PlatformName 一致（Android/iOS/Windows/WebGL/MacOs），不可手改"), new GUIContent(platformIdProperty.stringValue));
				if (!IsRuntimePlatformId(platformIdProperty.stringValue))
					EditorGUILayout.HelpBox($"平台编号 {platformIdProperty.stringValue} 与运行时平台名不一致，构建出的包可能找不到 CDN 资源；重新切换 Build Target 可自动修正。", MessageType.Warning);

				var buildTargetProperty = element.FindPropertyRelative("m_buildTarget");
				var previousPlatformId  = platformIdProperty.stringValue;
				EditorGUI.BeginChangeCheck();
				EditorGUILayout.PropertyField(buildTargetProperty);
				if (EditorGUI.EndChangeCheck())
				{
					var newPlatformId = MakeUniquePlatformId(platforms, i, PlatformIdForTarget((BuildTarget)buildTargetProperty.intValue));
					platformIdProperty.stringValue = newPlatformId;
					if (!string.Equals(previousPlatformId, newPlatformId, StringComparison.Ordinal))
						ReplaceChannelPlatformReference(previousPlatformId, newPlatformId);
				}

				EditorGUILayout.PropertyField(element.FindPropertyRelative("m_outputKind"));

				// Adapter 用于区分同一 BuildTarget 下的不同打包方式（当前只有 WebGL 系：WebGL / 微信 / 抖音），仅 WebGL 目标显示。
				if (element.FindPropertyRelative("m_buildTarget").intValue == (int)BuildTarget.WebGL)
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_adapter"));

				EditorGUILayout.PropertyField(element.FindPropertyRelative("m_downloadingMaxNum"));
				EditorGUILayout.PropertyField(element.FindPropertyRelative("m_failedTryAgainNum"));
				EditorGUILayout.PropertyField(element.FindPropertyRelative("m_asyncSystemMaxSlicePerFrame"));
				EditorGUILayout.EndVertical();
			}

			if (BuildEditorGui.DrawGreenButton("添加平台")) m_addPlatform = true;
		}

		/// <summary>
		/// 绘制环境列表。
		/// </summary>
		private void DrawEnvironments()
		{
			m_environmentsExpanded = BuildEditorGui.DrawFoldoutHeader(m_environmentsExpanded, "环境");
			if (!m_environmentsExpanded) return;

			var environments = m_serializedBaseConfig.FindProperty("m_environments");

			for (var i = 0; i < environments.arraySize; i++)
			{
				var element = environments.GetArrayElementAtIndex(i);
				var id      = element.FindPropertyRelative("m_environmentId").stringValue;
				var name    = element.FindPropertyRelative("m_displayName").stringValue;
				if (string.IsNullOrEmpty(name)) name = id;

				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField($"环境 {i} - {name}", EditorStyles.boldLabel);
				if (GUILayout.Button("删除", GUILayout.Width(60f))) m_deleteEnvironmentIndex = i;
				EditorGUILayout.EndHorizontal();

				if (IsDuplicateEnvironmentId(environments, i, id))
					EditorGUILayout.HelpBox($"环境编号 {id} 与其他环境重复；构建请求按编号查找只会命中第一个。", MessageType.Warning);

				EditorGUILayout.PropertyField(element.FindPropertyRelative("m_environmentId"));
				EditorGUILayout.PropertyField(element.FindPropertyRelative("m_displayName"));
				EditorGUILayout.PropertyField(element.FindPropertyRelative("m_cdnRoot"));
				EditorGUILayout.PropertyField(element.FindPropertyRelative("m_selectionPolicy"));
				EditorGUILayout.PropertyField(element.FindPropertyRelative("m_bundleUploadMode"));
				DrawUploadTargetField(element);
				EditorGUILayout.PropertyField(element.FindPropertyRelative("m_forceUpdate"));
				EditorGUILayout.PropertyField(element.FindPropertyRelative("m_showUpdateTips"));
				EditorGUILayout.PropertyField(element.FindPropertyRelative("m_updateAnnouncement"));
				EditorGUILayout.PropertyField(element.FindPropertyRelative("m_appDownloadUrl"));
				EditorGUILayout.EndVertical();
			}

			if (BuildEditorGui.DrawGreenButton("添加环境")) m_addEnvironment = true;
		}

		/// <summary>
		/// 绘制上传目标输入框：为空时按上传方式叠加灰色示例占位，提示该填什么。
		/// </summary>
		/// <param name="element">环境序列化元素。</param>
		private static void DrawUploadTargetField(SerializedProperty element)
		{
			var targetProperty = element.FindPropertyRelative("m_bundleUploadTarget");
			var modeProperty   = element.FindPropertyRelative("m_bundleUploadMode");

			var rect  = EditorGUILayout.GetControlRect();
			var label = new GUIContent(targetProperty.displayName, targetProperty.tooltip);

			EditorGUI.BeginChangeCheck();
			var value = EditorGUI.TextField(rect, label, targetProperty.stringValue);
			if (EditorGUI.EndChangeCheck()) targetProperty.stringValue = value;

			// 有值或正在输入时不叠加占位，避免盖住光标与已输入文本。
			if (!string.IsNullOrEmpty(targetProperty.stringValue) || EditorGUIUtility.editingTextField) return;

			var placeholder   = UploadTargetPlaceholder((EBundleUploadMode)modeProperty.enumValueIndex);
			var hintWidth     = Mathf.Max(0f, rect.width - EditorGUIUtility.labelWidth - 4f);
			var hintRect      = new Rect(rect.x + EditorGUIUtility.labelWidth + 2f, rect.y, hintWidth, rect.height);
			var previousColor = GUI.color;
			GUI.color = new Color(1f, 1f, 1f, 0.45f);
			GUI.Label(hintRect, placeholder, EditorStyles.label);
			GUI.color = previousColor;

			// 外部命令模式的占位符较多，放在字段下方用固定宽度展示，避免 tooltip 按屏幕宽度乱折行。
			if ((EBundleUploadMode)modeProperty.enumValueIndex == EBundleUploadMode.ExternalCommand)
			{
				EditorGUILayout.HelpBox(
					"占位符：{file} 单个文件路径；{source} 资源目录；{target} 平台/v主.次；" +
					"{platform} 平台；{version} 完整 App 版本；{app} 主.次。\n" +
					"示例：ossutil cp \"{file}\" oss://bucket/CDN/{target}/",
					MessageType.None);
			}
		}

		/// <summary>
		/// 按上传方式返回上传目标的灰色示例文本。
		/// </summary>
		/// <param name="mode">上传方式。</param>
		/// <returns>示例文本。</returns>
		private static string UploadTargetPlaceholder(EBundleUploadMode mode)
		{
			switch (mode)
			{
				case EBundleUploadMode.LocalDirectory:
					return "例如 D:/cdn 或 //nas/cdn";
				case EBundleUploadMode.ExternalCommand:
					return "例如 ossutil cp \"{file}\" oss://bucket/CDN/{target}/";
				default:
					return "（先选择上传方式）";
			}
		}

		/// <summary>
		/// 新增一个平台并填入默认值。
		/// </summary>
		private void AddPlatform()
		{
			var platforms = m_serializedBaseConfig.FindProperty("m_platforms");
			platforms.InsertArrayElementAtIndex(platforms.arraySize);
			var element = platforms.GetArrayElementAtIndex(platforms.arraySize - 1);
			element.isExpanded = true;
			element.FindPropertyRelative("m_buildTarget").intValue  = (int)BuildTarget.Android;
			element.FindPropertyRelative("m_platformId").stringValue = MakeUniquePlatformId(platforms, platforms.arraySize - 1, PlatformIdForTarget(BuildTarget.Android));
			element.FindPropertyRelative("m_outputKind").intValue   = (int)EBuildOutputKind.Apk;
			element.FindPropertyRelative("m_adapter").stringValue   = string.Empty;
			element.FindPropertyRelative("m_downloadingMaxNum").intValue = GameSetting.DEFAULT_DOWNLOADING_MAX_NUM;
			element.FindPropertyRelative("m_failedTryAgainNum").intValue = GameSetting.DEFAULT_FAILED_TRY_AGAIN_NUM;
			element.FindPropertyRelative("m_asyncSystemMaxSlicePerFrame").intValue = GameSetting.DEFAULT_ASYNC_SYSTEM_MAX_SLICE_PER_FRAME;
		}

		/// <summary>
		/// 删除指定下标的平台。
		/// </summary>
		/// <param name="index">平台下标。</param>
		private void DeletePlatform(int index)
		{
			var platforms = m_serializedBaseConfig.FindProperty("m_platforms");
			if (index < 0 || index >= platforms.arraySize) return;

			var platformId = platforms.GetArrayElementAtIndex(index).FindPropertyRelative("m_platformId").stringValue;
			var referenced = CountChannelPlatformReferences(platformId);
			var message = referenced > 0
				? $"平台 {platformId} 仍被 {referenced} 个渠道的 Valid Platforms 引用，删除后这些引用会变成无效编号。确定删除？"
				: $"确定删除平台 {platformId}？";
			if (!EditorUtility.DisplayDialog("删除平台", message, "删除", "取消")) return;

			// 引用类型元素第一次删除只会置空，需再删一次才真正移除。
			var sizeBefore = platforms.arraySize;
			platforms.DeleteArrayElementAtIndex(index);
			if (platforms.arraySize == sizeBefore) platforms.DeleteArrayElementAtIndex(index);
		}

		/// <summary>
		/// 新增一个环境并填入默认值。
		/// </summary>
		private void AddEnvironment()
		{
			var environments = m_serializedBaseConfig.FindProperty("m_environments");
			environments.InsertArrayElementAtIndex(environments.arraySize);
			var element = environments.GetArrayElementAtIndex(environments.arraySize - 1);
			element.isExpanded = true;
			element.FindPropertyRelative("m_environmentId").stringValue   = NextEnvironmentId(environments);
			element.FindPropertyRelative("m_displayName").stringValue     = "新环境";
			element.FindPropertyRelative("m_cdnRoot").stringValue         = string.Empty;
			element.FindPropertyRelative("m_selectionPolicy").intValue    = (int)EBuildSelectionPolicy.Fixed;
			element.FindPropertyRelative("m_bundleUploadMode").intValue   = (int)EBundleUploadMode.None;
			element.FindPropertyRelative("m_bundleUploadTarget").stringValue = string.Empty;
			element.FindPropertyRelative("m_forceUpdate").boolValue       = false;
			element.FindPropertyRelative("m_showUpdateTips").boolValue    = true;
			element.FindPropertyRelative("m_updateAnnouncement").stringValue = string.Empty;
			element.FindPropertyRelative("m_appDownloadUrl").stringValue  = string.Empty;
		}

		/// <summary>
		/// 删除指定下标的环境。
		/// </summary>
		/// <param name="index">环境下标。</param>
		private void DeleteEnvironment(int index)
		{
			var environments = m_serializedBaseConfig.FindProperty("m_environments");
			if (index < 0 || index >= environments.arraySize) return;

			var sizeBefore = environments.arraySize;
			environments.DeleteArrayElementAtIndex(index);
			if (environments.arraySize == sizeBefore) environments.DeleteArrayElementAtIndex(index);
		}

		/// <summary>
		/// 按 BuildTarget 生成与运行时 PlatformName 一致的平台编号（未知目标回退枚举名）。
		/// </summary>
		/// <param name="target">Unity 构建目标。</param>
		/// <returns>平台编号。</returns>
		private static string PlatformIdForTarget(BuildTarget target)
		{
			switch (target)
			{
				case BuildTarget.Android:            return "Android";
				case BuildTarget.iOS:                return "iOS";
				case BuildTarget.StandaloneWindows64: return "Windows";
				case BuildTarget.StandaloneOSX:      return "MacOs";
				case BuildTarget.WebGL:              return "WebGL";
				default:                             return target.ToString();
			}
		}

		/// <summary>
		/// 判断平台编号是否与运行时 PlatformName 之一一致。
		/// </summary>
		/// <param name="platformId">平台编号。</param>
		/// <returns>是否一致。</returns>
		private static bool IsRuntimePlatformId(string platformId)
		{
			return string.Equals(platformId, "Android", StringComparison.Ordinal)
			       || string.Equals(platformId, "iOS", StringComparison.Ordinal)
			       || string.Equals(platformId, "Windows", StringComparison.Ordinal)
			       || string.Equals(platformId, "WebGL", StringComparison.Ordinal)
			       || string.Equals(platformId, "MacOs", StringComparison.Ordinal);
		}

		/// <summary>
		/// 保证平台编号在同一列表内唯一；重名时追加数字后缀。
		/// </summary>
		/// <param name="platforms">平台数组属性。</param>
		/// <param name="selfIndex">当前平台元素下标（跳过自身）。</param>
		/// <param name="baseId">基础编号。</param>
		/// <returns>唯一的平台编号。</returns>
		private static string MakeUniquePlatformId(SerializedProperty platforms, int selfIndex, string baseId)
		{
			var candidate = baseId;
			var suffix    = 2;
			while (true)
			{
				var exists = false;
				for (var i = 0; i < platforms.arraySize; i++)
				{
					if (i == selfIndex) continue;
					if (platforms.GetArrayElementAtIndex(i).FindPropertyRelative("m_platformId").stringValue != candidate) continue;
					exists = true;
					break;
				}

				if (!exists) return candidate;
				candidate = baseId + suffix;
				suffix++;
			}
		}

		/// <summary>
		/// 判断环境编号是否与前面的环境重复。
		/// </summary>
		/// <param name="environments">环境数组属性。</param>
		/// <param name="index">当前环境下标。</param>
		/// <param name="id">环境编号。</param>
		/// <returns>是否与前项重复。</returns>
		private static bool IsDuplicateEnvironmentId(SerializedProperty environments, int index, string id)
		{
			if (string.IsNullOrEmpty(id)) return false;
			for (var i = 0; i < index; i++)
			{
				if (string.Equals(environments.GetArrayElementAtIndex(i).FindPropertyRelative("m_environmentId").stringValue, id,
				                  StringComparison.Ordinal))
					return true;
			}

			return false;
		}

		/// <summary>
		/// 把渠道 Valid Platforms 里的旧平台编号替换为新编号；新编号已存在时删除旧项，避免重复。
		/// </summary>
		/// <param name="oldId">旧平台编号。</param>
		/// <param name="newId">新平台编号。</param>
		private void ReplaceChannelPlatformReference(string oldId, string newId)
		{
			if (string.IsNullOrEmpty(oldId) || string.Equals(oldId, newId, StringComparison.Ordinal)) return;

			var channels = m_serializedBaseConfig.FindProperty("m_channels");
			for (var i = 0; i < channels.arraySize; i++)
			{
				var valid  = channels.GetArrayElementAtIndex(i).FindPropertyRelative("m_validPlatforms");
				var hasNew = ListContains(valid, newId);
				for (var j = valid.arraySize - 1; j >= 0; j--)
				{
					if (!string.Equals(valid.GetArrayElementAtIndex(j).stringValue, oldId, StringComparison.Ordinal)) continue;
					if (hasNew)
					{
						valid.DeleteArrayElementAtIndex(j);
					}
					else
					{
						valid.GetArrayElementAtIndex(j).stringValue = newId;
						hasNew = true;
					}
				}
			}
		}

		/// <summary>
		/// 统计渠道 Valid Platforms 中引用指定平台编号的渠道数。
		/// </summary>
		/// <param name="platformId">平台编号。</param>
		/// <returns>引用渠道数。</returns>
		private int CountChannelPlatformReferences(string platformId)
		{
			var count    = 0;
			var channels = m_serializedBaseConfig.FindProperty("m_channels");
			for (var i = 0; i < channels.arraySize; i++)
			{
				if (ListContains(channels.GetArrayElementAtIndex(i).FindPropertyRelative("m_validPlatforms"), platformId)) count++;
			}

			return count;
		}

		/// <summary>
		/// 生成不重复的环境编号。
		/// </summary>
		/// <param name="environments">环境数组属性。</param>
		/// <returns>环境编号。</returns>
		private static string NextEnvironmentId(SerializedProperty environments)
		{
			var suffix = environments.arraySize;
			while (true)
			{
				var candidate = $"environment{suffix}";
				var exists    = false;
				for (var i = 0; i < environments.arraySize; i++)
				{
					if (environments.GetArrayElementAtIndex(i).FindPropertyRelative("m_environmentId").stringValue != candidate) continue;
					exists = true;
					break;
				}

				if (!exists) return candidate;
				suffix++;
			}
		}

		/// <summary>
		/// 绘制渠道列表。
		/// </summary>
		private void DrawChannels()
		{
			m_channelsExpanded = BuildEditorGui.DrawFoldoutHeader(m_channelsExpanded, "渠道");
			if (!m_channelsExpanded) return;

			var channels = m_serializedBaseConfig.FindProperty("m_channels");
			EditorGUILayout.HelpBox("default 渠道（编号 0）是编辑器启动与构建结束的身份基线，不能删除。", MessageType.Info);
			EditorGUILayout.HelpBox(
				"渠道 SDK：路径相对仓库根（绝对路径也支持）；zip 根内容会逐个解压到 Assets/Plugins/Android/ChannelSDK/，同名后者覆盖；构建结束 / 编辑器退出 / 启动时自动回滚。真实 SDK 不入库，只有测试 SDK 与 README 入库。",
				MessageType.Info);

			for (var i = 0; i < channels.arraySize; i++)
			{
				var element = channels.GetArrayElementAtIndex(i);
				var id      = element.FindPropertyRelative("m_channelId");
				var name    = element.FindPropertyRelative("m_channelName").stringValue;
				if (string.IsNullOrEmpty(name)) name = id.intValue.ToString();

				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				if (s_channelFoldoutStyle == null)
					s_channelFoldoutStyle = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
				element.isExpanded = EditorGUILayout.Foldout(element.isExpanded, $"渠道 {i} - {name}", true, s_channelFoldoutStyle);
				if (GUILayout.Button("删除", GUILayout.Width(60f))) m_deleteChannelIndex = i;
				EditorGUILayout.EndHorizontal();

				if (element.isExpanded)
				{
					// 图标放在渠道卡片顶部；路径字段仍在下方可直接编辑，这里提供对象选择器回写路径。
					var iconProp    = element.FindPropertyRelative("m_iconPath");
					var currentIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconProp.stringValue);
					EditorGUILayout.BeginHorizontal();
					EditorGUILayout.LabelField("图标选择", GUILayout.Width(EditorGUIUtility.labelWidth));
					var pickedIcon = (Texture2D)EditorGUILayout.ObjectField(currentIcon, typeof(Texture2D), false,
						GUILayout.Width(54f), GUILayout.Height(54f));
					EditorGUILayout.EndHorizontal();
					if (pickedIcon != currentIcon)
						iconProp.stringValue = pickedIcon == null ? string.Empty : AssetDatabase.GetAssetPath(pickedIcon);

					EditorGUILayout.LabelField(new GUIContent("Channel Id（只读）", "渠道编号，自动生成、全链路唯一；0 是 default 渠道（不能删除）"), new GUIContent(id.intValue.ToString()));
					DrawChannelField(element, "m_channelName", "Channel Name");
					DrawChannelField(element, "m_applicationId", "Application Id");
					DrawChannelField(element, "m_productName", "Product Name");
					DrawSigningProfileField(element);
					DrawSdkPackagesField(element);
					DrawSdkPackageHashesField(element);
					DrawValidPlatformsField(element);
					DrawChannelField(element, "m_defines",
						"Defines（该渠道额外启用的脚本宏，如 CHANNEL_HUAWEI）", true);
				}

				EditorGUILayout.EndVertical();
				if (i < channels.arraySize - 1) EditorGUILayout.Space(16f);
			}

			if (BuildEditorGui.DrawGreenButton("添加渠道")) m_addChannel = true;
		}

		/// <summary>
		/// 带字段说明的渠道字段标签宽度。
		/// </summary>
		private const float CHANNEL_HINT_LABEL_WIDTH = 420f;

		/// <summary>
		/// 渠道标题用的加粗折叠样式；静态字段不会被 EditorWindow 序列化。
		/// </summary>
		private static GUIStyle s_channelFoldoutStyle;

		/// <summary>
		/// 绘制渠道的单个字段。
		/// </summary>
		/// <param name="element">渠道元素属性。</param>
		/// <param name="propertyName">字段名。</param>
		/// <param name="label">显示标签；可带括号说明。</param>
		/// <param name="wideLabel">是否临时加宽标签列以容纳说明。</param>
		private static void DrawChannelField(SerializedProperty element, string propertyName, string label, bool wideLabel = false)
		{
			var previousLabelWidth = EditorGUIUtility.labelWidth;
			if (wideLabel) EditorGUIUtility.labelWidth = CHANNEL_HINT_LABEL_WIDTH;

			var property = element.FindPropertyRelative(propertyName);
			EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip), true);

			EditorGUIUtility.labelWidth = previousLabelWidth;
		}

		/// <summary>
		/// 绘制签名档案下拉：只允许选择已有的签名档案编号，空值表示沿用 default 渠道。
		/// </summary>
		/// <param name="element">渠道元素属性。</param>
		private void DrawSigningProfileField(SerializedProperty element)
		{
			var signingId = element.FindPropertyRelative("m_signingProfileId");
			var profiles  = m_serializedBaseConfig.FindProperty("m_signingProfiles");

			var options = new string[profiles.arraySize + 1];
			options[0] = "(无)";
			var index = 0;
			for (var i = 0; i < profiles.arraySize; i++)
			{
				var profileId = profiles.GetArrayElementAtIndex(i).FindPropertyRelative("m_profileId").stringValue;
				options[i + 1] = profileId;
				if (string.Equals(signingId.stringValue, profileId, StringComparison.Ordinal)) index = i + 1;
			}

			var newIndex = EditorGUILayout.Popup(new GUIContent("Signing Profile Id", "空=使用 default 渠道的签名档案"),
				index, options);
			if (newIndex == index) return;

			Undo.RecordObject(m_baseConfig, "修改渠道签名档案");
			signingId.stringValue = newIndex == 0 ? string.Empty : options[newIndex];
			m_channelListChanged = true;
		}

		/// <summary>
		/// 绘制允许平台勾选：勾选表示限制到这些平台，全部不勾表示不限平台。
		/// </summary>
		/// <param name="element">渠道元素属性。</param>
		private void DrawValidPlatformsField(SerializedProperty element)
		{
			var valid     = element.FindPropertyRelative("m_validPlatforms");
			var platforms = m_serializedBaseConfig.FindProperty("m_platforms");

			EditorGUILayout.LabelField("Valid Platforms（勾选=仅允许这些平台；全不勾=不限）", EditorStyles.boldLabel);
			if (platforms.arraySize == 0)
			{
				EditorGUILayout.LabelField("(构建数据中没有平台)", EditorStyles.miniLabel);
				return;
			}

			EditorGUI.indentLevel++;
			for (var i = 0; i < platforms.arraySize; i++)
			{
				var platformId = platforms.GetArrayElementAtIndex(i).FindPropertyRelative("m_platformId").stringValue;
				var has        = ListContains(valid, platformId);
				var newHas     = EditorGUILayout.ToggleLeft(platformId, has);
				if (newHas == has) continue;

				Undo.RecordObject(m_baseConfig, "修改渠道允许平台");
				SetListContains(valid, platformId, newHas);
				m_channelListChanged = true;
			}
			EditorGUI.indentLevel--;
		}

		/// <summary>
		/// 判断字符串列表属性是否包含指定值。
		/// </summary>
		/// <param name="list">字符串列表属性。</param>
		/// <param name="value">要查找的值。</param>
		/// <returns>是否包含。</returns>
		private static bool ListContains(SerializedProperty list, string value)
		{
			for (var i = 0; i < list.arraySize; i++)
			{
				if (string.Equals(list.GetArrayElementAtIndex(i).stringValue, value, StringComparison.Ordinal)) return true;
			}

			return false;
		}

		/// <summary>
		/// 按包含状态增删字符串列表项。
		/// </summary>
		/// <param name="list">字符串列表属性。</param>
		/// <param name="value">要增删的值。</param>
		/// <param name="enabled">true 添加，false 删除。</param>
		private static void SetListContains(SerializedProperty list, string value, bool enabled)
		{
			var index = -1;
			for (var i = 0; i < list.arraySize; i++)
			{
				if (!string.Equals(list.GetArrayElementAtIndex(i).stringValue, value, StringComparison.Ordinal)) continue;
				index = i;
				break;
			}

			if (enabled)
			{
				if (index >= 0) return;
				list.InsertArrayElementAtIndex(list.arraySize);
				list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = value;
				return;
			}

			if (index >= 0) list.DeleteArrayElementAtIndex(index);
		}

		/// <summary>
		/// 绘制渠道 SDK 包列表：每行支持文本编辑与 zip 文件选择。
		/// </summary>
		/// <param name="element">渠道元素属性。</param>
		private void DrawSdkPackagesField(SerializedProperty element)
		{
			var packages = element.FindPropertyRelative("m_sdkPackages");
			var hashes   = element.FindPropertyRelative("m_sdkPackageHashes");

			EditorGUILayout.Space(8f);
			EditorGUILayout.BeginHorizontal();
			var foldoutRect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight, GUILayout.Width(16f));
			packages.isExpanded = EditorGUI.Foldout(foldoutRect, packages.isExpanded, GUIContent.none, true);
			EditorGUILayout.LabelField("Sdk Packages（原生 SDK 的 zip 路径，相对仓库根或绝对路径；构建时解压注入）",
				EditorStyles.boldLabel, GUILayout.Width(Mathf.Max(200f, EditorGUIUtility.currentViewWidth - 100f)));
			GUILayout.Label(packages.arraySize.ToString(), EditorStyles.miniLabel, GUILayout.Width(40f));
			EditorGUILayout.EndHorizontal();

			if (!packages.isExpanded) return;

			for (var i = 0; i < packages.arraySize; i++)
			{
				var item = packages.GetArrayElementAtIndex(i);
				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.PropertyField(item, GUIContent.none);
				if (GUILayout.Button("选择…", GUILayout.Width(64f))) PickSdkPackage(item);
				EditorGUILayout.EndHorizontal();
			}

			EditorGUILayout.BeginHorizontal();
			GUILayout.FlexibleSpace();
			if (GUILayout.Button("+", GUILayout.Width(22f))) AddSdkPackage(packages, hashes);
			using (new EditorGUI.DisabledScope(packages.arraySize == 0))
			{
				if (GUILayout.Button("−", GUILayout.Width(22f)))
					DeleteSdkPackage(packages, hashes, packages.arraySize - 1);
			}
			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 绘制渠道 SDK 哈希列表，并提供「按 SDK 包计算并填入」按钮。
		/// </summary>
		/// <param name="element">渠道元素属性。</param>
		private void DrawSdkPackageHashesField(SerializedProperty element)
		{
			DrawChannelField(element, "m_sdkPackageHashes",
				"Sdk Package Hashes（与包同序的 SHA-256；空=不锁定，非空时数量必须与包一致）", true);

			EditorGUILayout.BeginHorizontal();
			GUILayout.FlexibleSpace();
			if (GUILayout.Button("按 SDK 包计算并填入哈希", GUILayout.Width(200f)))
				ComputeSdkPackageHashes(element);
			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 按当前 SDK 包顺序计算 SHA-256 并整体写回哈希列表；任一包缺失或无效时一项都不写。
		/// 只改内存副本，仍需点「保存」才落盘。
		/// </summary>
		/// <param name="element">渠道元素属性。</param>
		private void ComputeSdkPackageHashes(SerializedProperty element)
		{
			var packages = element.FindPropertyRelative("m_sdkPackages");
			var hashes   = element.FindPropertyRelative("m_sdkPackageHashes");

			var pathList = new List<string>(packages.arraySize);
			for (var i = 0; i < packages.arraySize; i++)
				pathList.Add(packages.GetArrayElementAtIndex(i).stringValue);

			if (!BuildChannelSdk.TryValidate(pathList, null, out _, out var computed, out var error))
			{
				EditorUtility.DisplayDialog("计算渠道 SDK 哈希失败", error, "确定");
				return;
			}

			Undo.RecordObject(m_baseConfig, "计算渠道 SDK 哈希");
			hashes.arraySize = computed.Length;
			for (var i = 0; i < computed.Length; i++)
				hashes.GetArrayElementAtIndex(i).stringValue = computed[i];
			m_channelListChanged = true;
		}

		/// <summary>
		/// 选择 zip 文件并写入对应列表项；仓库内路径存相对路径，仓库外存绝对路径。
		/// </summary>
		/// <param name="item">SDK 包列表项。</param>
		private void PickSdkPackage(SerializedProperty item)
		{
			var startDirectory = BuildChannelSdk.RepositoryRoot;
			if (!string.IsNullOrEmpty(item.stringValue))
			{
				try
				{
					var directory = Path.GetDirectoryName(BuildChannelSdk.ResolvePackagePath(item.stringValue));
					if (!string.IsNullOrEmpty(directory)) startDirectory = directory;
				}
				catch (Exception)
				{
					// 路径非法时回退到仓库根，不中断窗口绘制。
				}
			}

			var selected = EditorUtility.OpenFilePanel("选择渠道 SDK 包", startDirectory, "zip");
			if (string.IsNullOrEmpty(selected)) return;

			Undo.RecordObject(m_baseConfig, "选择渠道 SDK 包");
			item.stringValue = ToStoredPath(selected);
			m_channelListChanged = true;
		}

		/// <summary>
		/// 追加一个空的 SDK 包；若哈希列表与包列表原本对齐，同步追加空哈希。
		/// </summary>
		/// <param name="packages">SDK 包数组属性。</param>
		/// <param name="hashes">哈希数组属性。</param>
		private void AddSdkPackage(SerializedProperty packages, SerializedProperty hashes)
		{
			Undo.RecordObject(m_baseConfig, "添加渠道 SDK 包");
			var aligned = hashes.arraySize == packages.arraySize;
			packages.InsertArrayElementAtIndex(packages.arraySize);
			packages.GetArrayElementAtIndex(packages.arraySize - 1).stringValue = string.Empty;

			if (aligned)
			{
				hashes.InsertArrayElementAtIndex(hashes.arraySize);
				hashes.GetArrayElementAtIndex(hashes.arraySize - 1).stringValue = string.Empty;
			}

			m_channelListChanged = true;
		}

		/// <summary>
		/// 删除指定下标的 SDK 包；若哈希列表与包列表原本对齐，同步删除对应哈希。
		/// </summary>
		/// <param name="packages">SDK 包数组属性。</param>
		/// <param name="hashes">哈希数组属性。</param>
		/// <param name="index">要删除的下标。</param>
		private void DeleteSdkPackage(SerializedProperty packages, SerializedProperty hashes, int index)
		{
			if (index < 0 || index >= packages.arraySize) return;

			Undo.RecordObject(m_baseConfig, "删除渠道 SDK 包");
			if (hashes.arraySize == packages.arraySize) hashes.DeleteArrayElementAtIndex(index);
			packages.DeleteArrayElementAtIndex(index);
			m_channelListChanged = true;
		}

		/// <summary>
		/// 把选择器返回的绝对路径转成存储形式：仓库内为相对路径，仓库外保留绝对路径。
		/// </summary>
		/// <param name="absolutePath">绝对路径。</param>
		/// <returns>存储路径。</returns>
		private static string ToStoredPath(string absolutePath)
		{
			var fullPath = Path.GetFullPath(absolutePath);
			var root     = Path.GetFullPath(BuildChannelSdk.RepositoryRoot);
			if (!root.EndsWith(Path.DirectorySeparatorChar.ToString())) root += Path.DirectorySeparatorChar;

			return fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)
				? fullPath.Substring(root.Length).Replace('\\', '/')
				: fullPath;
		}

		/// <summary>
		/// 绘制签名档案列表。
		/// </summary>
		private void DrawSigningProfiles()
		{
			m_signingProfilesExpanded = BuildEditorGui.DrawFoldoutHeader(m_signingProfilesExpanded, "签名档案");
			if (!m_signingProfilesExpanded) return;

			var profiles = m_serializedBaseConfig.FindProperty("m_signingProfiles");
			EditorGUILayout.HelpBox("密码只存环境变量名（如 FU_KEYSTORE_PASS / FU_KEYALIAS_PASS），不写进资产。", MessageType.Info);

			for (var i = 0; i < profiles.arraySize; i++)
			{
				var element = profiles.GetArrayElementAtIndex(i);
				var name    = element.FindPropertyRelative("m_profileId").stringValue;
				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField($"签名档案 {i} - {name}", EditorStyles.boldLabel);
				if (GUILayout.Button("删除", GUILayout.Width(60f))) m_deleteProfileIndex = i;
				EditorGUILayout.EndHorizontal();

				EditorGUILayout.PropertyField(element, GUIContent.none, true);
				EditorGUILayout.EndVertical();
			}

			if (BuildEditorGui.DrawGreenButton("添加签名档案")) m_addProfile = true;
		}

		/// <summary>
		/// 新增一个渠道并填入空默认值。
		/// </summary>
		private void AddChannel()
		{
			var channels = m_serializedBaseConfig.FindProperty("m_channels");
			channels.InsertArrayElementAtIndex(channels.arraySize);
			var element = channels.GetArrayElementAtIndex(channels.arraySize - 1);
			element.isExpanded = true;
			element.FindPropertyRelative("m_channelId").intValue = NextChannelId(channels);
			element.FindPropertyRelative("m_channelName").stringValue = "newChannel";
			element.FindPropertyRelative("m_applicationId").stringValue = string.Empty;
			element.FindPropertyRelative("m_productName").stringValue = string.Empty;
			element.FindPropertyRelative("m_iconPath").stringValue = string.Empty;
			element.FindPropertyRelative("m_signingProfileId").stringValue = string.Empty;
			element.FindPropertyRelative("m_sdkPackages").arraySize = 0;
			element.FindPropertyRelative("m_sdkPackageHashes").arraySize = 0;
			element.FindPropertyRelative("m_validPlatforms").arraySize = 0;
			element.FindPropertyRelative("m_defines").arraySize = 0;
		}

		/// <summary>
		/// 删除指定下标的渠道；default 渠道拒绝删除。
		/// </summary>
		/// <param name="index">渠道下标。</param>
		private void DeleteChannel(int index)
		{
			var channels = m_serializedBaseConfig.FindProperty("m_channels");
			if (index < 0 || index >= channels.arraySize) return;
			var id = channels.GetArrayElementAtIndex(index).FindPropertyRelative("m_channelId").intValue;
			if (id == 0)
			{
				EditorUtility.DisplayDialog("无法删除", "default 渠道（编号 0）是身份基线，不能删除。", "确定");
				return;
			}

			// 渠道可能被历史构建请求 JSON 引用，删除前一律确认。
			if (!EditorUtility.DisplayDialog("删除渠道", $"渠道 {id} 可能被历史请求引用，确定删除？", "删除", "取消"))
				return;

			// 引用类型元素第一次删除只会置空，需再删一次才真正移除。
			var sizeBefore = channels.arraySize;
			channels.DeleteArrayElementAtIndex(index);
			if (channels.arraySize == sizeBefore) channels.DeleteArrayElementAtIndex(index);
		}

		/// <summary>
		/// 新增一个签名档案并填入空默认值。
		/// </summary>
		private void AddSigningProfile()
		{
			var profiles = m_serializedBaseConfig.FindProperty("m_signingProfiles");
			profiles.InsertArrayElementAtIndex(profiles.arraySize);
			var element = profiles.GetArrayElementAtIndex(profiles.arraySize - 1);
			element.isExpanded = true;
			element.FindPropertyRelative("m_profileId").stringValue = NextProfileId(profiles);
			element.FindPropertyRelative("m_keystorePath").stringValue = string.Empty;
			element.FindPropertyRelative("m_keyalias").stringValue = string.Empty;
			element.FindPropertyRelative("m_keystorePassEnv").stringValue = "FU_KEYSTORE_PASS";
			element.FindPropertyRelative("m_keyaliasPassEnv").stringValue = "FU_KEYALIAS_PASS";
		}

		/// <summary>
		/// 删除指定下标的签名档案；被渠道引用时拒绝删除。
		/// </summary>
		/// <param name="index">档案下标。</param>
		private void DeleteSigningProfile(int index)
		{
			var profiles = m_serializedBaseConfig.FindProperty("m_signingProfiles");
			if (index < 0 || index >= profiles.arraySize) return;
			var profileId = profiles.GetArrayElementAtIndex(index).FindPropertyRelative("m_profileId").stringValue;
			if (IsProfileReferenced(profileId))
			{
				EditorUtility.DisplayDialog("无法删除", $"签名档案 {profileId} 仍被渠道引用，请先改掉引用。", "确定");
				return;
			}

			var sizeBefore = profiles.arraySize;
			profiles.DeleteArrayElementAtIndex(index);
			if (profiles.arraySize == sizeBefore) profiles.DeleteArrayElementAtIndex(index);
		}

		/// <summary>
		/// 判断签名档案是否被任一渠道引用。
		/// </summary>
		/// <param name="profileId">档案编号。</param>
		/// <returns>是否被引用。</returns>
		private bool IsProfileReferenced(string profileId)
		{
			var channels = m_serializedBaseConfig.FindProperty("m_channels");
			for (var i = 0; i < channels.arraySize; i++)
			{
				var referenced = channels.GetArrayElementAtIndex(i).FindPropertyRelative("m_signingProfileId").stringValue;
				if (referenced == profileId) return true;
			}

			return false;
		}

		/// <summary>
		/// 计算下一个渠道编号。
		/// </summary>
		/// <param name="channels">渠道数组属性。</param>
		/// <returns>未被使用的最大编号 + 1。</returns>
		private static int NextChannelId(SerializedProperty channels)
		{
			var next = 0;
			for (var i = 0; i < channels.arraySize; i++)
			{
				var id = channels.GetArrayElementAtIndex(i).FindPropertyRelative("m_channelId").intValue;
				if (id >= next) next = id + 1;
			}

			return next;
		}

		/// <summary>
		/// 生成不重复的签名档案编号。
		/// </summary>
		/// <param name="profiles">签名档案数组属性。</param>
		/// <returns>档案编号。</returns>
		private static string NextProfileId(SerializedProperty profiles)
		{
			var suffix = profiles.arraySize;
			while (true)
			{
				var candidate = $"profile{suffix}";
				var exists    = false;
				for (var i = 0; i < profiles.arraySize; i++)
				{
					if (profiles.GetArrayElementAtIndex(i).FindPropertyRelative("m_profileId").stringValue != candidate) continue;
					exists = true;
					break;
				}

				if (!exists) return candidate;
				suffix++;
			}
		}
	}
}

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建模式设置窗口：可视化编辑 <see cref="BuildProfile"/> 资产（内置 Debug / Release 与自定义模式）。
	/// 修改先留在内存并标记未保存，点「保存」才写盘；关闭时提示 Yes/No。
	/// </summary>
	public sealed class BuildSettingsWindow : EditorWindow
	{
		/// <summary>
		/// 磁盘上的真实构建配置资产；只在保存时写入。
		/// </summary>
		private BuildProfile m_asset;

		/// <summary>
		/// 当前编辑的内存副本；所有编辑只改它。
		/// </summary>
		private BuildProfile m_profile;

		/// <summary>
		/// 构建配置资产的序列化包装。
		/// </summary>
		private SerializedObject m_serializedProfile;

		/// <summary>
		/// 窗口内容滚动位置。
		/// </summary>
		private Vector2 m_scroll;

		/// <summary>
		/// 待删除的自定义模式下标；-1 表示无。
		/// </summary>
		private int m_deleteModeIndex = -1;

		/// <summary>
		/// 是否请求新增自定义模式。
		/// </summary>
		private bool m_addMode;

		/// <summary>
		/// 是否有未写盘的修改。
		/// </summary>
		private bool m_dirty;

		/// <summary>
		/// 最近一次加载或保存时的资产快照；关闭时选 No 用它回滚。
		/// </summary>
		private string m_snapshot;

		/// <summary>
		/// 打开构建模式设置窗口。
		/// </summary>
		public static void Open()
		{
			var window = GetWindow<BuildSettingsWindow>(false, "构建模式设置（BuildProfile.asset）", true);
			window.minSize = new Vector2(420f, 480f);
			window.Show();
		}

		/// <summary>
		/// 窗口启用时加载配置资产。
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
			if (m_serializedProfile == null) return;
			m_serializedProfile.Update();
			RefreshDirtyState();
			Repaint();
		}

		/// <summary>
		/// 窗口重新获得焦点且资产丢失（如被撤销）时重新加载。
		/// </summary>
		private void OnFocus()
		{
			if (m_profile == null) Reload();
		}

		/// <summary>
		/// 加载配置资产并重建序列化包装。
		/// </summary>
		private void Reload()
		{
			m_asset = BuildProfile.EnsureProfile();
			m_profile = Instantiate(m_asset);
			m_profile.name = m_asset.name;
			m_profile.hideFlags = HideFlags.HideAndDontSave;
			m_serializedProfile = new SerializedObject(m_profile);
			m_snapshot          = EditorJsonUtility.ToJson(m_profile);
			m_dirty             = false;
		}

		/// <summary>
		/// 绘制窗口内容。
		/// </summary>
		private void OnGUI()
		{
			if (m_profile == null) Reload();

			m_serializedProfile.Update();

			DrawSaveBar();

			EditorGUI.BeginChangeCheck();

			m_scroll = EditorGUILayout.BeginScrollView(m_scroll);

			DrawModeSettings("Debug 模式设置", m_serializedProfile.FindProperty("m_debug"));

			EditorGUILayout.Space(10f);
			DrawModeSettings("Release 模式设置", m_serializedProfile.FindProperty("m_release"));

			EditorGUILayout.Space(10f);
			DrawExtraModes();

			EditorGUILayout.EndScrollView();

			EditorGUILayout.Space(6f);
			if (GUILayout.Button("添加模式")) m_addMode = true;

			var changed = EditorGUI.EndChangeCheck();

			// 增删只在布局结束后执行，避免 GUILayout 组序列错位。
			if (m_addMode) { AddExtraMode(); m_addMode = false; changed = true; }
			if (m_deleteModeIndex >= 0) { DeleteExtraMode(m_deleteModeIndex); m_deleteModeIndex = -1; changed = true; }

			if (!changed) return;

			NormalizeExtraModes();
			Undo.RecordObject(m_profile, "修改构建模式设置");
			m_serializedProfile.ApplyModifiedProperties();
			RefreshDirtyState();
		}

		/// <summary>
		/// 按当前内容与快照是否一致刷新未保存状态；一致时清除 dirty。
		/// </summary>
		private void RefreshDirtyState()
		{
			m_dirty = EditorJsonUtility.ToJson(m_profile) != m_snapshot;
		}

		/// <summary>
		/// 绘制顶部保存栏：按钮靠右，无未保存修改时禁用。
		/// </summary>
		private void DrawSaveBar()
		{
			EditorGUILayout.BeginHorizontal();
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

		/// <summary>
		/// 把当前修改写入磁盘并刷新快照。
		/// </summary>
		private void SaveChanges()
		{
			if (m_asset == null || !AssetDatabase.Contains(m_asset))
			{
				EditorUtility.DisplayDialog("保存失败", "构建配置资产尚未导入完成，请稍后重试。", "确定");
				return;
			}

			m_serializedProfile.ApplyModifiedProperties();
			EditorUtility.CopySerialized(m_profile, m_asset);
			EditorUtility.SetDirty(m_asset);
			AssetDatabase.SaveAssets();
			m_snapshot = EditorJsonUtility.ToJson(m_profile);
			m_dirty    = false;
		}

		/// <summary>
		/// 放弃未保存的修改，把资产恢复到最近一次加载或保存时的状态。
		/// </summary>
		private void DiscardChanges()
		{
			if (!string.IsNullOrEmpty(m_snapshot)) EditorJsonUtility.FromJsonOverwrite(m_snapshot, m_profile);
			m_serializedProfile.Update();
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

			if (m_profile != null) DestroyImmediate(m_profile);
		}

		/// <summary>
		/// 绘制自定义模式列表。
		/// </summary>
		private void DrawExtraModes()
		{
			var modes = m_serializedProfile.FindProperty("m_extraModes");
			if (modes == null) return;

			BuildEditorGui.DrawSectionHeader("自定义模式");
			if (modes.arraySize == 0)
				EditorGUILayout.HelpBox("还没有自定义模式；点下方「添加模式」新增。", MessageType.None);

			for (var i = 0; i < modes.arraySize; i++)
			{
				var element = modes.GetArrayElementAtIndex(i);
				var idProp  = element.FindPropertyRelative("m_modeId");
				var nameProp = element.FindPropertyRelative("m_displayName");
				var title   = string.IsNullOrEmpty(nameProp.stringValue) ? idProp.stringValue : nameProp.stringValue;

				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField(string.IsNullOrEmpty(title) ? $"自定义模式 {i + 1}" : title, EditorStyles.boldLabel);
				if (GUILayout.Button("删除", GUILayout.Width(60f))) m_deleteModeIndex = i;
				EditorGUILayout.EndHorizontal();

				EditorGUILayout.PropertyField(idProp, new GUIContent("模式 ID（variant）"));
				EditorGUILayout.PropertyField(nameProp, new GUIContent("显示名"));
				DrawModeSettingsFields(element.FindPropertyRelative("m_settings"));
				EditorGUILayout.EndVertical();
			}
		}

		/// <summary>
		/// 新增一个自定义模式并填入默认设置。
		/// </summary>
		private void AddExtraMode()
		{
			var modes = m_serializedProfile.FindProperty("m_extraModes");
			modes.InsertArrayElementAtIndex(modes.arraySize);
			var element = modes.GetArrayElementAtIndex(modes.arraySize - 1);
			element.FindPropertyRelative("m_modeId").stringValue = NextModeId(modes);
			element.FindPropertyRelative("m_displayName").stringValue = $"新模式 {modes.arraySize}";

			var settings = element.FindPropertyRelative("m_settings");
			settings.FindPropertyRelative("m_development").boolValue = true;
			settings.FindPropertyRelative("m_allowDebugging").boolValue = true;
			settings.FindPropertyRelative("m_il2CppCompiler").enumValueIndex = (int)Il2CppCompilerConfiguration.Debug;
			settings.FindPropertyRelative("m_managedStripping").enumValueIndex = (int)ManagedStrippingLevel.Medium;
			settings.FindPropertyRelative("m_extraDefineSymbols").arraySize = 0;
		}

		/// <summary>
		/// 删除指定下标的自定义模式（内置 Dev / Release 不在列表中，不受影响）。
		/// </summary>
		/// <param name="index">自定义模式下标。</param>
		private void DeleteExtraMode(int index)
		{
			var modes = m_serializedProfile.FindProperty("m_extraModes");
			if (index < 0 || index >= modes.arraySize) return;

			var id = modes.GetArrayElementAtIndex(index).FindPropertyRelative("m_modeId").stringValue;
			if (!EditorUtility.DisplayDialog("删除模式", $"模式 {id} 可能被历史构建请求引用，确定删除？", "删除", "取消"))
				return;

			// 引用类型元素第一次删除只会置空，需再删一次才真正移除。
			var sizeBefore = modes.arraySize;
			modes.DeleteArrayElementAtIndex(index);
			if (modes.arraySize == sizeBefore) modes.DeleteArrayElementAtIndex(index);
		}

		/// <summary>
		/// 规范自定义模式的 ID 与显示名：ID 非空且唯一，显示名非空。
		/// </summary>
		private void NormalizeExtraModes()
		{
			var modes = m_serializedProfile.FindProperty("m_extraModes");
			if (modes == null) return;

			var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
			{
				BuildProfile.MODE_DEV,
				BuildProfile.MODE_RELEASE,
			};

			for (var i = 0; i < modes.arraySize; i++)
			{
				var element = modes.GetArrayElementAtIndex(i);
				var idProp  = element.FindPropertyRelative("m_modeId");
				var nameProp = element.FindPropertyRelative("m_displayName");

				var id = idProp.stringValue.Trim();
				if (string.IsNullOrEmpty(id) || !used.Add(id))
				{
					id = NextModeId(modes);
					used.Add(id);
					idProp.stringValue = id;
				}
				else
				{
					idProp.stringValue = id;
				}

				if (string.IsNullOrWhiteSpace(nameProp.stringValue)) nameProp.stringValue = id;
			}
		}

		/// <summary>
		/// 生成不与内置模式及现有自定义模式冲突的模式 ID。
		/// </summary>
		/// <param name="modes">自定义模式数组属性。</param>
		/// <returns>新的模式 ID。</returns>
		private static string NextModeId(SerializedProperty modes)
		{
			var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
			{
				BuildProfile.MODE_DEV,
				BuildProfile.MODE_RELEASE,
			};

			for (var i = 0; i < modes.arraySize; i++)
			{
				var id = modes.GetArrayElementAtIndex(i).FindPropertyRelative("m_modeId").stringValue;
				if (!string.IsNullOrEmpty(id)) used.Add(id);
			}

			var suffix = 1;
			while (used.Contains($"mode{suffix}")) suffix++;
			return $"mode{suffix}";
		}

		/// <summary>
		/// 绘制一套模式设置分组（Development / 调试 / IL2CPP / 裁剪 / 额外宏）。
		/// </summary>
		/// <param name="title">分组标题</param>
		/// <param name="modeProperty">模式设置的序列化属性</param>
		private static void DrawModeSettings(string title, SerializedProperty modeProperty)
		{
			if (modeProperty == null) return;

			BuildEditorGui.DrawSectionHeader(title);
			DrawModeSettingsFields(modeProperty);
		}

		/// <summary>
		/// 绘制一套模式设置的字段（不画标题）。
		/// </summary>
		/// <param name="modeProperty">模式设置的序列化属性。</param>
		private static void DrawModeSettingsFields(SerializedProperty modeProperty)
		{
			if (modeProperty == null) return;

			EditorGUI.indentLevel++;
			EditorGUILayout.PropertyField(modeProperty.FindPropertyRelative("m_development"), new GUIContent("Development 构建"));
			EditorGUILayout.PropertyField(modeProperty.FindPropertyRelative("m_allowDebugging"), new GUIContent("允许脚本调试"));
			EditorGUILayout.PropertyField(modeProperty.FindPropertyRelative("m_il2CppCompiler"), new GUIContent("IL2CPP 编译配置"));
			EditorGUILayout.PropertyField(modeProperty.FindPropertyRelative("m_managedStripping"), new GUIContent("托管代码裁剪级别"));
			EditorGUILayout.PropertyField(modeProperty.FindPropertyRelative("m_extraDefineSymbols"), new GUIContent("额外脚本宏"), true);
			EditorGUI.indentLevel--;
		}
	}
}

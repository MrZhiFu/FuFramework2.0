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
	public sealed partial class BuildBaseConfigWindow : EditorWindow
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
			ResetCommandState();
			Undo.undoRedoPerformed -= HandleUndoRedo;
		}

		/// <summary>
		/// 撤销/重做后重新同步序列化对象并刷新未保存状态。
		/// </summary>
		private void HandleUndoRedo()
		{
			ResetCommandVisibility();
			if (m_serializedBaseConfig == null) return;
			m_serializedBaseConfig.Update();
			if (m_uploadDrafts.Count > m_baseConfig.Environments.Count) m_uploadDrafts.Clear();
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
			ResetCommandState();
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
			foreach (var env in m_baseConfig.Environments)
			{
				if (string.IsNullOrWhiteSpace(env.GatewayRoot)) continue;
				if (EnvironmentConfig.TryNormalizeGatewayRoot(env.GatewayRoot, env.EnvironmentId, true, out _)) continue;
				EditorUtility.DisplayDialog("保存失败", $"请检查环境 {env.EnvironmentId} 的网关根地址，不能包含路径、参数或凭证。", "确定");
				return;
			}

			EditorUtility.CopySerialized(m_baseConfig, m_asset);
			EditorUtility.SetDirty(m_asset);
			AssetDatabase.SaveAssets();
			ResetCommandState();
			m_snapshot = EditorJsonUtility.ToJson(m_baseConfig);
			m_dirty    = false;
		}

		// 同上，EditorWindow 自带 public virtual 的 DiscardChanges()，这里有意用 new 遮蔽。
		/// <summary>
		/// 放弃未保存的修改，把资产恢复到最近一次加载或保存时的状态。
		/// </summary>
		private new void DiscardChanges()
		{
			ResetCommandState();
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

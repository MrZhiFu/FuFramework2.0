using AOT.Framework.ModuleSetting.Runtime;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 渠道与签名窗口：编辑 BuildCatalog 中的平台、环境、渠道与签名档案列表。
	/// 修改先留在内存并标记未保存，点「保存」才写盘；关闭时提示 Yes/No。
	/// default 渠道（编号 0）是身份基线，不允许删除；被渠道引用的签名档案不允许删除。
	/// </summary>
	public sealed class BuildCatalogWindow : EditorWindow
	{
		/// <summary>
		/// 磁盘上的真实构建数据资产；只在保存时写入。
		/// </summary>
		private BuildCatalog m_asset;

		/// <summary>
		/// 当前编辑的内存副本；所有编辑只改它。
		/// </summary>
		private BuildCatalog m_catalog;

		/// <summary>
		/// 构建数据的序列化包装。
		/// </summary>
		private SerializedObject m_serializedCatalog;

		/// <summary>
		/// 窗口滚动位置。
		/// </summary>
		private Vector2 m_scroll;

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
		/// 最近一次加载或保存时的资产快照；关闭时选 No 用它回滚。
		/// </summary>
		private string m_snapshot;

		/// <summary>
		/// 打开渠道与签名窗口。
		/// </summary>
		public static void Open()
		{
			var window = GetWindow<BuildCatalogWindow>(false, "渠道与签名（BuildCatalog.asset）", true);
			window.minSize = new Vector2(560f, 520f);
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
			if (m_serializedCatalog == null) return;
			m_serializedCatalog.Update();
			RefreshDirtyState();
			Repaint();
		}

		/// <summary>
		/// 窗口重新获得焦点且资产丢失时重新加载。
		/// </summary>
		private void OnFocus()
		{
			if (m_catalog == null) Reload();
		}

		/// <summary>
		/// 加载构建数据并重建序列化包装。
		/// </summary>
		private void Reload()
		{
			m_asset = BuildCatalog.EnsureCatalog();
			m_catalog = Instantiate(m_asset);
			m_catalog.name = m_asset.name;
			m_catalog.hideFlags = HideFlags.DontSave;
			m_serializedCatalog = new SerializedObject(m_catalog);
			m_snapshot          = EditorJsonUtility.ToJson(m_catalog);
			m_dirty             = false;
		}

		/// <summary>
		/// 绘制窗口内容。
		/// </summary>
		private void OnGUI()
		{
			if (m_catalog == null) Reload();

			m_serializedCatalog.Update();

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

			Undo.RecordObject(m_catalog, "编辑渠道与签名");
			m_serializedCatalog.ApplyModifiedProperties();
			RefreshDirtyState();
		}

		/// <summary>
		/// 按当前内容与快照是否一致刷新未保存状态；一致时清除 dirty。
		/// </summary>
		private void RefreshDirtyState()
		{
			m_dirty = EditorJsonUtility.ToJson(m_catalog) != m_snapshot;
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
				EditorUtility.DisplayDialog("保存失败", "构建数据资产尚未导入完成，请稍后重试。", "确定");
				return;
			}

			m_serializedCatalog.ApplyModifiedProperties();
			EditorUtility.CopySerialized(m_catalog, m_asset);
			EditorUtility.SetDirty(m_asset);
			AssetDatabase.SaveAssets();
			m_snapshot = EditorJsonUtility.ToJson(m_catalog);
			m_dirty    = false;
		}

		/// <summary>
		/// 放弃未保存的修改，把资产恢复到最近一次加载或保存时的状态。
		/// </summary>
		private void DiscardChanges()
		{
			if (!string.IsNullOrEmpty(m_snapshot)) EditorJsonUtility.FromJsonOverwrite(m_snapshot, m_catalog);
			m_serializedCatalog.Update();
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

			if (m_catalog != null) DestroyImmediate(m_catalog);
		}

		/// <summary>
		/// 绘制平台列表。
		/// </summary>
		private void DrawPlatforms()
		{
			var platforms = m_serializedCatalog.FindProperty("m_platforms");
			EditorGUILayout.LabelField("平台", EditorStyles.boldLabel);

			for (var i = 0; i < platforms.arraySize; i++)
			{
				var element = platforms.GetArrayElementAtIndex(i);
				var id      = element.FindPropertyRelative("m_platformId").stringValue;

				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField($"平台 {i} - {id}", EditorStyles.boldLabel);
				if (GUILayout.Button("删除", GUILayout.Width(60f))) m_deletePlatformIndex = i;
				EditorGUILayout.EndHorizontal();

				element.isExpanded = true;
				EditorGUILayout.PropertyField(element, GUIContent.none, true);
				EditorGUILayout.EndVertical();
			}

			if (GUILayout.Button("添加平台")) m_addPlatform = true;
		}

		/// <summary>
		/// 绘制环境列表。
		/// </summary>
		private void DrawEnvironments()
		{
			var environments = m_serializedCatalog.FindProperty("m_environments");
			EditorGUILayout.LabelField("环境", EditorStyles.boldLabel);

			for (var i = 0; i < environments.arraySize; i++)
			{
				var element = environments.GetArrayElementAtIndex(i);
				var id      = element.FindPropertyRelative("m_environmentId").stringValue;

				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField($"环境 {i} - {id}", EditorStyles.boldLabel);
				if (GUILayout.Button("删除", GUILayout.Width(60f))) m_deleteEnvironmentIndex = i;
				EditorGUILayout.EndHorizontal();

				element.isExpanded = true;
				EditorGUILayout.PropertyField(element, GUIContent.none, true);
				EditorGUILayout.EndVertical();
			}

			if (GUILayout.Button("添加环境")) m_addEnvironment = true;
		}

		/// <summary>
		/// 新增一个平台并填入默认值。
		/// </summary>
		private void AddPlatform()
		{
			var platforms = m_serializedCatalog.FindProperty("m_platforms");
			platforms.InsertArrayElementAtIndex(platforms.arraySize);
			var element = platforms.GetArrayElementAtIndex(platforms.arraySize - 1);
			element.FindPropertyRelative("m_platformId").stringValue = NextPlatformId(platforms);
			element.FindPropertyRelative("m_buildTarget").intValue  = (int)BuildTarget.Android;
			element.FindPropertyRelative("m_outputKind").intValue   = (int)EBuildOutputKind.Apk;
			element.FindPropertyRelative("m_adapter").stringValue   = string.Empty;
		}

		/// <summary>
		/// 删除指定下标的平台。
		/// </summary>
		/// <param name="index">平台下标。</param>
		private void DeletePlatform(int index)
		{
			var platforms = m_serializedCatalog.FindProperty("m_platforms");
			if (index < 0 || index >= platforms.arraySize) return;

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
			var environments = m_serializedCatalog.FindProperty("m_environments");
			environments.InsertArrayElementAtIndex(environments.arraySize);
			var element = environments.GetArrayElementAtIndex(environments.arraySize - 1);
			element.FindPropertyRelative("m_environmentId").stringValue   = NextEnvironmentId(environments);
			element.FindPropertyRelative("m_displayName").stringValue     = "新环境";
			element.FindPropertyRelative("m_cdnRoot").stringValue         = string.Empty;
			element.FindPropertyRelative("m_selectionPolicy").intValue    = (int)EBuildSelectionPolicy.Fixed;
		}

		/// <summary>
		/// 删除指定下标的环境。
		/// </summary>
		/// <param name="index">环境下标。</param>
		private void DeleteEnvironment(int index)
		{
			var environments = m_serializedCatalog.FindProperty("m_environments");
			if (index < 0 || index >= environments.arraySize) return;

			var sizeBefore = environments.arraySize;
			environments.DeleteArrayElementAtIndex(index);
			if (environments.arraySize == sizeBefore) environments.DeleteArrayElementAtIndex(index);
		}

		/// <summary>
		/// 生成不重复的平台编号。
		/// </summary>
		/// <param name="platforms">平台数组属性。</param>
		/// <returns>平台编号。</returns>
		private static string NextPlatformId(SerializedProperty platforms)
		{
			var suffix = platforms.arraySize;
			while (true)
			{
				var candidate = $"platform{suffix}";
				var exists    = false;
				for (var i = 0; i < platforms.arraySize; i++)
				{
					if (platforms.GetArrayElementAtIndex(i).FindPropertyRelative("m_platformId").stringValue != candidate) continue;
					exists = true;
					break;
				}

				if (!exists) return candidate;
				suffix++;
			}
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
			var channels = m_serializedCatalog.FindProperty("m_channels");
			EditorGUILayout.LabelField("渠道", EditorStyles.boldLabel);
			EditorGUILayout.HelpBox("default 渠道（编号 0）是编辑器启动与构建结束的身份基线，不能删除。", MessageType.Info);
			EditorGUILayout.HelpBox(
				"渠道 SDK：路径相对仓库根（绝对路径也支持）；zip 根内容会逐个解压到 Assets/Plugins/Android/ChannelSDK/，同名后者覆盖；构建结束 / 编辑器退出 / 启动时自动回滚。真实 SDK 不入库，只有测试 SDK 与 README 入库。",
				MessageType.Info);

			for (var i = 0; i < channels.arraySize; i++)
			{
				var element = channels.GetArrayElementAtIndex(i);
				var id      = element.FindPropertyRelative("m_channelId");

				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField($"渠道 {id.intValue}", EditorStyles.boldLabel);
				if (GUILayout.Button("删除", GUILayout.Width(60f))) m_deleteChannelIndex = i;
				EditorGUILayout.EndHorizontal();

				element.isExpanded = true;
				EditorGUILayout.PropertyField(element, GUIContent.none, true);

				// 图标从工程内选：上面的路径字段仍可直接编辑，这里提供对象选择器回写路径。
				var iconProp    = element.FindPropertyRelative("m_iconPath");
				var currentIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconProp.stringValue);
				var pickedIcon  = (Texture2D)EditorGUILayout.ObjectField("图标选择", currentIcon, typeof(Texture2D), false);
				if (pickedIcon != currentIcon)
					iconProp.stringValue = pickedIcon == null ? string.Empty : AssetDatabase.GetAssetPath(pickedIcon);

				EditorGUILayout.EndVertical();
			}

			if (GUILayout.Button("添加渠道")) m_addChannel = true;
		}

		/// <summary>
		/// 绘制签名档案列表。
		/// </summary>
		private void DrawSigningProfiles()
		{
			var profiles = m_serializedCatalog.FindProperty("m_signingProfiles");
			EditorGUILayout.LabelField("签名档案", EditorStyles.boldLabel);
			EditorGUILayout.HelpBox("密码只存环境变量名（如 FU_KEYSTORE_PASS / FU_KEYALIAS_PASS），不写进资产。", MessageType.Info);

			for (var i = 0; i < profiles.arraySize; i++)
			{
				var element = profiles.GetArrayElementAtIndex(i);
				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField($"档案 {i}", EditorStyles.boldLabel);
				if (GUILayout.Button("删除", GUILayout.Width(60f))) m_deleteProfileIndex = i;
				EditorGUILayout.EndHorizontal();

				element.isExpanded = true;
				EditorGUILayout.PropertyField(element, GUIContent.none, true);
				EditorGUILayout.EndVertical();
			}

			if (GUILayout.Button("添加签名档案")) m_addProfile = true;
		}

		/// <summary>
		/// 新增一个渠道并填入空默认值。
		/// </summary>
		private void AddChannel()
		{
			var channels = m_serializedCatalog.FindProperty("m_channels");
			channels.InsertArrayElementAtIndex(channels.arraySize);
			var element = channels.GetArrayElementAtIndex(channels.arraySize - 1);
			element.FindPropertyRelative("m_channelId").intValue = NextChannelId(channels);
			element.FindPropertyRelative("m_channelName").stringValue = "newChannel";
			element.FindPropertyRelative("m_applicationId").stringValue = string.Empty;
			element.FindPropertyRelative("m_productName").stringValue = string.Empty;
			element.FindPropertyRelative("m_iconPath").stringValue = string.Empty;
			element.FindPropertyRelative("m_signingProfileId").stringValue = string.Empty;
			element.FindPropertyRelative("m_cdnSubdir").stringValue = string.Empty;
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
			var channels = m_serializedCatalog.FindProperty("m_channels");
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
			var profiles = m_serializedCatalog.FindProperty("m_signingProfiles");
			profiles.InsertArrayElementAtIndex(profiles.arraySize);
			var element = profiles.GetArrayElementAtIndex(profiles.arraySize - 1);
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
			var profiles = m_serializedCatalog.FindProperty("m_signingProfiles");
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
			var channels = m_serializedCatalog.FindProperty("m_channels");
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

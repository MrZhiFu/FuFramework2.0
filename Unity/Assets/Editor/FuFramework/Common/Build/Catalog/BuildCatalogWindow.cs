using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 渠道与签名窗口：编辑 BuildCatalog 中的渠道列表与签名档案列表。
	/// default 渠道（编号 0）是身份基线，不允许删除；被渠道引用的签名档案不允许删除。
	/// </summary>
	public sealed class BuildCatalogWindow : EditorWindow
	{
		/// <summary>
		/// 构建数据资产。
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
		/// 待删除的渠道下标；-1 表示无。
		/// </summary>
		private int m_deleteChannelIndex = -1;

		/// <summary>
		/// 待删除的签名档案下标；-1 表示无。
		/// </summary>
		private int m_deleteProfileIndex = -1;

		/// <summary>
		/// 是否请求新增渠道。
		/// </summary>
		private bool m_addChannel;

		/// <summary>
		/// 是否请求新增签名档案。
		/// </summary>
		private bool m_addProfile;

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
			Reload();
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
			m_catalog           = BuildCatalog.EnsureCatalog();
			m_serializedCatalog = new SerializedObject(m_catalog);
		}

		/// <summary>
		/// 绘制窗口内容。
		/// </summary>
		private void OnGUI()
		{
			if (m_catalog == null) Reload();

			m_serializedCatalog.Update();
			EditorGUI.BeginChangeCheck();

			m_scroll = EditorGUILayout.BeginScrollView(m_scroll);
			DrawChannels();
			EditorGUILayout.Space(10f);
			DrawSigningProfiles();
			EditorGUILayout.EndScrollView();

			var changed = EditorGUI.EndChangeCheck();

			// 增删只在布局结束后执行，避免 GUILayout 组序列错位。
			if (m_addChannel) { AddChannel(); m_addChannel = false; changed = true; }
			if (m_addProfile) { AddSigningProfile(); m_addProfile = false; changed = true; }
			if (m_deleteChannelIndex >= 0) { DeleteChannel(m_deleteChannelIndex); m_deleteChannelIndex = -1; changed = true; }
			if (m_deleteProfileIndex >= 0) { DeleteSigningProfile(m_deleteProfileIndex); m_deleteProfileIndex = -1; changed = true; }

			if (!changed) return;

			Undo.RecordObject(m_catalog, "编辑渠道与签名");
			m_serializedCatalog.ApplyModifiedProperties();
			EditorUtility.SetDirty(m_catalog);
			AssetDatabase.SaveAssets();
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

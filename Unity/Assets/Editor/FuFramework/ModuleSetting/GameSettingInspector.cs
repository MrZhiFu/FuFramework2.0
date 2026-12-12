using System;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.ModuleSetting.Editor
{
	/// <summary>
	/// 模块配置Inspector。
	/// </summary>
	[CustomEditor(typeof(Runtime.GameSetting))]
	internal sealed class GameSettingInspector : UnityEditor.Editor
	{
		/// <summary>
		/// 服务器分类编号（与 TbServer.Category、构建环境 ID 对齐）。
		/// </summary>
		private static readonly string[] sr_categoryIds = { "local", "test", "pre", "production" };

		/// <summary>
		/// 服务器分类显示名。
		/// </summary>
		private static readonly string[] sr_categoryLabels = { "本地服", "测试服", "预发布服", "正式服" };

		private SerializedProperty m_frameRate;       // 帧率
		private SerializedProperty m_gameSpeed;       // 游戏速度
		private SerializedProperty m_runInBackground; // 是否后台运行
		private SerializedProperty m_neverSleep;      // 是否禁止休眠
		private SerializedProperty m_openGuide;       // 是否开启引导


		private SerializedProperty m_playModeOverride;            // 资源运行模式覆盖（None 表示按平台自动选择）
		private SerializedProperty m_defaultPackageName;          // 默认资源包名称
		private SerializedProperty m_downloadingMaxNum;           // 下载最大并发数量
		private SerializedProperty m_failedTryAgainNum;           // 下载失败重试次数
		private SerializedProperty m_asyncSystemMaxSlicePerFrame; // 异步系统每帧最大时间切片（毫秒）
		private SerializedProperty m_enableAutoSave;              // 是否自动保存
		private SerializedProperty m_autoSaveInterval;            // 自动保存间隔（秒）
		private SerializedProperty m_enableEncrypt;               // 是否加密
		private SerializedProperty m_encryptKey;                  // 加密密钥

		private void OnEnable()
		{
			m_frameRate                   = serializedObject.FindProperty("m_frameRate");
			m_gameSpeed                   = serializedObject.FindProperty("m_gameSpeed");
			m_runInBackground             = serializedObject.FindProperty("m_runInBackground");
			m_neverSleep                  = serializedObject.FindProperty("m_neverSleep");
			m_openGuide                   = serializedObject.FindProperty("m_openGuide");
			m_playModeOverride            = serializedObject.FindProperty("m_playModeOverride");
			m_defaultPackageName          = serializedObject.FindProperty("m_defaultPackageName");
			m_downloadingMaxNum           = serializedObject.FindProperty("m_downloadingMaxNum");
			m_failedTryAgainNum           = serializedObject.FindProperty("m_failedTryAgainNum");
			m_asyncSystemMaxSlicePerFrame = serializedObject.FindProperty("m_asyncSystemMaxSlicePerFrame");
			m_enableAutoSave              = serializedObject.FindProperty("m_enableAutoSave");
			m_autoSaveInterval            = serializedObject.FindProperty("m_autoSaveInterval");
			m_enableEncrypt               = serializedObject.FindProperty("m_enableEncrypt");
			m_encryptKey                  = serializedObject.FindProperty("m_encryptKey");
		}

		public override void OnInspectorGUI()
		{
			serializedObject.Update();

			if (target is not Runtime.GameSetting gameSetting) return;

			// 游戏基本设置
			EditorGUILayout.LabelField("游戏基本设置", EditorStyles.boldLabel);

			// 帧率
			ApplyEdit(m_frameRate, EditorGUILayout.IntSlider("帧率设置：", m_frameRate.intValue, 1, 120), gameSetting, (s, v) => s.FrameRate = v);

			// 游戏速度
			ApplyEdit(m_gameSpeed, EditorGUILayout.Slider("游戏速度设置：", m_gameSpeed.floatValue, 0f, 8f), gameSetting, (s, v) => s.GameSpeed = v);

			// 设置是否后台运行
			ApplyEdit(m_runInBackground, EditorGUILayout.Toggle("是否可在后台运行", m_runInBackground.boolValue), gameSetting, (s, v) => s.RunInBackground = v);

			// 设置是否禁止休眠
			ApplyEdit(m_neverSleep, EditorGUILayout.Toggle("是否禁止休眠", m_neverSleep.boolValue), gameSetting, (s, v) => s.NeverSleep = v);

			// 设置是否开启引导
			ApplyEdit(m_openGuide, EditorGUILayout.Toggle("是否开启引导", m_openGuide.boolValue), gameSetting, (s, v) => s.OpenGuide = v);

			// 资源系统配置
			EditorGUILayout.Space(20);
			EditorGUILayout.LabelField("资源系统配置", EditorStyles.boldLabel);
			EditorGUILayout.PropertyField(m_playModeOverride,            new GUIContent("资源运行模式覆盖", "None（默认）表示自动选择：编辑器 EditorSimulate、WebGL WebPlayMode、PkgAndRes / EmptyPkg HostPlay、PkgOnly OfflinePlay。"));
			EditorGUILayout.PropertyField(m_defaultPackageName,          new GUIContent("默认资源包名称"));
			EditorGUILayout.PropertyField(m_downloadingMaxNum,           new GUIContent("下载最大并发数量"));
			EditorGUILayout.PropertyField(m_failedTryAgainNum,           new GUIContent("下载失败重试次数"));
			EditorGUILayout.PropertyField(m_asyncSystemMaxSlicePerFrame, new GUIContent("异步系统每帧最大时间切片（毫秒）"));

			// 本地数据存储系统配置
			EditorGUILayout.Space(20);
			EditorGUILayout.LabelField("本地数据存储系统配置", EditorStyles.boldLabel);
			EditorGUILayout.PropertyField(m_enableAutoSave,   new GUIContent("是否自动保存"));
			EditorGUILayout.PropertyField(m_autoSaveInterval, new GUIContent("自动保存间隔（秒）"));
			EditorGUILayout.PropertyField(m_enableEncrypt,    new GUIContent("是否加密"));
			EditorGUILayout.PropertyField(m_encryptKey,       new GUIContent("加密密钥"));

			// 服务器配置：分类选择只影响编辑器 Play；真机分类由构建请求烘焙
			EditorGUILayout.Space(20);
			EditorGUILayout.LabelField("服务器配置", EditorStyles.boldLabel);

			var currentCategory = EditorPrefs.GetString(Runtime.GameSetting.EDITOR_CATEGORY_PREF_KEY, sr_categoryIds[0]);
			var currentIndex = -1;
			for (var i = 0; i < sr_categoryIds.Length; i++)
			{
				if (sr_categoryIds[i] != currentCategory) continue;
				currentIndex = i;
				break;
			}

			// 非法 EditorPrefs（如手改/旧值）回落到本地服，并回写，避免下拉显示与实际值长期不一致。
			if (currentIndex < 0)
			{
				currentIndex = 0;
				EditorPrefs.SetString(Runtime.GameSetting.EDITOR_CATEGORY_PREF_KEY, sr_categoryIds[0]);
			}

			var selectedIndex = EditorGUILayout.Popup("服务器分类", currentIndex, sr_categoryLabels);
			if (selectedIndex != currentIndex)
			{
				EditorPrefs.SetString(Runtime.GameSetting.EDITOR_CATEGORY_PREF_KEY, sr_categoryIds[selectedIndex]);
			}

			EditorGUILayout.HelpBox("服务器列表来自 Luban 的 TbServer 表，按分类过滤。编辑器选择只影响 Play；真机分类由构建请求的 environmentId 烘焙。", MessageType.Info);
			if (EditorApplication.isPlaying)
			{
				EditorGUILayout.HelpBox("Play 中切换分类需重新进入 Play 才会重建服务器列表。", MessageType.Warning);
			}

			if (gameSetting.EnvironmentConfig != null)
			{
				EditorGUILayout.HelpBox("检测到构建期生成的 EnvironmentConfig，当前分类/策略以烘焙值为准；删除 Assets/Resources/EnvironmentConfig 后恢复面板选择。", MessageType.Warning);
			}

			// 当前生效信息：有烘焙配置时以烘焙值为准；编辑器无烘焙时显示面板分类
			var activeCategoryText = gameSetting.EnvironmentConfig != null ? gameSetting.ActiveServerCategory : currentCategory;
			var policyText = gameSetting.EnvironmentConfig != null
				? gameSetting.BakedSelectionPolicy.ToString()
				: "编辑器默认（RuntimeSelectable）";
			EditorGUILayout.Space(4);
			EditorGUILayout.HelpBox($"当前分类：{activeCategoryText}\nCDN：{(string.IsNullOrEmpty(gameSetting.ResCdnRootRootURL) ? "<未配置>" : gameSetting.ResCdnRootRootURL)}\n策略：{policyText}", MessageType.None);

			serializedObject.ApplyModifiedProperties();
		}

		#region 字段修改写入

		/// <summary>
		/// 应用整型修改：Play 模式额外写运行时属性即时生效；序列化属性统一回写，
		/// 保证控件回显（Play 中的序列化写入不落盘，停止 Play 后随编辑器回滚）。
		/// </summary>
		private static void ApplyEdit(SerializedProperty prop, int uiValue, Runtime.GameSetting gameSetting, Action<Runtime.GameSetting, int> playApply)
		{
			if (uiValue == prop.intValue) return;

			if (EditorApplication.isPlaying)
			{
				playApply(gameSetting, uiValue);
			}

			prop.intValue = uiValue;
		}

		/// <summary>
		/// 应用浮点修改：Play 模式额外写运行时属性即时生效；序列化属性统一回写，
		/// 保证控件回显（Play 中的序列化写入不落盘，停止 Play 后随编辑器回滚）。
		/// </summary>
		private static void ApplyEdit(SerializedProperty prop, float uiValue, Runtime.GameSetting gameSetting, Action<Runtime.GameSetting, float> playApply)
		{
			if (Mathf.Approximately(uiValue, prop.floatValue)) return;

			if (EditorApplication.isPlaying)
			{
				playApply(gameSetting, uiValue);
			}

			prop.floatValue = uiValue;
		}

		/// <summary>
		/// 应用布尔修改：Play 模式额外写运行时属性即时生效；序列化属性统一回写，
		/// 保证控件回显（Play 中的序列化写入不落盘，停止 Play 后随编辑器回滚）。
		/// </summary>
		private static void ApplyEdit(SerializedProperty prop, bool uiValue, Runtime.GameSetting gameSetting, Action<Runtime.GameSetting, bool> playApply)
		{
			if (uiValue == prop.boolValue) return;

			if (EditorApplication.isPlaying)
			{
				playApply(gameSetting, uiValue);
			}

			prop.boolValue = uiValue;
		}

		#endregion
	}
}
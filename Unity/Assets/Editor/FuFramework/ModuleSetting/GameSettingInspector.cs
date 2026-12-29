using System;
using FuFramework.Core.Editor;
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
		/// 编辑器使用本机网关时的环境编号。
		/// </summary>
		private const string LOCAL_ENVIRONMENT = "local";

		/// <summary>
		/// Play 启动前注册查询入口，即使没有打开 Inspector 也能读取构建环境。
		/// </summary>
		[InitializeOnLoadMethod]
		private static void RegisterEditorGateway()
		{
			Runtime.GameSetting.EditorGatewayResolver = ResolveGateway;
		}

		/// <summary>
		/// 编辑器与打包共用已保存的网关配置，未知环境保持未配置。
		/// </summary>
		/// <param name="category">环境编号。</param>
		/// <returns>当前环境的网关根地址，环境不存在时返回空值。</returns>
		private static string ResolveGateway(string category)
		{
			if (category == LOCAL_ENVIRONMENT)
				return BuildBaseConfig.LOCAL_GATEWAY_ROOT;

			var catalog = AssetDatabase.LoadAssetAtPath<BuildBaseConfig>(BuildBaseConfig.ASSET_PATH);
			var env = catalog != null ? catalog.FindEnvironment(category) : null;
			return env?.GatewayRoot;
		}

		private SerializedProperty m_frameRate;       // 帧率
		private SerializedProperty m_gameSpeed;       // 游戏速度
		private SerializedProperty m_runInBackground; // 是否后台运行
		private SerializedProperty m_neverSleep;      // 是否禁止休眠
		private SerializedProperty m_openGuide;       // 是否开启引导


		private SerializedProperty m_playModeOverride;            // 资源运行模式覆盖（None 表示按平台自动选择）

		private void OnEnable()
		{
			m_frameRate                   = serializedObject.FindProperty("m_frameRate");
			m_gameSpeed                   = serializedObject.FindProperty("m_gameSpeed");
			m_runInBackground             = serializedObject.FindProperty("m_runInBackground");
			m_neverSleep                  = serializedObject.FindProperty("m_neverSleep");
			m_openGuide                   = serializedObject.FindProperty("m_openGuide");
			m_playModeOverride            = serializedObject.FindProperty("m_playModeOverride");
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

			EditorGUILayout.Space(20);
			DrawGateway(gameSetting);

			serializedObject.ApplyModifiedProperties();
		}

		/// <summary>
		/// 选择下次 Play 使用的网关环境，不修改客户端打包参数。
		/// </summary>
		/// <param name="setting">当前游戏设置。</param>
		private static void DrawGateway(Runtime.GameSetting setting)
		{
			EditorGUILayout.LabelField("网关配置", EditorStyles.boldLabel);
			var catalog = AssetDatabase.LoadAssetAtPath<BuildBaseConfig>(BuildBaseConfig.ASSET_PATH);
			var environments = catalog != null ? catalog.Environments : null;
			var category = EditorPrefs.GetString(Runtime.GameSetting.EDITOR_CATEGORY_PREF_KEY, LOCAL_ENVIRONMENT);
			var labels = new string[(environments?.Count ?? 0) + 1];
			labels[0] = "本机工作台";
			var index = category == LOCAL_ENVIRONMENT ? 0 : -1;
			for (var i = 1; i < labels.Length; i++)
			{
				var env = environments[i - 1];
				labels[i] = $"{env.DisplayName} ({env.EnvironmentId})";
				if (env.EnvironmentId == category) index = i;
			}

			var selected = EditorGUILayout.Popup("编辑器环境", index, labels);
			if (selected >= 0 && selected != index)
			{
				category = selected == 0 ? LOCAL_ENVIRONMENT : environments[selected - 1].EnvironmentId;
				EditorPrefs.SetString(Runtime.GameSetting.EDITOR_CATEGORY_PREF_KEY, category);
			}

			var configured = Runtime.EnvironmentConfig.TryNormalizeGatewayRoot(ResolveGateway(category), category, true, out var root);
			EditorGUILayout.HelpBox(configured ? $"网关入口  {root}" : "所选环境缺少有效网关，请检查构建基础配置。",
				configured ? MessageType.Info : MessageType.Warning);
			EditorGUILayout.HelpBox("选择在下次 Play 生效。FU_DIRECTORY_URL 可临时覆盖入口。打包时使用构建窗口所选环境。", MessageType.None);
			if (setting.EnvironmentConfig != null)
				EditorGUILayout.HelpBox("当前已加载构建生成的环境配置，优先使用包内网关入口。", MessageType.Warning);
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
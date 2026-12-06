using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建设置窗口：可视化编辑 <see cref="BuildProfile"/> 资产（AAB 开关、Debug / Release 两套模式设置）。
	/// 所有修改经 Undo 记录并立即写盘，下次打包读取同一资产。
	/// </summary>
	public sealed class BuildSettingsWindow : EditorWindow
	{
		/// <summary>
		/// 当前编辑的构建配置资产。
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
		/// 打开构建设置窗口。
		/// </summary>
		[MenuItem("FuFramework/Build/构建设置…", false, FuMenuPriority.BUILD_SETTINGS)]
		public static void Open()
		{
			var window = GetWindow<BuildSettingsWindow>(false, "构建设置", true);
			window.minSize = new Vector2(420f, 480f);
			window.Show();
		}

		/// <summary>
		/// 窗口启用时加载配置资产。
		/// </summary>
		private void OnEnable()
		{
			Reload();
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
			m_profile           = BuildProfile.EnsureProfile();
			m_serializedProfile = new SerializedObject(m_profile);
		}

		/// <summary>
		/// 绘制窗口内容。
		/// </summary>
		private void OnGUI()
		{
			if (m_profile == null) Reload();

			m_serializedProfile.Update();

			EditorGUI.BeginChangeCheck();

			m_scroll = EditorGUILayout.BeginScrollView(m_scroll);

			EditorGUILayout.LabelField("通用构建设置", EditorStyles.boldLabel);
			EditorGUILayout.PropertyField(m_serializedProfile.FindProperty("m_androidBuildAab"), new GUIContent("Android 产物使用 AAB"));
			EditorGUILayout.PropertyField(m_serializedProfile.FindProperty("m_buildResourceBundleBeforePlayer"), new GUIContent("打包前重建资源包"));

			EditorGUILayout.Space(10f);
			DrawModeSettings("Debug 模式设置", m_serializedProfile.FindProperty("m_debug"));

			EditorGUILayout.Space(10f);
			DrawModeSettings("Release 模式设置", m_serializedProfile.FindProperty("m_release"));

			EditorGUILayout.EndScrollView();

			if (!EditorGUI.EndChangeCheck()) return;

			Undo.RecordObject(m_profile, "修改构建设置");
			m_serializedProfile.ApplyModifiedProperties();
			EditorUtility.SetDirty(m_profile);
			AssetDatabase.SaveAssets();
		}

		/// <summary>
		/// 绘制一套模式设置分组（Development / 调试 / IL2CPP / 裁剪 / 额外宏）。
		/// </summary>
		/// <param name="title">分组标题</param>
		/// <param name="modeProperty">模式设置的序列化属性</param>
		private static void DrawModeSettings(string title, SerializedProperty modeProperty)
		{
			if (modeProperty == null) return;

			EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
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

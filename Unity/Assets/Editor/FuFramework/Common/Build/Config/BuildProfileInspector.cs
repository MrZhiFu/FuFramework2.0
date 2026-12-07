using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// BuildProfile 的只读 Inspector 守卫：禁止在 Inspector 直接改字段，统一从构建模式设置窗口编辑。
	/// </summary>
	[CustomEditor(typeof(BuildProfile))]
	public sealed class BuildProfileInspector : UnityEditor.Editor
	{
		/// <summary>
		/// 绘制只读说明与编辑入口，不绘制任何可编辑字段。
		/// </summary>
		public override void OnInspectorGUI()
		{
			EditorGUILayout.HelpBox(
				"BuildProfile 只能通过构建窗口的「构建模式设置（BuildProfile.asset）」编辑。\n" +
				"直接改字段会绕过内置 Debug / Release 与自定义模式的宏、IL2CPP 编译配置与裁剪级别的统一管理。",
				MessageType.Info);

			if (GUILayout.Button("构建模式设置（BuildProfile.asset）")) BuildSettingsWindow.Open();
		}
	}
}

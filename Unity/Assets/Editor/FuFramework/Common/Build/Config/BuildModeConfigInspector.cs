using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// BuildModeConfig 的只读 Inspector 守卫：禁止在 Inspector 直接改字段，统一从构建模式配置窗口编辑。
	/// </summary>
	[CustomEditor(typeof(BuildModeConfig))]
	public sealed class BuildModeConfigInspector : UnityEditor.Editor
	{
		/// <summary>
		/// 绘制只读说明与编辑入口，不绘制任何可编辑字段。
		/// </summary>
		public override void OnInspectorGUI()
		{
			EditorGUILayout.HelpBox(
				"BuildModeConfig 只能通过构建窗口的「构建模式配置（BuildModeConfig.asset）」编辑。\n" +
				"直接改字段会绕过内置 Debug / Release 与自定义模式的宏、IL2CPP 编译配置与裁剪级别的统一管理。",
				MessageType.Info);

			if (GUILayout.Button("打开构建模式配置（BuildModeConfig.asset）")) BuildModeWindow.Open();
		}
	}
}

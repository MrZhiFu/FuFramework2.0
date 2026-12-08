using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// BuildBaseConfig 的只读 Inspector 守卫：禁止在 Inspector 直接改字段，统一从构建基础配置窗口编辑。
	/// </summary>
	[CustomEditor(typeof(BuildBaseConfig))]
	public sealed class BuildBaseConfigInspector : UnityEditor.Editor
	{
		/// <summary>
		/// 绘制只读说明与编辑入口，不绘制任何可编辑字段。
		/// </summary>
		public override void OnInspectorGUI()
		{
			EditorGUILayout.HelpBox(
				"BuildBaseConfig 只能通过构建窗口的「构建基础配置（BuildBaseConfig.asset）」编辑。\n" +
				"直接改字段会绕过 default 渠道保护、签名引用校验与渠道 id 分配逻辑。",
				MessageType.Info);

			if (GUILayout.Button("打开构建基础配置（BuildBaseConfig.asset）")) BuildBaseConfigWindow.Open();
		}
	}
}

using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// BuildCatalog 的只读 Inspector 守卫：禁止在 Inspector 直接改字段，统一从渠道与签名窗口编辑。
	/// </summary>
	[CustomEditor(typeof(BuildCatalog))]
	public sealed class BuildCatalogInspector : UnityEditor.Editor
	{
		/// <summary>
		/// 绘制只读说明与编辑入口，不绘制任何可编辑字段。
		/// </summary>
		public override void OnInspectorGUI()
		{
			EditorGUILayout.HelpBox(
				"BuildCatalog 只能通过构建窗口的「渠道与签名（BuildCatalog.asset）」编辑。\n" +
				"直接改字段会绕过 default 渠道保护、签名引用校验与渠道 id 分配逻辑。",
				MessageType.Info);

			if (GUILayout.Button("打开渠道与签名（BuildCatalog.asset）")) BuildCatalogWindow.Open();
		}
	}
}

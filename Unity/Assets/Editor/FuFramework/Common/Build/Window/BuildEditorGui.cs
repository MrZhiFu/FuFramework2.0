using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建相关编辑器界面的公共绘制方法。
	/// </summary>
	internal static class BuildEditorGui
	{
		/// <summary>
		/// 绘制分组标题条：整行浅色背景 + 加粗标题 + 底部 1px 分隔线。
		/// </summary>
		/// <param name="title">标题。</param>
		public static void DrawSectionHeader(string title)
		{
			var rect = EditorGUILayout.GetControlRect(false, 22f);
			DrawHeaderBackground(rect);
			EditorGUI.LabelField(new Rect(rect.x + 6f, rect.y, rect.width - 12f, rect.height), title,
				EditorStyles.boldLabel);
			DrawHeaderLine(rect);
			EditorGUILayout.Space(4f);
		}

		/// <summary>
		/// 绘制可折叠的分组标题条：与 <see cref="DrawSectionHeader"/> 同样的背景与分隔线，标题前多一个折叠三角。
		/// </summary>
		/// <param name="expanded">当前是否展开。</param>
		/// <param name="title">标题。</param>
		/// <returns>点击后的展开状态。</returns>
		public static bool DrawFoldoutHeader(bool expanded, string title)
		{
			var rect = EditorGUILayout.GetControlRect(false, 22f);
			DrawHeaderBackground(rect);

			// 透明内容的 Foldout 只负责画三角与响应整行点击，标题单独用加粗样式绘制。
			var newExpanded = EditorGUI.Foldout(rect, expanded, GUIContent.none, true);
			EditorGUI.LabelField(new Rect(rect.x + 16f, rect.y, rect.width - 22f, rect.height), title,
				EditorStyles.boldLabel);

			DrawHeaderLine(rect);
			EditorGUILayout.Space(4f);
			return newExpanded;
		}

		/// <summary>
		/// 绘制绿色背景按钮（用于新增类操作），点击返回 true。
		/// </summary>
		/// <param name="text">按钮文字。</param>
		/// <param name="options">布局选项。</param>
		/// <returns>是否点击。</returns>
		public static bool DrawGreenButton(string text, params GUILayoutOption[] options)
		{
			var previous = GUI.backgroundColor;
			GUI.backgroundColor = Color.green;
			var clicked = GUILayout.Button(text, options);
			GUI.backgroundColor = previous;
			return clicked;
		}

		/// <summary>
		/// 绘制「未保存」提示标签，颜色随皮肤取琥珀色。
		/// </summary>
		public static void DrawDirtyLabel()
		{
			var previous = GUI.color;
			GUI.color = EditorGUIUtility.isProSkin
				? new Color(1f, 0.75f, 0.2f)
				: new Color(0.8f, 0.45f, 0f);
			GUILayout.Label("● 未保存", EditorStyles.boldLabel);
			GUI.color = previous;
		}

		/// <summary>
		/// 填充标题条的浅色背景。
		/// </summary>
		/// <param name="rect">标题条区域。</param>
		private static void DrawHeaderBackground(Rect rect)
		{
			var background = EditorGUIUtility.isProSkin
				? new Color(0f, 0f, 0f, 0.18f)
				: new Color(0f, 0f, 0f, 0.08f);
			EditorGUI.DrawRect(rect, background);
		}

		/// <summary>
		/// 绘制标题条底部的 1px 分隔线。
		/// </summary>
		/// <param name="rect">标题条区域。</param>
		private static void DrawHeaderLine(Rect rect)
		{
			var lineColor = EditorGUIUtility.isProSkin
				? new Color(1f, 1f, 1f, 0.12f)
				: new Color(0f, 0f, 0f, 0.15f);
			EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), lineColor);
		}
	}
}

using System;
using System.Collections.Generic;
using AOT.Framework.ModuleSetting.Runtime;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public sealed partial class BuildBaseConfigWindow
	{
		/// <summary>
		/// 上传目标共用一个序列化字段，窗口按环境暂存切走的目录和命令。
		/// </summary>
		[NonSerialized] private readonly List<(string id, string directory, string command)> m_uploadDrafts = new();

		/// <summary>
		/// 窗口关闭或副本失效时一并清除临时输入。
		/// </summary>
		private void ResetCommandState()
		{
			ResetCommandVisibility();
			m_uploadDrafts.Clear();
		}

		/// <summary>
		/// 跨命令和目录模式切换时，先替换共享字段，再绘制目标控件。
		/// </summary>
		/// <param name="index">当前环境下标。</param>
		/// <param name="element">当前环境的序列化元素。</param>
		/// <param name="previousMode">切换前的上传方式。</param>
		private void OnUploadModeChanged(int index, SerializedProperty element, EBundleUploadMode previousMode)
		{
			ResetCommandVisibility();
			var wasCommand = previousMode == EBundleUploadMode.ExternalCommand;
			var isCommand  = element.FindPropertyRelative("m_bundleUploadMode").intValue == (int)EBundleUploadMode.ExternalCommand;
			if (wasCommand == isCommand) return;

			EditorGUI.FocusTextInControl(null);
			while (m_uploadDrafts.Count <= index)
			{
				m_uploadDrafts.Add(default);
			}

			var id     = element.FindPropertyRelative("m_environmentId").stringValue;
			var target = element.FindPropertyRelative("m_bundleUploadTarget");
			var draft  = m_uploadDrafts[index];
			// 撤销增删或调整顺序后，同一下标可能已经属于另一个环境。
			if (draft.id != id) draft = (id, null, null);

			if (wasCommand) draft.command = target.stringValue;
			else draft.directory = target.stringValue;

			m_uploadDrafts[index] = draft;
			target.stringValue    = (isCommand ? draft.command : draft.directory) ?? string.Empty;
		}

		/// <summary>
		/// 当前展开上传命令的环境属性路径。
		/// </summary>
		[NonSerialized] private string m_visibleUploadPath;

		/// <summary>
		/// 当前展开清理命令的环境属性路径。
		/// </summary>
		[NonSerialized] private string m_visiblePurgePath;

		/// <summary>
		/// 环境列表变化后原属性路径可能指向另一项。
		/// </summary>
		private void ResetCommandVisibility()
		{
			m_visibleUploadPath = null;
			m_visiblePurgePath  = null;
		}

		/// <summary>
		/// 绘制清理命令的显隐入口，展开后才绑定原字段。
		/// </summary>
		/// <param name="element">环境序列化元素。</param>
		private void DrawPurgeCommandField(SerializedProperty element)
		{
			var command = element.FindPropertyRelative("m_bundlePurgeCommand");
			if (DrawCommandToggle(element, command, "CDN 清理", ref m_visiblePurgePath))
				EditorGUILayout.PropertyField(command);
		}

		/// <summary>
		/// 显隐按钮只修改窗口状态，避免把点击计入配置的修改检查。
		/// </summary>
		/// <param name="element">环境序列化元素。</param>
		/// <param name="command">命令字段。</param>
		/// <param name="label">显示名称。</param>
		/// <param name="visiblePath">当前显示该命令的环境路径。</param>
		/// <returns>命令是否展开。</returns>
		private bool DrawCommandToggle(SerializedProperty element, SerializedProperty command, string label, ref string visiblePath)
		{
			var tooltip = command.tooltip;
			var path    = element.propertyPath;
			var visible = visiblePath == path;
			var status  = string.IsNullOrEmpty(command.stringValue) ? "未配置" : visible ? "已配置" : "已配置（已隐藏）";

			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField(new GUIContent(label, tooltip), new GUIContent(status, tooltip));
			var changed = GUI.changed;
			if (GUILayout.Button(visible ? "隐藏" : "显示", EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
			{
				EditorGUI.FocusTextInControl(null);
				if (m_visibleUploadPath != path && m_visiblePurgePath != path) ResetCommandVisibility();
				visiblePath = visible ? null : path;
				Repaint();
			}
			GUI.changed = changed;
			EditorGUILayout.EndHorizontal();
			return visible;
		}

		/// <summary>
		/// 绘制上传目标输入框：为空时按上传方式叠加灰色示例占位，提示该填什么。
		/// </summary>
		/// <param name="element">环境序列化元素。</param>
		private void DrawUploadTargetField(SerializedProperty element)
		{
			var targetProperty = element.FindPropertyRelative("m_bundleUploadTarget");
			var modeProperty   = element.FindPropertyRelative("m_bundleUploadMode");

			if ((EBundleUploadMode)modeProperty.enumValueIndex == EBundleUploadMode.ExternalCommand &&
			    !DrawCommandToggle(element, targetProperty, "上传命令", ref m_visibleUploadPath)) return;

			var rect  = EditorGUILayout.GetControlRect();
			var label = new GUIContent(targetProperty.displayName, targetProperty.tooltip);

			EditorGUI.BeginChangeCheck();
			var value = EditorGUI.TextField(rect, label, targetProperty.stringValue);
			if (EditorGUI.EndChangeCheck()) targetProperty.stringValue = value;

			// 有值或正在输入时不叠加占位，避免盖住光标与已输入文本。
			if (!string.IsNullOrEmpty(targetProperty.stringValue) || EditorGUIUtility.editingTextField) return;

			var placeholder   = UploadTargetPlaceholder((EBundleUploadMode)modeProperty.enumValueIndex);
			var hintWidth     = Mathf.Max(0f, rect.width - EditorGUIUtility.labelWidth - 4f);
			var hintRect      = new Rect(rect.x + EditorGUIUtility.labelWidth + 2f, rect.y, hintWidth, rect.height);
			var previousColor = GUI.color;
			GUI.color = new Color(1f, 1f, 1f, 0.45f);
			GUI.Label(hintRect, placeholder, EditorStyles.label);
			GUI.color = previousColor;

			// 外部命令模式的占位符较多，放在字段下方用固定宽度展示，避免 tooltip 按屏幕宽度乱折行。
			if ((EBundleUploadMode)modeProperty.enumValueIndex == EBundleUploadMode.ExternalCommand)
			{
				EditorGUILayout.HelpBox(
					"占位符：{file} 单个文件路径；{source} 资源目录；{target} 平台/v主.次；" +
					"{platform} 平台；{version} 完整 App 版本；{app} 主.次。\n" +
					"示例：ossutil cp \"{file}\" oss://bucket/CDN/{target}/",
					MessageType.None);
			}
		}

		/// <summary>
		/// 按上传方式返回上传目标的灰色示例文本。
		/// </summary>
		/// <param name="mode">上传方式。</param>
		/// <returns>示例文本。</returns>
		private static string UploadTargetPlaceholder(EBundleUploadMode mode)
		{
			switch (mode)
			{
				case EBundleUploadMode.LocalDirectory:
					return "例如 D:/cdn 或 //nas/cdn";
				case EBundleUploadMode.ExternalCommand:
					return "例如 ossutil cp \"{file}\" oss://bucket/CDN/{target}/";
				default:
					return "（先选择上传方式）";
			}
		}
	}
}

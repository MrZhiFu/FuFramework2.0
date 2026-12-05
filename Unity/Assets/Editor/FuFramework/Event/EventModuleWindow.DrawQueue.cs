#if UNITY_EDITOR
using AOT.Framework.Core.Log;
using System;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Event.Editor
{
	/// <summary>
	/// 事件调试面板的待分发队列绘制分部类。
	/// 职责：绘制队列每条的序号/事件 ID/参数类型，并提供「清空待分发队列」按钮
	/// （经反射调用 EventModule 私有 Clear）。
	/// 与主体绘制（EventModuleWindow.cs）、订阅明细（EventModuleWindow.DrawHandler.cs）、
	/// 广播统计（EventModuleWindow.DrawBroadcast.cs）分离。
	/// </summary>
	public sealed partial class EventModuleWindow
	{
		#region 待分发队列

		/// <summary>
		/// 绘制待分发队列段
		/// </summary>
		private void DrawQueueSection()
		{
			var foldoutOldColor = GUI.color;
			GUI.color          = Color.cyan;
			m_queueSectionOpen = EditorGUILayout.Foldout(m_queueSectionOpen, $"待分发队列（{m_eventRows.Count} 条）", true);
			GUI.color          = foldoutOldColor;
			if (!m_queueSectionOpen) return;

			EditorGUILayout.BeginVertical("box");

			EditorGUILayout.BeginHorizontal();
			if (GUILayout.Button(new GUIContent("清空待分发队列", "调用 EventModule 私有 Clear：丢弃队列中全部未分发事件（含参数回收）。"), GUILayout.Width(140)))
			{
				ClearPendingEvents();
			}

			GUILayout.FlexibleSpace();
			EditorGUILayout.EndHorizontal();

			if (m_eventRows.Count == 0)
			{
				EditorGUILayout.LabelField("队列为空");
			}
			else
			{
				EditorGUILayout.BeginHorizontal();
				GUILayout.Label("#",     GUILayout.Width(40));
				GUILayout.Label("事件 ID", GUILayout.MinWidth(220));
				GUILayout.Label("参数类型",  GUILayout.MinWidth(200));
				EditorGUILayout.EndHorizontal();

				foreach (var row in m_eventRows)
				{
					EditorGUILayout.BeginHorizontal();
					GUILayout.Label(row.m_Index.ToString(), GUILayout.Width(40));
					GUILayout.Label(row.m_EventId,          GUILayout.MinWidth(220));
					GUILayout.Label(row.m_ArgsTypeName,     GUILayout.MinWidth(200));
					EditorGUILayout.EndHorizontal();
				}
			}

			EditorGUILayout.EndVertical();
		}

		/// <summary>
		/// 清空待分发队列：经反射调用 EventModule 私有 Clear
		/// （Clear 会丢弃全部未分发事件并回收其参数，属破坏性调试操作，不进公开契约）。
		/// 绑定非空由 EnsureReflection 必查清单保证，此处直接调用——意外 null 会走下方 catch 记错误日志，不会静默无效。
		/// </summary>
		private void ClearPendingEvents()
		{
			try
			{
				m_poolClearMethod.Invoke(m_moduleInstance, null);
				OnRefresh();
				Repaint();
			}
			catch (Exception e)
			{
				FuLogger.LogError($"清空待分发队列失败，异常为“{e.InnerException?.Message ?? e.Message}”.");
			}
		}

		#endregion
	}
}
#endif

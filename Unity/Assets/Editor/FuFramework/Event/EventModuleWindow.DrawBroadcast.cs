#if UNITY_EDITOR
using AOT.Framework.Core.Log;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Event.Editor
{
	/// <summary>
	/// 事件调试面板的广播统计绘制分部类。
	/// 职责：反射读取热更侧 BroadcastStatSnapshot 快照并按行绘制广播统计，
	/// 无监听行高亮（从未订阅=真孤儿 / 有历史订阅=预期态），并提供清零统计按钮。
	/// 与主体绘制（EventModuleWindow.cs）、订阅明细（EventModuleWindow.DrawHandler.cs）、
	/// 待分发队列（EventModuleWindow.DrawQueue.cs）分离。
	/// </summary>
	public sealed partial class EventModuleWindow
	{
		#region 广播统计

		/// <summary>
		/// 广播统计快照行（绘制期从热更 struct 反射读取一次缓存到本行对象）
		/// </summary>
		private sealed class BroadcastRow
		{
			public string m_Id;
			public int    m_Count;
			public float  m_LastTime;
			public int    m_NeverSubscribed;
			public int    m_EverSubscribed;
			public int    m_CurrentHandlers;
		}

		/// <summary>
		/// 广播统计段：事件 ID｜订阅数｜广播次数｜最近时间｜无监听（从未订阅/有历史订阅双桶）。
		/// 数据源 EventModule.ForEachBroadcastStat（调试分部）；无监听>0 的行高亮——
		/// 「从未订阅」桶=真孤儿（拼写错/漏订阅），「有历史订阅」桶=挂起中窗口或已退订（预期态）。
		/// </summary>
		private void DrawBroadcastSection()
		{
			var foldoutOldColor = GUI.color;
			GUI.color              = Color.cyan;
			m_broadcastSectionOpen = EditorGUILayout.Foldout(m_broadcastSectionOpen, "广播统计", true);
			GUI.color              = foldoutOldColor;
			if (!m_broadcastSectionOpen) return;

			EditorGUILayout.BeginVertical("box");

			if (m_broadcastRows == null || m_broadcastRows.Count == 0)
			{
				EditorGUILayout.HelpBox("本期无广播记录", MessageType.Info);
				EditorGUILayout.EndVertical();
				return;
			}

			// struct 反射读取：仅绘制段使用、每行每字段一次 GetValue（面板刷新频率下开销可忽略）。
			// 字段名与热更侧 BroadcastStatSnapshot 的 m_ 前缀字段一一对应——
			// 反射耦合的字段名改了这里必须同步（Editor 面板反射耦合惯例），GetField 后判空防改名漂移再炸 OnGUI
			var rows = new List<BroadcastRow>(m_broadcastRows.Count);
			foreach (var snapshot in m_broadcastRows)
			{
				var type = snapshot.GetType();
				string ReadStr(string name)   => type.GetField(name)?.GetValue(snapshot) as string;
				int    ReadInt(string name)   => (int?)type.GetField(name)?.GetValue(snapshot)   ?? 0;
				float  ReadFloat(string name) => (float?)type.GetField(name)?.GetValue(snapshot) ?? 0f;

				var row = new BroadcastRow
				{
					m_Id              = ReadStr("m_Id") ?? "(unknown)",
					m_Count           = ReadInt("m_Count"),
					m_LastTime        = ReadFloat("m_LastBroadcastTime"),
					m_NeverSubscribed = ReadInt("m_NoListenerNeverSubscribedCount"),
					m_EverSubscribed  = ReadInt("m_NoListenerEverSubscribedCount"),
					m_CurrentHandlers = ReadInt("m_CurrentHandlerCount"),
				};
				rows.Add(row);
			}

			// 默认按广播次数降序
			rows.Sort((a, b) => b.m_Count.CompareTo(a.m_Count));

			EditorGUILayout.BeginHorizontal();
			GUILayout.Label("事件 ID",      GUILayout.MinWidth(220));
			GUILayout.Label("订阅数",        GUILayout.MinWidth(50));
			GUILayout.Label("次数",         GUILayout.MinWidth(50));
			GUILayout.Label("最近广播(s)",    GUILayout.MinWidth(80));
			GUILayout.Label("无监听(从未订阅)",  GUILayout.MinWidth(110));
			GUILayout.Label("无监听(有历史订阅)", GUILayout.MinWidth(120));
			EditorGUILayout.EndHorizontal();

			foreach (var row in rows)
			{
				if (!MatchSearchId(row.m_Id)) continue;

				// 无监听>0 的行高亮：从未订阅桶用红色（真孤儿），仅历史订阅桶用黄色（预期态）
				var oldColor = GUI.color;
				if (row.m_NeverSubscribed     > 0) GUI.color = Color.red;
				else if (row.m_EverSubscribed > 0) GUI.color = Color.yellow;

				EditorGUILayout.BeginHorizontal();
				GUILayout.Label(row.m_Id,                         GUILayout.MinWidth(220));
				GUILayout.Label(row.m_CurrentHandlers.ToString(), GUILayout.MinWidth(50));
				GUILayout.Label(row.m_Count.ToString(),           GUILayout.MinWidth(50));
				GUILayout.Label(row.m_LastTime.ToString("F1"),    GUILayout.MinWidth(80));
				GUILayout.Label(row.m_NeverSubscribed.ToString(), GUILayout.MinWidth(110));
				GUILayout.Label(row.m_EverSubscribed.ToString(),  GUILayout.MinWidth(120));
				EditorGUILayout.EndHorizontal();
				GUI.color = oldColor;
			}

			EditorGUILayout.BeginHorizontal();
			if (GUILayout.Button("清零统计", GUILayout.Width(80)))
			{
				try
				{
					m_clearBroadcastStatsMethod?.Invoke(m_moduleInstance, null);
					OnRefresh();
					Repaint();
				}
				catch (Exception e)
				{
					FuLogger.LogError($"[事件调试]清零广播统计失败:{e.InnerException?.Message ?? e.Message}");
				}
			}

			GUILayout.FlexibleSpace();
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.EndVertical();
		}

		/// <summary>
		/// 广播统计行的搜索过滤（事件 ID 包含即命中，复用工具栏搜索框）
		/// </summary>
		private bool MatchSearchId(string id)
		{
			if (string.IsNullOrEmpty(m_searchFilter)) return true;
			return id != null && id.Contains(m_searchFilter, StringComparison.OrdinalIgnoreCase);
		}

		#endregion
	}
}
#endif

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FuMenuPriority   = FuFramework.Core.Editor.FuMenuPriority;
using DebugWindowBase  = FuFramework.Core.Editor.DebugWindowBase;

// ReSharper disable once CheckNamespace
namespace FuFramework.RedDot.Editor
{
	/// <summary>
	/// 红点调试面板
	/// 仅在 Play 模式下可用，通过反射访问 Hotfix 中的 RedDotModule。
	/// </summary>
	public sealed partial class RedDotDebugWindow : DebugWindowBase
	{
		/// <summary>
		/// 打开调试面板
		/// </summary>
		[MenuItem("FuFramework/调试/红点调试面板", false, FuMenuPriority.DEBUG_PANEL_RED_DOT)]
		public static void ShowWindow()
		{
			var window = GetWindow<RedDotDebugWindow>("红点调试");

			// 初始位置居中显示，初始宽高 1000x800
			const float width  = 1000f;
			const float height = 800f;
			var x = (Screen.currentResolution.width  - width)  / 2f;
			var y = (Screen.currentResolution.height - height) / 2f;
			window.position = new Rect(x, y, width, height);
		}

		#region 基类配置

		/// <summary>
		/// 模块显示名（反射初始化失败提示用）
		/// </summary>
		protected override string ModuleDisplayName => "RedDotModule";

		#endregion

		#region 私有字段

		/// <summary>
		/// 节点折叠状态缓存
		/// </summary>
		private readonly Dictionary<object, bool> m_foldoutStates = new();

		#endregion

		#region 主体绘制

		/// <summary>
		/// 绘制红点树主体（基类滚动容器内调用）
		/// </summary>
		protected override void DrawContent()
		{
			var nodes = GetAllNodes();
			if (nodes == null || nodes.Count == 0)
			{
				EditorGUILayout.HelpBox("红点树为空", MessageType.Info);
				return;
			}

			// 绘制节点树
			foreach (var node in nodes)
			{
				if (GetParent(node) == null)
				{
					DrawNodeTree(node, 0);
				}
			}
		}

		#endregion

		#region 节点绘制

		/// <summary>
		/// 递归绘制节点树
		/// </summary>
		/// <param name="node">当前节点</param>
		/// <param name="indentLevel">缩进层级</param>
		private void DrawNodeTree(object node, int indentLevel)
		{
			if (node == null) return;

			// 检查是否需要过滤
			var keyString = GetKeyString(node);
			if (!string.IsNullOrEmpty(m_searchFilter))
			{
				if (!keyString.Contains(m_searchFilter, StringComparison.OrdinalIgnoreCase))
				{
					// 如果当前节点不匹配，检查子节点是否匹配
					var childMatches = false;
					foreach (var child in GetChildren(node))
					{
						if (!GetKeyString(child).Contains(m_searchFilter, StringComparison.OrdinalIgnoreCase)) continue;
						childMatches = true;
						break;
					}

					if (!childMatches) return;
				}
			}

			// 获取节点的所有子节点
			var children = GetChildren(node);

			var hasChildren = children.Count > 0;

			var totalCount = (int)(m_totalCountProperty?.GetValue(node) ?? 0);
			var rawCount   = (int)(m_rawCountProperty?.GetValue(node)   ?? 0);
			var isActive   = (bool)(m_isActiveProperty?.GetValue(node)  ?? true);
			var isRead     = (bool)(m_isReadProperty?.GetValue(node)    ?? false);
			var isDirty    = (bool)(m_isDirtyProperty?.GetValue(node)   ?? false);
			var isStatic   = (bool)(m_isStaticProperty?.GetValue(node)  ?? false);

			var logicType     = m_logicTypeProperty?.GetValue(node)?.ToString()     ?? "-";
			var cleanStrategy = m_cleanStrategyProperty?.GetValue(node)?.ToString() ?? "-";
			var displayMode   = m_displayModeProperty?.GetValue(node)?.ToString()   ?? "-";

			var hasCalculator = m_calculatorProperty?.GetValue(node) != null;

			// 热更侧 TriggerEvents 是 Type[]，不能强转 string[]；统一按 Array 遍历取类型名
			var triggerEventsValue = m_triggerEventsProperty?.GetValue(node) as Array;
			var triggerEventsStr   = "";
			if (triggerEventsValue is { Length: > 0 })
			{
				var triggerEventNames = new List<string>(triggerEventsValue.Length);
				for (var i = 0; i < triggerEventsValue.Length; i++)
				{
					triggerEventNames.Add(triggerEventsValue.GetValue(i)?.ToString() ?? "<null>");
				}

				triggerEventsStr = string.Join(",", triggerEventNames);
			}

			EditorGUILayout.BeginHorizontal();

			// Key 区域：固定宽度子 Horizontal，缩进在内部，所有层级信息列起点一致
			const int keyAreaWidth = 260;
			EditorGUILayout.BeginHorizontal(GUILayout.Width(keyAreaWidth));
			GUILayout.Space(indentLevel * 20);
			if (hasChildren)
			{
				if (!m_foldoutStates.TryGetValue(node, out var foldout))
				{
					foldout               = true;
					m_foldoutStates[node] = true;
				}

				m_foldoutStates[node] = EditorGUILayout.Foldout(foldout, keyString, true);
			}
			else
			{
				GUILayout.Label(keyString);
			}

			EditorGUILayout.EndHorizontal();

			// 节点信息列：所有行的以下列宽固定，靠左排列
			GUILayout.Label(isStatic ? "静态" : "动态", GUILayout.Width(40));

			var oldColor = GUI.color;
			GUI.color = isActive ? Color.green : Color.gray;
			GUILayout.Label(isActive ? "激活" : "未激活", GUILayout.Width(50));
			GUI.color = oldColor;

			GUILayout.Label($"最终计数: {totalCount}",    GUILayout.Width(80));
			GUILayout.Label($"原始计数: {rawCount}",      GUILayout.Width(80));
			GUILayout.Label($"聚合逻辑: {logicType}",     GUILayout.Width(90));
			GUILayout.Label($"显示模式: {displayMode}",   GUILayout.Width(130));
			GUILayout.Label($"清理策略: {cleanStrategy}", GUILayout.Width(110));

			if (isRead)
				GUILayout.Label("已读", GUILayout.Width(40));
			if (isDirty)
				GUILayout.Label("脏", GUILayout.Width(30));
			if (hasCalculator)
				GUILayout.Label("有计算函数", GUILayout.Width(80));
			if (!string.IsNullOrEmpty(triggerEventsStr))
				GUILayout.Label($"触发重算事件: {triggerEventsStr}", GUILayout.Width(200));

			// 操作按钮：设置为已读
			if (isStatic && GUILayout.Button("已读", GUILayout.Width(50)))
			{
				var key = m_keyProperty?.GetValue(node);
				if (key != null)
					InvokeOrLog(m_markReadMethod, m_moduleInstance, new[] { key }, "标记红点为已读失败");
			}

			// 操作按钮：刷新状态
			if (GUILayout.Button("刷新", GUILayout.Width(50)))
			{
				var key = m_keyProperty?.GetValue(node);
				if (key != null)
					InvokeOrLog(m_getStateMethod, m_moduleInstance, new[] { key }, "刷新红点状态失败");
			}

			EditorGUILayout.EndHorizontal();

			// 折叠/展开子节点
			if (hasChildren && m_foldoutStates.TryGetValue(node, out var open) && open)
			{
				foreach (var child in children)
				{
					DrawNodeTree(child, indentLevel + 1);
				}
			}
		}

		/// <summary>
		/// 全部展开
		/// </summary>
		protected override void ExpandAll()
		{
			var nodes = GetAllNodes();
			if (nodes == null) return;
			SetAllFoldouts(nodes, m_foldoutStates, true);
		}

		/// <summary>
		/// 全部折叠
		/// </summary>
		protected override void CollapseAll()
		{
			var nodes = GetAllNodes();
			if (nodes == null) return;
			SetAllFoldouts(nodes, m_foldoutStates, false);
		}

		#endregion
	}
}
#endif
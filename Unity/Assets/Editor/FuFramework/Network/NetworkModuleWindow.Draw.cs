#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using DebugWindowBase  = FuFramework.Core.Editor.DebugWindowBase;
using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;

// ReSharper disable once CheckNamespace
namespace FuFramework.Network.Editor
{
	/// <summary>
	/// 网络调试面板的绘制分部类：页签 / 虚拟化记录表 / 底部操作条 / 工具栏（暂停·清空·连接状态）/ 触发断线，
	/// 数据与反射状态来自主体（NetworkModuleWindow.cs）与反射分部（NetworkModuleWindow.Reflection.cs）。
	/// </summary>
	public sealed partial class NetworkModuleWindow
	{
		#region 概览与主体绘制

		/// <summary>
		/// 绘制概览区：页签（带消息计数）+ 重发入口（概览区尾）
		/// </summary>
		protected override void DrawOverview()
		{
			// 页签（高亮当前页；按钮上直接带消息计数）
			EditorGUILayout.BeginHorizontal();
			DrawTabButton("全部",     ETab.All);
			DrawTabButton("请求",     ETab.Request);
			DrawTabButton("响应",     ETab.Response);
			DrawTabButton("推送",     ETab.Notify);
			DrawTabButton("心跳",     ETab.HeartBeat);
			DrawTabButton("错误",     ETab.Error);
			GUILayout.FlexibleSpace();
			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 绘制单个页签按钮（标签带消息计数，如"请求 2"）
		/// </summary>
		private void DrawTabButton(string label, ETab tab)
		{
			var isActive = m_currentTab == tab;
			var style = isActive ? EditorStyles.toolbarButton : EditorStyles.miniButton;
			var oldColor = GUI.backgroundColor;
			if (isActive) GUI.backgroundColor = new Color(0.55f, 0.8f, 1f);
			if (GUILayout.Button($"{label} {m_tabCounts[(int)tab]}", style, GUILayout.Width(70)))
			{
				m_currentTab = tab;
				RebuildDisplayRecords();
			}

			GUI.backgroundColor = oldColor;
		}

		/// <summary>
		/// 绘制主体：虚拟化消息列表 + 详情区（基类滚动容器内调用）
		/// </summary>
		protected override void DrawContent()
		{
			if (m_rowStyle == null)
			{
				m_rowStyle = new GUIStyle(EditorStyles.miniLabel)
				{
					alignment = TextAnchor.MiddleLeft,
					padding   = new RectOffset(4, 4, 0, 0),
					fontSize  = EditorStyles.miniLabel.fontSize + 2, // 列表字号调大 2 号（随 DPI 缩放基准）
				};
				m_headerStyle = new GUIStyle(m_rowStyle);
			}

			DrawVirtualizedList();
		}

		#endregion

		#region 虚拟化列表

		/// <summary>
		/// 虚拟化绘制消息列表：只绘制可见行（IMGUI 手工 Rect 布局，按滚动量推算首行索引）
		/// </summary>
		private void DrawVirtualizedList()
		{
			// ExpandHeight 占满基类滚动容器的剩余空间（数据不足时也撑满，数据多时按行高滚动）。
			// 空/非空两分支都必须先取这同一条布局条目：同一帧 Layout 与 Repaint 两个 GUI 事件间若数据
			// 发生空↔非空切换（点击"清空记录/忽略此消息号"、搜索过滤边界切换），两事件的布局序列不一致
			// 会报 Invalid GUILayout state——此前空分支走 HelpBox（复合组）正是该错误的根源
			var viewRect = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

			if (m_displayRecords.Count == 0)
			{
				// 空列表：在同一 Rect 区域内画居中提示（组结构与非空分支完全一致）
				GUI.Label(viewRect, "暂无消息记录（确认已连接服务器并产生了收发）", EditorStyles.centeredGreyMiniLabel);
				return;
			}

			// 内容高度 = 表头一行 + 数据行（表头占据内容坐标第 0 行位置，数据从第 1 行起画）
			var contentHeight = Mathf.Max(viewRect.height, (m_displayRecords.Count + 1) * ROW_HEIGHT);
			var contentRect = new Rect(0, 0, viewRect.width - 16f, contentHeight);

			m_listScroll = GUI.BeginScrollView(viewRect, m_listScroll, contentRect);

			// 表头行（占据内容坐标第 0 行）
			DrawRowHeader(new Rect(0, 0, contentRect.width, ROW_HEIGHT));

			// 可见数据行：滚动量折算数据索引时扣除表头那一行；数据索引从 0 起（此前 Max(1,...) 会漏画索引 0）
			var firstLine = Mathf.Max(0, (int)(m_listScroll.y / ROW_HEIGHT) - 1);
			var visibleLines = Mathf.CeilToInt(viewRect.height / ROW_HEIGHT) + 2;
			var lastLine = Mathf.Min(m_displayRecords.Count, firstLine + visibleLines);

			for (var i = firstLine; i < lastLine; i++)
			{
				var rowRect = new Rect(0, (i + 1) * ROW_HEIGHT, contentRect.width, ROW_HEIGHT); // +1 让出表头行
				DrawRow(i, rowRect);
			}

			GUI.EndScrollView();
		}

		/// <summary>
		/// 绘制表头行（固定浅灰白，显式定色不与主题叠加）
		/// </summary>
		private void DrawRowHeader(Rect rect)
		{
			m_headerStyle.normal.textColor = new Color(0.75f, 0.78f, 0.82f);

			var x = rect.x;
			for (var i = 0; i < sr_headerLabels.Length; i++)
			{
				DrawCellLabel(sr_headerLabels[i], ref x, rect, sr_columnWidths[i], m_headerStyle);
			}
		}

		/// <summary>
		/// 绘制单个数据行（列布局与表头一致）
		/// </summary>
		private void DrawRow(int index, Rect rect)
		{
			var record = m_displayRecords[index];
			var seq    = RecSeq(record);
			var kind   = RecKind(record);
			var status = RecStatus(record);
			var isSelected = seq == m_selectedSeq;

			// 选中行底色
			if (isSelected)
			{
				var oldColor = GUI.color;
				GUI.color = sr_selectedRowColor;
				GUI.DrawTexture(rect, Texture2D.whiteTexture);
				GUI.color = oldColor;
			}

			// 行点击 → 选中
			var clickRect = new Rect(rect.x, rect.y, rect.width, ROW_HEIGHT);
			if (UnityEngine.Event.current.type == EventType.MouseDown && clickRect.Contains(UnityEngine.Event.current.mousePosition))
			{
				m_selectedSeq = seq;
				UnityEngine.Event.current.Use();
			}

			// 类型配色（显式定色）；异常状态整体标红
			m_rowStyle.normal.textColor = IsErrorStatus(status) ? sr_errorStatusColor : KindColor(kind);

			// 行文本容器复用（避免每帧每行分配数组）
			if (m_rowCells == null) m_rowCells = new string[8];
			m_rowCells[0] = seq.ToString();
			m_rowCells[1] = RecTime(record).ToLocalTime().ToString("HH:mm:ss.fff");
			m_rowCells[2] = KindLabel(kind);
			m_rowCells[3] = RecMessageName(record);
			m_rowCells[4] = RecUniqueId(record).ToString();
			// 状态概念只属于请求（等待→终结）；响应/推送/心跳在列表里可见即已终结，显示 "-"
			m_rowCells[5] = kind == "Request" ? StatusLabel(status) : "-";
			var elapsed = RecElapsedMs(record);
			m_rowCells[6] = elapsed > 0 ? $"{elapsed}ms" : "-";
			m_rowCells[7] = $"{RecBodySize(record)}B";

			var x = rect.x;
			for (var i = 0; i < sr_columnWidths.Length; i++)
			{
				DrawCellLabel(m_rowCells[i], ref x, rect, sr_columnWidths[i]);
			}
		}

		/// <summary>
		/// 在指定列宽内绘制文本（x 推进；默认用行样式，可传表头样式）
		/// </summary>
		private void DrawCellLabel(string text, ref float x, Rect rowRect, float width, GUIStyle style = null)
		{
			var cellRect = width > 0
				? new Rect(x, rowRect.y, width, rowRect.height)
				: new Rect(x, rowRect.y, rowRect.width - (x - rowRect.x), rowRect.height);
			GUI.Label(cellRect, text, style ?? m_rowStyle);
			x += width > 0 ? width : 8f;
		}

		/// <summary>
		/// 消息类型的显示色
		/// </summary>
		private static Color KindColor(string kind)
		{
			switch (kind)
			{
				case "Request":   return sr_requestTextColor;
				case "Response":  return sr_responseTextColor;
				case "Notify":    return sr_notifyTextColor;
				case "HeartBeat": return sr_heartBeatTextColor;
				default:          return Color.white;
			}
		}

		/// <summary>
		/// 消息类型的中文短标签
		/// </summary>
		private static string KindLabel(string kind)
		{
			switch (kind)
			{
				case "Request":   return "请求";
				case "Response":  return "响应";
				case "Notify":    return "推送";
				case "HeartBeat": return "心跳";
				default:          return kind;
			}
		}

		/// <summary>
		/// 状态的中文短标签
		/// </summary>
		private static string StatusLabel(string status)
		{
			switch (status)
			{
				case "Sent":     return "待回";
				case "Replied":  return "已回";
				case "Timeout":  return "超时";
				case "Canceled": return "取消";
				case "Error":    return "错误";
				default:         return status;
			}
		}

		#endregion

		#region 底部固定操作条

		/// <summary>
		/// 查找当前选中的记录（未选中返回 null）
		/// </summary>
		private object FindSelectedRecord()
		{
			if (m_selectedSeq < 0) return null;

			foreach (var record in m_displayRecords)
			{
				if (RecSeq(record) == m_selectedSeq) return record;
			}

			return null;
		}

		/// <summary>
		/// 窗口底部固定操作条：选中记录后的四个操作按钮（基座滚动容器之外，不随列表滚动）
		/// </summary>
		protected override void DrawBottomBar()
		{
			var selected = FindSelectedRecord();
			if (selected == null) return;

			var json = RecJson(selected);
			var body = RecBodyBytes(selected);
			var title = $"{RecMessageName(selected)}({RecUniqueId(selected)})";

			// 底条按钮高度 36px，用标准按钮样式拉伸不变形
			var barOptions = new[] { GUILayout.Height(36f) };

			EditorGUILayout.BeginHorizontal();

			// 选中摘要（按钮之前）：以真 Button 呈现（空回调不可用）——渲染机制与四按钮完全一致，对齐/高度天然相同；
			// 左对齐 + textColor 随选中消息的类型色
			if (m_selectedSummaryStyle == null)
			{
				m_selectedSummaryStyle = new GUIStyle(GUI.skin.button)
				{
					alignment = TextAnchor.MiddleLeft,
					padding   = new RectOffset(10, 10, 0, 0),
				};
			}
			m_selectedSummaryStyle.normal.textColor = IsErrorStatus(RecStatus(selected))
				? sr_errorStatusColor
				: KindColor(RecKind(selected));
			if (GUILayout.Button($"选中--{RecMessageName(selected)}", m_selectedSummaryStyle, barOptions))
			{
				// 空回调：仅作展示，不可用
			}

			using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(json)))
			{
				if (GUILayout.Button("查看 JSON 结构", GUI.skin.button, barOptions))
				{
					NetworkJsonViewWindow.Show(json, title);
				}
			}

			// 空包体（空 proto 消息可为 0 长度）时 Hex 窗口无内容可看，与 null 一并禁用（审查 M-8）
			using (new EditorGUI.DisabledScope(body == null || body.Length == 0))
			{
				if (GUILayout.Button(RecBodyTruncated(selected) ? "查看二进制数据(已截断)" : "查看二进制数据", GUI.skin.button, barOptions))
				{
					NetworkHexViewWindow.Show(body, title);
				}
			}

			// 仅请求可重发
			using (new EditorGUI.DisabledScope(RecKind(selected) != "Request"))
			{
				if (GUILayout.Button("再次发送", GUI.skin.button, barOptions))
				{
					// 重发窗口复用主面板的反射缓存传参（避免窗口内重复反射初始化）
					NetworkResendWindow.Show(m_resendMethod, RecSeq(selected), title, json);
				}
			}

			// 忽略此消息号（仅影响显示）
			if (GUILayout.Button("忽略此消息号", GUI.skin.button, barOptions))
			{
				if (m_ignoredMessageIds.Add(RecMessageId(selected)))
				{
					SaveIgnoredMessages();
					RebuildDisplayRecords();
				}
			}

			// 选中摘要（与列表列重复的信息不重复展示，只留定位提示）
			GUILayout.FlexibleSpace();
			EditorGUILayout.EndHorizontal();
		}

		#endregion

		#region 工具栏扩展（暂停/清空）

		/// <summary>
		/// 工具栏自定义按钮：暂停/继续 + 清空（在基类「刷新」按钮前绘制）
		/// </summary>
		protected override void DrawToolbarExtraButtons()
		{
			// 触发断线（测试断线重连）：Lost 语义断开 → ReconnectManager 自动重连编排，无需真实停服
			if (GUILayout.Button("触发断线", EditorStyles.toolbarButton, GUILayout.Width(80)))
			{
				if (EditorUtility.DisplayDialog("触发断线",
					    "将模拟一次意外断线（等同服务器崩溃或断网），随后自动进入重连流程。\n\n确定触发？",
					    "确定", "取消"))
				{
					TriggerDisconnect();
				}
			}

			var paused = (bool)(m_isPausedProperty?.GetValue(null) ?? false);
			var newPaused = GUILayout.Toggle(paused, paused ? "已暂停" : "暂停", EditorStyles.toolbarButton, GUILayout.Width(70));
			if (newPaused != paused) m_isPausedProperty?.SetValue(null, newPaused);

			// 清除忽略（有忽略项才显示）：恢复被忽略消息号的显示
			if (m_ignoredMessageIds.Count > 0 && GUILayout.Button($"清除忽略({m_ignoredMessageIds.Count})", EditorStyles.toolbarButton, GUILayout.Width(100)))
			{
				m_ignoredMessageIds.Clear();
				SaveIgnoredMessages();
				RebuildDisplayRecords();
			}

			if (GUILayout.Button("清空记录", EditorStyles.toolbarButton, GUILayout.Width(80)))
			{
				InvokeOrLog(m_clearMethod, null, null, "清空网络调试记录失败");
				m_cachedRecords    = Array.Empty<object>();
				m_displayRecords.Clear();
				m_selectedSeq      = -1;
			}

			DrawConnectionState();
		}

		/// <summary>
		/// 连接状态指示（工具栏最右端）：● 绿=已连接（含远端地址）/ 红=已断开 / 灰=未连接。
		/// 每帧反射查询一次（单次调用开销可忽略）。
		/// </summary>
		private void DrawConnectionState()
		{
			if (m_connectionStyle == null)
			{
				m_connectionStyle = new GUIStyle(EditorStyles.miniLabel)
				{
					alignment = TextAnchor.MiddleCenter,
					padding   = new RectOffset(8, 4, 0, 0),
				};
			}

			var moduleInstance = HotfixReflection.GetModuleInstance(m_moduleType);
			if (moduleInstance == null || m_getConnectionStateMethod == null)
			{
				// 非 Play 模式/模块未存活：GetModule 返回 null，实例方法空目标 Invoke 会抛 TargetException
				// 且炸在 BeginHorizontal 中途连带损坏 GUILayout 状态（工具栏先于 OnGUI 各守卫绘制，此处必须自防）
				m_connectionStyle.normal.textColor = new Color(0.6f, 0.6f, 0.6f);
				GUILayout.Label("● 未连接", m_connectionStyle, GUILayout.Width(180));
				return;
			}

			var state = InvokeOrLog(m_getConnectionStateMethod, moduleInstance, null, "读取网络连接状态失败") as string ?? "未知";
			m_connectionStyle.normal.textColor = state.StartsWith("已连接") ? sr_connectionOkColor
				: state.StartsWith("已断开")   ? sr_errorStatusColor
				: new Color(0.6f, 0.6f, 0.6f);
			GUILayout.Label($"● {state}", m_connectionStyle, GUILayout.Width(180));
		}

		#endregion

		#region 触发断线

		/// <summary>
		/// 反射触发 Lost 断线（NetworkModule.TriggerDisconnectForDebug）
		/// </summary>
		private void TriggerDisconnect()
		{
			var instance = HotfixReflection.GetModuleInstance(m_moduleType);
			if (instance == null || m_triggerDisconnectMethod == null)
			{
				EditorUtility.DisplayDialog("触发失败", "未能反射到 NetworkModule 实例（Hotfix 未加载或未连接），详见控制台。", "知道了");
				return;
			}

			InvokeOrLog(m_triggerDisconnectMethod, instance, null, "触发断线失败");
		}

		#endregion
	}
}
#endif

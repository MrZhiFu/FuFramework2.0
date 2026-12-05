#if UNITY_EDITOR
using AOT.Framework.Core.Log;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using FuMenuPriority = FuFramework.Core.Editor.FuMenuPriority;
using DebugWindowBase = FuFramework.Core.Editor.DebugWindowBase;

// ReSharper disable once CheckNamespace
namespace FuFramework.Event.Editor
{
	/// <summary>
	/// 事件模块调试面板。
	/// 仅在 Play 模式下可用，通过反射访问 Hotfix 中的 EventModule（经 ModuleManager.GetModule 取热更实例）。
	/// 功能：
	///     1. 模块总览：待分发事件数、订阅事件 ID 数、handler 总数。
	///     2. 订阅明细：按事件 ID 分组折叠，展示每个 handler 的方法名/所属类型/静态或实例标记，支持跳转源码。
	///     3. 待分发队列：展示队列中每条事件的 eventId/参数类型，支持一键清空。
	///     4. 搜索过滤（事件 ID 或 handler 所属类型）、自动刷新、全部展开/折叠。
	/// 数据源全部为 EventModule 调试分部 EventModule.Debug.cs（EventCount/EventHandlerCount/ForEachHandler/ForEachEvent，#if UNITY_EDITOR 仅编辑器存在），
	/// 仅「清空待分发队列」经反射调用 EventModule 私有 Clear（破坏性调试操作，不进公开契约）。
	/// 回调绑定：ForEachHandler/ForEachEvent 的回调委托签名为 (string, Action&lt;GameEventArgs&gt;) 与 (object, GameEventArgs)，
	/// 经窗口内泛型适配方法 MakeGenericMethod + CreateDelegate 精确签名绑定，无需动态发射。
	/// 分部：反射缓存见 EventModuleWindow.Reflection.cs，绘制区块见 EventModuleWindow.Draw*.cs。
	/// </summary>
	public sealed partial class EventModuleWindow : DebugWindowBase
	{
		/// <summary>
		/// 打开调试面板
		/// </summary>
		[MenuItem("FuFramework/调试/事件调试面板", false, FuMenuPriority.DEBUG_PANEL_EVENT)]
		public static void ShowWindow()
		{
			var window = GetWindow<EventModuleWindow>("事件调试");
			window.minSize = new Vector2(760, 600);

			// 初始位置居中显示
			const float width  = 900f;
			const float height = 640f;
			var         x      = (Screen.currentResolution.width  - width)  / 2f;
			var         y      = (Screen.currentResolution.height - height) / 2f;
			window.position = new Rect(x, y, width, height);
		}

		#region 基类配置

		/// <summary>
		/// 模块显示名（反射初始化失败提示用）
		/// </summary>
		protected override string ModuleDisplayName => "EventModule";

		/// <summary>
		/// 搜索框宽度（事件 ID / handler 方法名 / 所属类型全名的过滤串较长，用加宽输入框）
		/// </summary>
		protected override int SearchFieldWidth => 180;

		#endregion

		#region 显示行数据结构

		/// <summary>
		/// 订阅 handler 显示行
		/// </summary>
		private sealed class HandlerRow
		{
			/// <summary>
			/// handler 方法元数据（跳转源码用；仅 Play 会话内有效，快照重建时刷新）
			/// </summary>
			public MethodInfo m_Method;

			/// <summary>
			/// handler 方法名（含泛型反引号时保持原样）
			/// </summary>
			public string m_MethodName;

			/// <summary>
			/// 方法所属类型全名
			/// </summary>
			public string m_DeclaringTypeFullName;

			/// <summary>
			/// 是否静态方法（无目标对象）
			/// </summary>
			public bool m_IsStatic;

			/// <summary>
			/// 实例 handler 的目标对象类型名（静态为空串）
			/// </summary>
			public string m_TargetTypeName;
		}

		/// <summary>
		/// 按事件 ID 分组的订阅组
		/// </summary>
		private sealed class HandlerGroup
		{
			/// <summary>
			/// 事件 ID
			/// </summary>
			public string m_EventId;

			/// <summary>
			/// 该 ID 下的 handler 行
			/// </summary>
			public readonly List<HandlerRow> Rows = new();
		}

		/// <summary>
		/// 待分发队列显示行
		/// </summary>
		private sealed class EventRow
		{
			/// <summary>
			/// 队列序号（从 1 开始）
			/// </summary>
			public int m_Index;

			/// <summary>
			/// 事件 ID
			/// </summary>
			public string m_EventId;

			/// <summary>
			/// 事件参数类型名
			/// </summary>
			public string m_ArgsTypeName;
		}

		#endregion

		#region 私有字段

		/// <summary>
		/// 订阅明细段折叠状态
		/// </summary>
		private bool m_handlerSectionOpen = true;

		/// <summary>
		/// 待分发队列段折叠状态（队列内容变化快，默认折叠避免刷屏）
		/// </summary>
		private bool m_queueSectionOpen;

		/// <summary>
		/// 各事件 ID 的订阅组折叠状态缓存
		/// </summary>
		private readonly Dictionary<string, bool> m_groupFoldoutStates = new();

		/// <summary>
		/// 订阅分组快照（按事件 ID 升序）
		/// </summary>
		private readonly List<HandlerGroup> m_handlerGroups = new();

		/// <summary>
		/// 待分发队列快照
		/// </summary>
		private readonly List<EventRow> m_eventRows = new();

		/// <summary>
		/// 快照构建中的当前分组（回调填充用，避免逐条字典查找开销大的替代方案）
		/// </summary>
		private HandlerGroup m_buildingGroup;

		/// <summary>
		/// 广播统计段折叠状态（默认折叠：排障时展开）
		/// </summary>
		private bool m_broadcastSectionOpen;

		/// <summary>
		/// 广播统计快照（热更侧 List&lt;BroadcastStatSnapshot&gt;，反射取数后按行反射读取）
		/// </summary>
		private System.Collections.IList m_broadcastRows;

		#endregion

		#region 概览与主体绘制

		/// <summary>
		/// 刷新动作：重建两份快照（自动刷新到点、手动点击「刷新」、反射绑定完成与清空队列后触发）。
		/// 经 ForEachHandler/ForEachEvent 的回调逐条填充
		/// （二者为主线程 API 且自带重入快照保护，OnGUI 主线程调用安全）
		/// </summary>
		protected override void OnRefresh()
		{
			m_handlerGroups.Clear();
			m_eventRows.Clear();
			m_buildingGroup = null;

			// 广播统计快照（反射调用返回 List<BroadcastStatSnapshot>，存 IList 供绘制段反射读取）。
			// 实例判空：退出 Play 的域重载窗口期 m_moduleInstance 已失效而 ResetReflection 尚未跑，
			// 直接 Invoke 会 NRE——与既有 ForEachHandler 路径的静默失效不同，统计快照允许跳过本轮。
			m_broadcastRows = m_moduleInstance != null
				? InvokeOrLog(m_forEachBroadcastStatMethod, m_moduleInstance, null, "拉取广播统计失败") as System.Collections.IList ?? m_broadcastRows
				: null;

			try
			{
				// 把回调作为实参传入 ForEachHandler/ForEachEvent（模块内部遍历订阅/队列时逐条回调）：
				// 不能直接 DynamicInvoke 回调本身——它需要 (id, handler)/(sender, e) 实参，那些由模块提供
				m_forEachHandlerMethod?.Invoke(m_moduleInstance, new object[] { m_forEachHandlerCallback });
				m_forEachEventMethod?.Invoke(m_moduleInstance, new object[] { m_forEachEventCallback });
			}
			catch (Exception e)
			{
				// Play↔非Play 的域重载窗口期：m_moduleInstance 已失效而 ResetReflection 尚未跑（基类按 Play
				// 状态跳变触发 Reset，但自动刷新可先到）。记日志并自愈——重置反射缓存，下一轮 OnGUI 从
				// EnsureReflection 重新绑定（模块真不在时静默等待，时序窗口过后自动恢复），不反复报错刷屏。
				FuLogger.LogWarning($"[事件调试]构建快照失败（疑似 Play 状态切换窗口期，已重置反射缓存待自动重绑）:{e.InnerException?.Message ?? e.Message}");
				ResetReflection();
				return;
			}

			m_buildingGroup = null;

			// 订阅组按事件 ID 升序，保证展示顺序稳定
			m_handlerGroups.Sort((a, b) => string.CompareOrdinal(a.m_EventId, b.m_EventId));
		}

		/// <summary>
		/// 绘制模块总览条
		/// </summary>
		protected override void DrawOverview()
		{
			var eventCount        = (int)(m_eventCountProperty?.GetValue(m_moduleInstance)        ?? 0);
			var handlerTotalCount = (int)(m_eventHandlerCountProperty?.GetValue(m_moduleInstance) ?? 0);

			EditorGUILayout.BeginHorizontal();
			GUILayout.Label($"待分发事件: {eventCount}", GUILayout.MinWidth(110));
			DrawColumnSeparator();
			GUILayout.Label($"订阅事件 ID 数: {m_handlerGroups.Count}", GUILayout.MinWidth(130));
			DrawColumnSeparator();
			GUILayout.Label($"handler 总数: {handlerTotalCount}", GUILayout.MinWidth(130));
			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 绘制主体内容：订阅明细 + 待分发队列（基类滚动容器内调用）
		/// </summary>
		protected override void DrawContent()
		{
			DrawHandlerSection();
			EditorGUILayout.Separator();
			DrawQueueSection();
			EditorGUILayout.Separator();
			DrawBroadcastSection();
			EditorGUILayout.Separator();
		}

		#endregion

		#region 展开折叠

		/// <summary>
		/// 全部展开（设置全部订阅组的折叠状态）
		/// </summary>
		protected override void ExpandAll()
		{
			foreach (var group in m_handlerGroups)
			{
				m_groupFoldoutStates[group.m_EventId] = true;
			}
		}

		/// <summary>
		/// 全部折叠（设置全部订阅组的折叠状态）
		/// </summary>
		protected override void CollapseAll()
		{
			foreach (var group in m_handlerGroups)
			{
				m_groupFoldoutStates[group.m_EventId] = false;
			}
		}

		#endregion

		#region 快照构建

		/// <summary>
		/// ForEachHandler 回调的泛型适配（经 MakeGenericMethod 绑定为精确签名委托）：
		/// 把 (id, handler) 折叠进分组快照。
		/// 约束用 class 而非 EventArgs——热更侧 GameEventArgs 已不再继承 EventArgs（T5 删除段），
		/// 泛型实参按反射传入，约束不满足时 MakeGenericMethod 抛 ArgumentException（曾因此炸 OnGUI）。
		/// </summary>
		private void HandlerEntry<T>(string id, Action<T> handler) where T : class
		{
			// 事件 ID 变化时切换当前分组（ForEachHandler 按 id 连续枚举同一事件的多 handler，但不依赖该前提：显式查重）
			if (m_buildingGroup == null || m_buildingGroup.m_EventId != id)
			{
				m_buildingGroup = FindOrAddGroup(id);
			}

			var method = handler.Method;
			m_buildingGroup.Rows.Add(new HandlerRow
			{
				m_Method                = method,
				m_MethodName            = method.Name,
				m_DeclaringTypeFullName = method.DeclaringType?.FullName ?? "(unknown)",
				m_IsStatic              = handler.Target == null,
				m_TargetTypeName        = handler.Target?.GetType().Name ?? string.Empty,
			});
		}

		/// <summary>
		/// ForEachEvent 回调的泛型适配（经 MakeGenericMethod 绑定为精确签名委托）：
		/// 把队列中的 e 折叠进行快照（约束 class，理由同 HandlerEntry）。
		/// </summary>
		private void EventEntry<T>(T e) where T : class
		{
			m_eventRows.Add(new EventRow
			{
				m_Index        = m_eventRows.Count + 1,
				m_EventId      = m_eventIdProperty?.GetValue(e) as string ?? "(unknown)",
				m_ArgsTypeName = e?.GetType().Name                        ?? "(null)",
			});
		}

		/// <summary>
		/// 查找或建立事件 ID 对应的订阅分组
		/// </summary>
		private HandlerGroup FindOrAddGroup(string id)
		{
			for (var i = 0; i < m_handlerGroups.Count; i++)
			{
				if (m_handlerGroups[i].m_EventId == id) return m_handlerGroups[i];
			}

			var group = new HandlerGroup { m_EventId = id };
			m_handlerGroups.Add(group);
			return group;
		}

		#endregion
	}
}
#endif

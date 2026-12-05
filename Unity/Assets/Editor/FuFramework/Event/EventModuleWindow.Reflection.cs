#if UNITY_EDITOR
using System;
using System.Reflection;
using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;

// ReSharper disable once CheckNamespace
namespace FuFramework.Event.Editor
{
	/// <summary>
	/// 事件调试面板的反射缓存与绑定分部类。
	/// 职责：Hotfix 侧 EventModule/GameEventArgs 的类型与成员反射缓存，以及回调委托的
	/// MakeGenericMethod + CreateDelegate 绑定（EnsureReflection/ResetReflection）。
	/// 与主体绘制（EventModuleWindow.cs）、绘制区块（EventModuleWindow.Draw*.cs）分离。
	/// </summary>
	public sealed partial class EventModuleWindow
	{
		#region 反射缓存

		/// <summary>
		/// EventModule 类型
		/// </summary>
		private Type m_moduleType;

		/// <summary>
		/// EventModule 热更实例
		/// </summary>
		private object m_moduleInstance;

		/// <summary>
		/// GameEventArgs 类型（构造回调委托的泛型实参）
		/// </summary>
		private Type m_gameEventArgsType;

		/// <summary>
		/// EventModule.EventCount 属性（待分发事件数）
		/// </summary>
		private PropertyInfo m_eventCountProperty;

		/// <summary>
		/// EventModule.EventHandlerCount 属性（handler 总数）
		/// </summary>
		private PropertyInfo m_eventHandlerCountProperty;

		/// <summary>
		/// GameEventArgs.Id 属性（队列行取事件 ID）
		/// </summary>
		private PropertyInfo m_eventIdProperty;

		/// <summary>
		/// EventModule.ForEachHandler 方法（参数 Action&lt;string, Action&lt;GameEventArgs&gt;&gt;）
		/// </summary>
		private MethodInfo m_forEachHandlerMethod;

		/// <summary>
		/// EventModule.ForEachEvent 方法（参数 Action&lt;object, GameEventArgs&gt;）
		/// </summary>
		private MethodInfo m_forEachEventMethod;

		/// <summary>
		/// EventModule 私有 Clear 方法（清空队列用；破坏性调试操作，不进公开契约）
		/// </summary>
		private MethodInfo m_poolClearMethod;

		/// <summary>
		/// EventModule.ForEachBroadcastStat 方法（面板广播统计数据源）
		/// </summary>
		private MethodInfo m_forEachBroadcastStatMethod;

		/// <summary>
		/// EventModule.ClearBroadcastStats 方法（面板清零统计按钮）
		/// </summary>
		private MethodInfo m_clearBroadcastStatsMethod;

		/// <summary>
		/// 已绑定的 ForEachHandler 回调委托（Action&lt;string, Action&lt;GameEventArgs&gt;&gt;）
		/// </summary>
		private Delegate m_forEachHandlerCallback;

		/// <summary>
		/// 已绑定的 ForEachEvent 回调委托（Action&lt;object, GameEventArgs&gt;）
		/// </summary>
		private Delegate m_forEachEventCallback;

		#endregion

		#region 反射

		/// <summary>
		/// 确保反射缓存已初始化
		/// </summary>
		/// <returns>初始化成功返回 true</returns>
		protected override bool EnsureReflection()
		{
			// 短路与最终判定共用 IsReflectionReady：避免实例已取到、绑定缺失时被误判为初始化成功。
			if (IsReflectionReady()) return true;

			m_moduleType        = HotfixReflection.EventModule;
			m_gameEventArgsType = HotfixReflection.GameEventArgs;
			if (m_moduleType == null || m_gameEventArgsType == null) return false;

			// EventModule 无静态 Instance 保证，经 ModuleManager.GetModule<T> 泛型方法获取热更实例（ObjectPoolModuleWindow 同款）
			m_moduleInstance = HotfixReflection.GetModuleInstance(m_moduleType);
			if (m_moduleInstance == null) return false;

			// EventModule 成员
			m_eventCountProperty        = m_moduleType.GetProperty("EventCount",        BindingFlags.Public | BindingFlags.Instance);
			m_eventHandlerCountProperty = m_moduleType.GetProperty("EventHandlerCount", BindingFlags.Public | BindingFlags.Instance);
			m_forEachHandlerMethod      = m_moduleType.GetMethod("ForEachHandler", BindingFlags.Public      | BindingFlags.Instance);
			m_forEachEventMethod        = m_moduleType.GetMethod("ForEachEvent",   BindingFlags.Public      | BindingFlags.Instance);

			// GameEventArgs 成员
			m_eventIdProperty = m_gameEventArgsType.GetProperty("Id", BindingFlags.Public | BindingFlags.Instance);

			// 私有 Clear（清空队列用；原为「反射取 m_eventPool 字段再调池 Clear」，事件池并入模块后直接绑定模块私有方法）
			m_poolClearMethod = m_moduleType.GetMethod("Clear", BindingFlags.NonPublic | BindingFlags.Instance);

			// 广播统计（Task 6 新增调试分部成员）
			m_forEachBroadcastStatMethod = m_moduleType.GetMethod("ForEachBroadcastStat", BindingFlags.Public | BindingFlags.Instance);
			m_clearBroadcastStatsMethod  = m_moduleType.GetMethod("ClearBroadcastStats",  BindingFlags.Public | BindingFlags.Instance);
			if (m_forEachBroadcastStatMethod == null || m_clearBroadcastStatsMethod == null) return false;

			if (m_forEachHandlerMethod == null || m_forEachEventMethod == null || m_eventIdProperty == null || m_poolClearMethod == null) return false;

			// 回调绑定：窗口内泛型适配方法 MakeGenericMethod 后 CreateDelegate，签名精确匹配。
			// ForEachEvent 的回调已是单参形态（Action<GameEventArgs>，T5 随事件节点去 Sender 收敛）
			var actionOfStringAndHandler = typeof(Action<,>).MakeGenericType(typeof(string), typeof(Action<>).MakeGenericType(m_gameEventArgsType));
			var actionOfGameEventArgs    = typeof(Action<>).MakeGenericType(m_gameEventArgsType);

			var handlerAdapter = GetType().GetMethod(nameof(HandlerEntry), BindingFlags.NonPublic | BindingFlags.Instance)?.MakeGenericMethod(m_gameEventArgsType);
			var eventAdapter   = GetType().GetMethod(nameof(EventEntry),   BindingFlags.NonPublic | BindingFlags.Instance)?.MakeGenericMethod(m_gameEventArgsType);
			if (handlerAdapter == null || eventAdapter == null) return false;

			m_forEachHandlerCallback = Delegate.CreateDelegate(actionOfStringAndHandler, this, handlerAdapter);
			m_forEachEventCallback   = Delegate.CreateDelegate(actionOfGameEventArgs,    this, eventAdapter);

			if (m_forEachHandlerCallback == null || m_forEachEventCallback == null) return false;

			// 绑定后立即重建一次快照，避免首帧展示空数据
			if (!IsReflectionReady()) return false;
			OnRefresh();
			return true;
		}

		/// <summary>
		/// 反射是否就绪：概览、订阅明细、队列与广播统计所需的类型/成员与回调委托全部就绪。
		/// </summary>
		/// <returns>全部就绪返回 true</returns>
		private bool IsReflectionReady()
		{
			return m_moduleType != null
				&& m_gameEventArgsType != null
				&& m_moduleInstance != null
				&& m_eventCountProperty != null
				&& m_eventHandlerCountProperty != null
				&& m_eventIdProperty != null
				&& m_forEachHandlerMethod != null
				&& m_forEachEventMethod != null
				&& m_poolClearMethod != null
				&& m_forEachBroadcastStatMethod != null
				&& m_clearBroadcastStatsMethod != null
				&& m_forEachHandlerCallback != null
				&& m_forEachEventCallback != null;
		}

		/// <summary>
		/// 重置反射缓存（停止运行时调用，避免持有失效的热更实例）
		/// </summary>
		protected override void ResetReflection()
		{
			m_moduleType                 = null;
			m_moduleInstance             = null;
			m_gameEventArgsType          = null;
			m_eventCountProperty         = null;
			m_eventHandlerCountProperty  = null;
			m_eventIdProperty            = null;
			m_forEachHandlerMethod       = null;
			m_forEachEventMethod         = null;
			m_poolClearMethod            = null;
			m_forEachBroadcastStatMethod = null;
			m_clearBroadcastStatsMethod  = null;
			m_forEachHandlerCallback     = null;
			m_forEachEventCallback       = null;

			m_handlerGroups.Clear();
			m_eventRows.Clear();
			m_broadcastRows = null;
			m_buildingGroup = null;
		}

		#endregion
	}
}
#endif

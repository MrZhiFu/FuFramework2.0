#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;

// ReSharper disable once CheckNamespace
namespace FuFramework.RedDot.Editor
{
	/// <summary>
	/// 缓存红点模块和节点的反射成员，供调试面板读取红点树。
	/// </summary>
	public sealed partial class RedDotDebugWindow
	{
		#region 反射缓存

		/// <summary>
		/// RedDotModule 类型
		/// </summary>
		private Type m_moduleType;

		/// <summary>
		/// RedDotModule 实例
		/// </summary>
		private object m_moduleInstance;

		/// <summary>
		/// 获取所有节点的方法
		/// </summary>
		private MethodInfo m_getAllNodesMethod;

		/// <summary>
		/// 获取节点状态的方法
		/// </summary>
		private MethodInfo m_getStateMethod;

		/// <summary>
		/// 标记节点为已读的方法
		/// </summary>
		private MethodInfo m_markReadMethod;

		/// <summary>
		/// 获取子节点的方法
		/// </summary>
		private MethodInfo m_getChildrenMethod;

		/// <summary>
		/// 节点Key属性
		/// </summary>
		private PropertyInfo m_keyProperty;

		/// <summary>
		/// 父节点属性
		/// </summary>
		private PropertyInfo m_parentProperty;

		/// <summary>
		/// 节点的原始计数（自身，不含子节点）
		/// </summary>
		private PropertyInfo m_rawCountProperty;

		/// <summary>
		/// 节点的总计数（自身 + 所有子节点）
		/// </summary>
		private PropertyInfo m_totalCountProperty;

		/// <summary>
		/// 是否是静态节点属性
		/// </summary>
		private PropertyInfo m_isStaticProperty;

		/// <summary>
		/// 节点是否激活属性
		/// </summary>
		private PropertyInfo m_isActiveProperty;

		/// <summary>
		/// 节点是否已读属性
		/// </summary>
		private PropertyInfo m_isReadProperty;

		/// <summary>
		/// 节点脏标记属性
		/// </summary>
		private PropertyInfo m_isDirtyProperty;

		/// <summary>
		/// 子节点聚合逻辑属性
		/// </summary>
		private PropertyInfo m_logicTypeProperty;

		/// <summary>
		/// 节点清理策略属性
		/// </summary>
		private PropertyInfo m_cleanStrategyProperty;

		/// <summary>
		/// 显示模式属性
		/// </summary>
		private PropertyInfo m_displayModeProperty;

		/// <summary>
		/// 计算逻辑属性
		/// </summary>
		private PropertyInfo m_calculatorProperty;

		/// <summary>
		/// 触发重算的事件ID列表属性
		/// </summary>
		private PropertyInfo m_triggerEventsProperty;

		#endregion

		#region 反射

		/// <summary>
		/// 确保反射缓存已初始化
		/// </summary>
		/// <returns>初始化成功返回 true</returns>
		protected override bool EnsureReflection()
		{
			// 短路与最终判定共用 IsReflectionReady：避免类型/实例已取到、成员缺失时被误判为初始化成功。
			if (IsReflectionReady()) return true;

			m_moduleType = HotfixReflection.RedDotModule;
			if (m_moduleType == null) return false;

			m_moduleInstance = HotfixReflection.GetModuleInstance(m_moduleType);
			if (m_moduleInstance == null) return false;

			var nodeType = HotfixReflection.RedDotNode;
			if (nodeType == null) return false;

			var keyType = HotfixReflection.RedDotKey;
			if (keyType == null) return false;

			m_getAllNodesMethod = m_moduleType.GetMethod("GetAllNodes", BindingFlags.Public | BindingFlags.Instance);
			m_getStateMethod    = m_moduleType.GetMethod("GetState",    BindingFlags.Public | BindingFlags.Instance, null, new[] { keyType }, null);
			m_markReadMethod    = m_moduleType.GetMethod("MarkRead",    BindingFlags.Public | BindingFlags.Instance, null, new[] { keyType }, null);

			m_getChildrenMethod = nodeType.GetMethod("GetChildren", BindingFlags.Public | BindingFlags.Instance);

			m_keyProperty           = nodeType.GetProperty("Key",           BindingFlags.Public | BindingFlags.Instance);
			m_parentProperty        = nodeType.GetProperty("Parent",        BindingFlags.Public | BindingFlags.Instance);
			m_rawCountProperty      = nodeType.GetProperty("RawCount",      BindingFlags.Public | BindingFlags.Instance);
			m_totalCountProperty    = nodeType.GetProperty("TotalCount",    BindingFlags.Public | BindingFlags.Instance);
			m_isActiveProperty      = nodeType.GetProperty("IsActive",      BindingFlags.Public | BindingFlags.Instance);
			m_isReadProperty        = nodeType.GetProperty("IsRead",        BindingFlags.Public | BindingFlags.Instance);
			m_isDirtyProperty       = nodeType.GetProperty("IsDirty",       BindingFlags.Public | BindingFlags.Instance);
			m_logicTypeProperty     = nodeType.GetProperty("LogicType",     BindingFlags.Public | BindingFlags.Instance);
			m_cleanStrategyProperty = nodeType.GetProperty("CleanStrategy", BindingFlags.Public | BindingFlags.Instance);
			m_displayModeProperty   = nodeType.GetProperty("DisplayMode",   BindingFlags.Public | BindingFlags.Instance);
			m_calculatorProperty    = nodeType.GetProperty("Calculator",    BindingFlags.Public | BindingFlags.Instance);
			m_triggerEventsProperty = nodeType.GetProperty("TriggerEvents", BindingFlags.Public | BindingFlags.Instance);
			m_isStaticProperty      = nodeType.GetProperty("IsStatic",      BindingFlags.Public | BindingFlags.Instance);

			return IsReflectionReady();
		}

		/// <summary>
		/// 反射是否就绪：节点树、状态读取与行内操作所需的类型/方法/属性全部找到。
		/// </summary>
		/// <returns>全部就绪返回 true</returns>
		private bool IsReflectionReady()
		{
			return m_moduleType != null
				&& m_moduleInstance != null
				&& m_getAllNodesMethod != null
				&& m_getStateMethod != null
				&& m_markReadMethod != null
				&& m_getChildrenMethod != null
				&& m_keyProperty != null
				&& m_parentProperty != null
				&& m_rawCountProperty != null
				&& m_totalCountProperty != null
				&& m_isStaticProperty != null
				&& m_isActiveProperty != null
				&& m_isReadProperty != null
				&& m_isDirtyProperty != null
				&& m_logicTypeProperty != null
				&& m_cleanStrategyProperty != null
				&& m_displayModeProperty != null
				&& m_calculatorProperty != null
				&& m_triggerEventsProperty != null;
		}

		/// <summary>
		/// 重置反射缓存（停止运行时调用，避免持有失效的热更实例）
		/// </summary>
		protected override void ResetReflection()
		{
			m_moduleType            = null;
			m_moduleInstance        = null;
			m_getAllNodesMethod     = null;
			m_getStateMethod        = null;
			m_markReadMethod        = null;
			m_getChildrenMethod     = null;
			m_keyProperty           = null;
			m_parentProperty        = null;
			m_rawCountProperty      = null;
			m_totalCountProperty    = null;
			m_isActiveProperty      = null;
			m_isReadProperty        = null;
			m_isDirtyProperty       = null;
			m_logicTypeProperty     = null;
			m_cleanStrategyProperty = null;
			m_displayModeProperty   = null;
			m_calculatorProperty    = null;
			m_triggerEventsProperty = null;
			m_isStaticProperty      = null;

			m_foldoutStates.Clear();
		}

		/// <summary>
		/// 获取所有节点
		/// </summary>
		/// <returns>所有红点节点列表</returns>
		private List<object> GetAllNodes()
		{
			var nodes = new List<object>();
			var result = InvokeOrLog(m_getAllNodesMethod, m_moduleInstance, null, "读取红点节点失败");
			if (result is IEnumerable<object> enumerable)
			{
				foreach (var node in enumerable)
				{
					nodes.Add(node);
				}
			}
			else if (result is IEnumerable rawEnumerable)
			{
				foreach (var node in rawEnumerable)
				{
					if (node != null) nodes.Add(node);
				}
			}

			return nodes;
		}

		/// <summary>
		/// 获取节点父节点
		/// </summary>
		/// <param name="node">目标节点</param>
		/// <returns>父节点，无父节点时返回 null</returns>
		private object GetParent(object node) => m_parentProperty?.GetValue(node);

		/// <summary>
		/// 获取节点的所有子节点
		/// </summary>
		/// <param name="node">目标节点</param>
		/// <returns>子节点集合</returns>
		private List<object> GetChildren(object node)
		{
			var children = new List<object>();
			var value    = InvokeOrLog(m_getChildrenMethod, node, null, "读取红点子节点失败");
			if (value is IEnumerable<object> enumerable)
			{
				foreach (var child in enumerable)
				{
					children.Add(child);
				}
			}
			else if (value is IEnumerable rawEnumerable)
			{
				foreach (var child in rawEnumerable)
				{
					if (child != null) children.Add(child);
				}
			}

			return children;
		}

		/// <summary>
		/// 获取节点的 Key 字符串
		/// </summary>
		/// <param name="node">目标节点</param>
		/// <returns>Key 字符串，无法获取时返回 &lt;null&gt;</returns>
		private string GetKeyString(object node)
		{
			var key = m_keyProperty?.GetValue(node);
			return key?.ToString() ?? "<null>";
		}

		#endregion
	}
}
#endif

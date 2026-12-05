#if UNITY_EDITOR
using System;
using System.Reflection;
using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;

// ReSharper disable once CheckNamespace
namespace FuFramework.Config.Editor
{
	/// <summary>
	/// 配置调试面板的反射缓存分部类。
	/// 职责：ConfigModule 反射缓存字段、反射初始化（EnsureReflection）与缓存重置（ResetReflection），
	/// 与主体绘制分部类（ConfigModuleWindow.cs）分离。
	/// </summary>
	public sealed partial class ConfigModuleWindow
	{
		#region 反射缓存

		/// <summary>
		/// ConfigModule 类型
		/// </summary>
		private Type m_configModuleType;

		/// <summary>
		/// ConfigModule 实例
		/// </summary>
		private object m_moduleInstance;

		/// <summary>
		/// ConfigModule.Count 属性
		/// </summary>
		private PropertyInfo m_moduleCountProperty;

		/// <summary>
		/// ConfigModule.CfgNames 属性
		/// </summary>
		private PropertyInfo m_cfgNamesProperty;

		/// <summary>
		/// ConfigModule.GetConfig(string) 方法
		/// </summary>
		private MethodInfo m_getConfigMethod;

		#endregion

		#region 反射

		/// <summary>
		/// 确保反射缓存已初始化
		/// </summary>
		/// <returns>初始化成功返回 true</returns>
		protected override bool EnsureReflection()
		{
			// 短路与最终判定共用 IsReflectionReady：避免实例已取到、成员缺失时被误判为初始化成功。
			if (IsReflectionReady()) return true;

			m_configModuleType = HotfixReflection.ConfigModule;
			if (m_configModuleType == null) return false;

			m_moduleInstance = HotfixReflection.GetModuleInstance(m_configModuleType);
			if (m_moduleInstance == null) return false;

			m_moduleCountProperty = m_configModuleType.GetProperty("Count", BindingFlags.Public | BindingFlags.Instance);
			m_cfgNamesProperty    = m_configModuleType.GetProperty("CfgNames", BindingFlags.Public | BindingFlags.Instance);
			m_getConfigMethod     = m_configModuleType.GetMethod("GetConfig", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(string) }, null);

			return IsReflectionReady();
		}

		/// <summary>
		/// 反射是否就绪：概览与配置表列表所需的实例/成员全部找到。
		/// </summary>
		/// <returns>全部就绪返回 true</returns>
		private bool IsReflectionReady()
		{
			return m_moduleInstance != null
				&& m_moduleCountProperty != null
				&& m_cfgNamesProperty != null
				&& m_getConfigMethod != null;
		}

		/// <summary>
		/// 重置反射缓存与展示缓存（停止运行时调用，避免持有失效的热更实例）
		/// </summary>
		protected override void ResetReflection()
		{
			m_configModuleType    = null;
			m_moduleInstance      = null;
			m_moduleCountProperty = null;
			m_cfgNamesProperty    = null;
			m_getConfigMethod     = null;
			m_tableFoldoutStates.Clear();
			m_rowsCache.Clear();
			m_rowSearchFilters.Clear();
			m_rowFoldoutStates.Clear();
			m_fieldOriginalValues.Clear();
			m_writeFailTimes.Clear();
			m_fieldEditText.Clear();
		}

		#endregion
	}
}
#endif

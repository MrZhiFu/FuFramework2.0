#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using AOT.Framework.Core.Log;
using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;

// ReSharper disable once CheckNamespace
namespace FuFramework.Web.Editor
{
	/// <summary>
	/// Web 调试面板的反射缓存与调用分部类。
	/// 职责：Hotfix 类型/成员反射缓存（EnsureReflection/ResetReflection）与模块调用。
	/// </summary>
	public partial class WebModuleWindow
	{
		#region 反射缓存

		/// <summary>
		/// WebModule 类型
		/// </summary>
		private Type m_moduleType;

		/// <summary>
		/// WebModuleDebugInfo 类型
		/// </summary>
		private Type m_debugInfoType;

		/// <summary>
		/// WebLiveRequestInfo 类型
		/// </summary>
		private Type m_liveInfoType;

		/// <summary>
		/// WebLogEntry 类型
		/// </summary>
		private Type m_logEntryType;

		/// <summary>
		/// WebJsonDataBase 类型（实时报文 Header/Form）
		/// </summary>
		private Type m_jsonDataBaseType;

		/// <summary>
		/// WebPbData 类型（实时报文字节数）
		/// </summary>
		private Type m_pbDataType;

		/// <summary>
		/// WebModule 实例
		/// </summary>
		private object m_moduleInstance;

		/// <summary>
		/// WebModule.Timeout 属性
		/// </summary>
		private PropertyInfo m_timeoutProperty;

		/// <summary>
		/// WebModule.MaxConnectionPerServer 属性
		/// </summary>
		private PropertyInfo m_maxConnProperty;

		/// <summary>
		/// WebModule.GetDebugSnapshot 方法
		/// </summary>
		private MethodInfo m_getSnapshotMethod;

		/// <summary>
		/// WebModule.GetCurrentRequests 方法
		/// </summary>
		private MethodInfo m_getCurrentRequestsMethod;

		/// <summary>
		/// WebModule.GetRecentLogs 方法
		/// </summary>
		private MethodInfo m_getRecentLogsMethod;

		/// <summary>
		/// 最近一次刷新拉取的调试快照（装箱对象；OnRefresh 节拍重建，同帧各 GUI 事件复用）
		/// </summary>
		private object m_debugInfo;

		/// <summary>
		/// 最近一次刷新拉取的实时请求列表（OnRefresh 节拍重建，同帧各 GUI 事件复用，保证布局序列一致）
		/// </summary>
		private List<object> m_liveInfos;

		/// <summary>
		/// 最近一次刷新拉取的最近请求记录列表（OnRefresh 节拍重建，同帧各 GUI 事件复用，保证布局序列一致）
		/// </summary>
		private List<object> m_logInfos;

		/// <summary>
		/// WebModule.ClearDebugHistory 方法
		/// </summary>
		private MethodInfo m_clearDebugHistoryMethod;

		/// <summary>
		/// WebModule.CancelAllPendingForDebug 方法
		/// </summary>
		private MethodInfo m_cancelAllPendingMethod;

		/// <summary>
		/// WebModule.SendDebugRequest 方法
		/// </summary>
		private MethodInfo m_sendDebugRequestMethod;

		/// <summary>
		/// WebModule.ClearDebugManualResult 方法
		/// </summary>
		private MethodInfo m_clearManualResultMethod;

		/// <summary>
		/// WebModule.SetDebugRecording 方法
		/// </summary>
		private MethodInfo m_setDebugRecordingMethod;

		/// <summary>
		/// WebModule.DebugManualRunning 属性
		/// </summary>
		private PropertyInfo m_manualRunningProperty;

		/// <summary>
		/// WebModule.DebugManualStatus 属性
		/// </summary>
		private PropertyInfo m_manualStatusProperty;

		/// <summary>
		/// WebModule.DebugManualMessage 属性
		/// </summary>
		private PropertyInfo m_manualMessageProperty;

		/// <summary>
		/// WebJsonDataBase.Header 属性
		/// </summary>
		private PropertyInfo m_jsonHeaderProperty;

		/// <summary>
		/// WebJsonDataBase.Form 属性
		/// </summary>
		private PropertyInfo m_jsonFormProperty;

		/// <summary>
		/// WebPbData.m_SendData 字段（public readonly byte[]）
		/// </summary>
		private FieldInfo m_pbSendDataField;

		/// <summary>
		/// WebModuleDebugInfo 各属性缓存
		/// </summary>
		private Dictionary<string, PropertyInfo> m_debugInfoProps;

		/// <summary>
		/// WebLiveRequestInfo 各属性缓存
		/// </summary>
		private Dictionary<string, PropertyInfo> m_liveInfoProps;

		/// <summary>
		/// WebLogEntry 各属性缓存
		/// </summary>
		private Dictionary<string, PropertyInfo> m_logEntryProps;

		#endregion

		#region 反射查询与调用

		/// <summary>
		/// 确保反射缓存已初始化（基类每次 GUI 事件调用，内部幂等短路）
		/// </summary>
		/// <returns>初始化成功返回 true</returns>
		protected override bool EnsureReflection()
		{
			// 短路与最终判定共用 IsReflectionReady：避免实例已取到、关键成员缺失时被误判为初始化成功。
			if (IsReflectionReady()) return true;

			m_moduleType = HotfixReflection.WebModule;
			if (m_moduleType == null) return false;

			m_debugInfoType = HotfixReflection.WebModuleDebugInfo;
			if (m_debugInfoType == null) return false;

			m_liveInfoType = HotfixReflection.WebLiveRequestInfo;
			if (m_liveInfoType == null) return false;

			m_logEntryType = HotfixReflection.WebLogEntry;
			if (m_logEntryType == null) return false;

			m_jsonDataBaseType = HotfixReflection.WebJsonDataBase;
			m_pbDataType       = HotfixReflection.WebPbData;

			// WebModule 实例经 ModuleManager.GetModule<WebModule>() 获取
			m_moduleInstance = HotfixReflection.GetModuleInstance(m_moduleType);
			if (m_moduleInstance == null) return false;

			// WebModule 成员
			m_timeoutProperty          = m_moduleType.GetProperty("Timeout",                BindingFlags.Public | BindingFlags.Instance);
			m_maxConnProperty          = m_moduleType.GetProperty("MaxConnectionPerServer", BindingFlags.Public | BindingFlags.Instance);
			m_getSnapshotMethod        = m_moduleType.GetMethod("GetDebugSnapshot",         BindingFlags.Public | BindingFlags.Instance);
			m_getCurrentRequestsMethod = m_moduleType.GetMethod("GetCurrentRequests",       BindingFlags.Public | BindingFlags.Instance);
			m_getRecentLogsMethod      = m_moduleType.GetMethod("GetRecentLogs",            BindingFlags.Public | BindingFlags.Instance);
			m_clearDebugHistoryMethod  = m_moduleType.GetMethod("ClearDebugHistory",        BindingFlags.Public | BindingFlags.Instance);
			m_cancelAllPendingMethod   = m_moduleType.GetMethod("CancelAllPendingForDebug", BindingFlags.Public | BindingFlags.Instance);
			m_sendDebugRequestMethod   = m_moduleType.GetMethod("SendDebugRequest",         BindingFlags.Public | BindingFlags.Instance);
			m_clearManualResultMethod  = m_moduleType.GetMethod("ClearDebugManualResult",   BindingFlags.Public | BindingFlags.Instance);
			m_setDebugRecordingMethod  = m_moduleType.GetMethod("SetDebugRecording",        BindingFlags.Public | BindingFlags.Instance);
			m_manualRunningProperty    = m_moduleType.GetProperty("DebugManualRunning", BindingFlags.Public     | BindingFlags.Instance);
			m_manualStatusProperty     = m_moduleType.GetProperty("DebugManualStatus",  BindingFlags.Public     | BindingFlags.Instance);
			m_manualMessageProperty    = m_moduleType.GetProperty("DebugManualMessage", BindingFlags.Public     | BindingFlags.Instance);

			// 结构体属性缓存
			m_debugInfoProps = BuildPropCache(m_debugInfoType);
			m_liveInfoProps  = BuildPropCache(m_liveInfoType);
			m_logEntryProps  = BuildPropCache(m_logEntryType);

			// 报文成员（可能为 null，扩展失败则无法展开报文）
			m_jsonHeaderProperty = m_jsonDataBaseType?.GetProperty("Header", BindingFlags.Public | BindingFlags.Instance);
			m_jsonFormProperty   = m_jsonDataBaseType?.GetProperty("Form",   BindingFlags.Public | BindingFlags.Instance);
			m_pbSendDataField    = m_pbDataType?.GetField("m_SendData", BindingFlags.Public | BindingFlags.Instance);

			return IsReflectionReady();
		}

		/// <summary>
		/// 反射是否就绪：概览、实时请求、最近记录与手动请求所需的类型/成员全部找到。
		/// 报文扩展（WebJsonDataBase/WebPbData 及其成员）缺失只影响报文展开，保持可选。
		/// </summary>
		/// <returns>全部就绪返回 true</returns>
		private bool IsReflectionReady()
		{
			return m_moduleType != null
				&& m_debugInfoType != null
				&& m_liveInfoType != null
				&& m_logEntryType != null
				&& m_moduleInstance != null
				&& m_timeoutProperty != null
				&& m_maxConnProperty != null
				&& m_getSnapshotMethod != null
				&& m_getCurrentRequestsMethod != null
				&& m_getRecentLogsMethod != null
				&& m_clearDebugHistoryMethod != null
				&& m_cancelAllPendingMethod != null
				&& m_sendDebugRequestMethod != null
				&& m_clearManualResultMethod != null
				&& m_setDebugRecordingMethod != null
				&& m_manualRunningProperty != null
				&& m_manualStatusProperty != null
				&& m_manualMessageProperty != null
				&& m_debugInfoProps != null
				&& m_liveInfoProps != null
				&& m_logEntryProps != null;
		}

		/// <summary>
		/// 构建类型的公共实例属性缓存
		/// </summary>
		/// <param name="type">类型</param>
		/// <returns>属性名到属性的缓存</returns>
		private static Dictionary<string, PropertyInfo> BuildPropCache(Type type)
		{
			var props = new Dictionary<string, PropertyInfo>();
			foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
			{
				props[prop.Name] = prop;
			}

			return props;
		}

		/// <summary>
		/// 重置反射缓存（基类在 Play→非 Play 跳变时调用，避免持有失效的热更实例）
		/// </summary>
		protected override void ResetReflection()
		{
			m_moduleType               = null;
			m_debugInfoType            = null;
			m_liveInfoType             = null;
			m_logEntryType             = null;
			m_jsonDataBaseType         = null;
			m_pbDataType               = null;
			m_moduleInstance           = null;
			m_timeoutProperty          = null;
			m_maxConnProperty          = null;
			m_getSnapshotMethod        = null;
			m_getCurrentRequestsMethod = null;
			m_getRecentLogsMethod      = null;
			m_debugInfo                = null; // 快照持有装箱热更对象，随反射一并释放
			m_liveInfos                = null;
			m_logInfos                 = null;
			m_clearDebugHistoryMethod  = null;
			m_cancelAllPendingMethod   = null;
			m_sendDebugRequestMethod   = null;
			m_clearManualResultMethod  = null;
			m_setDebugRecordingMethod  = null;
			m_manualRunningProperty    = null;
			m_manualStatusProperty     = null;
			m_manualMessageProperty    = null;
			m_jsonHeaderProperty       = null;
			m_jsonFormProperty         = null;
			m_pbSendDataField          = null;
			m_debugInfoProps           = null;
			m_liveInfoProps            = null;
			m_logEntryProps            = null;
			m_lastStat                 = default;
			m_liveFoldoutStates.Clear();
			m_logFoldoutStates.Clear();
		}

		/// <summary>
		/// 获取调试快照（装箱对象）
		/// </summary>
		/// <returns>调试快照对象，失败返回 null</returns>
		private object GetDebugSnapshot()
		{
			return InvokeOrLog(m_getSnapshotMethod, m_moduleInstance, null, "拉取 Web 调试快照失败");
		}

		/// <summary>
		/// 拉取全部实时请求（装箱列表）。仅供 <see cref="OnRefresh"/> 调用——快照每节拍重建一次，
		/// 同帧 Layout 与 Repaint 两个 GUI 事件复用同一份数据，保证布局序列一致
		/// </summary>
		/// <returns>实时请求列表</returns>
		private List<object> FetchAllLiveInfos()
		{
			var list   = new List<object>();
			var result = InvokeOrLog(m_getCurrentRequestsMethod, m_moduleInstance, null, "拉取 Web 实时请求失败") as IEnumerable;
			if (result == null) return list;

			foreach (var item in result)
			{
				if (item != null) list.Add(item);
			}

			return list;
		}

		/// <summary>
		/// 拉取全部最近请求记录（装箱列表）。仅供 <see cref="OnRefresh"/> 调用，快照策略同 <see cref="FetchAllLiveInfos"/>。
		/// </summary>
		/// <returns>记录列表</returns>
		private List<object> FetchAllLogInfos()
		{
			var list   = new List<object>();
			var result = InvokeOrLog(m_getRecentLogsMethod, m_moduleInstance, null, "拉取 Web 最近请求记录失败") as IEnumerable;
			if (result == null) return list;

			foreach (var item in result)
			{
				if (item != null) list.Add(item);
			}

			return list;
		}

		/// <summary>
		/// 安全调用返回 void 的方法并捕获异常
		/// </summary>
		/// <param name="method">方法</param>
		/// <param name="failMessage">失败日志前缀</param>
		private void TryInvoke(MethodInfo method, string failMessage)
		{
			if (method == null || m_moduleInstance == null) return;

			try
			{
				method.Invoke(m_moduleInstance, null);
			}
			catch (Exception e)
			{
				FuLogger.LogError($"{failMessage}，异常为“{e.InnerException?.Message ?? e.Message}”.");
			}
		}

		/// <summary>
		/// 应用模块调试记录开关（面板打开 true / 关闭 false），停止运行瞬间的失效调用静默忽略
		/// </summary>
		/// <param name="enabled">是否开启</param>
		private void ApplyDebugRecording(bool enabled)
		{
			if (m_moduleInstance == null || m_setDebugRecordingMethod == null) return;

			try
			{
				m_setDebugRecordingMethod.Invoke(m_moduleInstance, new object[] { enabled });
			}
			catch
			{
				// 忽略：Play 停止/域重载瞬间模块实例可能已失效
			}
		}

		#endregion
	}
}
#endif

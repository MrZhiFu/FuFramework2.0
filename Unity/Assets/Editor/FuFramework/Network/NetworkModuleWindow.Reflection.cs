#if UNITY_EDITOR
using System;
using System.Reflection;
using DebugWindowBase  = FuFramework.Core.Editor.DebugWindowBase;
using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;

// ReSharper disable once CheckNamespace
namespace FuFramework.Network.Editor
{
	/// <summary>
	/// 网络调试面板的反射缓存分部类：缓存 Hotfix 侧 NetworkDebug 静态成员与 NetworkMessageRecord 实例成员
	/// （EnsureReflection/ResetReflection），与主体（NetworkModuleWindow.cs）和绘制（NetworkModuleWindow.Draw.cs）分离。
	/// </summary>
	public sealed partial class NetworkModuleWindow
	{
		#region 反射缓存

		/// <summary>
		/// NetworkDebug 类型（静态采集器）
		/// </summary>
		private System.Type m_debugType;

		/// <summary>
		/// NetworkMessageRecord 类型（记录条目）
		/// </summary>
		private System.Type m_recordType;

		// NetworkDebug 静态成员
		private PropertyInfo m_enabledProperty;
		private MethodInfo   m_setEnabledMethod;
		private PropertyInfo m_isPausedProperty;
		private MethodInfo   m_getSnapshotMethod;
		private MethodInfo   m_clearMethod;
		private MethodInfo   m_resendMethod;
		private MethodInfo   m_triggerDisconnectMethod;
		private MethodInfo   m_getConnectionStateMethod;

		/// <summary>
		/// NetworkModule 类型（触发断线入口的宿主；实例经 GetModule 获取）
		/// </summary>
		private System.Type m_moduleType;

		// NetworkMessageRecord 实例成员（面板读取显示）
		private PropertyInfo m_recSeqProperty;
		private PropertyInfo m_recKindProperty;
		private PropertyInfo m_recTimeUtcProperty;
		private PropertyInfo m_recUniqueIdProperty;
		private PropertyInfo m_recMessageIdProperty;
		private PropertyInfo m_recMessageNameProperty;
		private PropertyInfo m_recStatusProperty;
		private PropertyInfo m_recElapsedMsProperty;
		private PropertyInfo m_recBodySizeProperty;
		private PropertyInfo m_recBodyBytesProperty;
		private PropertyInfo m_recBodyTruncatedProperty;
		private PropertyInfo m_recJsonSnapshotProperty;

		#endregion

		#region 反射

		/// <summary>
		/// 确保反射缓存已初始化
		/// </summary>
		/// <returns>初始化成功返回 true</returns>
		protected override bool EnsureReflection()
		{
			// 短路条件与最终判定共用 IsReflectionReady：只设了类型标记但关键成员缺失时，
			// 下一帧不能把「部分成功」误判为成功，必须重新查找。
			if (IsReflectionReady()) return true;

			m_debugType = HotfixReflection.NetworkDebug;
			if (m_debugType == null) return false;

			// NetworkMessageRecord 全名统一登记在 HotfixReflection，窗口内不写死类型全名
			m_recordType = HotfixReflection.NetworkMessageRecord;
			if (m_recordType == null) return false;

			const BindingFlags StaticFlags = BindingFlags.Public | BindingFlags.Static;
			const BindingFlags InstanceFlags = BindingFlags.Public | BindingFlags.Instance;

			// NetworkDebug 静态成员
			m_enabledProperty        = m_debugType.GetProperty("Enabled", StaticFlags);
			m_setEnabledMethod       = m_debugType.GetMethod("SetEnabled", StaticFlags);
			m_isPausedProperty       = m_debugType.GetProperty("IsPaused", StaticFlags);
			m_getSnapshotMethod      = m_debugType.GetMethod("GetSnapshot", StaticFlags);
			m_clearMethod            = m_debugType.GetMethod("Clear", StaticFlags);
			m_resendMethod           = m_debugType.GetMethod("Resend", StaticFlags);

			// GetConnectionStateForDebug 与触发断线都在 NetworkModule（调试分部）上：经 GetModule 取实例后调 internal 方法
			// （注意宿主是 m_moduleType 而非 m_debugType——此前写在 NetworkDebug 上导致 GetMethod 恒 null）
			m_moduleType               = HotfixReflection.NetworkModule;
			m_triggerDisconnectMethod  = m_moduleType?.GetMethod("TriggerDisconnectForDebug", BindingFlags.NonPublic | BindingFlags.Instance);
			m_getConnectionStateMethod = m_moduleType?.GetMethod("GetConnectionStateForDebug", BindingFlags.NonPublic | BindingFlags.Instance);

			// NetworkMessageRecord 实例成员
			m_recSeqProperty           = m_recordType.GetProperty("Seq", InstanceFlags);
			m_recKindProperty          = m_recordType.GetProperty("Kind", InstanceFlags);
			m_recTimeUtcProperty       = m_recordType.GetProperty("TimeUtc", InstanceFlags);
			m_recUniqueIdProperty      = m_recordType.GetProperty("UniqueId", InstanceFlags);
			m_recMessageIdProperty     = m_recordType.GetProperty("MessageId", InstanceFlags);
			m_recMessageNameProperty   = m_recordType.GetProperty("MessageName", InstanceFlags);
			m_recStatusProperty        = m_recordType.GetProperty("Status", InstanceFlags);
			m_recElapsedMsProperty     = m_recordType.GetProperty("ElapsedMs", InstanceFlags);
			m_recBodySizeProperty      = m_recordType.GetProperty("BodySize", InstanceFlags);
			m_recBodyBytesProperty     = m_recordType.GetProperty("BodyBytes", InstanceFlags);
			m_recBodyTruncatedProperty = m_recordType.GetProperty("BodyTruncated", InstanceFlags);
			m_recJsonSnapshotProperty  = m_recordType.GetProperty("JsonSnapshot", InstanceFlags);

			return IsReflectionReady();
		}

		/// <summary>
		/// 反射是否就绪：主视图（消息列表/录制开关/清空）所需的类型与成员全部找到。
		/// 重发、触发断线、连接状态属可选操作，缺失时由调用点自行兜底，不计入就绪判定。
		/// </summary>
		/// <returns>全部就绪返回 true</returns>
		private bool IsReflectionReady()
		{
			return m_debugType != null
				&& m_moduleType != null
				&& m_setEnabledMethod != null
				&& m_isPausedProperty != null
				&& m_getSnapshotMethod != null
				&& m_clearMethod != null
				&& m_recSeqProperty != null
				&& m_recKindProperty != null
				&& m_recTimeUtcProperty != null
				&& m_recUniqueIdProperty != null
				&& m_recMessageIdProperty != null
				&& m_recMessageNameProperty != null
				&& m_recStatusProperty != null
				&& m_recElapsedMsProperty != null
				&& m_recBodySizeProperty != null
				&& m_recBodyBytesProperty != null
				&& m_recBodyTruncatedProperty != null
				&& m_recJsonSnapshotProperty != null;
		}

		/// <summary>
		/// 重置反射缓存（停止运行时调用，避免持有失效的热更实例）
		/// </summary>
		protected override void ResetReflection()
		{
			m_debugType               = null;
			m_recordType                = null;
			m_enabledProperty           = null;
			m_setEnabledMethod          = null;
			m_isPausedProperty          = null;
			m_getSnapshotMethod         = null;
			m_clearMethod               = null;
			m_resendMethod              = null;
			m_triggerDisconnectMethod   = null;
			m_getConnectionStateMethod  = null;
			m_moduleType                = null;
			m_recSeqProperty            = null;
			m_recKindProperty           = null;
			m_recTimeUtcProperty        = null;
			m_recUniqueIdProperty       = null;
			m_recMessageIdProperty      = null;
			m_recMessageNameProperty    = null;
			m_recStatusProperty         = null;
			m_recElapsedMsProperty      = null;
			m_recBodySizeProperty       = null;
			m_recBodyBytesProperty      = null;
			m_recBodyTruncatedProperty  = null;
			m_recJsonSnapshotProperty   = null;
			m_cachedRecords             = Array.Empty<object>();
			m_displayRecords.Clear();
		}

		#endregion
	}
}
#endif

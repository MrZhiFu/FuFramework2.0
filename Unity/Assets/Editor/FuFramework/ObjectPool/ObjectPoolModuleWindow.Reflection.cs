#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;

// ReSharper disable once CheckNamespace
namespace FuFramework.ObjectPool.Editor
{
	/// <summary>
	/// 对象池调试面板——反射缓存与反射访问辅助。
	/// </summary>
	public sealed partial class ObjectPoolModuleWindow
	{
		#region 反射缓存

		/// <summary>
		/// ObjectPoolModule 类型
		/// </summary>
		private Type m_objectPoolModuleType;

		/// <summary>
		/// ObjectPoolBase 类型
		/// </summary>
		private Type m_objectPoolBaseType;

		/// <summary>
		/// ObjectInfo 类型
		/// </summary>
		private Type m_objectInfoType;

		/// <summary>
		/// ObjectPoolModule 实例
		/// </summary>
		private object m_moduleInstance;

		/// <summary>
		/// ObjectPoolModule.Count 属性
		/// </summary>
		private PropertyInfo m_moduleCountProperty;

		/// <summary>
		/// ObjectPoolModule.GetAllObjectPools(bool) 方法
		/// </summary>
		private MethodInfo m_getAllObjectPoolsMethod;

		/// <summary>
		/// ObjectPoolModule.DisposeAllUnused 方法
		/// </summary>
		private MethodInfo m_moduleDisposeAllUnusedMethod;

		/// <summary>
		/// ObjectPoolModule.DisposeOverCapacity 方法
		/// </summary>
		private MethodInfo m_moduleDisposeOverCapacityMethod;

		/// <summary>
		/// 对象池名称属性
		/// </summary>
		private PropertyInfo m_poolNameProperty;

		/// <summary>
		/// 对象池对象类型属性
		/// </summary>
		private PropertyInfo m_poolObjectTypeProperty;

		/// <summary>
		/// 对象池数量属性
		/// </summary>
		private PropertyInfo m_poolCountProperty;

		/// <summary>
		/// 对象池可释放数量属性
		/// </summary>
		private PropertyInfo m_poolCanDisposeCountProperty;

		/// <summary>
		/// 对象池是否允许获取使用中对象属性
		/// </summary>
		private PropertyInfo m_poolAllowSpawnInUseProperty;

		/// <summary>
		/// 对象池自动销毁检查间隔属性
		/// </summary>
		private PropertyInfo m_poolAutoDisposeCheckIntervalProperty;

		/// <summary>
		/// 对象池容量属性
		/// </summary>
		private PropertyInfo m_poolCapacityProperty;

		/// <summary>
		/// 对象池过期时间属性
		/// </summary>
		private PropertyInfo m_poolExpireTimeAfterIdleProperty;

		/// <summary>
		/// 对象池优先级属性
		/// </summary>
		private PropertyInfo m_poolPriorityProperty;

		/// <summary>
		/// 对象池释放全部未使用对象方法
		/// </summary>
		private MethodInfo m_poolDisposeAllUnusedMethod;

		/// <summary>
		/// 对象池释放超容量对象方法
		/// </summary>
		private MethodInfo m_poolDisposeOverCapacityMethod;

		/// <summary>
		/// 对象池获取所有对象信息方法
		/// </summary>
		private MethodInfo m_poolGetAllObjectInfosMethod;

		/// <summary>
		/// 对象名称属性
		/// </summary>
		private PropertyInfo m_infoNameProperty;

		/// <summary>
		/// 对象目标真实对象属性
		/// </summary>
		private PropertyInfo m_infoTargetProperty;

		/// <summary>
		/// 对象是否锁定属性
		/// </summary>
		private PropertyInfo m_infoLockedProperty;

		/// <summary>
		/// 对象自定义可销毁标记属性
		/// </summary>
		private PropertyInfo m_infoCustomCanDisposeFlagProperty;

		/// <summary>
		/// 对象优先级属性
		/// </summary>
		private PropertyInfo m_infoPriorityProperty;

		/// <summary>
		/// 对象上次使用时间（单调时钟秒数）属性
		/// </summary>
		private PropertyInfo m_infoLastUseTimeProperty;

		/// <summary>
		/// 对象获取计数属性
		/// </summary>
		private PropertyInfo m_infoSpawnCountProperty;

		/// <summary>
		/// 对象是否使用中属性
		/// </summary>
		private PropertyInfo m_infoIsInUseProperty;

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

			m_objectPoolModuleType = HotfixReflection.ObjectPoolModule;
			if (m_objectPoolModuleType == null) return false;

			m_objectPoolBaseType = HotfixReflection.ObjectPoolBase;
			if (m_objectPoolBaseType == null) return false;

			m_objectInfoType = HotfixReflection.ObjectInfo;
			if (m_objectInfoType == null) return false;

			// ObjectPoolModule 没有静态 Instance，通过 ModuleManager.GetModule<T>() 泛型方法获取热更实例
			m_moduleInstance = HotfixReflection.GetModuleInstance(m_objectPoolModuleType);
			if (m_moduleInstance == null) return false;

			// ObjectPoolModule 成员
			m_moduleCountProperty             = m_objectPoolModuleType.GetProperty("Count", BindingFlags.Public             | BindingFlags.Instance);
			m_getAllObjectPoolsMethod         = m_objectPoolModuleType.GetMethod("GetAllObjectPools",   BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(bool) }, null);
			m_moduleDisposeAllUnusedMethod    = m_objectPoolModuleType.GetMethod("DisposeAllUnused",    BindingFlags.Public | BindingFlags.Instance);
			m_moduleDisposeOverCapacityMethod = m_objectPoolModuleType.GetMethod("DisposeOverCapacity", BindingFlags.Public | BindingFlags.Instance);

			// ObjectPoolBase 成员
			m_poolNameProperty                     = m_objectPoolBaseType.GetProperty("Name",                     BindingFlags.Public | BindingFlags.Instance);
			m_poolObjectTypeProperty               = m_objectPoolBaseType.GetProperty("ObjectType",               BindingFlags.Public | BindingFlags.Instance);
			m_poolCountProperty                    = m_objectPoolBaseType.GetProperty("Count",                    BindingFlags.Public | BindingFlags.Instance);
			m_poolCanDisposeCountProperty          = m_objectPoolBaseType.GetProperty("CanDisposeCount",          BindingFlags.Public | BindingFlags.Instance);
			m_poolAllowSpawnInUseProperty          = m_objectPoolBaseType.GetProperty("AllowSpawnInUse",          BindingFlags.Public | BindingFlags.Instance);
			m_poolAutoDisposeCheckIntervalProperty = m_objectPoolBaseType.GetProperty("AutoDisposeCheckInterval", BindingFlags.Public | BindingFlags.Instance);
			m_poolCapacityProperty                 = m_objectPoolBaseType.GetProperty("Capacity",                 BindingFlags.Public | BindingFlags.Instance);
			m_poolExpireTimeAfterIdleProperty      = m_objectPoolBaseType.GetProperty("ExpireTimeAfterIdle",     BindingFlags.Public | BindingFlags.Instance);
			m_poolPriorityProperty                 = m_objectPoolBaseType.GetProperty("Priority",                 BindingFlags.Public | BindingFlags.Instance);
			m_poolDisposeAllUnusedMethod           = m_objectPoolBaseType.GetMethod("DisposeAllUnused",    BindingFlags.Public        | BindingFlags.Instance);
			m_poolDisposeOverCapacityMethod        = m_objectPoolBaseType.GetMethod("DisposeOverCapacity", BindingFlags.Public        | BindingFlags.Instance);
			m_poolGetAllObjectInfosMethod          = m_objectPoolBaseType.GetMethod("GetAllObjectInfos",   BindingFlags.Public        | BindingFlags.Instance);

			// ObjectInfo 成员
			m_infoNameProperty                 = m_objectInfoType.GetProperty("Name",                 BindingFlags.Public | BindingFlags.Instance);
			m_infoTargetProperty               = m_objectInfoType.GetProperty("Target",               BindingFlags.Public | BindingFlags.Instance);
			m_infoLockedProperty               = m_objectInfoType.GetProperty("Locked",               BindingFlags.Public | BindingFlags.Instance);
			m_infoCustomCanDisposeFlagProperty = m_objectInfoType.GetProperty("CustomCanDisposeFlag", BindingFlags.Public | BindingFlags.Instance);
			m_infoPriorityProperty             = m_objectInfoType.GetProperty("Priority",             BindingFlags.Public | BindingFlags.Instance);
			m_infoLastUseTimeProperty          = m_objectInfoType.GetProperty("LastUseTime",          BindingFlags.Public | BindingFlags.Instance);
			m_infoSpawnCountProperty           = m_objectInfoType.GetProperty("SpawnCount",           BindingFlags.Public | BindingFlags.Instance);
			m_infoIsInUseProperty              = m_objectInfoType.GetProperty("IsInUse",              BindingFlags.Public | BindingFlags.Instance);

			return IsReflectionReady();
		}

		/// <summary>
		/// 反射是否就绪：模块概览、对象池列表、对象信息与释放操作所需的类型/方法/属性全部找到。
		/// </summary>
		/// <returns>全部就绪返回 true</returns>
		private bool IsReflectionReady()
		{
			return m_objectPoolModuleType != null
				&& m_objectPoolBaseType != null
				&& m_objectInfoType != null
				&& m_moduleInstance != null
				&& m_moduleCountProperty != null
				&& m_getAllObjectPoolsMethod != null
				&& m_moduleDisposeAllUnusedMethod != null
				&& m_moduleDisposeOverCapacityMethod != null
				&& m_poolNameProperty != null
				&& m_poolObjectTypeProperty != null
				&& m_poolCountProperty != null
				&& m_poolCanDisposeCountProperty != null
				&& m_poolAllowSpawnInUseProperty != null
				&& m_poolAutoDisposeCheckIntervalProperty != null
				&& m_poolCapacityProperty != null
				&& m_poolExpireTimeAfterIdleProperty != null
				&& m_poolPriorityProperty != null
				&& m_poolDisposeAllUnusedMethod != null
				&& m_poolDisposeOverCapacityMethod != null
				&& m_poolGetAllObjectInfosMethod != null
				&& m_infoNameProperty != null
				&& m_infoTargetProperty != null
				&& m_infoLockedProperty != null
				&& m_infoCustomCanDisposeFlagProperty != null
				&& m_infoPriorityProperty != null
				&& m_infoLastUseTimeProperty != null
				&& m_infoSpawnCountProperty != null
				&& m_infoIsInUseProperty != null;
		}

		/// <summary>
		/// 重置反射缓存（停止运行时调用，避免持有失效的热更实例）
		/// </summary>
		protected override void ResetReflection()
		{
			m_objectPoolModuleType                 = null;
			m_objectPoolBaseType                   = null;
			m_objectInfoType                       = null;
			m_moduleInstance                       = null;
			m_moduleCountProperty                  = null;
			m_getAllObjectPoolsMethod              = null;
			m_moduleDisposeAllUnusedMethod         = null;
			m_moduleDisposeOverCapacityMethod      = null;
			m_poolNameProperty                     = null;
			m_poolObjectTypeProperty               = null;
			m_poolCountProperty                    = null;
			m_poolCanDisposeCountProperty          = null;
			m_poolAllowSpawnInUseProperty          = null;
			m_poolAutoDisposeCheckIntervalProperty = null;
			m_poolCapacityProperty                 = null;
			m_poolExpireTimeAfterIdleProperty      = null;
			m_poolPriorityProperty                 = null;
			m_poolDisposeAllUnusedMethod           = null;
			m_poolDisposeOverCapacityMethod        = null;
			m_poolGetAllObjectInfosMethod          = null;
			m_infoNameProperty                     = null;
			m_infoTargetProperty                   = null;
			m_infoLockedProperty                   = null;
			m_infoCustomCanDisposeFlagProperty     = null;
			m_infoPriorityProperty                 = null;
			m_infoLastUseTimeProperty              = null;
			m_infoSpawnCountProperty               = null;
			m_infoIsInUseProperty                  = null;
		}

		/// <summary>
		/// 获取所有对象池（按优先级排序）
		/// </summary>
		/// <returns>对象池数组，获取失败时返回 null</returns>
		private object[] GetAllPools()
		{
			var result = InvokeOrLog(m_getAllObjectPoolsMethod, m_moduleInstance, new object[] { true }, "读取对象池列表失败");
			return result as object[];
		}

		/// <summary>
		/// 获取对象池中的所有对象信息。
		/// ObjectInfo 是值类型 struct，数组不能协变转换为 object[]，故以 IEnumerable 返回逐元素装箱。
		/// </summary>
		/// <param name="pool">对象池实例</param>
		/// <returns>对象信息枚举，无对象或获取失败时返回 null</returns>
		private IEnumerable GetPoolInfos(object pool)
		{
			var result = InvokeOrLog(m_poolGetAllObjectInfosMethod, pool, null, "读取对象池对象信息失败");
			return result as IEnumerable;
		}

		/// <summary>
		/// 统计对象池中正在使用（IsInUse）的对象数量
		/// </summary>
		/// <param name="pool">对象池实例</param>
		/// <returns>正在使用的对象数量</returns>
		private int CountInUseObjects(object pool)
		{
			var count = 0;
			var infos = GetPoolInfos(pool);
			if (infos == null) return 0;

			foreach (var info in infos)
			{
				if (info == null) continue;

				if (m_infoIsInUseProperty?.GetValue(info) is bool isInUse && isInUse)
					count++;
			}

			return count;
		}

		/// <summary>
		/// 格式化时间值。float.MaxValue 表示未启用
		/// </summary>
		/// <param name="value">秒数</param>
		/// <returns>格式化后的字符串</returns>
		private static string FormatTime(float value)
		{
			return value >= float.MaxValue ? "永不" : $"{value:0.##}s";
		}

		#endregion
	}
}
#endif

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;

// ReSharper disable once CheckNamespace
namespace FuFramework.Web.Editor
{
	/// <summary>
	/// Web 调试面板的属性读取与状态映射分部类。
	/// 职责：读取装箱对象的属性，将请求状态映射为中文文本。
	/// </summary>
	public partial class WebModuleWindow
	{
		#region 反射取值辅助

		/// <summary>
		/// 取 WebModuleDebugInfo/WebLiveRequestInfo 布尔属性
		/// </summary>
		/// <param name="target">装箱对象</param>
		/// <param name="propName">属性名</param>
		/// <returns>布尔值</returns>
		private bool GetBoolProp(object target, string propName)
		{
			return GetPropValue(target, propName) is true;
		}

		/// <summary>
		/// 取 WebModuleDebugInfo/WebLogEntry 整型属性
		/// </summary>
		/// <param name="target">装箱对象</param>
		/// <param name="propName">属性名</param>
		/// <returns>整型值</returns>
		private int GetIntProp(object target, string propName)
		{
			return GetPropValue(target, propName) is int value ? value : 0;
		}

		/// <summary>
		/// 取长整型属性
		/// </summary>
		/// <param name="target">装箱对象</param>
		/// <param name="propName">属性名</param>
		/// <returns>长整型值</returns>
		private long GetLongProp(object target, string propName)
		{
			return GetPropValue(target, propName) is long value ? value : 0L;
		}

		/// <summary>
		/// 取字符串属性
		/// </summary>
		/// <param name="target">装箱对象</param>
		/// <param name="propName">属性名</param>
		/// <returns>字符串值</returns>
		private string GetStringProp(object target, string propName)
		{
			return GetPropValue(target, propName) as string;
		}

		/// <summary>
		/// 取 DateTime 属性
		/// </summary>
		/// <param name="target">装箱对象</param>
		/// <param name="propName">属性名</param>
		/// <returns>日期时间值</returns>
		private DateTime GetDateTimeProp(object target, string propName)
		{
			return GetPropValue(target, propName) is DateTime value ? value : default;
		}

		/// <summary>
		/// 取对象属性（如 Data）
		/// </summary>
		/// <param name="target">装箱对象</param>
		/// <param name="propName">属性名</param>
		/// <returns>对象值</returns>
		private static object GetObjectProp(object target, string propName)
		{
			return target?.GetType().GetProperty(propName, BindingFlags.Public | BindingFlags.Instance)?.GetValue(target);
		}

		/// <summary>
		/// 取枚举属性（装箱值）
		/// </summary>
		/// <param name="target">装箱对象</param>
		/// <param name="propName">属性名</param>
		/// <returns>枚举装箱值</returns>
		private static object GetEnumProp(object target, string propName)
		{
			return target?.GetType().GetProperty(propName, BindingFlags.Public | BindingFlags.Instance)?.GetValue(target);
		}

		/// <summary>
		/// 取属性值（使用缓存属性）
		/// </summary>
		/// <param name="target">装箱对象</param>
		/// <param name="propName">属性名</param>
		/// <returns>属性值</returns>
		private object GetPropValue(object target, string propName)
		{
			var props = SelectPropCache(target);
			if (props == null) return null;

			return props.TryGetValue(propName, out var prop) ? prop.GetValue(target) : null;
		}

		/// <summary>
		/// 根据装箱对象的运行时类型选择对应属性缓存
		/// </summary>
		/// <param name="target">装箱对象</param>
		/// <returns>属性名到属性的缓存</returns>
		private Dictionary<string, PropertyInfo> SelectPropCache(object target)
		{
			if (target == null) return null;
			if (m_debugInfoType != null && m_debugInfoType.IsInstanceOfType(target)) return m_debugInfoProps;
			if (m_liveInfoType  != null && m_liveInfoType.IsInstanceOfType(target)) return m_liveInfoProps;
			if (m_logEntryType  != null && m_logEntryType.IsInstanceOfType(target)) return m_logEntryProps;
			return null;
		}

		/// <summary>
		/// 将枚举装箱值转为枚举名字符串
		/// </summary>
		/// <param name="enumValue">枚举装箱值</param>
		/// <returns>枚举名字符串</returns>
		private static string GetEnumPropValue(object enumValue)
		{
			return enumValue?.ToString() ?? "";
		}

		/// <summary>
		/// 将请求状态枚举名映射为中文状态文本
		/// </summary>
		/// <param name="stateName">状态枚举名</param>
		/// <returns>中文状态文本</returns>
		private static string MapStateText(string stateName)
		{
			return stateName switch
			{
				"Waiting" => "等待",
				"Sending" => "发送中",
				_         => stateName
			};
		}

		#endregion
	}
}
#endif

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using AOT.Framework.Core.Log;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Config.Editor
{
	/// <summary>
	/// 配置调试面板的字段编辑绘制分部类。
	/// 职责：可编辑字段判定、类型化控件渲染、数值文本校验（TryParse）、写回内存与编辑高亮/字段级撤销，
	/// 与行数据绘制、变更记录导出等其它分部类分离。
	/// </summary>
	public sealed partial class ConfigModuleWindow
	{
		#region 字段编辑

		/// <summary>
		/// 判断属性是否可编辑：有 setter（含私有）、类型为简单值类型、且非身份字段。
		/// </summary>
		/// <param name="prop">属性</param>
		/// <returns>是否可编辑</returns>
		private static bool IsEditableProperty(PropertyInfo prop)
		{
			// 身份字段锁定（修改会破坏 LongKeyDataDict/StrKeyDataDict 索引）
			if (prop.Name == "Id" || prop.Name == "Key") return false;
			if (prop.GetSetMethod(true) == null) return false;

			var type = prop.PropertyType;
			if (type.IsEnum) return true;
			if (type == typeof(string) || type == typeof(bool)) return true;
			if (type == typeof(byte) || type == typeof(sbyte)) return true;
			if (type == typeof(short) || type == typeof(ushort)) return true;
			if (type == typeof(int) || type == typeof(uint)) return true;
			if (type == typeof(long) || type == typeof(ulong)) return true;
			if (type == typeof(float) || type == typeof(double)) return true;
			return false;
		}

		/// <summary>
		/// 渲染属性对应控件并返回新值。
		/// string/bool/enum 用类型化控件；数值类型用 TextField + TryParse 校验（非法输入不提交）。
		/// </summary>
		/// <param name="row">行对象</param>
		/// <param name="prop">属性</param>
		/// <param name="currentValue">当前值</param>
		/// <returns>新值（非法数值输入返回 currentValue，值不变）</returns>
		private object RenderFieldControl(object row, PropertyInfo prop, object currentValue)
		{
			var type = prop.PropertyType;

			if (type == typeof(string))
				return EditorGUILayout.TextField((string)currentValue, GUILayout.MinWidth(120));

			if (type == typeof(bool))
				return EditorGUILayout.Toggle((bool)currentValue, GUILayout.MinWidth(120));

			if (type.IsEnum)
				return EditorGUILayout.EnumPopup((Enum)currentValue, GUILayout.MinWidth(120));

			// 数值类型：TextField + TryParse 校验——仅在文本可完整解析时提交；
			// 非法输入不提交（值不变）；失焦时恢复显示原配置值，避免非法文本红框停留。
			if (IsNumericType(type))
			{
				if (!m_fieldEditText.TryGetValue(row, out var editDict))
				{
					editDict = new Dictionary<string, string>();
					m_fieldEditText[row] = editDict;
				}

				if (!editDict.TryGetValue(prop.Name, out var pending))
					pending = Convert.ToString(currentValue, CultureInfo.InvariantCulture);

				// 唯一控件名（按行引用 + 属性名），用于失焦检测
				var controlName = $"cfg_edit_{RuntimeHelpers.GetHashCode(row)}_{prop.Name}";
				GUI.SetNextControlName(controlName);
				var text = EditorGUILayout.TextField(pending, GUILayout.MinWidth(120));
				editDict[prop.Name] = text;

				// 失焦且文本非法：清除在途文本，恢复显示原配置值（值保持 currentValue 不变）
				if (GUI.GetNameOfFocusedControl() != controlName && !TryParseNumeric(type, text, out _))
				{
					editDict.Remove(prop.Name);
					return currentValue;
				}

				return TryParseNumeric(type, text, out var parsed) ? parsed : currentValue;
			}

			return currentValue;
		}

		/// <summary>
		/// 判断类型是否为数值类型（走 TextField + TryParse 校验路径）。
		/// </summary>
		/// <param name="type">属性类型</param>
		/// <returns>是否数值类型</returns>
		private static bool IsNumericType(Type type)
		{
			return type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(ushort)
				|| type == typeof(int) || type == typeof(uint) || type == typeof(long) || type == typeof(ulong)
				|| type == typeof(float) || type == typeof(double);
		}

		/// <summary>
		/// 尝试把文本解析为指定数值类型（不变文化）；解析失败或超出范围返回 false。
		/// </summary>
		/// <param name="type">目标类型</param>
		/// <param name="text">文本</param>
		/// <param name="value">解析结果</param>
		/// <returns>是否解析成功</returns>
		private static bool TryParseNumeric(Type type, string text, out object value)
		{
			value = null;
			try
			{
				if (type == typeof(int))
				{
					if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) { value = v; return true; }
				}
				else if (type == typeof(long))
				{
					if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) { value = v; return true; }
				}
				else if (type == typeof(float))
				{
					if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) { value = v; return true; }
				}
				else if (type == typeof(double))
				{
					if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) { value = v; return true; }
				}
				else if (type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(ushort))
				{
					if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) { value = Convert.ChangeType(v, type); return true; }
				}
				else if (type == typeof(uint))
				{
					// uint 用 long.TryParse 覆盖全范围（0..uint.MaxValue），避免 > int.MaxValue 时无法编辑
					if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= 0 && v <= uint.MaxValue)
					{
						value = (uint)v;
						return true;
					}
				}
				else if (type == typeof(ulong))
				{
					if (ulong.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) { value = v; return true; }
				}
			}
			catch (Exception)
			{
				value = null;
				return false;
			}

			return false;
		}

		/// <summary>
		/// 绘制可编辑字段：渲染类型化控件、写回内存、编辑高亮与字段级撤销。
		/// </summary>
		/// <param name="row">行对象</param>
		/// <param name="prop">属性</param>
		/// <param name="currentValue">当前值</param>
		private void DrawEditableField(object row, PropertyInfo prop, object currentValue)
		{
			var isEdited = m_fieldOriginalValues.TryGetValue(row, out var origDict)
			               && origDict.ContainsKey(prop.Name);
			var isWriteFail = m_writeFailTimes.TryGetValue(row, out var failDict)
			                  && failDict.TryGetValue(prop.Name, out var failTime)
			                  && EditorApplication.timeSinceStartup - failTime < 2.0;
			// 数值字段在途文本非法（TryParse 失败）→ 红色提示，值不提交
			var isInvalidInput = IsNumericType(prop.PropertyType)
					     && m_fieldEditText.TryGetValue(row, out var editDict)
					     && editDict.TryGetValue(prop.Name, out var editText)
					     && !TryParseNumeric(prop.PropertyType, editText, out _);

			// 已编辑字段黄色高亮；写失败/非法输入红色（优先显示）
			var fieldOldColor = GUI.color;
			if (isWriteFail || isInvalidInput) GUI.color = Color.red;
			else if (isEdited) GUI.color = Color.yellow;

			object newValue;
			try
			{
				newValue = RenderFieldControl(row, prop, currentValue);
			}
			catch (Exception e)
			{
				GUI.color = fieldOldColor;
				FuLogger.LogError($"[ConfigDebug] 渲染 {prop.Name} 失败：{e.Message}");
				return;
			}

			GUI.color = fieldOldColor;

			// 值变化 → 记录原值并写回活配置对象
			if (!Equals(newValue, currentValue))
			{
				try
				{
					prop.SetValue(row, newValue);
					// 写成功后记录原值；写失败不缓存，避免出现误导性的"已编辑"高亮与重置按钮
					if (origDict == null)
					{
						origDict = new Dictionary<string, object>();
						m_fieldOriginalValues[row] = origDict;
					}

					if (!origDict.ContainsKey(prop.Name))
					{
						origDict[prop.Name] = currentValue;
					}
					else if (Equals(newValue, origDict[prop.Name]))
					{
						// 值改回原值：清除撤销缓存条目（面板高亮消失，导出不再出现无意义变更）
						origDict.Remove(prop.Name);
						if (origDict.Count == 0) m_fieldOriginalValues.Remove(row);
					}

					if (failDict != null && failDict.Remove(prop.Name) && failDict.Count == 0)
						m_writeFailTimes.Remove(row);
				}
				catch (Exception e)
				{
					if (failDict == null)
					{
						failDict = new Dictionary<string, double>();
						m_writeFailTimes[row] = failDict;
					}

					failDict[prop.Name] = EditorApplication.timeSinceStartup;
					FuLogger.LogError($"[ConfigDebug] 写入 {prop.Name} 失败：{e.Message}");
				}
			}

			// 已编辑或非法输入时提供「重置」按钮：已编辑恢复原值；非法输入清除在途文本恢复显示
			object originalValue = null;
			var hasOriginal = isEdited && origDict != null && origDict.TryGetValue(prop.Name, out originalValue);
			if (hasOriginal || isInvalidInput)
			{
				if (GUILayout.Button("重置", GUILayout.Width(40)))
				{
					try
					{
						if (hasOriginal)
						{
							prop.SetValue(row, originalValue);
							origDict.Remove(prop.Name);
							if (origDict.Count == 0) m_fieldOriginalValues.Remove(row);
						}

						// 重置后清空该字段在途编辑文本（已编辑恢复原值、非法输入清除），避免下一帧读回旧文本
						if (m_fieldEditText.TryGetValue(row, out var resetEditDict)) resetEditDict.Remove(prop.Name);
						GUIUtility.keyboardControl = 0; // 释放输入框焦点，立即显示重置后的值（否则需等失焦才刷新）
						if (failDict != null && failDict.Remove(prop.Name) && failDict.Count == 0)
							m_writeFailTimes.Remove(row);
					}
					catch (Exception e)
					{
						if (failDict == null)
						{
							failDict = new Dictionary<string, double>();
							m_writeFailTimes[row] = failDict;
						}

						failDict[prop.Name] = EditorApplication.timeSinceStartup;
						FuLogger.LogError($"[ConfigDebug] 重置 {prop.Name} 失败：{e.Message}");
					}
				}
			}
		}

		#endregion
	}
}
#endif

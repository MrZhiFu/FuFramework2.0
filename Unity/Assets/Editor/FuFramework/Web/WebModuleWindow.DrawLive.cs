#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Web.Editor
{
	/// <summary>
	/// Web 调试面板的实时请求绘制分部类。
	/// 职责：绘制当前等待/发送中的 JSON/Pb 请求、折叠状态清理与报文展开。
	/// </summary>
	public partial class WebModuleWindow
	{
		#region 实时请求

		/// <summary>
		/// 绘制实时请求区（JSON / Pb 两组）
		/// </summary>
		/// <param name="liveInfos">实时请求列表</param>
		private void DrawLiveSection(List<object> liveInfos)
		{
			EditorGUILayout.LabelField("实时请求", EditorStyles.boldLabel);

			if (liveInfos.Count == 0)
			{
				DrawGrayLabel("当前无等待或发送中的请求...");
				return;
			}

			// 已失效折叠状态清理：以请求数据对象为键，避免持有已完成的请求引用
			PruneFoldoutStates(liveInfos);

			foreach (var info in liveInfos)
			{
				DrawLiveRequest(info);
			}
		}

		/// <summary>
		/// 清理已不在实时列表中的折叠状态
		/// </summary>
		/// <param name="liveInfos">实时请求列表</param>
		private void PruneFoldoutStates(List<object> liveInfos)
		{
			if (m_liveFoldoutStates.Count == 0) return;

			var alive = new HashSet<object>();
			foreach (var info in liveInfos)
			{
				var data = GetObjectProp(info, "Data");
				if (data != null) alive.Add(data);
			}

			if (alive.Count == 0)
			{
				m_liveFoldoutStates.Clear();
				return;
			}

			var stale = new List<object>();
			foreach (var key in m_liveFoldoutStates.Keys)
			{
				if (!alive.Contains(key)) stale.Add(key);
			}

			foreach (var key in stale)
			{
				m_liveFoldoutStates.Remove(key);
			}
		}

		/// <summary>
		/// 绘制单个实时请求
		/// </summary>
		/// <param name="info">实时请求信息（装箱对象）</param>
		private void DrawLiveRequest(object info)
		{
			var data           = GetObjectProp(info, "Data");
			var state          = MapStateText(GetEnumPropValue(GetEnumProp(info, "State")));
			var isPb           = GetBoolProp(info, "IsPb");
			var isGet          = GetBoolProp(info, "IsGet");
			var url            = GetStringProp(info, "Url");
			var callerCanceled = GetBoolProp(info, "CallerCanceled");

			if (string.IsNullOrEmpty(url)) return;

			// 搜索过滤：URL 匹配才展示
			if (!string.IsNullOrEmpty(m_searchFilter)
				&& !url.Contains(m_searchFilter, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			var protocol = isPb ? "Pb" : "Json";
			var method   = isGet ? "GET" : "POST";
			var duration = FormatLiveDuration(info);

			// 调用方已取消仍滞留的请求整行红色告警（取消链路泄漏）
			var oldColor                  = GUI.color;
			if (callerCanceled) GUI.color = Color.red;

			var foldoutText = $"[{state}] {protocol}·{method}  {url}  {duration}";
			var isOpen      = false;
			if (data != null)
			{
				m_liveFoldoutStates.TryGetValue(data, out isOpen);
				isOpen                    = EditorGUILayout.Foldout(isOpen, foldoutText, true);
				m_liveFoldoutStates[data] = isOpen;
			}
			else
			{
				GUILayout.Label(foldoutText);
			}

			GUI.color = oldColor;
			if (!isOpen) return;

			EditorGUILayout.BeginVertical("box");
			{
				if (callerCanceled)
				{
					var warnColor = GUI.color;
					GUI.color = Color.red;
					GUILayout.Label("⚠ 调用方取消令牌已触发，但请求仍滞留，取消链路可能泄漏！");
					GUI.color = warnColor;
				}

				DrawLivePayload(data, isPb);
			}
			EditorGUILayout.EndVertical();

			EditorGUILayout.Separator();
		}

		/// <summary>
		/// 格式化实时请求时长（等待/已发送）
		/// </summary>
		/// <param name="info">实时请求信息（装箱对象）</param>
		/// <returns>时长文本</returns>
		private string FormatLiveDuration(object info)
		{
			var state    = GetEnumPropValue(GetEnumProp(info, "State"));
			var enqueue  = GetDateTimeProp(info, "EnqueueTimeUtc");
			var sendTime = GetDateTimeProp(info, "SendTimeUtc");
			if (enqueue == default) return "";

			var nowUtc = DateTime.UtcNow;
			if (state == "Sending")
			{
				var send = sendTime == default ? enqueue : sendTime;
				return $"已发送 {FormatMs((int)(nowUtc - send).TotalMilliseconds)}";
			}

			return $"等待 {FormatMs((int)(nowUtc - enqueue).TotalMilliseconds)}";
		}

		/// <summary>
		/// 绘制实时请求报文内容
		/// </summary>
		/// <param name="data">请求数据对象</param>
		/// <param name="isPb">是否为 Pb 请求</param>
		private void DrawLivePayload(object data, bool isPb)
		{
			if (data == null)
			{
				DrawGrayLabel("无报文数据...");
				return;
			}

			if (isPb)
			{
				var sendData = m_pbSendDataField?.GetValue(data) as byte[];
				GUILayout.Label($"Pb 请求体: {sendData?.Length ?? 0} 字节（内容为二进制，不展开）");
				return;
			}

			var header = m_jsonHeaderProperty?.GetValue(data);
			var form   = m_jsonFormProperty?.GetValue(data);

			if (header is IDictionary headerDict && headerDict.Count > 0)
			{
				GUILayout.Label($"Header ({headerDict.Count}):");
				foreach (DictionaryEntry entry in headerDict)
				{
					GUILayout.Label($"  {entry.Key}: {Truncate(entry.Value?.ToString(), 160)}", EditorStyles.miniLabel);
				}
			}

			if (form is IDictionary formDict && formDict.Count > 0)
			{
				GUILayout.Label($"Form ({formDict.Count}):");
				foreach (DictionaryEntry entry in formDict)
				{
					GUILayout.Label($"  {entry.Key}: {Truncate(entry.Value?.ToString(), 160)}", EditorStyles.miniLabel);
				}
			}

			if ((header == null || ((IDictionary)header).Count == 0) && (form == null || ((IDictionary)form).Count == 0))
			{
				DrawGrayLabel("GET 请求，无请求体...");
			}
		}

		#endregion
	}
}
#endif

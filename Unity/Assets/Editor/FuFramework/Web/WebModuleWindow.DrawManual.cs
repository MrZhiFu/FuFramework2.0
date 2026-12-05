#if UNITY_EDITOR
using System;
using AOT.Framework.Core.Log;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Web.Editor
{
	/// <summary>
	/// Web 调试面板的手动测试请求绘制分部类。
	/// 职责：URL/请求体输入、GET/POST(Pb) 切换、发送/清空操作与响应状态展示。
	/// </summary>
	public partial class WebModuleWindow
	{
		#region 手动测试请求

		/// <summary>
		/// 绘制手动测试请求区（URL 输入、GET/POST 切换、POST 请求体、响应结果展示）
		/// </summary>
		private void DrawManualRequest()
		{
			EditorGUILayout.LabelField("手动测试请求", EditorStyles.boldLabel);

			var running = ReadManualRunning();

			EditorGUILayout.BeginHorizontal();
			var methodNames = new[] { "GET", "POST(JSON)", "POST(Pb)" };
			m_manualMethod = GUILayout.Toolbar(m_manualMethod, methodNames, GUILayout.Width(250));
			m_manualUrl    = GUILayout.TextField(m_manualUrl, GUILayout.ExpandWidth(true));
			EditorGUILayout.EndHorizontal();

			if (m_manualMethod >= 1)
			{
				GUILayout.Label(m_manualMethod == 2 ? "POST 请求体（JSON，按消息字段填；URL 末段须为消息名的 snake_case）:" : "POST 请求体（JSON）:", EditorStyles.miniLabel);
				// 高度随文本行数自适应（与记录区预览框同一策略，最少 60px）
				var bodyHeight = Mathf.Max(60f, CalcContentHeight(m_manualBody ?? string.Empty, EditorStyles.textArea));
				m_manualBody = EditorGUILayout.TextArea(m_manualBody, GUILayout.Height(bodyHeight));
			}

			EditorGUILayout.BeginHorizontal();
			GUI.enabled = !running && !string.IsNullOrEmpty(m_manualUrl);
			if (GUILayout.Button("发送", GUILayout.Width(80)))
			{
				SendManualRequest();
			}

			GUI.enabled = !running;
			if (GUILayout.Button("清空", GUILayout.Width(60)))
			{
				ClearManualResult();
			}

			GUI.enabled = true;
			EditorGUILayout.EndHorizontal();

			// 结果展示区：状态着色 + 响应/错误文本
			var status   = ReadManualStatus();
			var message  = ReadManualMessage();
			var color    = ManualStatusColor(status);
			var oldColor = GUI.color;
			GUI.color = color;
			GUILayout.Label(running ? "状态: 请求中（等待响应…）" : $"状态: {status}", EditorStyles.boldLabel);
			GUI.color = oldColor;

			if (!string.IsNullOrEmpty(message))
			{
				// 与最近请求记录展开区同款正文组件：自动换行 + 自适应高度 + 复制按钮
				DrawSelectableBody(message, "复制响应体");
			}
		}

		/// <summary>
		/// 清空手动测试请求：模块侧状态/结果 + 本地的 URL / POST 请求体输入框
		/// </summary>
		private void ClearManualResult()
		{
			// 清空本地输入框
			m_manualUrl  = "";
			m_manualBody = "";

			if (m_moduleInstance == null) return;

			try
			{
				m_clearManualResultMethod?.Invoke(m_moduleInstance, null);
			}
			catch (Exception e)
			{
				FuLogger.LogError($"清空手动测试请求结果失败，异常为“{e.InnerException?.Message ?? e.Message}”.");
			}
		}

		/// <summary>
		/// 触发模块侧手动测试请求
		/// </summary>
		private void SendManualRequest()
		{
			if (m_moduleInstance == null) return;

			try
			{
				var url  = m_manualUrl ?? "";
				var body = m_manualMethod >= 1 ? (m_manualBody ?? "") : "";
				m_sendDebugRequestMethod?.Invoke(m_moduleInstance, new object[] { url, m_manualMethod, body });
			}
			catch (Exception e)
			{
				FuLogger.LogError($"发送手动测试请求失败，异常为“{e.InnerException?.Message ?? e.Message}”.");
			}
		}

		/// <summary>
		/// 读取模块 DebugManualRunning 属性
		/// </summary>
		/// <returns>是否正在请求</returns>
		private bool ReadManualRunning()
		{
			return m_manualRunningProperty?.GetValue(m_moduleInstance) is bool value && value;
		}

		/// <summary>
		/// 读取模块 DebugManualStatus 属性
		/// </summary>
		/// <returns>状态文本</returns>
		private string ReadManualStatus()
		{
			return m_manualStatusProperty?.GetValue(m_moduleInstance) as string ?? "空闲";
		}

		/// <summary>
		/// 读取模块 DebugManualMessage 属性
		/// </summary>
		/// <returns>结果文本</returns>
		private string ReadManualMessage()
		{
			return m_manualMessageProperty?.GetValue(m_moduleInstance) as string ?? "";
		}

		/// <summary>
		/// 将手动测试请求状态映射为展示颜色
		/// </summary>
		/// <param name="status">状态文本</param>
		/// <returns>颜色</returns>
		private static Color ManualStatusColor(string status)
		{
			switch (status)
			{
				case "成功":   return Color.green;
				case "失败":   return Color.red;
				case "参数错误": return Color.yellow;
				case "请求中":  return Color.yellow;
				case "已取消":  return Color.gray;
				default:     return Color.white;
			}
		}

		#endregion
	}
}
#endif

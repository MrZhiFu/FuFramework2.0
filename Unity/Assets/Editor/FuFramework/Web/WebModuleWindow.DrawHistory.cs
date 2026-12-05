#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Web.Editor
{
	/// <summary>
	/// Web 调试面板的最近请求记录绘制分部类。
	/// 职责：记录列表展示、结果过滤、折叠状态管理、请求体/响应体预览与复制。
	/// </summary>
	public partial class WebModuleWindow
	{
		#region 最近请求记录

		/// <summary>
		/// 绘制最近请求记录区
		/// </summary>
		/// <param name="logInfos">记录列表</param>
		private void DrawLogSection(List<object> logInfos)
		{
			EditorGUILayout.LabelField($"最近请求记录（{logInfos.Count} 条）", EditorStyles.boldLabel);

			if (logInfos.Count == 0)
			{
				DrawGrayLabel("暂无记录...");
				return;
			}

			PruneLogFoldoutStates(logInfos);

			EditorGUILayout.BeginVertical("box");
			foreach (var logInfo in logInfos)
			{
				DrawLogEntry(logInfo);
			}

			EditorGUILayout.EndVertical();
		}

		/// <summary>
		/// 清理已不在当前记录列表中的 POST 折叠状态
		/// </summary>
		/// <param name="logInfos">记录列表</param>
		private void PruneLogFoldoutStates(List<object> logInfos)
		{
			if (m_logFoldoutStates.Count == 0) return;

			var alive = new HashSet<string>();
			foreach (var logInfo in logInfos)
			{
				var key = BuildLogKey(logInfo);
				if (!string.IsNullOrEmpty(key)) alive.Add(key);
			}

			if (alive.Count == 0)
			{
				m_logFoldoutStates.Clear();
				return;
			}

			var stale = new List<string>();
			foreach (var key in m_logFoldoutStates.Keys)
			{
				if (!alive.Contains(key)) stale.Add(key);
			}

			foreach (var key in stale)
			{
				m_logFoldoutStates.Remove(key);
			}
		}

		/// <summary>
		/// 生成最近记录行的折叠状态键（时刻 + 结果 + URL + 协议）
		/// </summary>
		/// <param name="logInfo">记录条目（装箱对象）</param>
		/// <returns>折叠状态键，无 URL 返回空串</returns>
		private string BuildLogKey(object logInfo)
		{
			var url = GetStringProp(logInfo, "Url");
			if (string.IsNullOrEmpty(url)) return "";

			var time     = GetDateTimeProp(logInfo, "CompleteTimeUtc");
			var result   = GetEnumPropValue(GetEnumProp(logInfo, "Result"));
			var isPb     = GetBoolProp(logInfo, "IsPb");
			var timePart = time == default ? "0" : time.Ticks.ToString();
			return $"{timePart}|{result}|{url}|{(isPb ? "Pb" : "Json")}";
		}

		/// <summary>
		/// 绘制单条最近请求记录
		/// </summary>
		/// <param name="logInfo">记录条目（装箱对象）</param>
		private void DrawLogEntry(object logInfo)
		{
			var result = GetEnumPropValue(GetEnumProp(logInfo, "Result"));
			if (string.IsNullOrEmpty(result)) return;

			// 结果类型过滤
			var resultIndex = ResultIndex(result);
			if (resultIndex < 0 || !m_resultFilters[resultIndex]) return;

			var isPb      = GetBoolProp(logInfo, "IsPb");
			var isGet     = GetBoolProp(logInfo, "IsGet");
			var url       = GetStringProp(logInfo, "Url");
			var waitMs    = GetIntProp(logInfo, "WaitMs");
			var totalMs   = GetIntProp(logInfo, "TotalMs");
			var sendBytes = GetIntProp(logInfo, "SendBytes");
			var recvBytes = GetIntProp(logInfo, "RecvBytes");
			var error     = GetStringProp(logInfo, "Error");
			var response  = GetStringProp(logInfo, "ResponseBody");
			var time      = GetDateTimeProp(logInfo, "CompleteTimeUtc");

			if (string.IsNullOrEmpty(url)) return;

			// 搜索过滤：URL 匹配才展示
			if (!string.IsNullOrEmpty(m_searchFilter)
				&& !url.Contains(m_searchFilter, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			var (label, color) = ResultStyle(result);
			var timeText = time == default ? "" : time.ToLocalTime().ToString("HH:mm:ss.fff");
			var protocol = isPb ? "Pb" : "Json";
			var method   = isGet ? "GET" : "POST";
			var isPost   = !isGet;

			var errorText = string.IsNullOrEmpty(error) ? "" : $"  错误: {Truncate(error, 120)}";
			var lineText  = $"{timeText}  [{label}] {protocol}·{method}  等待 {FormatMs(waitMs)}/总 {FormatMs(totalMs)}  ↑{FormatBytes(sendBytes)} ↓{FormatBytes(recvBytes)}  {url}{errorText}";

			var oldColor = GUI.color;
			EditorGUILayout.BeginHorizontal();

			// 含请求体（POST）或响应体（成功/失败响应均记录）的记录：前置展开/折叠箭头按钮，展开可查看/复制正文
			var isOpen = false;
			if (isPost || !string.IsNullOrEmpty(response))
			{
				var key = BuildLogKey(logInfo);
				m_logFoldoutStates.TryGetValue(key, out isOpen);
				var arrow = isOpen ? "▼" : "▶";
				if (GUILayout.Button(arrow, EditorStyles.miniButton, GUILayout.Width(20)))
				{
					isOpen                  = !isOpen;
					m_logFoldoutStates[key] = isOpen;
				}
			}

			GUI.color = color;
			GUILayout.Label(lineText, GUILayout.ExpandWidth(true));
			GUI.color = oldColor;

			if (GUILayout.Button("复制URL", GUILayout.Width(72)))
			{
				EditorGUIUtility.systemCopyBuffer = url;
			}

			EditorGUILayout.EndHorizontal();

			// 展开的记录：展示请求体与响应体并支持复制
			if (isOpen)
			{
				DrawLogBodies(logInfo, isPb, isGet, sendBytes);
			}
		}

		/// <summary>
		/// 绘制展开后的记录正文（请求体 + 响应体，含复制按钮）
		/// </summary>
		/// <param name="logInfo">记录条目（装箱对象）</param>
		/// <param name="isPb">是否为 Pb 请求</param>
		/// <param name="isGet">是否为 GET 请求</param>
		/// <param name="sendBytes">发送字节数</param>
		private void DrawLogBodies(object logInfo, bool isPb, bool isGet, int sendBytes)
		{
			EditorGUILayout.BeginVertical("box");

			// 请求体段
			var requestBody = GetStringProp(logInfo, "RequestBody");
			if (string.IsNullOrEmpty(requestBody))
			{
				if (isGet)
				{
					DrawGrayLabel("GET 请求，无请求体。");
				}
				else if (isPb)
				{
					DrawGrayLabel($"Pb 请求体为二进制，共 {FormatBytes(sendBytes)} 字节，未能生成类 JSON 预览。");
				}
				else
				{
					DrawGrayLabel("POST 无请求体（空表单）。");
				}
			}
			else
			{
				GUILayout.Label(isPb ? "请求体（Pb 类 JSON 预览）:" : "请求体:");
				// 运行时存紧凑文本，展示时若仍为单行紧凑 JSON 则缩进美化（已美化的直接显示），避免运行期序列化开销
				var displayBody = requestBody.IndexOf('\n') >= 0 ? requestBody : IndentJson(requestBody);
				DrawSelectableBody(displayBody, "复制请求体");
			}

			// 响应体段（JSON 为服务器返回内容；Pb 为解包后的消息 JSON 快照；失败为服务器错误详情）
			var responseBody = GetStringProp(logInfo, "ResponseBody");
			if (string.IsNullOrEmpty(responseBody))
			{
				DrawGrayLabel("无响应体（取消/发送前失败或空响应）。");
			}
			else
			{
				GUILayout.Label("响应体:");
				// 单行且形如 JSON 的响应做缩进美化，其余（HTML/纯文本等）原样展示
				var displayResponse = responseBody.IndexOf('\n') < 0 && (responseBody[0] == '{' || responseBody[0] == '[')
					? IndentJson(responseBody)
					: responseBody;
				DrawSelectableBody(displayResponse, "复制响应体");
			}

			EditorGUILayout.EndVertical();
			EditorGUILayout.Separator();
		}

		/// <summary>
		/// 绘制正文预览框（自动换行 + 自适应高度 + 复制按钮）
		/// </summary>
		/// <param name="text">预览文本</param>
		/// <param name="copyLabel">复制按钮文本</param>
		private void DrawSelectableBody(string text, string copyLabel)
		{
			var wrapStyle     = new GUIStyle(EditorStyles.textArea) { wordWrap = true };
			var previewHeight = CalcContentHeight(text, wrapStyle);
			EditorGUILayout.SelectableLabel(text, wrapStyle, GUILayout.Height(previewHeight));

			EditorGUILayout.BeginHorizontal();
			GUILayout.FlexibleSpace();
			if (GUILayout.Button(copyLabel, GUILayout.Width(90)))
			{
				EditorGUIUtility.systemCopyBuffer = text;
			}

			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 按文本内容与换行样式计算预览框自适应高度（含最小高度）
		/// </summary>
		/// <param name="text">预览文本</param>
		/// <param name="style">换行样式</param>
		/// <returns>预览框高度</returns>
		private float CalcContentHeight(string text, GUIStyle style)
		{
			const float minHeight     = 40f;
			const float widthPadding  = 40f; // 估算盒内可用宽度扣除的内外边距与滚动条宽度
			var         contentWidth  = Mathf.Max(120f, EditorGUIUtility.currentViewWidth - widthPadding);
			var         contentHeight = style.CalcHeight(new GUIContent(text), contentWidth);
			return Mathf.Max(contentHeight, minHeight);
		}

		/// <summary>
		/// 将结果枚举名映射为过滤索引（0 成功 / 1 超时 / 2 失败 / 3 取消），未知返回 -1
		/// </summary>
		/// <param name="result">结果枚举名</param>
		/// <returns>过滤索引</returns>
		private static int ResultIndex(string result)
		{
			switch (result)
			{
				case "Success":  return 0;
				case "Timeout":  return 1;
				case "Failed":   return 2;
				case "Canceled": return 3;
				default:         return -1;
			}
		}

		/// <summary>
		/// 返回结果的中文标签与展示颜色
		/// </summary>
		/// <param name="result">结果枚举名</param>
		/// <returns>标签与颜色</returns>
		private static (string, Color) ResultStyle(string result)
		{
			switch (result)
			{
				case "Success":  return ("成功", Color.green);
				case "Timeout":  return ("超时", Color.yellow);
				case "Failed":   return ("失败", Color.red);
				case "Canceled": return ("取消", Color.gray);
				default:         return (result, Color.white);
			}
		}

		#endregion
	}
}
#endif

#if UNITY_EDITOR
using System;
using System.Text;
using AOT.Framework.Core.Log;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Web.Editor
{
	/// <summary>
	/// Web 调试面板的绘制入口与通用绘制工具分部类。
	/// 职责：OnGUI 主体入口（DrawContent）、工具栏扩展按钮、模块概览绘制与区块分割/文本预览等通用工具。
	/// </summary>
	public partial class WebModuleWindow
	{
		#region 绘制入口

		/// <summary>
		/// 工具栏扩展按钮：最近记录的结果类型过滤（绘制于 FlexibleSpace 之后、「刷新」按钮之前）
		/// </summary>
		protected override void DrawToolbarExtraButtons()
		{
			GUILayout.Label("记录过滤:", EditorStyles.miniLabel, GUILayout.Width(60));
			m_resultFilters[0] = GUILayout.Toggle(m_resultFilters[0], "成功", EditorStyles.toolbarButton, GUILayout.Width(48));
			m_resultFilters[1] = GUILayout.Toggle(m_resultFilters[1], "超时", EditorStyles.toolbarButton, GUILayout.Width(48));
			m_resultFilters[2] = GUILayout.Toggle(m_resultFilters[2], "失败", EditorStyles.toolbarButton, GUILayout.Width(48));
			m_resultFilters[3] = GUILayout.Toggle(m_resultFilters[3], "取消", EditorStyles.toolbarButton, GUILayout.Width(48));
		}

		/// <summary>
		/// 绘制主体内容（已处于 Play 模式且反射就绪；在基类滚动容器内调用）：
		/// 模块概览 → 手动测试请求 → 实时请求 → 最近请求记录
		/// </summary>
		protected override void DrawContent()
		{
			if (m_debugInfo == null)
			{
				EditorGUILayout.HelpBox("未获取到 WebModule 调试快照", MessageType.Warning);
				return;
			}

			DrawModuleOverview(m_debugInfo);
			DrawSectionDivider();

			DrawManualRequest();
			DrawSectionDivider();

			DrawLiveSection(m_liveInfos);
			DrawSectionDivider();

			DrawLogSection(m_logInfos);
		}

		#endregion

		#region 模块概览

		/// <summary>
		/// 绘制模块级概览：统计、速率、配置调整与模块级操作
		/// </summary>
		/// <param name="debugInfo">调试快照（装箱对象）</param>
		private void DrawModuleOverview(object debugInfo)
		{
			EditorGUILayout.LabelField("模块概览", EditorStyles.boldLabel);

			var submit     = GetIntProp(debugInfo, "SubmitCount");
			var jsonSubmit = GetIntProp(debugInfo, "JsonSubmitCount");
			var pbSubmit   = GetIntProp(debugInfo, "PbSubmitCount");
			var success    = GetIntProp(debugInfo, "SuccessCount");
			var failed     = GetIntProp(debugInfo, "FailedCount");
			var timeout    = GetIntProp(debugInfo, "TimeoutCount");
			var canceled   = GetIntProp(debugInfo, "CanceledCount");
			var sentBytes  = GetLongProp(debugInfo, "SentBytes");
			var recvBytes  = GetLongProp(debugInfo, "RecvBytes");

			var waitingJson = GetIntProp(debugInfo, "WaitingJsonCount");
			var sendingJson = GetIntProp(debugInfo, "SendingJsonCount");
			var waitingPb   = GetIntProp(debugInfo, "WaitingPbCount");
			var sendingPb   = GetIntProp(debugInfo, "SendingPbCount");
			var sendingAll  = sendingJson + sendingPb;

			var maxConn = m_maxConnProperty?.GetValue(m_moduleInstance) is int maxConnValue ? maxConnValue : 0;

			EditorGUILayout.LabelField(
									   $"发起: {submit}（Json {jsonSubmit} / Pb {pbSubmit}）| 成功: {success} | 失败: {failed} | 超时: {timeout} | 取消: {canceled}");

			DrawRateLine(submit, sentBytes, recvBytes);

			EditorGUILayout.LabelField($"当前等待: {waitingJson + waitingPb}（Json {waitingJson} / Pb {waitingPb}）| 发送中: {sendingAll}（Json {sendingJson} / Pb {sendingPb}）| 并发占用: {sendingAll}/{maxConn}");

			// 配置调整
			EditorGUILayout.BeginHorizontal();
			GUILayout.Label("超时(秒):", GUILayout.Width(70));
			m_timeoutText = GUILayout.TextField(m_timeoutText, GUILayout.Width(60));
			GUILayout.Label("并发上限:", GUILayout.Width(70));
			m_maxConnText = GUILayout.TextField(m_maxConnText, GUILayout.Width(60));

			if (GUILayout.Button("应用", GUILayout.Width(60)))
			{
				ApplyConfig();
			}

			EditorGUILayout.EndHorizontal();

			// 模块级操作
			EditorGUILayout.BeginHorizontal();
			if (GUILayout.Button("重置统计并清空记录", GUILayout.Width(160)))
			{
				TryInvoke(m_clearDebugHistoryMethod, "清空记录失败");
			}

			var oldColor = GUI.color;
			GUI.color = Color.yellow;
			if (GUILayout.Button("清空等待并取消在途（急救）", GUILayout.Width(200)))
			{
				if (EditorUtility.DisplayDialog("Web模块急救", "将清空所有等待/发送中的请求并取消调用方任务，确定执行？", "确定", "取消"))
				{
					TryInvoke(m_cancelAllPendingMethod, "急救操作失败");
				}
			}

			GUI.color = oldColor;

			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 绘制速率行：基于两次刷新统计差分计算每秒请求数、上行/下行字节速率
		/// </summary>
		/// <param name="submit">本次累计发起数</param>
		/// <param name="sentBytes">本次累计发送字节</param>
		/// <param name="recvBytes">本次累计接收字节</param>
		private void DrawRateLine(int submit, long sentBytes, long recvBytes)
		{
			var now = EditorApplication.timeSinceStartup;

			if (m_lastStat.SubmitCount >= 0 && now - m_lastStat.Time > 0.01)
			{
				var elapsed    = now - m_lastStat.Time;
				var reqPerSec  = (submit    - m_lastStat.SubmitCount) / elapsed;
				var upPerSec   = (sentBytes - m_lastStat.SentBytes)   / elapsed;
				var downPerSec = (recvBytes - m_lastStat.RecvBytes)   / elapsed;
				EditorGUILayout.LabelField($"速率: ≈{reqPerSec:0.0} req/s | ↑ {FormatBytes((long)upPerSec)}/s | ↓ {FormatBytes((long)downPerSec)}/s");
			}
			else
			{
				EditorGUILayout.LabelField($"收发总量: ↑ {FormatBytes(sentBytes)} | ↓ {FormatBytes(recvBytes)}");
			}

			m_lastStat = new WebModuleDebugStat(now, submit, sentBytes, recvBytes);
		}

		/// <summary>
		/// 应用超时与并发上限配置
		/// </summary>
		private void ApplyConfig()
		{
			if (m_moduleInstance == null) return;

			if (float.TryParse(m_timeoutText, out var timeout))
			{
				try
				{
					m_timeoutProperty?.SetValue(m_moduleInstance, timeout);
				}
				catch (Exception e)
				{
					FuLogger.LogError($"设置超时失败，异常为“{e.InnerException?.Message ?? e.Message}”.");
				}
			}

			if (int.TryParse(m_maxConnText, out var maxConn))
			{
				try
				{
					m_maxConnProperty?.SetValue(m_moduleInstance, maxConn);
				}
				catch (Exception e)
				{
					FuLogger.LogError($"设置并发上限失败，异常为“{e.InnerException?.Message ?? e.Message}”.");
				}
			}
		}

		#endregion

		#region 工具方法

		/// <summary>
		/// 绘制区块间的明显横向分割线（带上下留白）
		/// </summary>
		private static void DrawSectionDivider()
		{
			EditorGUILayout.Space();

			var lineRect = GUILayoutUtility.GetRect(0f, 2f);
			lineRect.x     += 4f;
			lineRect.width =  Mathf.Max(1f, lineRect.width - 8f);
			EditorGUI.DrawRect(lineRect, new Color(0.35f, 0.35f, 0.35f, 0.85f));

			EditorGUILayout.Space();
		}

		/// <summary>
		/// 将紧凑 JSON 文本格式化为带缩进的多行文本（供展示，不做合法性校验）
		/// </summary>
		/// <param name="json">紧凑 JSON 文本</param>
		/// <returns>缩进美化后的文本</returns>
		private static string IndentJson(string json)
		{
			var sb       = new StringBuilder(json.Length + 64);
			var indent   = 0;
			var inString = false;

			for (var i = 0; i < json.Length; i++)
			{
				var c = json[i];

				if (inString)
				{
					sb.Append(c);
					if (c == '\\' && i + 1 < json.Length)
					{
						sb.Append(json[++i]);
						continue;
					}

					if (c == '"') inString = false;
					continue;
				}

				switch (c)
				{
					case '"':
						inString = true;
						sb.Append(c);
						break;
					case '{':
					case '[':
						sb.Append(c);
						sb.Append('\n');
						indent++;
						AppendJsonIndent(sb, indent);
						break;
					case '}':
					case ']':
						sb.Append('\n');
						indent = Mathf.Max(0, indent - 1);
						AppendJsonIndent(sb, indent);
						sb.Append(c);
						break;
					case ',':
						sb.Append(c);
						sb.Append('\n');
						AppendJsonIndent(sb, indent);
						break;
					case ':':
						sb.Append(": ");
						break;
					default:
						sb.Append(c);
						break;
				}
			}

			return sb.ToString();
		}

		/// <summary>
		/// 向 StringBuilder 追加指定层数的缩进
		/// </summary>
		/// <param name="sb">构建器</param>
		/// <param name="indent">缩进层数</param>
		private static void AppendJsonIndent(StringBuilder sb, int indent)
		{
			for (var j = 0; j < indent; j++)
			{
				sb.Append("    ");
			}
		}

		/// <summary>
		/// 绘制灰色提示标签
		/// </summary>
		/// <param name="text">文本</param>
		private static void DrawGrayLabel(string text)
		{
			var oldColor = GUI.color;
			GUI.color = new Color(0.6f, 0.6f, 0.6f);
			GUILayout.Label(text, EditorStyles.miniLabel);
			GUI.color = oldColor;
		}

		/// <summary>
		/// 格式化毫秒为人类可读文本
		/// </summary>
		/// <param name="ms">毫秒</param>
		/// <returns>格式化文本</returns>
		private static string FormatMs(int ms)
		{
			return ms switch
			{
				< 0    => "0ms",
				< 1000 => $"{ms}ms",
				_      => $"{ms / 1000f:0.00}s"
			};
		}

		/// <summary>
		/// 格式化字节数
		/// </summary>
		/// <param name="bytes">字节数</param>
		/// <returns>格式化文本</returns>
		private static string FormatBytes(long bytes)
		{
			return bytes switch
			{
				< 1024        => $"{bytes}B",
				< 1024 * 1024 => $"{bytes / 1024f:0.0}KB",
				_             => $"{bytes / (1024f * 1024f):0.0}MB"
			};
		}

		/// <summary>
		/// 截断过长文本
		/// </summary>
		/// <param name="text">原文本</param>
		/// <param name="maxLength">最大长度</param>
		/// <returns>截断后的文本</returns>
		private static string Truncate(string text, int maxLength)
		{
			if (string.IsNullOrEmpty(text) || text.Length <= maxLength) return text;
			return text.Substring(0, maxLength) + "...";
		}

		#endregion
	}
}
#endif

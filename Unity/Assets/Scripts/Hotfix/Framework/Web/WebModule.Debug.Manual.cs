#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using AOT.Framework.Core.Utility;
using UnityEngine.Networking;
using Cysharp.Threading.Tasks;
using ProtoBuf;
using Hotfix.Framework.Core;
using Hotfix.Framework.Network;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Web
{
	/// <summary>
	/// Web 管理模块的调试手动测试请求（Editor 调试分部）。
	/// 提供面板发起 GET/POST(JSON)/POST(Pb) 手测请求，并维护手测状态与结果文本。
	/// </summary>
	public partial class WebModule
	{
		#region 手动测试请求

		/// <summary>
		/// 手动测试请求是否正在运行（调试专用）。
		/// </summary>
		public bool DebugManualRunning { get; private set; }

		/// <summary>
		/// 手动测试请求的状态文本：空闲 / 请求中 / 成功 / 失败 / 已取消 / 参数错误（调试专用）。
		/// </summary>
		public string DebugManualStatus { get; private set; } = "空闲";

		/// <summary>
		/// 手动测试请求的结果内容（响应文本或错误信息，调试专用）。
		/// </summary>
		public string DebugManualMessage { get; private set; } = "";

		/// <summary>
		/// 发送手动测试请求（调试专用）。0=GET 直接请求；1=POST(JSON) 请求体按 JSON 表单发送；
		/// 2=POST(Pb) 由 URL 末段反推请求消息类型、请求体 JSON 转消息对象后走 Pb 通道发送。
		/// 请求会走模块既有入队/发送管道，因此自动进入最近请求记录。
		/// </summary>
		/// <param name="url">请求 URL。</param>
		/// <param name="method">请求模式（0 GET / 1 POST(JSON) / 2 POST(Pb)）。</param>
		/// <param name="postBody">POST 请求体（JSON 文本），仅 method 为 1/2 时生效。</param>
		public void SendDebugRequest(string url, int method, string postBody)
		{
			if (DebugManualRunning) return;

			if (string.IsNullOrWhiteSpace(url))
			{
				DebugManualStatus  = "参数错误";
				DebugManualMessage = "URL 不能为空";
				return;
			}

			SendDebugRequestAsync(url, method, postBody).Forget();
		}

		/// <summary>
		/// 手动测试请求异步执行体。
		/// </summary>
		/// <param name="url">请求 URL。</param>
		/// <param name="method">请求模式（0 GET / 1 POST(JSON) / 2 POST(Pb)）。</param>
		/// <param name="postBody">POST 请求体（JSON 文本）。</param>
		private async UniTaskVoid SendDebugRequestAsync(string url, int method, string postBody)
		{
			DebugManualRunning = true;
			DebugManualStatus  = "请求中";
			DebugManualMessage = "";

			try
			{
				string responseText;
				if (method == 2)
				{
					// Pb 模式：URL 末段反推请求消息类型（与 ConvertToSnakeCase 互逆约定），请求体 JSON 转消息对象后走 Pb 通道
					var parts     = url.Split('/', StringSplitOptions.RemoveEmptyEntries);
					var typeName  = SnakeToPascal(parts.Length > 0 ? parts[^1] : string.Empty);
					var messageType = MessageIdRegistry.GetTypeByName(typeName);
					if (messageType == null)
					{
						DebugManualStatus  = "参数错误";
						DebugManualMessage = $"无法从 URL 反推请求消息类型：{typeName} 未注册（约定：URL 末段为消息名的 snake_case）";
						return;
					}

					MessageObject reqObj;
					try
					{
						reqObj = UtilityAOT.Json.ToObject(messageType, string.IsNullOrWhiteSpace(postBody) ? "{}" : postBody) as MessageObject;
					}
					catch (Exception e)
					{
						DebugManualStatus  = "参数错误";
						DebugManualMessage = $"请求体不是合法的 JSON：{e.Message}";
						return;
					}

					if (reqObj == null)
					{
						DebugManualStatus  = "参数错误";
						DebugManualMessage = "请求体反序列化结果为空";
						return;
					}

					var webBufferResult = await PostPbReqAsync(url, reqObj, m_barrier.Token);
					responseText = webBufferResult.IsNull() ? "（Pb 请求未返回结果）" : FormatPbEnvelope(webBufferResult.Result);
				}
				else if (method == 1)
				{
					Dictionary<string, object> form = null;
					if (!string.IsNullOrWhiteSpace(postBody))
					{
						try
						{
							form = UtilityAOT.Json.ToObject<Dictionary<string, object>>(postBody);
						}
						catch (Exception)
						{
							DebugManualStatus  = "参数错误";
							DebugManualMessage = "POST 请求体不是合法的 JSON 对象";
							return;
						}
					}

					var result = await PostToStringAsync(url, form, m_barrier.Token);
					responseText = result?.Result;
				}
				else
				{
					var result = await GetToStringAsync(url, m_barrier.Token);
					responseText = result?.Result;
				}

				DebugManualStatus  = "成功";
				DebugManualMessage = TruncateManualResult(responseText);
			}
			catch (OperationCanceledException)
			{
				DebugManualStatus  = "已取消";
				DebugManualMessage = "";
			}
			catch (Exception e)
			{
				DebugManualStatus  = "失败";
				DebugManualMessage = e.Message;
			}
			finally
			{
				DebugManualRunning = false;
			}
		}

		/// <summary>
		/// snake_case 转 PascalCase（与 <c>ConvertToSnakeCase</c> 互逆），用于由 URL 末段反推消息类型名。
		/// </summary>
		/// <param name="snake">snake_case 文本（如 req_user_login）。</param>
		/// <returns>PascalCase 文本（如 ReqUserLogin）。</returns>
		private static string SnakeToPascal(string snake)
		{
			if (string.IsNullOrEmpty(snake)) return string.Empty;

			var sb = new StringBuilder(snake.Length);
			foreach (var part in snake.Split('_'))
			{
				if (part.Length == 0) continue;

				sb.Append(char.ToUpperInvariant(part[0]));
				if (part.Length > 1) sb.Append(part, 1, part.Length - 1);
			}

			return sb.ToString();
		}

		/// <summary>
		/// 截断手动测试请求结果文本。
		/// </summary>
		/// <param name="text">原始结果文本。</param>
		/// <returns>截断后的文本。</returns>
		private static string TruncateManualResult(string text)
		{
			if (string.IsNullOrEmpty(text)) return "(空响应)";
			return text.Length <= 2000 ? text : text.Substring(0, 2000) + $"\n...（已截断，共 {text.Length} 字符）";
		}

		/// <summary>
		/// 清空手动测试请求的状态与结果（调试专用）。
		/// </summary>
		public void ClearDebugManualResult()
		{
			DebugManualStatus  = "空闲";
			DebugManualMessage = "";
		}

		#endregion
	}
}
#endif

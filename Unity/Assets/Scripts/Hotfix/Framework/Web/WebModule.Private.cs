using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Network;
using UnityEngine.Networking;

namespace Hotfix.Framework.Web
{
	/// <summary>
	/// 凭证请求禁止重定向，不进入编辑器请求录制和回放，错误仅保留状态码。
	/// </summary>
	public partial class WebModule
	{
		/// <summary>
		/// 发送带凭证的二进制协议请求。
		/// </summary>
		/// <param name="url">请求地址。</param>
		/// <param name="message">消息体。</param>
		/// <param name="token">调用者生命周期。</param>
		/// <typeparam name="T">响应类型。</typeparam>
		/// <returns>解码后的响应。</returns>
		public async UniTask<T> PostPrivateAsync<T>(string url, MessageObject message, CancellationToken token)
			where T : MessageObject, IResponseMessage
		{
			var data = await SendPrivateAsync(url, EncodePb(message), PB_CONTENT_TYPE, token);
			try
			{
				return DecodePb<T>(url, data);
			}
			catch (Exception)
			{
				// 普通协议解析异常含正文片段，不能把原始异常传出。
				throw new InvalidOperationException("登录服务响应格式错误。");
			}
		}

		/// <summary>
		/// 发送一次私密 HTTP 请求。关闭窗口或模块销毁时中止在途操作。
		/// </summary>
		/// <param name="url">请求地址。</param>
		/// <param name="body">请求体，空引用代表 GET。</param>
		/// <param name="contentType">请求体的媒体类型。</param>
		/// <param name="token">调用者生命周期。</param>
		/// <returns>响应字节。</returns>
		public async UniTask<byte[]> SendPrivateAsync(string url, byte[] body, string contentType, CancellationToken token)
		{
			m_barrier.Token.ThrowIfCancellationRequested();
			token.ThrowIfCancellationRequested();
			using var inFlight = m_barrier.Register();
			using var linked = CancellationTokenSource.CreateLinkedTokenSource(m_barrier.Token, token);
			using var request = new UnityWebRequest(url, body == null ? UnityWebRequest.kHttpVerbGET : UnityWebRequest.kHttpVerbPOST);
			try
			{
				request.downloadHandler = new DownloadHandlerBuffer();
				request.timeout = Math.Max(1, (int)Math.Ceiling(ReqTimeout.TotalSeconds));
				request.redirectLimit = 0;
				if (body != null)
				{
					request.uploadHandler = new UploadHandlerRaw(body);
					request.SetRequestHeader("Content-Type", contentType);
				}

				await request.SendWebRequest().WithCancellation(linked.Token);
				linked.Token.ThrowIfCancellationRequested();
				if (request.responseCode != 200) throw new InvalidOperationException();
				return request.downloadHandler.data;
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (Exception)
			{
				linked.Token.ThrowIfCancellationRequested();
				if (request.responseCode is 401 or 403) throw new UnauthorizedAccessException("凭证无效或已过期。");
				throw new InvalidOperationException($"登录服务请求失败，HTTP 状态码 {request.responseCode}。");
			}
		}
	}
}

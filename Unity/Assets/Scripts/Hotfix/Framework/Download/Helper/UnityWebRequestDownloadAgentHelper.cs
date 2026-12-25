using System;
using System.Globalization;
using UnityEngine.Networking;
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Download
{
	/// <summary>
	/// 使用 UnityWebRequest 实现的下载代理辅助器：下载指定地址数据，支持断点续传，广播进度与完成事件。
	/// </summary>
	public sealed class UnityWebRequestDownloadAgentHelper
	{
		/// <summary>
		/// 缓存目标数据的字节数组。
		/// </summary>
		internal readonly byte[] m_CachedBytes = new byte[DownloadModule.CACHED_BYTES_LENGTH];

		/// <summary>
		/// 记录是否已销毁。
		/// </summary>
		internal bool m_Disposed;

		/// <summary>
		/// Unity WebRequest。
		/// </summary>
		internal UnityWebRequest m_UnityWebRequest;

		/// <summary>
		/// 事件管理模块。
		/// </summary>
		private readonly EventModule m_eventModule = ModuleManager.GetModule<EventModule>();

		/// <summary>
		/// 当前请求使用的处理器，防止复用代理后接收旧请求的事件。
		/// </summary>
		internal DownloadHandler Handler { get; private set; }

		/// <summary>
		/// 等待分发的结束事件。
		/// </summary>
		internal GameEventArgs PendingEvent { get; private set; }

		/// <summary>
		/// 完整响应需要从文件起点写入。
		/// </summary>
		internal bool IsFullResponse { get; private set; }

		/// <summary>
		/// 已验证的响应版本。
		/// </summary>
		internal string ETag { get; private set; }

		/// <summary>
		/// 文件总长，未知时为空。
		/// </summary>
		internal long? Total { get; private set; }

		/// <summary>
		/// 原地址，仅在版本不符时重新请求整包。
		/// </summary>
		private string m_uri;

		/// <summary>
		/// 断点记录的强标签。
		/// </summary>
		private string m_ifRange;

		/// <summary>
		/// 请求的首字节位置。
		/// </summary>
		private long? m_from;

		/// <summary>
		/// 请求的末字节位置。
		/// </summary>
		private long? m_to;

		/// <summary>
		/// 本次响应的预期字节数。
		/// </summary>
		private long? m_expected;

		/// <summary>
		/// 已交给下载代理的字节数。
		/// </summary>
		private long m_received;

		/// <summary>
		/// 拒绝当前响应的原因。
		/// </summary>
		private string m_error;

		/// <summary>
		/// 仅带版本的续传可以退回一次整包请求。
		/// </summary>
		private bool m_retryFull;

		/// <summary>
		/// 仅续传请求收到 416 时允许代理从头下载一次。
		/// </summary>
		internal bool ShouldRetryRange => m_from.HasValue && m_UnityWebRequest != null && m_UnityWebRequest.isDone &&
		                                  PendingEvent == null && m_UnityWebRequest.responseCode == DownloadModule.RANGE_NOT_SATISFIABLE_ERROR_CODE;

		/// <summary>
		/// 请求结束后再重试或通知代理，避免在接收数据时释放请求。
		/// </summary>
		public void OnUpdate()
		{
			if (m_UnityWebRequest == null || !m_UnityWebRequest.isDone || PendingEvent != null) return;

			var request = m_UnityWebRequest;
			if (request.result == UnityWebRequest.Result.Success && m_received == 0) TryAcceptData(0);

			if (m_retryFull)
			{
				var uri = m_uri;
				Reset();
				try
				{
					Download(uri);
					return;
				}
				catch (Exception exception)
				{
					ReportError(false, exception.Message);
					return;
				}
			}

			if (request.responseCode == DownloadModule.RANGE_NOT_SATISFIABLE_ERROR_CODE)
			{
				ReportError(false, DownloadModule.RANGE_NOT_SATISFIABLE_ERROR_CODE.ToString(CultureInfo.InvariantCulture));
				return;
			}

			if (m_error != null || request.result != UnityWebRequest.Result.Success)
			{
				ReportError(false, m_error ?? request.error ?? "下载请求失败");
				return;
			}

			if ((m_expected.HasValue && m_received != m_expected.Value) || (ulong)m_received != request.downloadedBytes)
			{
				ReportError(false, "下载响应的实际长度不符合预期");
				return;
			}

			var complete = DownloadAgentHelperCompleteEventArgs.Create(this, m_received);
			PendingEvent = complete;
			m_eventModule.Broadcast(complete);
		}

		/// <summary>
		/// 记录并发送本次请求唯一的失败事件。
		/// </summary>
		/// <param name="delete">是否清理临时文件。</param>
		/// <param name="message">失败原因。</param>
		private void ReportError(bool delete, string message)
		{
			var error    = DownloadAgentHelperErrorEventArgs.Create(this, delete, message);
			PendingEvent = error;
			m_eventModule.Broadcast(error);
		}

		/// <summary>
		/// 在复制首块之前校验响应，并限制后续数据总量。
		/// </summary>
		/// <param name="dataLength">本块长度，空响应传零。</param>
		/// <returns>是否允许交给代理写盘。</returns>
		internal bool TryAcceptData(int dataLength)
		{
			if (m_error != null) return false;

			if (m_received == 0 && !ValidateResponse())
			{
				m_error = "下载响应的状态、区间或版本不符合请求";
				return false;
			}

			if (dataLength > (m_expected ?? long.MaxValue) - m_received)
			{
				m_error = "下载数据超过声明长度";
				return false;
			}

			m_received += dataLength;
			return true;
		}

		/// <summary>
		/// 校验服务器响应，确定文件的起点、总长与版本。
		/// </summary>
		/// <returns>是否接受响应。</returns>
		private bool ValidateResponse()
		{
			var request  = m_UnityWebRequest;
			var encoding = request.GetResponseHeader(DownloadModule.CONTENT_ENCODING_HEADER);
			if (encoding != null && !string.Equals(encoding, DownloadModule.IDENTITY_ENCODING, StringComparison.OrdinalIgnoreCase))
				return false;

			var length = request.GetResponseHeader(DownloadModule.CONTENT_LENGTH_HEADER);
			if (length != null)
			{
				if (!TryReadLength(length, out var size)) return false;
				m_expected = size;
			}

			var range = request.GetResponseHeader(DownloadModule.CONTENT_RANGE_HEADER);
			var etag  = request.GetResponseHeader(DownloadModule.ETAG_HEADER);
			if (request.responseCode == DownloadModule.OK_CODE && !m_to.HasValue && range == null)
			{
				Total          = m_expected;
				ETag           = DownloadResumeRecord.IsStrongETag(etag) ? etag : null;
				IsFullResponse = true;
				return true;
			}

			if (request.responseCode != DownloadModule.PARTIAL_CONTENT_CODE || !m_from.HasValue || !ValidateRange(range)) return false;

			if (m_ifRange != null && !string.Equals(m_ifRange, etag, StringComparison.Ordinal))
			{
				m_retryFull = true;
				return false;
			}

			ETag = m_ifRange;
			return true;
		}

		/// <summary>
		/// 单段响应必须给出确定的总长，末字节也算在区间内。
		/// </summary>
		/// <param name="range">服务器返回的字节区间。</param>
		/// <returns>是否精确匹配请求与已知总长。</returns>
		private bool ValidateRange(string range)
		{
			if (range == null || !range.StartsWith(DownloadModule.RANGE_UNIT + " ", StringComparison.OrdinalIgnoreCase)) return false;

			var start = DownloadModule.RANGE_UNIT.Length + 1;
			var dash  = range.IndexOf('-', start);
			var slash = range.IndexOf('/', start);
			if (dash <= start || slash <= dash) return false;

			if (!TryReadLength(range.Substring(start, dash - start), out var first) ||
			    !TryReadLength(range.Substring(dash + 1, slash - dash - 1), out var last) ||
			    !TryReadLength(range.Substring(slash + 1), out var total)) return false;

			if (first != m_from || first > last || last >= total || last != (m_to ?? total - 1)) return false;
			if (Total.HasValue && Total != total) return false;

			var size = last - first + 1;
			if (m_expected.HasValue && m_expected != size) return false;

			m_expected = size;
			Total      = total;
			return true;
		}

		/// <summary>
		/// 长度只接受十进制数字。
		/// </summary>
		/// <param name="text">待解析的字段。</param>
		/// <param name="value">字节数。</param>
		/// <returns>是否解析成功。</returns>
		private static bool TryReadLength(string text, out long value) =>
			long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);

		/// <summary>
		/// 通过下载代理辅助器下载指定地址的数据。
		/// </summary>
		/// <param name="downloadUri">下载地址。</param>
		public void Download(string downloadUri) => Send(downloadUri, null, null, null, null);

		/// <summary>
		/// 通过下载代理辅助器下载指定地址的数据。
		/// </summary>
		/// <param name="downloadUri">下载地址。</param>
		/// <param name="fromPosition">下载数据起始位置。</param>
		public void Download(string downloadUri, long fromPosition) => Send(downloadUri, fromPosition, null, null, null);

		/// <summary>
		/// 通过下载代理辅助器下载指定地址的数据。
		/// </summary>
		/// <param name="downloadUri">下载地址。</param>
		/// <param name="fromPosition">下载数据起始位置。</param>
		/// <param name="toPosition">下载数据结束位置。</param>
		public void Download(string downloadUri, long fromPosition, long toPosition) => Send(downloadUri, fromPosition, toPosition, null, null);

		/// <summary>
		/// 使用已验证的断点记录请求剩余数据。
		/// </summary>
		/// <param name="downloadUri">下载地址。</param>
		/// <param name="fromPosition">起点。</param>
		/// <param name="ifRange">强标签。</param>
		/// <param name="total">记录中的文件总长。</param>
		internal void Download(string downloadUri, long fromPosition, string ifRange, long total) =>
			Send(downloadUri, fromPosition, null, ifRange, total);

		/// <summary>
		/// 创建请求并按需设置下载区间与版本条件。
		/// </summary>
		/// <param name="uri">请求地址。</param>
		/// <param name="from">起点。</param>
		/// <param name="to">终点。</param>
		/// <param name="ifRange">强标签。</param>
		/// <param name="total">文件总长。</param>
		private void Send(string uri, long? from, long? to, string ifRange, long? total)
		{
			if (m_UnityWebRequest != null) Reset();

			m_uri                             = uri;
			m_from                            = from;
			m_to                              = to;
			m_ifRange                         = ifRange;
			Total                             = total;
			Handler                           = new DownloadHandler(this);
			m_UnityWebRequest                 = new UnityWebRequest(uri);
			m_UnityWebRequest.downloadHandler = Handler;

			if (from.HasValue)
			{
				m_UnityWebRequest.SetRequestHeader(DownloadModule.RANGE_HEADER, $"{DownloadModule.RANGE_UNIT}={from}-{to}");
				if (ifRange != null) m_UnityWebRequest.SetRequestHeader(DownloadModule.IF_RANGE_HEADER, ifRange);
			}

			m_UnityWebRequest.SendWebRequest();
		}

		/// <summary>
		/// 重置下载代理辅助器。
		/// </summary>
		public void Reset()
		{
			if (m_UnityWebRequest != null)
			{
				m_UnityWebRequest.Abort();
				m_UnityWebRequest.Dispose();
				m_UnityWebRequest = null;
			}

			m_uri          = null;
			m_ifRange      = null;
			m_from         = null;
			m_to           = null;
			m_expected     = null;
			m_received     = 0;
			m_error        = null;
			m_retryFull    = false;
			IsFullResponse = false;
			ETag           = null;
			Total          = null;
			PendingEvent   = null;
			Handler        = null;

			Array.Clear(m_CachedBytes, 0, DownloadModule.CACHED_BYTES_LENGTH);
		}

		/// <summary>
		/// 释放资源。
		/// </summary>
		public void Dispose() => Dispose(true);

		/// <summary>
		/// 释放资源。
		/// </summary>
		/// <param name="disposing">释放资源标记。</param>
		private void Dispose(bool disposing)
		{
			if (m_Disposed) return;

			if (disposing && m_UnityWebRequest != null)
			{
				m_UnityWebRequest.Dispose();
				m_UnityWebRequest = null;
			}

			m_Disposed = true;
		}
	}
}
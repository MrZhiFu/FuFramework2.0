using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Security.Cryptography;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Download
{
	/// <summary>
	/// 下载代理独占临时文件期间，记录已刷盘的前缀及其版本。
	/// </summary>
	internal static class DownloadResumeRecord
	{
		/// <summary>
		/// 仅接受能原样放入请求头的带引号强标签。
		/// </summary>
		/// <param name="value">服务器返回的实体标签。</param>
		/// <returns>能否用作续传条件。</returns>
		internal static bool IsStrongETag(string value)
		{
			if (value == null || value.Length < 2 || value.Length > DownloadModule.MAX_ETAG_LENGTH) return false;
			if (value[0] != '"' || value[value.Length - 1] != '"') return false;

			for (var i = 1; i < value.Length - 1; i++)
			{
				var c = value[i];
				if (c < '!' || c > '~' || c == '"') return false;
			}

			return true;
		}

		/// <summary>
		/// 核对记录与已打开临时文件的长度、请求地址。
		/// </summary>
		/// <param name="tempPath">临时文件路径。</param>
		/// <param name="uri">原始请求地址。</param>
		/// <param name="length">流的当前长度。</param>
		/// <param name="etag">可用于续传的强标签。</param>
		/// <param name="total">完整文件的字节数。</param>
		/// <returns>能否继续使用现有前缀。</returns>
		internal static bool TryLoad(string tempPath, string uri, long length, out string etag, out long total)
		{
			etag  = null;
			total = 0;
			if (length <= 0 || string.IsNullOrEmpty(uri) || !File.Exists(tempPath)) return false;

			try
			{
				var fields = ReadRecord(tempPath + DownloadModule.RESUME_SUFFIX);
				if (fields == null || fields[1] != Digest(uri)) return false;
				if (fields[2] != length.ToString(CultureInfo.InvariantCulture) || !IsStrongETag(fields[4])) return false;
				if (!long.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out var size) || size <= length) return false;

				etag  = fields[4];
				total = size;
				return true;
			}
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				return false;
			}
		}

		/// <summary>
		/// 只发布完整记录，同名的其他文件不允许替换。
		/// </summary>
		/// <param name="tempPath">临时文件路径。</param>
		/// <param name="uri">原始请求地址。</param>
		/// <param name="length">已经刷盘的字节数。</param>
		/// <param name="etag">响应的强标签。</param>
		/// <param name="total">完整文件的字节数。</param>
		/// <returns>记录是否已保存。</returns>
		internal static bool TrySave(string tempPath, string uri, long length, string etag, long total)
		{
			if (length <= 0 || length >= total || !IsStrongETag(etag) || string.IsNullOrEmpty(uri) || !File.Exists(tempPath)) return false;

			var path    = tempPath + DownloadModule.RESUME_SUFFIX;
			var staging = path + "." + Guid.NewGuid().ToString("N");
			var created = false;
			try
			{
				var body  = FormattableString.Invariant($"{DownloadModule.RESUME_FORMAT}\n{Digest(uri)}\n{length}\n{total}\n{etag}");
				var bytes = Encoding.UTF8.GetBytes(body + "\n" + Digest(body));

				using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
				{
					created = true;
					stream.Write(bytes, 0, bytes.Length);
					stream.Flush(true);
				}

				if (!TryInvalidate(tempPath)) return false;
				File.Move(staging, path);
				created = false;
				return true;
			}
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				return false;
			}
			finally
			{
				try
				{
					if (created) File.Delete(staging);
				}
				catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
				{
					// 随机中间文件不会被当成续传记录。
				}
			}
		}

		/// <summary>
		/// 在改写前缀前移除有效记录，损坏或无关的文件原样保留。
		/// </summary>
		/// <param name="tempPath">临时文件路径。</param>
		/// <returns>是否已排除复用旧记录的可能。</returns>
		internal static bool TryInvalidate(string tempPath)
		{
			var path = tempPath + DownloadModule.RESUME_SUFFIX;
			try
			{
				if (ReadRecord(path) != null) File.Delete(path);
				return true;
			}
			catch (FileNotFoundException)
			{
				return true;
			}
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				return false;
			}
		}

		/// <summary>
		/// 限制读取大小，校验格式标识和末行摘要。
		/// </summary>
		/// <param name="path">记录路径。</param>
		/// <returns>有效字段，格式不符时返回空引用。</returns>
		private static string[] ReadRecord(string path)
		{
			using var file = File.OpenRead(path);
			if (file.Length > DownloadModule.MAX_RESUME_BYTES) return null;

			using var reader = new StreamReader(file, Encoding.UTF8, false);
			var text         = reader.ReadToEnd();
			var fields       = text.Split('\n');
			if (fields.Length != 6 || fields[0] != DownloadModule.RESUME_FORMAT) return null;

			return fields[5] == Digest(text.Substring(0, text.LastIndexOf('\n'))) ? fields : null;
		}

		/// <summary>
		/// 计算地址或记录正文的摘要，避免在记录中保存请求参数。
		/// </summary>
		/// <param name="value">待计算的文本。</param>
		/// <returns>摘要的 Base64 表示。</returns>
		private static string Digest(string value)
		{
			using var sha = SHA256.Create();
			return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
		}
	}
}

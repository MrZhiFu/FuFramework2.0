// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Download
{
	/// <summary>
	/// 下载管理模块——常量分部：下载运行时参数（单一事实源）。
	/// </summary>
	public sealed partial class DownloadModule
	{
		#region 任务参数

		/// <summary>
		/// 默认下载任务优先级。
		/// </summary>
		internal const int DEFAULT_PRIORITY = 0;

		/// <summary>
		/// 下载代理辅助器个数。
		/// </summary>
		private const int DOWNLOAD_AGENT_HELPER_COUNT = 3;

		/// <summary>
		/// 下载超时（秒）：OnInit 写入 Timeout 属性的初始值。
		/// </summary>
		internal const float TIMEOUT_SECONDS = 30f;

		/// <summary>
		/// 将缓冲区写入磁盘的临界大小（字节）：1 MiB，OnInit 写入 FlushSize 属性的初始值。
		/// </summary>
		internal const int FLUSH_SIZE_BYTES = 1024 * 1024;

		#endregion

		#region 网络与缓冲

		/// <summary>
		/// 完整响应的状态码。
		/// </summary>
		internal const int OK_CODE = 200;

		/// <summary>
		/// 分段响应的状态码。
		/// </summary>
		internal const int PARTIAL_CONTENT_CODE = 206;

		/// <summary>
		/// 请求的字节范围。
		/// </summary>
		internal const string RANGE_HEADER = "Range";

		/// <summary>
		/// 续传请求的版本条件。
		/// </summary>
		internal const string IF_RANGE_HEADER = "If-Range";

		/// <summary>
		/// 响应的实体标签。
		/// </summary>
		internal const string ETAG_HEADER = "ETag";

		/// <summary>
		/// 响应的字节范围。
		/// </summary>
		internal const string CONTENT_RANGE_HEADER = "Content-Range";

		/// <summary>
		/// 响应体长度。
		/// </summary>
		internal const string CONTENT_LENGTH_HEADER = "Content-Length";

		/// <summary>
		/// 响应体编码。
		/// </summary>
		internal const string CONTENT_ENCODING_HEADER = "Content-Encoding";

		/// <summary>
		/// 未压缩的响应体编码。
		/// </summary>
		internal const string IDENTITY_ENCODING = "identity";

		/// <summary>
		/// 下载范围的字节单位。
		/// </summary>
		internal const string RANGE_UNIT = "bytes";

		/// <summary>
		/// 下载临时文件后缀。
		/// </summary>
		internal const string DOWNLOAD_TEMP_SUFFIX = ".download";

		/// <summary>
		/// 临时文件旁的续传记录后缀。
		/// </summary>
		internal const string RESUME_SUFFIX = ".resume";

		/// <summary>
		/// 续传记录的格式标识和版本。
		/// </summary>
		internal const string RESUME_FORMAT = "FuDownload/1";

		/// <summary>
		/// 单条续传记录允许读取的最大字节数。
		/// </summary>
		internal const int MAX_RESUME_BYTES = 4096;

		/// <summary>
		/// 可用于续传的实体标签最大字符数，含引号。
		/// </summary>
		internal const int MAX_ETAG_LENGTH = 1024;

		/// <summary>
		/// HTTP 416 Range Not Satisfiable：断点续传时请求范围超出文件长度即此码，据此判定"文件已完整"。
		/// </summary>
		internal const int RANGE_NOT_SATISFIABLE_ERROR_CODE = 416;

		/// <summary>
		/// 下载辅助器收发缓存字节数组长度（4 KiB）。
		/// </summary>
		internal const int CACHED_BYTES_LENGTH = 1024 * 4;

		#endregion
	}
}

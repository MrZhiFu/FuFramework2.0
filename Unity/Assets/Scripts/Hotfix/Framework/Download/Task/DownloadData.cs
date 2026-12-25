using System.Threading;
using Cysharp.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Download
{
	/// <summary>
	/// 下载任务信息数据：包装一次异步下载的标签/URL/序列编号/用户自定义数据等信息。
	/// </summary>
	internal sealed class DownloadData
	{
		/// <summary>
		/// 当前下载的取消注册，任务结束时释放。
		/// </summary>
		private CancellationTokenRegistration m_registration;

		/// <summary>
		/// 下载任务的标签。
		/// </summary>
		public string Tag { get; private set; }

		/// <summary>
		/// 下载任务的URL。
		/// </summary>
		public string Url { get; private set; }

		/// <summary>
		/// 下载任务的序列编号。
		/// </summary>
		public int SerialId { get; private set; }

		/// <summary>
		/// 用户自定义数据。
		/// </summary>
		public object UserData { get; private set; }

		/// <summary>
		/// 下载任务的任务完成回调包装。
		/// </summary>
		public UniTaskCompletionSource<bool> Tcs { get; private set; }


		/// <summary>
		/// 初始化下载数据的新实例
		/// </summary>
		/// <param name="url">下载任务的URL。</param>
		/// <param name="tag">下载任务的标签。</param>
		/// <param name="serialId">下载任务的序列编号。</param>
		/// <param name="userData">用户自定义数据。</param>
		public DownloadData(string url, string tag, int serialId, object userData)
		{
			Url      = url;
			Tag      = tag;
			SerialId = serialId;
			UserData = userData;
			Tcs      = new UniTaskCompletionSource<bool>();
		}

		/// <summary>
		/// 取消可能来自工作线程，延后到主线程再移除任务。
		/// </summary>
		/// <param name="token">调用方的取消令牌。</param>
		/// <param name="module">登记此任务的下载模块。</param>
		internal void RegisterCancellation(CancellationToken token, DownloadModule module)
		{
			if (token.CanBeCanceled)
				m_registration = token.Register(() => UniTask.Post(() => module.CancelDownload(this)));
		}

		/// <summary>
		/// 唤醒等待方前释放取消注册，避免同步续体再次触发旧任务的取消通知。
		/// </summary>
		/// <param name="success">下载是否成功。</param>
		internal void Complete(bool success)
		{
			m_registration.Dispose();
			Tcs.TrySetResult(success);
		}
	}
}

using System;
using System.IO;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Download
{
	/// <summary>
	/// 下载代理：经 UnityWebRequest 辅助器下载文件，监听其进度事件驱动任务状态流转。
	/// </summary>
	internal sealed class DownloadAgent : ITaskAgent<DownloadTask>, IDisposable
	{
		/// 下载代理辅助器
		private readonly UnityWebRequestDownloadAgentHelper m_helper;

		/// 下载文件流
		private FileStream m_fileStream;

		/// 等待刷新的大小(将缓冲区写入磁盘的临界大小)
		private int m_waitFlushSize;

		/// <summary>
		/// 当前响应是否已经确定文件写入起点。
		/// </summary>
		private bool m_prepared;

		/// 是否已销毁
		private bool m_disposed;

		/// 事件管理模块
		private readonly EventModule m_eventModule = ModuleManager.GetModule<EventModule>();


		/// 下载开始委托
		public Action<DownloadAgent> m_DownloadAgentStart;

		/// 下载更新委托
		public Action<DownloadAgent, int> m_DownloadAgentUpdate;

		/// 下载成功委托
		public Action<DownloadAgent, long> m_DownloadAgentSuccess;

		/// 下载失败委托
		public Action<DownloadAgent, string> m_DownloadAgentFailure;


		/// <summary>
		/// 构造下载代理的新实例。
		/// </summary>
		/// <param name="downloadAgentHelper">下载代理辅助器。</param>
		public DownloadAgent(UnityWebRequestDownloadAgentHelper downloadAgentHelper)
		{
			downloadAgentHelper.CheckNull("[DownloadAgent]下载代理辅助器不能为空!");

			m_helper         = downloadAgentHelper;
			Task             = null;
			m_fileStream     = null;
			m_waitFlushSize  = 0;
			WaitTime         = 0f;
			StartLength      = 0L;
			DownloadedLength = 0L;
			SavedLength      = 0L;
			m_disposed       = false;

			m_DownloadAgentStart   = null;
			m_DownloadAgentUpdate  = null;
			m_DownloadAgentSuccess = null;
			m_DownloadAgentFailure = null;
		}

		/// <summary>
		/// 获取下载任务。
		/// </summary>
		public DownloadTask Task { get; private set; }

		/// <summary>
		/// 获取已经等待时间。
		/// </summary>
		public float WaitTime { get; private set; }

		/// <summary>
		/// 获取开始下载时已经存在的大小。
		/// </summary>
		public long StartLength { get; private set; }

		/// <summary>
		/// 获取本次已经下载的大小。
		/// </summary>
		public long DownloadedLength { get; private set; }

		/// <summary>
		/// 获取当前的大小。
		/// </summary>
		public long CurrentLength => StartLength + DownloadedLength;

		/// <summary>
		/// 获取已经存盘的大小。
		/// </summary>
		public long SavedLength { get; private set; }

		/// <summary>
		/// 初始化下载代理。
		/// </summary>
		public void Initialize()
		{
			m_eventModule.Subscribe<DownloadAgentHelperUpdateBytesEventArgs>(_OnDownloadAgentHelperUpdateBytes);
			m_eventModule.Subscribe<DownloadAgentHelperUpdateLengthEventArgs>(_OnDownloadAgentHelperUpdateLength);
			m_eventModule.Subscribe<DownloadAgentHelperCompleteEventArgs>(_OnDownloadAgentHelperComplete);
			m_eventModule.Subscribe<DownloadAgentHelperErrorEventArgs>(_OnDownloadAgentHelperError);
		}

		/// <summary>
		/// 下载代理轮询。
		/// </summary>
		/// <param name="deltaTime">逻辑帧间隔流逝时间，以秒为单位。</param>
		/// <param name="unscaledDeltaTime">无时间缩放的真实帧间隔流逝时间，以秒为单位。</param>
		public void Update(float deltaTime, float unscaledDeltaTime)
		{
			if (Task == null || Task.Token.IsCancellationRequested) return;

			if (m_helper.ShouldRetryRange)
			{
				try
				{
					m_helper.Reset();
					ClearPartialFile();
					m_prepared = false;
					WaitTime   = 0f;

					if (Task.Token.IsCancellationRequested) return;
					m_helper.Download(Task.DownloadUri);
				}
				catch (Exception exception)
				{
					Fail(exception.Message);
				}
				return;
			}

			m_helper.OnUpdate();

			// 检查Task是否为null，避免空引用异常
			if (Task == null || Task.Status != EDownloadTaskStatus.Doing) return;

			WaitTime += unscaledDeltaTime;
			if (WaitTime < DownloadModule.TIMEOUT_SECONDS) return;

			Fail("Timeout");
		}

		/// <summary>
		/// 关闭并清理下载代理。
		/// </summary>
		public void Shutdown()
		{
			Dispose();

			m_eventModule.Unsubscribe<DownloadAgentHelperUpdateBytesEventArgs>(_OnDownloadAgentHelperUpdateBytes);
			m_eventModule.Unsubscribe<DownloadAgentHelperUpdateLengthEventArgs>(_OnDownloadAgentHelperUpdateLength);
			m_eventModule.Unsubscribe<DownloadAgentHelperCompleteEventArgs>(_OnDownloadAgentHelperComplete);
			m_eventModule.Unsubscribe<DownloadAgentHelperErrorEventArgs>(_OnDownloadAgentHelperError);
		}

		/// <summary>
		/// 开始处理下载任务。
		/// </summary>
		/// <param name="task">要处理的下载任务。</param>
		/// <returns>开始处理任务的状态。</returns>
		public EStartTaskStatus Start(DownloadTask task)
		{
			task.CheckNull("[DownloadAgent] 任务不能为空.");
			if (task.Token.IsCancellationRequested) return EStartTaskStatus.HasToWait;

			Task        = task;
			Task.Status = EDownloadTaskStatus.Doing;

			try
			{
				var directory = Path.GetDirectoryName(Task.DownloadedFullPath);
				if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

				m_fileStream = new FileStream(Task.DownloadedFullPath + DownloadModule.DOWNLOAD_TEMP_SUFFIX, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);

				var length = m_fileStream.Length;
				var resume = DownloadResumeRecord.TryLoad(m_fileStream.Name, Task.DownloadUri, length, out var etag, out var total);

				StartLength      = resume ? length : 0L;
				SavedLength      = StartLength;
				DownloadedLength = 0L;

				var serialId = task.SerialId;
				m_DownloadAgentStart?.Invoke(this);

				// 已绑定的任务由主线程取消通知统一摘除，避免在启动过程中重新入队。
				if (!ReferenceEquals(Task, task) || task.SerialId != serialId || task.Token.IsCancellationRequested)
					return EStartTaskStatus.CanResume;

				if (resume)
					m_helper.Download(Task.DownloadUri, StartLength, etag, total);
				else
					m_helper.Download(Task.DownloadUri);

				return EStartTaskStatus.CanResume;
			}
			catch (Exception exception)
			{
				Fail(exception.Message);
				return EStartTaskStatus.UnknownError;
			}
		}

		/// <summary>
		/// 在首次写入或空文件完成前确定本次文件起点。
		/// </summary>
		private void PrepareFile()
		{
			if (m_prepared) return;

			if (m_helper.IsFullResponse)
				ClearPartialFile();
			else
				m_fileStream.Position = StartLength;

			m_prepared = true;
		}

		/// <summary>
		/// 先使旧版本记录失效，再清空临时文件和续传进度。
		/// </summary>
		private void ClearPartialFile()
		{
			if (!DownloadResumeRecord.TryInvalidate(m_fileStream.Name))
				throw new IOException("无法清除旧的下载版本记录");

			m_fileStream.SetLength(0L);
			m_fileStream.Position = 0L;

			StartLength      = 0L;
			SavedLength      = 0L;
			DownloadedLength = 0L;
			m_waitFlushSize  = 0;
		}

		/// <summary>
		/// 只记录实际写入并刷新到磁盘的同版本前缀。
		/// </summary>
		private void FlushPrefix()
		{
			m_fileStream.Flush();
			m_waitFlushSize = 0;

			if (m_helper.ETag != null && m_helper.Total.HasValue && m_fileStream.Length == SavedLength)
				DownloadResumeRecord.TrySave(m_fileStream.Name, Task.DownloadUri, SavedLength, m_helper.ETag, m_helper.Total.Value);
		}

		/// <summary>
		/// 在辅助器清空响应头前保存断点。
		/// </summary>
		private void CloseFile()
		{
			try
			{
				using var file = m_fileStream;
				if (file != null && m_waitFlushSize > 0 && Task != null) FlushPrefix();
			}
			catch (IOException exception)
			{
				FuLogger.LogWarning($"保存下载断点失败：{exception.Message}");
			}
			finally
			{
				m_fileStream    = null;
				m_prepared      = false;
				m_waitFlushSize = 0;
				m_helper.Reset();
			}
		}

		/// <summary>
		/// 统一处理代理内部异常，确保事件参数归还。
		/// </summary>
		/// <param name="message">失败原因。</param>
		private void Fail(string message)
		{
			var error = DownloadAgentHelperErrorEventArgs.Create(this, false, message);
			try
			{
				_OnDownloadAgentHelperError(error);
			}
			finally
			{
				ReferencePool.Recycle(error);
			}
		}

		/// <summary>
		/// 重置下载代理。
		/// </summary>
		public void Reset()
		{
			CloseFile();

			Task             = null;
			m_waitFlushSize  = 0;
			WaitTime         = 0f;
			StartLength      = 0L;
			DownloadedLength = 0L;
			SavedLength      = 0L;
		}

		/// <summary>
		/// 释放资源。
		/// </summary>
		public void Dispose()
		{
			if (m_disposed) return;

			CloseFile();
			m_disposed = true;

			// ReSharper disable once GCSuppressFinalizeForTypeWithoutDestructor
			GC.SuppressFinalize(this);
		}

		/// <summary>
		/// 同一个代理会复用辅助器，排队中的旧请求事件不能写入新任务。
		/// </summary>
		/// <param name="source">事件来源。</param>
		/// <param name="args">当前分发的事件。</param>
		/// <returns>是否属于当前请求。</returns>
		private bool IsOwnEvent(object source, GameEventArgs args)
		{
			// 取消通知和已排队的响应可能在同一帧抵达。
			if (Task == null || Task.Token.IsCancellationRequested) return false;
			if (ReferenceEquals(source, this)) return true;
			if (ReferenceEquals(source, m_helper)) return ReferenceEquals(args, m_helper.PendingEvent);
			return source is DownloadHandler handler && ReferenceEquals(handler, m_helper.Handler);
		}

		/// <summary>
		/// 下载代理辅助器更新数据流事件回调。
		/// </summary>
		private void _OnDownloadAgentHelperUpdateBytes(GameEventArgs eventArgs)
		{
			if (eventArgs is not DownloadAgentHelperUpdateBytesEventArgs e) return;
			if (!IsOwnEvent(e.Source, e)) return;

			WaitTime = 0f;

			try
			{
				PrepareFile();
				m_fileStream.Write(e.GetBytes(), e.Offset, e.Length);
				m_waitFlushSize += e.Length;
				SavedLength     += e.Length;

				if (m_waitFlushSize >= DownloadModule.FLUSH_SIZE_BYTES) FlushPrefix();
			}
			catch (Exception exception)
			{
				Fail(exception.Message);
			}
		}

		/// <summary>
		/// 下载代理辅助器更新数据大小事件回调。
		/// </summary>
		private void _OnDownloadAgentHelperUpdateLength(GameEventArgs gameEventArgs)
		{
			if (gameEventArgs is not DownloadAgentHelperUpdateLengthEventArgs e) return;
			if (!IsOwnEvent(e.Source, e)) return;

			WaitTime         =  0f;
			DownloadedLength += e.DeltaLength;
			m_DownloadAgentUpdate?.Invoke(this, e.DeltaLength);
		}

		/// <summary>
		/// 下载代理辅助器完成事件回调。
		/// </summary>
		private void _OnDownloadAgentHelperComplete(GameEventArgs gameEventArgs)
		{
			if (gameEventArgs is not DownloadAgentHelperCompleteEventArgs e) return;
			if (!IsOwnEvent(e.Source, e)) return;

			WaitTime = 0f;
			try
			{
				PrepareFile();
				m_fileStream.Flush();
				if (DownloadedLength != e.Length || SavedLength != CurrentLength || m_fileStream.Length != CurrentLength ||
				    (m_helper.Total.HasValue && CurrentLength != m_helper.Total.Value))
					throw new IOException("下载进度、文件长度与响应不一致");

				var tempPath = m_fileStream.Name;
				if (!DownloadResumeRecord.TryInvalidate(tempPath))
					throw new IOException("无法清除下载版本记录");

				m_fileStream.Dispose();
				m_fileStream = null;
				m_helper.Reset();

				if (File.Exists(Task.DownloadedFullPath))
					File.Replace(tempPath, Task.DownloadedFullPath, null);
				else
					File.Move(tempPath, Task.DownloadedFullPath);
			}
			catch (Exception exception)
			{
				Fail(exception.Message);
				return;
			}

			Task.Status = EDownloadTaskStatus.Done;
			Task.Done   = true;

			// 只在Task不为null时触发成功事件
			m_DownloadAgentSuccess?.Invoke(this, e.Length);
		}

		/// <summary>
		/// 下载代理辅助器错误事件回调。
		/// </summary>
		private void _OnDownloadAgentHelperError(GameEventArgs gameEventArgs)
		{
			if (gameEventArgs is not DownloadAgentHelperErrorEventArgs e) return;
			if (!IsOwnEvent(e.Source, e)) return;

			if (e.DeleteDownloading && m_fileStream != null)
			{
				m_waitFlushSize = 0;
				DownloadResumeRecord.TryInvalidate(m_fileStream.Name);
			}

			CloseFile();

			// 检查Task是否为null，避免空引用异常
			if (Task != null)
			{
				if (e.DeleteDownloading)
					File.Delete(Task.DownloadedFullPath + DownloadModule.DOWNLOAD_TEMP_SUFFIX);

				Task.Status = EDownloadTaskStatus.Error;
				Task.Done   = true;

				// 只在Task不为null时触发失败事件
				m_DownloadAgentFailure?.Invoke(this, e.ErrorMessage);
			}
		}
	}
}
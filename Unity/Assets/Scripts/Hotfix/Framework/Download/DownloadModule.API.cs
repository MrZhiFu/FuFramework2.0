using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Download
{
	/// <summary>
	/// 下载管理模块公共 API：配置属性（暂停/写盘临界/超时）与代理/任务数量查询，
	/// 任务添加/移除/信息查询与当前下载速度。
	/// </summary>
	public sealed partial class DownloadModule : ModuleBase
	{

		/// <summary>
		/// 获取或设置是否暂停任务池调度。
		/// 暂停后仅停止每帧调用下载代理的 Update（任务起停调度、完成判定与超时计时一并冻结），
		/// 不暂停引擎驱动的网络收发：DownloadHandler.ReceiveData 仍持续接收数据、写盘并广播进度事件，
		/// 因此暂停期间带宽占用与磁盘写入照常发生。
		/// 如需真正中断网络传输，应移除任务以中止 UnityWebRequest，再按断点续传重新发起。
		/// </summary>
		public bool Paused
		{
			get => m_taskPool.Paused;
			set => m_taskPool.Paused = value;
		}

		/// <summary>
		/// 获取下载代理总数量。
		/// </summary>
		public int TotalAgentCount => m_taskPool.TotalAgentCount;

		/// <summary>
		/// 获取可用下载代理数量。
		/// </summary>
		public int FreeAgentCount => m_taskPool.FreeAgentCount;

		/// <summary>
		/// 获取工作中下载代理数量。
		/// </summary>
		public int WorkingAgentCount => m_taskPool.WorkingAgentCount;

		/// <summary>
		/// 获取等待下载任务数量。
		/// </summary>
		public int WaitingTaskCount => m_taskPool.WaitingTaskCount;

		/// <summary>
		/// 获取当前下载速度。
		/// </summary>
		public float CurrentSpeed => m_downloadCounter.CurrentSpeed;

		#region 获取下载任务信息

		/// <summary>
		/// 根据下载任务的序列编号获取下载任务的信息。
		/// </summary>
		/// <param name="serialId">要获取信息的下载任务的序列编号。</param>
		/// <returns>下载任务的信息。</returns>
		public TaskInfo GetDownloadInfo(int serialId) => m_taskPool.GetTaskInfo(serialId);

		/// <summary>
		/// 根据下载任务的标签获取下载任务的信息。
		/// </summary>
		/// <param name="taskTag">要获取信息的下载任务的标签。</param>
		/// <returns>下载任务的信息。</returns>
		public TaskInfo[] GetDownloadInfos(string taskTag) => m_taskPool.GetTaskInfos(taskTag);

		/// <summary>
		/// 根据下载任务的标签获取下载任务的信息。
		/// </summary>
		/// <param name="taskTag">要获取信息的下载任务的标签。</param>
		/// <param name="results">下载任务的信息。</param>
		public void GetDownloadInfos(string taskTag, List<TaskInfo> results) => m_taskPool.GetTaskInfos(taskTag, results);

		/// <summary>
		/// 获取所有下载任务的信息。
		/// </summary>
		/// <returns>所有下载任务的信息。</returns>
		public TaskInfo[] GetAllDownloadInfos() => m_taskPool.GetAllTaskInfos();

		/// <summary>
		/// 获取所有下载任务的信息。
		/// </summary>
		/// <param name="results">所有下载任务的信息。</param>
		public void GetAllDownloadInfos(List<TaskInfo> results) => m_taskPool.GetAllTaskInfos(results);

		#endregion

		#region 添加下载任务

		/// <summary>
		/// 异步增加下载任务(await方式)。
		/// </summary>
		/// <param name="downloadPath">存储路径</param>
		/// <param name="downloadUri">下载地址</param>
		/// <param name="token">调用方的取消令牌。</param>
		/// <param name="taskTag">下载任务的标签。</param>
		/// <param name="priority">下载任务的优先级。</param>
		/// <param name="userData">用户自定义数据。</param>
		/// <returns>下载成功返回 true，失败或取消返回 false。</returns>
		public UniTask<bool> AddDownloadAsync(string downloadPath, string downloadUri, CancellationToken token, string taskTag = null, int priority = DEFAULT_PRIORITY, object userData = null)
		{
			var serialId = AddDownload(downloadPath, downloadUri, token, taskTag, priority, userData);
			return m_downloadingTaskDict.TryGetValue(serialId, out var downloadData) ? downloadData.Tcs.Task : UniTask.FromResult(false);
		}

		/// <summary>
		/// 增加下载任务。
		/// </summary>
		/// <param name="downloadedFullPath">下载后存放全路径。</param>
		/// <param name="downloadUri">原始下载地址。</param>
		/// <param name="token">调用方的取消令牌。</param>
		/// <param name="taskTag">下载任务的标签。</param>
		/// <param name="priority">下载任务的优先级。</param>
		/// <param name="userData">用户自定义数据。</param>
		/// <returns>新增下载任务的序列编号，已取消时返回 -1。</returns>
		public int AddDownload(string downloadedFullPath, string downloadUri, CancellationToken token, string taskTag = null, int priority = DEFAULT_PRIORITY, object userData = null)
		{
			if (token.IsCancellationRequested || Token.IsCancellationRequested) return -1;

			if (string.IsNullOrEmpty(downloadedFullPath)) throw new InvalidOperationException("下载路径不能为空.");
			if (string.IsNullOrEmpty(downloadUri)) throw new InvalidOperationException("下载地址不能为空.");

			if (TotalAgentCount <= 0) throw new InvalidOperationException("可用的下载代理个数为0.");

			// 创建下载任务
			var downloadTask = DownloadTask.Create(downloadedFullPath, downloadUri, token, taskTag, priority, userData);
			m_taskPool.AddTask(downloadTask);

			// 记录下载任务信息
			var downloadData = new DownloadData(downloadUri, taskTag, downloadTask.SerialId, userData);
			if (m_downloadingTaskDict.TryAdd(downloadTask.SerialId, downloadData))
				downloadData.RegisterCancellation(token, this);

			return downloadTask.SerialId;
		}

		#endregion

		#region 移除下载任务

		/// <summary>
		/// 取消通知可能晚于任务结束，仅移除原登记对应的任务。
		/// </summary>
		/// <param name="data">注册取消通知时的下载数据。</param>
		internal void CancelDownload(DownloadData data)
		{
			if (m_downloadingTaskDict.TryGetValue(data.SerialId, out var current) && ReferenceEquals(current, data))
				RemoveDownload(data.SerialId);
		}

		/// <summary>
		/// 根据下载任务的序列编号移除下载任务。
		/// </summary>
		/// <param name="serialId">要移除下载任务的序列编号。</param>
		/// <returns>是否移除下载任务成功。</returns>
		public bool RemoveDownload(int serialId)
		{
			var removed = m_taskPool.RemoveTask(serialId);

			if (m_downloadingTaskDict.TryRemove(serialId, out var downloadData))
			{
				// 条目被丢弃即完成其 Tcs（false = 未成功，与模块既有失败语义一致），
				// 否则 await AddDownloadAsync 的调用方将永久挂起。
				downloadData.Complete(false);
			}

			return removed;
		}

		/// <summary>
		/// 根据下载任务的标签移除下载任务。
		/// </summary>
		/// <param name="taskTag">要移除下载任务的标签。</param>
		/// <returns>移除下载任务的数量。</returns>
		public int RemoveDownloads(string taskTag)
		{
			// 先从任务池移除全部同标签任务再处理字典条目：顺序反了的话，Tcs 完成所唤醒的续体若立刻重试
			// AddDownload（同标签），新任务会被随后的 RemoveTasks 一并移除而其回调永不触发 → 新条目 Tcs 永久挂起。
			var count = m_taskPool.RemoveTasks(taskTag);

			// 先枚举收集「全部」匹配项再逐个处理：原实现只摘除首个匹配项却调用 RemoveTasks 移除全部同标签任务，
			// 其余 DownloadData 会永久滞留在字典中，且其 Tcs 永不完成（await 永久挂起）。
			List<int> serialIds = null;
			foreach (var downloadData in m_downloadingTaskDict.Values)
			{
				if (downloadData.Tag != taskTag) continue;
				(serialIds ??= new List<int>()).Add(downloadData.SerialId);
			}

			if (serialIds != null)
			{
				foreach (var serialId in serialIds)
				{
					if (!m_downloadingTaskDict.TryRemove(serialId, out var downloadData)) continue;
					downloadData.Complete(false); // 与 RemoveDownload 一致：丢弃条目即完成 Tcs
				}
			}

			return count;
		}

		/// <summary>
		/// 移除所有下载任务。
		/// </summary>
		/// <returns>移除下载任务的数量。</returns>
		public int RemoveAllDownloads()
		{
			// 先移除任务池中的全部任务，再完成并清空字典条目：
			// 顺序反了的话，Tcs 完成所唤醒的续体若立刻重试 AddDownload，新任务会落在「池中任务已被移除、
			// 成功/失败回调永不触发」的空档，其 Tcs 将永久挂起（CompleteAndClearAllDownloads 的前置条件即此顺序）。
			var count = m_taskPool.RemoveAllTasks();
			CompleteAndClearAllDownloads();
			return count;
		}

		#endregion
	}
}

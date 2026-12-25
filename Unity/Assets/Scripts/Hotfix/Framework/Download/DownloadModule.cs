using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;

namespace Hotfix.Framework.Download
{
	/// <summary>
	/// 下载管理模块：任务池驱动的下载任务管理，支持断点续传，
	/// 提供添加/移除/查询接口与进度/完成事件、速度计算。
	/// </summary>
	public sealed partial class DownloadModule : ModuleBase, ICancelAsync
	{
		/// <summary>
		/// 事件管理模块
		/// </summary>
		private EventModule m_eventModule;

		/// <summary>
		/// 下载任务的任务池。
		/// 类型全限定：本文件因 CancelAsync 需引用 Cysharp.Threading.Tasks，而其中也定义了 TaskPool&lt;T&gt;，
		/// 裸写 TaskPool&lt;DownloadTask&gt; 会与其产生歧义（CS0104）。
		/// </summary>
		private readonly Core.TaskPool<DownloadTask> m_taskPool = new();

		/// <summary>
		/// 下载计数器，1秒更新一次，10秒记录一次，用于计算下载速度
		/// </summary>
		private readonly DownloadCounter m_downloadCounter = new(1f, 10f);

		/// <summary>
		/// 正在下载的任务字典，key为任务编号，value为下载数据
		/// </summary>
		private readonly ConcurrentDictionary<int, DownloadData> m_downloadingTaskDict = new();

		/// <summary>
		/// 取消栅栏：内部 CTS + 在途计数 + 全部完成信号。每次 OnInit 重建（新生命周期 = 新 Token）。
		/// 下载任务由任务池在主循环同步驱动（无 await 型在途操作），故在途计数恒为 0；
		/// OnDispose 时 Cancel，模块被 ModuleManager.CancelAllAsync 排水到时完成全部在途 Tcs。
		/// </summary>
		private CancellationBarrier m_barrier = new();

		/// <summary>
		/// 取消令牌：模块销毁（OnDispose）后触发。
		/// </summary>
		public CancellationToken Token => m_barrier.Token;

		/// <summary>
		/// 触发取消并完成所有在途下载后才返回。供框架重启取消清理（ModuleManager.CancelAllAsync 排水）。
		/// </summary>
		public async UniTask CancelAsync()
		{
			await m_barrier.CancelAsync(); // 触发取消（下载任务无 await 型在途操作，计数为 0 时立即返回）

			RemoveAllDownloads();
		}

		/// <summary>
		/// 完成并丢弃当前全部在途下载条目：对每个条目的 Tcs 置结果 false（与模块既有失败语义一致），
		/// 使 <c>await AddDownloadAsync(...)</c> 的调用方被唤醒而非永久挂起，并清空字典避免 DownloadData 泄漏。
		/// <b>调用方须先移除任务池中的对应任务</b>（OnDispose 的 Shutdown、RemoveAllDownloads 的 RemoveAllTasks）：
		/// 否则续体若立刻重试 AddDownload，新条目会落在「任务已被移除、回调永不触发」的空档而无人完成其 Tcs。
		/// </summary>
		private void CompleteAndClearAllDownloads()
		{
			// 先摘取再完成：TrySetResult 会同步执行等待方续体，续体可能再次 AddDownload/RemoveDownload。
			// 先把条目移出字典（先收拢到局部列表再 Clear），可保证续体新建的条目不被误清、其 Tcs 也不被漏完成。
			List<DownloadData> pending = null;
			foreach (var (_, downloadData) in m_downloadingTaskDict)
			{
				(pending ??= new List<DownloadData>()).Add(downloadData);
			}

			if (pending == null) return;

			// 先清字典再完成 Tcs：TrySetResult 会同步执行等待方续体，续体若有重试逻辑会再次 AddDownload，
			// 先清空可保证续体新建的条目不会被本轮的 Clear 误摘走。
			m_downloadingTaskDict.Clear();

			foreach (var downloadData in pending)
			{
				// 逐项隔离：单个续体抛出的异常不得中断整轮完成，否则其余在途 Tcs 将永久挂起。
				try
				{
					downloadData.Complete(false);
				}
				catch (Exception e)
				{
					FuLogger.LogError($"完成下载任务 '{downloadData.SerialId}' 的等待方时发生异常: {e.Message}");
				}
			}
		}


		/// <summary>
		/// 初始化。
		/// </summary>
		protected internal override void OnInit()
		{
			m_barrier  = new CancellationBarrier(); // 新生命周期 = 新 Token

			m_eventModule = ModuleManager.GetModule<EventModule>();
			if (m_eventModule == null)
			{
				FuLogger.LogFatal("事件管理模块为空!");
				return;
			}

			// 添加下载任务处理器
			for (var i = 0; i < DOWNLOAD_AGENT_HELPER_COUNT; i++)
			{
				AddDownloadAgentHelper();
			}
		}

		/// <summary>
		/// 帧更新。
		/// </summary>
		/// <param name="deltaTime">帧间隔时间。</param>
		/// <param name="unscaledDeltaTime">无缩放的帧间隔时间。</param>
		protected internal override void OnUpdate(float deltaTime, float unscaledDeltaTime)
		{
			// 局部异常隔离：单次任务池更新异常不得冒泡到 ModuleManager.Update，否则本帧后续模块全部被跳过。
			try
			{
				m_taskPool.Update(deltaTime, unscaledDeltaTime);
			}
			catch (Exception e)
			{
				FuLogger.LogError($"帧更新下载任务池时发生异常: {e.Message}");
			}

			m_downloadCounter.Update(deltaTime, unscaledDeltaTime);
		}

		/// <summary>
		/// 释放
		/// </summary>
		protected internal override void OnDispose()
		{
			m_barrier.Cancel(); // 随模块销毁触发取消（排水等待由 CancelAsync 负责）

			// 先关任务池再唤醒等待方，退出期间由模块令牌拒绝新任务。
			try
			{
				m_taskPool.Shutdown();
			}
			finally
			{
				// 显式完成并丢弃全部在途条目：避免 await AddDownloadAsync 永久挂起、DownloadData 跨生命周期泄漏。
				// （QuitGame 等不经过 CancelAllAsync 的销毁路径同样需要这一步。）
				CompleteAndClearAllDownloads();
			}

			m_downloadCounter.Shutdown();
		}

		/// <summary>
		/// 增加下载代理辅助器。
		/// </summary>
		private void AddDownloadAgentHelper()
		{
			var downloadAgentHelper = new UnityWebRequestDownloadAgentHelper();
			var downloadAgent       = new DownloadAgent(downloadAgentHelper);

			downloadAgent.m_DownloadAgentStart   += OnDownloadAgentStart;
			downloadAgent.m_DownloadAgentUpdate  += OnDownloadAgentUpdate;
			downloadAgent.m_DownloadAgentSuccess += OnDownloadAgentSuccess;
			downloadAgent.m_DownloadAgentFailure += OnDownloadAgentFailure;

			// 向任务池中加入下载任务执行代理
			m_taskPool.AddAgent(downloadAgent);
		}


		#region private methods

		/// <summary>
		/// 代理下载开始更新事件回调
		/// </summary>
		private void OnDownloadAgentStart(DownloadAgent sender)
		{
			// 检查sender.Task是否为null，避免空引用异常
			if (sender.Task == null)
			{
				FuLogger.LogWarning("下载开始事件被触发，但下载任务为null。");
				return;
			}

			var downloadStartEventArgs = DownloadStartEventArgs.Create(sender.Task.SerialId, sender.Task.DownloadedFullPath, sender.Task.DownloadUri, sender.CurrentLength, sender.Task.UserData);
			m_eventModule.Broadcast(downloadStartEventArgs);
		}

		/// <summary>
		/// 代理下载数据更新事件回调
		/// </summary>
		private void OnDownloadAgentUpdate(DownloadAgent sender, int deltaLength)
		{
			// 检查sender.Task是否为null，避免空引用异常
			if (sender.Task == null)
			{
				FuLogger.LogWarning("下载更新事件被触发，但下载任务为null。");
				return;
			}

			m_downloadCounter.RecordDeltaLength(deltaLength);
			var downloadUpdateEventArgs = DownloadUpdateEventArgs.Create(sender.Task.SerialId, sender.Task.DownloadedFullPath, sender.Task.DownloadUri, sender.CurrentLength, sender.Task.UserData);
			m_eventModule.Broadcast(downloadUpdateEventArgs);
		}

		/// <summary>
		/// 代理下载成功事件回调
		/// </summary>
		private void OnDownloadAgentSuccess(DownloadAgent sender, long length)
		{
			// 检查sender.Task是否为null，避免空引用异常
			if (sender.Task == null)
			{
				FuLogger.LogWarning("下载成功事件被触发，但下载任务为null。");
				return;
			}

			if (!m_downloadingTaskDict.TryRemove(sender.Task.SerialId, out var downloadData)) return;

			try
			{
				var downloadSuccessEventArgs = DownloadSuccessEventArgs.Create(sender.Task.SerialId, sender.Task.DownloadedFullPath, sender.Task.DownloadUri, sender.CurrentLength, sender.Task.UserData);
				m_eventModule.Broadcast(downloadSuccessEventArgs);
			}
			finally
			{
				downloadData.Complete(true);
			}
		}

		/// <summary>
		/// 代理下载失败事件回调
		/// </summary>
		private void OnDownloadAgentFailure(DownloadAgent sender, string errorMessage)
		{
			// 检查sender.Task是否为null，避免空引用异常
			if (sender.Task == null)
			{
				FuLogger.LogError($"下载失败! 下载任务为null，错误信息 '{errorMessage}'.");
				return;
			}

			if (!m_downloadingTaskDict.TryRemove(sender.Task.SerialId, out var downloadData)) return;

			try
			{
				FuLogger.LogError($"下载失败! 下载任务序列编号 '{sender.Task.SerialId}', 下载路径 '{sender.Task.DownloadedFullPath}', 下载地址 '{sender.Task.DownloadUri}', 错误信息 '{errorMessage}'.");
				var downloadFailureEventArgs = DownloadFailureEventArgs.Create(sender.Task.SerialId, sender.Task.DownloadedFullPath, sender.Task.DownloadUri, errorMessage, sender.Task.UserData);
				m_eventModule.Broadcast(downloadFailureEventArgs);
			}
			finally
			{
				downloadData.Complete(false);
			}
		}

		#endregion
	}
}
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using AOT.Framework.Core.Log;
using Hotfix.Framework.ActionScheduler;
using Hotfix.Framework.Core;
using Hotfix.Framework.UI;
using Hotfix.Game.Config;
using Kurisu.AkiBT;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	public sealed partial class GuideModule
	{
		/// <summary>
		/// 每帧调度入口：出队重校验 → 启动 / 强打断弱 / 等待。
		/// </summary>
		private void TryDequeueNext()
		{
			if (IsAllGuideSkipped()) return;
			while (HasPending)
			{
				var next = Peek();
				var unconditional = IsUnconditionalConfig(next.Config);
				if (!unconditional && !IsTriggerMatch(next.Config.Id, null, true))
				{
					Dequeue();
					continue;
				}
				if (m_currentGuide == null)
				{
					Dequeue();
					StartGuide(next);
					return;
				}
				if (m_currentGuide.Config.GuideType == EGuideType.Weak && next.Config.GuideType == EGuideType.Forced)
				{
					Dequeue();
					InterruptCurrentGuide();
					StartGuide(next);
					return;
				}
				break;
			}
		}

		/// <summary>
		/// 启动引导：场景加载门控 → 抢占 ActionScheduler 槽位 → 取起始步骤 → 遮罩 → 执行首步。
		/// </summary>
		/// <param name="data">要启动的引导运行时数据。</param>
		/// <returns>成功启动返回 true；被门控拦下或没有可执行步骤返回 false。</returns>
		private bool StartGuide(GuideRuntimeData data)
		{
			if (IsSceneLoading())
			{
				Enqueue(data);
				return false;
			}
			var scheduler = ModuleManager.GetModule<ActionSchedulerModule>();
			if (scheduler != null && !scheduler.TryAcquire(ActionPriority.Guide))
			{
				Enqueue(data);
				return false;
			}
			var group = data.Config;
			var startStepId = GetStartStepId(group);
			if (startStepId <= 0)
			{
				// 无可执行步骤（配置缺失或 PerStep 已全部完成）：按完成收尾
				FuLogger.LogWarning($"引导组 {group.Id} 没有可执行步骤，按完成处理");
				OnGuideComplete(data);
				return false;
			}
			data.CurrentStepId = startStepId;
			m_currentGuide = data;
			m_stepIssuer?.Recreate();
			m_runnerTickTimer = 0f;
			m_stepTcs = null;
			// Forced 引导的遮挡由 WinGuidance 自带遮罩 / WinDialogue 全屏按钮承担；
			// 无窗口的等待步骤如有阻挡需求，由该步骤自行开关 WinWaitSecondsMask。
			ResetIdleTimer();
			BroadcastEvent(GuideGroupStartedEventArgs.Create(group.Id));
			ExecuteCurrentStepAsync(m_stepIssuer.Token).Forget();
			return true;
		}

		/// <summary>
		/// 场景加载中（替代 Loading gate）。
		/// </summary>
		/// <returns>有场景正在加载返回 true。</returns>
		private static bool IsSceneLoading()
		{
			var sceneModule = ModuleManager.GetModule<Hotfix.Framework.Scene.SceneModule>();
			if (sceneModule == null) return false;
			return sceneModule.GetAllLoadingSceneAssetPaths().Length > 0;
		}

		/// <summary>
		/// 执行当前步骤：加载并运行行为树，等待完成。
		/// </summary>
		/// <param name="token">步骤执行取消令牌。</param>
		/// <returns>无返回值的异步任务。</returns>
		private async UniTaskVoid ExecuteCurrentStepAsync(CancellationToken token)
		{
			var data = m_currentGuide;
			if (data == null) return;
			var stepTable = GetStepTable();
			var step = stepTable?.Get(data.CurrentStepId);
			if (step == null)
			{
				FuLogger.LogError($"引导步骤 {data.CurrentStepId} 不存在，结束引导");
				if (m_currentGuide == data) OnGuideComplete(data);
				return;
			}
			BroadcastEvent(GuideStepChangedEventArgs.Create(data.Config.Id, step.Id));
			CleanupRunner();
			var runner = new GuideRunner();
			var initOk = false;
			try
			{
				initOk = await runner.InitAsync(step.BehaviorTree, token);
			}
			catch (OperationCanceledException)
			{
				runner.Dispose();
				return;
			}
			catch (Exception e)
			{
				FuLogger.LogError($"引导步骤 {step.Id} 行为树初始化异常：{e.Message}");
				runner.Dispose();
				if (m_currentGuide == data) AbortGuideCore(data, true);
				return;
			}
			if (token.IsCancellationRequested)
			{
				runner.Dispose();
				return;
			}
			if (!initOk)
			{
				FuLogger.LogError($"引导步骤 {step.Id} 行为树初始化失败：{step.BehaviorTree}");
				runner.Dispose();
				if (m_currentGuide == data) AbortGuideCore(data, true);
				return;
			}
			m_runner = runner;
			m_runnerTickTimer = 0f;
			var tcs = new UniTaskCompletionSource<Status>();
			m_stepTcs = tcs;
			var status = await tcs.Task;
			if (token.IsCancellationRequested || m_currentGuide != data) return;
			CleanupRunner();
			if (status == Status.Failure)
			{
				FuLogger.LogWarning($"引导步骤 {step.Id} 行为树执行返回 Failure，仍按完成推进");
			}
			NotifyStepComplete(data, step);
		}

		/// <summary>
		/// 每帧驱动行为树 Runner（每 0.1 秒 Tick 一次）。
		/// </summary>
		/// <param name="deltaTime">本帧缩放时间间隔（秒）。</param>
		private void TickRunner(float deltaTime)
		{
			if (m_runner == null || m_stepTcs == null) return;
			m_runnerTickTimer += deltaTime;
			if (m_runnerTickTimer < RUNNER_TICK_INTERVAL) return;
			m_runnerTickTimer = 0f;
			var status = m_runner.Tick();
			if (status == Status.Running) return;
			var tcs = m_stepTcs;
			m_stepTcs = null;
			tcs?.TrySetResult(status);
		}

		/// <summary>
		/// 步骤完成：记进度、广播、推进下一步或结束引导。
		/// </summary>
		/// <param name="data">当前引导运行时数据。</param>
		/// <param name="step">刚完成的步骤配置。</param>
		private void NotifyStepComplete(GuideRuntimeData data, GuideStep step)
		{
			RecordStepFinished(data.Config, step);
			BroadcastEvent(GuideStepCompletedEventArgs.Create(data.Config.Id, step.Id));
			if (step.NextId.HasValue && step.NextId.Value != 0)
			{
				var nextStep = GetStepTable()?.Get(step.NextId.Value);
				if (nextStep == null)
				{
					FuLogger.LogError($"引导步骤 {step.NextId.Value} 不存在，结束引导");
					OnGuideComplete(data);
					return;
				}
				data.CurrentStepId = nextStep.Id;
				ExecuteCurrentStepAsync(m_stepIssuer.Token).Forget();
				return;
			}
			OnGuideComplete(data);
		}

		/// <summary>
		/// 引导完成收尾（顺序敏感）。
		/// </summary>
		/// <param name="data">完成的引导运行时数据。</param>
		private void OnGuideComplete(GuideRuntimeData data)
		{
			if (data == null) return;
			var group = data.Config;
			var guideId = group.Id;
			m_stepIssuer?.Cancel();
			m_stepTcs?.TrySetResult(Status.Failure);
			m_stepTcs = null;
			CleanupRunner();
			CloseGuideRelatedUIs();
			ResetIdleTimer();
			if (!group.IsRepeatable)
			{
				var added = m_completedGuideIds.Add(guideId);
				if (added && group.SaveType != EGuideSaveType.None)
				{
					NotifyPersistenceDirty();
				}
				RemoveFromTriggerIndex(guideId);
			}
			ClearCountersForGuide(guideId);
			m_currentGuide = null;
			ModuleManager.GetModule<ActionSchedulerModule>()?.Release(ActionPriority.Guide);
			MarkTriggerDirty(EGuideTriggerType.GuideCompleted, guideId.ToString());
			BroadcastEvent(GuideGroupCompletedEventArgs.Create(guideId));
		}

		/// <summary>
		/// 异常中断当前引导。
		/// </summary>
		private void AbortCurrentGuide()
		{
			if (m_currentGuide == null) return;
			AbortGuideCore(m_currentGuide, true);
		}

		/// <summary>
		/// 强打断弱：中断当前弱引导（不标完成不写进度）。
		/// </summary>
		private void InterruptCurrentGuide()
		{
			if (m_currentGuide == null) return;
			AbortGuideCore(m_currentGuide, true);
		}

		/// <summary>
		/// 引导中止清理：取消链 → 清 Runner → 关引导 UI → 释放锁。
		/// </summary>
		/// <param name="data">要中止的引导运行时数据。</param>
		/// <param name="notifyEvent">为 true 时广播引导组中止事件。</param>
		private void AbortGuideCore(GuideRuntimeData data, bool notifyEvent)
		{
			if (data == null) return;
			var guideId = data.Config.Id;
			m_stepIssuer?.Cancel();
			m_stepTcs?.TrySetResult(Status.Failure);
			m_stepTcs = null;
			CleanupRunner();
			CloseGuideRelatedUIs();
			ResetIdleTimer();
			m_currentGuide = null;
			ModuleManager.GetModule<ActionSchedulerModule>()?.Release(ActionPriority.Guide);
			if (notifyEvent)
			{
				BroadcastEvent(GuideGroupAbortedEventArgs.Create(guideId));
			}
		}

		/// <summary>
		/// 清理当前 Runner。
		/// </summary>
		private void CleanupRunner()
		{
			m_runner?.Dispose();
			m_runner = null;
			m_runnerTickTimer = 0f;
		}

		/// <summary>
		/// 关闭引导专属 UI（WinGuidance / WinDialogue）。
		/// </summary>
		private static void CloseGuideRelatedUIs()
		{
			var uiModule = ModuleManager.GetModule<UIModule>();
			if (uiModule == null) return;
			for (var i = 0; i < sr_guideRelatedWinNames.Length; i++)
			{
				var win = uiModule.Get(sr_guideRelatedWinNames[i]);
				if (win != null) uiModule.CloseNow(win);
			}
		}
	}
}

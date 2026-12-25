using Hotfix.Framework.ActionScheduler;
using Hotfix.Framework.Core;
using Hotfix.Framework.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	public sealed partial class GuideModule
	{
		/// <summary>
		/// 是否有引导正在运行。
		/// </summary>
		public bool IsGuiding => m_currentGuide != null;

		/// <summary>
		/// 当前运行中的引导组 Id（无则 0）。
		/// </summary>
		public int CurrentGuideId => m_currentGuide?.Config.Id ?? 0;

		/// <summary>
		/// 当前步骤 Id（无则 0）。
		/// </summary>
		public int CurrentStepId => m_currentGuide?.CurrentStepId ?? 0;

		/// <summary>
		/// 当前引导是否为弱引导。
		/// </summary>
		public bool IsCurrentGuideWeak => m_currentGuide != null && m_currentGuide.Config.GuideType == EGuideType.Weak;

		/// <summary>
		/// 登录进入主界面完成后调用：清已完成项并做全表初始扫描。
		/// </summary>
		public void NotifyLoginComplete()
		{
			if (IsAllGuideSkipped()) return;
			CheckInitialTriggers();
		}

		/// <summary>
		/// 登出时调用：中断当前引导并清空队列与待检查的触发键。
		/// </summary>
		public void OnLogout()
		{
			AbortGuideCore(m_currentGuide, false);
			var scheduler = ModuleManager.GetModule<ActionSchedulerModule>();
			if (scheduler != null)
			{
				scheduler.Withdraw(EActionPriority.Guide);
				if (scheduler.IsHeldBy(EActionPriority.Guide)) scheduler.Release(EActionPriority.Guide);
			}
			m_pendingQueue.Clear();
			m_dirtyReady.Clear();
			m_dirtyAccum.Clear();
			m_triggerCounters.Clear();
			ResetIdleTimer();
		}

		/// <summary>
		/// 手动触发引导组（无条件组唯一入口；按优先级入队后立刻尝试调度）。
		/// </summary>
		/// <param name="guideId">引导组 Id。</param>
		/// <returns>成功入队返回 true。</returns>
		public bool ManualTriggerGuide(int guideId)
		{
			if (IsAllGuideSkipped()) return false;
			if (m_currentGuide != null && m_currentGuide.Config.Id == guideId) return false;
			if (IsInPendingQueue(guideId)) return false;
			if (!TryTriggerGuide(guideId)) return false;
			TryDequeueNext();
			return true;
		}

		/// <summary>
		/// 强制中止当前引导。
		/// </summary>
		public void ForceStopCurrentGuide()
		{
			AbortCurrentGuide();
		}
	}
}

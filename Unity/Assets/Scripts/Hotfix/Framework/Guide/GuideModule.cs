using System.Collections.Generic;
using Hotfix.Framework.Config;
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.ActionScheduler;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 新手引导模块：配置驱动的触发、排队、调度与行为树执行核心。
	/// </summary>
	public sealed partial class GuideModule : ModuleBase
	{
		/// <summary>
		/// 存档接口（Game 层注入）。
		/// </summary>
		private IGuidePersistence m_persistence;

		/// <summary>
		/// 事件模块。
		/// </summary>
		private EventModule m_eventModule;

		/// <summary>
		/// 引导配置提供者（Game 层注入；null = 尚未注入）。
		/// </summary>
		private IGuideConfigProvider m_configProvider;

		/// <summary>
		/// 触发类型分桶索引。
		/// </summary>
		private readonly Dictionary<EGuideTriggerType, Dictionary<string, List<GuideTriggerEntry>>> m_typedIndex = new();

		/// <summary>
		/// 引导组 Id → 首步骤 Id。
		/// </summary>
		private readonly Dictionary<int, int> m_groupFirstStep = new();

		/// <summary>
		/// 本帧新记下、等待下一帧检查的触发键。
		/// </summary>
		private HashSet<(EGuideTriggerType, string)> m_dirtyAccum = new();

		/// <summary>
		/// 待判定的触发键（上一帧）。
		/// </summary>
		private HashSet<(EGuideTriggerType, string)> m_dirtyReady = new();

		/// <summary>
		/// 计数型触发器计数器。
		/// </summary>
		private readonly Dictionary<(EGuideTriggerType, string), int> m_triggerCounters = new();

		/// <summary>
		/// 已完成引导组 Id 集合。
		/// </summary>
		private readonly HashSet<int> m_completedGuideIds = new();

		/// <summary>
		/// 已完成步骤 Id 集合。
		/// </summary>
		private readonly HashSet<int> m_finishedSteps = new();

		/// <summary>
		/// 等待队列（按优先级降序）。
		/// </summary>
		private readonly List<GuideRuntimeData> m_pendingQueue = new();

		/// <summary>
		/// 当前运行中的引导。
		/// </summary>
		private GuideRuntimeData m_currentGuide;

		/// <summary>
		/// 当前步骤的行为树运行时。
		/// </summary>
		private GuideRunner m_runner;

		/// <summary>
		/// 步骤完成等待源。
		/// </summary>
		private UniTaskCompletionSource<Kurisu.AkiBT.Status> m_stepTcs;

		/// <summary>
		/// Runner Tick 累加计时。
		/// </summary>
		private float m_runnerTickTimer;

		/// <summary>
		/// 玩家无操作累计秒数。
		/// </summary>
		private float m_idleSeconds;

		/// <summary>
		/// PlayerIdle 轮询间隔计时。
		/// </summary>
		private float m_idlePollTimer;

		/// <summary>
		/// 步骤执行异步链的生命周期签发器。
		/// </summary>
		private CancellationTokenIssuer m_stepIssuer;

		/// <summary>
		/// 初始化：建立索引与订阅（可重复执行）。
		/// </summary>
		protected internal override void OnInit()
		{
			m_eventModule = ModuleManager.GetModule<EventModule>();
			m_typedIndex.Clear();
			m_groupFirstStep.Clear();
			m_dirtyAccum.Clear();
			m_dirtyReady.Clear();
			m_triggerCounters.Clear();
			m_completedGuideIds.Clear();
			m_finishedSteps.Clear();
			m_pendingQueue.Clear();
			m_currentGuide = null;
			m_runner = null;
			m_stepTcs = null;
			m_runnerTickTimer = 0f;
			m_idleSeconds = 0f;
			m_idlePollTimer = 0f;
			m_stepIssuer?.Dispose();
			m_stepIssuer = new CancellationTokenIssuer();
			SubscribeEvents();
		}

		/// <summary>
		/// 注入引导配置提供者并重建触发索引（HotfixLauncher 在模块注册后调用）。
		/// </summary>
		/// <param name="provider">Game 层注入的配置提供者。</param>
		public void SetConfigProvider(IGuideConfigProvider provider)
		{
			m_configProvider = provider;
			if (m_configProvider == null) return;
			m_typedIndex.Clear();
			m_groupFirstStep.Clear();
			BuildTriggerIndex();
			RemoveCompletedFromTriggerIndex();
		}

		/// <summary>
		/// 帧更新：触发 Flush → 空闲检测 → Runner Tick → 统一调度。
		/// </summary>
		/// <param name="deltaTime">本帧的缩放时间间隔（秒）。</param>
		/// <param name="unscaledDeltaTime">本帧不受时间缩放影响的时间间隔（秒）。</param>
		protected internal override void OnUpdate(float deltaTime, float unscaledDeltaTime)
		{
			FlushPendingTriggers();
			TickPlayerIdle(unscaledDeltaTime);
			TickRunner(deltaTime);
			TryDequeueNext();
		}

		/// <summary>
		/// 销毁：中断当前引导、退订、释放 Runner 与存档实现。
		/// </summary>
		protected internal override void OnDispose()
		{
			UnsubscribeEvents();
			AbortGuideCore(m_currentGuide, false);
			var scheduler = ModuleManager.GetModule<ActionSchedulerModule>();
			if (scheduler != null)
			{
				scheduler.Withdraw(EActionPriority.Guide);
				if (scheduler.IsHeldBy(EActionPriority.Guide)) scheduler.Release(EActionPriority.Guide);
			}
			m_pendingQueue.Clear();
			m_dirtyAccum.Clear();
			m_dirtyReady.Clear();
			m_triggerCounters.Clear();
			m_typedIndex.Clear();
			m_groupFirstStep.Clear();
			m_completedGuideIds.Clear();
			m_finishedSteps.Clear();
			m_currentGuide = null;
			m_runner?.Dispose();
			m_runner = null;
			m_stepIssuer?.Dispose();
			m_stepIssuer = null;
			m_persistence?.Dispose();
			m_persistence = null;
			m_eventModule = null;
			m_configProvider = null;
		}

		/// <summary>
		/// 广播引导相关事件。
		/// </summary>
		/// <param name="eventArgs">要广播的事件参数。</param>
		private void BroadcastEvent(GameEventArgs eventArgs)
		{
			m_eventModule?.Broadcast(eventArgs);
		}
	}
}

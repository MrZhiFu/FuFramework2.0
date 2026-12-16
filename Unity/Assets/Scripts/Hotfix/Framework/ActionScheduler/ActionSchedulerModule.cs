using System.Collections.Generic;
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.ActionScheduler
{
	/// <summary>
	/// 全局动作互斥锁：同一时刻只允许一个全局表现动作占用屏幕（引导/功能解锁/活动弹窗等）。
	/// </summary>
	public sealed class ActionSchedulerModule : ModuleBase
	{
		/// <summary>当前持有者。</summary>
		private ActionPriority? m_holder;

		/// <summary>等待队列（去重，按优先级降序）。</summary>
		private readonly List<ActionPriority> m_waiters = new();

		/// <summary>事件模块。</summary>
		private EventModule m_eventModule;

		/// <summary>初始化：清空持有者与等待队列。</summary>
		protected internal override void OnInit()
		{
			m_eventModule = ModuleManager.GetModule<EventModule>();
			m_holder = null;
			m_waiters.Clear();
		}

		/// <summary>
		/// 尝试获取槽位。空闲/已持有本优先级→成功；被占用→入等待队列返回 false。
		/// </summary>
		public bool TryAcquire(ActionPriority priority)
		{
			if (m_holder == null)
			{
				m_holder = priority;
				return true;
			}
			if (m_holder.Value == priority) return true;
			if (!m_waiters.Contains(priority))
			{
				m_waiters.Add(priority);
				m_waiters.Sort((a, b) => b.CompareTo(a));
			}
			return false;
		}

		/// <summary>
		/// 释放槽位（仅持有者可释放）；有等待者时把槽位授给最高优先级并广播授权事件。
		/// </summary>
		public void Release(ActionPriority priority)
		{
			if (m_holder == null || m_holder.Value != priority) return;
			m_holder = null;
			if (m_waiters.Count == 0) return;
			var next = m_waiters[0];
			m_waiters.RemoveAt(0);
			m_holder = next;
			m_eventModule?.Broadcast(ActionSlotGrantedEventArgs.Create(next));
		}

		/// <summary>撤回该优先级在等待队列中的申请（业务放弃等待时调用）。</summary>
		public void Withdraw(ActionPriority priority)
		{
			// 移除后顺序仍保持，无需重排
			m_waiters.Remove(priority);
		}

		/// <summary>指定优先级是否持有槽位。</summary>
		public bool IsHeldBy(ActionPriority priority) => m_holder.HasValue && m_holder.Value == priority;

		/// <summary>销毁：清空状态。</summary>
		protected internal override void OnDispose()
		{
			m_holder = null;
			m_waiters.Clear();
			m_eventModule = null;
		}
	}
}

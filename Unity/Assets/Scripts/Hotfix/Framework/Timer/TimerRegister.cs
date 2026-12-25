using System;
using System.Buffers;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Core;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Timer
{
	/// <summary>
	/// 计时器注册器：按所有权隔离管理一组计时器——启动倒计时/时间间隔/帧间隔计时器，
	/// 按 id 或全部暂停/继续/取消/停止。
	/// </summary>
	public class TimerRegister : IReference
	{
		/// <summary>
		/// 计时器管理模块（实例字段：每个注册器持有自己的引用，池化对象 Clear 置 null 不影响其他实例。
		/// 原为 static——单实例 Clear 会清空共享引用，后续实例的 StopAllTimers/OnTimerFinished 访问 null 抛 NRE）
		/// </summary>
		private TimerModule m_timerModule;

		/// <summary>
		/// 记录所有计时器任务的 Id 集合（HashSet：Contains/Remove 均为 O(1)）
		/// </summary>
		private readonly HashSet<int> m_timerList = new();

		/// <summary>
		/// 清理时结束回调可能重入，阻止新建计时器和重复回收注册器。
		/// </summary>
		private bool m_isClearing;

		/// <summary>
		/// 创建计时器注册器
		/// </summary>
		/// <returns>计时器注册器；计时器管理模块不存在时返回 null（并回收本次获取的实例，避免引用池泄漏）</returns>
		public static TimerRegister Create()
		{
			var register = ReferencePool.Acquire<TimerRegister>();
			register.m_timerModule = ModuleManager.GetModule<TimerModule>();

			// 原实现未判空：模块不存在时下一行直接 NRE，且 Acquire 出来的 register 永不回收
			//（引用池「使用中」计数永久虚高）。
			if (register.m_timerModule == null)
			{
				FuLogger.LogError("计时器管理模块不存在，创建计时器注册器失败.");
				ReferencePool.Recycle(register);
				return null;
			}

			register.m_timerModule.OnTimerFinished += register.OnTimerFinished;
			return register;
		}

		/// <summary>
		/// 结束回调可能嵌套批量操作，每次调用独立租用快照，避免覆盖外层的计时器 ID。
		/// </summary>
		/// <param name="operation">对当前注册器和单个计时器 ID 执行的操作。</param>
		private void ApplyToAllTimers(Action<TimerRegister, int> operation)
		{
			var count = m_timerList.Count;
			if (m_timerModule == null || count == 0) return;

			var snapshot = ArrayPool<int>.Shared.Rent(count);
			try
			{
				m_timerList.CopyTo(snapshot);
				for (var i = 0; i < count; i++)
				{
					operation(this, snapshot[i]);
				}
			}
			finally
			{
				ArrayPool<int>.Shared.Return(snapshot);
			}
		}

		/// <summary>
		/// 计时器完成时的回调
		/// </summary>
		/// <param name="timerId">计时器ID</param>
		private void OnTimerFinished(int timerId)
		{
			m_timerList.Remove(timerId);
		}

		/// <summary>
		/// 启动一个一次性倒计时计时器
		/// </summary>
		/// <param name="duration">计时器持续时间(秒)</param>
		/// <param name="finishCallBack">计时器结束回调</param>
		/// <param name="updateCallBack">计时器更新回调</param>
		/// <param name="ignoreTimeScale">是否忽略时间缩放</param>
		/// <returns>计时器 Id，失败返回 -1（失败时不加入本注册器；不需要按 id 操作时可忽略返回值，批量清理不受影响）</returns>
		public int StartCountdownTimer(float duration, Action finishCallBack = null, Action updateCallBack = null, bool ignoreTimeScale = false)
		{
			if (m_isClearing) return -1;

			var timerId = m_timerModule.StartCountdownTimer(duration, finishCallBack, updateCallBack, ignoreTimeScale);
			if (timerId < 0) return -1;
			m_timerList.Add(timerId); // HashSet 幂等：重复 Id 自动忽略（与原 Contains+Add 等价）
			return timerId;
		}

		/// <summary>
		/// 启动一个时间间隔计时器
		/// </summary>
		/// <param name="interval">计时器间隔时间</param>
		/// <param name="intervalCallback">计时器每次间隔回调</param>
		/// <param name="repeatCount">计时器重复次数，-1表示无限循环</param>
		/// <param name="immediate">是否立即执行第一次回调</param>
		/// <param name="ignoreTimeScale">是否忽略时间缩放</param>
		/// <returns>计时器 Id，失败返回 -1（失败时不加入本注册器；不需要按 id 操作时可忽略返回值，批量清理不受影响）</returns>
		public int StartIntervalTimer(float interval, Action intervalCallback, int repeatCount = -1, bool immediate = false, bool ignoreTimeScale = false)
		{
			if (m_isClearing) return -1;

			var timerId = m_timerModule.StartIntervalTimer(interval, intervalCallback, repeatCount, immediate, ignoreTimeScale);
			if (timerId < 0) return -1;
			m_timerList.Add(timerId); // HashSet 幂等：重复 Id 自动忽略（与原 Contains+Add 等价）
			return timerId;
		}

		/// <summary>
		/// 启动一个帧间隔计时器
		/// </summary>
		/// <param name="frameInterval">计时器帧间隔</param>
		/// <param name="intervalCallback">计时器每次帧间隔回调</param>
		/// <param name="repeatCount">计时器重复次数，-1表示无限循环</param>
		/// <param name="immediate">是否立即执行第一次回调</param>
		/// <returns>计时器 Id，失败返回 -1（失败时不加入本注册器；不需要按 id 操作时可忽略返回值，批量清理不受影响）</returns>
		public int StartFrameTimer(int frameInterval, Action intervalCallback, int repeatCount = -1, bool immediate = false)
		{
			if (m_isClearing) return -1;

			var timerId = m_timerModule.StartFrameTimer(frameInterval, intervalCallback, repeatCount, immediate);
			if (timerId < 0) return -1;
			m_timerList.Add(timerId); // HashSet 幂等：重复 Id 自动忽略（与原 Contains+Add 等价）
			return timerId;
		}

		/// <summary>
		/// 暂停计时器
		/// </summary>
		/// <param name="timerId">计时器编号。</param>
		public void PauseTimer(int timerId)
		{
			if (!m_timerList.Contains(timerId)) return;
			m_timerModule.PauseTimer(timerId);
		}

		/// <summary>
		/// 恢复计时器
		/// </summary>
		/// <param name="timerId">计时器编号。</param>
		public void ResumeTimer(int timerId)
		{
			if (!m_timerList.Contains(timerId)) return;
			m_timerModule.ResumeTimer(timerId);
		}

		/// <summary>
		/// 停止计时器
		/// </summary>
		/// <param name="timerId">计时器编号。</param>
		public void StopTimer(int timerId)
		{
			if (!m_timerList.Contains(timerId)) return;
			m_timerModule.StopTimer(timerId);
			m_timerList.Remove(timerId);
		}

		/// <summary>
		/// 重置计时器进度
		/// </summary>
		/// <param name="timerId">计时器编号。</param>
		public void ResetTimer(int timerId)
		{
			if (!m_timerList.Contains(timerId)) return;
			m_timerModule.ResetTimer(timerId);
		}

		/// <summary>
		/// 暂停所有计时器
		/// </summary>
		public void PauseAllTimers() => ApplyToAllTimers(static (register, id) => register.PauseTimer(id));

		/// <summary>
		/// 恢复所有计时器
		/// </summary>
		public void ResumeAllTimers() => ApplyToAllTimers(static (register, id) => register.ResumeTimer(id));

		/// <summary>
		/// 停止所有计时器
		/// </summary>
		public void StopAllTimers() => ApplyToAllTimers(static (register, id) => register.StopTimer(id));

		/// <summary>
		/// 重置所有计时器进度
		/// </summary>
		public void ResetAllTimers() => ApplyToAllTimers(static (register, id) => register.ResetTimer(id));

		/// <summary>
		/// 检查计时器是否存在
		/// </summary>
		/// <param name="timerId">计时器编号。</param>
		public bool IsTimerExist(int timerId) => m_timerModule != null && m_timerModule.IsTimerExist(timerId);

		/// <summary>
		/// 检查计时器是否处于暂停状态
		/// </summary>
		/// <param name="timerId">计时器编号。</param>
		public bool IsTimerPaused(int timerId) => m_timerModule != null && m_timerModule.IsTimerPaused(timerId);

		/// <summary>
		/// 清理。
		/// 判空原因：Create 在模块缺失时会 Recycle 半成品实例，Recycle → Clear 会走到这里，
		/// 原实现对 m_timerModule 直接解引用会 NRE（掩盖 Create 的失败路径）。
		/// </summary>
		public void Clear()
		{
			if (m_isClearing) return;

			m_isClearing = true;
			try
			{
				if (m_timerModule != null)
				{
					StopAllTimers();
					m_timerModule.OnTimerFinished -= OnTimerFinished;
					m_timerModule                 =  null;
				}

				m_timerList.Clear();
			}
			finally
			{
				m_isClearing = false;
			}
		}

		/// <summary>
		/// 将引用归还引用池-释放资源
		/// </summary>
		public void Release()
		{
			if (m_isClearing) return;

			ReferencePool.Recycle(this);
		}
	}
}

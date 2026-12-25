using Hotfix.Framework.Core;
using Hotfix.Framework.Event;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.ActionScheduler
{
	/// <summary>
	/// 动作槽位授权事件：等待队列中的某优先级获得了执行槽位。
	/// </summary>
	public sealed class ActionSlotGrantedEventArgs : GameEventArgs
	{
		/// <summary>
		/// 获得槽位的动作优先级。
		/// </summary>
		public EActionPriority Priority { get; private set; }

		/// <summary>
		/// 创建动作槽位授权事件。
		/// </summary>
		/// <param name="priority">获得槽位的优先级。</param>
		/// <returns>创建好的事件参数。</returns>
		public static ActionSlotGrantedEventArgs Create(EActionPriority priority)
		{
			var eventArgs = ReferencePool.Acquire<ActionSlotGrantedEventArgs>();
			eventArgs.Priority = priority;
			return eventArgs;
		}

		/// <summary>
		/// 清理引用。
		/// </summary>
		public override void Clear()
		{
			Priority = default;
		}
	}
}

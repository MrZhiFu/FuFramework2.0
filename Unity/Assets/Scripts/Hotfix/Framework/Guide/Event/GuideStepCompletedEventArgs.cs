using Hotfix.Framework.Core;
using Hotfix.Framework.Event;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 引导步骤完成事件。
	/// </summary>
	public sealed class GuideStepCompletedEventArgs : GameEventArgs
	{
		/// <summary>
		/// 引导组 Id。
		/// </summary>
		public int GuideId { get; private set; }

		/// <summary>
		/// 步骤 Id。
		/// </summary>
		public int StepId { get; private set; }

		/// <summary>
		/// 创建引导步骤完成事件。
		/// </summary>
		/// <param name="guideId">引导组 Id。</param>
		/// <param name="stepId">步骤 Id。</param>
		/// <returns>创建好的事件参数。</returns>
		public static GuideStepCompletedEventArgs Create(int guideId, int stepId)
		{
			var eventArgs = ReferencePool.Acquire<GuideStepCompletedEventArgs>();
			eventArgs.GuideId = guideId;
			eventArgs.StepId = stepId;
			return eventArgs;
		}

		/// <summary>
		/// 清理引用。
		/// </summary>
		public override void Clear()
		{
			GuideId = 0;
			StepId = 0;
		}
	}
}

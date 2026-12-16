using Hotfix.Framework.Core;
using Hotfix.Framework.Event;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 引导组完成事件。
	/// </summary>
	public sealed class GuideGroupCompletedEventArgs : GameEventArgs
	{
		/// <summary>
		/// 引导组 Id。
		/// </summary>
		public int GuideId { get; private set; }

		/// <summary>
		/// 创建引导组完成事件。
		/// </summary>
		/// <param name="guideId">引导组 Id。</param>
		/// <returns>创建好的事件参数。</returns>
		public static GuideGroupCompletedEventArgs Create(int guideId)
		{
			var eventArgs = ReferencePool.Acquire<GuideGroupCompletedEventArgs>();
			eventArgs.GuideId = guideId;
			return eventArgs;
		}

		/// <summary>
		/// 清理引用。
		/// </summary>
		public override void Clear()
		{
			GuideId = 0;
		}
	}
}

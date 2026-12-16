using Hotfix.Framework.Core;
using Hotfix.Framework.Event;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 引导目标丢失事件。
	/// </summary>
	public sealed class GuidanceTargetLostEventArgs : GameEventArgs
	{
		/// <summary>
		/// 创建引导目标丢失事件。
		/// </summary>
		/// <returns>创建好的事件参数。</returns>
		public static GuidanceTargetLostEventArgs Create()
		{
			var eventArgs = ReferencePool.Acquire<GuidanceTargetLostEventArgs>();
			return eventArgs;
		}

		/// <summary>
		/// 清理引用。
		/// </summary>
		public override void Clear()
		{
		}
	}
}

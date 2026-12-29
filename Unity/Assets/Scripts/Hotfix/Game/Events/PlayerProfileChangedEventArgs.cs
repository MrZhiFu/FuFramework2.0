using Hotfix.Framework.Core;
using Hotfix.Framework.Event;

namespace Hotfix.Game.Events
{
	/// <summary>
	/// 当前角色资料已更新，界面从角色缓存读取最新值。
	/// </summary>
	public sealed class PlayerProfileChangedEventArgs : GameEventArgs
	{
		/// <summary>
		/// 从引用池获取通知。
		/// </summary>
		/// <returns>本次资料变更事件。</returns>
		public static PlayerProfileChangedEventArgs Create() => ReferencePool.Acquire<PlayerProfileChangedEventArgs>();

		/// <summary>
		/// 事件不持有角色数据，回收时无需清理。
		/// </summary>
		public override void Clear() { }
	}
}

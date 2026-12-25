// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.ActionScheduler
{
	/// <summary>
	/// 全局动作优先级：数值越大优先级越高。
	/// </summary>
	public enum EActionPriority
	{
		/// <summary>
		/// 等待型 UI
		/// </summary>
		WaitUI = 0,

		/// <summary>
		/// 活动弹窗
		/// </summary>
		ActivityPopup = 100,

		/// <summary>
		/// 功能解锁
		/// </summary>
		FeatureUnlock = 200,

		/// <summary>
		/// 紧急剧情
		/// </summary>
		EmergencyStory = 300,

		/// <summary>
		/// 新手引导
		/// </summary>
		Guide = 400,
	}
}

using System.IO;
using Hotfix.Framework.ActionScheduler;
using Hotfix.Framework.Event;
using Hotfix.Framework.Scene;
using Hotfix.Framework.UI;
using Hotfix.Framework.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	public sealed partial class GuideModule
	{
		/// <summary>
		/// 订阅事件总线上的引导触发源。
		/// </summary>
		private void SubscribeEvents()
		{
			if (m_eventModule == null) return;
			m_eventModule.Subscribe<LoadSceneSuccessEventArgs>(OnSceneLoadSuccess);
			m_eventModule.Subscribe<OpenUISuccessEventArgs>(OnUIOpenSuccess);
			m_eventModule.Subscribe<ActionSlotGrantedEventArgs>(OnActionSlotGranted);
			m_eventModule.Subscribe<GuidanceTargetLostEventArgs>(OnGuidanceTargetLost);
		}

		/// <summary>
		/// 退订事件。
		/// </summary>
		private void UnsubscribeEvents()
		{
			if (m_eventModule == null) return;
			m_eventModule.Unsubscribe<LoadSceneSuccessEventArgs>(OnSceneLoadSuccess);
			m_eventModule.Unsubscribe<OpenUISuccessEventArgs>(OnUIOpenSuccess);
			m_eventModule.Unsubscribe<ActionSlotGrantedEventArgs>(OnActionSlotGranted);
			m_eventModule.Unsubscribe<GuidanceTargetLostEventArgs>(OnGuidanceTargetLost);
		}

		/// <summary>
		/// 场景加载成功 → 记下 EnterScene 触发键待检查。
		/// </summary>
		/// <param name="e">事件参数（内部转成 LoadSceneSuccessEventArgs）。</param>
		private void OnSceneLoadSuccess(GameEventArgs e)
		{
			if (e is not LoadSceneSuccessEventArgs args) return;
			var sceneName = Path.GetFileNameWithoutExtension(args.SceneName ?? string.Empty);
			MarkTriggerDirty(EGuideTriggerType.EnterScene, sceneName);
		}

		/// <summary>
		/// 界面打开成功 → 记下 UIOpen 触发键待检查。
		/// </summary>
		/// <param name="e">事件参数（内部转成 OpenUISuccessEventArgs）。</param>
		private void OnUIOpenSuccess(GameEventArgs e)
		{
			if (e is not OpenUISuccessEventArgs args) return;
			if (args.Win == null) return;
			MarkTriggerDirty(EGuideTriggerType.UIOpen, args.Win.WinName);
		}

		/// <summary>
		/// 动作槽位授权 → 重试调度。
		/// </summary>
		/// <param name="e">事件参数。</param>
		private void OnActionSlotGranted(GameEventArgs e)
		{
			TryDequeueNext();
		}

		/// <summary>
		/// 手指目标丢失 → 中断当前引导。
		/// </summary>
		/// <param name="e">事件参数。</param>
		private void OnGuidanceTargetLost(GameEventArgs e)
		{
			AbortCurrentGuide();
		}
	}
}

using UnityEngine;
using Hotfix.Framework.Core;
using Hotfix.Framework.UI;
using Hotfix.Framework.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	public sealed partial class GuideModule
	{
		/// <summary>
		/// 每帧检测玩家无操作时长，按间隔记下 PlayerIdle 触发键待检查。
		/// </summary>
		/// <param name="unscaledDeltaTime">不受时间缩放影响的帧间隔（秒）。</param>
		private void TickPlayerIdle(float unscaledDeltaTime)
		{
			if (HasAnyInput())
			{
				m_idleSeconds = 0f;
				return;
			}
			if (m_currentGuide != null)
			{
				m_idleSeconds = 0f;
				return;
			}
			m_idleSeconds += unscaledDeltaTime;
			m_idlePollTimer += unscaledDeltaTime;
			if (m_idlePollTimer < IDLE_POLL_INTERVAL) return;
			m_idlePollTimer = 0f;
			if (!m_typedIndex.ContainsKey(EGuideTriggerType.PlayerIdle)) return;
			if (!IsPlayerIdleGateSatisfied()) return;
			MarkTriggerDirty(EGuideTriggerType.PlayerIdle, string.Empty);
		}

		/// <summary>
		/// 重置空闲计时（引导开始/结束时调用）。
		/// </summary>
		private void ResetIdleTimer()
		{
			m_idleSeconds = 0f;
			m_idlePollTimer = 0f;
		}

		/// <summary>
		/// PlayerIdle 门控：无引导运行且主界面在 MainUI 层栈顶。
		/// </summary>
		/// <returns>满足空闲触发门控返回 true（无当前引导且 MainUI 层栈顶是 WinMain）。</returns>
		private bool IsPlayerIdleGateSatisfied()
		{
			if (m_currentGuide != null) return false;
			var uiModule = ModuleManager.GetModule<UIModule>();
			if (uiModule == null) return false;
			// 按 MainUI 层取栈顶：全局 GetTop 会被 Tips 层常驻窗口（如 WinFlyItem）盖住
			var mainTop = uiModule.GetTop(EUILayer.MainUI);
			return mainTop != null && mainTop.WinName == MAIN_WIN_NAME;
		}

		/// <summary>
		/// 旧版 Input Manager 是否有任意输入。
		/// </summary>
		/// <returns>本帧有任意按键或触摸返回 true。</returns>
		private static bool HasAnyInput()
		{
			return Input.anyKeyDown || Input.touchCount > 0;
		}
	}
}

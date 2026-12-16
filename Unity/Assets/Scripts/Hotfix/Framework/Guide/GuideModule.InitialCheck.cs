using System.IO;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Core;
using Hotfix.Framework.Scene;
using Hotfix.Framework.UI;
using Hotfix.Game.Config;
using UnityEngine.SceneManagement;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	public sealed partial class GuideModule
	{
		/// <summary>登录完成后执行一次全表扫描并尝试启动。</summary>
		private void CheckInitialTriggers()
		{
			ScanAndEnqueueTriggerableGuides();
			TryDequeueNext();
		}

		/// <summary>扫描全表：未完成且条件成立的引导组入队。</summary>
		private void ScanAndEnqueueTriggerableGuides()
		{
			var table = m_configModule?.GetConfig<TbGuideGroup>();
			if (table == null) return;
			var groups = table.All;
			for (var i = 0; i < groups.Length; i++)
			{
				var group = groups[i];
				if (!group.IsRepeatable && m_completedGuideIds.Contains(group.Id)) continue;
				if (m_currentGuide != null && m_currentGuide.Config.Id == group.Id) continue;
				if (IsInPendingQueue(group.Id)) continue;
				if (IsUnconditionalConfig(group)) continue;
				if (!IsTriggerMatch(group.Id, null, false)) continue;
				TryTriggerGuide(group.Id);
			}
		}

		/// <summary>
		/// 判定引导组触发条件：(Trigger[] 全满足) OR (TriggerOr[] 全满足)。
		/// </summary>
		/// <param name="guideId">引导组 Id。</param>
		/// <param name="skipType">事件驱动时视为已满足的瞬态类型。</param>
		/// <param name="treatTransient">出队重校验时为 true：瞬态条件直接视为满足。</param>
		private bool IsTriggerMatch(int guideId, EGuideTriggerType? skipType, bool treatTransient)
		{
			var table = m_configModule?.GetConfig<TbGuideGroup>();
			var group = table?.Get(guideId);
			if (group == null) return false;
			if (IsAllTriggersMatch(group.Trigger, skipType, treatTransient)) return true;
			if (IsAllTriggersMatch(group.TriggerOr, skipType, treatTransient)) return true;
			return false;
		}

		/// <summary>判定一组触发条件是否全部满足（空数组视为不满足，归入无条件组）。</summary>
		private bool IsAllTriggersMatch(GuideTrigger[] triggers, EGuideTriggerType? skipType, bool treatTransient)
		{
			if (triggers == null || triggers.Length == 0) return false;
			for (var i = 0; i < triggers.Length; i++)
			{
				if (!CheckSingleTrigger(triggers[i], skipType, treatTransient)) return false;
			}
			return true;
		}

		/// <summary>判定单个触发条件是否满足（状态型实时重检）。</summary>
		private bool CheckSingleTrigger(GuideTrigger trigger, EGuideTriggerType? skipType, bool treatTransient)
		{
			if (skipType.HasValue && trigger.Type == skipType.Value) return true;
			if (treatTransient && GetSkipType(trigger.Type).HasValue) return true;
			switch (trigger.Type)
			{
				case EGuideTriggerType.EnterScene:
					return IsSceneLoaded(trigger.TargetId);
				case EGuideTriggerType.UIOpen:
					return IsUITop(trigger.TargetId);
				case EGuideTriggerType.GuideCompleted:
					return int.TryParse(trigger.TargetId, out var guideId) && IsGuideCompleted(guideId);
				case EGuideTriggerType.PlayerIdle:
					return IsPlayerIdleGateSatisfied() && m_idleSeconds >= trigger.TargetCount;
				default:
					return false;
			}
		}

		/// <summary>指定名字的场景是否已加载。</summary>
		private static bool IsSceneLoaded(string sceneName)
		{
			if (string.IsNullOrEmpty(sceneName)) return false;
			var sceneModule = ModuleManager.GetModule<SceneModule>();
			if (sceneModule == null) return false;
			var paths = sceneModule.GetAllLoadedSceneAssetPaths();
			for (var i = 0; i < paths.Length; i++)
			{
				if (Path.GetFileNameWithoutExtension(paths[i]) == sceneName) return true;
			}
			return false;
		}

		/// <summary>指定窗口是否处于其所属层级的栈顶（全局 GetTop 会被 Tips 层常驻窗口遮挡）。</summary>
		private bool IsUITop(string winName)
		{
			if (string.IsNullOrEmpty(winName)) return false;
			var uiModule = ModuleManager.GetModule<UIModule>();
			if (uiModule == null) return false;
			var uiConfig = m_configModule?.GetConfig<TbUIConfig>()?.Get(winName);
			if (uiConfig == null)
			{
				FuLogger.LogWarning($"界面配置缺失，UIOpen 触发退化为全局栈顶判断：{winName}");
				var fallbackTop = uiModule.GetTop();
				return fallbackTop != null && fallbackTop.WinName == winName;
			}
			var top = uiModule.GetTop(uiConfig.Layer);
			return top != null && top.WinName == winName;
		}
	}
}

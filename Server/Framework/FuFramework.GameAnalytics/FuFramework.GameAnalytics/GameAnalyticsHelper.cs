using System;
using System.Collections.Generic;
using GameAnalyticsSDK.Net;

// ReSharper disable once CheckNamespace
namespace FuFramework.GameAnalytics;

/// <summary>
/// 游戏分析帮助类
/// </summary>
public static class GameAnalyticsHelper
{
	/// <summary>
	/// 只有分析服务已完成初始化时才允许上报。
	/// </summary>
	private static volatile bool s_isInit;

	/// <summary>
	/// 使用启动器注入的凭据初始化分析服务。
	/// </summary>
	/// <param name="gameKey">分析服务分配的游戏标识。</param>
	/// <param name="gameSecret">由部署环境提供的密钥。</param>
	/// <param name="version">程序集版本</param>
	public static void Init(string gameKey, string gameSecret, string version)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(gameKey);
		ArgumentException.ThrowIfNullOrWhiteSpace(gameSecret);
		ArgumentException.ThrowIfNullOrWhiteSpace(version);
		GameAnalyticsSDK.Net.GameAnalytics.ConfigureBuild("game_frame_x server " + version);
		GameAnalyticsSDK.Net.GameAnalytics.Initialize(gameKey, gameSecret);
		s_isInit = true;
	}

	/// <summary>
	/// 设置全局自定义事件字段
	/// </summary>
	/// <param name="customFields">自定义参数</param>
	public static void SetGlobalCustomEventFields(Dictionary<string, object> customFields)
	{
		if (s_isInit)
		{
			ArgumentNullException.ThrowIfNull(customFields);
			GameAnalyticsSDK.Net.GameAnalytics.SetGlobalCustomEventFields(customFields);
		}
	}

	/// <summary>
	/// 提交自定义事件 ID。用于跟踪游戏特别需要的指标。
	/// </summary>
	/// <param name="eventId">事件ID</param>
	/// <param name="customFields">自定义参数</param>
	public static void Event(string eventId, Dictionary<string, object> customFields = null)
	{
		if (s_isInit)
		{
			ArgumentException.ThrowIfNullOrWhiteSpace(eventId);
			GameAnalyticsSDK.Net.GameAnalytics.AddDesignEvent(eventId, customFields);
		}
	}

	/// <summary>
	/// 在 GA 服务器上支持收据验证的应用内购买。
	/// </summary>
	/// <param name="currency">货币类型</param>
	/// <param name="amount">数量</param>
	/// <param name="itemType">道具类型</param>
	/// <param name="itemId">道具ID</param>
	/// <param name="cartType">购买方式</param>
	/// <param name="customFields">自定义参数</param>
	/// <param name="mergeFields">是否合并参数</param>
	public static void Business(string currency, int amount, string itemType, string itemId, string cartType, IDictionary<string, object> customFields = null, bool mergeFields = false)
	{
		if (s_isInit)
		{
			GameAnalyticsSDK.Net.GameAnalytics.AddBusinessEvent(currency, amount, itemType, itemId, cartType, customFields, mergeFields);
		}
	}

	/// <summary>
	/// 级别尝试与开始，失败和完成事件。
	/// </summary>
	/// <param name="progressionStatus">进程状态</param>
	/// <param name="progression01">进程1</param>
	/// <param name="progression02">进程2</param>
	/// <param name="progression03">进程3</param>
	/// <param name="score">分数</param>
	/// <param name="customFields">自定义参数</param>
	/// <param name="mergeFields">是否合并参数</param>
	public static void Progression(EProgressionStatus progressionStatus, string progression01, string progression02, string progression03, double score, IDictionary<string, object> customFields = null, bool mergeFields = false)
	{
		if (s_isInit)
		{
			var progressionStatus2 = EGAProgressionStatus.Undefined;
			switch (progressionStatus)
			{
			case EProgressionStatus.Start:
				progressionStatus2 = EGAProgressionStatus.Start;
				break;
			case EProgressionStatus.Complete:
				progressionStatus2 = EGAProgressionStatus.Complete;
				break;
			case EProgressionStatus.Fail:
				progressionStatus2 = EGAProgressionStatus.Fail;
				break;
			}
			GameAnalyticsSDK.Net.GameAnalytics.AddProgressionEvent(progressionStatus2, progression01, progression02, progression03, score, customFields, mergeFields);
		}
	}

	/// <summary>
	/// 记录虚拟资源的获取和消耗。
	/// </summary>
	/// <param name="resourceFlowType">资源流动类型</param>
	/// <param name="currency">货币</param>
	/// <param name="amount">数量</param>
	/// <param name="itemType">道具类型</param>
	/// <param name="itemId">道具ID</param>
	/// <param name="customFields">自定义字段</param>
	/// <param name="mergeFields">是否合并字段</param>
	public static void Resource(EResourceFlowType resourceFlowType, string currency, float amount, string itemType, string itemId, IDictionary<string, object> customFields = null, bool mergeFields = false)
	{
		if (s_isInit)
		{
			var flowType = EGAResourceFlowType.Undefined;
			switch (resourceFlowType)
			{
			case EResourceFlowType.Source:
				flowType = EGAResourceFlowType.Source;
				break;
			case EResourceFlowType.Sink:
				flowType = EGAResourceFlowType.Sink;
				break;
			}
			GameAnalyticsSDK.Net.GameAnalytics.AddResourceEvent(flowType, currency, amount, itemType, itemId, customFields, mergeFields);
		}
	}

	/// <summary>
	/// 提交异常堆栈跟踪或自定义错误消息。
	/// </summary>
	/// <param name="errorLevel">日志等级</param>
	/// <param name="message">消息内容</param>
	/// <param name="customFields">自定义字段</param>
	/// <param name="mergeFields">是否合并字段</param>
	public static void Error(ErrorLevel errorLevel, string message, IDictionary<string, object> customFields = null, bool mergeFields = false)
	{
		if (s_isInit)
		{
			var severity = EGAErrorSeverity.Undefined;
			switch (errorLevel)
			{
			case ErrorLevel.Undefined:
				severity = EGAErrorSeverity.Undefined;
				break;
			case ErrorLevel.Debug:
				severity = EGAErrorSeverity.Debug;
				break;
			case ErrorLevel.Info:
				severity = EGAErrorSeverity.Info;
				break;
			case ErrorLevel.Warning:
				severity = EGAErrorSeverity.Warning;
				break;
			case ErrorLevel.Error:
				severity = EGAErrorSeverity.Error;
				break;
			case ErrorLevel.Critical:
				severity = EGAErrorSeverity.Critical;
				break;
			}
			GameAnalyticsSDK.Net.GameAnalytics.AddErrorEvent(severity, message, customFields, mergeFields);
		}
	}
}

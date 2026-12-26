using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Core.Abstractions.Events;
using FuFramework.Core.Actors;
using FuFramework.Core.Hotfix;
using FuFramework.Core.Timer.Handler;
using FuFramework.Core.Utility;
using FuFramework.Foundation.Logger;
using Quartz;
using Quartz.Impl;
using Quartz.Logging;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Timer;

/// <summary>
/// Quartz定时器
/// 提供基于Quartz的定时任务调度功能,支持热更新和非热更新两种模式
/// </summary>
public static partial class QuartzTimer
{
	/// <summary>
	/// 定时器任务执行助手类
	/// 负责执行定时任务并处理异常情况
	/// </summary>
	private sealed class TimerJobHelper : IJob
	{
		/// <summary>
		/// 执行定时任务
		/// </summary>
		/// <param name="context">任务执行上下文</param>
		/// <returns>表示异步操作的任务</returns>
		public async Task Execute(IJobExecutionContext context)
		{
			string handlerType = context.JobDetail.JobDataMap.GetString(TIMER_KEY);
			try
			{
				GameEventArgs eventArgs = context.JobDetail.JobDataMap.Get(ParamKey) as GameEventArgs;
				ITimerHandler handler = HotfixManager.GetInstance<ITimerHandler>(handlerType);
				if (handler != null)
				{
					var actorId = context.JobDetail.JobDataMap.GetLong(ACTOR_ID_KEY);
					var componentAgent = await ActorManager.GetComponentAgent(actorId, handler.AgentType);
					if (componentAgent != null)
					{
						await componentAgent.SendAsync(() => handler.InnerHandleTimer(componentAgent, eventArgs),
							checkLock: false, cancellationToken: context.CancellationToken);
						return;
					}
				}
				LogHelper.Error("错误的ITimerHandler类型，回调失败 type:" + handlerType);
			}
			catch (Exception ex)
			{
				LogHelper.Error(ex);
			}
			finally
			{
				if (context.NextFireTimeUtc == null)
				{
					var actorId = context.JobDetail.JobDataMap.GetLong(ACTOR_ID_KEY);
					var ids = ActorManager.GetActor(actorId)?.ScheduleIdSet;
					if (ids != null)
					{
						lock (ids) ids.Remove(long.Parse(context.JobDetail.Key.Name));
					}
				}
			}
		}
	}

	/// <summary>
	/// 统计工具实例,用于记录定时器的使用情况
	/// </summary>
	private static readonly StatisticsTool sr_statisticsTool;

	/// <summary>
	/// Quartz调度器实例
	/// </summary>
	private static IScheduler s_scheduler;

	/// <summary>
	/// 任务ID生成器的初始值,基于当前时间的Ticks
	/// </summary>
	private static long s_id;

	/// <summary>
	/// 任务参数的键名
	/// </summary>
	public const string ParamKey = "param";

	/// <summary>
	/// Actor ID的键名
	/// </summary>
	private const string ACTOR_ID_KEY = "actor_id";

	/// <summary>
	/// 定时器类型的键名
	/// </summary>
	private const string TIMER_KEY = "timer";

	/// <summary>
	/// 每隔一段时间执行一次的定时任务
	/// </summary>
	/// <typeparam name="T">定时器处理器类型,必须实现ITimerHandler接口</typeparam>
	/// <param name="actorId">Actor的唯一标识,用于定位执行任务的Actor</param>
	/// <param name="delay">首次执行前的延迟时间</param>
	/// <param name="interval">每次执行之间的间隔时间</param>
	/// <param name="eventArgs">传递给定时器处理器的自定义参数</param>
	/// <param name="repeatCount">循环次数,设置为-1表示无限循环执行</param>
	/// <param name="isMissFire">是否允许错过执行</param>
	/// <returns>生成的定时任务ID,可用于后续管理该任务</returns>
	public static long Schedule<T>(long actorId, TimeSpan delay, TimeSpan interval, GameEventArgs eventArgs = null, int repeatCount = -1, bool isMissFire = true) where T : ITimerHandler
	{
		long num = NextId();
		DateTimeOffset startTimeUtc = DateTimeOffset.Now.Add(delay);
		TriggerBuilder triggerBuilder = ((repeatCount >= 0) ? TriggerBuilder.Create().StartAt(startTimeUtc).WithSimpleSchedule(delegate(SimpleScheduleBuilder x)
		{
			SimpleScheduleBuilder simpleScheduleBuilder = x.WithInterval(interval).WithRepeatCount(repeatCount);
			if (isMissFire)
			{
				simpleScheduleBuilder.WithMisfireHandlingInstructionIgnoreMisfires();
			}
		}) : TriggerBuilder.Create().StartAt(startTimeUtc).WithSimpleSchedule(delegate(SimpleScheduleBuilder x)
		{
			SimpleScheduleBuilder simpleScheduleBuilder2 = x.WithInterval(interval).RepeatForever();
			if (isMissFire)
			{
				simpleScheduleBuilder2.WithMisfireHandlingInstructionIgnoreMisfires();
			}
		}));
		Register(actorId, num, GetJobDetail<T>(num, actorId, eventArgs), triggerBuilder.Build());
		return num;
	}

	/// <summary>
	/// 延迟执行一次的定时任务
	/// </summary>
	/// <typeparam name="T">定时器处理器类型,必须实现ITimerHandler接口</typeparam>
	/// <param name="actorId">Actor的唯一标识,用于定位执行任务的Actor</param>
	/// <param name="delay">延迟执行的时间</param>
	/// <param name="eventArgs">传递给定时器处理器的自定义参数</param>
	/// <returns>生成的定时任务ID,可用于后续管理该任务</returns>
	public static long Delay<T>(long actorId, TimeSpan delay, GameEventArgs eventArgs = null) where T : ITimerHandler
	{
		long num = NextId();
		DateTimeOffset startTimeUtc = DateTimeOffset.Now.Add(delay);
		ITrigger trigger = TriggerBuilder.Create().StartAt(startTimeUtc).WithSimpleSchedule(delegate(SimpleScheduleBuilder x)
		{
			x.WithMisfireHandlingInstructionNextWithRemainingCount();
		})
			.Build();
		Register(actorId, num, GetJobDetail<T>(num, actorId, eventArgs), trigger);
		return num;
	}

	/// <summary>
	/// 基于Cron表达式的定时任务
	/// </summary>
	/// <typeparam name="T">定时器处理器类型,必须实现ITimerHandler接口</typeparam>
	/// <param name="actorId">Actor的唯一标识,用于定位执行任务的Actor</param>
	/// <param name="cronExpression">标准的Cron表达式,用于配置复杂的执行时间规则</param>
	/// <param name="eventArgs">传递给定时器处理器的自定义参数</param>
	/// <returns>生成的定时任务ID,可用于后续管理该任务</returns>
	public static long WithCronExpression<T>(long actorId, string cronExpression, GameEventArgs eventArgs = null) where T : ITimerHandler
	{
		long num = NextId();
		ITrigger trigger = TriggerBuilder.Create().StartNow().WithCronSchedule(cronExpression)
			.Build();
		Register(actorId, num, GetJobDetail<T>(num, actorId, eventArgs), trigger);
		return num;
	}

	/// <summary>
	/// 每日定时执行的任务
	/// </summary>
	/// <typeparam name="T">定时器处理器类型,必须实现ITimerHandler接口</typeparam>
	/// <param name="actorId">Actor的唯一标识,用于定位执行任务的Actor</param>
	/// <param name="hour">指定执行的小时(0-23)</param>
	/// <param name="minute">指定执行的分钟(0-59)</param>
	/// <param name="eventArgs">传递给定时器处理器的自定义参数</param>
	/// <returns>生成的定时任务ID,可用于后续管理该任务</returns>
	/// <exception cref="T:System.ArgumentOutOfRangeException">当hour或minute参数超出有效范围时抛出</exception>
	public static long Daily<T>(long actorId, int hour, int minute, GameEventArgs eventArgs = null) where T : ITimerHandler
	{
		if (hour < 0 || hour >= 24 || minute < 0 || minute >= 60)
		{
			throw new ArgumentOutOfRangeException($"定时器参数错误 TimerHandler:{typeof(T).FullName} {"hour"}:{hour} {"minute"}:{minute}");
		}
		long num = NextId();
		ITrigger trigger = TriggerBuilder.Create().StartNow().WithSchedule(CronScheduleBuilder.DailyAtHourAndMinute(hour, minute))
			.Build();
		Register(actorId, num, GetJobDetail<T>(num, actorId, eventArgs), trigger);
		return num;
	}

	/// <summary>
	/// 在每周指定的多个日期执行的定时任务
	/// </summary>
	/// <typeparam name="T">定时器处理器类型,必须实现ITimerHandler接口</typeparam>
	/// <param name="actorId">Actor的唯一标识,用于定位执行任务的Actor</param>
	/// <param name="hour">指定执行的小时(0-23)</param>
	/// <param name="minute">指定执行的分钟(0-59)</param>
	/// <param name="gameEventArgs">传递给定时器处理器的自定义参数</param>
	/// <param name="dayOfWeeks">指定要执行的星期几,可以指定多个</param>
	/// <returns>生成的定时任务ID,可用于后续管理该任务</returns>
	/// <exception cref="T:System.ArgumentNullException">当dayOfWeeks参数为空或长度为0时抛出</exception>
	public static long WithDayOfWeeks<T>(long actorId, int hour, int minute, GameEventArgs gameEventArgs, params DayOfWeek[] dayOfWeeks) where T : ITimerHandler
	{
		if (dayOfWeeks == null || dayOfWeeks.Length == 0)
		{
			throw new ArgumentNullException($"定时每周执行 参数为空：{"dayOfWeeks"} TimerHandler:{typeof(T).FullName} actorId:{actorId} actorType:{ActorIdGenerator.GetActorType(actorId)}");
		}
		long num = NextId();
		ITrigger trigger = TriggerBuilder.Create().StartNow().WithSchedule(CronScheduleBuilder.AtHourAndMinuteOnGivenDaysOfWeek(hour, minute, dayOfWeeks))
			.Build();
		Register(actorId, num, GetJobDetail<T>(num, actorId, gameEventArgs), trigger);
		return num;
	}

	/// <summary>
	/// 每周固定某天执行的定时任务
	/// </summary>
	/// <typeparam name="T">定时器处理器类型,必须实现ITimerHandler接口</typeparam>
	/// <param name="actorId">Actor的唯一标识,用于定位执行任务的Actor</param>
	/// <param name="dayOfWeek">指定执行的星期几</param>
	/// <param name="hour">指定执行的小时(0-23)</param>
	/// <param name="minute">指定执行的分钟(0-59)</param>
	/// <param name="gameEventArgs">传递给定时器处理器的自定义参数</param>
	/// <returns>生成的定时任务ID,可用于后续管理该任务</returns>
	public static long Weekly<T>(long actorId, DayOfWeek dayOfWeek, int hour, int minute, GameEventArgs gameEventArgs = null) where T : ITimerHandler
	{
		long num = NextId();
		ITrigger trigger = TriggerBuilder.Create().StartNow().WithSchedule(CronScheduleBuilder.WeeklyOnDayAndHourAndMinute(dayOfWeek, hour, minute))
			.Build();
		Register(actorId, num, GetJobDetail<T>(num, actorId, gameEventArgs), trigger);
		return num;
	}

	/// <summary>
	/// 每月固定某天执行的定时任务
	/// </summary>
	/// <typeparam name="T">定时器处理器类型,必须实现ITimerHandler接口</typeparam>
	/// <param name="actorId">Actor的唯一标识,用于定位执行任务的Actor</param>
	/// <param name="dayOfMonth">指定执行的日期(1-31)</param>
	/// <param name="hour">指定执行的小时(0-23)</param>
	/// <param name="minute">指定执行的分钟(0-59)</param>
	/// <param name="gameEventArgs">传递给定时器处理器的自定义参数</param>
	/// <returns>生成的定时任务ID,可用于后续管理该任务</returns>
	/// <exception cref="T:System.ArgumentException">当dayOfMonth参数超出有效范围时抛出</exception>
	public static long Monthly<T>(long actorId, int dayOfMonth, int hour, int minute, GameEventArgs gameEventArgs = null) where T : ITimerHandler
	{
		if ((dayOfMonth < 1 || dayOfMonth > 31) ? true : false)
		{
			throw new ArgumentException($"定时器参数错误 TimerHandler:{typeof(T).FullName} {"dayOfMonth"}:{dayOfMonth} actorId:{actorId} actorType:{ActorIdGenerator.GetActorType(actorId)}");
		}
		long num = NextId();
		ITrigger trigger = TriggerBuilder.Create().StartNow().WithSchedule(CronScheduleBuilder.MonthlyOnDayAndHourAndMinute(dayOfMonth, hour, minute))
			.Build();
		Register(actorId, num, GetJobDetail<T>(num, actorId, gameEventArgs), trigger);
		return num;
	}

	/// <summary>
	/// 静态构造函数
	/// 用于初始化调度器,确保只初始化一次
	/// </summary>
	static QuartzTimer()
	{
		sr_statisticsTool = new StatisticsTool();
		s_id = DateTime.UtcNow.Ticks;
		Init().GetAwaiter().GetResult();
		Start().GetAwaiter().GetResult();
	}

	/// <summary>
	/// 初始化定时任务调度器
	/// </summary>
	/// <remarks>
	/// 设置日志提供程序并创建调度器实例
	/// </remarks>
	/// <returns>调度器就绪后完成。</returns>
	private static async Task Init()
	{
		LogProvider.SetCurrentLogProvider(new ConsoleLogProvider());
		s_scheduler = await new StdSchedulerFactory().GetScheduler();
	}

	/// <summary>
	/// 启动定时任务调度器
	/// </summary>
	/// <returns>表示异步操作的任务</returns>
	/// <remarks>
	/// 启动调度器,使其开始处理已安排的任务
	/// </remarks>
	public static async Task Start()
	{
		if (s_scheduler.IsShutdown) await Init();
		await s_scheduler.Start();
	}

	/// <summary>
	/// 停止定时任务调度器
	/// </summary>
	/// <returns>表示异步操作的任务</returns>
	/// <remarks>
	/// 关闭调度器,停止所有正在运行的任务,并阻止新任务的触发
	/// </remarks>
	public static Task Stop()
	{
		return s_scheduler.Shutdown(waitForJobsToComplete: true);
	}

	/// <summary>
	/// 生成下一个任务ID
	/// </summary>
	/// <returns>新的任务ID</returns>
	private static long NextId()
	{
		return Interlocked.Increment(ref s_id);
	}

	/// <summary>
	/// 创建热更新定时任务的作业详情
	/// </summary>
	/// <typeparam name="T">定时器处理器类型</typeparam>
	/// <param name="id">任务ID</param>
	/// <param name="actorId">目标 Actor 的唯一编号。</param>
	/// <param name="eventArgs">任务参数</param>
	/// <returns>作业详情对象</returns>
	/// <exception cref="T:System.Exception">当定时器不在热更新程序集中时抛出</exception>
	private static IJobDetail GetJobDetail<T>(long id, long actorId, GameEventArgs eventArgs) where T : ITimerHandler
	{
		Type typeFromHandle = typeof(T);
		sr_statisticsTool.Count(typeFromHandle.FullName);
		if (typeFromHandle.Assembly != HotfixManager.HotfixAssembly)
		{
			throw new Exception("定时器代码需要在热更项目里");
		}
		IJobDetail jobDetail = JobBuilder.Create<TimerJobHelper>().WithIdentity(id + string.Empty).Build();
		jobDetail.JobDataMap.Add(ParamKey, eventArgs);
		jobDetail.JobDataMap.Add(ACTOR_ID_KEY, actorId);
		jobDetail.JobDataMap.Add(TIMER_KEY, typeFromHandle.FullName);
		return jobDetail;
	}

	/// <summary>
	/// 创建非热更新定时任务的作业详情
	/// </summary>
	/// <typeparam name="T">定时器处理器类型</typeparam>
	/// <param name="id">任务ID</param>
	/// <param name="gameEventArgs">任务参数</param>
	/// <returns>作业详情对象</returns>
	private static IJobDetail GetJobDetail<T>(long id, GameEventArgs gameEventArgs) where T : NotHotfixTimerHandler
	{
		sr_statisticsTool.Count(typeof(T).FullName);
		IJobDetail jobDetail = JobBuilder.Create<T>().WithIdentity(id + string.Empty).Build();
		jobDetail.JobDataMap.Add(ParamKey, gameEventArgs);
		return jobDetail;
	}

	/// <summary>
	/// 在调度前登记编号，避免零延迟回调先于登记完成；提交失败则撤回登记。
	/// </summary>
	/// <param name="actorId">任务所属 Actor。</param>
	/// <param name="id">任务编号。</param>
	/// <param name="job">Quartz 作业。</param>
	/// <param name="trigger">触发条件。</param>
	private static void Register(long actorId, long id, IJobDetail job, ITrigger trigger)
	{
		var ids = ActorManager.GetActor(actorId)?.ScheduleIdSet;
		if (ids != null)
		{
			lock (ids) ids.Add(id);
		}
		try
		{
			// 调度接口同步返回编号，Quartz 接收前不能向业务报告成功。
			s_scheduler.ScheduleJob(job, trigger).GetAwaiter().GetResult();
		}
		catch
		{
			if (ids != null)
			{
				lock (ids) ids.Remove(id);
			}
			throw;
		}
	}
}

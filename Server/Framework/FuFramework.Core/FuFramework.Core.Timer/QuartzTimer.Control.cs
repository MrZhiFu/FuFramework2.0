using System;
using System.Collections.Generic;
using FuFramework.Foundation.Logger;
using Quartz;
using Quartz.Logging;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Timer;

/// <summary>
/// 对已经创建的 Quartz 作业执行暂停、恢复和撤销。
/// </summary>
public static partial class QuartzTimer
{
	/// <summary>
	/// 控制台日志提供程序
	/// 用于处理Quartz的日志输出
	/// </summary>
	private class ConsoleLogProvider : ILogProvider
	{
		/// <summary>
		/// 获取日志记录器
		/// </summary>
		/// <param name="name">日志记录器名称</param>
		/// <returns>日志记录委托</returns>
		public Logger GetLogger(string name)
		{
			return delegate(LogLevel level, Func<string> func, Exception exception, object[] parameters)
			{
				if (func != null && level >= LogLevel.Warn)
				{
					if (level == LogLevel.Warn)
					{
						LogHelper.Warn(func(), parameters);
					}
					else
					{
						LogHelper.Error(func(), parameters);
					}
				}
				return true;
			};
		}

		/// <summary>
		/// 打开映射上下文
		/// </summary>
		/// <param name="key">键</param>
		/// <param name="value">值</param>
		/// <param name="destructure">是否解构</param>
		/// <returns>可释放的对象</returns>
		public IDisposable OpenMappedContext(string key, object value, bool destructure = false)
		{
			throw new NotImplementedException();
		}

		/// <summary>
		/// 打开嵌套上下文
		/// </summary>
		/// <param name="message">消息</param>
		/// <returns>可释放的对象</returns>
		public IDisposable OpenNestedContext(string message)
		{
			throw new NotImplementedException();
		}
	}

	/// <summary>
	/// 取消订阅定时任务
	/// </summary>
	/// <param name="id">要取消的定时任务ID</param>
	[Obsolete("请使用Remove(long id)")]
	public static void UnSchedule(long id)
	{
		Remove(id);
	}

	/// <summary>
	/// 批量取消订阅定时任务
	/// </summary>
	/// <param name="set">要取消的定时任务ID集合</param>
	[Obsolete("请使用Remove(IEnumerable<long> set)")]
	public static void UnSchedule(IEnumerable<long> set)
	{
		Remove(set);
	}

	/// <summary>
	/// 删除指定的定时任务
	/// </summary>
	/// <param name="id">要删除的定时任务ID</param>
	public static void Remove(long id)
	{
		if (id > 0)
		{
			s_scheduler.DeleteJob(JobKey.Create(id.ToString())).GetAwaiter().GetResult();
		}
	}

	/// <summary>
	/// 批量删除定时任务
	/// </summary>
	/// <param name="set">要删除的定时任务ID集合</param>
	public static void Remove(IEnumerable<long> set)
	{
		List<long> snapshot;
		lock (set) snapshot = new List<long>(set);
		foreach (var id in snapshot)
		{
			Remove(id);
			if (set is HashSet<long> ids)
			{
				lock (ids) ids.Remove(id);
			}
		}
	}

	/// <summary>
	/// 暂停指定的定时任务
	/// </summary>
	/// <param name="id">要暂停的定时任务ID</param>
	public static void Pause(long id)
	{
		if (id > 0)
		{
			s_scheduler.PauseJob(JobKey.Create(id.ToString())).GetAwaiter().GetResult();
		}
	}

	/// <summary>
	/// 批量暂停定时任务
	/// </summary>
	/// <param name="set">要暂停的定时任务ID集合</param>
	public static void Pause(IEnumerable<long> set)
	{
		foreach (long item in set)
		{
			Pause(item);
		}
	}

	/// <summary>
	/// 恢复指定的定时任务
	/// </summary>
	/// <param name="id">要恢复的定时任务ID</param>
	public static void Resume(long id)
	{
		if (id > 0)
		{
			s_scheduler.ResumeJob(JobKey.Create(id.ToString())).GetAwaiter().GetResult();
		}
	}

	/// <summary>
	/// 批量恢复定时任务
	/// </summary>
	/// <param name="set">要恢复的定时任务ID集合</param>
	public static void Resume(IEnumerable<long> set)
	{
		foreach (long item in set)
		{
			Resume(item);
		}
	}
}

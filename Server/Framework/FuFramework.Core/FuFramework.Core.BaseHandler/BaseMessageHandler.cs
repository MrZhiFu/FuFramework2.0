using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Foundation.Logger;
using FuFramework.NetWork;
using FuFramework.NetWork.Abstractions;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.BaseHandler;

/// <summary>
/// 基础消息处理器
/// </summary>
public abstract class BaseMessageHandler : IMessageHandler
{
	/// <summary>
	/// 确保消息与连接都已绑定，才能执行处理器。
	/// </summary>
	private bool m_isInit;

	/// <summary>
	/// 监控器
	/// </summary>
	private Stopwatch m_stopwatch;

	/// <summary>
	/// 网络频道
	/// </summary>
	public INetWorkChannel NetWorkChannel { get; private set; }

	/// <summary>
	/// 消息对象
	/// </summary>
	public INetworkMessage Message { get; private set; }

	/// <summary>
	/// 初始化
	/// 子类实现必须调用
	/// </summary>
	/// <param name="message">消息对象</param>
	/// <param name="netWorkChannel">网络渠道</param>
	/// <returns>初始化任务</returns>
	public virtual Task Init(INetworkMessage message, INetWorkChannel netWorkChannel)
	{
		m_stopwatch    = new Stopwatch();
		Message        = message;
		NetWorkChannel = netWorkChannel;
		m_isInit       = true;
		return Task.CompletedTask;
	}

	/// <summary>
	/// 在业务开始前检查连接，业务已启动时等待它退出再交还会话。
	/// </summary>
	/// <param name="timeout">处理超时毫秒数，由消息入口指定。</param>
	/// <param name="cancellationToken">接收请求的连接关闭时，取消尚未开始的业务。</param>
	/// <returns>执行任务</returns>
	public virtual async Task InnerAction(int timeout, CancellationToken cancellationToken)
	{
		if (!m_isInit)
		{
			throw new Exception("消息处理器未初始化,请调用先Init方法，如果已经子类实现了Init方法，请调用在子类Init中调用父类Init方法");
		}
		cancellationToken.ThrowIfCancellationRequested();
		var task = InnerActionAsync();
		try
		{
			await task.WaitAsync(TimeSpan.FromMilliseconds(timeout), cancellationToken);
		}
		catch when (!task.IsCompletedSuccessfully)
		{
			// 处理器仍持有会话，收包循环不能在它退出前继续派发。
			await task;
			throw;
		}
	}

	/// <summary>
	/// 动作异步
	/// </summary>
	/// <returns>动作执行任务</returns>
	protected abstract Task ActionAsync();

	/// <summary>
	/// 内部动作异步
	/// 记录执行时间并调用 <see cref="M:FuFramework.Core.BaseHandler.BaseMessageHandler.ActionAsync" />
	/// </summary>
	/// <returns>动作执行任务</returns>
	protected async Task InnerActionAsync()
	{
		if (GlobalSettings.CurrentSetting.IsMonitorTimeOut)
		{
			m_stopwatch.Restart();
			await ActionAsync();
			m_stopwatch.Stop();
			if (m_stopwatch.Elapsed.TotalSeconds >= GlobalSettings.CurrentSetting.MonitorTimeOutSeconds)
			{
				LogHelper.Warn($"消息处理器：{GetType().Name},UniqueId：{Message.UniqueId} 执行耗时：{m_stopwatch.ElapsedMilliseconds} ms");
			}
		}
		else if (GlobalSettings.CurrentSetting.IsDebug)
		{
			m_stopwatch.Restart();
			await ActionAsync();
			m_stopwatch.Stop();
			LogHelper.Debug($"消息处理器：{GetType().Name},UniqueId：{Message.UniqueId} 执行耗时：{m_stopwatch.ElapsedMilliseconds} ms");
		}
		else
		{
			await ActionAsync();
		}
	}
}

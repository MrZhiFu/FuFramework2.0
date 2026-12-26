using System;
using System.Threading.Tasks;
using FuFramework.Core.Abstractions;
using FuFramework.Core.Abstractions.Agent;
using FuFramework.Core.Hotfix;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Components;

/// <summary>
/// 基础组件基类
/// </summary>
public abstract class BaseComponent : IComponent, IState
{
	/// <summary>
	/// 防止多个调用方同时创建同一组件的代理。
	/// </summary>
	private readonly object m_cacheAgentLock = new();

	/// <summary>
	/// 热更期间重新取得代理，其他时候复用此实例。
	/// </summary>
	private IComponentAgent m_cacheAgent;

	/// <summary>
	/// 组件所属的 Actor 编号。
	/// </summary>
	internal long ActorId => Actor.Id;

	/// <summary>
	/// 是否是激活状态
	/// </summary>
	public bool IsActive { get; private set; }

	/// <summary>
	/// 是否准备完毕
	/// </summary>
	internal virtual bool ReadyToInactive => true;

	/// <summary>
	/// Actor 对象
	/// </summary>
	public IActor Actor { get; set; }

	/// <summary>
	/// 根据组件类型获取对应的 IComponentAgent 数据
	/// </summary>
	/// <param name="refAssemblyType">引用程序集，如果为 null 则使用当前程序集引用</param>
	/// <returns>IComponentAgent 实例</returns>
	public IComponentAgent GetAgent(Type refAssemblyType = null)
	{
		lock (m_cacheAgentLock)
		{
			if (m_cacheAgent != null && !HotfixManager.DoingHotfix)
			{
				return m_cacheAgent;
			}
			return m_cacheAgent = HotfixManager.GetAgent<IComponentAgent>(this, refAssemblyType);
		}
	}

	/// <summary>
	/// 清理缓存代理
	/// </summary>
	public void ClearCacheAgent()
	{
		m_cacheAgent = null;
	}

	/// <summary>
	/// 激活组件
	/// </summary>
	/// <returns>激活任务</returns>
	public virtual Task Active()
	{
		IsActive = true;
		return Task.CompletedTask;
	}

	/// <summary>
	/// 反激活组件
	/// </summary>
	/// <returns>反激活任务</returns>
	public virtual async Task Inactive()
	{
		IComponentAgent agent = GetAgent();
		if (agent != null)
		{
			await agent.Inactive();
		}
		IsActive = false;
	}

	/// <summary>
	/// 读取状态
	/// </summary>
	/// <returns>一个表示异步操作的任务，该任务在状态读取完成时完成</returns>
	/// <remarks>
	/// 此方法用于异步读取对象的当前状态信息
	/// </remarks>
	public abstract Task ReadStateAsync();

	/// <summary>
	/// 更新状态
	/// </summary>
	/// <returns>一个表示异步操作的任务，该任务在状态更新完成时完成</returns>
	/// <remarks>
	/// 此方法用于异步更新对象的状态信息
	/// 在状态发生变化时应调用此方法以保持状态的同步
	/// </remarks>
	public abstract Task WriteStateAsync();
}

using System;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Core.Abstractions.Agent;
using FuFramework.Core.Actors;
using FuFramework.NetWork.Abstractions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.BaseHandler;

/// <summary>
/// 基础组件处理器基类
/// </summary>
public abstract class BaseComponentHandler : BaseMessageHandler
{
	/// <summary>
	/// 组件代理ID
	/// </summary>
	protected long ActorId { get; set; }

	/// <summary>
	/// 组件代理类型
	/// </summary>
	protected abstract Type ComponentAgentType { get; }

	/// <summary>
	/// 缓存组件代理对象
	/// </summary>
	public IComponentAgent CacheComponent { get; protected set; }

	/// <summary>
	/// 不符合角色路由条件时返回给客户端的响应，不进入角色队列。
	/// </summary>
	protected IResponseMessage Rejection { get; set; }

	/// <summary>
	/// 确定目标角色或设置拒绝响应。
	/// </summary>
	/// <returns>角色路由检查任务。</returns>
	protected abstract Task InitActor();

	/// <summary>
	/// 初始化
	/// </summary>
	/// <param name="message">网络消息</param>
	/// <param name="netWorkChannel">网络通道</param>
	/// <returns>初始化任务</returns>
	public override async Task Init(INetworkMessage message, INetWorkChannel netWorkChannel)
	{
		await base.Init(message, netWorkChannel);
		Rejection = null;
		await InitActor();
		if (Rejection != null) return;

		if (CacheComponent == null)
		{
			CacheComponent = await ActorManager.GetComponentAgent(ActorId, ComponentAgentType);
		}
	}

	/// <summary>
	/// 拒绝响应直接发回原连接，合法请求由角色队列在出队时复核连接是否关闭。
	/// </summary>
	/// <param name="timeout">处理超时毫秒数，由消息入口指定。</param>
	/// <param name="cancellationToken">接收请求的连接关闭时，取消尚未开始的业务。</param>
	/// <returns>内部执行任务</returns>
	public override Task InnerAction(int timeout, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		if (Rejection != null)
		{
			Rejection.SetUniqueId(Message.UniqueId);
			return NetWorkChannel.WriteAsync(Rejection, cancellationToken).AsTask();
		}

		return CacheComponent.SendAsync(base.InnerActionAsync, timeout, cancellationToken: cancellationToken);
	}

	/// <summary>
	/// 根据组件类型获取对应的 IComponentAgent
	/// </summary>
	/// <typeparam name="TOtherAgent">组件代理类型</typeparam>
	/// <returns>组件代理任务</returns>
	protected Task<TOtherAgent> GetComponentAgent<TOtherAgent>() where TOtherAgent : IComponentAgent
	{
		return CacheComponent.GetComponentAgent<TOtherAgent>();
	}
}

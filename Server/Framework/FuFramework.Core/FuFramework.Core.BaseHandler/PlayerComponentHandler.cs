using System;
using System.Threading.Tasks;
using FuFramework.Core.Abstractions.Agent;
using FuFramework.Core.Utility;
using FuFramework.NetWork.Abstractions;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.BaseHandler;

/// <summary>
/// 玩家组件处理器
/// </summary>
public abstract class PlayerComponentHandler : BaseComponentHandler
{
	/// <summary>
	/// 当前请求没有有效角色时，由业务层提供对应的协议响应。
	/// </summary>
	protected abstract IResponseMessage UnboundResponse { get; }

	/// <summary>
	/// 玩家编号必须包含合法服号及玩家类型，不能按全局组件的短编号解析。
	/// </summary>
	/// <param name="id">请求中或连接上记录的角色编号。</param>
	/// <returns>是否符合玩家编号的编码规则。</returns>
	protected static bool IsPlayerId(long id)
	{
		var serverId = id >> GlobalConst.ServerIdOrModuleIdMask;
		return serverId is >= GlobalConst.MinServerId and <= GlobalConst.MaxServerId
		       && ActorIdGenerator.GetActorType(id) == GlobalConst.ActorTypePlayer;
	}

	/// <summary>
	/// 业务请求只能使用登录成功后写入本连接的角色编号。
	/// </summary>
	/// <returns>目标角色或拒绝响应已确定。</returns>
	protected override Task InitActor()
	{
		ActorId = NetWorkChannel.GetData<long>(GlobalConst.ActorIdKey);
		if (!IsPlayerId(ActorId)) Rejection = UnboundResponse;
		return Task.CompletedTask;
	}
}

/// <summary>
/// 玩家组件处理器
/// </summary>
/// <typeparam name="T">处理消息所需的组件代理类型。</typeparam>
public abstract class PlayerComponentHandler<T> : PlayerComponentHandler where T : IComponentAgent
{
	/// <summary>
	/// 组件代理类型
	/// </summary>
	protected override Type ComponentAgentType => typeof(T);

	/// <summary>
	/// 缓存组件代理对象
	/// </summary>
	protected T ComponentAgent => (T)base.CacheComponent;
}

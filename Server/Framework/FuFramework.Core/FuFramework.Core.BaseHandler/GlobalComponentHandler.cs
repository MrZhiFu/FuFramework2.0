using System;
using System.Threading.Tasks;
using FuFramework.Core.Abstractions.Agent;
using FuFramework.Core.Components;
using FuFramework.Core.Hotfix;
using FuFramework.Core.Utility;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.BaseHandler;

/// <summary>
/// 全局组件处理器
/// </summary>
public abstract class GlobalComponentHandler : BaseComponentHandler
{
	/// <summary>
	/// 从已登记的代理关系找到全局组件所属的 Actor。
	/// </summary>
	/// <returns>确定目标 Actor 编号后即完成。</returns>
	protected override Task InitActor()
	{
		if (base.ActorId <= 0)
		{
			ushort actorType = ComponentRegister.GetActorType(HotfixManager.GetComponentType(ComponentAgentType));
			base.ActorId = ActorIdGenerator.GetActorId(actorType);
		}
		return Task.CompletedTask;
	}
}

/// <summary>
/// 全局组件处理器
/// </summary>
/// <typeparam name="T">处理消息所需的组件代理类型。</typeparam>
public abstract class GlobalComponentHandler<T> : GlobalComponentHandler where T : IComponentAgent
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

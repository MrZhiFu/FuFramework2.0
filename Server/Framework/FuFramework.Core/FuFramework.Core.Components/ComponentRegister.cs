using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using FuFramework.Core.Abstractions;
using FuFramework.Core.Abstractions.Agent;
using FuFramework.Core.Abstractions.Attribute;
using FuFramework.Core.Actors;
using FuFramework.Core.Hotfix;
using FuFramework.Core.Utility;
using FuFramework.Foundation.Logger;
using FuFramework.Utility.Extensions;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Components;

/// <summary>
/// 组件注册器
/// </summary>
public static class ComponentRegister
{
	/// <summary>
	/// 按 Actor 类型列出需要激活的组件类型。
	/// </summary>
	private static readonly Dictionary<ushort, HashSet<Type>> sr_actorComponentDic = new();

	/// <summary>
	/// 按组件类型查找所属的 Actor 类型编号。
	/// </summary>
	internal static readonly Dictionary<Type, ushort> sr_ComponentActorDic = new();

	/// <summary>
	/// 按功能编号查找解锁后需要启用的组件。
	/// </summary>
	private static readonly Dictionary<int, HashSet<Type>> sr_funcComponentDic = new();

	/// <summary>
	/// 按组件类型查找对应的解锁功能编号。
	/// </summary>
	private static readonly Dictionary<Type, short> sr_componentFuncDic = new();

	/// <summary>
	/// 根据 CompType 获取对应的 ActorType 类型
	/// </summary>
	/// <param name="componentType">组件类型</param>
	/// <returns>所属 Actor 类型编号，未注册时返回零。</returns>
	public static ushort GetActorType(Type componentType)
	{
		sr_ComponentActorDic.TryGetValue(componentType, out var value);
		return value;
	}

	/// <summary>
	/// 根据 ActorType 类型获取对应的 CompTypes 列表
	/// </summary>
	/// <param name="actorType">ActorType 类型</param>
	/// <returns>该 Actor 注册的所有组件类型，未注册时为空。</returns>
	public static IEnumerable<Type> GetComponents(ushort actorType)
	{
		sr_actorComponentDic.TryGetValue(actorType, out var value);
		return value;
	}

	/// <summary>
	/// 初始化组件注册器
	/// </summary>
	/// <param name="assembly">包含组件的程序集，省略时扫描程序入口程序集。</param>
	/// <returns>初始化任务</returns>
	/// <exception cref="InvalidOperationException">组件没有绑定 Actor 类型时抛出。</exception>
	public static Task Init(Assembly assembly = null)
	{
		assembly ??= Assembly.GetEntryAssembly();
		assembly.CheckNotNull(nameof(assembly));
		foreach (var type in assembly.GetTypes())
		{
			if (type.IsAbstract || !type.IsSubclassOf(typeof(BaseComponent))) continue;
			if (type.GetCustomAttribute<ComponentTypeAttribute>() is not { Type: var actorType })
			{
				throw new InvalidOperationException($"[ComponentRegister] 组件 {type.FullName} 未绑定 Actor 类型");
			}

			sr_actorComponentDic.GetOrAdd(actorType).Add(type);
			sr_ComponentActorDic[type] = actorType;
			if (actorType >= GlobalConst.ActorTypeSeparator || type.GetCustomAttribute<FuncAttribute>() is not { } feature) continue;

			sr_funcComponentDic.GetOrAdd(feature.Func).Add(type);
			sr_componentFuncDic[type] = feature.Func;
		}

		LogHelper.Info("初始化组件注册完成");
		return Task.CompletedTask;
	}

	/// <summary>
	/// 激活全局组件
	/// </summary>
	/// <returns>激活任务</returns>
	public static async Task ActiveGlobalComponents()
	{
		try
		{
			foreach (var (actorType, components) in sr_actorComponentDic)
			{
				foreach (Type item in components)
				{
					if (HotfixManager.GetAgentType(item) == null)
					{
						LogHelper.Warn($"{item}未实现Agent,请检查业务代码是否正确");
					}
				}
				if (actorType > GlobalConst.ActorTypeSeparator)
				{
					LogHelper.Debug($"激活全局Actor: {actorType}");
					var actor = await ActorManager.GetOrNew(ActorIdGenerator.GetActorId(actorType));
					await actor.SendAsyncWithoutCheck(() => ActiveComponents(actor));
				}
			}
			LogHelper.Debug("激活全局组件并检测组件是否都包含Agent实现完成");
		}
		catch (Exception)
		{
			LogHelper.Error("激活全局组件并检测组件是否都包含Agent实现失败");
			throw;
		}
	}

	/// <summary>
	/// 激活角色组件
	/// </summary>
	/// <param name="componentAgent">组件代理</param>
	/// <param name="openFuncSet">开放的功能集合</param>
	/// <returns>激活任务</returns>
	public static Task ActiveRoleComponents(IComponentAgent componentAgent, HashSet<short> openFuncSet)
	{
		return ActiveComponents(componentAgent.Owner.Actor, type => !sr_componentFuncDic.TryGetValue(type, out var value) || openFuncSet.Contains(value));
	}

	/// <summary>
	/// 激活指定条件下的组件
	/// </summary>
	/// <param name="actor">需要激活组件的 Actor。</param>
	/// <param name="predict">条件判断函数</param>
	/// <returns>激活任务</returns>
	internal static async Task ActiveComponents(IActor actor, Func<Type, bool> predict = null)
	{
		IEnumerable<Type> components = GetComponents(actor.Type);
		if (components != null)
		{
			foreach (Type item in components)
			{
				if (predict == null || predict(item))
				{
					Type agentType = HotfixManager.GetAgentType(item);
					await actor.GetComponentAgent(agentType);
				}
			}
		}
		else
		{
			LogHelper.Fatal($"获取不属于此actor：{actor.Type}的组件");
		}
	}

	/// <summary>
	/// 创建组件实例
	/// </summary>
	/// <param name="actor">需要激活组件的 Actor。</param>
	/// <param name="compType">组件类型</param>
	/// <returns>创建的组件实例</returns>
	internal static BaseComponent CreateComponent(Actor actor, Type compType)
	{
		if (!sr_actorComponentDic.TryGetValue(actor.Type, out var types) || !types.Contains(compType))
		{
			throw new InvalidOperationException($"[ComponentRegister] Actor 类型 {actor.Type} 未注册组件 {compType.FullName}");
		}

		var component = (BaseComponent)Activator.CreateInstance(compType);
		component.Actor = actor;
		return component;
	}
}

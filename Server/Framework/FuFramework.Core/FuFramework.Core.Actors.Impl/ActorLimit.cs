using System.Collections.Concurrent;
using System.Collections.Generic;
using FuFramework.Core.Abstractions;
using FuFramework.Core.Utility;
using FuFramework.Foundation.Logger;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Actors.Impl;

/// <summary>
/// 判断Actor交叉死锁
/// </summary>
public static class ActorLimit
{
	/// <summary>
	/// 可以按需扩展检查规则
	/// </summary>
	public enum ERuleType
	{
		/// <summary>
		/// 不检查
		/// </summary>
		None,

		/// <summary>
		/// 禁止双向调用
		/// </summary>
		NoBidirectionCall
	}

	/// <summary>
	/// 定义跨 Actor 调用的准入检查。
	/// </summary>
	private interface IRule
	{
		/// <summary>
		/// 判断当前上下文是否可以调用目标。
		/// </summary>
		/// <param name="target">目标 Actor 编号。</param>
		/// <returns>调用符合约束时返回真。</returns>
		bool AllowCall(long target);
	}

	/// <summary>
	/// 按调用方和目标 Actor 的登记层级阻止逆向调用。
	/// </summary>
	private class ByLevelRule : IRule
	{
		/// <summary>
		/// 判断是否允许调用
		/// </summary>
		/// <param name="target">目标</param>
		/// <returns>调用方层级允许访问时返回真。</returns>
		bool IRule.AllowCall(long target)
		{
			long currentActor = RuntimeContext.CurrentActor;
			if (currentActor == 0L)
			{
				return true;
			}
			ushort actorType = ActorIdGenerator.GetActorType(currentActor);
			ushort actorType2 = ActorIdGenerator.GetActorType(target);
			if (sr_levelDic.TryGetValue(actorType2, out var value) && sr_levelDic.TryGetValue(actorType, out var value2) && value2 > value)
			{
				LogHelper.Error($"不合法的调用路径:{actorType}==>{actorType2}");
				return false;
			}
			return true;
		}
	}

	/// <summary>
	/// 记录调用方向，检测两个 Actor 互相等待的风险。
	/// </summary>
	private class NoBidirectionCallRule : IRule
	{
		/// <summary>
		/// 按调用方保存已访问的目标编号。
		/// </summary>
		private readonly ConcurrentDictionary<long, ConcurrentDictionary<long, bool>> m_crossDic = new ConcurrentDictionary<long, ConcurrentDictionary<long, bool>>();

		/// <summary>
		/// 是否允许调用
		/// </summary>
		/// <param name="target">目标</param>
		/// <returns>返回是否调用</returns>
		public bool AllowCall(long target)
		{
			long currentActor = RuntimeContext.CurrentActor;
			if (currentActor == 0L)
			{
				return true;
			}
			return AllowCall(currentActor, target);
		}

		/// <summary>
		/// 判断两端之间是否已经出现反向调用。
		/// </summary>
		/// <param name="self">当前 Actor 编号。</param>
		/// <param name="target">调用目标的编号。</param>
		/// <returns>允许发送时返回真。</returns>
		private bool AllowCall(long self, long target)
		{
			if (self == target)
			{
				return true;
			}
			if (m_crossDic.TryGetValue(target, out var value) && value.ContainsKey(self))
			{
				LogHelper.Error($"发生交叉死锁，ActorId1:{self} ActorType1:{ActorIdGenerator.GetActorType(self)} ActorId2:{target} ActorType2:{ActorIdGenerator.GetActorType(target)}");
				return false;
			}
			m_crossDic.GetOrAdd(self, (long k) => new ConcurrentDictionary<long, bool>()).TryAdd(target, value: false);
			return true;
		}
	}

	/// <summary>
	/// 调试环境当前启用的调用检查规则。
	/// </summary>
	private static IRule s_rule;

	/// <summary>
	/// 供层级检查使用的 Actor 类型与等级。
	/// </summary>
	private static readonly Dictionary<ushort, int> sr_levelDic = new Dictionary<ushort, int>(128);

	/// <summary>
	/// 初始化
	/// </summary>
	/// <param name="type"> 检查规则 </param>
	public static void Init(ERuleType type)
	{
		switch (type)
		{
		case ERuleType.NoBidirectionCall:
			s_rule = new NoBidirectionCallRule();
			return;
		case ERuleType.None:
			s_rule = null;
			return;
		}
		LogHelper.Error($"不支持的rule类型:{type}");
	}

	/// <summary>
	/// 是否允许调用
	/// </summary>
	/// <param name="target">目标</param>
	/// <returns>返回是否调用</returns>
	public static bool AllowCall(long target)
	{
		if (s_rule != null)
		{
			return s_rule.AllowCall(target);
		}
		return true;
	}
}

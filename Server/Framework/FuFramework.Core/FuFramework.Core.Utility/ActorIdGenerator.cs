using System;
using FuFramework.Utility;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Utility;

/// <summary>
/// 多实例 Actor 的编号按服号、类型、逻辑秒和序号分段。全局 Actor 使用服号和三位类型码。
/// </summary>
public static class ActorIdGenerator
{
	/// <summary>
	/// 全局编号末尾为三位类型码，包含保留值所占的位置。
	/// </summary>
	private const int GLOBAL_ACTOR_RADIX = GlobalConst.ActorTypeMax + 1;

	/// <summary>
	/// 超过最大服号可表示范围的第一个编号，从此处开始按多实例格式解码。
	/// </summary>
	private const long GLOBAL_ACTOR_LIMIT = (GlobalConst.MaxServerId + 1L) * GLOBAL_ACTOR_RADIX;

	/// <summary>
	/// 最近一次分配编号使用的逻辑秒。
	/// </summary>
	private static long s_genSecond;

	/// <summary>
	/// 当前逻辑秒内已使用的最后一个序号。
	/// </summary>
	private static long s_incrNum;

	/// <summary>
	/// 保护时间与序号在同一个临界区内更新。
	/// </summary>
	private static readonly object sr_lockObj = new();

	/// <summary>
	/// 从全局编号的十进制前缀或多实例编号的高位提取服号。
	/// </summary>
	/// <param name="actorId">要解码的 Actor 编号。</param>
	/// <returns>编号中的服务器标识。</returns>
	/// <exception cref="ArgumentOutOfRangeException">编号低于允许的最小服号。</exception>
	public static int GetServerId(long actorId)
	{
		return IsGlobalActorId(actorId)
			? (int)(actorId / GLOBAL_ACTOR_RADIX)
			: (int)(actorId >> GlobalConst.ServerIdOrModuleIdMask);
	}

	/// <summary>
	/// 按编号格式解出全局或多实例 Actor 的类型码。
	/// </summary>
	/// <param name="actorId">要解码的 Actor 编号。</param>
	/// <returns>全局编号的后三位数字或多实例编号中的七位类型码。</returns>
	/// <exception cref="ArgumentOutOfRangeException">编号低于允许的最小服号。</exception>
	public static ushort GetActorType(long actorId)
	{
		return IsGlobalActorId(actorId)
			? (ushort)(actorId % GLOBAL_ACTOR_RADIX)
			: (ushort)((actorId >> GlobalConst.ActorTypeMask) & (GlobalConst.ActorTypeSeparator - 1));
	}

	/// <summary>
	/// 先拒绝低于解码下限的编号，再按全局编号范围选择解码方式。
	/// </summary>
	/// <param name="actorId">待判别格式的 Actor 编号。</param>
	/// <returns>使用服号和三位类型码拼接时为真。</returns>
	private static bool IsGlobalActorId(long actorId)
	{
		if (actorId < GlobalConst.MinServerId)
		{
			throw new ArgumentOutOfRangeException(nameof(actorId), actorId, $"[ActorIdGenerator] 编号不能小于最小服号 {GlobalConst.MinServerId}。");
		}

		return actorId < GLOBAL_ACTOR_LIMIT;
	}

	/// <summary>
	/// 多实例类型每次分配新编号，全局类型在同一服务器使用固定编号。
	/// </summary>
	/// <param name="type">多实例或全局 Actor 类型。</param>
	/// <param name="serverId">服号，零表示使用当前服务配置。</param>
	/// <returns>包含服号和类型的唯一编号。</returns>
	/// <exception cref="ArgumentOutOfRangeException">类型为保留值、类型过大或服号越界。</exception>
	public static long GetActorId(ushort type, int serverId = 0)
	{
		if (type is GlobalConst.ActorTypeNone or GlobalConst.ActorTypeSeparator or >= GlobalConst.ActorTypeMax)
		{
			throw new ArgumentOutOfRangeException(nameof(type), type, "[ActorIdGenerator] 类型为保留值或超出编号范围。");
		}

		if (serverId == 0) serverId = GlobalSettings.CurrentSetting.ServerId;
		if (serverId is < GlobalConst.MinServerId or > GlobalConst.MaxServerId)
		{
			throw new ArgumentOutOfRangeException(nameof(serverId), serverId, "[ActorIdGenerator] 服号超出编号范围。");
		}

		if (type > GlobalConst.ActorTypeSeparator) return (long)serverId * GLOBAL_ACTOR_RADIX + type;

		return ((long)serverId << GlobalConst.ServerIdOrModuleIdMask)
		     | ((long)type << GlobalConst.ActorTypeMask)
		     | NextSequence(GlobalConst.TimestampMask);
	}

	/// <summary>
	/// 在锁内完成秒值与序号的组合，时钟回拨时继续沿用逻辑秒。
	/// </summary>
	/// <param name="bits">序号位数。</param>
	/// <returns>编码后的时间与序号。</returns>
	private static long NextSequence(int bits)
	{
		lock (sr_lockObj)
		{
			var now = (long)(DateTime.UtcNow - IdGenerator.UtcTimeStart).TotalSeconds;
			if (now > s_genSecond)
			{
				s_genSecond = now;
				s_incrNum = 0;
			}
			else if (++s_incrNum >= 1L << bits)
			{
				s_genSecond++;
				s_incrNum = 0;
			}

			if (s_genSecond > GlobalConst.SecondMask)
			{
				throw new OverflowException("[ActorIdGenerator] 逻辑秒已超出编号中的 30 位时间范围。");
			}

			return (s_genSecond << bits) | s_incrNum;
		}
	}

	/// <summary>
	/// 分配指定模块的唯一编号。
	/// </summary>
	/// <param name="module">模块类型。</param>
	/// <returns>模块编号、时间和序号组成的唯一值。</returns>
	public static long GetUniqueId(EIdModule module = EIdModule.Max) => GetUniqueIdByModule(checked((ushort)module));

	/// <summary>
	/// 分配指定模块的唯一编号。
	/// </summary>
	/// <param name="module">模块编号。</param>
	/// <returns>模块编号、时间和序号组成的唯一值。</returns>
	public static long GetUniqueIdByModule(ushort module = (ushort)EIdModule.Max)
	{
		if (module > (ushort)EIdModule.Max)
		{
			throw new ArgumentOutOfRangeException(nameof(module), module, "[ActorIdGenerator] 模块编号不能占用服务器编号范围。");
		}

		return ((long)module << GlobalConst.ServerIdOrModuleIdMask) | NextSequence(GlobalConst.ModuleIdTimestampMask);
	}
}

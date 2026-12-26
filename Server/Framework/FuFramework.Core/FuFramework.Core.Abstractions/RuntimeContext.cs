using System.Runtime.CompilerServices;
using System.Threading;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Abstractions;

/// <summary>
/// 运行时上下文
/// </summary>
public static class RuntimeContext
{
	/// <summary>
	/// 当前链上下文
	/// </summary>
	private static readonly AsyncLocal<long> sr_chainContext = new();

	/// <summary>
	/// 当前Actor上下文
	/// </summary>
	private static readonly AsyncLocal<long> sr_actorContext = new();

	/// <summary>
	/// 当前链ID
	/// </summary>
	public static long CurrentChainId => sr_chainContext.Value;

	/// <summary>
	/// 当前ActorID
	/// </summary>
	public static long CurrentActor => sr_actorContext.Value;

	/// <summary>
	/// 设置上下文
	/// </summary>
	/// <param name="callChainId">用于识别同一调用链的编号。</param>
	/// <param name="actorId">当前执行工作的 Actor 编号。</param>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void SetContext(long callChainId, long actorId)
	{
		sr_chainContext.Value = callChainId;
		sr_actorContext.Value = actorId;
	}

	/// <summary>
	/// 重置上下文
	/// </summary>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void ResetContext()
	{
		sr_chainContext.Value = 0L;
		sr_actorContext.Value = 0L;
	}
}

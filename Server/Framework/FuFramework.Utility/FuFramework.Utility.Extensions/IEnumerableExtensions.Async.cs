using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 按并发上限遍历集合，等待已经启动的操作退出后再返回。
/// </summary>
public static partial class IEnumerableExtensions
{
	/// <summary>
	/// 异步遍历IEnumerable集合，并对每个元素执行异步操作
	/// </summary>
	/// <typeparam name="T">集合中的元素类型</typeparam>
	/// <param name="source">当前集合</param>
	/// <param name="maxParallelCount">最大并行数</param>
	/// <param name="action">要执行的异步操作</param>
	/// <param name="cancellationToken">停止派发后续操作的信号。</param>
	/// <returns>本轮已启动的操作全部退出时完成，异常或取消会传给调用方。</returns>
	public static async Task ForeachAsync<T>(this IEnumerable<T> source, Func<T, Task> action, int maxParallelCount, CancellationToken cancellationToken = default)
	{
		await source.ForAsync((item, _) => action(item), maxParallelCount, cancellationToken);
	}

	/// <summary>
	/// 异步遍历IEnumerable集合，并对每个元素执行异步操作
	/// </summary>
	/// <typeparam name="T">集合中的元素类型</typeparam>
	/// <param name="source">当前集合</param>
	/// <param name="action">要执行的异步操作</param>
	/// <param name="cancellationToken">停止派发后续操作的信号。</param>
	/// <returns>本轮已启动的操作全部退出时完成，异常或取消会传给调用方。</returns>
	public static Task ForeachAsync<T>(this IEnumerable<T> source, Func<T, Task> action, CancellationToken cancellationToken = default)
	{
		return source.ForeachAsync(action, int.MaxValue, cancellationToken);
	}

	/// <summary>
	/// 异步选择集合中的每个元素，并返回结果数组
	/// </summary>
	/// <typeparam name="T">源集合中的元素类型</typeparam>
	/// <typeparam name="TResult">结果数组中的元素类型</typeparam>
	/// <param name="source">源集合</param>
	/// <param name="selector">根据输入元素计算结果的异步函数。</param>
	/// <returns>按原输入顺序排列的结果数组。</returns>
	public static Task<TResult[]> SelectAsync<T, TResult>(this IEnumerable<T> source, Func<T, Task<TResult>> selector)
	{
		return source.SelectAsync((item, _) => selector(item));
	}

	/// <summary>
	/// 异步选择集合中的每个元素，并返回结果数组
	/// </summary>
	/// <typeparam name="T">源集合中的元素类型</typeparam>
	/// <typeparam name="TResult">结果数组中的元素类型</typeparam>
	/// <param name="source">源集合</param>
	/// <param name="selector">根据输入元素计算结果的异步函数。</param>
	/// <returns>按原输入顺序排列的结果数组。</returns>
	public static async Task<TResult[]> SelectAsync<T, TResult>(this IEnumerable<T> source, Func<T, int, Task<TResult>> selector)
	{
		var items = new List<T>(source);
		var results = new TResult[items.Count];
		await items.ForAsync(async (item, index) => results[index] = await selector(item, index), int.MaxValue);
		return results;
	}

	/// <summary>
	/// 异步选择集合中的每个元素，并返回结果列表
	/// </summary>
	/// <typeparam name="T">源集合中的元素类型</typeparam>
	/// <typeparam name="TResult">结果列表中的元素类型</typeparam>
	/// <param name="source">源集合</param>
	/// <param name="selector">根据输入元素计算结果的异步函数。</param>
	/// <param name="maxParallelCount">最大并行数</param>
	/// <returns>按原输入顺序排列的结果列表。</returns>
	public static async Task<List<TResult>> SelectAsync<T, TResult>(this IEnumerable<T> source, Func<T, Task<TResult>> selector, int maxParallelCount)
	{
		return await source.SelectAsync((item, _) => selector(item), maxParallelCount);
	}

	/// <summary>
	/// 异步选择集合中的每个元素，并返回结果列表
	/// </summary>
	/// <typeparam name="T">源集合中的元素类型</typeparam>
	/// <typeparam name="TResult">结果列表中的元素类型</typeparam>
	/// <param name="source">源集合</param>
	/// <param name="selector">根据输入元素计算结果的异步函数。</param>
	/// <param name="maxParallelCount">最大并行数</param>
	/// <returns>按原输入顺序排列的结果列表。</returns>
	public static async Task<List<TResult>> SelectAsync<T, TResult>(this IEnumerable<T> source, Func<T, int, Task<TResult>> selector, int maxParallelCount)
	{
		var items = new List<T>(source);
		var results = new TResult[items.Count];
		await items.ForAsync(async (item, index) => results[index] = await selector(item, index), maxParallelCount);
		return new List<TResult>(results);
	}

	/// <summary>
	/// 异步遍历集合中的每个元素，并执行指定的操作。
	/// </summary>
	/// <typeparam name="T">集合中元素的类型。</typeparam>
	/// <param name="source">要遍历的集合。</param>
	/// <param name="selector">要对每个元素执行的操作，返回一个任务。</param>
	/// <param name="maxParallelCount">最大并行数。</param>
	/// <param name="cancellationToken">停止派发后续操作的信号。</param>
	/// <returns>本轮已启动的操作全部退出时完成，异常或取消会传给调用方。</returns>
	public static async Task ForAsync<T>(this IEnumerable<T> source, Func<T, int, Task> selector, int maxParallelCount, CancellationToken cancellationToken = default)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxParallelCount);
		cancellationToken.ThrowIfCancellationRequested();
		var items = new List<T>(source);
		var pending = new List<Task>();
		try
		{
			for (var i = 0; i < items.Count; i++)
			{
				cancellationToken.ThrowIfCancellationRequested();
				pending.Add(selector(items[i], i));
				if (pending.Count < maxParallelCount) continue;

				// 只移除本次真正等待的操作，同时结束的其他项仍由外层观察。
				var completed = await Task.WhenAny(pending);
				pending.Remove(completed);
				await completed;
			}
		}
		finally
		{
			await Task.WhenAll(pending);
		}

		cancellationToken.ThrowIfCancellationRequested();
	}

	/// <summary>
	/// 异步遍历集合中的每个元素，并执行指定的操作。
	/// </summary>
	/// <typeparam name="T">集合中元素的类型。</typeparam>
	/// <param name="source">要遍历的集合。</param>
	/// <param name="selector">要对每个元素执行的操作，返回一个任务。</param>
	/// <param name="cancellationToken">停止派发后续操作的信号。</param>
	/// <returns>本轮已启动的操作全部退出时完成，异常或取消会传给调用方。</returns>
	public static Task ForAsync<T>(this IEnumerable<T> source, Func<T, int, Task> selector, CancellationToken cancellationToken = default)
	{
		return source.ForAsync(selector, int.MaxValue, cancellationToken);
	}
}

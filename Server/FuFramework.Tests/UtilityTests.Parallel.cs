using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Utility;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 用受控的完成顺序复验异步操作、嵌套表达式和词表的读写。
/// </summary>
public static partial class UtilityTests
{
	/// <summary>
	/// 防止回归后选择器一直等待。
	/// </summary>
	private static readonly TimeSpan sr_timeout = TimeSpan.FromSeconds(5);

	/// <summary>
	/// 首项失败必须传给调用方，取消时所有已启动的操作都必须退出。
	/// </summary>
	/// <returns>两种遍历入口验证完成。</returns>
	private static async ValueTask CheckParallelAsync()
	{
		var source = new[] { 1, 2, 3 };
		foreach (var indexed in new[] { false, true })
		{
			using var gate = new SemaphoreSlim(0);
			var failure = new InvalidOperationException("[UtilityTests] 首项失败");
			var pending = indexed
				? source.ForAsync((_, _) => FailAfterReleaseAsync(gate, failure).AsTask(), 1)
				: source.ForeachAsync(_ => FailAfterReleaseAsync(gate, failure).AsTask(), 1);
			gate.Release(source.Length);
			try
			{
				await pending.WaitAsync(sr_timeout);
				Check(false, "U07 首项异常被吞掉");
			}
			catch (InvalidOperationException error) when (ReferenceEquals(error, failure)) { }
		}

		using var owner = new CancellationTokenSource();
		using var held = new SemaphoreSlim(0);
		var count = 0;
		var work = source.ForAsync((_, _) =>
		{
			count++;
			if (count == 2) owner.Cancel();
			return held.WaitAsync(sr_timeout);
		}, 3, owner.Token);
		var finishedEarly = work.IsCompleted;
		held.Release(source.Length);
		try
		{
			await work.WaitAsync(sr_timeout);
			Check(false, "U07 取消被当作成功");
		}
		catch (OperationCanceledException)
		{
			Check(!finishedEarly && count == 2 && held.CurrentCount == 1, "U07 取消后仍派发或提前返回");
		}
	}

	/// <summary>
	/// 只在调用方完成调度后触发失败。
	/// </summary>
	/// <param name="gate">允许操作退出的信号。</param>
	/// <param name="failure">外层应收到的原始异常。</param>
	/// <returns>带有指定异常的操作。</returns>
	private static async ValueTask FailAfterReleaseAsync(SemaphoreSlim gate, Exception failure)
	{
		if (!await gate.WaitAsync(sr_timeout)) throw new TimeoutException();
		throw failure;
	}

	/// <summary>
	/// 两个同键元素先都挂起，再放行第二个，分组结果仍须保持输入顺序。
	/// </summary>
	/// <returns>同键分组和字典覆盖检查完成。</returns>
	private static async ValueTask CheckLookupAsync()
	{
		using var first  = new SemaphoreSlim(0);
		using var second = new SemaphoreSlim(0);
		var source = new[] { 1, 2 };
		var lookup = source.ToLookupAsync(_ => 7, n => ProjectAsync(n, first, second).AsTask());
		second.Release();
		first.Release();
		var result = await lookup.WaitAsync(sr_timeout);
		Check(result.Count == 1 && result[7].Count == 2 && result[7][0] == 10 && result[7][1] == 20, "U08 同键元素丢失或乱序");

		var dictionary = source.ToDictionarySafetyAsync(_ => 7, n => ProjectAsync(n, first, second).AsTask(), -1);
		second.Release();
		first.Release();
		var values = await dictionary.WaitAsync(sr_timeout);
		Check(values.Count == 1 && values[7] == 20 && values[8] == -1, "U08 重复键覆盖顺序或默认值错误");
	}

	/// <summary>
	/// 将输入放大十倍，等待每个输入自己的信号。
	/// </summary>
	/// <param name="value">输入编号。</param>
	/// <param name="first">首项信号。</param>
	/// <param name="second">次项信号。</param>
	/// <returns>对应编号的十倍。</returns>
	private static async ValueTask<int> ProjectAsync(int value, SemaphoreSlim first, SemaphoreSlim second)
	{
		if (!await (value == 1 ? first : second).WaitAsync(sr_timeout)) throw new TimeoutException();
		return value * 10;
	}

	/// <summary>
	/// 嵌套谓词的元素参数不能被替换成外层列表参数。
	/// </summary>
	private static void CheckExpression()
	{
		Expression<Func<List<int>, bool>> left = items => items.Count == 2;
		Expression<Func<List<int>, bool>> right = list => list.Exists(n => n > list.Count);
		var and = left.AndIf(() => true, right).Compile();
		var or = left.OrIf(() => true, right).Compile();
		Check(and(new List<int> { 1, 3 }) && !and(new List<int> { 1, 2 }), "U09 嵌套与条件");
		Check(or(new List<int> { 3 }) && !or(new List<int>()), "U09 嵌套或条件");
		Check(left.And(items => items[0] == 1).Compile()(new List<int> { 1, 2 }), "U09 简单过滤");
	}

	/// <summary>
	/// 空词表、大小写、跳过符号、多处匹配以及重新初始化。
	/// </summary>
	private static void CheckWords()
	{
		Check(!IllegalWordDetection.HasBlockWords("普通文本"), "U10 未初始化检测");
		IllegalWordDetection.Init(Array.Empty<string>(), false);
		Check(!IllegalWordDetection.HasBlockWords("普通文本"), "U10 空表");
		IllegalWordDetection.Init(new[] { "AB", "词语", "词" }, false);
		Check(IllegalWordDetection.DetectIllegalWords("A-b和词语", false, out var hits), "U10 有命中却返回失败");
		Check(hits.Count == 2 && hits[0] == 3 && hits[4] == 2, "U10 命中位置或长度错误");
		Check(IllegalWordDetection.Filter("A-b和词语") == "***和**", "U10 过滤结果");
		IllegalWordDetection.Init(Array.Empty<string>(), false);
		Check(!IllegalWordDetection.HasBlockWords("AB"), "U10 旧词表残留");
	}
}

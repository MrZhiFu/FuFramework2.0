using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Core.Actors.Impl;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Utility;

/// <summary>
/// 统计工具
/// </summary>
public sealed class StatisticsTool
{
	/// <summary>
	/// 按本地时间将同一分钟的请求合并。
	/// </summary>
	private const string MINUTE_FORMAT = "yyyy-MM-dd HH:mm";

	/// <summary>
	/// 按分钟保存每个统计项的累计次数。
	/// </summary>
	private readonly Dictionary<string, Dictionary<string, int>> m_countDic = new();

	/// <summary>
	/// 让统计、查询和清理按投递顺序执行。
	/// </summary>
	private readonly WorkerActor m_workerActor = new(0L);

	/// <summary>
	/// 统计
	/// </summary>
	/// <param name="limit">只列出单分钟累计次数不小于此值的统计项。</param>
	/// <returns>每行依次列出分钟、累计次数和统计项名称。</returns>
	public async Task<string> CountRecord(int limit = 10)
	{
		return await m_workerActor.SendAsync(() =>
		{
			var result = new StringBuilder();
			foreach (var (minute, counters) in m_countDic)
			{
				foreach (var (key, count) in counters)
				{
					if (count < limit) continue;
					result.Append('\t').Append(minute).Append('\t').Append(count).Append('\t').Append(key).Append('\n');
				}
			}

			return result.ToString();
		});
	}

	/// <summary>
	/// 清理统计
	/// </summary>
	public void ClearCount()
	{
		m_workerActor.Tell((Action)m_countDic.Clear, int.MaxValue, default(CancellationToken));
	}

	/// <summary>
	/// 清理统计
	/// </summary>
	/// <param name="time">保留此分钟及以后的统计。</param>
	public void ClearCount(DateTime time)
	{
		m_workerActor.Tell(delegate
		{
			string timeStr = time.ToString(MINUTE_FORMAT);
			m_countDic.RemoveIf((string k, Dictionary<string, int> v) => k.CompareTo(timeStr) < 0);
		});
	}

	/// <summary>
	/// 记录统计
	/// </summary>
	/// <param name="key">要累计的统计项名称。</param>
	/// <param name="num">本次新增次数，非正数不计入。</param>
	public void Count(string key, int num = 1)
	{
		if (num <= 0)
		{
			return;
		}
		m_workerActor.Tell(delegate
		{
			var minute = DateTime.Now.ToString(MINUTE_FORMAT);
			if (!m_countDic.TryGetValue(minute, out var counters))
			{
				counters = new();
				m_countDic[minute] = counters;
			}
			counters[key] = counters.GetValueOrDefault(key) + num;
		});
	}
}

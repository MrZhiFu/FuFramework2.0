using System;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 引导进度存档接口（框架定义，Game 层实现并在 HotfixLauncher 注入）。
	/// </summary>
	public interface IGuidePersistence : IDisposable
	{
		/// <summary>
		/// 读取引导进度（已完成的引导组 Id 与步骤 Id）。返回 false 表示无有效存档。
		/// </summary>
		/// <param name="completedGuideIds">已完成的引导组 Id 列表。</param>
		/// <param name="finishedSteps">已完成的步骤 Id 列表。</param>
		/// <returns>存在有效存档且至少有一条进度时返回 true。</returns>
		bool Load(out List<int> completedGuideIds, out List<int> finishedSteps);

		/// <summary>
		/// 通知进度已变更并标记为等待写入本地存档。
		/// </summary>
		/// <param name="completedGuideIds">已完成的引导组 Id 列表。</param>
		/// <param name="finishedSteps">已完成的步骤 Id 列表。</param>
		void MarkDirty(IReadOnlyCollection<int> completedGuideIds, IReadOnlyCollection<int> finishedSteps);
	}
}

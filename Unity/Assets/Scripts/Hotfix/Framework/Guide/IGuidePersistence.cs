using System;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 引导进度持久化接口（框架定义，Game 层实现并在 HotfixLauncher 注入）。
	/// </summary>
	public interface IGuidePersistence : IDisposable
	{
		/// <summary>
		/// 读取引导进度位集。返回 false 表示无有效存档。
		/// </summary>
		/// <param name="completedGuideIds">已完成的引导组 Id 列表。</param>
		/// <param name="finishedSteps">已完成的步骤 Id 列表。</param>
		bool Load(out List<int> completedGuideIds, out List<int> finishedSteps);

		/// <summary>
		/// 通知进度已变更并标记待落盘。
		/// </summary>
		void MarkDirty(IReadOnlyCollection<int> completedGuideIds, IReadOnlyCollection<int> finishedSteps);
	}
}

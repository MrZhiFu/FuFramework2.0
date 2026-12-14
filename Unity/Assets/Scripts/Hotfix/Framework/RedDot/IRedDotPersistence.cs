using System;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.RedDot
{
	/// <summary>
	/// 红点已读持久化抽象。
	/// </summary>
	public interface IRedDotPersistence : IDisposable
	{
		/// <summary>
		/// 加载已读枚举值列表。
		/// </summary>
		/// <returns>已读红点键列表。</returns>
		IReadOnlyList<int> Load();

		/// <summary>
		/// 标记已读键变更，等待落盘。
		/// </summary>
		/// <param name="readKeys">最新已读红点键集合。</param>
		void MarkDirty(IReadOnlyCollection<int> readKeys);
	}
}

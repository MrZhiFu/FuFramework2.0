using System;
using System.Threading;
using Cysharp.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Localization
{
	/// <summary>
	/// 语言存档持久化抽象。
	/// </summary>
	public interface ILocalizationPersistence : IDisposable
	{
		/// <summary>
		/// 加载已保存的语言标识；空串表示无存档。
		/// </summary>
		/// <returns>语言标识。</returns>
		string Load();

		/// <summary>
		/// 标记语言已变更，等待落盘。
		/// </summary>
		/// <param name="language">新的语言标识。</param>
		void MarkDirty(string language);

		/// <summary>
		/// 立即异步落盘。
		/// </summary>
		/// <param name="token">取消令牌。</param>
		/// <returns>落盘任务。</returns>
		UniTask FlushAsync(CancellationToken token);
	}
}

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Localization;
using Hotfix.Framework.Save;
using Hotfix.Game.LocalData;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Save
{
	/// <summary>
	/// 语言保存实现：把上次选中的语言写进本地存档，下次启动时读回。
	/// </summary>
	public sealed class LanguagePersistence : ILocalizationPersistence
	{
		/// <summary>
		/// 存档服务。
		/// </summary>
		private readonly SaveService m_service;

		/// <summary>
		/// 当前语言标识缓存；空串表示还没保存过语言。
		/// </summary>
		private string m_language = string.Empty;

		/// <summary>
		/// 是否有尚未确认落盘的变更（释放时据此同步落盘）。
		/// </summary>
		private bool m_dirty;

		/// <summary>
		/// 构造语言保存实现：读取已有存档并注册数据提供者。
		/// </summary>
		/// <param name="saveService">存档服务。</param>
		public LanguagePersistence(SaveService saveService)
		{
			if (saveService == null)
				throw new ArgumentNullException(nameof(saveService), "[LanguagePersistence] 存档服务不能为空");

			m_service = saveService;

			var dto = m_service.Load<LanguageSave>(SaveKeys.Language, out _);
			m_language = dto?.Language ?? string.Empty;

			m_service.Register(SaveKeys.Language, BuildDto);
		}

		/// <summary>
		/// 返回上次保存的语言标识；空串表示无存档。
		/// </summary>
		/// <returns>语言标识。</returns>
		public string Load() => m_language;

		/// <summary>
		/// 记录新的语言标识并标记待写盘。
		/// </summary>
		/// <param name="language">语言标识。</param>
		public void MarkDirty(string language)
		{
			m_language = language ?? string.Empty;
			m_dirty    = true;
			m_service.MarkDirty(SaveKeys.Language);
		}

		/// <summary>
		/// 立即异步写盘当前语言。
		/// </summary>
		/// <param name="token">取消令牌。</param>
		/// <returns>写盘任务。</returns>
		public UniTask FlushAsync(CancellationToken token)
			=> m_service.SaveAsync(SaveKeys.Language, BuildDto(), token);

		/// <summary>
		/// 释放时若有未确认落盘的变更则同步写盘，再注销数据提供者。
		/// </summary>
		public void Dispose()
		{
			if (m_dirty)
			{
				m_service.SaveSync(SaveKeys.Language, BuildDto());
				m_dirty = false;
			}

			m_service.Unregister(SaveKeys.Language);
		}

		/// <summary>
		/// 构建可供写盘的当前语言数据。
		/// </summary>
		/// <returns>当前语言数据。</returns>
		private object BuildDto() => new LanguageSave { Language = m_language };
	}
}

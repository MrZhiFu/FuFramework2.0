using System;
using System.Threading;
using AOT.Framework.Core.Log;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.Localization;
using Hotfix.Framework.Save;
using Hotfix.Framework.Config;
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

			m_service.Register(SaveKeys.Language, BuildDto, ApplyDto);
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
		/// 写回回调：把编辑后的语言交给本地化模块异步切换（走模块唯一的正确切换入口）。
		/// </summary>
		/// <param name="dto">编辑后的语言数据（LanguageSave）。</param>
		/// <returns>语种合法且切换已发起返回 true；非法语种返回 false（拒绝写回）。</returns>
		private bool ApplyDto(object dto)
		{
			if (dto is not LanguageSave save) return false;

			if (string.IsNullOrEmpty(save.Language)
				|| !Enum.TryParse<ELanguage>(save.Language, true, out var language)
				|| language == ELanguage.Unspecified
				|| !Enum.IsDefined(typeof(ELanguage), language))
			{
				FuLogger.LogWarning($"存档语言值 '{save.Language}' 无法解析为有效语种，已拒绝写回");
				return false;
			}

			var localizationModule = ModuleManager.GetModule<LocalizationModule>();
			if (localizationModule == null) return false;

			// SetLanguageAsync 必须传令牌（无默认值）；用模块自身令牌作为生命周期所有者
			localizationModule.SetLanguageAsync(language, localizationModule.Token).Forget();
			return true;
		}

		/// <summary>
		/// 构建可供写盘的当前语言数据。
		/// </summary>
		/// <returns>当前语言数据。</returns>
		private object BuildDto() => new LanguageSave { Language = m_language };
	}
}

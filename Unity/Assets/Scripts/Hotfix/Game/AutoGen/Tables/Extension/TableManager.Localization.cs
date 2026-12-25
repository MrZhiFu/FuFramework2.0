using System;
using System.Threading;
using Luban;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;
using Hotfix.Framework.Localization;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Config
{
	/// <summary>
	/// TableManager 本地化分部：为配置表接入本地化模块的翻译适配，并支持订阅语言切换事件自动刷新表内文本。
	/// 订阅/退订由实例持有者（HotfixLauncher）在表加载完成后/热重启重载前驱动调用。
	/// </summary>
	public partial class TableManager
	{
		/// <summary>
		/// 事件管理模块
		/// </summary>
		private EventModule m_eventModule;

		/// <summary>
		/// 订阅语言切换事件（表加载完成后由持有者调用）
		/// </summary>
		public void SubscribeLanguageChange()
		{
			m_eventModule = ModuleManager.GetModule<EventModule>();
			m_eventModule.Subscribe<LanguageChangeEventArgs>(OnLanguageChanged);
		}

		/// <summary>
		/// 退订语言切换事件（热重启重载前由持有者对旧实例调用，否则旧实例被事件委托引用无法回收）
		/// </summary>
		public void UnsubscribeLanguageChange()
		{
			m_eventModule?.Unsubscribe<LanguageChangeEventArgs>(OnLanguageChanged);
		}

		/// <summary>
		/// 语言切换事件处理：重新翻译全部配置表
		/// </summary>
		/// <param name="e">事件参数</param>
		private void OnLanguageChanged(GameEventArgs e)
		{
			if (IsLoaded)
				RefreshTranslateText();
		}

		/// <summary>
		/// 刷新全部配置表的本地化文本（首次翻译与语言切换刷新共用入口）。
		/// 生成层已剔除无 text 字段的表的调用（Luban 条件生成），此处只遍历含多语言字段（如 Achievement/Item）的表。
		/// 全量同步重译语义保留；text 字段规模上量到万行级（约 2ms/次）再评估分表分帧，十万行级（约 20ms）才有掉帧风险。
		/// </summary>
		public void RefreshTranslateText() => SetTranslateText(Translate);

		/// <summary>
		/// 翻译委托：按多语言 key 从本地化模块取译文。
		/// </summary>
		/// <param name="key">多语言 key</param>
		/// <param name="original">原始文本（取不到译文时的保底）</param>
		/// <returns>译文；key 为空或查不到时返回原始文本</returns>
		private string Translate(string key, string original)
		{
			if (string.IsNullOrEmpty(key)) return original;

			var text = ModuleManager.GetModule<LocalizationModule>()?.GetL10nText(key);
			return string.IsNullOrEmpty(text) || text == $"[{key}]" ? original : text;
		}

		/// <summary>
		/// 在独立表中解析译文，避免加载失败或请求过期时清空正在使用的译文。
		/// </summary>
		/// <param name="buffer">目标语言的表数据</param>
		/// <param name="token">切换请求的取消令牌</param>
		/// <returns>请求仍有效时执行的同步提交操作，数据为空时返回 null</returns>
		internal async UniTask<Action> PrepareLocalizationAsync(ByteBuf buffer, CancellationToken token)
		{
			token.ThrowIfCancellationRequested();
			if (buffer == null) return null;

			var target    = TbLocalization;
			var candidate = new TbLocalization(() => UniTask.FromResult(buffer));
			await candidate.LoadAsync();

			token.ThrowIfCancellationRequested();
			if (candidate.Count <= 0) return null;

			return () => target.CommitFrom(candidate);
		}
	}

	/// <summary>
	/// 本地化表的切换扩展
	/// </summary>
	public partial class TbLocalization
	{
		/// <summary>
		/// 保留配置注册表与本地化适配器持有的表引用，同步更新行和索引。
		/// </summary>
		/// <param name="candidate">已解析并校验的候选表</param>
		internal void CommitFrom(TbLocalization candidate)
		{
			DataList.Clear();
			DataList.AddRange(candidate.DataList);

			LongKeyDataDict.Clear();
			foreach (var pair in candidate.LongKeyDataDict)
			{
				LongKeyDataDict.Add(pair.Key, pair.Value);
			}

			StrKeyDataDict.Clear();
			foreach (var pair in candidate.StrKeyDataDict)
			{
				StrKeyDataDict.Add(pair.Key, pair.Value);
			}
		}
	}
}

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.Asset;
using Hotfix.Framework.Config;
using AOT.Framework.Core.Log;

namespace Hotfix.Framework.Localization
{
	/// <summary>
	/// 本地化管理模块公共 API：单例/取消令牌、当前语言读写、多语言取词、异步切换语言。
	/// </summary>
	public sealed partial class LocalizationModule : ModuleBase, ICancelAsync
	{
		/// <summary>
		/// 取消令牌：模块销毁（OnDispose）后触发，语言切换等在途异步操作观察它并中止。
		/// </summary>
		public CancellationToken Token => m_barrier.Token;

		/// <summary>
		/// 触发取消并等待在途操作完成清理后才返回。
		/// 由 ModuleManager.CancelAllAsync（热重启链）经 ICancelAsync 排水调用。
		/// </summary>
		public UniTask CancelAsync() => m_barrier.CancelAsync();

		/// <summary>
		/// 获取当前使用的语言。切换语言一律走 <see cref="SetLanguageAsync"/>（需确保目标语种资源就绪并重填表）。
		/// </summary>
		public ELanguage Language => m_language;

		/// <summary>
		/// 获取当前语言下的多语言文本（查询型消费门面）。
		/// 取词链：当前语种表直读 → 空则二段查询英语兜底表（懒加载）→ 参数格式化。
		/// 取不到（行缺失或译文为空且英语兜底也为空）时返回 [key] 占位符，便于发现漏翻。
		/// </summary>
		/// <param name="key">多语言key（建议用 L10nKey 常量；空 key 直接返回空串）</param>
		/// <param name="args">格式化参数</param>
		/// <returns>译文；取不到时返回 [key]</returns>
		public string GetL10nText(string key, params object[] args)
		{
			if (string.IsNullOrEmpty(key)) return string.Empty;

			var value = m_tbLocalization?.GetValue(key);
			if (value == null)
			{
				FuLogger.LogError($"多语言key '{key}' 没找到，请检查多语言配置表!");
				return $"[{key}]";
			}

			// 拆分产物每文件只含当前语种，直接取 Value（与 AOT 侧 LaunchLocalization 同构）
			var text = value;

			// 二段查询英语兜底：目标语种缺失（该键在拆分产物中缺失 / 翻译为空）时查英语表
			if (text.IsNullOrEmpty())
			{
				text = TryGetEnglish(key);
			}

			// 当前语种与英语兜底皆空 → 占位符
			if (text.IsNullOrEmpty()) return $"[{key}]";

			return args is { Length: > 0 } ? string.Format(text, args) : text;
		}

		/// <summary>
		/// 异步切换语言。只有最后一次有效选择可以提交译文，准备失败时继续使用原语言。
		/// </summary>
		/// <param name="language">目标语言，须为已注册的有效语种。</param>
		/// <param name="token">调用方生命周期令牌</param>
		/// <returns>已生效或与当前语言相同时返回 true，语种无效或准备失败返回 false，提交前取消抛 OperationCanceledException</returns>
		public async UniTask<bool> SetLanguageAsync(ELanguage language, CancellationToken token)
		{
			var name = language.ToString();
			if (!TryGetLanguageByName(name, out var registered) || registered != language)
			{
				FuLogger.LogError($"切换本地化语言失败，语种 {name} 无效，已忽略本次切换");
				return false;
			}

			m_barrier.Token.ThrowIfCancellationRequested();
			token.ThrowIfCancellationRequested();

			// 取消回调可能同步发起下一次切换。先摘下旧请求，重入后不能覆盖更新的选择。
			var version  = ++m_switchVersion;
			var previous = m_switchCts;
			m_switchCts = null;
			previous?.Cancel();

			if (version != m_switchVersion) throw new OperationCanceledException();
			m_barrier.Token.ThrowIfCancellationRequested();
			token.ThrowIfCancellationRequested();
			if (language == m_language) return true;

			var assetModule = ModuleManager.GetModule<AssetModule>();
			using (m_barrier.Register())
			using (var switchCts = CancellationTokenSource.CreateLinkedTokenSource(m_barrier.Token, token, assetModule.Token))
			{
				m_switchCts = switchCts;
				var switchToken = switchCts.Token;
				try
				{
					switchToken.ThrowIfCancellationRequested();
					var ready = await assetModule.EnsureDownloadByTagAsync(name, switchToken);
					switchToken.ThrowIfCancellationRequested();
					if (!ready) return false;

					if (LocalizationReloader == null)
					{
						FuLogger.LogError("本地化表加载回调未注入，切换语言失败");
						return false;
					}

					var commit = await LocalizationReloader(language, switchToken);
					await UniTask.SwitchToMainThread(switchToken);
					switchToken.ThrowIfCancellationRequested();
					if (version != m_switchVersion) throw new OperationCanceledException();
					if (commit == null)
					{
						FuLogger.LogError($"本地化表 {language} 数据为空，切换语言失败");
						return false;
					}

					// 同步提交，期间不能等待或通知观察者。
					var oldLanguage = m_language;
					commit();
					m_language         = language;
					m_committedVersion = version;

					await ApplyLanguageChangeAsync(oldLanguage, language, switchToken);
					return true;
				}
				catch (OperationCanceledException)
				{
					throw;
				}
				catch (Exception e)
				{
					switchToken.ThrowIfCancellationRequested();
					FuLogger.LogError($"切换本地化语言 {language} 失败：{e.Message}");
					return false;
				}
				finally
				{
					if (m_switchCts == switchCts) m_switchCts = null;
				}
			}
		}
	}
}

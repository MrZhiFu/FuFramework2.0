using System;
using System.Threading;
using UnityEngine;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using AOT.Launch.Localization;
using Hotfix.Framework.Event;
using ELanguage = Hotfix.Framework.Config.ELanguage;

namespace Hotfix.Framework.Localization
{
	/// <summary>
	/// 本地化管理模块（生命周期与内部实现分部）。
	///     当前语言的读取/设置/保存（经注入的 ILocalizationPersistence）、语言变更事件广播（经 EventModule）、
	///     取词实现（当前语种表 → 英语兜底表二段查询，英语表懒加载）。
	///     公共 API 见 LocalizationModule.API.cs。
	/// </summary>
	public sealed partial class LocalizationModule : ModuleBase
	{
		/// <summary>
		/// 事件管理模块
		/// </summary>
		private EventModule m_eventModule;

		/// <summary>
		/// 当前使用的语言
		/// </summary>
		private ELanguage m_language;

		/// <summary>
		/// 语言保存实现（由游戏层在模块初始化后、配置表加载前经 SetPersistence 注入；null = 尚未注入）
		/// </summary>
		private ILocalizationPersistence m_persistence;

		/// <summary>
		/// 取消栅栏：内部 CTS + 在途计数 + 全部完成信号。每次 OnInit 重建（新生命周期 = 新 Token）。
		/// OnDispose 时 Cancel，语言切换等在途异步操作随之取消；经 CancelAsync 等待取消清理完成。
		/// </summary>
		private CancellationBarrier m_barrier = new();

		/// <summary>
		/// 当前在途切换链路的取消源（防抖：新切换先取消旧链路，以最新目标为准；null = 无在途切换）。
		/// 访问须在主线程（切换链路的发起/收尾都在主线程同步段），无并发写风险。
		/// </summary>
		private CancellationTokenSource m_switchCts;

		/// <summary>
		/// 语言选择序号，重选当前语种也会使旧请求失效。
		/// </summary>
		private int m_switchVersion;

		/// <summary>
		/// 最近成功提交的序号，区分回调中切走又切回同一语言的情况。
		/// </summary>
		private int m_committedVersion;

		/// <summary>
		/// 按目标语种准备候选表，返回同步提交操作，空表返回 null。
		/// </summary>
		public Func<ELanguage, CancellationToken, UniTask<Action>> LocalizationReloader { get; set; }

		/// <summary>
		/// 英语兜底表加载器（由 HotfixLauncher 在表加载完成后注入）。
		/// 不走语言路由（兜底场景语言≠English），直取英语文件。
		/// 取消令牌由本模块传入（m_barrier.Token）——helper 不自持令牌，随模块生命周期取消。
		/// </summary>
		public Func<CancellationToken, UniTask<ILocalizationTable>> EnglishTableLoader { get; set; }

		/// <summary>
		/// 多语言表（由 Game 层包装配置表后经 SetLocalizationTable 注入；null = 尚未注入）
		/// </summary>
		private ILocalizationTable m_tbLocalization;

		/// <summary>
		/// 英语兜底表（懒加载持有）：目标语种查不到时二段查询；null = 尚未加载
		/// </summary>
		private ILocalizationTable m_tbEnglishFallback;

		/// <summary>
		/// 英语表在途加载的完成源（并发防抖共享等待点）。
		/// 用 UniTaskCompletionSource 而非 UniTask 字段：UniTask 是单次消费的（重复 await 抛
		/// "Already continuation registered"），切语言时全表批量翻译会产生大量并发 miss，
		/// 必须允许多个等待者共享同一次加载。
		/// </summary>
		private UniTaskCompletionSource<ILocalizationTable> m_englishLoadTcs;

		/// <summary>
		/// 初始化
		/// </summary>
		protected internal override void OnInit()
		{
			// 新生命周期 = 新 Token：旧 Token 已被 OnDispose 取消，在途旧任务据此识别中止
			m_barrier = new CancellationBarrier();

			// 重启复用实例：TableManager 会 new 新表，旧表缓存必须复位，否则取词永远命中旧实例
			m_tbLocalization    = null;
			m_tbEnglishFallback = null;
			m_englishLoadTcs    = null;

			m_eventModule = ModuleManager.GetModule<EventModule>();

			// 读不到已保存的语言偏好时退化为系统语言
			var value  = PlayerPrefs.GetString(LaunchLocalization.LANGUAGE_PREF_KEY, string.Empty);
			m_language = TryGetLanguageByName(value, out var result) ? result : FromSystemLanguage();

			// 启动收敛：把本侧最终语言回写 PlayerPrefs（字符串名），修正 AOT 偏好缺失/漂移（如旧版本仅存档无偏好）的情况
			PlayerPrefs.SetString(LaunchLocalization.LANGUAGE_PREF_KEY, m_language.ToString());
			PlayerPrefs.Save();
		}

		/// <summary>
		/// 释放
		/// </summary>
		protected internal override void OnDispose()
		{
			// 在途请求自行释放取消源，销毁时仅失效请求并取消模块栅栏。
			m_committedVersion = ++m_switchVersion;
			m_switchCts = null;
			m_barrier.Cancel();

			// 表缓存随生命周期终结（指向旧表实例，重启后不可复用）
			m_tbLocalization    = null;
			m_tbEnglishFallback = null;
			m_englishLoadTcs    = null;

			// 语言保存实现随生命周期终结，下次启动由游戏层重新注入
			m_persistence?.Dispose();
			m_persistence = null;
		}

		/// <summary>
		/// 注入多语言表（HotfixLauncher 在配置表加载完成后调用）。
		/// </summary>
		/// <param name="table">Game 层包装的多语言表。</param>
		public void SetLocalizationTable(ILocalizationTable table)
		{
			m_tbLocalization = table;
		}

		/// <summary>
		/// 注入语言保存实现并加载已保存语言。
		/// 须在本模块初始化之后、配置表加载之前调用，加载到的语言在此刻生效（表按新语言读取）。
		/// </summary>
		/// <param name="persistence">语言保存实现</param>
		public void SetPersistence(ILocalizationPersistence persistence)
		{
			m_persistence = persistence;
			if (!TryGetLanguageByName(m_persistence?.Load(), out var language)) return;

			m_language = language;
			PlayerPrefs.SetString(LaunchLocalization.LANGUAGE_PREF_KEY, language.ToString());
		}

		/// <summary>
		/// 先按注册表匹配名称，避免枚举解析接受数字或多个语种的组合。
		/// </summary>
		/// <param name="name">待匹配的语言名称，忽略大小写。</param>
		/// <param name="language">对应的热更语种，匹配失败时为 Unspecified。</param>
		/// <returns>名称是否对应已注册的有效语种。</returns>
		private static bool TryGetLanguageByName(string name, out ELanguage language)
		{
			language = ELanguage.Unspecified;
			if (!LaunchLanguageRegistry.TryGetByName(name, out var aotLanguage)) return false;

			var canonicalName = aotLanguage.ToString();
			if (!Enum.TryParse(canonicalName, out ELanguage result) || result == ELanguage.Unspecified) return false;
			if (!Enum.IsDefined(typeof(ELanguage), result) || result.ToString() != canonicalName) return false;

			language = result;
			return true;
		}

		/// <summary>
		/// 查英语兜底表；未加载时同步短路返回空串并触发异步加载（下次查询生效，不阻塞当前查询）
		/// </summary>
		/// <param name="key">多语言key</param>
		/// <returns>英语译文；英语表未就绪或 key 也缺失时返回空串</returns>
		private string TryGetEnglish(string key)
		{
			if (m_tbEnglishFallback == null)
			{
				TriggerEnglishLoadAsync().Forget();
				return string.Empty;
			}

			// 拆分产物统一 key+value：英语文件的 value 即英语译文
			var english = m_tbEnglishFallback.GetValue(key);
			return string.IsNullOrEmpty(english) ? string.Empty : english;
		}

		/// <summary>
		/// 触发英语兜底表异步加载（并发防抖：在途加载共享同一完成源，多个等待者安全复用；
		/// 失败/取消清空完成源允许下次重试）。
		/// 取消令牌挂本模块取消栅栏（随 OnDispose 取消）。
		/// </summary>
		private async UniTaskVoid TriggerEnglishLoadAsync()
		{
			if (EnglishTableLoader == null)
			{
				FuLogger.LogError("英语兜底表加载器未注入，英语兜底不可用（HotfixLauncher 表加载完成后须注入 EnglishTableLoader）");
				return;
			}

			// 已有在途加载：共享等待（UniTaskCompletionSource.Task 支持多消费者）
			if (m_englishLoadTcs != null)
			{
				try
				{
					await m_englishLoadTcs.Task;
				}
				catch (Exception)
				{
					// 共享等待者忽略结果：主加载链负责记录错误与清空完成源
				}

				return;
			}

			var tcs = new UniTaskCompletionSource<ILocalizationTable>();
			m_englishLoadTcs = tcs;

			// 登记到模块栅栏：热重启排水（ICancelAsync）会等待本次兜底加载收尾；
			// 令牌由本模块传入选透加载器（helper 不自持令牌）
			using (m_barrier.Register())
			{
				try
				{
					var table = await EnglishTableLoader(m_barrier.Token);
					m_tbEnglishFallback = table;
					tcs.TrySetResult(table);
					FuLogger.LogInfo("英语兜底表加载完成（懒加载触发）");
				}
				catch (OperationCanceledException)
				{
					tcs.TrySetCanceled();
					m_englishLoadTcs = null; // 模块生命周期取消：允许新生命周期重试
				}
				catch (Exception e)
				{
					tcs.TrySetException(e);
					m_englishLoadTcs = null; // 失败清空允许重试
					FuLogger.LogError($"英语兜底表加载失败：{e.Message}");
				}
			}
		}

		/// <summary>
		/// 语言切换落地三步：标记保存实现脏数据 + 同步 PlayerPrefs 偏好 + 广播语言切换事件，最后 best-effort 落盘。
		/// 供 SetLanguageAsync（异步切换就绪后）调用；调用前 m_language 须已更新。
		/// 落盘失败/取消不视为切换失败：语言已提交到内存与 PlayerPrefs，后续自动保存/退出会重试，避免表已切而偏好未切的不一致。
		/// </summary>
		/// <param name="oldLanguage">切换前的语言。</param>
		/// <param name="newLanguage">切换后的语言。</param>
		/// <param name="token">取消令牌（由调用方透传，模块销毁/调用方取消时中止落盘）。</param>
		private async UniTask ApplyLanguageChangeAsync(ELanguage oldLanguage, ELanguage newLanguage, CancellationToken token)
		{
			var version = m_committedVersion;
			var value   = newLanguage.ToString();
			try
			{
				m_persistence?.MarkDirty(value);
			}
			catch (Exception e)
			{
				FuLogger.LogWarning($"[Localization] 标记语言存档失败：{e.Message}");
			}

			// 回调可同步切换语言。仅当本次提交仍生效时继续同步启动偏好和界面。
			if (version != m_committedVersion || m_barrier.Token.IsCancellationRequested) return;

			try
			{
				PlayerPrefs.SetString(LaunchLocalization.LANGUAGE_PREF_KEY, value);
				PlayerPrefs.Save();
			}
			catch (Exception e)
			{
				FuLogger.LogWarning($"[Localization] 保存启动语言偏好失败：{e.Message}");
			}

			if (version != m_committedVersion || m_barrier.Token.IsCancellationRequested) return;

			try
			{
				var languageChangeEventArgs = LanguageChangeEventArgs.Create(oldLanguage, newLanguage);
				m_eventModule.Broadcast(languageChangeEventArgs);
			}
			catch (Exception e)
			{
				FuLogger.LogError($"[Localization] 广播语言切换事件失败：{e.Message}");
			}

			if (m_persistence != null && !token.IsCancellationRequested)
			{
				try
				{
					await m_persistence.FlushAsync(token);
				}
				catch (OperationCanceledException)
				{
					// 取消不视为切换失败：语言已提交，后续自动保存/退出会重试
				}
				catch (Exception e)
				{
					FuLogger.LogWarning($"[Localization] 语言设置落盘失败: {e.Message}");
				}
			}
		}

		/// <summary>
		/// 从系统语言转换出本地化语言类型（映射走配置生成的语言注册表，与 AOT 侧同一事实源；
		/// 未覆盖的系统语言由注册表兜底到 English）。
		/// </summary>
		/// <returns>本地化语言类型</returns>
		private static ELanguage FromSystemLanguage()
		{
			var aotLanguage = LaunchLanguageRegistry.FromSystemLanguage(Application.systemLanguage);
			// AOT 与 Hotfix 各持一份配置生成的 ELanguage（数值一致）；跨程序集传递须显式按名转换
			return (ELanguage)Enum.Parse(typeof(ELanguage), aotLanguage.ToString());
		}
	}
}

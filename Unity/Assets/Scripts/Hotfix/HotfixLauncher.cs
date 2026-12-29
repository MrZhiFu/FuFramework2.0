using FairyGUI;
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using Cysharp.Threading.Tasks;
using AOT.Launch;
using AOT.Framework.Core.Log;
using AOT.Framework.Core.Utility;
using AOT.Launch.Localization;
using Hotfix.Framework.Config;
using Hotfix.Framework.Guide;
using Hotfix.Framework.RedDot;
using Hotfix.Framework.Rendering;
using Hotfix.Framework.Network;
using Hotfix.Framework.Core;
using Hotfix.Framework.Asset;
using Hotfix.Framework.Timer;
using Hotfix.Framework.Event;
using Hotfix.Framework.ActionScheduler;
using Hotfix.Framework.FSM;
using Hotfix.Framework.UI;
using Hotfix.Framework.Procedure;
using Hotfix.Game.Save;
using Hotfix.Game.Network;
using Hotfix.Framework.ObjectPool;
using Hotfix.Framework.Localization;
using Hotfix.Framework.Model;
using Hotfix.Framework.Scene;
using Hotfix.Framework.Save;
using Hotfix.Framework.Sound;
using Hotfix.Framework.Web;
using Hotfix.Framework.Download;
using Hotfix.Framework.Entity;
using Hotfix.Game.UI;
using Hotfix.Game.Config;
using Luban;

namespace Hotfix
{
	/// <summary>
	/// 热更代码启动入口
	/// </summary>
	public static class HotfixLauncher
	{
		/// <summary>
		/// 表管理器实例（语言切换刷新用，每次启动/热重启由 LoadConfigAsync 覆盖）
		/// </summary>
		private static TableManager s_tableManager;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
		/// <summary>与语言切换共享当前表管理器，避免刷新旧实例。</summary>
		internal static TableManager GameTables => s_tableManager;
#endif

		/// <summary>
		/// 本地化表名（loader 路由拦截键：该表按当前语言加载拆分文件，其余表走整表原路径）
		/// </summary>
		private const string LOCALIZATION_TABLE_NAME = "tblocalization";

		/// <summary>
		/// 启动入口
		/// </summary>
		/// <param name="launchView">AOT 启动加载界面句柄，登录界面打开后关闭。</param>
		public static async UniTask MainAsync(ILaunchView launchView)
		{
			FuLogger.LogInfo("------热更逻辑完毕，进入热更后的代码逻辑入口------".Color(LogColorEx.Green));

			// 初始化 FairyGUI相关：注册自定义加载器（CustomLoader）与自定义组件绑定（CustomCompBind）。
			InitFGUI();

			// 将 ModuleManager 生命周期方法挂接到 GameDriven 委托
			HookGameDriven();

			// 注册基础模块(不依赖配置数据)
			RegisterBaseModules();

			try
			{
				// 配置表必须在依赖它的模块（Sound、Entity 等）初始化前加载
				await InitDependenciesAsync(launchView);

				// 功能模块：首次启动注册 / 重启重新初始化（配置已加载）
				RegisterFeatureModules();
			}
			catch (Exception e)
			{
				// 启动失败：释放已初始化模块并复位启动期静态，重抛交由 AOT 重试走干净的首次注册生命周期
				FuLogger.LogError($"热更启动失败，回滚模块与启动期静态: {e.Message}");
				RollbackStartup();
				throw;
			}

#if UNITY_EDITOR || DEVELOPMENT_BUILD
			// 真机探针服务：监听 127.0.0.1:6500，接收 PC 侧投递的探针程序集。
			// 仅编辑器与 Development 构建可用，正式包整段剔除（见 DeviceProbe/README.md）。
			// 必须写全限定名：DeviceProbe 目录整体在 #if 内，正式包编译时该命名空间不存在，
			// 顶部的 using 会让「打 Player 包」报 CS0234（编辑器编译发现不了）。
			Hotfix.Framework.DeviceProbe.DeviceProbeServer.Start();
#endif

			// 进入游戏
			EnterGame(launchView);
		}

		/// <summary>
		/// 初始化 FairyGUI相关：注册自定义加载器（CustomLoader）与自定义组件绑定（CustomCompBind）。
		/// </summary>
		private static void InitFGUI()
		{
			UIObjectFactory.SetLoaderExtension(() => new CustomLoader());
			CustomCompBind.BindAll();
		}

		/// <summary>
		/// 将 ModuleManager 生命周期方法挂接到 GameDriven 委托
		/// </summary>
		private static void HookGameDriven()
		{
			GameDriven.Instance.m_OnUpdate           = ModuleManager.Update;
			GameDriven.Instance.m_OnLateUpdate       = ModuleManager.LateUpdate;
			GameDriven.Instance.m_OnFixedUpdate      = ModuleManager.FixedUpdate;
			GameDriven.Instance.m_OnPerSecondUpdate  = ModuleManager.PerSecondUpdate;
			GameDriven.Instance.m_DisposeModules     = ModuleManager.Dispose;
			GameDriven.Instance.m_OnApplicationPause = ModuleManager.OnApplicationPause;
			GameDriven.Instance.m_OnApplicationFocus = ModuleManager.OnApplicationFocus;
		}

		/// <summary>
		/// 注册基础模块（配置表加载前，不依赖配置表数据）。
		/// </summary>
		private static void RegisterBaseModules()
		{
			ModuleManager.RegisterModule<ConfigModule>();
			ModuleManager.RegisterModule<FsmModule>();
			ModuleManager.RegisterModule<ProcedureModule>();
			ModuleManager.RegisterModule<EventModule>();
			ModuleManager.RegisterModule<ActionSchedulerModule>();
			ModuleManager.RegisterModule<ObjectPoolModule>();
			ModuleManager.RegisterModule<TimerModule>();
			ModuleManager.RegisterModule<AssetModule>();
			ModuleManager.RegisterModule<RenderingModule>();
			ModuleManager.RegisterModule<UIModule>();
			ModuleManager.RegisterModule<SaveModule>();
			ModuleManager.RegisterModule<LocalizationModule>();

			// 注入本地化存档实现（须在 InitDependenciesAsync 加载配置表之前完成）
			var saveService = ModuleManager.GetModule<SaveModule>()?.Service;
			if (saveService != null)
			{
				ModuleManager.GetModule<LocalizationModule>()?.SetPersistence(new LanguagePersistence(saveService));
			}
		}

		/// <summary>
		/// 注册功能模块（配置表加载后，可能依赖配置数据）。
		/// </summary>
		private static void RegisterFeatureModules()
		{
			var saveService = ModuleManager.GetModule<SaveModule>()?.Service;

			ModuleManager.RegisterModule<RedDotModule>();
			ModuleManager.GetModule<RedDotModule>()?.SetConfigProvider(new RedDotConfigProvider(ModuleManager.GetModule<ConfigModule>().GetConfig<TbRedDot>()));
			if (saveService != null)
			{
				ModuleManager.GetModule<RedDotModule>()?.SetPersistence(new RedDotPersistence(saveService));
			}
			ModuleManager.RegisterModule<GuideModule>();
			ModuleManager.GetModule<GuideModule>()?.SetConfigProvider(new GuideConfigProvider(
				ModuleManager.GetModule<ConfigModule>().GetConfig<TbGuideGroup>(),
				ModuleManager.GetModule<ConfigModule>().GetConfig<TbGuideStep>()));
			if (saveService != null)
			{
				ModuleManager.GetModule<GuideModule>()?.SetPersistence(new GuidePersistence(saveService));
			}
			ModuleManager.RegisterModule<ModelModule>();
			ModuleManager.RegisterModule<SceneModule>();
			ModuleManager.RegisterModule<SoundModule>();
			ModuleManager.GetModule<SoundModule>()?.SetConfigProvider(new SoundConfigProvider(ModuleManager.GetModule<ConfigModule>().GetConfig<TbSoundGroup>()));
			if (saveService != null)
			{
				ModuleManager.GetModule<SoundModule>()?.SetPersistence(new SoundPersistence(saveService));
			}
			ModuleManager.RegisterModule<EntityModule>();
			ModuleManager.GetModule<EntityModule>()?.SetConfigProvider(new EntityConfigProvider(ModuleManager.GetModule<ConfigModule>().GetConfig<TbEntityGroup>()));
			ModuleManager.RegisterModule<DownloadModule>();
			ModuleManager.RegisterModule<WebModule>();
			ModuleManager.RegisterModule<NetworkModule>();
			ModuleManager.GetModule<NetworkModule>()?.SetRegistryProvider(new MessageRegistry());
		}

		/// <summary>
		/// 初始化框架依赖：加载配置表与公共 UI 资源包、注入多语言取词依赖。
		/// 须在依赖配置数据的功能模块（Sound/Entity 等）注册或重新初始化之前调用。
		/// </summary>
		private static async UniTask InitDependenciesAsync(ILaunchView launchView)
		{
			// 加载配置表
			launchView.SetTip(LaunchLocalization.GetL10nText(LaunchL10nKey.aot_res_loading_config));
			var tableManager = await LoadConfigAsync();

			// 配置表加载完成后注入框架侧配置（Game 适配器包装生成表）
			var configModule = ModuleManager.GetModule<ConfigModule>();
			ModuleManager.GetModule<UIModule>().SetUIConfigProvider(new UIConfigProvider(configModule.GetConfig<TbUIConfig>()));
			ModuleManager.GetModule<LocalizationModule>().SetLocalizationTable(new LocalizationTableAdapter(configModule.GetConfig<TbLocalization>()));

			// 初始化网关环境，登录窗口打开后再请求区服目录。
			ServerSelection.Initialize();

			// 加载初始必要的公共UI资源包
			launchView.SetTip(LaunchLocalization.GetL10nText(LaunchL10nKey.aot_res_loading_init_res));
			await LoadCommonUIAsync(configModule.GetConfig<TbItem>());

			// 注入英语兜底表加载器：目标语种取词缺失时二段查英语表（懒加载，表加载完成后才能注入）
			ModuleManager.GetModule<LocalizationModule>().EnglishTableLoader = LoadEnglishTableAsync;

			// 注入 FGUI 声明式多语言的文本解析委托（覆盖 AOT 阶段的 AOT 表版本）
			GObject.GetL10nText = key => ModuleManager.GetModule<LocalizationModule>().GetL10nText(key);

			// 多语言取词链路就绪后翻译配置表
			tableManager.RefreshTranslateText();
		}

		/// <summary>
		/// 启动失败回滚：释放本次已注册的模块并复位启动期静态，使 AOT 重试回到干净的首次注册生命周期
		/// （避免模块已初始化却未 Dispose，重试时 RegisterModule 走「未 Dispose 再 OnInit」分支）。
		/// </summary>
		private static void RollbackStartup()
		{
			// 先退订旧表实例：EventModule 随后的 Dispose 会清空订阅表，退订必须在其之前完成
			s_tableManager?.UnsubscribeLanguageChange();
			s_tableManager = null;

			// 复位选服状态：避免重试时残留上一次的服务器列表与选中项
			ServerSelection.Reset();

			// 复位注入到本地化模块的委托：避免指向即将释放的旧表实例（LocalizationModule.OnDispose 不清理这两个属性）
			var localization = ModuleManager.GetModule<LocalizationModule>();
			if (localization != null)
			{
				localization.LocalizationReloader = null;
				localization.EnglishTableLoader   = null;
			}

			// FGUI 取词委托复位为空：ResolveL10nText 对空 getter 回退原样 key（不 NRE），重试时 InitDependenciesAsync 重新注入
			GObject.GetL10nText = null;

			// 释放已注册模块（逆序、幂等）：重试时 RegisterModule 走首次创建分支，不再复用未释放的旧实例
			ModuleManager.Dispose();
		}

		/// <summary>
		/// 进入游戏：打开登录界面，关闭启动界面
		/// </summary>
		private static void EnterGame(ILaunchView launchView)
		{
			ModuleManager.GetModule<UIModule>().Open<WinLogin>();

			// 网络重连编排：订阅断线事件（仅在进游戏后生效；登录期失联由按钮兜底）
			ReconnectManager.Instance.Initialize();
			launchView.Close();

			// 卸载Launcher界面资源包, 防止Launcher包常驻内存
			UIPackage.RemovePackage("UI/Launcher");
		}

		/// <summary>
		/// 加载配置表
		/// </summary>
		/// <returns>加载完成的表管理器实例</returns>
		private static async UniTask<TableManager> LoadConfigAsync()
		{
			// 热重启：退订旧实例的语言切换事件，避免重复刷新与委托引用导致旧实例无法回收
			s_tableManager?.UnsubscribeLanguageChange();

			var tableManager = new TableManager();
			tableManager.Init(ModuleManager.GetModule<ConfigModule>());

			// 启动期保证当前语种 bundle 在本地：AOT 首启按 PlayerPrefs 语言下载，存档语言可能漂移（跨设备迁移存档），
			// 漂移时目标 bundle 未下载会导致 loader 加载失败——统一在此幂等补齐（本地已有则零开销直过；EditorSimulate/Offline 由 AssetModule 内部短路）
			var langTag = ModuleManager.GetModule<LocalizationModule>().Language.ToString();
			if (!await ModuleManager.GetModule<AssetModule>().EnsureDownloadByTagAsync(langTag, ModuleManager.GetModule<AssetModule>().Token))
				FuLogger.LogError($"[HotfixLauncher] 启动期下载语言资源失败：{langTag}，配置表加载可能失败");

			// 加载 bin 配置表（唯一数据变体：.bytes + ByteBuf）
			await tableManager.LoadAsync(ConfigLoaderAsync);

			// 订阅语言切换事件并登记实例（退订/覆盖次序固定，勿在别处重复登记）
			tableManager.SubscribeLanguageChange();

			// 切换期间全局语言仍对应旧表，候选表必须按本次请求的目标语种加载。
			ModuleManager.GetModule<LocalizationModule>().LocalizationReloader = async (language, token) =>
			{
				var buffer = await LoadLocalizationAsync(language.ToString(), token);
				return await tableManager.PrepareLocalizationAsync(buffer, token);
			};

			s_tableManager = tableManager;
			return tableManager;
		}

		/// <summary>
		/// 英语兜底表显式加载器（注入 LocalizationModule.EnglishTableLoader）。
		/// 不走 LanguageModule.Language 路由（兜底场景语言≠English），直取英语文件路径。
		/// 返回包装新构造 TbLocalization 实例的适配器（不注册 ConfigModule，模块私有兜底）；
		/// 失败抛异常（调用方捕获清空在途任务允许重试）。
		/// </summary>
		/// <param name="token">取消令牌（由 LocalizationModule 传入模块生命周期令牌，本方法不自持）</param>
		private static async UniTask<ILocalizationTable> LoadEnglishTableAsync(CancellationToken token)
		{
			// 英语 bundle 幂等补齐（本地已有零开销直过；EditorSimulate/Offline 由 AssetModule 内部短路）。
			// 兜底语种是业务不变量（英语兜底），tag 名取注册表 FallbackName（与文件后缀/资源标签同一事实源）
			if (!await ModuleManager.GetModule<AssetModule>().EnsureDownloadByTagAsync(LaunchLanguageRegistry.FallbackName, token))
			{
				throw new InvalidOperationException("[HotfixLauncher] 英语兜底表 bundle 下载失败");
			}

			var englishPath = UtilityAOT.AssetPath.GetLocalizationPath($"{LOCALIZATION_TABLE_NAME}_{LaunchLanguageRegistry.FallbackName}", ".bytes");
			var assetHandle = await ModuleManager.GetModule<AssetModule>().LoadAssetAsync<TextAsset>(englishPath, token);
			try
			{
				var textAsset = assetHandle.GetAssetObject<TextAsset>();
				if (textAsset == null)
					throw new InvalidOperationException($"[HotfixLauncher] 英语兜底表加载失败：{englishPath}");

				// 拆分产物为 ByteBuf 二进制（唯一变体）
				var loadFunc = CreateEnglishTableLoadFunc(textAsset);
				var table    = new TbLocalization(loadFunc);
				await table.LoadAsync();
				return new LocalizationTableAdapter(table);
			}
			finally
			{
				// 一次性加载，解析后释放句柄并卸载，避免 provider 引用残留
				assetHandle.Release();
				ModuleManager.GetModule<AssetModule>().UnloadAsset(englishPath);
			}
		}

		/// <summary>
		/// 构造英语兜底表取数委托（拆分产物为 ByteBuf 二进制）
		/// </summary>
		private static Func<UniTask<ByteBuf>> CreateEnglishTableLoadFunc(TextAsset textAsset)
		{
			var bytes = textAsset.bytes;
			return () => UniTask.FromResult(ByteBuf.Wrap(bytes));
		}

		/// <summary>
		/// 加载公共组件和道具表引用的图片包，表中引用不会自动建立包依赖。
		/// </summary>
		/// <param name="items">已加载的道具表。</param>
		/// <returns>所有公共包加载完成的任务。</returns>
		private static async UniTask LoadCommonUIAsync(TbItem items)
		{
			var packages = new HashSet<string>();
			for (var i = 0; i < items.Count; i++)
			{
				var item = items[i];
				if (item.IconResource.Package != null) packages.Add(item.IconResource.Package);
				if (item.BgResource.Package != null) packages.Add(item.BgResource.Package);
			}

			var pkgManager = ModuleManager.GetModule<UIModule>().PkgManager;
			var tasks      = new List<UniTask>(packages.Count + 1) { pkgManager.LoadPkgAsync("Common") };
			foreach (var package in packages)
			{
				if (!pkgManager.HasPkg(package))
				{
					FuLogger.LogWarning($"道具表引用的图片包“{package}”不存在，请检查包名和发布结果。");
					continue;
				}

				tasks.Add(pkgManager.LoadPkgAsync(package));
			}

			await UniTask.WhenAll(tasks);

			// 图标可能在所属窗口销毁后继续使用，公共引用随 UI 模块统一释放。
			foreach (var package in packages)
			{
				if (pkgManager.IsLoadedPkg(package)) pkgManager.AddPkgRef(package);
			}
		}

		/// <summary>
		/// 加载 bin 配置表
		/// </summary>
		/// <param name="file"></param>
		/// <returns></returns>
		private static async UniTask<ByteBuf> ConfigLoaderAsync(string file)
		{
			if (file == LOCALIZATION_TABLE_NAME)
			{
				var language = ModuleManager.GetModule<LocalizationModule>().Language;
				return await LoadLocalizationAsync(language.ToString(), ModuleManager.GetModule<AssetModule>().Token);
			}

			var configPath = UtilityAOT.AssetPath.GetConfigPath(file);
			var handle = await ModuleManager.GetModule<AssetModule>().LoadAssetAsync<TextAsset>(configPath, ModuleManager.GetModule<AssetModule>().Token);
			try
			{
				var textAsset = handle.GetAssetObject<TextAsset>();
				if (textAsset == null)
					throw new InvalidOperationException($"[HotfixLauncher] 配置文件加载失败：{configPath}");
				return ByteBuf.Wrap(textAsset.bytes);
			}
			finally
			{
				// 启动一次性加载，解析后释放句柄，避免 provider 引用残留
				// AutoUnload=false 下显式卸载，否则配置 bundle 常驻内存
				handle.Release();
				ModuleManager.GetModule<AssetModule>().UnloadAsset(configPath);
			}
		}

		/// <summary>
		/// 加载指定语言的拆分表，读取字节后释放资源句柄。
		/// </summary>
		/// <param name="language">语种文件后缀</param>
		/// <param name="token">启动或切换请求的取消令牌</param>
		/// <returns>待解析的表数据</returns>
		private static async UniTask<ByteBuf> LoadLocalizationAsync(string language, CancellationToken token)
		{
			var path        = UtilityAOT.AssetPath.GetLocalizationPath($"{LOCALIZATION_TABLE_NAME}_{language}", ".bytes");
			var assetModule = ModuleManager.GetModule<AssetModule>();
			var handle      = await assetModule.LoadAssetAsync<TextAsset>(path, token);
			try
			{
				token.ThrowIfCancellationRequested();
				var textAsset = handle.GetAssetObject<TextAsset>();
				if (textAsset == null)
					throw new InvalidOperationException($"[HotfixLauncher] 本地化表加载失败：{path}");

				return ByteBuf.Wrap(textAsset.bytes);
			}
			finally
			{
				handle.Release();
				assetModule.UnloadAsset(path);
			}
		}
	}
}

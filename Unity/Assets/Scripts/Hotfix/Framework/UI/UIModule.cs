using System;
using FairyGUI;
using UnityEngine;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Event;
using Hotfix.Framework.ObjectPool;
using System.Collections.Generic;
using Hotfix.Framework.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.UI
{
	/// <summary>
	/// UI管理模块。
	/// 目标：用于管理所有UI界面的加载，关闭，释放等操作。
	/// </summary>
	public sealed partial class UIModule : ModuleBase, ICancelAsync
	{
		/// <summary>
		/// 事件组件
		/// </summary>
		private EventModule m_eventModule;

		/// <summary>
		/// 对象池管理模块
		/// </summary>
		private ObjectPoolModule m_objectPoolModule;

		/// <summary>
		/// 界面配置提供者（由 Game 层在配置表加载完成后经 SetUIConfigProvider 注入；null = 尚未注入）。
		/// </summary>
		private IUIConfigProvider m_uiConfigProvider;

		/// <summary>
		/// 注入界面配置提供者。
		/// </summary>
		/// <param name="provider">界面配置提供者。</param>
		public void SetUIConfigProvider(IUIConfigProvider provider)
		{
			m_uiConfigProvider = provider;
		}

		/// <summary>
		/// 按界面名称获取界面配置。
		/// </summary>
		/// <param name="winName">界面名称。</param>
		/// <returns>界面配置；提供者未注入或配置不存在时返回 null。</returns>
		public IUIConfig GetUIConfig(string winName)
		{
			return string.IsNullOrEmpty(winName) ? null : m_uiConfigProvider?.Get(winName);
		}

		/// <summary>
		/// 界面实例对象池
		/// </summary>
		private ObjectPool<WinObject> m_winObjPool;

		/// <summary>
		/// FGui的包管理器
		/// </summary>
		public FuiPkgManager PkgManager { get; private set; }

		/// <summary>
		/// UI 对象池回收根节点（GRoot/CachePool，常驻失活）；各 UI 对象池的回收节点挂在其下
		/// </summary>
		public Transform CachePoolRoot { get; private set; }

		/// <summary>
		/// 池缓存根节点的运行时物体
		/// </summary>
		private GameObject m_cachePoolNode;


		/// <summary>
		/// 正在加载中的界面字典, key为界面Id, value为界面名称
		/// </summary>
		private Dictionary<int, string> m_loadingDict;

		/// <summary>
		/// 已被 CloseAllLoading 取消的在途加载序列号集合。
		/// _OpenAsync 在每个 await 之后的取消校验点比对本集合，命中即销毁半成品实例并中止，
		/// 避免「CloseAllLoading 只清字典，在途加载照常完成并注册窗口」。
		/// </summary>
		private HashSet<int> m_cancelLoadingSet;

		/// <summary>
		/// 关闭后待回收的界面集合
		/// </summary>
		private Queue<WinBase> m_waitRecycleQueue;

		/// <summary>
		/// OnUpdate 专用的界面组快照列表。
		/// 不得与其它遍历共用：组内界面的 Update 回调是用户代码，可能触发模块级操作
		/// （AddGroup / OnDispose 会增删 m_uiGroupDict），共用缓存会导致正在遍历的列表被清空、
		/// 本帧其后的界面组不再更新。
		/// </summary>
		private readonly List<UIGroup> m_cachedUpdateGroupList = new();


		/// <summary>
		/// 界面自增序列号，每打开一个界面就加1
		/// </summary>
		private int m_serialId;


		/// <summary>
		/// 初始化。
		/// </summary>
		protected internal override void OnInit()
		{
			m_uiGroupDict      = new Dictionary<EUILayer, UIGroup>();
			m_loadingDict      = new Dictionary<int, string>();
			m_cancelLoadingSet = new HashSet<int>();
			m_waitRecycleQueue = new Queue<WinBase>();

			m_objectPoolModule = ModuleManager.GetModule<ObjectPoolModule>();

			// 窗口池参数直取模块常量（无配置属性，调用方无定制入口）
			m_winObjPool = m_objectPoolModule.CreateObjectPool<WinObject>("UIWinObjectPool",
				DEFAULT_AUTO_DISPOSE_CHECK_INTERVAL, DEFAULT_POOL_CAPACITY, DEFAULT_POOL_EXPIRE_TIME_AFTER_IDLE, ObjectPoolModule.DEFAULT_PRIORITY);

			m_eventModule = ModuleManager.GetModule<EventModule>();
			PkgManager    = new FuiPkgManager();

			m_serialId = 0;

			// 刘海屏适配：初始化安全区数据，并将 GRoot 移动到安全区内
			SafeAreaHelper.Refresh();
			ApplyGRootSafeArea();

			// 监听安全区变化（方向切换等），重新应用 GRoot 配置
			SafeAreaHelper.OnSafeAreaChanged += ApplyGRootSafeArea;

			// 池缓存根节点（GRoot/CachePool，常驻失活）：供各 UI 对象池的回收节点挂靠
			InitCachePool();

			// 遍历所有UI层级，并添加UI组
			foreach (EUILayer layer in Enum.GetValues(typeof(EUILayer)))
			{
				if (AddGroup(layer)) continue;
				FuLogger.LogError($"添加UI组 '{layer.ToString()}' 失败 .");
			}

			// 初始化 UI 背景模糊功能（预热模糊材质）
			InitBlur();
		}

		/// <summary>
		/// 帧更新。
		/// </summary>
		protected internal override void OnUpdate(float deltaTime, float unscaledDeltaTime)
		{
			// 检测安全区变化（方向切换等）
			SafeAreaHelper.OnUpdate();
			UpdateBlur(unscaledDeltaTime);

			// 回收等待回收的界面
			while (m_waitRecycleQueue.Count > 0)
			{
				var ui = m_waitRecycleQueue.Dequeue();

				// WinObject 对象池 Recycle 在池中找不到目标时会抛异常；若让其逃逸会中断 ModuleManager 本帧其后
				// 所有模块的 Update，且该 win 会因跳过回收而泄漏，故逐项 try/catch 兜底（与 EntityModule 一致）。
				try
				{
					Recycle(ui);
				}
				catch (Exception e)
				{
					FuLogger.LogWarning($"回收界面 '{ui?.WinName}' 出现异常: {e.Message}");
				}
			}

			// 驱动界面组帧更新。
			// 先快照到复用列表再遍历（与 ObjectPoolModule.OnUpdate 一致）：界面 Update 回调是用户代码，
			// 期间可能增删界面组（AddGroup / OnDispose 会改 m_uiGroupDict），直接枚举字典时枚举器一旦失效
			// 会从 ModuleManager.Update（无保护）逃逸并中断本帧其后所有模块。快照循环本身在回调之外的
			// 单线程路径上执行，不会被并发修改，无需额外保护。
			m_cachedUpdateGroupList.Clear();
			foreach (var (_, group) in m_uiGroupDict)
			{
				m_cachedUpdateGroupList.Add(group);
			}

			foreach (var group in m_cachedUpdateGroupList)
			{
				if (group == null || group.Pause) continue;

				// WinBase.OnUpdate 是用户代码，任一窗口抛异常都会从 ModuleManager.Update（无保护）逃逸，
				// 导致本帧其后所有模块停止更新，故逐组 try/catch 兜底（与上方回收循环 / EntityModule.OnUpdate 一致）。
				try
				{
					group.OnUpdate(Time.deltaTime, Time.unscaledDeltaTime);
				}
				catch (Exception e)
				{
					FuLogger.LogWarning($"更新界面组 '{group.Layer.ToString()}' 出现异常: {e.Message}");
				}
			}
		}

		/// <summary>
		/// 释放。
		/// </summary>
		protected internal override void OnDispose()
		{
			SafeAreaHelper.OnSafeAreaChanged -= ApplyGRootSafeArea;

			// 逐个回收各组内界面的 WinInfo：WinInfo 经引用池 Acquire，唯一回收点是 UIGroup.Remove。
			// 原先直接 m_uiGroupDict.Clear() 会丢弃这些 WinInfo，只要销毁时还有打开的界面就会造成引用池泄漏。
			// 复用同一列表避免按组多次分配；Remove 会同步出队，随后再整体清空字典。
			var groupWins = new List<WinBase>();
			foreach (var (_, group) in m_uiGroupDict)
			{
				if (group == null) continue;

				group.GetAll(groupWins);
				for (var i = 0; i < groupWins.Count; i++)
				{
					var win = groupWins[i];
					if (win == null) continue;

					try
					{
						// 只做出组（回收 WinInfo）；不调用 win._OnClose()——
						// teardown 阶段窗口的 WinUI 可能已被销毁（FairyGUI 显示对象失效），
						// 走关闭动画/可见性设置会 NRE；窗口自身的清理由下方队列排空的
						// Recycle（_OnRecycle）与对象池销毁时的 _OnDispose 负责。
						group.Remove(win);
					}
					catch (Exception e)
					{
						FuLogger.LogWarning($"释放时回收界面信息 '{win.WinName}' 出现异常: {e}");
					}
					finally
					{
						// 无论上一步是否异常，都必须把窗口交回待回收队列，由下方队列排空统一走
						// Recycle（_OnRecycle + 归还对象池）。否则销毁时仍打开的窗口只回收了 WinInfo，
						// 其 WinObject 仍处于使用中，会残留在池里直至 ObjectPoolModule 强制回收并打出
						// 「仍有对象处于使用中」告警。
						m_waitRecycleQueue.Enqueue(win);
					}
				}

				groupWins.Clear();
			}

			// 先排空回收队列（窗口完成 _OnRecycle 并归还对象池），再销毁界面组：
			// 顺序不可颠倒——组的 Dispose 会递归销毁其下的显示对象（含仍挂在组内的窗口 WinUI），
			// 若先销毁组，回收队列中的窗口 WinUI 已被销毁，_OnRecycle 将操作已销毁对象。
			while (m_waitRecycleQueue.Count > 0)
			{
				var ui = m_waitRecycleQueue.Dequeue();
				try
				{
					Recycle(ui);
				}
				catch (Exception e)
				{
					FuLogger.LogWarning($"释放时回收界面 '{ui?.WinName}' 出现异常: {e.Message}");
				}
			}

			// 逐个销毁界面组：UIGroup 是挂在 GRoot.inst 下的 GComponent，只 Clear 字典会把它永久留在
			// GRoot 下（每次模块重启泄漏一组 GComponent 及其关系/子对象）。GObject.Dispose 内部会
			// RemoveFromParent 并释放关系与子对象，故无需再单独 RemoveChild。
			foreach (var (_, group) in m_uiGroupDict)
			{
				if (group == null) continue;

				try
				{
					group.Dispose();
				}
				catch (Exception e)
				{
					FuLogger.LogWarning($"释放界面组 '{group.Layer.ToString()}' 出现异常: {e.Message}");
				}
			}

			m_uiGroupDict.Clear();
			m_loadingDict.Clear();
			m_cancelLoadingSet.Clear();

			// 清空快照列表：避免持有已销毁的界面组引用（与 ObjectPoolModule.OnDispose 清理缓存列表一致）
			m_cachedUpdateGroupList.Clear();

			PkgManager.RemoveAllPkg();
			DisposeCachePool();
			ReleaseBlur();

			// 清空 Loader 静态纹理缓存：模块重启会重建全部界面，旧缓存条目（含 YooAsset 句柄）不得跨生命周期存活
			CustomLoader.ClearCache();

			// 界面配置提供者随生命周期终结，下次启动由 Game 层重新注入
			m_uiConfigProvider = null;
		}

		/// <summary>
		/// 将 GRoot 缩放并移动到安全区内。
		/// </summary>
		private static void ApplyGRootSafeArea()
		{
			GRoot.inst.SetSize(SafeAreaHelper.SafeWidth, SafeAreaHelper.SafeHeight);
			GRoot.inst.SetXY(SafeAreaHelper.OffsetX, SafeAreaHelper.OffsetY);
		}

		/// <summary>
		/// 初始化池缓存根节点：挂在 GRoot 下并保持失活
		/// </summary>
		private void InitCachePool()
		{
			m_cachePoolNode = new GameObject(CACHE_POOL_NODE_NAME);
			m_cachePoolNode.transform.SetParent(GRoot.inst.displayObject.cachedTransform, false);
			m_cachePoolNode.SetActive(false);
			CachePoolRoot = m_cachePoolNode.transform;
		}

		/// <summary>
		/// 销毁池缓存根节点（连同其下各池回收节点）
		/// </summary>
		private void DisposeCachePool()
		{
			if (m_cachePoolNode != null)
			{
				UnityEngine.Object.Destroy(m_cachePoolNode);
				m_cachePoolNode = null;
			}

			CachePoolRoot = null;
		}
	}
}
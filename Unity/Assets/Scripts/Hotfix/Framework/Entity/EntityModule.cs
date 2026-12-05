using UnityEngine;
using System.Collections.Generic;
using Hotfix.Framework.Core;
using Hotfix.Framework.Asset;
using Hotfix.Framework.Event;
using Hotfix.Framework.ObjectPool;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Entity
{
	/// <summary>
	/// 实体管理模块：实体组与实体的创建/销毁/显隐/依附流程，及实体生命周期、
	/// 资源与依赖资源加载、对象池管理。对外公共接口见 EntityModule.API.cs。
	/// </summary>
	public sealed partial class EntityModule : ModuleBase, ICancelAsync
	{
		/// <summary>
		/// 记录所有实体的字典，Key为实体编号，Value为实体信息，便于快速查找
		/// </summary>
		private readonly Dictionary<int, EntityInfo> m_entityDict = new();

		/// <summary>
		/// 记录所有实体组的字典，Key为实体组名称，Value为实体组
		/// </summary>
		private readonly Dictionary<string, EntityGroup> m_entityGroupDict = new();

		/// <summary>
		/// 正在加载的实体编号字典，Key为实体编号，Value为实体自增编号
		/// </summary>
		private readonly Dictionary<int, int> m_loadingEntityDict = new();

		/// <summary>
		/// 记录在加载中但是需要释放的实体id集合，防止在加载实体过程中被回收的情况
		/// </summary>
		private readonly HashSet<int> m_loadingToReleaseSet = new();

		/// <summary>
		/// 待回收的实体信息队列
		/// </summary>
		private readonly Queue<EntityInfo> m_waitRecycleQueue = new();

		/// <summary>
		/// 实体辅助器
		/// </summary>
		private EntityHelper m_entityHelper;

		/// <summary>
		/// 实体自增编号
		/// </summary>
		private int m_serial;

		/// <summary>
		/// 是否关闭
		/// </summary>
		private bool m_isShutdown;

		/// <summary>
		/// 取消栅栏：内部 CTS + 在途计数 + 全部完成信号。每次 OnInit 重建（新生命周期 = 新 Token）。
		/// OnDispose 时 Cancel，在途实体加载随之取消；框架重启前经 CancelAllAsync 等待取消清理完成。
		/// </summary>
		private CancellationBarrier m_barrier = new();

		/// <summary>
		/// 事件管理模块
		/// </summary>
		private EventModule m_eventModule;

		/// <summary>
		/// 资源管理模块
		/// </summary>
		private AssetModule m_assetModule;

		/// <summary>
		/// 对象池管理模块
		/// </summary>
		private ObjectPoolModule m_objectPoolModule;

		/// <summary>
		/// 实体对象根节点
		/// </summary>
		private Transform m_entityRoot;

		/// <summary>
		/// 获取实体信息。
		/// </summary>
		/// <param name="entityId">实体编号。</param>
		/// <returns>实体信息。</returns>
		private EntityInfo GetEntityInfo(int entityId) => m_entityDict.GetValueOrDefault(entityId);
	}
}

using System.IO;
using System.Threading;
using AOT.Framework.Core.Log;
using AOT.Framework.ModuleSetting.Runtime;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Save
{
	/// <summary>
	/// 存档模块：按存档键管理数据对象的读写，定时自动落盘，暂停与销毁时同步落盘兜底；
	/// 实现 ICancelAsync，重启前等待在途写盘结束，避免旧生命周期写盘回写到新存档。
	/// </summary>
	public sealed partial class SaveModule : ModuleBase, ICancelAsync
	{
		/// <summary>
		/// 存档服务。
		/// </summary>
		private SaveService m_service;

		/// <summary>
		/// 存档文件读写器。
		/// </summary>
		private SaveFileStore m_store;

		/// <summary>
		/// 是否启用自动保存。
		/// </summary>
		private bool m_enableAutoSave;

		/// <summary>
		/// 自动保存间隔（秒）。
		/// </summary>
		private float m_autoSaveInterval;

		/// <summary>
		/// 上一次自动保存时的真实时间。
		/// </summary>
		private float m_lastAutoSaveTime;

		/// <summary>
		/// 令牌签发器：每次 OnInit 重建（新生命周期 = 新 Token），OnDispose 取消在途自动落盘。
		/// </summary>
		private readonly CancellationTokenIssuer m_issuer = new();

		/// <summary>
		/// 排水用的存档服务快照：重启时序为「OnDispose → CancelAllAsync」，
		/// OnDispose 会把 m_service 置空，故在此保留一份供 CancelAsync 等待在途写盘结束后再同步落盘。
		/// </summary>
		private SaveService m_drainingService;

		/// <summary>
		/// 取消令牌。随模块销毁触发，在途自动落盘观察它并中止。
		/// </summary>
		public CancellationToken Token => m_issuer.Token;

		/// <summary>
		/// 初始化
		/// </summary>
		protected internal override void OnInit()
		{
			m_issuer.Recreate();

			var setting = GameSetting.Instance;
			m_enableAutoSave   = setting.EnableAutoSave;
			m_autoSaveInterval = setting.AutoSaveInterval;

			var rootPath = Path.Combine(Application.persistentDataPath, DIR_SAVE);
			m_store    = new SaveFileStore(rootPath, setting.EnableEncrypt, setting.EncryptKey);
			m_service  = new SaveService(m_store);
			m_drainingService = null; // 新一轮生命周期：清掉上一轮遗留的排水快照
			m_lastAutoSaveTime = Time.realtimeSinceStartup;

			FuLogger.LogInfo($"存档模块初始化完成: {rootPath}");
		}

		/// <summary>
		/// 帧更新：攒够自动保存间隔且有脏数据时异步落盘。
		/// </summary>
		/// <param name="deltaTime">帧间隔时间。</param>
		/// <param name="unscaledDeltaTime">无缩放的帧间隔时间。</param>
		protected internal override void OnUpdate(float deltaTime, float unscaledDeltaTime)
		{
			if (!m_enableAutoSave || m_autoSaveInterval <= 0f) return;
			if (m_service == null || m_service.DirtyCount == 0) return;

			var now = Time.realtimeSinceStartup;
			if (now - m_lastAutoSaveTime < m_autoSaveInterval) return;
			m_lastAutoSaveTime = now;
			m_service.FlushDirtyAsync(m_issuer.Token).Forget();
		}

		/// <summary>
		/// 取消在途自动落盘，等待其全部收尾后再同步落盘剩余脏数据。
		/// 由框架重启（ModuleManager.CancelAllAsync）在 OnDispose 之后调用，保证旧生命周期写盘不残留到新存档。
		/// 可重入、幂等；未经 OnDispose（m_drainingService 为空）时为空操作。
		/// </summary>
		public async UniTask CancelAsync()
		{
			m_issuer.Cancel();

			var service = m_drainingService;
			if (service != null)
				await service.WaitIdleAsync(CancellationToken.None);

			service?.SaveSyncAll();
			m_drainingService = null;
		}

		/// <summary>
		/// 应用暂停/恢复：进入后台时同步落盘所有脏数据。
		/// </summary>
		/// <param name="pauseStatus">true 表示进入后台/暂停，false 表示恢复。</param>
		protected internal override void OnApplicationPause(bool pauseStatus)
		{
			if (pauseStatus) m_service?.SaveSyncAll();
		}

		/// <summary>
		/// 释放：取消在途自动落盘，并同步落盘所有脏数据。
		/// </summary>
		protected internal override void OnDispose()
		{
			m_issuer.Cancel();

			// 重启时序为「OnDispose → CancelAllAsync」：先把服务快照留给 CancelAsync，
			// 供其 WaitIdleAsync 等待在途写盘结束后再同步落盘，避免旧写盘回写新存档。
			m_drainingService = m_service;

			m_service?.SaveSyncAll();
			m_service  = null;
			m_store    = null;
		}
	}
}

using System;
using System.Collections.Generic;
using System.Threading;
using AOT.Framework.Core.Log;
using Cysharp.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Save
{
	/// <summary>
	/// 存档服务：按存档键管理数据对象的读取、脏标记与同步/异步写盘。
	/// 写盘失败记录日志、不静默吞错；供数据共享的字典、脏集合与版本号用内部锁保护。
	/// </summary>
	public sealed partial class SaveService
	{
		/// <summary>
		/// 存档文件读写器。
		/// </summary>
		private readonly SaveFileStore m_store;

		/// <summary>
		/// 存档槽标识（可为空）。
		/// </summary>
		private readonly string m_slotId;

		/// <summary>
		/// 存档序列化器。
		/// </summary>
		private readonly ISaveSerializer m_serializer = new ProtobufSaveSerializer();

		/// <summary>
		/// 存档键到数据对象提供者的映射；键按序号比较，避免区域文化差异。
		/// </summary>
		private readonly Dictionary<string, Func<object>> m_providers = new(StringComparer.Ordinal);

		/// <summary>
		/// 存档键到「数据写回运行时」回调的映射：把编辑后的数据写回该键的运行时持有者；
		/// 回调返回 false 表示拒绝该数据。键按序号比较，避免区域文化差异。
		/// </summary>
		private readonly Dictionary<string, Func<object, bool>> m_applies = new(StringComparer.Ordinal);

		/// <summary>
		/// 待写盘的脏存档键集合；键按序号比较，避免区域文化差异。
		/// </summary>
		private readonly HashSet<string> m_dirtyKeys = new(StringComparer.Ordinal);

		/// <summary>
		/// 各存档键的脏版本号：每次 MarkDirty 自增，异步写盘成功后仅当版本未变才清除脏标记，
		/// 从而保留写盘期间产生的新改动；键按序号比较，避免区域文化差异。
		/// </summary>
		private readonly Dictionary<string, int> m_versions = new(StringComparer.Ordinal);

		/// <summary>
		/// 保护 m_providers、m_applies、m_dirtyKeys 与 m_versions 的互斥锁。
		/// </summary>
		private readonly object m_lock = new();

		/// <summary>
		/// 写盘提交锁：把「写盘序号比较 + 落盘」放在同一临界区，保证旧的异步写不会覆盖新的同步/异步写。
		/// </summary>
		private readonly object m_commitLock = new();

		/// <summary>
		/// 写盘序号分配计数：每次写盘（同步/异步）递增，序号越大表示数据快照越新。
		/// </summary>
		private long m_writeSequence;

		/// <summary>
		/// 各存档键最近一次成功落盘的写盘序号（键按序号比较）；同一键比它更旧的写盘到达提交点时直接跳过。
		/// </summary>
		private readonly Dictionary<string, long> m_lastCommittedSequences = new(StringComparer.Ordinal);

		/// <summary>
		/// 读取失败或从备份恢复后，记录该键是否禁止写入以及应拒绝的旧快照序号上限。仅在提交锁内访问。
		/// </summary>
		private readonly Dictionary<string, (bool blocked, long sequence)> m_writeGuards = new(StringComparer.Ordinal);

		/// <summary>
		/// 当前在途异步写盘数量：WaitIdleAsync 轮询至其归零，用于重启时等待旧生命周期写盘结束。
		/// </summary>
		private int m_inFlight;

		/// <summary>
		/// 构造存档服务。
		/// </summary>
		/// <param name="store">存档文件读写器。</param>
		/// <param name="slotId">存档槽标识（可为空）。</param>
		public SaveService(SaveFileStore store, string slotId = null)
		{
			m_store  = store;
			m_slotId = slotId;
		}

		/// <summary>
		/// 当前待写盘的脏存档键数量。
		/// </summary>
		public int DirtyCount
		{
			get
			{
				lock (m_lock)
					return m_dirtyKeys.Count;
			}
		}

		/// <summary>
		/// 读取并反序列化指定存档键的数据。
		/// 主档无法解析时尝试备份。存档损坏或无法安全隔离主档时，禁止覆盖原件，直到重新读取成功。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="status">读取结果状态。</param>
		/// <typeparam name="TDto">目标数据类型。</typeparam>
		/// <returns>反序列化得到的对象；读取或反序列化失败时为 null。</returns>
		public TDto Load<TDto>(string key, out ELoadStatus status) where TDto : class, new()
		{
			SaveFileStore.ValidateKey(key);

			TDto dto;
			string warning;
			lock (m_commitLock)
			{
				dto = ReadDto<TDto>(key, out status, out warning);

				// 重新读取成功也要挡住保护期间已经领号、尚未提交的旧快照。
				if (status == ELoadStatus.Corrupt || status == ELoadStatus.LoadedFromBackup)
					m_writeGuards[key] = (status == ELoadStatus.Corrupt, AllocateWriteSequence());
				else if (status == ELoadStatus.Loaded && m_writeGuards.TryGetValue(key, out var guard) && guard.blocked)
					m_writeGuards[key] = (false, AllocateWriteSequence());
			}

			if (warning != null) FuLogger.LogWarning($"存档 {key} {warning}");
			return dto;
		}

		/// <summary>
		/// 在提交锁内依次尝试主档和备份，确认备份可用后再隔离主档。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="status">读取结果状态。</param>
		/// <param name="warning">在锁外记录的读取异常原因。</param>
		/// <typeparam name="TDto">目标数据类型。</typeparam>
		/// <returns>可安全使用的数据，读取失败时为 null。</returns>
		private TDto ReadDto<TDto>(string key, out ELoadStatus status, out string warning) where TDto : class, new()
		{
			if (!m_store.ReadCandidate(key, m_slotId, out _, out var payload, out status))
			{
				warning = status == ELoadStatus.Corrupt ? "读取失败（主备均不可用或无法解密）" : null;
				return null;
			}

			var dto = Deserialize<TDto>(payload, out warning);
			if (status == ELoadStatus.Loaded)
			{
				if (dto != null) return dto;
				if (!m_store.TryReadBackup(key, m_slotId, out payload))
				{
					status  = ELoadStatus.Corrupt;
					warning = $"主档{warning}，备份不存在或无效";
					return null;
				}

				var reason = warning;
				dto        = Deserialize<TDto>(payload, out warning);
				if (dto != null) warning = $"主档{reason}，改用备份";
			}

			if (dto == null)
			{
				status  = ELoadStatus.Corrupt;
				warning = $"备份{warning}";
				return null;
			}

			if (!m_store.TryQuarantineMain(key, m_slotId))
			{
				status  = ELoadStatus.Corrupt;
				warning = "无法隔离主档，已禁止写入以保留备份";
				return null;
			}

			status = ELoadStatus.LoadedFromBackup;
			return dto;
		}

		/// <summary>
		/// 解析单份存档，仅将解析异常视为该份数据不可用。
		/// </summary>
		/// <param name="payload">存档内容。</param>
		/// <param name="warning">解析失败原因。</param>
		/// <typeparam name="TDto">目标数据类型。</typeparam>
		/// <returns>解析得到的数据，失败时为 null。</returns>
		private TDto Deserialize<TDto>(byte[] payload, out string warning) where TDto : class, new()
		{
			warning = null;
			try
			{
				return m_serializer.Deserialize<TDto>(payload);
			}
			catch (Exception e)
			{
				warning = $"反序列化失败（{e.GetType().Name}）";
				return null;
			}
		}

		/// <summary>
		/// 注册存档键对应的数据对象提供者，用于按脏标记统一写盘。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="provider">返回该键最新数据对象的提供者。</param>
		/// <param name="applyDto">可选的数据写回回调：把编辑后的数据写回运行时持有者（调试面板手动修改用）；返回 false 表示拒绝该数据。</param>
		public void Register(string key, Func<object> provider, Func<object, bool> applyDto = null)
		{
			SaveFileStore.ValidateKey(key);

			lock (m_lock)
			{
				m_providers[key] = provider;
				if (applyDto != null)
					m_applies[key] = applyDto;
				else
					m_applies.Remove(key);
			}
		}

		/// <summary>
		/// 注销存档键对应的提供者，并清除其脏标记。
		/// 调用方需在注销前完成必要落盘，注销后脏标记会被直接丢弃。
		/// </summary>
		/// <param name="key">存档键。</param>
		public void Unregister(string key)
		{
			lock (m_lock)
			{
				m_providers.Remove(key);
				m_applies.Remove(key);
				m_dirtyKeys.Remove(key);
			}
		}

		/// <summary>
		/// 标记存档键为脏（有新数据待写盘）。
		/// </summary>
		/// <param name="key">存档键。</param>
		public void MarkDirty(string key)
		{
			SaveFileStore.ValidateKey(key);

			lock (m_lock)
			{
				m_dirtyKeys.Add(key);
				m_versions.TryGetValue(key, out var version);
				m_versions[key] = version + 1;
			}
		}

		/// <summary>
		/// 取指定存档键当前的脏版本号（不存在时为 0）。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <returns>当前脏版本号。</returns>
		internal int GetVersion(string key)
		{
			lock (m_lock)
				return m_versions.TryGetValue(key, out var version) ? version : 0;
		}

		/// <summary>
		/// 仅当脏版本号仍是写盘开始时的版本时才清除脏标记；期间有新 MarkDirty（版本已变）则保留。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="version">本次写盘开始时捕获的版本号。</param>
		internal void ClearDirtyIfVersion(string key, int version)
		{
			lock (m_lock)
			{
				if (m_versions.TryGetValue(key, out var current) && current != version) return;
				m_dirtyKeys.Remove(key);
			}
		}

		/// <summary>
		/// 取得当前脏存档键的快照，供遍历写盘时使用。
		/// </summary>
		/// <returns>脏存档键数组。</returns>
		public string[] SnapshotDirty()
		{
			lock (m_lock)
			{
				var keys = new string[m_dirtyKeys.Count];
				m_dirtyKeys.CopyTo(keys);
				return keys;
			}
		}

		/// <summary>
		/// 通过已注册的提供者构建指定存档键的数据对象。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="dto">成功时输出数据对象。</param>
		/// <returns>是否成功构建出数据对象。</returns>
		public bool TryBuildDto(string key, out object dto)
		{
			Func<object> provider;
			lock (m_lock)
			{
				if (!m_providers.TryGetValue(key, out provider))
				{
					dto = null;
					return false;
				}
			}

			// 在锁外调用提供者：避免其内部回调注册/标记时持锁重入
			dto = provider();
			return dto != null;
		}

		/// <summary>
		/// 把一份已编辑的数据写回该存档键对应的运行时持有者；写回逻辑由注册时提供的回调决定。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="dto">已编辑的数据对象。</param>
		/// <returns>该键存在写回回调且回调接受数据时为 true；无回调或回调拒绝时为 false。</returns>
		public bool TryApplyDto(string key, object dto)
		{
			if (dto == null) return false;

			Func<object, bool> apply;
			lock (m_lock)
			{
				if (!m_applies.TryGetValue(key, out apply)) return false;
			}

			// 锁外调用回调，与 TryBuildDto 同约定：避免回调内部再 Register/MarkDirty 时持锁重入
			return apply(dto);
		}

		/// <summary>
		/// 序列化并同步写盘指定存档键的数据；成功后清除其脏标记。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="dto">待写盘的数据对象。</param>
		/// <returns>是否写盘成功。</returns>
		public bool SaveSync(string key, object dto)
		{
			SaveFileStore.ValidateKey(key);

			if (dto == null)
				return false;

			var sequence = AllocateWriteSequence();
			try
			{
				var payload = m_serializer.Serialize(dto);
				if (!CommitPayload(sequence, key, payload))
				{
					FuLogger.LogWarning($"存档 {key} 同步写盘失败");
					return false;
				}

				lock (m_lock)
					m_dirtyKeys.Remove(key);
				return true;
			}
			catch (Exception e)
			{
				FuLogger.LogError($"存档 {key} 同步写盘异常: {e.Message}");
				return false;
			}
		}

		/// <summary>
		/// 把所有脏存档键逐个构建数据并写盘；单个键失败不阻断其它键。
		/// </summary>
		public void SaveSyncAll()
		{
			var keys = SnapshotDirty();
			foreach (var key in keys)
			{
				try
				{
					if (!TryBuildDto(key, out var dto))
						continue;

					SaveSync(key, dto);
				}
				catch (Exception e)
				{
					// 单个键失败不阻断其它键的写盘，但要记录，避免静默丢数据
					FuLogger.LogError($"存档 {key} 同步写盘异常: {e.Message}");
				}
			}
		}

		/// <summary>
		/// 等待当前所有在途异步写盘结束（在途计数归零）。供重启前排水，避免旧生命周期把写盘结果回写到新存档。
		/// </summary>
		/// <param name="token">取消令牌；传 CancellationToken.None 表示一直等到全部写完。</param>
		/// <returns>等待任务。</returns>
		public async UniTask WaitIdleAsync(CancellationToken token)
		{
			while (Volatile.Read(ref m_inFlight) > 0)
			{
				token.ThrowIfCancellationRequested();
				await UniTask.DelayFrame(1, cancellationToken: token);
			}
		}

		/// <summary>
		/// 分配一个新的写盘序号。
		/// </summary>
		/// <returns>递增后的写盘序号。</returns>
		private long AllocateWriteSequence() => Interlocked.Increment(ref m_writeSequence);

		/// <summary>
		/// 在提交锁内比较序号并落盘：已有更新的数据成功落盘时跳过本次旧快照，避免旧写覆盖新写。
		/// </summary>
		/// <param name="sequence">本次写盘序号。</param>
		/// <param name="key">存档键。</param>
		/// <param name="payload">本次写盘载荷。</param>
		/// <returns>写盘成功或已被更新写盘取代时为 true；保护拒写或写盘失败时为 false。</returns>
		private bool CommitPayload(long sequence, string key, byte[] payload)
		{
			lock (m_commitLock)
			{
				if (m_writeGuards.TryGetValue(key, out var guard) && (guard.blocked || sequence <= guard.sequence)) return false;
				if (m_lastCommittedSequences.TryGetValue(key, out var lastCommitted) && sequence <= lastCommitted) return true;

				var ok                                = m_store.Write(key, m_slotId, payload);
				if (ok) m_lastCommittedSequences[key] = sequence;
				return ok;
			}
		}
	}
}

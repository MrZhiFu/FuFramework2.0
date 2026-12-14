using System;
using System.Threading;
using AOT.Framework.Core.Log;
using Cysharp.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Save
{
	public sealed partial class SaveService
	{
		/// <summary>
		/// 是否正在批量落盘。
		/// </summary>
		private bool m_flushing;

		/// <summary>
		/// 异步保存单个键。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="dto">待写盘的数据对象。</param>
		/// <param name="token">取消令牌。</param>
		/// <returns>写盘任务。</returns>
		public UniTask SaveAsync(string key, object dto, CancellationToken token)
		{
			if (dto == null)
				return UniTask.CompletedTask;

			return SaveCoreAsync(key, dto, token);
		}

		/// <summary>
		/// 把当前所有脏键逐个落盘。
		/// </summary>
		/// <param name="token">取消令牌。</param>
		/// <returns>批量写盘任务。</returns>
		public async UniTask FlushDirtyAsync(CancellationToken token)
		{
			if (m_flushing)
				return;

			m_flushing = true;
			try
			{
				var keys = SnapshotDirty();
				for (var i = 0; i < keys.Length; i++)
				{
					try
					{
						if (!TryBuildDto(keys[i], out var dto))
							continue;

						await SaveCoreAsync(keys[i], dto, token);
					}
					catch (OperationCanceledException)
					{
						return;
					}
					catch (Exception e)
					{
						// 单个键失败不阻断其它键，但要记录（续体在主线程，可安全用 FuLogger）
						FuLogger.LogError($"存档 {keys[i]} 异步写盘失败: {e.Message}");
					}
				}
			}
			finally
			{
				m_flushing = false;
			}
		}

		/// <summary>
		/// 在线程池序列化并写盘指定数据，成功后清除其脏标记。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="dto">待写盘的数据对象。</param>
		/// <param name="token">取消令牌。</param>
		/// <returns>写盘任务。</returns>
		private async UniTask SaveCoreAsync(string key, object dto, CancellationToken token)
		{
			// 写盘前先记下版本号：写期间若有新 MarkDirty 使版本变化，写完不清脏标记，保留新改动
			var version    = GetVersion(key);
			var sequence   = AllocateWriteSequence();
			var serializer = m_serializer;

			Interlocked.Increment(ref m_inFlight);
			try
			{
				var ok = await UniTask.RunOnThreadPool(() =>
				{
					var payload = serializer.Serialize(dto);
					return CommitPayload(sequence, key, payload);
				}, cancellationToken: token);

				if (!ok)
				{
					FuLogger.LogWarning($"存档 {key} 异步写盘失败");
					return;
				}

				ClearDirtyIfVersion(key, version);
			}
			finally
			{
				Interlocked.Decrement(ref m_inFlight);
			}
		}
	}
}

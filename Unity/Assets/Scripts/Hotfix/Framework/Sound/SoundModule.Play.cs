using System;
using System.Collections.Generic;
using YooAsset;
using UnityEngine;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.Entity;
using AOT.Framework.Core.Log;
using UtilityAOT = AOT.Framework.Core.Utility.UtilityAOT;

namespace Hotfix.Framework.Sound
{
	/// <summary>
	/// 声音管理模块——播放分部：播放参数创建/回收、播放编排、加载成功回调与加载状态查询。
	/// </summary>
	public sealed partial class SoundModule
	{
		#region 声音Get方法

		/// <summary>
		/// 获取所有正在加载声音的序列编号。
		/// </summary>
		/// <returns>所有正在加载声音的序列编号。</returns>
		public int[] GetAllLoadingSoundSerialIds() => m_loadingSoundList.ToArray();

		/// <summary>
		/// 获取所有正在加载声音的序列编号。
		/// </summary>
		/// <param name="results">所有正在加载声音的序列编号。</param>
		public void GetAllLoadingSoundSerialIds(List<int> results)
		{
			results.NotNull(nameof(results));
			results.Clear();
			results.AddRange(m_loadingSoundList);
		}

		/// <summary>
		/// 是否正在加载声音。
		/// </summary>
		/// <param name="serialId">声音序列编号。</param>
		/// <returns>是否正在加载声音。</returns>
		public bool IsLoadingSound(int serialId) => m_loadingSoundList.Contains(serialId);

		#endregion

		#region 播放声音

		/// <summary>
		/// 创建并登记一个所有权归模块的 3D 播放参数（模块负责其在播放结束/失败后的回收）。
		/// </summary>
		private SoundParams3D CreateOwnedSoundParams3D(Entity.Entity bindingEntity, Vector3 worldPosition)
		{
			var soundParams3D = SoundParams3D.Create(bindingEntity, worldPosition);
			m_ownedSoundParams3D.Add(soundParams3D);
			return soundParams3D;
		}

		/// <summary>
		/// 回收模块内部创建的播放参数；调用方传入的参数不回收（所有权归调用方）。
		/// </summary>
		private void RecycleSoundParams(SoundParams soundParams)
		{
			if (soundParams is null) return;
			if (!m_ownedSoundParams.Remove(soundParams)) return; // 非模块创建：所有权归调用方，不回收
			ReferencePool.Recycle(soundParams);
		}

		/// <summary>
		/// 回收模块内部创建的 3D 播放参数；调用方传入的参数不回收（所有权归调用方）。
		/// </summary>
		private void RecycleSoundParams3D(SoundParams3D soundParams3D)
		{
			if (soundParams3D is null) return;
			if (!m_ownedSoundParams3D.Remove(soundParams3D)) return; // 非模块创建：所有权归调用方，不回收
			ReferencePool.Recycle(soundParams3D);
		}

		/// <summary>
		/// 播放声音(在指定3D位置播放)
		/// </summary>
		/// <param name="soundAssetName">声音资源名称。</param>
		/// <param name="groupName">声音组名称。</param>
		/// <param name="worldPosition">声音所在的世界坐标。</param>
		/// <param name="extension">声音资源扩展名。</param>
		/// <param name="serialId">序列编号(如果不传入使用默认时，会自动自增后分配一个序列Id)</param>
		/// <param name="soundParams">播放时的声音参数。<b>所有权契约：调用方传入的 SoundParams 所有权归调用方，模块不回收，调用方需自行管理（复用/归还）；传 null 时由模块内部创建并在播放结束/失败后回收。</b></param>
		/// <param name="userData">用户自定义数据。</param>
		/// <param name="onPlayEnd">播放结束回调。</param>
		/// <returns>声音的序列编号。</returns>
		public UniTask<int> PlaySound3DPosAsync(string soundAssetName, string groupName, Vector3 worldPosition, string extension = ".mp3", int serialId = -1,
												SoundParams soundParams = null, object userData = null, Action onPlayEnd = null)
		{
			var soundParams3D = CreateOwnedSoundParams3D(null, worldPosition);
			return PlaySoundAsync(soundAssetName, groupName, extension, serialId, soundParams, soundParams3D, userData, onPlayEnd);
		}

		/// <summary>
		/// 播放声音(绑定一个实体)
		/// </summary>
		/// <param name="soundAssetName">声音资源名称。</param>
		/// <param name="groupName">声音组名称。</param>
		/// <param name="bindingEntity">声音绑定的实体。</param>
		/// <param name="soundParams">播放时的声音参数。<b>所有权契约：调用方传入的 SoundParams 所有权归调用方，模块不回收，调用方需自行管理（复用/归还）；传 null 时由模块内部创建并在播放结束/失败后回收。</b></param>
		/// <param name="userData">用户自定义数据。</param>
		/// <param name="extension">声音资源扩展名。</param>
		/// <param name="serialId">序列编号(如果不传入使用默认时，会自动自增后分配一个序列Id)</param>
		/// <param name="onPlayEnd">播放结束回调。</param>
		/// <returns>声音的序列编号。</returns>
		public async UniTask<int> PlaySoundToEntityAsync(string soundAssetName, string groupName, Entity.Entity bindingEntity, string extension = ".mp3", int serialId = -1,
														 SoundParams soundParams = null, object userData = null, Action onPlayEnd = null)
		{
			var soundParams3D = CreateOwnedSoundParams3D(bindingEntity, Vector3.zero);
			return await PlaySoundAsync(soundAssetName, groupName, extension, serialId, soundParams, soundParams3D, userData, onPlayEnd);
		}

		/// <summary>
		/// 播放声音。
		/// </summary>
		/// <param name="soundAssetName">声音资源名称。</param>
		/// <param name="groupName">声音组名称。</param>
		/// <param name="extension">声音资源扩展名。</param>
		/// <param name="soundParams">
		/// 播放时的声音参数。<b>所有权契约：调用方传入的 SoundParams 所有权归调用方，模块不回收（调用方自行复用或归还）；
		/// 传 null 时由模块内部创建，播放结束/失败/异常后由模块负责回收。</b>
		/// </param>
		/// <param name="soundParams3D">
		/// 播放时的3D声音参数。<b>所有权契约：调用方传入的 SoundParams3D 所有权归调用方，模块不回收；
		/// 经 PlaySound3DPosAsync / PlaySoundToEntityAsync 传入的由模块内部创建，播放结束/失败/异常后由模块负责回收。</b>
		/// </param>
		/// <param name="userData">用户自定义数据。</param>
		/// <param name="serialId">序列编号(如果不传入使用默认时，会自动自增后分配一个序列Id)</param>
		/// <param name="onPlayEnd">播放结束回调。</param>
		/// <returns>声音的序列编号。</returns>
		public async UniTask<int> PlaySoundAsync(string soundAssetName, string groupName, string extension = ".mp3", int serialId = -1, SoundParams soundParams = null,
												 SoundParams3D soundParams3D = null, object userData = null, Action onPlayEnd = null)
		{
			// 登记在途（含取消清理）：CancelAllAsync → CancelAsync 会等待本次 PlaySound 完全结束（含 await 恢复后的
			// catch 分支回收播放参数）才返回，否则 CancelAsync 因在途计数恒为 0 立即返回，下帧恢复的 catch
			// 会撞上「所有权集合已被 OnDispose 清空」而对 RecycleSoundParams/3D 提前 return，参数永不回池。
			using (m_barrier.Register())
			{
				// 从「解析路径 / 创建并登记参数 / 校验声音组」到「加载资源、交接给代理」的整段都纳入 try：
				// GetSoundPath、SoundParams.Create（已登记进 m_ownedSoundParams）、GetSoundGroup（groupName 为空会抛）
				// 任一处抛出，若不回收已 Acquire 并登记的参数对象，这些参数将永远不会归还引用池。
				AssetHandle assetOperationHandle = null;
				PlaySoundInfo playSoundInfo      = null;
				var newSerialId                  = -1;

				try
				{
					var soundAssetPath = UtilityAOT.AssetPath.GetSoundPath(soundAssetName, extension);

					// 仅在模块内部创建时才登记所有权（调用方传入的参数归调用方，模块不回收）
					if (soundParams is null)
					{
						soundParams = SoundParams.Create();
						m_ownedSoundParams.Add(soundParams);
					}

					if (serialId >= 0)
						newSerialId = serialId;
					else
						newSerialId = ++m_serial;

					object errorMessage = null;
					EPlaySoundErrorCode? errorCode    = null;

					// 检查声音组是否存在
					var soundGroup = GetSoundGroup(groupName);
					if (!soundGroup)
					{
						errorCode    = EPlaySoundErrorCode.SoundGroupNotExist;
						errorMessage = $"[SoundModule] 播放声音 '{soundAssetPath}' 失败, 声音组 '{groupName}' 不存在!";
					}
					else if (soundGroup.SoundAgentCount <= 0)
					{
						errorCode    = EPlaySoundErrorCode.SoundGroupHasNoAgent;
						errorMessage = $"[SoundModule]  播放声音 '{soundAssetPath}' 失败, 声音组 '{groupName}' 没有声音播放代理!";
					}

					if (errorCode.HasValue)
					{
						FuLogger.LogError(errorMessage);
						var failureEventArgs = PlaySoundFailureEventArgs.Create(newSerialId, soundAssetPath, groupName, errorCode.Value);
						m_eventModule.Broadcast(failureEventArgs);
						// 播放未发起，回收模块内部创建的参数对象（调用方传入的不回收），避免泄漏
						RecycleSoundParams(soundParams);
						RecycleSoundParams3D(soundParams3D);
						return newSerialId;
					}

					m_loadingSoundList.Add(newSerialId);

					// 加载声音资源（await 已保证句柄完成，直接同步处理，避免 Completed 闭包分配）
					assetOperationHandle = await m_assetModule.LoadAssetAsync<AudioClip>(soundAssetPath, m_barrier.Token);
					m_barrier.Token.ThrowIfCancellationRequested(); // SoundModule 自身销毁（重启）：中止在途音频加载，由 catch 清理句柄
					var assetObject      = assetOperationHandle.GetAssetObject<AudioClip>();
					// 句柄随 PlaySoundInfo 流转到 SoundAgent，播放结束时由 SoundAgent.Reset 释放；
					// 中途被丢弃/播放失败时由 LoadAssetSuccessCallback 或 SoundGroup.PlaySound 释放
					playSoundInfo = PlaySoundInfo.Create(newSerialId, soundAssetPath, assetObject, assetOperationHandle, soundGroup, soundParams, soundParams3D, userData, onPlayEnd);
					LoadAssetSuccessCallback(playSoundInfo);
					return newSerialId;
				}
				catch
				{
					// 异常（路径/参数创建/声音组校验/包未就绪/自身销毁取消等）：清理 loading/待释放状态，允许重试
					m_loadingSoundList.Remove(newSerialId);
					m_loadingToReleaseSet.Remove(newSerialId);
					// 仅当参数尚未交接给 LoadAssetSuccessCallback（playSoundInfo 为 null）时才在此回收参数并释放句柄；
					// playSoundInfo 非空即表示已交接给回调，回调内部已保证（含 PlaySound 抛出的交接失败分支）
					// 自行释放句柄并回收全部池对象，此处再回收会双重回收。
					if (playSoundInfo == null)
					{
						assetOperationHandle?.Release();
						RecycleSoundParams(soundParams);
						RecycleSoundParams3D(soundParams3D);
					}

					throw;
				}
			}
		}

		#endregion

		/// <summary>
		/// 加载声音资源成功回调。
		/// </summary>
		/// <param name="playSoundInfo">播放时的声音信息。</param>
		private void LoadAssetSuccessCallback(PlaySoundInfo playSoundInfo)
		{
			if (playSoundInfo is null)
			{
				FuLogger.LogError("要播放的声音信息为空，已忽略本次播放");
				return;
			}

			// 如果正在加载但是又被标记为要释放的声音，则释放资源后和释放播放参数信息对象直接返回
			if (m_loadingToReleaseSet.Contains(playSoundInfo.SerialId))
			{
				m_loadingToReleaseSet.Remove(playSoundInfo.SerialId);
				m_loadingSoundList.Remove(playSoundInfo.SerialId); // 停止加载的声音也从加载列表移除，避免 IsLoadingSound 恒 true
				RecycleSoundParams(playSoundInfo.SoundParams);
				RecycleSoundParams3D(playSoundInfo.SoundParams3D);

				playSoundInfo.SoundAssetHandle?.Release(); // 加载中被丢弃，句柄未上代理，释放之
				m_assetModule.UnloadAsset(playSoundInfo.SoundAssetPath);
				ReferencePool.Recycle(playSoundInfo);
				return;
			}

			m_loadingSoundList.Remove(playSoundInfo.SerialId);

			// 使用声音播放代理播放声音。
			// 以「是否真正交接给代理」为唯一所有权标志：PlaySound 正常返回即完成交接
			// （成功由代理持有资源句柄，失败分支内部已释放句柄并下面各自清理池对象）；
			// 若 PlaySound 抛出则视为未交接，由 finally 统一回收 Params/Params3D/PlaySoundInfo 并释放句柄，
			// 否则异常经外层 catch 逃逸（那里以 playSoundInfo != null 判定"已交接"而跳过清理）→ 4 类池对象/句柄全泄漏。
			SoundAgent soundAgent = null;
			EPlaySoundErrorCode? errorCode = null;
			var handedOver = false;
			try
			{
				soundAgent = playSoundInfo.SoundGroup.PlaySound(playSoundInfo, out errorCode);
				handedOver = true;
			}
			catch
			{
				// 交接未完成：释放尚未被代理接管的句柄与资源，池对象回收交由 finally 统一处理
				m_loadingToReleaseSet.Remove(playSoundInfo.SerialId);
				playSoundInfo.SoundAssetHandle?.Release();
				m_assetModule.UnloadAsset(playSoundInfo.SoundAssetPath);
				throw;
			}
			finally
			{
				if (!handedOver)
				{
					RecycleSoundParams(playSoundInfo.SoundParams);
					RecycleSoundParams3D(playSoundInfo.SoundParams3D);
					ReferencePool.Recycle(playSoundInfo);
				}
			}

			// 播放声音成功--派发成功事件, 释放播放参数信息对象
			if (soundAgent)
			{
				// LogInfo、SetBindingEntity / SetWorldPosition（访问已销毁的实体或组件时可能抛异常）与 Broadcast
				// 一并纳入同一 try/finally：任一环节抛出都能回收 3 个池对象，避免异常路径泄漏。
				// 此分支意味着 PlaySound 已正常返回即「已交接给代理」（上层 finally 因 handedOver=true 未回收），
				// 故此处是本分支内唯一的回收点，恰好回收一次，不存在二次回收。
				try
				{
					FuLogger.LogInfo($"播放声音 '{playSoundInfo.SoundAssetPath}' 成功, 声音组 '{playSoundInfo.SoundGroup.Name}'");
					if (playSoundInfo.SoundParams3D != null)
					{
						// 播放3D声音设置，如果绑定了实体，则设置的绑定实体，否则设置世界坐标
						if (playSoundInfo.SoundParams3D.BindingEntity)
							soundAgent.SetBindingEntity(playSoundInfo.SoundParams3D.BindingEntity);
						else
							soundAgent.SetWorldPosition(playSoundInfo.SoundParams3D.WorldPosition);
					}

					var successEventArgs = PlaySoundSuccessEventArgs.Create(playSoundInfo.SerialId, playSoundInfo.SoundAssetPath, playSoundInfo.UserData);
					m_eventModule.Broadcast(successEventArgs);
				}
				finally
				{
					// 无论设置绑定/世界坐标或事件订阅者是否抛异常，都回收播放参数池对象（否则异常时每次泄漏 3 个池对象）
					RecycleSoundParams(playSoundInfo.SoundParams);
					RecycleSoundParams3D(playSoundInfo.SoundParams3D);
					ReferencePool.Recycle(playSoundInfo);
				}
				return;
			}

			// 播放声音失败--释放声音资源
			m_loadingToReleaseSet.Remove(playSoundInfo.SerialId);
			m_assetModule.UnloadAsset(playSoundInfo.SoundAssetPath);

			var errorCodeValue = EPlaySoundErrorCode.Unknown;
			if (errorCode != null)
				errorCodeValue = errorCode.Value;

			var errorMessage = $"[SoundModule]播放声音 '{playSoundInfo.SoundAssetPath}' 失败, 声音组 '{playSoundInfo.SoundGroup.Name}', 错误类型 '{errorCodeValue}'.";
			if (errorCodeValue == EPlaySoundErrorCode.IgnoredBecauseLowPriority)
			{
				FuLogger.LogInfo(errorMessage);

				// 与其他失败分支一致，释放播放相关信息（否则低优先级声音每次泄漏 3 个池对象）
				RecycleSoundParams(playSoundInfo.SoundParams);
				RecycleSoundParams3D(playSoundInfo.SoundParams3D);
				ReferencePool.Recycle(playSoundInfo);
				return;
			}

			FuLogger.LogError(errorMessage);

			// 派发播放失败事件（与 IgnoredBecauseLowPriority 分支一致：仅事件上报，不向调用方抛异常，
			// 统一"播放失败通过 PlaySoundFailureEventArgs 通知"契约，避免裸 await 调用方产生未处理异步异常）
			try
			{
				var failureEventArgs = PlaySoundFailureEventArgs.Create(playSoundInfo.SerialId, playSoundInfo.SoundAssetPath, playSoundInfo.SoundGroup.Name, errorCodeValue);
				m_eventModule.Broadcast(failureEventArgs);
			}
			finally
			{
				// 无论事件订阅者是否抛异常，都回收播放参数池对象（否则回调异常时每次泄漏 3 个池对象）
				RecycleSoundParams(playSoundInfo.SoundParams);
				RecycleSoundParams3D(playSoundInfo.SoundParams3D);
				ReferencePool.Recycle(playSoundInfo);
			}
		}
	}
}

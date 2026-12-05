using System;
using System.Threading;
using YooAsset;
using UnityEngine;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using Object = UnityEngine.Object;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Entity
{
	/// <summary>
	/// 实体管理模块显示流程：资源加载回调、实体显示与异步显示接口。
	/// </summary>
	public sealed partial class EntityModule
	{
		#region 事件处理

		/// <summary>
		/// 加载实体资源成功回调。
		/// </summary>
		/// <param name="tcs">显示实体的Task。</param>
		/// <param name="entityAssetName">实体资源名称。</param>
		/// <param name="entityAssetHandle">实体资源句柄。</param>
		/// <param name="progress">加载进度。</param>
		/// <param name="showEntityInfo">显示时的实体信息。</param>
		/// <exception cref="InvalidOperationException"></exception>
		private void LoadAssetSuccessCallback(UniTaskCompletionSource<Entity> tcs, string entityAssetName, object entityAssetHandle, float progress, ShowEntityInfo showEntityInfo)
		{
			if (showEntityInfo is null)
			{
				// tcs 已 faulted：统一由 await tcs.Task 抛出，不在此 throw（避免从 Completed 同步回调逃逸造成双通道）
				tcs.TrySetException(new InvalidOperationException("[EntityModule]加载实体资源成功, 但是显示时的实体信息为空."));
				return;
			}

			// 如果实体已经在加载中，则释放资源并忽略
			if (m_loadingToReleaseSet.Contains(showEntityInfo.SerialId))
			{
				m_loadingToReleaseSet.Remove(showEntityInfo.SerialId);
				ReferencePool.Recycle(showEntityInfo);
				m_entityHelper.ReleaseEntity(entityAssetHandle, null);
				// 完成 tcs，避免 ShowEntityAsync 的 await 永久挂起
				tcs.TrySetException(new InvalidOperationException($"[EntityModule]实体 '{entityAssetName}' 加载中已被隐藏，取消显示。"));
				return;
			}

			// 从正在加载中的实体字典中移除
			m_loadingEntityDict.Remove(showEntityInfo.EntityId);

			// 实例化实体
			var entityGo = m_entityHelper.InstantiateEntity(entityAssetHandle);
			if (entityGo == null)
			{
				// 资源不是 GameObject 或句柄无效：释放句柄、回收信息、完成 tcs，避免句柄/池对象泄漏与 await 挂起
				m_entityHelper.ReleaseEntity(entityAssetHandle, null);
				ReferencePool.Recycle(showEntityInfo);
				tcs.TrySetException(new InvalidOperationException($"[EntityModule]实体 '{entityAssetName}' 资源不是 GameObject，无法实例化。"));
				return;
			}

			var entityObject = EntityObject.Create(entityAssetName, entityAssetHandle, entityGo, m_entityHelper);

			// 注册失败时 ObjectPool.Register 会抛异常（目标真实对象已被 Unity 销毁的假 null、目标重复注册等），
			// 而本回调由 YooAsset 的 Completed 同步调用：异常若逃逸会中断回调，tcs 永不完成（await 永久挂起）、
			// showEntityInfo 泄漏，故此处兜底置异常并回收信息（与上方各失败分支风格一致）。
			// 注意：死目标分支在 Register 内部已由 RemoveDeadObject 完成 OnDispose（释放实体句柄）与引用池回收，
			// 此处不可再对 entityObject 调 RecycleEntityObject（该目标已解除登记，重复回收会抛“找不到目标对象”）。
			try
			{
				showEntityInfo.EntityGroup.RegisterEntityObject(entityObject, true);
			}
			catch (Exception e)
			{
				ReferencePool.Recycle(showEntityInfo);
				tcs.TrySetException(e);
				return;
			}

			// 实体资源已经加载完成，开始显示实体
			var showEntityInfoEx = showEntityInfo.UserData as ShowEntityInfoEx;
			try
			{
				InternalShowEntity(tcs, showEntityInfo.EntityId, entityAssetName, showEntityInfo.EntityGroup, entityObject.Target, true, progress, showEntityInfoEx);
			}
			catch (Exception exception)
			{
				// 显示失败：若实体未登记（创建实体失败等），回收已注册的实例对象，避免占用对象池槽位；并确保 tcs 完成、释放 showEntityInfo
				if (!HasEntity(showEntityInfo.EntityId))
					showEntityInfo.EntityGroup.RecycleEntityObject(entityObject);

				ReferencePool.Recycle(showEntityInfo);
				tcs.TrySetException(exception);
				return;
			}

			ReferencePool.Recycle(showEntityInfo);
		}

		/// <summary>
		/// 加载实体资源失败回调。
		/// </summary>
		/// <param name="tcs">显示实体的Task。</param>
		/// <param name="entityAssetName">实体资源名称。</param>
		/// <param name="status">加载资源状态。</param>
		/// <param name="errorMessage">错误信息。</param>
		/// <param name="userData">用户自定义数据。</param>
		private void LoadAssetFailureCallback(UniTaskCompletionSource<Entity> tcs, string entityAssetName, EOperationStatus status, string errorMessage, object userData)
		{
			var showEntityInfo = (ShowEntityInfo)userData;

			Exception exception;
			if (showEntityInfo is null)
			{
				// tcs 已 faulted：统一由 await tcs.Task 抛出，不在此 throw（避免从 Completed 同步回调逃逸造成双通道）
				tcs.TrySetException(new InvalidOperationException("[EntityModule]加载实体资源失败, 显示时的实体信息为空."));
				return;
			}

			if (m_loadingToReleaseSet.Contains(showEntityInfo.SerialId))
			{
				m_loadingToReleaseSet.Remove(showEntityInfo.SerialId);
				// 释放 showEntityInfo（其 Clear 会连带释放 UserData 承载的 ShowEntityInfoEx）
				ReferencePool.Recycle(showEntityInfo);
				// 完成 tcs，避免 ShowEntityAsync 的 await 永久挂起
				tcs.TrySetException(new InvalidOperationException($"[EntityModule]实体 '{entityAssetName}' 加载失败且加载中已被隐藏。"));
				return;
			}

			m_loadingEntityDict.Remove(showEntityInfo.EntityId);
			exception = new InvalidOperationException($"[EntityModule]加载实体资源失败, 实体资源名称 '{entityAssetName}', 加载状态 '{status}', 错误信息 '{errorMessage}'.");

			// 发送显示实体失败事件（事件参数期望 ShowEntityInfoEx，取 UserData 中的）
			var showEntityInfoEx           = showEntityInfo.UserData as ShowEntityInfoEx;
			var showEntityFailureEventArgs = ShowEntityFailureEventArgs.Create(showEntityInfo.EntityId, entityAssetName, showEntityInfo.EntityGroup.Name, exception.ToString(), showEntityInfoEx);
			m_eventModule.Broadcast(showEntityFailureEventArgs);

			// 释放 showEntityInfo（其 Clear 会连带释放 UserData 承载的 ShowEntityInfoEx）
			ReferencePool.Recycle(showEntityInfo);

			tcs.TrySetException(exception); // 统一由 await tcs.Task 抛出，不再 throw（避免从 Completed 同步回调逃逸）
		}

		#endregion

		#region 显示实体

		/// <summary>
		/// 显示实体。
		/// </summary>
		/// <param name="entityId">实体编号。</param>
		/// <param name="entityAssetName">实体资源名称。</param>
		/// <param name="entityGroupName">实体组名称。</param>
		/// <param name="token">取消令牌。</param>
		/// <typeparam name="T">实体逻辑类型。</typeparam>
		public UniTask<Entity> ShowEntityAsync<T>(int entityId, string entityAssetName, string entityGroupName, CancellationToken token) where T : EntityLogic
		{
			return ShowEntityAsync(entityId, typeof(T), entityAssetName, entityGroupName, token);
		}

		/// <summary>
		/// 显示实体。
		/// </summary>
		/// <param name="entityId">实体编号。</param>
		/// <param name="entityLogicType">实体逻辑类型。</param>
		/// <param name="entityAssetName">实体资源名称。</param>
		/// <param name="entityGroupName">实体组名称。</param>
		/// <param name="token">取消令牌。</param>
		/// <param name="userData">用户自定义数据。</param>
		public async UniTask<Entity> ShowEntityAsync(int entityId, Type entityLogicType, string entityAssetName, string entityGroupName, CancellationToken token, object userData = null)
		{
			if (m_entityHelper is null) throw new InvalidOperationException("[EntityModule] 显示实体失败, 请先设置实体辅助器.");
			if (string.IsNullOrEmpty(entityAssetName)) throw new InvalidOperationException("[EntityModule] 显示实体失败, 实体资源名称不能为空.");
			if (string.IsNullOrEmpty(entityGroupName)) throw new InvalidOperationException($"[EntityModule] 显示实体{entityAssetName}失败, 实体组名称不能为空.");
			if (HasEntity(entityId)) throw new InvalidOperationException($"[EntityModule] 显示实体{entityAssetName}失败, 实体已存在.");
			if (IsLoadingEntity(entityId)) throw new InvalidOperationException($"[EntityModule] 显示实体{entityAssetName}失败, 实体已在加载中.");

			var entityGroup = GetEntityGroup(entityGroupName);
			if (entityGroup is null) throw new InvalidOperationException($"[EntityModule] 显示实体{entityAssetName}失败, 实体组 '{entityGroupName}' 不存在.");

			// 创建一个加载实体资源的任务，先从对象池获取实体，没有才从资源加载
			var tcs       = new UniTaskCompletionSource<Entity>();
			var entityObj = entityGroup.SpawnEntityObject(entityAssetName);

			// 实体额外信息
			var showEntityInfoEx = ShowEntityInfoEx.Create(entityLogicType, userData);

			if (entityObj is null)
			{
				var serialId = ++m_serial;
				m_loadingEntityDict.Add(entityId, serialId);

				var capturedToken = m_barrier.Token; // 发起时捕获生命周期 Token：重启后旧任务据此识别并拒绝写回新生命周期
				// 仅包裹 LoadAssetAsync 的同步抛异常（包未就绪等）：此时 showEntityInfoEx 尚未交给回调，需回收并清理 loading 状态（否则 IsLoadingEntity 恒 true）
				AssetHandle assetOperationHandle;
				try
				{
					assetOperationHandle = await m_assetModule.LoadAssetAsync<Object>(entityAssetName, token);
				}
				catch
				{
					m_loadingEntityDict.Remove(entityId);
					m_loadingToReleaseSet.Remove(serialId);
					ReferencePool.Recycle(showEntityInfoEx);
					throw;
				}

				// 订阅完成回调：回调内部已接管并连带回收 showEntityInfoEx（ShowEntityInfo.Clear → UserData）；
				// 若回调抛异常或 tcs 完成异常，直接传播，此处不再二次回收（否则引用池抛"该对象已经被释放"掩盖真实异常）
				assetOperationHandle.Completed += handle =>
				{
					// 生命周期变更（重启）：旧生命周期在途加载的句柄不得写回新生命周期，释放并拒绝
					if (capturedToken.IsCancellationRequested || capturedToken != m_barrier.Token)
					{
						try
						{
							handle.Release();
							// 加载成功即已占用 bundle：跨生命周期中止仅 Release 在 AutoUnloadBundleWhenUnused=false 下不卸载，
							// 配对显式卸载防旧生命周期实体 prefab 的 bundle 常驻（失败句柄未获取 bundle 无需卸载）
							if (handle.Status == EOperationStatus.Succeeded)
								m_assetModule.UnloadAsset(entityAssetName);
						}
						catch (Exception e)
						{
							FuLogger.LogWarning($"取消显示实体 '{entityAssetName}' 时释放资源句柄出现异常: {e.Message}");
						}
						finally
						{
							// 三态保证：无论上面的句柄释放/资源卸载是否抛异常，都必须回收临时额外信息并完成 tcs，
							// 否则 showEntityInfoEx 泄漏、ShowEntityAsync 的 await 永久挂起。
							try
							{
								ReferencePool.Recycle(showEntityInfoEx);
							}
							catch (Exception e)
							{
								FuLogger.LogWarning($"回收显示实体额外信息时出现异常: {e.Message}");
							}

							tcs.TrySetException(new OperationCanceledException(capturedToken));
						}

						return;
					}

					// 实体信息
					var showEntityInfo = ShowEntityInfo.Create(serialId, entityId, entityGroup, showEntityInfoEx);

					// 用 Status 而非 IsDone 判断成功（失败句柄 IsDone 同样为 true，会误走成功回调）
					if (handle.Status == EOperationStatus.Succeeded)
						LoadAssetSuccessCallback(tcs, entityAssetName, handle, handle.Progress, showEntityInfo);
					else
					{
						var status       = handle.Status;
						var errorMessage = handle.Error;
						handle.Release(); // 失败句柄未被实体系统接管，释放避免残留
						LoadAssetFailureCallback(tcs, entityAssetName, status, errorMessage, showEntityInfo);
					}
				};

				return await tcs.Task;
			}

			// 实体资源已经加载完成，开始显示实体
			try
			{
				InternalShowEntity(tcs, entityId, entityAssetName, entityGroup, entityObj.Target, false, 1f, showEntityInfoEx);
			}
			catch
			{
				// 显示失败：若实体未登记（创建实体失败等），回收已获取的实例对象，避免占用对象池槽位
				if (!HasEntity(entityId))
					entityGroup.RecycleEntityObject(entityObj);
				ReferencePool.Recycle(showEntityInfoEx);
				throw;
			}

			// 显示完成，释放临时传递数据的引用池对象
			ReferencePool.Recycle(showEntityInfoEx);
			return await tcs.Task;
		}

		#endregion

		#region private方法

		/// <summary>
		/// 显示实体(内部使用)
		/// </summary>
		/// <param name="tcs">显示实体的Task。</param>
		/// <param name="entityId">实体编号。</param>
		/// <param name="entityAssetName">实体资源名称。</param>
		/// <param name="entityGroup">实体组。</param>
		/// <param name="entityGo">实体实例。</param>
		/// <param name="isNewEntity">是否是新实例。</param>
		/// <param name="progress">加载进度。</param>
		/// <param name="showEntityInfoEx">显示的实体额外信息。</param>
		private void InternalShowEntity(UniTaskCompletionSource<Entity> tcs, int entityId, string entityAssetName, EntityGroup entityGroup, object entityGo, bool isNewEntity, float progress,
										ShowEntityInfoEx showEntityInfoEx)
		{
			try
			{
				// 创建实体
				var entity = m_entityHelper.CreateEntity(entityGo, entityGroup);
				if (entity is null)
				{
					var exception = new InvalidOperationException("[EntityModule] 创建实体失败，实体帮助器返回的实体为空!");
					tcs.TrySetException(exception);
					throw exception;
				}

				// 创建实体信息
				var entityInfo = EntityInfo.Create(entity);
				m_entityDict.Add(entityId, entityInfo);

				// 实体初始化
				entityInfo.Status = EEntityStatus.WillInit;

				// 初始化失败（前置校验失败/逻辑组件创建失败 → Logic 为空）时抛异常走本方法既有的失败分支：
				// 移除实体登记与实体组、回收实体信息、广播失败事件并让 tcs 异常。
				// 不能无视返回值照常继续：那会把无逻辑的实体当作成功上报，随后每帧 Logic.OnUpdate/CachedTransform NRE。
				if (!entity.OnInit(entityId, entityAssetName, entityGroup, isNewEntity, showEntityInfoEx))
					throw new InvalidOperationException($"[EntityModule]实体 '{entityAssetName}' 初始化失败（实体逻辑为空）。");

				// 实体初始化完成，加入到实体组
				entityInfo.Status = EEntityStatus.Inited;
				entityGroup.AddEntity(entity);

				// 实体显示
				entityInfo.Status = EEntityStatus.WillShow;
				entity.OnShow(showEntityInfoEx);

				// 实体显示完成
				entityInfo.Status = EEntityStatus.Showed;

				// 发送显示实体成功事件
				var showEntitySuccessEventArgs = ShowEntitySuccessEventArgs.Create(entity, progress, showEntityInfoEx);
				m_eventModule.Broadcast(showEntitySuccessEventArgs);

				tcs.TrySetResult(entity);
			}
			catch (Exception exception)
			{
				// 注册后初始化/显示失败：清理已登记的实体（移除字典/实体组并回收实体信息），避免僵尸实体占用对象池槽位
				if (m_entityDict.TryGetValue(entityId, out var registeredEntityInfo))
				{
					var registeredEntity = registeredEntityInfo.Entity;
					try
					{
						registeredEntity.EntityGroup.RemoveEntity(registeredEntity);
					}
					catch
					{
						// 实体可能未成功加入实体组，忽略移除异常
					}

					m_entityDict.Remove(entityId);
					ReferencePool.Recycle(registeredEntityInfo);
				}

				// 发送显示实体失败事件
				var showEntityFailureEventArgs = ShowEntityFailureEventArgs.Create(entityId, entityAssetName, entityGroup.Name, exception.ToString(), showEntityInfoEx);
				m_eventModule.Broadcast(showEntityFailureEventArgs);

				tcs.TrySetException(exception);
				throw;
			}
		}

		#endregion
	}
}

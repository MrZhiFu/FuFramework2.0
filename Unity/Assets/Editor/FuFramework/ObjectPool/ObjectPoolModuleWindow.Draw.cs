#if UNITY_EDITOR
using AOT.Framework.Core.Log;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.ObjectPool.Editor
{
	/// <summary>
	/// 对象池调试面板——对象池与对象信息绘制。
	/// </summary>
	public sealed partial class ObjectPoolModuleWindow
	{
		#region 对象池绘制

		/// <summary>
		/// 绘制单个对象池信息
		/// </summary>
		/// <param name="pool">对象池实例</param>
		private void DrawObjectPool(object pool)
		{
			if (pool == null) return;

			var poolName        = m_poolNameProperty?.GetValue(pool) as string ?? "<Unknown>";
			var poolCount       = (int)(m_poolCountProperty?.GetValue(pool) ?? 0);
			var poolUsingCount  = CountInUseObjects(pool);

			// 搜索过滤：池名或池内对象名匹配才展示
			if (!string.IsNullOrEmpty(m_searchFilter))
			{
				if (!poolName.Contains(m_searchFilter, StringComparison.OrdinalIgnoreCase))
				{
					var objectInfos = GetPoolInfos(pool);
					var objectMatch = false;
					if (objectInfos != null)
					{
						foreach (var info in objectInfos)
						{
							if (info == null) continue;

							var infoName = m_infoNameProperty?.GetValue(info) as string;
							if (!string.IsNullOrEmpty(infoName) && infoName.Contains(m_searchFilter, StringComparison.OrdinalIgnoreCase))
							{
								objectMatch = true;
								break;
							}
						}
					}

					if (!objectMatch) return;
				}
			}

			if (!m_foldoutStates.TryGetValue(pool, out var isOpen))
			{
				isOpen                = true;
				m_foldoutStates[pool] = true;
			}

			// 对象池名称（Foldout 标题）用青色高亮
			var foldoutOldColor = GUI.color;
			GUI.color             = Color.cyan;
			m_foldoutStates[pool] = EditorGUILayout.Foldout(isOpen, $"{poolName} ({poolUsingCount}/{poolCount})", true);
			GUI.color             = foldoutOldColor;
			if (!m_foldoutStates[pool]) return;

			EditorGUILayout.BeginVertical("box");
			{
				DrawPoolProperties(pool);
				EditorGUILayout.Separator();

				// 一次性收集，避免多次枚举 GetPoolInfos
				var objectInfos = GetPoolInfos(pool);
				var infoList    = new List<object>();
				if (objectInfos != null)
				{
					foreach (var info in objectInfos)
					{
						if (info == null) continue;

						infoList.Add(info);
					}
				}

				if (infoList.Count == 0)
				{
					var emptyOldColor = GUI.color;
					GUI.color = new Color(0.6f, 0.6f, 0.6f);
					GUILayout.Label("对象池中没有对象...", EditorStyles.miniLabel);
					GUI.color = emptyOldColor;
				}
				else
				{
					DrawObjectInfoHeader(pool);
					foreach (var info in infoList)
					{
						DrawObjectInfo(pool, info);
					}

					EditorGUILayout.Separator();
					DrawPoolActions(pool);
				}
			}
			EditorGUILayout.EndVertical();

			EditorGUILayout.Separator();
		}

		/// <summary>
		/// 绘制对象池配置属性（单行展示）
		/// </summary>
		/// <param name="pool">对象池实例</param>
		private void DrawPoolProperties(object pool)
		{
			var typeName      = (m_poolObjectTypeProperty?.GetValue(pool) as Type)?.Name ?? "Unknown";
			var allowInUse    = (bool)(m_poolAllowSpawnInUseProperty?.GetValue(pool)           ?? false);
			var autoDispose   = (float)(m_poolAutoDisposeCheckIntervalProperty?.GetValue(pool) ?? 0f);
			var capacity      = (int)(m_poolCapacityProperty?.GetValue(pool)                   ?? 0);
			var expireTime    = (float)(m_poolExpireTimeAfterIdleProperty?.GetValue(pool)      ?? 0f);
			var priority      = (int)(m_poolPriorityProperty?.GetValue(pool)                   ?? 0);
			var canDisposeCnt = (int)(m_poolCanDisposeCountProperty?.GetValue(pool)            ?? 0);

			EditorGUILayout.BeginHorizontal();
			GUILayout.Label($"对象类型: {typeName}", GUILayout.MinWidth(100));
			DrawColumnSeparator();
			GUILayout.Label($"容量: {capacity}", GUILayout.Width(100));
			DrawColumnSeparator();
			GUILayout.Label($"可释放数量: {canDisposeCnt}", GUILayout.Width(120));
			DrawColumnSeparator();
			GUILayout.Label($"闲置后过期时间: {FormatTime(expireTime)}", GUILayout.Width(120));
			DrawColumnSeparator();
			GUILayout.Label($"销毁检查间隔: {FormatTime(autoDispose)}", GUILayout.Width(120));
			DrawColumnSeparator();
			GUILayout.Label($"优先级: {priority}", GUILayout.Width(100));
			DrawColumnSeparator();
			GUILayout.Label(allowInUse ? "允许获取使用中的对象" : "禁止获取使用中的对象", GUILayout.Width(150));
			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 绘制对象信息表头
		/// </summary>
		/// <param name="pool">对象池实例</param>
		private void DrawObjectInfoHeader(object pool)
		{
			var allowInUse = (bool)(m_poolAllowSpawnInUseProperty?.GetValue(pool) ?? false);

			EditorGUILayout.BeginHorizontal();
			GUILayout.Label("名称",                      GUILayout.Width(160));
			GUILayout.Label("目标",                      GUILayout.Width(160));
			GUILayout.Label("锁定",                      GUILayout.Width(50));
			GUILayout.Label(allowInUse ? "计数" : "使用中", GUILayout.Width(60));
			GUILayout.Label("可销毁",                     GUILayout.Width(60));
			GUILayout.Label("优先级",                     GUILayout.Width(60));
			GUILayout.Label("闲置时长",                    GUILayout.Width(160));
			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 绘制单个对象信息
		/// </summary>
		/// <param name="pool">对象池实例</param>
		/// <param name="info">对象信息</param>
		private void DrawObjectInfo(object pool, object info)
		{
			if (info == null) return;

			var allowInUse  = (bool)(m_poolAllowSpawnInUseProperty?.GetValue(pool) ?? false);
			var objName     = m_infoNameProperty?.GetValue(info) as string;
			var target      = m_infoTargetProperty?.GetValue(info);
			var locked      = (bool)(m_infoLockedProperty?.GetValue(info)               ?? false);
			var canDispose  = (bool)(m_infoCustomCanDisposeFlagProperty?.GetValue(info) ?? false);
			var priority    = (int)(m_infoPriorityProperty?.GetValue(info)              ?? 0);
			var lastUseTime = (double)(m_infoLastUseTimeProperty?.GetValue(info)        ?? 0d);
			var spawnCount  = (int)(m_infoSpawnCountProperty?.GetValue(info)            ?? 0);
			var isInUse     = (bool)(m_infoIsInUseProperty?.GetValue(info)              ?? false);

			// 可释放对象（未使用 + 未加锁 + 允许销毁，与 GetCanDisposeObjects 一致）整行偏灰；锁定红、使用中绿优先级更高
			var oldColor     = GUI.color;
			var isDisposable = !isInUse && !locked && canDispose;
			var baseColor    = isDisposable ? new Color(0.65f, 0.65f, 0.65f) : oldColor;

			EditorGUILayout.BeginHorizontal();
			GUI.color = baseColor;
			GUILayout.Label(string.IsNullOrEmpty(objName) ? "<None>" : objName, GUILayout.Width(160));

			GUI.color = baseColor;
			GUILayout.Label(target == null ? "-" : target.ToString(), GUILayout.Width(160));

			GUI.color = locked ? Color.red : baseColor;
			GUILayout.Label(locked ? "是" : "否", GUILayout.Width(50));

			GUI.color = isInUse ? Color.green : baseColor;
			GUILayout.Label(allowInUse ? spawnCount.ToString() : (isInUse ? "是" : "否"), GUILayout.Width(60));

			// "可销毁"列：显示当前是否真的可销毁（未使用 + 未加锁 + 允许销毁），与 DisposeObjectInternal 判定一致。
			// 不能用 CustomCanDisposeFlag（恒为 true 的静态标记），否则使用中对象会误显示"可销毁=是"。
			GUI.color = baseColor;
			GUILayout.Label(isDisposable ? "是" : "否", GUILayout.Width(60));

			GUI.color = baseColor;
			GUILayout.Label(priority.ToString(), GUILayout.Width(60));
			// LastUseTime 是单调时钟秒数（Time.unscaledTimeAsDouble），不是墙钟时刻，无法还原成日期，
			// 故展示“距上次使用已过多少秒”——这正是过期判定的输入，比原始数值可读。
			GUILayout.Label(lastUseTime == default ? "-" : $"{Time.unscaledTimeAsDouble - lastUseTime:0.##}s", GUILayout.Width(160));
			GUI.color = oldColor;
			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 绘制对象池级操作按钮
		/// </summary>
		/// <param name="pool">对象池实例</param>
		private void DrawPoolActions(object pool)
		{
			var poolName = m_poolNameProperty?.GetValue(pool) as string ?? "<Unknown>";

			EditorGUILayout.BeginHorizontal();
			if (GUILayout.Button("释放未使用对象", GUILayout.Width(160)))
			{
				try
				{
					m_poolDisposeAllUnusedMethod?.Invoke(pool, null);
				}
				catch (Exception e)
				{
					FuLogger.LogError($"对象池 {poolName} 释放未使用对象失败，异常为“{e.InnerException?.Message ?? e.Message}”.");
				}
			}

			if (GUILayout.Button("释放超容量对象", GUILayout.Width(160)))
			{
				try
				{
					m_poolDisposeOverCapacityMethod?.Invoke(pool, null);
				}
				catch (Exception e)
				{
					FuLogger.LogError($"对象池 {poolName} 释放超容量对象失败，异常为“{e.InnerException?.Message ?? e.Message}”.");
				}
			}

			EditorGUILayout.EndHorizontal();
		}

		#endregion
	}
}
#endif

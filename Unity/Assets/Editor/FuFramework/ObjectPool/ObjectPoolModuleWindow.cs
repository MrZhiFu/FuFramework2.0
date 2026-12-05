#if UNITY_EDITOR
using AOT.Framework.Core.Log;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FuMenuPriority   = FuFramework.Core.Editor.FuMenuPriority;
using DebugWindowBase  = FuFramework.Core.Editor.DebugWindowBase;

// ReSharper disable once CheckNamespace
namespace FuFramework.ObjectPool.Editor
{
	/// <summary>
	/// 对象池调试面板
	/// 仅在 Play 模式下可用，通过反射访问 Hotfix 中的 ObjectPoolModule。
	/// 功能：
	///     1. 展示所有对象池及其对象信息（名称、锁定、使用中、可销毁标记、优先级、闲置时长等）。
	///     2. 支持按池名/对象名过滤搜索、自动刷新、全部展开/折叠。
	///     3. 支持模块级/池级一键释放（释放全部未使用、释放超容量对象）。
	/// </summary>
	public sealed partial class ObjectPoolModuleWindow : DebugWindowBase
	{
		/// <summary>
		/// 打开调试面板
		/// </summary>
		[MenuItem("FuFramework/调试/对象池调试面板", false, FuMenuPriority.DEBUG_PANEL_OBJECT_POOL)]
		public static void ShowWindow()
		{
			var window = GetWindow<ObjectPoolModuleWindow>("对象池调试");
			window.minSize = new Vector2(800, 800);

			// 初始位置居中显示
			const float width  = 1000f;
			const float height = 600f;
			var x = (Screen.currentResolution.width  - width)  / 2f;
			var y = (Screen.currentResolution.height - height) / 2f;
			window.position = new Rect(x, y, width, height);
		}

		#region 基类配置

		/// <summary>
		/// 模块显示名（反射初始化失败提示用）
		/// </summary>
		protected override string ModuleDisplayName => "ObjectPoolModule";

		#endregion

		#region 私有字段

		/// <summary>
		/// 对象池折叠状态缓存
		/// </summary>
		private readonly Dictionary<object, bool> m_foldoutStates = new();

		#endregion

		#region 概览与主体绘制

		/// <summary>
		/// 绘制模块级概览与一键释放操作
		/// </summary>
		protected override void DrawOverview()
		{
			var count = m_moduleCountProperty?.GetValue(m_moduleInstance) ?? 0;
			EditorGUILayout.LabelField($"对象池总个数：{count}");

			EditorGUILayout.BeginHorizontal();
			if (GUILayout.Button("释放所有池中的未使用对象", GUILayout.Width(200)))
			{
				try
				{
					m_moduleDisposeAllUnusedMethod?.Invoke(m_moduleInstance, null);
				}
				catch (Exception e)
				{
					FuLogger.LogError($"释放所有池中的未使用对象失败，异常为“{e.InnerException?.Message ?? e.Message}”.");
				}
			}

			if (GUILayout.Button("释放所有池中超容量对象", GUILayout.Width(200)))
			{
				try
				{
					m_moduleDisposeOverCapacityMethod?.Invoke(m_moduleInstance, null);
				}
				catch (Exception e)
				{
					FuLogger.LogError($"释放所有池中超容量对象失败，异常为“{e.InnerException?.Message ?? e.Message}”.");
				}
			}

			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 绘制对象池列表主体（基类滚动容器内调用）
		/// </summary>
		protected override void DrawContent()
		{
			var pools = GetAllPools();
			if (pools == null || pools.Length == 0)
			{
				EditorGUILayout.HelpBox("对象池为空", MessageType.Info);
				return;
			}

			foreach (var pool in pools)
			{
				DrawObjectPool(pool);
			}
		}

		#endregion

		#region 折叠操作

		/// <summary>
		/// 全部展开
		/// </summary>
		protected override void ExpandAll()
		{
			var pools = GetAllPools();
			if (pools == null) return;
			SetAllFoldouts(pools, m_foldoutStates, true);
		}

		/// <summary>
		/// 全部折叠
		/// </summary>
		protected override void CollapseAll()
		{
			var pools = GetAllPools();
			if (pools == null) return;
			SetAllFoldouts(pools, m_foldoutStates, false);
		}

		#endregion
	}
}
#endif

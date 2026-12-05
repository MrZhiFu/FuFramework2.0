#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Config.Editor
{
	/// <summary>
	/// 配置调试面板的配置表绘制分部类。
	/// 职责：模块概览、配置表列表主体、全部展开/折叠，以及单个配置表（折叠项 + 加载信息统计）的绘制，
	/// 与反射缓存、行/字段绘制等其它分部类分离。
	/// </summary>
	public sealed partial class ConfigModuleWindow
	{
		#region 概览与主体绘制

		/// <summary>
		/// 工具栏自定义按钮：导出字段变更记录
		/// </summary>
		protected override void DrawToolbarExtraButtons()
		{
			if (GUILayout.Button("记录变更", EditorStyles.toolbarButton, GUILayout.Width(80)))
			{
				ExportChangeLog();
			}
		}

		/// <summary>
		/// 绘制模块级概览
		/// </summary>
		protected override void DrawOverview()
		{
			var count = m_moduleCountProperty?.GetValue(m_moduleInstance) ?? 0;
			EditorGUILayout.LabelField($"配置表总个数：{count}");
		}

		/// <summary>
		/// 绘制配置表列表主体（基类滚动容器内调用）
		/// </summary>
		protected override void DrawContent()
		{
			var cfgNames = m_cfgNamesProperty?.GetValue(m_moduleInstance) as string[];
			if (cfgNames == null || cfgNames.Length == 0)
			{
				EditorGUILayout.HelpBox("配置表为空", MessageType.Info);
				return;
			}

			foreach (var cfgName in cfgNames)
			{
				DrawTable(cfgName);
			}
		}

		/// <summary>
		/// 全部展开：展开所有配置表的折叠项。
		/// </summary>
		protected override void ExpandAll()
		{
			var cfgNames = m_cfgNamesProperty?.GetValue(m_moduleInstance) as string[];
			if (cfgNames == null) return;
			SetAllFoldouts(cfgNames, m_tableFoldoutStates, true);
		}

		/// <summary>
		/// 全部折叠：折叠所有配置表的折叠项。
		/// </summary>
		protected override void CollapseAll()
		{
			var cfgNames = m_cfgNamesProperty?.GetValue(m_moduleInstance) as string[];
			if (cfgNames == null) return;
			SetAllFoldouts(cfgNames, m_tableFoldoutStates, false);
		}

		#endregion

		#region 配置表绘制

		/// <summary>
		/// 绘制单个配置表（Foldout + 加载信息 + 行数据）
		/// </summary>
		/// <param name="cfgName">配置表名称</param>
		private void DrawTable(string cfgName)
		{
			// 表名搜索过滤
			if (!string.IsNullOrEmpty(m_searchFilter)
			    && !cfgName.Contains(m_searchFilter, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			var table = InvokeOrLog(m_getConfigMethod, m_moduleInstance, new object[] { cfgName }, "读取配置表失败");
			if (table == null) return;

			if (!m_tableFoldoutStates.TryGetValue(cfgName, out var isOpen))
			{
				isOpen = true;
				m_tableFoldoutStates[cfgName] = true;
			}

			var rowCount = GetTableCount(table);
			var foldoutOldColor = GUI.color;
			GUI.color = Color.cyan;
			m_tableFoldoutStates[cfgName] = EditorGUILayout.Foldout(isOpen, $"{cfgName} ({rowCount} 行)", true);
			GUI.color = foldoutOldColor;
			if (!m_tableFoldoutStates[cfgName]) return;

			EditorGUILayout.BeginVertical("box");
			{
				DrawTableStats(table);
				EditorGUILayout.Separator();
				DrawRows(table, cfgName);
			}
			EditorGUILayout.EndVertical();

			EditorGUILayout.Separator();
		}

		/// <summary>
		/// 获取配置表数据行数
		/// </summary>
		/// <param name="table">配置表实例</param>
		/// <returns>行数</returns>
		private static int GetTableCount(object table)
		{
			var countProp = table.GetType().GetProperty("Count");
			return (int)(countProp?.GetValue(table) ?? 0);
		}

		/// <summary>
		/// 绘制加载信息统计行（类型、long/string key 数量）
		/// </summary>
		/// <param name="table">配置表实例</param>
		private void DrawTableStats(object table)
		{
			var longKeyCount = GetDictCount(table, "LongKeyDataDict");
			var strKeyCount  = GetDictCount(table, "StrKeyDataDict");

			EditorGUILayout.BeginHorizontal();
			GUILayout.Label($"类型: {table.GetType().Name}", GUILayout.MinWidth(200));
			DrawColumnSeparator();
			GUILayout.Label($"long key: {longKeyCount}", GUILayout.MinWidth(100));
			DrawColumnSeparator();
			GUILayout.Label($"string key: {strKeyCount}", GUILayout.MinWidth(100));
			if (longKeyCount == 0 && strKeyCount > 0)
			{
				DrawColumnSeparator();
				GUILayout.Label("本地化表(仅 string key)", GUILayout.MinWidth(160));
			}

			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 读取配置表内部 key 字典数量（反射 protected 字段）
		/// </summary>
		/// <param name="table">配置表实例</param>
		/// <param name="fieldName">字段名</param>
		/// <returns>字典数量</returns>
		private static int GetDictCount(object table, string fieldName)
		{
			var field = table.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
			var value = field?.GetValue(table);
			return value is IDictionary dict ? dict.Count : 0;
		}

		#endregion
	}
}
#endif

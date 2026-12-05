#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Config.Editor
{
	/// <summary>
	/// 配置调试面板的行数据绘制分部类。
	/// 职责：行搜索框、行数据获取与过滤、单行展开（Foldout + 字段键值对）及行标题生成，
	/// 与字段编辑、变更记录导出等其它分部类分离。
	/// </summary>
	public sealed partial class ConfigModuleWindow
	{
		#region 行数据绘制

		/// <summary>
		/// 绘制配置表内的行数据列表（含行搜索框）
		/// </summary>
		/// <param name="table">配置表实例</param>
		/// <param name="cfgName">配置表名称</param>
		private void DrawRows(object table, string cfgName)
		{
			if (!m_rowSearchFilters.TryGetValue(cfgName, out var rowFilter))
			{
				rowFilter = "";
				m_rowSearchFilters[cfgName] = rowFilter;
			}

			EditorGUILayout.BeginHorizontal();
			GUILayout.Label("行搜索:", GUILayout.Width(60));
			rowFilter = GUILayout.TextField(rowFilter, GUILayout.MinWidth(200));
			m_rowSearchFilters[cfgName] = rowFilter;
			EditorGUILayout.EndHorizontal();

			var rows = GetRows(table, cfgName);
			var filteredRows = FilterRows(rows, rowFilter);

			const int maxRows = 200;
			var showCount = Math.Min(filteredRows.Count, maxRows);
			for (var i = 0; i < showCount; i++)
			{
				DrawRow(filteredRows[i], cfgName, i);
			}

			if (filteredRows.Count > maxRows)
			{
				EditorGUILayout.LabelField($"… 共 {filteredRows.Count} 行，仅显示前 {maxRows} 行");
			}
		}

		/// <summary>
		/// 获取配置表行数据（反射 All 属性，按表名缓存）
		/// </summary>
		/// <param name="table">配置表实例</param>
		/// <param name="cfgName">配置表名称</param>
		/// <returns>行数据列表</returns>
		private List<object> GetRows(object table, string cfgName)
		{
			if (m_rowsCache.TryGetValue(cfgName, out var cached))
			{
				return new List<object>(cached);
			}

			var allProp = table.GetType().GetProperty("All");
			var allValue = allProp?.GetValue(table);
			if (allValue is IEnumerable enumerable)
			{
				var list = new List<object>();
				foreach (var item in enumerable)
				{
					if (item != null) list.Add(item);
				}

				m_rowsCache[cfgName] = list.ToArray();
				return list;
			}

			return new List<object>();
		}

		/// <summary>
		/// 按字段值模糊过滤行数据
		/// </summary>
		/// <param name="rows">行数据列表</param>
		/// <param name="filter">过滤字符串，空则返回全部</param>
		/// <returns>过滤后的行数据列表</returns>
		private static List<object> FilterRows(List<object> rows, string filter)
		{
			if (string.IsNullOrEmpty(filter)) return rows;
			var result = new List<object>();
			foreach (var row in rows)
			{
				if (RowMatches(row, filter)) result.Add(row);
			}

			return result;
		}

		/// <summary>
		/// 判断行是否匹配过滤字符串（任一字段值包含即匹配）
		/// </summary>
		/// <param name="row">行对象</param>
		/// <param name="filter">过滤字符串</param>
		/// <returns>是否匹配</returns>
		private static bool RowMatches(object row, string filter)
		{
			foreach (var prop in row.GetType().GetProperties())
			{
				object value;
				try
				{
					value = prop.GetValue(row);
				}
				catch (Exception)
				{
					continue;
				}

				if (value != null && value.ToString().Contains(filter, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// 绘制单行（Foldout + 字段键值对）
		/// </summary>
		/// <param name="row">行对象</param>
		/// <param name="cfgName">配置表名称</param>
		/// <param name="index">行序号</param>
		private void DrawRow(object row, string cfgName, int index)
		{
			var foldoutKey = $"{cfgName}|{index}";
			if (!m_rowFoldoutStates.TryGetValue(foldoutKey, out var isOpen))
			{
				isOpen = false;
				m_rowFoldoutStates[foldoutKey] = isOpen;
			}

			m_rowFoldoutStates[foldoutKey] = EditorGUILayout.Foldout(isOpen, GetRowLabel(row, index), true);
			if (!m_rowFoldoutStates[foldoutKey]) return;

			EditorGUILayout.BeginVertical("box");
			{
				foreach (var prop in row.GetType().GetProperties())
				{
					object value;
					var readOk = true;
					try
					{
						value = prop.GetValue(row);
					}
					catch (Exception e)
					{
						value = $"<读取异常: {e.Message}>";
						readOk = false;
					}

					EditorGUILayout.BeginHorizontal();
					GUILayout.Label(prop.Name, GUILayout.MinWidth(120));
					DrawColumnSeparator();

					// 可编辑字段渲染编辑控件；读取失败或不可编辑则只读展示
					if (readOk && IsEditableProperty(prop))
					{
						DrawEditableField(row, prop, value);
					}
					else
					{
						GUILayout.Label(value?.ToString() ?? "null");
					}

					EditorGUILayout.EndHorizontal();
				}
			}
			EditorGUILayout.EndVertical();
		}

		/// <summary>
		/// 获取行标题（优先 Id/Key 属性值，缺失退化为序号）
		/// </summary>
		/// <param name="row">行对象</param>
		/// <param name="index">行序号</param>
		/// <returns>行标题</returns>
		private static string GetRowLabel(object row, int index)
		{
			foreach (var name in new[] { "Id", "Key" })
			{
				var prop = row.GetType().GetProperty(name);
				if (prop != null)
				{
					object value;
					try
					{
						value = prop.GetValue(row);
					}
					catch (Exception)
					{
						continue;
					}

					if (value != null) return $"[{index}] {value}";
				}
			}

			return $"[{index}]";
		}

		#endregion
	}
}
#endif

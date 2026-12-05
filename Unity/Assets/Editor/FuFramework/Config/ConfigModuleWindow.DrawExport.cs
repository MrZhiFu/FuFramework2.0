#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AOT.Framework.Core.Log;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Config.Editor
{
	/// <summary>
	/// 配置调试面板的变更记录导出分部类。
	/// 职责：把编辑功能撤销缓存汇总为 Markdown 变更文档并保存，以及行身份值、Excel 列名与值格式化等导出辅助，
	/// 与反射缓存、表格/行/字段绘制等其它分部类分离。
	/// </summary>
	public sealed partial class ConfigModuleWindow
	{
		#region 变更记录导出

		/// <summary>
		/// 记录变更：遍历所有已编辑配置，生成 Markdown 变更文档并保存，供手动填回源 Excel。
		/// 数据来源为编辑功能撤销缓存（行引用 → 属性名 → 原值），新值实时读取行对象。
		/// </summary>
		private void ExportChangeLog()
		{
			if (m_fieldOriginalValues.Count == 0)
			{
				EditorUtility.DisplayDialog("记录变更", "当前没有需要记录的变更。", "确定");
				return;
			}

			var cfgNames = m_cfgNamesProperty?.GetValue(m_moduleInstance) as string[];
			if (cfgNames == null || cfgNames.Length == 0) return;

			var sb = new StringBuilder();
			sb.AppendLine("# 配置变更记录");
			sb.AppendLine($"生成时间：{DateTime.Now:yyyy-MM-dd HH:mm}");
			sb.AppendLine();

			foreach (var cfgName in cfgNames)
			{
				var table = InvokeOrLog(m_getConfigMethod, m_moduleInstance, new object[] { cfgName }, "读取配置表失败");
				if (table == null) continue;

				var rows = GetRows(table, cfgName);
				var changedRows = new List<object>();
				foreach (var row in rows)
				{
					if (m_fieldOriginalValues.ContainsKey(row)) changedRows.Add(row);
				}

				if (changedRows.Count == 0) continue;

				sb.AppendLine($"## {cfgName}");
				foreach (var row in changedRows)
				{
					sb.AppendLine($"### id {GetRowIdentity(row)}");
					var orig = m_fieldOriginalValues[row];
					foreach (var kv in orig)
					{
						object newValue;
						try
						{
							newValue = row.GetType().GetProperty(kv.Key)?.GetValue(row);
						}
						catch (Exception)
						{
							newValue = "<读取异常>";
						}

						// 跳过旧值等于新值的无意义条目（防御撤销缓存未清理的残留）
						if (Equals(kv.Value, newValue)) continue;
						sb.AppendLine($"- {ToExcelColumnName(kv.Key)}：{FormatValue(kv.Value)} → {FormatValue(newValue)}");
					}

					sb.AppendLine();
				}
			}

			var path = EditorUtility.SaveFilePanel("保存配置变更记录", "", "配置变更记录", "md");
			if (string.IsNullOrEmpty(path)) return; // 用户取消

			try
			{
				File.WriteAllText(path, sb.ToString());
				EditorUtility.DisplayDialog("记录变更", $"变更记录已保存：{path}", "确定");
			}
			catch (Exception e)
			{
				FuLogger.LogError($"[ConfigDebug] 保存变更记录失败：{e.Message}");
				EditorUtility.DisplayDialog("记录变更", $"保存失败：{e.Message}", "确定");
			}
		}

		/// <summary>
		/// 获取行身份值（优先 Id/Key 属性，缺失返回空串）。
		/// </summary>
		/// <param name="row">行对象</param>
		/// <returns>行身份值字符串</returns>
		private static string GetRowIdentity(object row)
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

					if (value != null) return value.ToString();
				}
			}

			return "";
		}

		/// <summary>
		/// C# 属性名转 Excel 列名（CamelCase → snake_case）：SubType → sub_type、Id → id。
		/// 仅用于变更文档展示；若出现缩写列名（如 HP）转换不完美，用户可对照源表自行匹配。
		/// </summary>
		/// <param name="propName">C# 属性名</param>
		/// <returns>snake_case 列名</returns>
		private static string ToExcelColumnName(string propName)
		{
			var sb = new StringBuilder();
			for (var i = 0; i < propName.Length; i++)
			{
				var c = propName[i];
				if (char.IsUpper(c))
				{
					if (i > 0) sb.Append('_');
					sb.Append(char.ToLowerInvariant(c));
				}
				else
				{
					sb.Append(c);
				}
			}

			return sb.ToString();
		}

		/// <summary>
		/// 格式化字段值用于文档展示：枚举 `ToString()` 天然输出枚举名（如 White），null 显示空串。
		/// </summary>
		/// <param name="value">字段值</param>
		/// <returns>展示字符串</returns>
		private static string FormatValue(object value)
		{
			if (value == null) return "";
			return value.ToString();
		}

		#endregion
	}
}
#endif

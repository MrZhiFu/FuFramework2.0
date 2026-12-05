#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using AOT.Framework.Core.Log;
using UnityEditor;
using UnityEngine;
using FuMenuPriority  = FuFramework.Core.Editor.FuMenuPriority;
using DebugWindowBase = FuFramework.Core.Editor.DebugWindowBase;

// ReSharper disable once CheckNamespace
namespace FuFramework.Config.Editor
{
	/// <summary>
	/// 配置调试面板。
	/// 仅在 Play 模式下可用，通过反射访问 Hotfix 中的 ConfigModule。
	/// 功能：
	///     1. 展示所有配置表及其加载信息（类型、数据行数、long/string key 数量）。
	///     2. 展开配置表查看行数据，再展开行查看字段键值对。
	///     3. 支持表名搜索过滤、表内字段值模糊搜索、自动刷新。
	///     4. 支持实时编辑配置行简单值字段（Id/Key 锁定、字段级撤销、编辑高亮）。
	/// </summary>
	public sealed partial class ConfigModuleWindow : DebugWindowBase
	{
		/// <summary>
		/// 打开调试面板
		/// </summary>
		[MenuItem("FuFramework/调试/配置调试面板", false, FuMenuPriority.DEBUG_PANEL_CONFIG)]
		public static void ShowWindow()
		{
			var window = GetWindow<ConfigModuleWindow>("配置调试");
			window.minSize = new Vector2(800, 600);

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
		protected override string ModuleDisplayName => "ConfigModule";

		#endregion

		#region 私有字段

		/// <summary>
		/// 配置表折叠状态缓存（按表名）
		/// </summary>
		private readonly Dictionary<string, bool> m_tableFoldoutStates = new();

		/// <summary>
		/// 展开表的行数据缓存（按表名，配置加载后只读，缓存安全）
		/// </summary>
		private readonly Dictionary<string, object[]> m_rowsCache = new();

		/// <summary>
		/// 表内行搜索过滤字符串（按表名）
		/// </summary>
		private readonly Dictionary<string, string> m_rowSearchFilters = new();

		/// <summary>
		/// 行折叠状态缓存（key 为 表名|行索引，行数据只读稳定，索引稳定）
		/// </summary>
		private readonly Dictionary<string, bool> m_rowFoldoutStates = new();

		/// <summary>
		/// 字段编辑撤销缓存：行对象引用 → 属性名 → 原始值。
		/// 首次编辑某字段时记录原值，供「重置」回滚与「编辑高亮」判定。
		/// 行是活配置对象（Luban bean 未重写 Equals，引用相等作 key 安全）。
		/// </summary>
		private readonly Dictionary<object, Dictionary<string, object>> m_fieldOriginalValues = new();

		/// <summary>
		/// 写回失败时间戳缓存：行对象引用 → 属性名 → 失败时刻（EditorApplication.timeSinceStartup）。
		/// 失败后 2 秒内该字段红色标注；成功后移除。
		/// </summary>
		private readonly Dictionary<object, Dictionary<string, double>> m_writeFailTimes = new();

		/// <summary>
		/// 数值字段在途编辑文本缓存：行引用 → 属性名 → 用户正在输入的文本。
		/// 数值字段用 TextField + TryParse 校验，仅在文本可完整解析时提交，避免 Unity 数值控件对非法输入提交 0。
		/// </summary>
		private readonly Dictionary<object, Dictionary<string, string>> m_fieldEditText = new();

		#endregion

		#region 生命周期

		/// <summary>
		/// 窗口销毁：若存在变更记录，弹窗询问是否保存（确定→记录变更导出；取消→放弃）。
		/// 用 delayCall 延迟到销毁后的编辑器帧，避免 OnDestroy 期间弹窗异常。
		/// </summary>
		private void OnDestroy()
		{
			if (m_fieldOriginalValues.Count == 0) return;
			EditorApplication.delayCall += PromptSaveChangesOnClose;
		}

		/// <summary>
		/// 关闭窗口时的变更保存询问。
		/// </summary>
		private void PromptSaveChangesOnClose()
		{
			if (m_fieldOriginalValues.Count == 0) return;
			var summary = BuildChangeSummary();
			var ok = EditorUtility.DisplayDialog("配置调试", $"发现存在变更值\n{summary}\n\n是否需要保存变更记录？", "确定", "取消");
			if (ok)
			{
				try
				{
					ExportChangeLog();
				}
				catch (Exception e)
				{
					FuLogger.LogError($"[ConfigDebug] 保存变更记录失败：{e.Message}");
				}
			}
		}

		/// <summary>
		/// 生成变更简要信息（受影响表名、变更行数/字段数）。
		/// </summary>
		/// <returns>简要信息字符串</returns>
		private string BuildChangeSummary()
		{
			var cfgNames = m_cfgNamesProperty?.GetValue(m_moduleInstance) as string[];
			var affectedTables = new List<string>();
			var rowCount = 0;
			var fieldCount = 0;

			if (cfgNames != null)
			{
				foreach (var cfgName in cfgNames)
				{
					var table = InvokeOrLog(m_getConfigMethod, m_moduleInstance, new object[] { cfgName }, "读取配置表失败");
					if (table == null) continue;

					var rows = GetRows(table, cfgName);
					var hasChange = false;
					foreach (var row in rows)
					{
						if (!m_fieldOriginalValues.TryGetValue(row, out var orig)) continue;
						hasChange = true;
						rowCount++;
						fieldCount += orig.Count;
					}

					if (hasChange) affectedTables.Add(cfgName);
				}
			}

			return $"变更：{affectedTables.Count} 个表、{rowCount} 行、{fieldCount} 个字段\n{string.Join("、", affectedTables)}";
		}

		#endregion
	}
}
#endif

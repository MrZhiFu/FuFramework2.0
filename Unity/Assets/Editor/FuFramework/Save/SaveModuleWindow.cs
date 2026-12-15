#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using FuMenuPriority  = FuFramework.Core.Editor.FuMenuPriority;
using DebugWindowBase = FuFramework.Core.Editor.DebugWindowBase;

// ReSharper disable once CheckNamespace
namespace FuFramework.Save.Editor
{
	/// <summary>
	/// 存档调试面板
	/// 仅在 Play 模式下可用，通过反射访问 Hotfix 中的 SaveModule / SaveService / SaveFileStore。
	/// 功能：
	///     1. 概览：存档根目录/打开目录、加密状态、自动保存倒计时、写盘状态、全局落盘操作。
	///     2. 每个存档键卡片：注册/脏/版本/最近落盘序号、磁盘文件（.data/.bak/.tmp/.corrupt）、文件头、上次校验结果。
	///     3. 操作：异步/同步保存、标记脏、校验读取、编辑数据、删除、模拟损坏、恢复备份、删除所有存档。
	///     4. 手动修改：以 JSON 文本编辑该键数据，应用后写回运行时并立即落盘。
	/// </summary>
	public sealed partial class SaveModuleWindow : DebugWindowBase
	{
		/// <summary>
		/// 每 KiB 字节数。
		/// </summary>
		private const int BYTES_PER_KB = 1024;

		/// <summary>
		/// 每 MiB 字节数。
		/// </summary>
		private const int BYTES_PER_MB = 1024 * 1024;

		/// <summary>
		/// 打开调试面板
		/// </summary>
		[MenuItem("FuFramework/调试/存档调试面板", false, FuMenuPriority.DEBUG_PANEL_SAVE)]
		public static void ShowWindow()
		{
			var window = GetWindow<SaveModuleWindow>("存档调试");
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
		protected override string ModuleDisplayName => "SaveModule";

		#endregion

		#region 私有字段

		/// <summary>
		/// 折叠状态缓存（键为存档键）。
		/// </summary>
		private readonly Dictionary<string, bool> m_foldoutStates = new(StringComparer.Ordinal);

		/// <summary>
		/// JSON 编辑态：存档键 → 编辑中的 JSON 文本（存在表示该键编辑区展开）。
		/// </summary>
		private readonly Dictionary<string, string> m_editJsons = new(StringComparer.Ordinal);

		/// <summary>
		/// JSON 编辑态：存档键 → 该键 DTO 的运行时类型。
		/// </summary>
		private readonly Dictionary<string, Type> m_editDtoTypes = new(StringComparer.Ordinal);

		/// <summary>
		/// 编辑区错误提示：存档键 → 提示文本。
		/// </summary>
		private readonly Dictionary<string, string> m_editErrors = new(StringComparer.Ordinal);

		/// <summary>
		/// 上次操作结果消息：存档键 → 消息文本。
		/// </summary>
		private readonly Dictionary<string, string> m_actionMessages = new(StringComparer.Ordinal);

		/// <summary>
		/// 上次校验读取结果：存档键 → 读取状态名。
		/// </summary>
		private readonly Dictionary<string, string> m_loadStatuses = new(StringComparer.Ordinal);

		/// <summary>
		/// 上次校验读取载荷字节数：存档键 → 字节数。
		/// </summary>
		private readonly Dictionary<string, int> m_loadPayloadSizes = new(StringComparer.Ordinal);

		/// <summary>
		/// 全局操作结果消息。
		/// </summary>
		private string m_globalMessage = string.Empty;

		/// <summary>
		/// 行内操作触发的刷新挂起标记：在 DrawOverview 顶部消费，避免在 DrawContent 遍历中重建快照。
		/// </summary>
		private bool m_refreshPending;

		#endregion

		#region 概览

		/// <summary>
		/// 绘制顶部概览与全局操作
		/// </summary>
		protected override void DrawOverview()
		{
			if (m_refreshPending)
			{
				m_refreshPending = false;
				RefreshSnapshot();
			}

			if (m_serviceInstance == null)
			{
				EditorGUILayout.HelpBox("存档服务未就绪（模块可能尚未初始化）", MessageType.Info);
				return;
			}

			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField($"存档根目录：{m_rootPath}", EditorStyles.wordWrappedLabel);
			if (GUILayout.Button("打开目录", GUILayout.Width(90)))
			{
				DoOpenFolder();
			}
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.LabelField(
				$"加密：{BuildEncryptText()} ｜ 自动保存：{BuildAutoSaveText()} ｜ 写盘序号：{m_writeSequence} ｜ 在途异步写盘：{m_inFlight} ｜ 批量落盘中：{(m_flushing ? "是" : "否")}",
				EditorStyles.wordWrappedLabel);

			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField($"已注册键：{m_registeredKeys.Count} 个", GUILayout.Width(140));
			if (GUILayout.Button(new GUIContent("立即异步落盘", "调用 SaveService.FlushDirtyAsync，把当前脏键异步写盘。"), GUILayout.Width(110)))
			{
				DoFlushDirty();
			}
			if (GUILayout.Button(new GUIContent("立即同步落盘", "调用 SaveService.SaveSyncAll，把当前脏键逐个同步写盘。"), GUILayout.Width(110)))
			{
				DoFlushAllSync();
			}
			EditorGUILayout.EndHorizontal();

			if (!string.IsNullOrEmpty(m_globalMessage))
			{
				EditorGUILayout.HelpBox(m_globalMessage, MessageType.Info);
			}
		}

		/// <summary>
		/// 构建加密状态文案
		/// </summary>
		/// <returns>加密状态文案。</returns>
		private string BuildEncryptText()
		{
			if (!m_encryptEnabled) return "关";
			return m_encryptKeyReady ? "开（密钥就绪）" : "开（密钥缺失！）";
		}

		/// <summary>
		/// 构建自动保存状态文案
		/// </summary>
		/// <returns>自动保存状态文案。</returns>
		private string BuildAutoSaveText()
		{
			if (!m_lastAutoSaveTimeAvailable) return "未知";
			var elapsed = Mathf.Max(0f, Time.realtimeSinceStartup - m_lastAutoSaveTime);
			return $"距上次 {elapsed:F1}s / {m_autoSaveIntervalSeconds:F0}s，脏键 {m_dirtyKeySet.Count}";
		}

		#endregion

		#region 主体

		/// <summary>
		/// 绘制存档键卡片列表（基类滚动容器内调用）
		/// </summary>
		protected override void DrawContent()
		{
			if (m_keys.Count == 0)
			{
				EditorGUILayout.HelpBox("暂无存档键（未注册提供者也未找到存档文件）", MessageType.Info);
				return;
			}

			var hasVisible = false;
			for (var i = 0; i < m_keys.Count; i++)
			{
				var key = m_keys[i];
				if (!string.IsNullOrEmpty(m_searchFilter) && key.IndexOf(m_searchFilter, StringComparison.OrdinalIgnoreCase) < 0)
					continue;
				hasVisible = true;
				DrawKeyCard(key);
			}

			if (!hasVisible)
			{
				EditorGUILayout.HelpBox("没有匹配的存档键", MessageType.Info);
			}
		}

		/// <summary>
		/// 绘制单个存档键卡片
		/// </summary>
		/// <param name="key">存档键。</param>
		private void DrawKeyCard(string key)
		{
			var isRegistered = m_registeredKeys.Contains(key);
			var isDirty = m_dirtyKeySet.Contains(key);
			m_diskInfos.TryGetValue(key, out var disk);

			if (!m_foldoutStates.TryGetValue(key, out var isOpen))
			{
				isOpen = true;
				m_foldoutStates[key] = true;
			}

			var diskText = disk != null && disk.m_DataExists ? FormatFileSize(disk.m_DataLength) : "无档";
			var foldoutOldColor = GUI.color;
			GUI.color = isDirty ? Color.yellow : Color.cyan;
			m_foldoutStates[key] = EditorGUILayout.Foldout(isOpen, $"{key} ｜ {(isRegistered ? "已注册" : "未注册")} ｜ {(isDirty ? "脏" : "干净")} ｜ {diskText}", true);
			GUI.color = foldoutOldColor;
			if (!m_foldoutStates[key]) return;

			EditorGUILayout.BeginVertical("box");
			DrawKeyMemoryState(key, isRegistered, isDirty);
			DrawKeyDiskState(key, disk);
			DrawKeyActions(key, isRegistered, disk);
			DrawKeyEditor(key);
			DrawKeyMessage(key);
			EditorGUILayout.EndVertical();
			EditorGUILayout.Separator();
		}

		/// <summary>
		/// 绘制单键的内存状态行
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="isRegistered">是否已注册提供者。</param>
		/// <param name="isDirty">是否脏。</param>
		private void DrawKeyMemoryState(string key, bool isRegistered, bool isDirty)
		{
			m_versions.TryGetValue(key, out var version);
			m_lastCommittedSequences.TryGetValue(key, out var lastCommitted);
			var lastCommittedText = lastCommitted > 0 ? lastCommitted.ToString() : "无";
			EditorGUILayout.LabelField(
				$"提供者：{(isRegistered ? "已注册" : "未注册")} ｜ 脏标记：{(isDirty ? "是" : "否")}（版本 {version}） ｜ 最近落盘序号：{lastCommittedText}（全局写盘序号 {m_writeSequence}）",
				EditorStyles.wordWrappedLabel);
		}

		/// <summary>
		/// 绘制单键的磁盘文件与文件头行
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="disk">磁盘文件快照（可为 null）。</param>
		private void DrawKeyDiskState(string key, KeyDiskInfo disk)
		{
			if (disk == null || (!disk.m_DataExists && !disk.m_BackupExists && !disk.m_TempExists && !disk.m_CorruptExists))
			{
				EditorGUILayout.LabelField("磁盘文件：无文件");
			}
			else
			{
				EditorGUILayout.LabelField($"磁盘文件：{BuildDiskFilesText(disk)}", EditorStyles.wordWrappedLabel);
			}

			if (disk != null && disk.m_DataExists)
			{
				if (disk.m_HeaderValid)
				{
					EditorGUILayout.LabelField($"文件头：版本 {disk.m_FormatVersion} ｜ 加密 {(disk.m_Encrypted ? "是" : "否")} ｜ 载荷 {disk.m_PayloadLength} B ｜ CRC 0x{disk.m_Crc32:X8}");
				}
				else
				{
					EditorGUILayout.LabelField($"文件头：{(string.IsNullOrEmpty(disk.m_HeaderError) ? "非法" : disk.m_HeaderError)}");
				}
			}

			if (m_loadStatuses.TryGetValue(key, out var status))
			{
				m_loadPayloadSizes.TryGetValue(key, out var payloadSize);
				EditorGUILayout.LabelField($"上次校验：{status}（载荷 {payloadSize} B）");
			}
		}

		/// <summary>
		/// 构建磁盘文件清单文案
		/// </summary>
		/// <param name="disk">磁盘文件快照。</param>
		/// <returns>文件清单文案。</returns>
		private static string BuildDiskFilesText(KeyDiskInfo disk)
		{
			var builder = new StringBuilder();
			if (disk.m_DataExists)
			{
				AppendSeparator(builder);
				builder.Append($"data {FormatFileSize(disk.m_DataLength)} {disk.m_DataWriteTime:HH:mm:ss}");
			}
			if (disk.m_BackupExists)
			{
				AppendSeparator(builder);
				builder.Append($"bak {FormatFileSize(disk.m_BackupLength)} {disk.m_BackupWriteTime:HH:mm:ss}");
			}
			if (disk.m_TempExists)
			{
				AppendSeparator(builder);
				builder.Append("tmp");
			}
			if (disk.m_CorruptExists)
			{
				AppendSeparator(builder);
				builder.Append("corrupt");
			}
			return builder.ToString();
		}

		/// <summary>
		/// 文件清单项之间追加分隔符
		/// </summary>
		/// <param name="builder">文本构建器。</param>
		private static void AppendSeparator(StringBuilder builder)
		{
			if (builder.Length > 0) builder.Append(" ｜ ");
		}

		/// <summary>
		/// 格式化字节数
		/// </summary>
		/// <param name="bytes">字节数。</param>
		/// <returns>可读大小文本。</returns>
		private static string FormatFileSize(long bytes)
		{
			if (bytes < BYTES_PER_KB) return $"{bytes} B";
			if (bytes < BYTES_PER_MB) return $"{bytes / (float)BYTES_PER_KB:F1} KB";
			return $"{bytes / (float)BYTES_PER_MB:F1} MB";
		}

		/// <summary>
		/// 绘制单键的操作按钮行
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="isRegistered">是否已注册提供者。</param>
		/// <param name="disk">磁盘文件快照（可为 null）。</param>
		private void DrawKeyActions(string key, bool isRegistered, KeyDiskInfo disk)
		{
			var hasData = disk != null && disk.m_DataExists;
			var hasBackup = disk != null && disk.m_BackupExists;

			EditorGUILayout.BeginHorizontal();
			using (new EditorGUI.DisabledScope(!isRegistered))
			{
				if (GUILayout.Button(new GUIContent("异步保存", "TryBuildDto 后调用 SaveService.SaveAsync"), GUILayout.Width(80))) DoSaveKey(key, true);
				if (GUILayout.Button(new GUIContent("同步保存", "TryBuildDto 后调用 SaveService.SaveSync"), GUILayout.Width(80))) DoSaveKey(key, false);
				if (GUILayout.Button(new GUIContent("编辑数据", "以 JSON 文本编辑该键当前数据快照，应用后写回运行时并落盘"), GUILayout.Width(80))) DoToggleEdit(key);
			}
			if (GUILayout.Button(new GUIContent("标记脏", "调用 SaveService.MarkDirty"), GUILayout.Width(70))) DoMarkDirty(key);
			if (GUILayout.Button(new GUIContent("校验读取", "调用 SaveFileStore.Read：主档损坏会被隔离为 .corrupt 并回退 .bak"), GUILayout.Width(80))) DoVerifyRead(key);
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.BeginHorizontal();
			using (new EditorGUI.DisabledScope(!hasData))
			{
				if (GUILayout.Button(new GUIContent("模拟损坏", "把 .data 最后一个字节取反，制造 CRC 校验失败（用于测试 .bak 回退）"), GUILayout.Width(80))) DoCorruptKey(key);
			}
			using (new EditorGUI.DisabledScope(!hasBackup))
			{
				if (GUILayout.Button(new GUIContent("恢复备份", "用 .bak 覆盖 .data"), GUILayout.Width(80))) DoRestoreBackup(key);
			}
			if (GUILayout.Button(new GUIContent("删除", "删除该键的 .data/.bak/.tmp/.corrupt 文件"), GUILayout.Width(70))) DoDeleteKey(key);
			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 绘制单键的 JSON 编辑区（编辑态打开时）
		/// </summary>
		/// <param name="key">存档键。</param>
		private void DrawKeyEditor(string key)
		{
			if (!m_editJsons.TryGetValue(key, out var json)) return;

			m_editDtoTypes.TryGetValue(key, out var dtoType);
			EditorGUILayout.HelpBox($"JSON 直接对应 {dtoType?.Name ?? "DTO"}；修改后点「应用并落盘」写回运行时并写盘。", MessageType.None);
			m_editJsons[key] = EditorGUILayout.TextArea(json, GUILayout.MinHeight(160f));

			if (m_editErrors.TryGetValue(key, out var error) && !string.IsNullOrEmpty(error))
			{
				EditorGUILayout.HelpBox(error, MessageType.Error);
			}

			EditorGUILayout.BeginHorizontal();
			if (GUILayout.Button("应用并落盘", GUILayout.Width(100))) DoApplyEdited(key);
			if (GUILayout.Button("取消", GUILayout.Width(70))) DoCloseEdit(key);
			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 绘制单键的操作结果消息
		/// </summary>
		/// <param name="key">存档键。</param>
		private void DrawKeyMessage(string key)
		{
			if (!m_actionMessages.TryGetValue(key, out var message)) return;
			if (string.IsNullOrEmpty(message)) return;
			EditorGUILayout.HelpBox(message, MessageType.Info);
		}

		#endregion

		#region 折叠与底栏

		/// <summary>
		/// 全部展开
		/// </summary>
		protected override void ExpandAll()
		{
			SetAllFoldouts(m_keys, m_foldoutStates, true);
		}

		/// <summary>
		/// 全部折叠
		/// </summary>
		protected override void CollapseAll()
		{
			SetAllFoldouts(m_keys, m_foldoutStates, false);
		}

		/// <summary>
		/// 绘制底部固定栏（全局危险操作）
		/// </summary>
		protected override void DrawBottomBar()
		{
			EditorGUILayout.BeginHorizontal();
			GUILayout.FlexibleSpace();
			if (GUILayout.Button(new GUIContent("删除所有存档", "删除 LocalData 目录下所有 .data/.bak/.tmp/.corrupt 文件"), GUILayout.Width(110)))
			{
				DoDeleteAll();
			}
			EditorGUILayout.EndHorizontal();
		}

		#endregion
	}
}
#endif

#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using AOT.Framework.Core.Log;
using AOT.Framework.ModuleSetting.Runtime;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;

// ReSharper disable once CheckNamespace
namespace FuFramework.Save.Editor
{
	/// <summary>
	/// 存档调试面板——非运行时（离线）模式分部：
	/// 不连接运行中的 SaveModule，通过反射直接构造 SaveFileStore / SaveService 读写磁盘存档文件。
	/// </summary>
	public sealed partial class SaveModuleWindow
	{
		/// <summary>
		/// 存档读取状态名：主档与备份都不存在（ELoadStatus.Missing）。
		/// </summary>
		private const string LOAD_STATUS_MISSING = "Missing";

		#region 离线状态字段

		/// <summary>
		/// SaveService.Load&lt;TDto&gt; 泛型方法定义（按 DTO 类型读取磁盘存档）。
		/// </summary>
		private MethodInfo m_loadSaveMethod;

		/// <summary>
		/// 存档目录名（SaveModule.DIR_SAVE，persistentDataPath 下的子目录）。
		/// </summary>
		private string m_dirSave = "LocalData";

		/// <summary>
		/// 离线构造的 SaveFileStore 实例（读盘/校验/写盘）。
		/// </summary>
		private object m_offlineStore;

		/// <summary>
		/// 离线构造的 SaveService 实例（按 DTO 反序列化与写盘）。
		/// </summary>
		private object m_offlineService;

		#endregion

		#region 离线反射

		/// <summary>
		/// 非运行时反射是否就绪：离线读写盘所需的类型/方法全部找到。
		/// </summary>
		/// <returns>全部就绪返回 true。</returns>
		private bool IsOfflineReflectionReady()
		{
			return m_saveModuleType != null
				&& m_saveServiceType != null
				&& m_saveFileStoreType != null
				&& m_loadSaveMethod != null
				&& m_saveSyncMethod != null
				&& m_readMethod != null;
		}

		/// <summary>
		/// 解析离线模式所需的反射成员缓存（由 EnsureReflection 的类型解析阶段调用）。
		/// </summary>
		private void EnsureOfflineReflection()
		{
			m_loadSaveMethod = m_saveServiceType.GetMethod("Load", BindingFlags.Public | BindingFlags.Instance);
			m_dirSave        = ReadConstString(m_saveModuleType, "DIR_SAVE", "LocalData");
		}

		/// <summary>
		/// 清空离线反射缓存与离线实例（ResetReflection 调用，避免持有已失效的热更实例）。
		/// </summary>
		private void ResetOfflineReflection()
		{
			m_loadSaveMethod = null;
			m_dirSave        = "LocalData";
			m_offlineStore   = null;
			m_offlineService = null;
		}

		#endregion

		#region 离线快照

		/// <summary>
		/// 重建离线快照：按编辑器存档加密配置构造离线读写实例，扫描存档键与磁盘文件状态。
		/// </summary>
		private void RefreshOfflineSnapshot()
		{
			m_serviceInstance           = null;
			m_lastAutoSaveTimeAvailable = false;
			m_writeSequence             = 0L;
			m_inFlight                  = 0;
			m_flushing                  = false;
			m_slotId                    = null;
			m_offlineStore              = null;
			m_offlineService            = null;
			m_registeredKeys.Clear();
			m_dirtyKeySet.Clear();
			m_versions.Clear();
			m_lastCommittedSequences.Clear();
			m_diskInfos.Clear();
			m_keys.Clear();

			var encryptKey = GetEditorSaveEncryptionKey();
			m_encryptEnabled  = !string.IsNullOrEmpty(encryptKey);
			m_encryptKeyReady = m_encryptEnabled;
			m_rootPath        = Path.Combine(Application.persistentDataPath, m_dirSave);

			m_offlineStore = CreateOfflineInstance(m_saveFileStoreType, new object[] { m_rootPath, m_encryptEnabled, encryptKey });
			if (m_offlineStore != null)
				m_offlineService = CreateOfflineInstance(m_saveServiceType, new object[] { m_offlineStore, null });

			CollectKeys();
			RefreshDiskInfos();
		}

		/// <summary>
		/// 取编辑器下引用的存档加密密钥（构建期烘焙的 EnvironmentConfig 资产；正常编辑器不存在时为空串）。
		/// </summary>
		/// <returns>存档加密密钥；未烘焙时为空串。</returns>
		private static string GetEditorSaveEncryptionKey()
		{
			var config = Resources.Load<EnvironmentConfig>("EnvironmentConfig/" + nameof(EnvironmentConfig));
			return config != null && !string.IsNullOrEmpty(config.SaveEncryptionKey) ? config.SaveEncryptionKey : string.Empty;
		}

		/// <summary>
		/// 通过反射构造离线实例；构造失败记错误日志并返回 null。
		/// </summary>
		/// <param name="type">目标类型。</param>
		/// <param name="args">构造参数。</param>
		/// <returns>构造出的实例；失败返回 null。</returns>
		private static object CreateOfflineInstance(Type type, object[] args)
		{
			if (type == null) return null;
			try
			{
				return Activator.CreateInstance(type, args);
			}
			catch (Exception e)
			{
				FuLogger.LogError($"离线创建 {type.Name} 失败：{e.InnerException?.Message ?? e.Message}");
				return null;
			}
		}

		#endregion

		#region 离线读写

		/// <summary>
		/// 通过离线 SaveService.Load&lt;TDto&gt; 读取磁盘存档并反序列化。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="dtoType">DTO 类型。</param>
		/// <param name="status">读取结果状态名。</param>
		/// <returns>反序列化得到的数据；读取或反序列化失败返回 null。</returns>
		private object LoadOfflineDto(string key, Type dtoType, out string status)
		{
			status = "未知";
			if (m_offlineService == null || m_loadSaveMethod == null || dtoType == null) return null;

			MethodInfo loadMethod;
			try
			{
				loadMethod = m_loadSaveMethod.MakeGenericMethod(dtoType);
			}
			catch (Exception e)
			{
				status = $"DTO 类型不满足泛型约束：{e.Message}";
				return null;
			}

			var args   = new object[] { key, null };
			var result = InvokeOrLog(loadMethod, m_offlineService, args, $"离线读取存档 {key} 失败");
			status = args[1]?.ToString() ?? "未知";
			return result;
		}

		/// <summary>
		/// 离线写盘：把 DTO 通过离线 SaveService.SaveSync 序列化并按存档格式写入磁盘。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="dto">待写入的数据。</param>
		/// <returns>是否写入成功。</returns>
		private bool SaveOfflineDto(string key, object dto)
		{
			if (m_offlineService == null) return false;
			var result = InvokeOrLog(m_saveSyncMethod, m_offlineService, new object[] { key, dto }, $"离线写盘存档 {key} 失败");
			return result is bool saved && saved;
		}

		#endregion

		#region 离线操作

		/// <summary>
		/// 离线模式切换编辑区：从磁盘读取存档并序列化为 JSON。
		/// </summary>
		/// <param name="key">存档键。</param>
		private void DoToggleEditOffline(string key)
		{
			if (m_editJsons.ContainsKey(key))
			{
				DoCloseEdit(key);
				return;
			}

			var dtoType = HotfixReflection.ResolveSaveDto(key);
			if (dtoType == null)
			{
				SetKeyMessage(key, $"未找到该键对应的 DTO 类型（约定 Hotfix.Game.LocalData.{key}Save）");
				return;
			}

			var dto = LoadOfflineDto(key, dtoType, out var status);
			if (dto == null)
			{
				SetKeyMessage(key, status == LOAD_STATUS_MISSING
					? "该键还没有存档文件，无法离线编辑"
					: $"读取磁盘存档失败：{status}");
				return;
			}

			try
			{
				m_editJsons[key]    = JsonConvert.SerializeObject(dto, Formatting.Indented);
				m_editDtoTypes[key] = dto.GetType();
				m_editErrors.Remove(key);
				Repaint();
			}
			catch (Exception e)
			{
				SetKeyMessage(key, $"序列化为 JSON 失败：{e.Message}");
			}
		}

		/// <summary>
		/// 离线模式应用编辑：把已反序列化的 DTO 直接写入磁盘（无运行时写回）。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="editedDto">已反序列化的 DTO。</param>
		private void ApplyEditedOffline(string key, object editedDto)
		{
			if (!SaveOfflineDto(key, editedDto))
			{
				m_editErrors[key] = "写入磁盘失败（详见 Console）";
				Repaint();
				return;
			}

			m_editErrors.Remove(key);
			SetKeyMessage(key, "已写入磁盘（非运行时）");
			m_refreshPending = true;
		}

		#endregion

		#region 离线绘制

		/// <summary>
		/// 绘制离线概览：存档根目录/打开目录/加密状态/离线模式提示
		/// </summary>
		private void DrawOfflineOverview()
		{
			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField($"存档根目录：{m_rootPath}", EditorStyles.wordWrappedLabel);
			if (GUILayout.Button(new GUIContent("打开目录", "在资源管理器里打开存档根目录，直接查看磁盘上的存档文件。"), GUILayout.Width(90)))
			{
				DoOpenFolder();
			}
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.LabelField($"非运行时（离线模式）：直接读写磁盘，不连接运行时模块 ｜ 加密：{BuildEncryptText()}", EditorStyles.wordWrappedLabel);

			if (!string.IsNullOrEmpty(m_globalMessage))
			{
				EditorGUILayout.HelpBox(m_globalMessage, MessageType.Info);
			}
		}

		/// <summary>
		/// 绘制离线模式单键操作行：运行时专属按钮置灰，磁盘操作照常可用
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="disk">磁盘文件快照（可为 null）。</param>
		private void DrawKeyActionsOffline(string key, KeyDiskInfo disk)
		{
			var hasData   = disk != null && disk.m_DataExists;
			var hasBackup = disk != null && disk.m_BackupExists;

			EditorGUILayout.BeginHorizontal();
			using (new EditorGUI.DisabledScope(true))
			{
				GUILayout.Button(new GUIContent("异步保存", "Play 模式专用：把该键当前的内存数据快照交给后台线程异步写进磁盘。非运行时没有运行时内存数据，按钮置灰不可用。"), GUILayout.Width(80));
				GUILayout.Button(new GUIContent("同步保存", "Play 模式专用：立即把该键当前的内存数据同步写进磁盘。非运行时没有运行时内存数据，按钮置灰不可用。"), GUILayout.Width(80));
			}
			if (GUILayout.Button(new GUIContent("编辑数据", "从磁盘读出该键的存档并显示成 JSON 文本；修改后点「应用并写盘」直接写回磁盘。"), GUILayout.Width(80))) DoToggleEdit(key);
			using (new EditorGUI.DisabledScope(true))
			{
				GUILayout.Button(new GUIContent("标记脏", "Play 模式专用：告诉运行时模块「这份内存数据有改动」，等自动保存或手动落盘时才写进磁盘。非运行时没有运行时内存状态，按钮置灰不可用。"), GUILayout.Width(70));
			}
			if (GUILayout.Button(new GUIContent("校验读取", "按存档格式完整读取一次磁盘文件：检查文件头、长度和 CRC 校验；主文件损坏会自动隔离成 .corrupt 并改用 .bak 备份。"), GUILayout.Width(80))) DoVerifyRead(key);
			EditorGUILayout.EndHorizontal();

			EditorGUILayout.BeginHorizontal();
			using (new EditorGUI.DisabledScope(!hasData))
			{
				if (GUILayout.Button(new GUIContent("模拟损坏", "故意把主存档文件的最后一个字节取反制造校验失败，用来测试「主文件损坏后能否自动回退到 .bak 备份」。"), GUILayout.Width(80))) DoCorruptKey(key);
			}
			using (new EditorGUI.DisabledScope(!hasBackup))
			{
				if (GUILayout.Button(new GUIContent("恢复备份", "用上一次保存留下的 .bak 备份文件覆盖当前主存档文件。"), GUILayout.Width(80))) DoRestoreBackup(key);
			}
			if (GUILayout.Button(new GUIContent("删除", "删除这个键在磁盘上的主存档 .data、备份 .bak、临时文件 .tmp 和损坏隔离文件 .corrupt（会先弹窗确认）。"), GUILayout.Width(70))) DoDeleteKey(key);
			EditorGUILayout.EndHorizontal();
		}

		#endregion
	}
}
#endif

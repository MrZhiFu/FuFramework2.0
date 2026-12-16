#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;

// ReSharper disable once CheckNamespace
namespace FuFramework.Save.Editor
{
	/// <summary>
	/// 存档调试面板——反射缓存与反射初始化分部。
	/// </summary>
	public sealed partial class SaveModuleWindow
	{
		#region 反射缓存

		/// <summary>
		/// SaveModule 热更类型。
		/// </summary>
		private Type m_saveModuleType;

		/// <summary>
		/// SaveService 热更类型。
		/// </summary>
		private Type m_saveServiceType;

		/// <summary>
		/// SaveFileStore 热更类型。
		/// </summary>
		private Type m_saveFileStoreType;

		/// <summary>
		/// SaveFileHeader 热更类型。
		/// </summary>
		private Type m_saveFileHeaderType;

		/// <summary>
		/// SaveModule 模块实例。
		/// </summary>
		private object m_moduleInstance;

		/// <summary>
		/// SaveModule.Service 属性。
		/// </summary>
		private PropertyInfo m_serviceProperty;

		/// <summary>
		/// SaveModule.Token 属性（异步操作令牌）。
		/// </summary>
		private PropertyInfo m_tokenProperty;

		/// <summary>
		/// SaveModule.m_lastAutoSaveTime 字段。
		/// </summary>
		private FieldInfo m_lastAutoSaveTimeField;

		/// <summary>
		/// SaveService.TryBuildDto 方法。
		/// </summary>
		private MethodInfo m_tryBuildDtoMethod;

		/// <summary>
		/// SaveService.TryApplyDto 方法。
		/// </summary>
		private MethodInfo m_tryApplyDtoMethod;

		/// <summary>
		/// SaveService.MarkDirty 方法。
		/// </summary>
		private MethodInfo m_markDirtyMethod;

		/// <summary>
		/// SaveService.SaveSync 方法。
		/// </summary>
		private MethodInfo m_saveSyncMethod;

		/// <summary>
		/// SaveService.SaveSyncAll 方法。
		/// </summary>
		private MethodInfo m_saveSyncAllMethod;

		/// <summary>
		/// SaveService.SaveAsync 方法（可选）。
		/// </summary>
		private MethodInfo m_saveAsyncMethod;

		/// <summary>
		/// SaveService.FlushDirtyAsync 方法（可选）。
		/// </summary>
		private MethodInfo m_flushDirtyAsyncMethod;

		/// <summary>
		/// SaveService.m_providers 字段。
		/// </summary>
		private FieldInfo m_providersField;

		/// <summary>
		/// SaveService.m_dirtyKeys 字段。
		/// </summary>
		private FieldInfo m_dirtyKeysField;

		/// <summary>
		/// SaveService.m_versions 字段。
		/// </summary>
		private FieldInfo m_versionsField;

		/// <summary>
		/// SaveService.m_lastCommittedSequences 字段。
		/// </summary>
		private FieldInfo m_lastCommittedSequencesField;

		/// <summary>
		/// SaveService.m_writeSequence 字段。
		/// </summary>
		private FieldInfo m_writeSequenceField;

		/// <summary>
		/// SaveService.m_inFlight 字段。
		/// </summary>
		private FieldInfo m_inFlightField;

		/// <summary>
		/// SaveService.m_flushing 字段（可选）。
		/// </summary>
		private FieldInfo m_flushingField;

		/// <summary>
		/// SaveService.m_store 字段。
		/// </summary>
		private FieldInfo m_storeField;

		/// <summary>
		/// SaveService.m_slotId 字段（可选）。
		/// </summary>
		private FieldInfo m_slotIdField;

		/// <summary>
		/// SaveService.m_lock 字段（可选，保护 providers/dirtyKeys/versions）。
		/// </summary>
		private FieldInfo m_lockField;

		/// <summary>
		/// SaveService.m_commitLock 字段（可选，保护 lastCommittedSequences）。
		/// </summary>
		private FieldInfo m_commitLockField;

		/// <summary>
		/// SaveFileStore.m_rootPath 字段。
		/// </summary>
		private FieldInfo m_rootPathField;

		/// <summary>
		/// SaveFileStore.m_enableEncrypt 字段（可选）。
		/// </summary>
		private FieldInfo m_enableEncryptField;

		/// <summary>
		/// SaveFileStore.m_encryptKey 字段（可选，只判断是否为空，不显示明文）。
		/// </summary>
		private FieldInfo m_encryptKeyField;

		/// <summary>
		/// SaveFileStore.Read 方法。
		/// </summary>
		private MethodInfo m_readMethod;

		/// <summary>
		/// 文件头长度（SaveFileHeader.SIZE）。
		/// </summary>
		private int m_headerSize;

		/// <summary>
		/// 加密标志位（SaveFileHeader.FLAG_ENCRYPTED）。
		/// </summary>
		private byte m_headerFlagEncrypted;

		/// <summary>
		/// 文件头中格式版本字段的偏移。
		/// </summary>
		private int m_offsetFormatVersion;

		/// <summary>
		/// 文件头中标志字段的偏移。
		/// </summary>
		private int m_offsetFlags;

		/// <summary>
		/// 文件头中载荷长度字段的偏移。
		/// </summary>
		private int m_offsetPayloadLength;

		/// <summary>
		/// 文件头中 CRC32 字段的偏移。
		/// </summary>
		private int m_offsetCrc32;

		/// <summary>
		/// 文件头魔数字节（SaveFileHeader.GetMagic() 结果）。
		/// </summary>
		private byte[] m_headerMagic;

		/// <summary>
		/// 自动保存间隔（秒）。
		/// </summary>
		private float m_autoSaveIntervalSeconds = 60f;

		/// <summary>
		/// 存档文件扩展名。
		/// </summary>
		private string m_fileExt = ".data";

		/// <summary>
		/// 临时文件后缀。
		/// </summary>
		private string m_tempSuffix = ".tmp";

		/// <summary>
		/// 备份文件后缀。
		/// </summary>
		private string m_backupSuffix = ".bak";

		/// <summary>
		/// 损坏隔离后缀。
		/// </summary>
		private string m_corruptSuffix = ".corrupt";

		/// <summary>
		/// SaveKeys 常量枚举结果（业务已知存档键）。
		/// </summary>
		private readonly List<string> m_saveKeyConstants = new();

		#endregion

		#region 快照数据

		/// <summary>
		/// 各存档键最近成功落盘的写盘序号。
		/// </summary>
		private readonly Dictionary<string, long> m_lastCommittedSequences = new(StringComparer.Ordinal);

		/// <summary>
		/// 各存档键磁盘文件快照。
		/// </summary>
		private readonly Dictionary<string, KeyDiskInfo> m_diskInfos = new(StringComparer.Ordinal);

		/// <summary>
		/// 当前 SaveService 实例。
		/// </summary>
		private object m_serviceInstance;

		/// <summary>
		/// 存档根目录路径。
		/// </summary>
		private string m_rootPath = string.Empty;

		/// <summary>
		/// 是否启用加密。
		/// </summary>
		private bool m_encryptEnabled;

		/// <summary>
		/// 加密密钥是否就绪（非空）。
		/// </summary>
		private bool m_encryptKeyReady;

		/// <summary>
		/// 最近一次自动保存的真实时间。
		/// </summary>
		private float m_lastAutoSaveTime;

		/// <summary>
		/// 是否成功读到自动保存时间字段。
		/// </summary>
		private bool m_lastAutoSaveTimeAvailable;

		/// <summary>
		/// 全局写盘序号。
		/// </summary>
		private long m_writeSequence;

		/// <summary>
		/// 在途异步写盘数量。
		/// </summary>
		private int m_inFlight;

		/// <summary>
		/// 是否正在批量落盘。
		/// </summary>
		private bool m_flushing;

		/// <summary>
		/// 存档槽标识（可为 null）。
		/// </summary>
		private string m_slotId;

		#endregion

		#region 反射初始化

		/// <summary>
		/// 确保反射缓存已初始化
		/// </summary>
		/// <returns>初始化成功返回 true</returns>
		protected override bool EnsureReflection()
		{
			if (Application.isPlaying ? IsReflectionReady() : IsOfflineReflectionReady()) return true;

			var saveModuleType = HotfixReflection.SaveModule;
			if (saveModuleType == null) return false;
			m_saveModuleType = saveModuleType;

			m_saveServiceType = HotfixReflection.SaveService;
			if (m_saveServiceType == null) return false;

			m_saveFileStoreType = HotfixReflection.SaveFileStore;
			if (m_saveFileStoreType == null) return false;

			m_saveFileHeaderType = HotfixReflection.SaveFileHeader;

			// SaveModule 成员
			m_serviceProperty       = m_saveModuleType.GetProperty("Service", BindingFlags.Public | BindingFlags.Instance);
			m_tokenProperty         = m_saveModuleType.GetProperty("Token", BindingFlags.Public | BindingFlags.Instance);
			m_lastAutoSaveTimeField = m_saveModuleType.GetField("m_lastAutoSaveTime", BindingFlags.NonPublic | BindingFlags.Instance);
			m_autoSaveIntervalSeconds = ReadConstFloat(m_saveModuleType, "AUTO_SAVE_INTERVAL_SECONDS", 60f);
			m_fileExt       = ReadConstString(m_saveModuleType, "FILE_EXT", ".data");
			m_tempSuffix    = ReadConstString(m_saveModuleType, "TEMP_SUFFIX", ".tmp");
			m_backupSuffix  = ReadConstString(m_saveModuleType, "BACKUP_SUFFIX", ".bak");
			m_corruptSuffix = ReadConstString(m_saveModuleType, "CORRUPT_SUFFIX", ".corrupt");

			// SaveService 成员
			m_tryBuildDtoMethod     = m_saveServiceType.GetMethod("TryBuildDto", BindingFlags.Public | BindingFlags.Instance);
			m_tryApplyDtoMethod     = m_saveServiceType.GetMethod("TryApplyDto", BindingFlags.Public | BindingFlags.Instance);
			m_markDirtyMethod       = m_saveServiceType.GetMethod("MarkDirty", BindingFlags.Public | BindingFlags.Instance);
			m_saveSyncMethod        = m_saveServiceType.GetMethod("SaveSync", BindingFlags.Public | BindingFlags.Instance);
			m_saveSyncAllMethod     = m_saveServiceType.GetMethod("SaveSyncAll", BindingFlags.Public | BindingFlags.Instance);
			m_saveAsyncMethod       = m_saveServiceType.GetMethod("SaveAsync", BindingFlags.Public | BindingFlags.Instance);
			m_flushDirtyAsyncMethod = m_saveServiceType.GetMethod("FlushDirtyAsync", BindingFlags.Public | BindingFlags.Instance);

			m_providersField              = m_saveServiceType.GetField("m_providers", BindingFlags.NonPublic | BindingFlags.Instance);
			m_dirtyKeysField              = m_saveServiceType.GetField("m_dirtyKeys", BindingFlags.NonPublic | BindingFlags.Instance);
			m_versionsField               = m_saveServiceType.GetField("m_versions", BindingFlags.NonPublic | BindingFlags.Instance);
			m_lastCommittedSequencesField = m_saveServiceType.GetField("m_lastCommittedSequences", BindingFlags.NonPublic | BindingFlags.Instance);
			m_writeSequenceField          = m_saveServiceType.GetField("m_writeSequence", BindingFlags.NonPublic | BindingFlags.Instance);
			m_inFlightField               = m_saveServiceType.GetField("m_inFlight", BindingFlags.NonPublic | BindingFlags.Instance);
			m_flushingField               = m_saveServiceType.GetField("m_flushing", BindingFlags.NonPublic | BindingFlags.Instance);
			m_storeField                  = m_saveServiceType.GetField("m_store", BindingFlags.NonPublic | BindingFlags.Instance);
			m_slotIdField                 = m_saveServiceType.GetField("m_slotId", BindingFlags.NonPublic | BindingFlags.Instance);
			m_lockField                   = m_saveServiceType.GetField("m_lock", BindingFlags.NonPublic | BindingFlags.Instance);
			m_commitLockField             = m_saveServiceType.GetField("m_commitLock", BindingFlags.NonPublic | BindingFlags.Instance);

			// SaveFileStore 成员
			m_rootPathField      = m_saveFileStoreType.GetField("m_rootPath", BindingFlags.NonPublic | BindingFlags.Instance);
			m_enableEncryptField = m_saveFileStoreType.GetField("m_enableEncrypt", BindingFlags.NonPublic | BindingFlags.Instance);
			m_encryptKeyField    = m_saveFileStoreType.GetField("m_encryptKey", BindingFlags.NonPublic | BindingFlags.Instance);
			m_readMethod         = m_saveFileStoreType.GetMethod("Read", BindingFlags.Public | BindingFlags.Instance);

			// SaveFileHeader 常量（用于只读解析文件头）
			if (m_saveFileHeaderType != null)
			{
				m_headerSize          = ReadConstInt(m_saveFileHeaderType, "SIZE", -1);
				m_headerFlagEncrypted = (byte)ReadConstInt(m_saveFileHeaderType, "FLAG_ENCRYPTED", 0x01);
				m_offsetFormatVersion = ReadConstInt(m_saveFileHeaderType, "OFFSET_FORMAT_VERSION", -1);
				m_offsetFlags         = ReadConstInt(m_saveFileHeaderType, "OFFSET_FLAGS", -1);
				m_offsetPayloadLength = ReadConstInt(m_saveFileHeaderType, "OFFSET_PAYLOAD_LENGTH", -1);
				m_offsetCrc32         = ReadConstInt(m_saveFileHeaderType, "OFFSET_CRC32", -1);

				var getMagic = m_saveFileHeaderType.GetMethod("GetMagic", BindingFlags.Public | BindingFlags.Static);
				if (getMagic != null)
				{
					try { m_headerMagic = getMagic.Invoke(null, null) as byte[]; }
					catch (Exception) { m_headerMagic = null; }
				}
			}
			else
			{
				m_headerSize = -1;
			}

			if (m_saveKeyConstants.Count == 0) CollectSaveKeyConstants();

			EnsureOfflineReflection();

			if (Application.isPlaying)
				m_moduleInstance = HotfixReflection.GetModuleInstance(m_saveModuleType);

			return Application.isPlaying ? IsReflectionReady() : IsOfflineReflectionReady();
		}

		/// <summary>
		/// 反射是否就绪：概览与卡片主视图所需的类型/成员全部找到。
		/// </summary>
		/// <returns>全部就绪返回 true。</returns>
		private bool IsReflectionReady()
		{
			return m_saveModuleType != null
				&& m_saveServiceType != null
				&& m_saveFileStoreType != null
				&& m_moduleInstance != null
				&& m_serviceProperty != null
				&& m_tryBuildDtoMethod != null
				&& m_tryApplyDtoMethod != null
				&& m_markDirtyMethod != null
				&& m_saveSyncMethod != null
				&& m_saveSyncAllMethod != null
				&& m_providersField != null
				&& m_dirtyKeysField != null
				&& m_versionsField != null
				&& m_lastCommittedSequencesField != null
				&& m_writeSequenceField != null
				&& m_inFlightField != null
				&& m_storeField != null
				&& m_rootPathField != null;
		}

		/// <summary>
		/// 重置反射缓存（停止运行时调用，避免持有失效的热更实例）
		/// </summary>
		protected override void ResetReflection()
		{
			m_saveModuleType    = null;
			m_saveServiceType   = null;
			m_saveFileStoreType = null;
			m_saveFileHeaderType = null;
			m_moduleInstance    = null;
			m_serviceInstance   = null;

			m_serviceProperty       = null;
			m_tokenProperty         = null;
			m_lastAutoSaveTimeField = null;
			m_tryBuildDtoMethod     = null;
			m_tryApplyDtoMethod     = null;
			m_markDirtyMethod       = null;
			m_saveSyncMethod        = null;
			m_saveSyncAllMethod     = null;
			m_saveAsyncMethod       = null;
			m_flushDirtyAsyncMethod = null;
			m_providersField              = null;
			m_dirtyKeysField              = null;
			m_versionsField               = null;
			m_lastCommittedSequencesField = null;
			m_writeSequenceField          = null;
			m_inFlightField               = null;
			m_flushingField               = null;
			m_storeField                  = null;
			m_slotIdField                 = null;
			m_rootPathField               = null;
			m_enableEncryptField          = null;
			m_encryptKeyField             = null;
			m_readMethod                  = null;
			m_headerSize                  = 0;
			m_headerFlagEncrypted         = 0;
			m_offsetFormatVersion         = 0;
			m_offsetFlags                 = 0;
			m_offsetPayloadLength         = 0;
			m_offsetCrc32                 = 0;
			m_headerMagic                 = null;

			m_saveKeyConstants.Clear();
			m_keys.Clear();
			m_registeredKeys.Clear();
			m_dirtyKeySet.Clear();
			m_versions.Clear();
			m_lastCommittedSequences.Clear();
			m_diskInfos.Clear();
			m_rootPath = string.Empty;
			m_encryptEnabled = false;
			m_encryptKeyReady = false;
			m_lastAutoSaveTimeAvailable = false;
			m_writeSequence = 0;
			m_inFlight = 0;
			m_flushing = false;
			m_slotId = null;

			m_editJsons.Clear();
			m_editDtoTypes.Clear();
			m_editErrors.Clear();
			m_actionMessages.Clear();
			m_loadStatuses.Clear();
			m_loadPayloadSizes.Clear();
			m_globalMessage = string.Empty;

			m_lockField = null;
			m_commitLockField = null;
			m_autoSaveIntervalSeconds = 60f;
			m_fileExt = ".data";
			m_tempSuffix = ".tmp";
			m_backupSuffix = ".bak";
			m_corruptSuffix = ".corrupt";
			m_refreshPending = false;
			ResetOfflineReflection();
		}

		#endregion
	}
}
#endif

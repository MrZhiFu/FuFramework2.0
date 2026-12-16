#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;

// ReSharper disable once CheckNamespace
namespace FuFramework.Save.Editor
{
	/// <summary>
	/// 存档调试面板——运行状态与磁盘快照读取分部。
	/// </summary>
	public sealed partial class SaveModuleWindow
	{
		#region 快照数据

		/// <summary>
		/// 单个存档键的磁盘文件快照。
		/// </summary>
		private sealed class KeyDiskInfo
		{
			/// <summary>
			/// 主档是否存在。
			/// </summary>
			public bool m_DataExists;

			/// <summary>
			/// 主档字节数。
			/// </summary>
			public long m_DataLength;

			/// <summary>
			/// 主档最后修改时间。
			/// </summary>
			public DateTime m_DataWriteTime;

			/// <summary>
			/// 备份是否存在。
			/// </summary>
			public bool m_BackupExists;

			/// <summary>
			/// 备份字节数。
			/// </summary>
			public long m_BackupLength;

			/// <summary>
			/// 备份最后修改时间。
			/// </summary>
			public DateTime m_BackupWriteTime;

			/// <summary>
			/// 临时文件是否存在。
			/// </summary>
			public bool m_TempExists;

			/// <summary>
			/// 损坏隔离文件是否存在。
			/// </summary>
			public bool m_CorruptExists;

			/// <summary>
			/// 文件头是否解析成功。
			/// </summary>
			public bool m_HeaderValid;

			/// <summary>
			/// 文件头格式版本。
			/// </summary>
			public int m_FormatVersion;

			/// <summary>
			/// 文件头加密标志。
			/// </summary>
			public bool m_Encrypted;

			/// <summary>
			/// 文件头载荷长度。
			/// </summary>
			public int m_PayloadLength;

			/// <summary>
			/// 文件头 CRC32。
			/// </summary>
			public uint m_Crc32;

			/// <summary>
			/// 文件头解析失败原因（null 表示无错误）。
			/// </summary>
			public string m_HeaderError;
		}

		/// <summary>
		/// 展示用存档键列表（已排序）。
		/// </summary>
		private readonly List<string> m_keys = new();

		/// <summary>
		/// 当前已注册提供者的键集合。
		/// </summary>
		private readonly HashSet<string> m_registeredKeys = new(StringComparer.Ordinal);

		/// <summary>
		/// 当前脏键集合。
		/// </summary>
		private readonly HashSet<string> m_dirtyKeySet = new(StringComparer.Ordinal);

		/// <summary>
		/// 各存档键脏版本号。
		/// </summary>
		private readonly Dictionary<string, int> m_versions = new(StringComparer.Ordinal);

		#endregion

		#region 快照读取

		/// <summary>
		/// 刷新动作（基类自动刷新到点与手动「刷新」触发）
		/// </summary>
		protected override void OnRefresh()
		{
			RefreshSnapshot();
		}

		/// <summary>
		/// 重建运行状态与磁盘文件快照（不调用业务 provider）
		/// </summary>
		private void RefreshSnapshot()
		{
			if (!Application.isPlaying)
			{
				RefreshOfflineSnapshot();
				return;
			}

			m_serviceInstance = null;
			m_registeredKeys.Clear();
			m_dirtyKeySet.Clear();
			m_versions.Clear();
			m_lastCommittedSequences.Clear();
			m_diskInfos.Clear();
			m_keys.Clear();

			if (m_moduleInstance == null) return;

			m_serviceInstance = m_serviceProperty?.GetValue(m_moduleInstance);

			m_lastAutoSaveTimeAvailable = false;
			if (m_lastAutoSaveTimeField != null && m_lastAutoSaveTimeField.GetValue(m_moduleInstance) is float lastAutoSaveTime)
			{
				m_lastAutoSaveTime = lastAutoSaveTime;
				m_lastAutoSaveTimeAvailable = true;
			}

			if (m_serviceInstance != null)
			{
				ReadServiceState();

				var store = m_storeField?.GetValue(m_serviceInstance);
				if (store != null)
				{
					m_rootPath = m_rootPathField?.GetValue(store) as string ?? string.Empty;
					m_encryptEnabled = m_enableEncryptField != null && m_enableEncryptField.GetValue(store) is bool enableEncrypt && enableEncrypt;
					var encryptKey = m_encryptKeyField?.GetValue(store) as string;
					m_encryptKeyReady = !string.IsNullOrEmpty(encryptKey);
				}
				else
				{
					m_rootPath = string.Empty;
					m_encryptEnabled = false;
					m_encryptKeyReady = false;
				}
			}

			CollectKeys();
			RefreshDiskInfos();
		}

		/// <summary>
		/// 读取 SaveService 的内部状态到快照
		/// </summary>
		private void ReadServiceState()
		{
			ReadProviderAndDirtyState();
			ReadLastCommittedSequencesState();

			m_writeSequence = m_writeSequenceField != null ? Convert.ToInt64(m_writeSequenceField.GetValue(m_serviceInstance)) : 0L;
			m_inFlight      = m_inFlightField != null ? Convert.ToInt32(m_inFlightField.GetValue(m_serviceInstance)) : 0;
			m_flushing      = m_flushingField != null && m_flushingField.GetValue(m_serviceInstance) is bool flushing && flushing;
			m_slotId        = m_slotIdField?.GetValue(m_serviceInstance) as string;
		}

		/// <summary>
		/// 读取 providers / dirtyKeys / versions（在 SaveService.m_lock 内执行）
		/// </summary>
		private void ReadProviderAndDirtyState()
		{
			var syncLock = m_lockField?.GetValue(m_serviceInstance);
			if (syncLock == null)
			{
				ReadProviderAndDirtyStateCore();
				return;
			}

			lock (syncLock)
			{
				ReadProviderAndDirtyStateCore();
			}
		}

		/// <summary>
		/// 读取 providers / dirtyKeys / versions 的实际枚举
		/// </summary>
		private void ReadProviderAndDirtyStateCore()
		{
			var providers = m_providersField?.GetValue(m_serviceInstance) as IDictionary;
			if (providers != null)
			{
				foreach (DictionaryEntry pair in providers)
				{
					if (pair.Key is string key) m_registeredKeys.Add(key);
				}
			}

			var dirtyKeys = m_dirtyKeysField?.GetValue(m_serviceInstance) as IEnumerable;
			if (dirtyKeys != null)
			{
				foreach (var item in dirtyKeys)
				{
					if (item is string key) m_dirtyKeySet.Add(key);
				}
			}

			var versions = m_versionsField?.GetValue(m_serviceInstance) as IDictionary;
			if (versions != null)
			{
				foreach (DictionaryEntry pair in versions)
				{
					if (pair.Key is string key && pair.Value is int version) m_versions[key] = version;
				}
			}
		}

		/// <summary>
		/// 读取 lastCommittedSequences（在 SaveService.m_commitLock 内执行）
		/// </summary>
		private void ReadLastCommittedSequencesState()
		{
			var commitLock = m_commitLockField?.GetValue(m_serviceInstance);
			if (commitLock == null) return;

			lock (commitLock)
			{
				var lastCommitted = m_lastCommittedSequencesField?.GetValue(m_serviceInstance) as IDictionary;
				if (lastCommitted == null) return;

				foreach (DictionaryEntry pair in lastCommitted)
				{
					if (pair.Key is string key && pair.Value is long sequence) m_lastCommittedSequences[key] = sequence;
				}
			}
		}

		/// <summary>
		/// 汇总展示用存档键：SaveKeys 常量 ∪ 已注册键 ∪ 脏键 ∪ 磁盘文件名推导键
		/// </summary>
		private void CollectKeys()
		{
			var keySet = new HashSet<string>(StringComparer.Ordinal);

			for (var i = 0; i < m_saveKeyConstants.Count; i++) keySet.Add(m_saveKeyConstants[i]);
			foreach (var key in m_registeredKeys) keySet.Add(key);
			foreach (var key in m_dirtyKeySet) keySet.Add(key);

			var slotDir = GetSlotDirectory();
			if (!string.IsNullOrEmpty(slotDir) && Directory.Exists(slotDir))
			{
				string[] files;
				try
				{
					files = Directory.GetFiles(slotDir);
				}
				catch (Exception)
				{
					files = null;
				}

				if (files != null)
				{
					for (var i = 0; i < files.Length; i++)
					{
						var key = TryStripKeySuffix(Path.GetFileName(files[i]));
						if (key != null) keySet.Add(key);
					}
				}
			}

			m_keys.AddRange(keySet);
			m_keys.Sort(StringComparer.Ordinal);
		}

		/// <summary>
		/// 刷新各存档键的磁盘文件快照与文件头被动解析
		/// </summary>
		private void RefreshDiskInfos()
		{
			var slotDir = GetSlotDirectory();
			if (string.IsNullOrEmpty(slotDir)) return;

			for (var i = 0; i < m_keys.Count; i++)
			{
				var key = m_keys[i];
				var info = new KeyDiskInfo();
				var dataPath = Path.Combine(slotDir, key + m_fileExt);

				if (File.Exists(dataPath))
				{
					var fileInfo = new FileInfo(dataPath);
					info.m_DataExists = true;
					info.m_DataLength = fileInfo.Length;
					info.m_DataWriteTime = fileInfo.LastWriteTime;
					TryParseHeader(dataPath, info);
				}

				var backupPath = dataPath + m_backupSuffix;
				if (File.Exists(backupPath))
				{
					var fileInfo = new FileInfo(backupPath);
					info.m_BackupExists = true;
					info.m_BackupLength = fileInfo.Length;
					info.m_BackupWriteTime = fileInfo.LastWriteTime;
				}

				info.m_TempExists = File.Exists(dataPath + m_tempSuffix);
				info.m_CorruptExists = File.Exists(dataPath + m_corruptSuffix);
				m_diskInfos[key] = info;
			}
		}

		/// <summary>
		/// 从文件名剥离 .corrupt/.bak/.tmp/.data 后缀得到存档键
		/// </summary>
		/// <param name="fileName">文件名（不含目录）。</param>
		/// <returns>存档键；不匹配返回 null。</returns>
		private string TryStripKeySuffix(string fileName)
		{
			if (string.IsNullOrEmpty(fileName)) return null;

			var name = fileName;
			if (!string.IsNullOrEmpty(m_corruptSuffix) && name.EndsWith(m_corruptSuffix, StringComparison.Ordinal))
				name = name.Substring(0, name.Length - m_corruptSuffix.Length);
			else if (!string.IsNullOrEmpty(m_backupSuffix) && name.EndsWith(m_backupSuffix, StringComparison.Ordinal))
				name = name.Substring(0, name.Length - m_backupSuffix.Length);
			else if (!string.IsNullOrEmpty(m_tempSuffix) && name.EndsWith(m_tempSuffix, StringComparison.Ordinal))
				name = name.Substring(0, name.Length - m_tempSuffix.Length);

			if (string.IsNullOrEmpty(m_fileExt) || !name.EndsWith(m_fileExt, StringComparison.Ordinal)) return null;

			var key = name.Substring(0, name.Length - m_fileExt.Length);
			return key.Length > 0 ? key : null;
		}

		/// <summary>
		/// 只读解析 .data 文件头（不触发隔离/回退副作用）
		/// </summary>
		/// <param name="dataPath">主档路径。</param>
		/// <param name="info">磁盘文件快照（写入文件头字段）。</param>
		private void TryParseHeader(string dataPath, KeyDiskInfo info)
		{
			if (m_headerSize <= 0
				|| m_offsetFormatVersion < 0 || m_offsetFlags < 0 || m_offsetPayloadLength < 0 || m_offsetCrc32 < 0
				|| m_offsetFormatVersion >= m_headerSize || m_offsetFlags >= m_headerSize
				|| m_offsetPayloadLength + 4 > m_headerSize || m_offsetCrc32 + 4 > m_headerSize)
			{
				info.m_HeaderError = "文件头常量未就绪";
				return;
			}

			try
			{
				using (var stream = File.OpenRead(dataPath))
				{
					if (stream.Length < m_headerSize)
					{
						info.m_HeaderError = $"文件不足 {m_headerSize} 字节";
						return;
					}

					var bytes = new byte[m_headerSize];
					var read = stream.Read(bytes, 0, m_headerSize);
					if (read < m_headerSize)
					{
						info.m_HeaderError = "读取文件头失败";
						return;
					}

					if (m_headerMagic != null)
					{
						for (var i = 0; i < m_headerMagic.Length && i < bytes.Length; i++)
						{
							if (bytes[i] == m_headerMagic[i]) continue;
							info.m_HeaderError = "魔数不匹配";
							return;
						}
					}

					info.m_FormatVersion = bytes[m_offsetFormatVersion];
					var flags = bytes[m_offsetFlags];
					info.m_Encrypted = (flags & m_headerFlagEncrypted) != 0;
					info.m_PayloadLength = BitConverter.ToInt32(bytes, m_offsetPayloadLength);
					info.m_Crc32 = BitConverter.ToUInt32(bytes, m_offsetCrc32);
					info.m_HeaderValid = true;
				}
			}
			catch (Exception)
			{
				info.m_HeaderError = "读取文件头异常";
			}
		}

		/// <summary>
		/// 取得存档槽目录（根目录 + 可选槽标识）
		/// </summary>
		/// <returns>存档文件所在目录。</returns>
		private string GetSlotDirectory()
		{
			if (string.IsNullOrEmpty(m_rootPath)) return string.Empty;
			return string.IsNullOrEmpty(m_slotId) ? m_rootPath : Path.Combine(m_rootPath, m_slotId);
		}

		/// <summary>
		/// 枚举 SaveKeys 静态字符串常量到已知键列表
		/// </summary>
		private void CollectSaveKeyConstants()
		{
			m_saveKeyConstants.Clear();
			var saveKeysType = HotfixReflection.SaveKeys;
			if (saveKeysType == null) return;

			var fields = saveKeysType.GetFields(BindingFlags.Public | BindingFlags.Static);
			for (var i = 0; i < fields.Length; i++)
			{
				if (!fields[i].IsLiteral || fields[i].FieldType != typeof(string)) continue;
				var value = fields[i].GetValue(null) as string;
				if (!string.IsNullOrEmpty(value)) m_saveKeyConstants.Add(value);
			}
		}

		/// <summary>
		/// 读取静态字符串常量（找不到时返回兜底值）
		/// </summary>
		/// <param name="type">目标类型。</param>
		/// <param name="fieldName">常量字段名。</param>
		/// <param name="fallback">兜底值。</param>
		/// <returns>常量值或兜底值。</returns>
		private static string ReadConstString(Type type, string fieldName, string fallback)
		{
			var field = type.GetField(fieldName, BindingFlags.Public | BindingFlags.Static);
			var value = field?.GetValue(null) as string;
			return string.IsNullOrEmpty(value) ? fallback : value;
		}

		/// <summary>
		/// 读取静态整型常量（找不到或异常时返回兜底值）
		/// </summary>
		/// <param name="type">目标类型。</param>
		/// <param name="fieldName">常量字段名。</param>
		/// <param name="fallback">兜底值。</param>
		/// <returns>常量值或兜底值。</returns>
		private static int ReadConstInt(Type type, string fieldName, int fallback)
		{
			var field = type.GetField(fieldName, BindingFlags.Public | BindingFlags.Static);
			if (field == null) return fallback;
			try { return Convert.ToInt32(field.GetValue(null)); }
			catch (Exception) { return fallback; }
		}

		/// <summary>
		/// 读取静态浮点常量（找不到或异常时返回兜底值）
		/// </summary>
		/// <param name="type">目标类型。</param>
		/// <param name="fieldName">常量字段名。</param>
		/// <param name="fallback">兜底值。</param>
		/// <returns>常量值或兜底值。</returns>
		private static float ReadConstFloat(Type type, string fieldName, float fallback)
		{
			var field = type.GetField(fieldName, BindingFlags.Public | BindingFlags.Static);
			if (field == null) return fallback;
			try { return Convert.ToSingle(field.GetValue(null)); }
			catch (Exception) { return fallback; }
		}

		#endregion
	}
}
#endif

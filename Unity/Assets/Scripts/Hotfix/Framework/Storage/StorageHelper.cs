using System;
using System.IO;
using UnityEngine;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using UtilityAOT = AOT.Framework.Core.Utility.UtilityAOT;
using System.Collections.Generic;
using Utility = Hotfix.Framework.Core.Utility;

namespace Hotfix.Framework.Storage
{
	/// <summary>
	/// 本地数据存储辅助器（每实例对应一个数据文件）：加载/保存数据，读写与序列化/反序列化数据项。
	/// </summary>
	public class StorageHelper
	{
		/// <summary>
		/// 浮点相等判定容差。
		/// 勿用 float.Epsilon/double.Epsilon（均为最小非零次正规数），Math.Abs(a - b) &lt; Epsilon 实际等价于精确相等。
		/// </summary>
		private const float FLOAT_COMPARE_EPSILON = 1e-6f;

		/// <summary>
		/// 双精度相等判定容差（同 FLOAT_COMPARE_EPSILON 说明）。
		/// </summary>
		private const double DOUBLE_COMPARE_EPSILON = 1e-12;

		/// <summary>
		/// 保存时先写的临时文件后缀：与目标文件同目录，写完经替换转正。
		/// </summary>
		internal const string TEMP_FILE_SUFFIX = ".tmp";

		/// <summary>
		/// 替换目标文件时保留的上一份存档后缀（File.Replace 的备份文件）。
		/// </summary>
		internal const string BACKUP_FILE_SUFFIX = ".bak";

		/// <summary>
		/// 文件名
		/// </summary>
		public string FileName { get; private set; }

		/// <summary>
		/// 数据存储文件路径。
		/// </summary>
		public string FilePath { get; private set; }

		/// <summary>
		/// 待保存的数据。
		/// </summary>
		public Data Data { get; private set; }

		/// <summary>
		/// 数据序列化器。
		/// </summary>
		public FuSerializer<Data> Serializer { get; private set; }

		/// <summary>
		/// 数据是否被修改（脏数据标记）
		/// </summary>
		public bool IsDirty { get; private set; }

		/// <summary>
		/// 是否启用自动保存
		/// </summary>
		public bool EnableAutoSave { get; set; } = true;

		/// <summary>
		/// 自动保存间隔时间（秒）
		/// </summary>
		public float AutoSaveInterval { get; set; } = 300f; // 默认5分钟

		/// <summary>
		/// 是否启用加密
		/// </summary>
		public bool EnableEncryption { get; private set; }

		/// <summary>
		/// 加密密钥
		/// </summary>
		public string EncryptKey { get; private set; }

		/// <summary>
		/// 最后保存时间
		/// </summary>
		private float m_lastSaveTime;

		/// <summary>
		/// 获取数据项数量。
		/// </summary>
		public int Count => Data?.Count ?? 0;

		/// <summary>
		/// 初始化数据辅助器
		/// </summary>
		/// <param name="fileName">文件名</param>
		/// <param name="enableAutoSave">是否启用自动保存</param>
		/// <param name="autoSaveInterval">自动保存间隔时间（秒）</param>
		/// <param name="enableEncryption">是否启用加密</param>
		/// <param name="encryptKey">加密密钥</param>
		public void Init(string fileName, bool enableAutoSave, float autoSaveInterval, bool enableEncryption = false, string encryptKey = null)
		{
			if (string.IsNullOrEmpty(fileName))
			{
				FuLogger.LogError("文件名为空，已忽略本次初始化");
				return;
			}

			FileName = fileName;
			var path = Path.Combine(Application.persistentDataPath, StorageModule.DIR_ROOT, fileName);
			FilePath = UtilityAOT.Path.GetRegularPath(path);

			Data = new Data();

			Serializer = new DataSerializer();
			Serializer.RegisterSerializeCallback(0, DefaultSerializeCallback);
			Serializer.RegisterDeserializeCallback(0, DefaultDeserializeCallback);

			m_lastSaveTime   = Time.realtimeSinceStartup;
			IsDirty          = false;
			EnableAutoSave   = enableAutoSave;
			AutoSaveInterval = autoSaveInterval;
			EnableEncryption = enableEncryption;
			EncryptKey       = encryptKey;
		}

		/// <summary>
		/// 更新自动保存逻辑
		/// </summary>
		public void UpdateAutoSave()
		{
			if (!EnableAutoSave || !IsDirty) return;

			var currentTime = Time.realtimeSinceStartup;
			if (currentTime - m_lastSaveTime >= AutoSaveInterval)
			{
				FuLogger.LogInfo($"自动保存数据文件: {FileName}");
				Save();
			}
		}

		/// <summary>
		/// 默认序列化数据回调函数。
		/// </summary>
		private bool DefaultSerializeCallback(Stream stream, Data data)
		{
			Data.Serialize(stream);
			return true;
		}

		/// <summary>
		/// 默认反序列化数据回调函数。
		/// </summary>
		private Data DefaultDeserializeCallback(Stream stream)
		{
			Data.Deserialize(stream);
			return Data;
		}

		/// <summary>
		/// 加载数据。
		/// </summary>
		/// <returns>是否加载数据成功。</returns>
		public bool Load()
		{
			try
			{
				if (!File.Exists(FilePath))
				{
					FuLogger.LogWarning($"加载数据文件失败，文件不存在: {FileName}");
					return false;
				}

				using var fileStream = new FileStream(FilePath, FileMode.Open, FileAccess.Read);

				// 如果启用加密，先解密数据
				if (EnableEncryption && !string.IsNullOrEmpty(EncryptKey))
				{
					// 读取加密的字节数据
					using var memoryStream = new MemoryStream();
					fileStream.CopyTo(memoryStream);
					var encryptedBytes = memoryStream.ToArray();

					// 解密数据
					var decryptedBytes = Utility.Encryption.Aes.AesDecrypt(encryptedBytes, EncryptKey);

					// 使用解密后的数据创建新的流进行反序列化
					using var decryptedStream = new MemoryStream(decryptedBytes);
					Serializer.Deserialize(decryptedStream);
				}
				else
				{
					// 未启用加密，直接反序列化
					Serializer.Deserialize(fileStream);
				}

				FuLogger.LogInfo($"加载数据文件成功: {FileName}");
				return true;
			}
			catch (Exception exception)
			{
				FuLogger.LogError($"加载数据文件失败 {FileName}：'{exception}'.");
				return false;
			}
		}

		/// <summary>
		/// 保存数据。
		/// </summary>
		/// <returns>是否保存数据成功。</returns>
		public bool Save()
		{
			try
			{
				if (!IsDirty) return true;

				// 确保目录存在
				var directory = Path.GetDirectoryName(FilePath);
				if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
				{
					Directory.CreateDirectory(directory);
				}

				// 先序列化到内存：Data.Serialize 内部会销毁传入的流，写进文件流后无法再 Flush(true) 确保落盘
				using var memoryStream = new MemoryStream();
				var       result       = Serializer.Serialize(memoryStream, Data);
				if (!result)
				{
					FuLogger.LogWarning($"序列化数据失败: {FileName}");
					return false;
				}

				var dataBytes = memoryStream.ToArray();
				var encrypted = EnableEncryption && !string.IsNullOrEmpty(EncryptKey);
				if (encrypted)
				{
					// 加密数据
					dataBytes = Utility.Encryption.Aes.AesEncrypt(dataBytes, EncryptKey);
				}

				// 先写临时文件再整体替换，避免写到一半被中断时把原存档写坏
				WriteFileAtomic(dataBytes);

				if (encrypted)
					FuLogger.LogInfo($"保存数据文件成功（已加密）: {FileName}");
				else
					FuLogger.LogInfo($"保存数据文件成功: {FileName}");

				IsDirty        = false;                     // 清除脏数据标记
				m_lastSaveTime = Time.realtimeSinceStartup; // 更新最后保存时间
				return true;
			}
			catch (Exception exception)
			{
				FuLogger.LogWarning($"保存数据文件失败 {FileName}：'{exception}'.");
				return false;
			}
		}

		/// <summary>
		/// 原子写文件：先写同目录临时文件并落盘，再整体替换目标文件。
		/// </summary>
		/// <param name="content">要写入的字节内容。</param>
		private void WriteFileAtomic(byte[] content)
		{
			var tempPath   = FilePath + TEMP_FILE_SUFFIX;
			var backupPath = FilePath + BACKUP_FILE_SUFFIX;
			try
			{
				using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write))
				{
					fileStream.Write(content, 0, content.Length);
					fileStream.Flush(true);
				}

				// 目标已存在走替换（上一份保留为 .bak），否则直接移动；两者都不会让目标文件停在半写状态
				if (File.Exists(FilePath))
				{
					try
					{
						File.Replace(tempPath, FilePath, backupPath);
					}
					catch (PlatformNotSupportedException)
					{
						// 平台无 File.Replace 时走可恢复的两段改名降级
						ReplaceByRename(tempPath, backupPath);
					}
					catch (NotSupportedException)
					{
						// 同上，兜底其它 NotSupported 变体（PlatformNotSupportedException 已在上方先捕获）
						ReplaceByRename(tempPath, backupPath);
					}
				}
				else
				{
					File.Move(tempPath, FilePath);
				}
			}
			catch
			{
				// 失败时原文件保持不动，只清理临时文件；清理失败忽略，不掩盖原始异常
				try
				{
					if (File.Exists(tempPath)) File.Delete(tempPath);
				}
				catch
				{
					// ignored
				}

				throw;
			}
		}

		/// <summary>
		/// 平台不支持 File.Replace 时的降级替换：旧档先转备份，再移入新档；新档移入失败则把旧档还原。
		/// </summary>
		/// <param name="tempPath">新档临时文件路径。</param>
		/// <param name="backupPath">旧档备份文件路径。</param>
		private void ReplaceByRename(string tempPath, string backupPath)
		{
			// 两次改名之间目标文件短暂缺失，但 .bak 始终保留上一份，可人工/代码恢复
			if (File.Exists(backupPath)) File.Delete(backupPath);
			File.Move(FilePath, backupPath);
			try
			{
				File.Move(tempPath, FilePath);
			}
			catch
			{
				// 新档移入失败：把旧档还原回去，保持目标可读
				try
				{
					File.Move(backupPath, FilePath);
				}
				catch
				{
					// 还原失败时保留 bak，交给人工恢复
				}

				throw;
			}
		}

		/// <summary>
		/// 获取所有数据项的名称。
		/// </summary>
		/// <returns>所有数据项的名称。</returns>
		public string[] GetAllDataNames() => Data.GetAllDataNames();

		/// <summary>
		/// 获取所有数据项的名称。
		/// </summary>
		/// <param name="results">所有数据项的名称。</param>
		public void GetAllDataNames(List<string> results) => Data.GetAllDataNames(results);

		/// <summary>
		/// 检查是否存在指定数据项。
		/// </summary>
		/// <param name="dataName">要检查数据项的名称。</param>
		/// <returns>指定的数据项是否存在。</returns>
		public bool HasData(string dataName) => Data.HasData(dataName);

		/// <summary>
		/// 移除指定数据项。
		/// </summary>
		/// <param name="dataName">要移除数据项的名称。</param>
		/// <returns>是否移除指定数据项成功。</returns>
		public bool RemoveData(string dataName)
		{
			var result = Data.RemoveData(dataName);
			if (result)
				IsDirty = true;
			return result;
		}

		/// <summary>
		/// 清空所有数据项。
		/// </summary>
		public void RemoveAllData()
		{
			Data.RemoveAllData();
			IsDirty = true;
		}


		#region Get

		/// <summary>
		/// 从指定数据项中读取布尔值。
		/// </summary>
		/// <param name="dataName">要获取数据项的名称。</param>
		/// <param name="defaultValue">当指定的数据项不存在时，返回此默认值。</param>
		/// <returns>读取的布尔值。</returns>
		public bool GetBool(string dataName, bool defaultValue = false) => Data.GetBool(dataName, defaultValue);

		/// <summary>
		/// 从指定数据项中读取整数值。
		/// </summary>
		/// <param name="dataName">要获取数据项的名称。</param>
		/// <param name="defaultValue">当指定的数据项不存在时，返回此默认值。</param>
		/// <returns>读取的整数值。</returns>
		public int GetInt(string dataName, int defaultValue = 0) => Data.GetInt(dataName, defaultValue);

		/// <summary>
		/// 从指定数据项中读取长整数值。
		/// </summary>
		/// <param name="dataName">数据项名称。</param>
		/// <param name="defaultValue">数据项不存在时返回的默认值。</param>
		public long GetLong(string dataName, long defaultValue = 0) => Data.GetLong(dataName, defaultValue);

		/// <summary>
		/// 从指定数据项中读取浮点数值。
		/// </summary>
		/// <param name="dataName">要获取数据项的名称。</param>
		/// <param name="defaultValue">当指定的数据项不存在时，返回此默认值。</param>
		/// <returns>读取的浮点数值。</returns>
		public float GetFloat(string dataName, float defaultValue = 0) => Data.GetFloat(dataName, defaultValue);

		/// <summary>
		/// 从指定数据项中读取双精度浮点数值。
		/// </summary>
		/// <param name="dataName">数据项名称。</param>
		/// <param name="defaultValue">数据项不存在时返回的默认值。</param>
		public double GetDouble(string dataName, double defaultValue = 0) => Data.GetDouble(dataName, defaultValue);

		/// <summary>
		/// 从指定数据项中读取字符串值。
		/// </summary>
		/// <param name="dataName">要获取数据项的名称。</param>
		/// <param name="defaultValue">当指定的数据项不存在时，返回此默认值。</param>
		/// <returns>读取的字符串值。</returns>
		public string GetString(string dataName, string defaultValue = null) => Data.GetString(dataName, defaultValue);

		/// <summary>
		/// 从指定数据项中读取对象。
		/// </summary>
		/// <typeparam name="T">要读取对象的类型。</typeparam>
		/// <param name="dataName">要获取数据项的名称。</param>
		/// <returns>读取的对象。</returns>
		public T GetObject<T>(string dataName)
		{
			var json = GetString(dataName);
			if (json.IsNullOrWhiteSpace()) return default;
			return UtilityAOT.Json.ToObject<T>(json);
		}

		/// <summary>
		/// 从指定数据项中读取对象。
		/// </summary>
		/// <param name="objectType">要读取对象的类型。</param>
		/// <param name="dataName">要获取数据项的名称。</param>
		/// <returns>读取的对象。</returns>
		public object GetObject(Type objectType, string dataName)
		{
			var json = GetString(dataName);
			if (json.IsNullOrWhiteSpace()) return null;
			return UtilityAOT.Json.ToObject(objectType, json);
		}

		#endregion

		#region Set

		/// <summary>
		/// 向指定数据项写入布尔值。
		/// </summary>
		/// <remarks>
		/// 键不存在时必写：缺失键的 Get 默认值（false）与写入值相同会被"值相同"早退吞掉，导致新键永不落盘。
		/// </remarks>
		/// <param name="dataName">要写入数据项的名称。</param>
		/// <param name="value">要写入的布尔值。</param>
		public void SetBool(string dataName, bool value)
		{
			if (Data.HasData(dataName) && Data.GetBool(dataName) == value) return;
			Data.SetBool(dataName, value);
			IsDirty = true;
		}

		/// <summary>
		/// 向指定数据项写入整数值。
		/// </summary>
		/// <remarks>
		/// 键不存在时必写：缺失键的 Get 默认值（0）与写入值相同会被"值相同"早退吞掉，导致新键永不落盘。
		/// </remarks>
		/// <param name="dataName">要写入数据项的名称。</param>
		/// <param name="value">要写入的整数值。</param>
		public void SetInt(string dataName, int value)
		{
			if (Data.HasData(dataName) && Data.GetInt(dataName) == value) return;
			Data.SetInt(dataName, value);
			IsDirty = true;
		}

		/// <summary>
		/// 向指定数据项写入长整数值。
		/// </summary>
		/// <remarks>
		/// 键不存在时必写：缺失键的 Get 默认值（0）与写入值相同会被"值相同"早退吞掉，导致新键永不落盘。
		/// </remarks>
		/// <param name="dataName">数据项名称。</param>
		/// <param name="value">要写入的值。</param>
		public void SetLong(string dataName, long value)
		{
			if (Data.HasData(dataName) && Data.GetLong(dataName) == value) return;
			Data.SetLong(dataName, value);
			IsDirty = true;
		}

		/// <summary>
		/// 向指定数据项写入浮点数值。
		/// </summary>
		/// <remarks>
		/// 键不存在时必写：缺失键的 Get 默认值（0）与写入值相同会被近似相等早退吞掉，导致新键永不落盘。
		/// </remarks>
		/// <param name="dataName">要写入数据项的名称。</param>
		/// <param name="value">要写入的浮点数值。</param>
		public void SetFloat(string dataName, float value)
		{
			if (Data.HasData(dataName) && Math.Abs(Data.GetFloat(dataName) - value) < FLOAT_COMPARE_EPSILON) return;
			Data.SetFloat(dataName, value);
			IsDirty = true;
		}

		/// <summary>
		/// 向指定数据项写入双精度浮点数值。
		/// </summary>
		/// <remarks>
		/// 键不存在时必写：缺失键的 Get 默认值（0）与写入值相同会被近似相等早退吞掉，导致新键永不落盘。
		/// </remarks>
		/// <param name="dataName">数据项名称。</param>
		/// <param name="value">要写入的值。</param>
		public void SetDouble(string dataName, double value)
		{
			if (Data.HasData(dataName) && Math.Abs(Data.GetDouble(dataName) - value) < DOUBLE_COMPARE_EPSILON) return;
			Data.SetDouble(dataName, value);
			IsDirty = true;
		}

		/// <summary>
		/// 向指定数据项写入字符串值。
		/// </summary>
		/// <remarks>
		/// 键不存在时必写：缺失键的 Get 默认值（null）与写入值相同会被"值相同"早退吞掉，导致新键永不落盘。
		/// </remarks>
		/// <param name="dataName">要写入数据项的名称。</param>
		/// <param name="value">要写入的字符串值。</param>
		public void SetString(string dataName, string value)
		{
			if (Data.HasData(dataName) && Data.GetString(dataName) == value) return;
			Data.SetString(dataName, value);
			IsDirty = true;
		}

		/// <summary>
		/// 向指定数据项写入对象。
		/// </summary>
		/// <typeparam name="T">要写入对象的类型。</typeparam>
		/// <param name="dataName">要写入数据项的名称。</param>
		/// <param name="obj">要写入的对象。</param>
		public void SetObject<T>(string dataName, T obj)
		{
			var json = UtilityAOT.Json.ToJson(obj);
			SetString(dataName, json);
		}

		#endregion
	}
}

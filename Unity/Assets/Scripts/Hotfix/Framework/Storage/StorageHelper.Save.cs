using System;
using System.IO;
using UnityEngine;
using AOT.Framework.Core.Log;
using Utility = Hotfix.Framework.Core.Utility;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Storage
{
	/// <summary>
	/// 本地数据存储辅助器——保存分部：序列化落盘与原子写替换。
	/// </summary>
	public partial class StorageHelper
	{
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
	}
}

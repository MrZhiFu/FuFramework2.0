using System;
using System.IO;
using Utility = Hotfix.Framework.Core.Utility;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Save
{
	/// <summary>
	/// 存档文件读写：文件头 + CRC32 校验 + 可选 AES 加密 + 原子写 + 主/备回退。
	/// 设计为可由后台线程调用：内部禁止记录日志（FuLogger/Debug），只返回状态；
	/// 根路径与密钥在主线程构造时传入，实例字段在后台线程只读。
	/// </summary>
	public sealed class SaveFileStore
	{
		/// <summary>
		/// 存档根目录。
		/// </summary>
		private readonly string m_rootPath;

		/// <summary>
		/// 是否启用加密。
		/// </summary>
		private readonly bool m_enableEncrypt;

		/// <summary>
		/// 加密密钥。
		/// </summary>
		private readonly string m_encryptKey;

		/// <summary>
		/// 单写者互斥锁，保证同一时刻只有一个写流程。
		/// </summary>
		private readonly object m_writeLock = new();

		/// <summary>
		/// 构造存档文件读写器。
		/// </summary>
		/// <param name="rootPath">存档根目录。</param>
		/// <param name="enableEncrypt">是否启用加密。</param>
		/// <param name="encryptKey">加密密钥（启用加密时不得为空）。</param>
		public SaveFileStore(string rootPath, bool enableEncrypt, string encryptKey)
		{
			if (enableEncrypt && string.IsNullOrEmpty(encryptKey))
				throw new ArgumentException("[SaveFileStore] 启用加密时加密密钥不能为空", nameof(encryptKey));

			m_rootPath      = rootPath;
			m_enableEncrypt = enableEncrypt;
			m_encryptKey    = encryptKey;
		}

		/// <summary>
		/// 读取存档：主文件失败回退 .bak，双坏则隔离为 .corrupt；不存在返回 Missing。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="slotId">存档槽标识（可为空）。</param>
		/// <param name="header">成功时输出文件头。</param>
		/// <param name="payload">成功时输出解密后的载荷。</param>
		/// <param name="status">读取结果状态。</param>
		/// <returns>是否读取到可用载荷。</returns>
		public bool Read(string key, string slotId, out SaveFileHeader header, out byte[] payload, out ELoadStatus status)
		{
			if (!ReadCandidate(key, slotId, out header, out payload, out status)) return false;
			if (status != ELoadStatus.LoadedFromBackup || TryQuarantineMain(key, slotId)) return true;

			header  = default;
			payload = null;
			status  = ELoadStatus.Corrupt;
			return false;
		}

		/// <summary>
		/// 选出通过文件校验的存档，调用方确认备份内容可用后再隔离坏主档。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="slotId">存档槽标识（可为空）。</param>
		/// <param name="header">成功时输出文件头。</param>
		/// <param name="payload">成功时输出解密后的载荷。</param>
		/// <param name="status">读取结果状态。</param>
		/// <returns>是否找到通过文件校验的存档。</returns>
		internal bool ReadCandidate(string key, string slotId, out SaveFileHeader header, out byte[] payload, out ELoadStatus status)
		{
			header  = default;
			payload = null;

			var path       = GetPath(key, slotId);
			var backupPath = path + SaveModule.BACKUP_SUFFIX;
			var hasMain    = File.Exists(path);
			if (hasMain && TryReadFile(path, out header, out payload))
			{
				status = ELoadStatus.Loaded;
				return true;
			}

			var hasBackup = File.Exists(backupPath);
			if (hasBackup && TryReadFile(backupPath, out header, out payload))
			{
				status = ELoadStatus.LoadedFromBackup;
				return true;
			}

			if (hasMain) TryQuarantine(path);
			if (hasBackup) TryQuarantine(backupPath);
			status = hasMain || hasBackup ? ELoadStatus.Corrupt : ELoadStatus.Missing;
			return false;
		}

		/// <summary>
		/// 主档内容解析失败时单独校验备份，保留两份原件。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="slotId">存档槽标识（可为空）。</param>
		/// <param name="payload">成功时输出解密后的载荷。</param>
		/// <returns>是否成功读取并校验备份。</returns>
		internal bool TryReadBackup(string key, string slotId, out byte[] payload)
		{
			var path = GetPath(key, slotId) + SaveModule.BACKUP_SUFFIX;
			payload  = null;
			return File.Exists(path) && TryReadFile(path, out _, out payload);
		}

		/// <summary>
		/// 隔离主档，避免下一次保存时用坏主档覆盖可用备份。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="slotId">存档槽标识（可为空）。</param>
		/// <returns>主档已隔离或原本就不存在时返回 true。</returns>
		internal bool TryQuarantineMain(string key, string slotId)
		{
			return TryQuarantine(GetPath(key, slotId));
		}

		/// <summary>
		/// 写入存档：可选 AES 加密后加头与 CRC，再原子落盘（.tmp → Flush(true) → File.Replace）。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="slotId">存档槽标识（可为空）。</param>
		/// <param name="payload">明文载荷。</param>
		/// <returns>是否写入成功。</returns>
		public bool Write(string key, string slotId, byte[] payload)
		{
			if (payload == null)
				return false;

			lock (m_writeLock)
			{
				try
				{
					var  stored = payload;
					byte flags  = 0;
					if (CanEncrypt())
					{
						stored = Utility.Encryption.Aes.AesEncrypt(payload, m_encryptKey);
						flags  = SaveFileHeader.FLAG_ENCRYPTED;
					}

					var bytes = BuildFileBytes(stored, flags);
					return WriteFileAtomic(GetPath(key, slotId), bytes);
				}
				catch (Exception)
				{
					// 后台线程禁止记录日志：失败交由上层主线程处理
					return false;
				}
			}
		}

		/// <summary>
		/// 判断主存档文件是否存在。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="slotId">存档槽标识（可为空）。</param>
		/// <returns>主文件是否存在。</returns>
		public bool Exists(string key, string slotId)
		{
			return File.Exists(GetPath(key, slotId));
		}

		/// <summary>
		/// 组合主存档文件的完整路径。
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="slotId">存档槽标识（可为空）。</param>
		/// <returns>主存档文件路径。</returns>
		private string GetPath(string key, string slotId)
		{
			ValidateKey(key);
			ValidateSlotId(slotId);
			return Path.Combine(m_rootPath, slotId ?? string.Empty, key + SaveModule.FILE_EXT);
		}

		/// <summary>
		/// 校验存档键：不得为空，且只允许字母、数字和下划线（用作文件名，禁止路径分隔符等字符）。
		/// </summary>
		/// <param name="key">待校验的存档键。</param>
		/// <param name="moduleTag">异常消息中的模块名前缀（默认 SaveFileStore）。</param>
		/// <exception cref="ArgumentException">键为空或包含非法字符。</exception>
		internal static void ValidateKey(string key, string moduleTag = "SaveFileStore")
		{
			if (string.IsNullOrEmpty(key))
				throw new ArgumentException($"[{moduleTag}] 存档键不能为空", nameof(key));

			ValidateNameChars(key, nameof(key), "存档键", moduleTag);
		}

		/// <summary>
		/// 校验存档槽标识：允许为空；非空时只允许字母、数字和下划线（用作子目录名，禁止路径分隔符等字符）。
		/// </summary>
		/// <param name="slotId">待校验的存档槽标识。</param>
		/// <exception cref="ArgumentException">含非法字符。</exception>
		private static void ValidateSlotId(string slotId)
		{
			if (string.IsNullOrEmpty(slotId)) return;

			ValidateNameChars(slotId, nameof(slotId), "存档槽标识", "SaveFileStore");
		}

		/// <summary>
		/// 校验用作文件名或目录名的标识字符：只允许字母、数字和下划线。
		/// </summary>
		/// <param name="value">待校验的标识。</param>
		/// <param name="paramName">异常参数名。</param>
		/// <param name="label">异常消息中的名称。</param>
		/// <param name="moduleTag">异常消息中的模块名前缀。</param>
		/// <exception cref="ArgumentException">含非法字符。</exception>
		private static void ValidateNameChars(string value, string paramName, string label, string moduleTag)
		{
			for (var i = 0; i < value.Length; i++)
			{
				var c  = value[i];
				var ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';
				if (!ok) throw new ArgumentException($"[{moduleTag}] {label} '{value}' 只允许字母、数字和下划线", paramName);
			}
		}

		/// <summary>
		/// 尝试读取并校验单个存档文件；任何异常或校验失败均视为读取失败。
		/// </summary>
		/// <param name="path">文件路径。</param>
		/// <param name="header">成功时输出文件头。</param>
		/// <param name="payload">成功时输出解密后的载荷。</param>
		/// <returns>是否读取成功。</returns>
		private bool TryReadFile(string path, out SaveFileHeader header, out byte[] payload)
		{
			header  = default;
			payload = null;

			try
			{
				var bytes = File.ReadAllBytes(path);
				if (bytes.Length < SaveFileHeader.SIZE)
					return false;

				var magic = SaveFileHeader.GetMagic();
				for (var i = 0; i < magic.Length; i++)
				{
					if (bytes[i] != magic[i])
						return false;
				}

				var parsed = new SaveFileHeader
				{
					m_FormatVersion = bytes[SaveFileHeader.OFFSET_FORMAT_VERSION],
					m_Flags         = bytes[SaveFileHeader.OFFSET_FLAGS],
					m_PayloadLength = BitConverter.ToInt32(bytes, SaveFileHeader.OFFSET_PAYLOAD_LENGTH),
					m_Crc32         = BitConverter.ToUInt32(bytes, SaveFileHeader.OFFSET_CRC32),
				};

				if (parsed.m_FormatVersion != SaveFileHeader.CURRENT_FORMAT_VERSION)
					return false;

				// 载荷长度必须与实际字节数严格吻合
				if (parsed.m_PayloadLength < 0 || parsed.m_PayloadLength != bytes.Length - SaveFileHeader.SIZE)
					return false;

				var stored = new byte[parsed.m_PayloadLength];
				Array.Copy(bytes, SaveFileHeader.SIZE, stored, 0, stored.Length);

				// CRC 针对实际存储的载荷字节（密文）计算
				if (ComputeCrc32(stored) != parsed.m_Crc32)
					return false;

				byte[] result;
				if (parsed.IsEncrypted)
				{
					// 磁盘标记为加密却无密钥可用，无法解密，按损坏处理
					if (!CanDecrypt())
						return false;

					result = Utility.Encryption.Aes.AesDecrypt(stored, m_encryptKey);
				}
				else
				{
					result = stored;
				}

				header  = parsed;
				payload = result;
				return true;
			}
			catch (Exception)
			{
				// 后台线程禁止记录日志：读取失败交给回退逻辑
				return false;
			}
		}

		/// <summary>
		/// 组装存档文件字节：文件头（魔数/版本/标志/载荷长度/CRC）+ 实际存储载荷。
		/// </summary>
		/// <param name="stored">实际存储的载荷（可能已加密）。</param>
		/// <param name="flags">文件头标志位。</param>
		/// <returns>完整的文件字节。</returns>
		private static byte[] BuildFileBytes(byte[] stored, byte flags)
		{
			var bytes = new byte[SaveFileHeader.SIZE + stored.Length];

			var magic = SaveFileHeader.GetMagic();
			Array.Copy(magic, 0, bytes, 0, magic.Length);

			bytes[SaveFileHeader.OFFSET_FORMAT_VERSION] = SaveFileHeader.CURRENT_FORMAT_VERSION;
			bytes[SaveFileHeader.OFFSET_FLAGS]          = flags;

			Array.Copy(BitConverter.GetBytes(stored.Length), 0, bytes, SaveFileHeader.OFFSET_PAYLOAD_LENGTH, 4);
			Array.Copy(BitConverter.GetBytes(ComputeCrc32(stored)), 0, bytes, SaveFileHeader.OFFSET_CRC32, 4);
			Array.Copy(stored, 0, bytes, SaveFileHeader.SIZE, stored.Length);

			return bytes;
		}

		/// <summary>
		/// 计算载荷（实际存储字节）的 CRC32。
		/// </summary>
		/// <param name="bytes">待计算的字节。</param>
		/// <returns>CRC32 值。</returns>
		private static uint ComputeCrc32(byte[] bytes)
		{
			return (uint)Utility.Verifier.GetCrc32(bytes);
		}

		/// <summary>
		/// 原子写文件：先写 .tmp 并落盘，再整体替换主文件（上一份留作 .bak）；失败清理 .tmp。
		/// </summary>
		/// <param name="path">主文件路径。</param>
		/// <param name="bytes">完整文件字节。</param>
		/// <returns>是否写入成功。</returns>
		private static bool WriteFileAtomic(string path, byte[] bytes)
		{
			var tempPath   = path + SaveModule.TEMP_SUFFIX;
			var backupPath = path + SaveModule.BACKUP_SUFFIX;

			try
			{
				var directory = Path.GetDirectoryName(path);
				if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
					Directory.CreateDirectory(directory);

				using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write))
				{
					stream.Write(bytes, 0, bytes.Length);
					stream.Flush(true);
				}

				// 目标已存在走替换（上一份保留为 .bak），否则直接移动；两者都不会让目标停在半写状态
				if (File.Exists(path))
				{
					try
					{
						File.Replace(tempPath, path, backupPath);
					}
					catch (PlatformNotSupportedException)
					{
						// 平台无 File.Replace 时走可恢复的两段改名降级
						ReplaceByRename(tempPath, path);
					}
					catch (NotSupportedException)
					{
						// 兜底其它 NotSupported 变体（PlatformNotSupportedException 已在上方先捕获）
						ReplaceByRename(tempPath, path);
					}
				}
				else
				{
					File.Move(tempPath, path);
				}

				return true;
			}
			catch (Exception)
			{
				// 失败时主文件保持不动，只清理临时文件；清理失败忽略
				TryDelete(tempPath);
				return false;
			}
		}

		/// <summary>
		/// 平台不支持 File.Replace 时的降级替换：旧档先转备份，再移入新档；新档移入失败则把旧档还原。
		/// </summary>
		/// <param name="tempPath">新档临时文件路径。</param>
		/// <param name="path">主文件路径。</param>
		private static void ReplaceByRename(string tempPath, string path)
		{
			var backupPath = path + SaveModule.BACKUP_SUFFIX;

			if (File.Exists(backupPath))
				File.Delete(backupPath);

			File.Move(path, backupPath);
			try
			{
				File.Move(tempPath, path);
			}
			catch
			{
				// 新档移入失败：把旧档还原回去，保持目标可读
				try
				{
					File.Move(backupPath, path);
				}
				catch
				{
					// 还原失败时保留 .bak，交给上层处理
				}

				throw;
			}
		}

		/// <summary>
		/// 隔离损坏的存档，保留已有的隔离副本。
		/// </summary>
		/// <param name="path">损坏文件路径。</param>
		/// <returns>文件已隔离或原本就不存在时返回 true。</returns>
		private static bool TryQuarantine(string path)
		{
			try
			{
				// File.Exists 在无权访问时也会返回 false，不能据此认定主档不存在。
				File.GetAttributes(path);
				var corruptPath = path + SaveModule.CORRUPT_SUFFIX;
				if (File.Exists(corruptPath))
					corruptPath += $".{Guid.NewGuid():N}";

				File.Move(path, corruptPath);
				return true;
			}
			catch (FileNotFoundException)
			{
				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}

		/// <summary>
		/// 尽力删除文件，失败忽略。
		/// </summary>
		/// <param name="path">文件路径。</param>
		private static void TryDelete(string path)
		{
			try
			{
				if (File.Exists(path))
					File.Delete(path);
			}
			catch (Exception)
			{
				// 清理失败忽略，不掩盖原始失败
			}
		}

		/// <summary>
		/// 当前配置是否应加密写入。
		/// </summary>
		/// <returns>启用加密且密钥非空时为 true。</returns>
		private bool CanEncrypt()
		{
			return m_enableEncrypt && !string.IsNullOrEmpty(m_encryptKey);
		}

		/// <summary>
		/// 是否可以解密磁盘上的加密存档（只取决于密钥是否可用，与写入开关无关）。
		/// </summary>
		/// <returns>密钥非空时为 true。</returns>
		private bool CanDecrypt()
		{
			return !string.IsNullOrEmpty(m_encryptKey);
		}
	}
}

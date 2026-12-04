using System;
using System.IO;
using System.Buffers;
using ICSharpCode.SharpZipLib.Checksum;
using ICSharpCode.SharpZipLib.Zip;
using ICSharpCode.SharpZipLib.Zip.Compression;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	public static partial class Utility
	{
		/// <summary>
		/// 压缩与解压缩相关的实用函数集。
		/// 功能：
		///     1. 解压缩文件。
		///     2. 解压缩文件夹。
		///     3. 解压缩数据到内存。
		/// </summary>
		public static class Zip
		{
			private static readonly Crc32 sr_crc = new();

			/// <summary>
			/// 用于压缩和解压缩内存数据的缓冲区大小（以字节为单位）
			/// </summary>
			private const int BUFFER_SIZE = 8192;

			/// <summary>
			/// 压缩级别
			/// </summary>
			public const int COMPRESSION_LEVEL = 6;

			/// <summary>
			/// 压缩文件
			/// </summary>
			/// <param name="fileToZip">要压缩的文件完整路径</param>
			/// <param name="zippedPath">压缩后的文件完整路径</param>
			/// <param name="password">密码</param>
			/// <returns>是否成功</returns>
			public static bool CompressFile(string fileToZip, string zippedPath, string password = null)
			{
				if (!File.Exists(fileToZip))
				{
					FuLogger.LogWarning($"要压缩的文件不存在: {fileToZip}");
					return false;
				}

				using (var readStream = File.OpenRead(fileToZip))
				{
					byte[] buffer = new byte[readStream.Length];

					// Read 不保证一次填满（尤其大文件/网络盘），必须按实际返回值循环读取，否则压缩结果静默截断
					var totalRead = 0;
					while (totalRead < buffer.Length)
					{
						var read = readStream.Read(buffer, totalRead, buffer.Length - totalRead);
						if (read <= 0) break;
						totalRead += read;
					}

					using var writeStream = File.Create(zippedPath);
					var entry = new ZipEntry(Path.GetFileName(fileToZip))
					{
						DateTime = DateTime.Now,
						Size     = totalRead
					};
					sr_crc.Reset();

					// SharpZipLib 1.x 的 Crc32 已移除 (buffer, offset, count) 重载，改用 ArraySegment
					sr_crc.Update(new ArraySegment<byte>(buffer, 0, totalRead));
					entry.Crc = sr_crc.Value;

					using var zipStream = new ZipOutputStream(writeStream);
					if (!string.IsNullOrEmpty(password))
					{
						zipStream.Password = password;
					}

					zipStream.PutNextEntry(entry);
					zipStream.SetLevel(Deflater.BEST_COMPRESSION);
					zipStream.Write(buffer, 0, totalRead);
				}

				return true;
			}

			/// <summary>
			/// 压缩文件夹
			/// </summary>
			/// <param name="folderToZip">要压缩的文件夹完整路径</param>
			/// <param name="zippedPath">压缩后的文件完整路径</param>
			/// <param name="password">密码</param>
			/// <returns>是否成功</returns>
			public static bool CompressDirectory(string folderToZip, string zippedPath, string password = null)
			{
				if (folderToZip.EndsWith(Path.DirectorySeparatorChar.ToString()) || folderToZip.EndsWith("/"))
				{
					folderToZip = folderToZip.Substring(0, folderToZip.Length - 1);
				}

				// using 保证失败路径（CompressDirectoryToZipStream 返回 null）也能释放 FileStream，原实现会泄漏句柄
				using var zippedFileStream = new FileStream(zippedPath, FileMode.Create, FileAccess.Write, FileShare.Write);
				var       zipStream        = CompressDirectoryToZipStream(folderToZip, zippedFileStream, password);
				if (zipStream == null) return false;

				zipStream.Close();
				return true;
			}

			/// <summary>
			/// 压缩文件夹
			/// </summary>
			/// <param name="folderToZip">要压缩的文件夹路径</param>
			/// <param name="stream">压缩前的Stream,方法执行后变为压缩完成后的文件</param>
			/// <param name="password">密码</param>
			/// <returns>是否压缩成功返回ZipOutputStream，否则返回null</returns>
			public static ZipOutputStream CompressDirectoryToZipStream(string folderToZip, Stream stream, string password = null)
			{
				if (!Directory.Exists(folderToZip)) return null;

				var zipStream = new ZipOutputStream(stream);
				zipStream.SetLevel(COMPRESSION_LEVEL);

				if (!string.IsNullOrEmpty(password))
				{
					zipStream.Password = password;
				}

				if (CompressDirectory(folderToZip, zipStream, ""))
				{
					zipStream.Finish();
					return zipStream;
				}

				return null;
			}

			/// <summary>
			/// 解压功能(解压文件/文件夹到指定文件夹)
			/// </summary>
			/// <param name="fileToUnZip">待解压的文件夹</param>
			/// <param name="zippedPath">压缩后的文件完整路径</param>
			/// <param name="password">密码</param>
			/// <returns>是否成功</returns>
			public static bool DecompressFile(string fileToUnZip, string zippedPath, string password = null)
			{
				if (!File.Exists(fileToUnZip)) return false;
				if (!Directory.Exists(zippedPath)) Directory.CreateDirectory(zippedPath);

				// 解压根目录的绝对路径，统一补上分隔符，供后续条目越界校验做前缀比较
				var rootFullPath = Path.GetFullPath(zippedPath);
				if (!rootFullPath.EndsWith(Path.DirectorySeparatorChar.ToString()))
				{
					rootFullPath += Path.DirectorySeparatorChar;
				}

				using (var zipStream = new ZipInputStream(File.OpenRead(fileToUnZip)))
				{
					if (!string.IsNullOrEmpty(password))
					{
						zipStream.Password = password;
					}

					ZipEntry zipEntry;
					while ((zipEntry = zipStream.GetNextEntry()) != null)
					{
						if (zipEntry.IsDirectory) continue;
						if (string.IsNullOrEmpty(zipEntry.Name)) continue;

						// ZIP 条目名按规范用 '/'，先换成本平台分隔符，再归一化成绝对路径（会消解 .. / . 片段）
						var entryRelativePath = zipEntry.Name.Replace('/', Path.DirectorySeparatorChar);
						var fileName          = Path.GetFullPath(Path.Combine(rootFullPath, entryRelativePath));

						// Zip Slip 防护：归一化后的绝对路径必须仍落在解压根目录内，越界条目视为恶意/损坏包直接失败，
						// 不能静默跳过——跳过会让调用方误以为解压成功（返回 true）。
						if (!fileName.StartsWith(rootFullPath, StringComparison.OrdinalIgnoreCase))
						{
							throw new InvalidDataException($"压缩包条目越界，可能存在路径穿越: {zipEntry.Name}");
						}

						var directory = Path.GetDirectoryName(fileName);
						if (!string.IsNullOrEmpty(directory))
						{
							Directory.CreateDirectory(directory);
						}

						// 按实际读到的字节数流式落盘：单次 Read 的返回值会被丢弃导致解压静默截断，
						// 且 zipEntry.Size 不可信（可能为 -1/超大），不应据此一次性分配
						using (var output = File.Create(fileName))
						{
							var buffer = new byte[BUFFER_SIZE];
							int read;
							while ((read = zipStream.Read(buffer, 0, buffer.Length)) > 0)
							{
								output.Write(buffer, 0, read);
							}
						}
					}
				}

				return true;
			}

			/// <summary>
			/// 压缩数据到内存中。使用Deflate算法将原始字节数组压缩成更小的字节数组。
			/// </summary>
			/// <param name="content">要压缩的原始字节数组。不能为null。</param>
			/// <returns>压缩后的字节数组。如果输入为空数组，则直接返回该空数组。如果压缩过程中发生异常，则返回原始数组。</returns>
			/// <exception cref="ArgumentNullException">当输入参数content为null时抛出。</exception>
			public static byte[] Compress(byte[] content)
			{
				if (content        == null) throw new ArgumentNullException(nameof(content));
				if (content.Length == 0) return content;

				var compressor = new Deflater();
				compressor.SetLevel(Deflater.BEST_COMPRESSION);
				compressor.SetInput(content);
				compressor.Finish();

				using var compressorMemoryStream = new MemoryStream();

				var buffer = ArrayPool<byte>.Shared.Rent(BUFFER_SIZE);
				try
				{
					while (!compressor.IsFinished)
					{
						var count = compressor.Deflate(buffer);

						// 压缩进度停滞但未完成，可能是异常情况
						if (count == 0 && !compressor.IsNeedingInput)
							throw new InvalidOperationException("压缩过程异常停滞");

						compressorMemoryStream.Write(buffer, 0, count);
					}

					return compressorMemoryStream.ToArray();
				}
				catch (Exception e)
				{
					FuLogger.LogError($"数据压缩失败: {e.Message}");
					throw new InvalidOperationException("数据压缩失败", e);
				}
				finally
				{
					ArrayPool<byte>.Shared.Return(buffer);
				}
			}

			/// <summary>
			/// 解压数据到内存中。使用Inflate算法将压缩的字节数组还原成原始字节数组。
			/// </summary>
			/// <param name="content">要解压的压缩字节数组。不能为null。</param>
			/// <returns>解压后的原始字节数组。如果输入为空数组，则直接返回该空数组。如果解压过程中发生异常，则返回原始数组。</returns>
			/// <exception cref="ArgumentNullException">当输入参数content为null时抛出。</exception>
			/// <exception cref="InvalidDataException">当压缩数据格式无效或已损坏时抛出。</exception>
			public static byte[] Decompress(byte[] content)
			{
				if (content        == null) throw new ArgumentNullException(nameof(content));
				if (content.Length == 0) return content;

				var decompressor = new Inflater();
				decompressor.SetInput(content, 0, content.Length);
				using var decompressMemoryStream = new MemoryStream();

				var buffer = ArrayPool<byte>.Shared.Rent(BUFFER_SIZE);
				try
				{
					while (!decompressor.IsFinished)
					{
						var countLength = decompressor.Inflate(buffer);
						if (countLength == 0)
						{
							if (decompressor.IsNeedingInput)
								throw new InvalidDataException("解压缩需要更多输入数据");
							break;
						}

						decompressMemoryStream.Write(buffer, 0, countLength);
					}

					// 循环跑完仍未 finished，说明压缩数据被截断或损坏，不能把半截结果当成功返回
					if (!decompressor.IsFinished)
						throw new InvalidDataException("解压缩未完成，压缩数据可能已损坏");

					return decompressMemoryStream.ToArray();
				}
				catch (Exception e)
				{
					// 记录日志后重新抛出，让调用方处理
					FuLogger.LogError($"解压缩失败: {e.Message}");
					throw new InvalidOperationException("数据解压缩失败", e);
				}
				finally
				{
					ArrayPool<byte>.Shared.Return(buffer, true);
				}
			}

			/// <summary>
			/// 递归压缩文件夹的内部方法
			/// </summary>
			/// <param name="folderToZip">要压缩的文件夹路径</param>
			/// <param name="zipStream">压缩输出流</param>
			/// <param name="parentFolderName">此文件夹的上级文件夹</param>
			/// <returns>是否成功</returns>
			private static bool CompressDirectory(string folderToZip, ZipOutputStream zipStream, string parentFolderName)
			{
				// 这段是创建空文件夹,注释掉可以去掉空文件夹(因为在写入文件的时候也会创建文件夹)
				if (!string.IsNullOrWhiteSpace(parentFolderName))
				{
					var ent = new ZipEntry(parentFolderName + "/");
					zipStream.PutNextEntry(ent);
					zipStream.Flush();
				}

				var files = Directory.GetFiles(folderToZip);
				foreach (string file in files)
				{
					byte[] buffer = File.ReadAllBytes(file);
					var    path   = Path.GetFileName(file);
					if (!string.IsNullOrWhiteSpace(parentFolderName))
					{
						// ZIP 条目标识统一使用 '/'（ZIP 规范要求正斜杠），不能用本平台分隔符
						path = parentFolderName + "/" + Path.GetFileName(file);
					}

					var ent = new ZipEntry(path)
					{
						//ent.DateTime = File.GetLastWriteTime(file);//设置文件最后修改时间
						DateTime = DateTime.Now,
						Size     = buffer.Length,
					};

					sr_crc.Reset();
					sr_crc.Update(buffer);

					ent.Crc = sr_crc.Value;
					zipStream.PutNextEntry(ent);
					zipStream.Write(buffer, 0, buffer.Length);
				}

				var folders = Directory.GetDirectories(folderToZip);
				foreach (var folder in folders)
				{
					var folderName = Path.GetFileName(folder);

					if (!string.IsNullOrWhiteSpace(parentFolderName))
					{
						folderName = parentFolderName + "/" + Path.GetFileName(folder);
					}

					if (!CompressDirectory(folder, zipStream, folderName))
					{
						return false;
					}
				}

				return true;
			}
		}
	}
}
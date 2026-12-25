using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.Core.Utility
{
	public static partial class UtilityAOT
	{
		/// <summary>
		/// 文件实用函数：字节大小格式化、目录枚举/清理/复制、文件增删改查/移动/读写、
		/// Android 只读路径判定。
		/// </summary>
		public static class File
		{
			/// <summary>
			/// 字节大小单位列表
			/// </summary>
			private static readonly string[] sr_unitList = { "B", "KB", "MB", "GB", "TB", "PB" };

			/// <summary>
			/// 获取带有单位的字节大小
			/// </summary>
			/// <param name="size">字节大小</param>
			/// <returns>格式化后的字节大小字符串</returns>
			public static string GetBytesSizeWithUnit(long size)
			{
				foreach (var unit in sr_unitList)
				{
					if (size <= 1024)
					{
						return size + unit;
					}

					size /= 1024;
				}

				return size + sr_unitList[0];
			}

			/// <summary>
			/// 获取目录下的所有文件
			/// </summary>
			/// <param name="files">文件存放路径列表对象</param>
			/// <param name="dir">目标目录</param>
			public static void GetAllFiles(List<string> files, string dir)
			{
				if (!Directory.Exists(dir)) return;

				var strings = Directory.GetFiles(dir);
				files.AddRange(strings);

				var subDirs = Directory.GetDirectories(dir);
				foreach (var subDir in subDirs)
				{
					GetAllFiles(files, subDir);
				}
			}

			/// <summary>
			/// 清理目录
			/// </summary>
			/// <param name="dir">目标路径</param>
			public static void CleanDirectory(string dir)
			{
				if (!Directory.Exists(dir)) return;

				foreach (var subDir in Directory.GetDirectories(dir))
				{
					Directory.Delete(subDir, true);
				}

				foreach (var subFile in Directory.GetFiles(dir))
				{
					System.IO.File.Delete(subFile);
				}
			}

			/// <summary>
			/// 目录复制
			/// </summary>
			/// <param name="srcDir">源路径</param>
			/// <param name="targetDir">目标路径</param>
			/// <exception cref="Exception">目标是源目录本身或其子目录。</exception>
			public static void CopyDirectory(string srcDir, string targetDir)
			{
				var source = new DirectoryInfo(srcDir);
				var target = new DirectoryInfo(targetDir);

				if (IsSameOrChildDirectory(source.FullName, target.FullName))
					throw new Exception("父目录不能拷贝到子目录！");

				if (!source.Exists) return;
				if (!target.Exists) target.Create();

				var files = source.GetFiles();
				foreach (var file in files)
				{
					System.IO.File.Copy(file.FullName, System.IO.Path.Combine(target.FullName, file.Name), true);
				}

				var dirs = source.GetDirectories();
				foreach (var dir in dirs)
				{
					CopyDirectory(dir.FullName, System.IO.Path.Combine(target.FullName, dir.Name));
				}
			}

			/// <summary>
			/// 判断目标目录是否与源目录相同或位于其下。
			/// </summary>
			/// <param name="source">源目录的绝对路径。</param>
			/// <param name="target">目标目录的绝对路径。</param>
			/// <returns>目标是源目录本身或其子目录时返回 true。</returns>
			private static bool IsSameOrChildDirectory(string source, string target)
			{
				var length = source.Length;
				while (length > 0 && IsDirectorySeparator(source[length - 1]))
				{
					length--;
				}

				if (target.Length < length || string.Compare(source, 0, target, 0, length, StringComparison.OrdinalIgnoreCase) != 0) return false;
				return target.Length == length || IsDirectorySeparator(target[length]);
			}

			/// <summary>
			/// 只识别当前系统的目录分隔符，避免误判 Unix 文件名中的反斜杠。
			/// </summary>
			/// <param name="value">路径中的字符。</param>
			/// <returns>是否为目录分隔符。</returns>
			private static bool IsDirectorySeparator(char value)
			{
				return value == System.IO.Path.DirectorySeparatorChar || value == System.IO.Path.AltDirectorySeparatorChar;
			}

			/// <summary>
			/// 复制文件到目标目录
			/// </summary>
			/// <param name="sourceFileName">源路径</param>
			/// <param name="destFileName">目标路径</param>
			/// <param name="overwrite">是否覆盖</param>
			public static void Copy(string sourceFileName, string destFileName, bool overwrite = false)
			{
				if (!System.IO.File.Exists(sourceFileName)) return;
				System.IO.File.Copy(sourceFileName, destFileName, overwrite);
			}

			/// <summary>
			/// 删除文件
			/// </summary>
			/// <param name="path">文件路径</param>
			public static void Delete(string path)
			{
				if (!System.IO.File.Exists(path)) return;
				System.IO.File.Delete(path);
			}

			/// <summary>
			/// 删除文件夹
			/// </summary>
			/// <param name="path">文件路径</param>
			public static void DeleteDir(string path)
			{
				if (!Directory.Exists(path)) return;
				Directory.Delete(path, true);
			}

			/// <summary>
			/// 判断文件是否存在
			/// </summary>
			/// <param name="path">文件路径</param>
				public static bool IsExists(string path)
			{
				// 如果是Android的SteamingAssets路径，则使用插件BetterStreamingAssets读取
				if (Application.IsAndroid && Path.IsStreamingAssetsPath(path))
				{
					return FileWithBSA.IsExists(path);
				}

				return System.IO.File.Exists(path);
			}

			/// <summary>
			/// 移动文件到目标目录
			/// </summary>
			/// <param name="sourceFileName">文件源路径</param>
			/// <param name="destFileName">目标路径</param>
			public static void Move(string sourceFileName, string destFileName)
			{
				if (!System.IO.File.Exists(sourceFileName)) return;
				Copy(sourceFileName, destFileName, true);
				Delete(sourceFileName);
			}

			/// <summary>
			/// 读取指定路径的文件内容
			/// </summary>
			/// <param name="path">文件路径</param>
				public static byte[] ReadAllBytes(string path)
			{
				// 如果是Android的SteamingAssets路径，则使用插件BetterStreamingAssets读取
				if (Application.IsAndroid && Path.IsStreamingAssetsPath(path))
				{
					return FileWithBSA.ReadAllBytes(path);
				}

				return System.IO.File.ReadAllBytes(path);
			}

			/// <summary>
			/// 读取指定路径的文件内容
			/// </summary>
			/// <param name="path">文件路径</param>
				public static string ReadAllText(string path)
			{
				// 如果是Android的SteamingAssets路径，则使用插件BetterStreamingAssets读取
				if (Application.IsAndroid && Path.IsStreamingAssetsPath(path))
				{
					return FileWithBSA.ReadAllText(path);
				}

				return System.IO.File.ReadAllText(path, Encoding.UTF8);
			}

			/// <summary>
			/// 读取指定路径的文件内容
			/// </summary>
			/// <param name="path">文件路径</param>
			/// <param name="encoding">编码</param>
				public static string[] ReadAllLines(string path, Encoding encoding)
			{
				// 如果是Android的SteamingAssets路径，则使用插件BetterStreamingAssets读取
				if (Application.IsAndroid && Path.IsStreamingAssetsPath(path))
				{
					return FileWithBSA.ReadAllLines(path);
				}

				return System.IO.File.ReadAllLines(path, encoding);
			}

			/// <summary>
			/// 读取指定路径的文件内容
			/// </summary>
			/// <param name="path">文件路径</param>
				public static string[] ReadAllLines(string path)
			{
				// 如果是Android的SteamingAssets路径，则使用插件BetterStreamingAssets读取
				if (Application.IsAndroid && Path.IsStreamingAssetsPath(path))
				{
					return FileWithBSA.ReadAllLines(path);
				}

				return System.IO.File.ReadAllLines(path, Encoding.UTF8);
			}

			/// <summary>
			/// 写入指定路径的文件内容
			/// </summary>
			/// <param name="path">文件路径</param>
			/// <param name="buffer">写入内容</param>
				public static void WriteAllLines(string path, byte[] buffer) => System.IO.File.WriteAllBytes(path, buffer);

			/// <summary>
			/// 写入指定路径的文件内容
			/// </summary>
			/// <param name="path">文件路径</param>
			/// <param name="lines">写入的内容</param>
			/// <param name="encoding">编码</param>
				public static void WriteAllLines(string path, string[] lines, Encoding encoding) => System.IO.File.WriteAllLines(path, lines, encoding);

			/// <summary>
			/// 写入指定路径的文件内容
			/// </summary>
			/// <param name="path">文件路径</param>
			/// <param name="lines">写入的内容</param>
				public static void WriteAllLines(string path, string[] lines) => System.IO.File.WriteAllLines(path, lines, Encoding.UTF8);

			/// <summary>
			/// 写入指定路径的文件内容
			/// </summary>
			/// <param name="path">文件路径</param>
			/// <param name="content">写入的内容</param>
			/// <param name="encoding">编码</param>
				public static void WriteAllText(string path, string content, Encoding encoding) => System.IO.File.WriteAllText(path, content, encoding);

			/// <summary>
			/// 写入指定路径的文件内容，UTF-8
			/// </summary>
			/// <param name="path">文件路径</param>
			/// <param name="content">写入的内容</param>
				public static void WriteAllText(string path, string content) => System.IO.File.WriteAllText(path, content, Encoding.UTF8);

			/// <summary>
			/// 写入指定路径的文件内容
			/// </summary>
			/// <param name="path">文件路径</param>
			/// <param name="buffer">写入的内容</param>
				public static void WriteAllBytes(string path, byte[] buffer) => System.IO.File.WriteAllBytes(path, buffer);
		}
	}
}

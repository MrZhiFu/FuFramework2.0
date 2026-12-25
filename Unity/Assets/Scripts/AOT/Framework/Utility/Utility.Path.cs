using System;
using System.IO;
using System.Text;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.Core.Utility
{
	public static partial class UtilityAOT
	{
		/// <summary>
		/// 文件路径实用函数：路径规范化/拼接、空文件夹清理、StreamingAssets 归属判定与相对路径。
		/// </summary>
		public static class Path
		{
			/// <summary>
			/// 合并路径的StringBuilder
			/// </summary>
			private static readonly StringBuilder sr_combinePathSb = new();

			/// <summary>
			/// 热更新资源路径(应用程序外部资源路径存放路径)
			/// </summary>
			public static string AppHotfixResPath => GetRegularPath(UnityEngine.Application.persistentDataPath);

			/// <summary>
			/// 应用程序内部资源路径存放路径
			/// </summary>
			public static string AppResPath => GetRegularPath(UnityEngine.Application.streamingAssetsPath);

			/// <summary>
			/// 获取规范的路径。如果路径中包含 \，则会自动替换为 /。
			/// 如将"C:\test\test.txt"转化为"C:/test/test.txt"
			/// </summary>
			/// <param name="path">需要规范的路径。</param>
			/// <returns>规范的路径。</returns>
			public static string GetRegularPath(string path) => path?.Replace('\\', '/');

			/// <summary>
			/// 按顺序拼接路径，只将连接处的分隔符统一为 /，保留段内字符和协议前缀。
			/// </summary>
			/// <param name="paths">忽略 null 和空字符串。需要尾斜杠时，最后传入 "/"。</param>
			/// <returns>拼接后的路径，没有有效片段时返回空字符串。</returns>
			public static string Combine(params string[] paths)
			{
				sr_combinePathSb.Clear();

				var prefixLength = 0;
				foreach (var path in paths)
				{
					if (string.IsNullOrEmpty(path)) continue;

					if (sr_combinePathSb.Length == 0)
					{
						sr_combinePathSb.Append(path);

						// 单独传入的协议头和 UNC 前缀自带分隔符，不能压成一个斜杠。
						var hasScheme = path.IndexOf(':') > 1 &&
						                (path.EndsWith("://", StringComparison.Ordinal) || path.EndsWith(":///", StringComparison.Ordinal));
						if (hasScheme || path == @"\\")
							prefixLength = path.Length;

						continue;
					}

					var start = 0;
					while (start < path.Length && path[start] is '/' or '\\')
					{
						start++;
					}

					var end = sr_combinePathSb.Length;
					while (end > prefixLength && sr_combinePathSb[end - 1] is '/' or '\\')
					{
						end--;
					}

					sr_combinePathSb.Length = end;
					if (prefixLength == 0 || end > prefixLength) sr_combinePathSb.Append('/');
					sr_combinePathSb.Append(path, start, path.Length - start);
				}

				return sr_combinePathSb.ToString();
			}

			/// <summary>
			/// 移除空文件夹。
			/// </summary>
			/// <param name="directoryName">要处理的文件夹名称。</param>
			/// <returns>是否移除空文件夹成功。</returns>
			public static bool RemoveEmptyDirectory(string directoryName)
			{
				if (string.IsNullOrEmpty(directoryName))
					throw new ArgumentException("要处理的文件夹名称不能为空.", nameof(directoryName));

				try
				{
					if (!Directory.Exists(directoryName)) return false;

					// 不使用 SearchOption.AllDirectories，以便于在可能产生异常的环境下删除尽可能多的目录
					var subDirectoryNames = Directory.GetDirectories(directoryName, "*");
					var subDirectoryCount = subDirectoryNames.Length;
					foreach (var subDirectoryName in subDirectoryNames)
					{
						if (!RemoveEmptyDirectory(subDirectoryName)) continue;
						subDirectoryCount--;
					}

					if (subDirectoryCount > 0) return false;

					if (Directory.GetFiles(directoryName, "*").Length > 0) return false;
					Directory.Delete(directoryName);
					return true;
				}
				catch
				{
					return false;
				}
			}

			/// <summary>
			/// 判断路径化简后是否仍在 StreamingAssets 目录下。
			/// </summary>
			/// <param name="path">完整路径。</param>
			/// <returns>路径指向根目录下的有效子路径时返回 true。</returns>
			public static bool IsStreamingAssetsPath(string path)
			{
				return TryGetStreamingAssetsPath(AppResPath, path, false, out _);
			}

			/// <summary>
			/// 获取相对于 StreamingAssets 的路径。
			/// </summary>
			/// <param name="path">完整路径。</param>
			/// <returns>不带前导斜杠的相对路径。根目录本身或无效路径返回 null。</returns>
			public static string GetRelativeStreamingAssetsPath(string path)
			{
				TryGetStreamingAssetsPath(AppResPath, path, true, out var relativePath);
				return relativePath;
			}

			/// <summary>
			/// 只化简根目录之后的路径段，保留 Android 安装包的 URI 前缀。
			/// </summary>
			/// <param name="root">已统一斜杠的资源根路径。</param>
			/// <param name="path">待检查的完整路径。</param>
			/// <param name="extract">是否需要生成相对路径。</param>
			/// <param name="relativePath">提取出的相对路径，未提取时为 null。</param>
			/// <returns>路径是否指向根目录下的有效子路径。</returns>
			private static bool TryGetStreamingAssetsPath(string root, string path, bool extract, out string relativePath)
			{
				relativePath = null;
				if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(path)) return false;

				root = root.TrimEnd('/');
				path = GetRegularPath(path);
				if (path.Length <= root.Length || path[root.Length] != '/' || !path.StartsWith(root, StringComparison.Ordinal)) return false;

				var first = root.Length + 1;
				var depth = 0;
				StringBuilder result = null;
				for (var next = first; next <= path.Length;)
				{
					var start = next;
					var end   = path.IndexOf('/', start);
					if (end < 0) end = path.Length;
					next = end + 1;

					var segment = path.AsSpan(start, end - start);
					var parent  = segment.SequenceEqual("..".AsSpan());
					if (!segment.IsEmpty && !parent && !segment.SequenceEqual(".".AsSpan()))
					{
						depth++;
						if (result == null) continue;
						if (result.Length > 0) result.Append('/');
						result.Append(path, start, end - start);
						continue;
					}

					// 遇到第一个需要化简的段才复制前面的有效路径。
					if (extract && result == null)
					{
						result = new StringBuilder(path.Length - first);
						if (start > first) result.Append(path, first, start - first - 1);
					}

					if (!parent) continue;
					if (depth == 0) return false;
					depth--;
					if (result == null) continue;

					while (result.Length > 0 && result[result.Length - 1] != '/')
					{
						result.Length--;
					}
					if (result.Length > 0) result.Length--;
				}

				if (depth == 0) return false;
				if (extract) relativePath = result?.ToString() ?? path[first..];
				return true;
			}
		}
	}
}

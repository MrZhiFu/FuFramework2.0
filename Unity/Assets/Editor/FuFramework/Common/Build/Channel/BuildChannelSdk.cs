using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 渠道 SDK 注入、回滚与残留清理。
	/// 注入到 Assets/Plugins/Android/ChannelSDK/；构建结束 / 编辑器退出 / 编辑器启动三处回滚，保证工程可回到「无渠道 SDK」。
	/// </summary>
	public static class BuildChannelSdk
	{
		/// <summary>
		/// 注入目标目录（相对 Unity 工程根）。
		/// </summary>
		public const string TARGET_ASSET_DIR = "Assets/Plugins/Android/ChannelSDK";

		/// <summary>
		/// 注入标记文件（相对 Unity 工程根；Logs 已被 git 忽略）。
		/// </summary>
		public const string MARKER_RELATIVE_PATH = "Logs/channel-sdk-active.json";

		/// <summary>
		/// 进程内注入活动标记（SessionState 跨域重载保留、编辑器重启清空）。
		/// </summary>
		private const string ACTIVE_SESSION_KEY = "FuFramework.Build.ChannelSdkActive";

		/// <summary>
		/// 仓库根目录（Unity 工程的上一级）。
		/// </summary>
		public static string RepositoryRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

		/// <summary>
		/// 注入目录的物理路径。
		/// </summary>
		public static string TargetFullPath => Path.Combine(BuildStateStore.ProjectRoot, TARGET_ASSET_DIR);

		/// <summary>
		/// 注入标记的物理路径。
		/// </summary>
		public static string MarkerFullPath => Path.Combine(BuildStateStore.ProjectRoot, MARKER_RELATIVE_PATH);

		/// <summary>
		/// 解析包路径：绝对路径直用，相对路径相对仓库根。
		/// </summary>
		/// <param name="package">配置中的包路径。</param>
		/// <returns>绝对路径；空输入返回空串。</returns>
		public static string ResolvePackagePath(string package)
		{
			if (string.IsNullOrEmpty(package)) return string.Empty;
			return Path.IsPathRooted(package)
				? Path.GetFullPath(package)
				: Path.GetFullPath(Path.Combine(RepositoryRoot, package));
		}

		/// <summary>
		/// 预检：每个包存在且可读（不打开 zip）；配置了期望哈希时同时比对 SHA-256。
		/// </summary>
		/// <param name="packages">包路径列表。</param>
		/// <param name="expectedHashes">与包同序的期望 SHA-256；null 或空表示不锁定。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否通过；空列表视为通过。</returns>
		public static bool TryCheckPackages(IReadOnlyList<string> packages, IReadOnlyList<string> expectedHashes, out string error)
		{
			error = null;
			if (packages == null || packages.Count == 0)
			{
				if (expectedHashes != null && expectedHashes.Count > 0)
				{
					error = "渠道 SDK 锁定哈希有值，但未配置 SDK 包。";
					return false;
				}

				return true;
			}

			for (var i = 0; i < packages.Count; i++)
			{
				var full = ResolvePackagePath(packages[i]);
				if (string.IsNullOrEmpty(full))
				{
					error = "渠道 SDK 包路径为空。";
					return false;
				}

				if (!File.Exists(full))
				{
					error = $"渠道 SDK 包不存在：{full}";
					return false;
				}

				try
				{
					using (File.OpenRead(full)) { }
				}
				catch (Exception e)
				{
					error = $"渠道 SDK 包不可读：{full}（{e.Message}）";
					return false;
				}
			}

			// 未配置锁定值时不计算哈希，保持旧行为（真实 SDK 不入库的常见路径）。
			if (expectedHashes == null || expectedHashes.Count == 0) return true;

			var actualHashes = new string[packages.Count];
			var lockCount    = expectedHashes.Count < packages.Count ? expectedHashes.Count : packages.Count;
			for (var i = 0; i < lockCount; i++)
			{
				if (string.IsNullOrEmpty(expectedHashes[i])) continue;

				var full = ResolvePackagePath(packages[i]);
				try
				{
					using var stream = File.OpenRead(full);
					using var sha    = SHA256.Create();
					actualHashes[i] = ToHex(sha.ComputeHash(stream));
				}
				catch (Exception e)
				{
					error = $"渠道 SDK 包哈希计算失败：{full}（{e.Message}）";
					return false;
				}
			}

			return TryCompareHashes(packages, expectedHashes, actualHashes, out error);
		}

		/// <summary>
		/// 校验并计算哈希：存在、可读、zip 可打开、SHA256；配置了期望哈希时同时比对。
		/// </summary>
		/// <param name="packages">包路径列表。</param>
		/// <param name="expectedHashes">与包同序的期望 SHA-256；null 或空表示不锁定。</param>
		/// <param name="resolvedPaths">解析出的绝对路径（与哈希同序）。</param>
		/// <param name="hashes">SHA256（与路径同序）。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否通过；空列表返回空数组且成功。</returns>
		public static bool TryValidate(IReadOnlyList<string> packages, IReadOnlyList<string> expectedHashes, out string[] resolvedPaths, out string[] hashes, out string error)
		{
			resolvedPaths = Array.Empty<string>();
			hashes        = Array.Empty<string>();
			error         = null;
			if (packages == null || packages.Count == 0) return true;

			var pathList = new string[packages.Count];
			var hashList = new string[packages.Count];

			for (var i = 0; i < packages.Count; i++)
			{
				var full = ResolvePackagePath(packages[i]);
				if (string.IsNullOrEmpty(full))
				{
					error = "渠道 SDK 包路径为空。";
					return false;
				}

				if (!File.Exists(full))
				{
					error = $"渠道 SDK 包不存在：{full}";
					return false;
				}

				try
				{
					using (var stream = File.OpenRead(full))
					{
						using var sha = SHA256.Create();
						hashList[i] = ToHex(sha.ComputeHash(stream));
					}

					// 打开即校验 zip 中央目录；损坏包在此抛出。
					using (ZipFile.OpenRead(full)) { }
				}
				catch (Exception e)
				{
					error = $"渠道 SDK 包无效：{full}（{e.Message}）";
					return false;
				}

				pathList[i] = full;
			}

			// 注入前再比对一次锁定值：域重载续跑会跳过 Run 的预检，这里兜住。
			if (!TryCompareHashes(packages, expectedHashes, hashList, out error)) return false;

			resolvedPaths = pathList;
			hashes        = hashList;
			return true;
		}

		/// <summary>
		/// 比对实际哈希与锁定值；未配置锁定或对应项为空时跳过。
		/// </summary>
		/// <param name="packages">包路径列表。</param>
		/// <param name="expectedHashes">与包同序的期望 SHA-256。</param>
		/// <param name="actualHashes">与包同序的实际 SHA-256。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否全部匹配或未锁定。</returns>
		private static bool TryCompareHashes(IReadOnlyList<string> packages, IReadOnlyList<string> expectedHashes,
		                                     IReadOnlyList<string> actualHashes, out string error)
		{
			error = null;
			if (expectedHashes == null || expectedHashes.Count == 0) return true;
			if (expectedHashes.Count != packages.Count)
			{
				error = $"渠道 SDK 锁定哈希数量（{expectedHashes.Count}）与 SDK 包数量（{packages.Count}）不一致。";
				return false;
			}

			for (var i = 0; i < packages.Count; i++)
			{
				var expected = expectedHashes[i];
				if (string.IsNullOrEmpty(expected)) continue;

				var actual = i < actualHashes.Count ? actualHashes[i] : string.Empty;
				if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
				{
					error = $"渠道 SDK 包哈希与锁定值不符：{ResolvePackagePath(packages[i])}\r\n期望：{expected}\r\n实际：{actual}\r\n如确需更换 SDK，请同步更新 BuildBaseConfig 中该渠道的 m_sdkPackageHashes。";
					return false;
				}
			}

			return true;
		}

		/// <summary>
		/// 注入：幂等清理残留 → 校验 → 写标记 → 按序解压（后者覆盖）→ AssetDatabase.Refresh。
		/// </summary>
		/// <param name="channel">渠道定义。</param>
		/// <param name="buildId">构建编号（写入标记）。</param>
		/// <param name="result">成功时的包路径 / 哈希 / 目标目录。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否成功；无包时成功且不产生目录。</returns>
		public static bool TryInject(BuildChannelDefinition channel, string buildId, out ChannelSdkInjectResult result, out string error)
		{
			result = new ChannelSdkInjectResult { TargetAssetDir = TARGET_ASSET_DIR };
			error  = null;

			if (channel == null)
			{
				error = "渠道定义为空，无法注入渠道 SDK。";
				return false;
			}

			// 幂等：先清掉上次残留（目录 / .meta / 标记），避免叠加上一次注入；渠道无 SDK 时也要清。
			Rollback(false);

			var packages = channel.SdkPackages;
			if (packages == null || packages.Count == 0) return true;

			if (!TryValidate(packages, channel.SdkPackageHashes, out var paths, out var hashes, out error)) return false;
			result.ConfiguredPackages = CopyPackages(packages);
			result.Sha256             = hashes;

			// 记录父目录是否本次新建，回滚时只删除自己建的目录。
			var pluginsDir     = Path.Combine(BuildStateStore.ProjectRoot, "Assets", "Plugins");
			var androidDir     = Path.Combine(pluginsDir, "Android");
			var createdPlugins = !Directory.Exists(pluginsDir);
			var createdAndroid = !Directory.Exists(androidDir);

			// 先写标记再解压：强杀后靠标记在退出 / 启动时清掉半成品。
			if (!WriteMarker(buildId, paths, hashes, createdPlugins, createdAndroid, out error)) return false;
			// 标记已写：域重载时启动清理据此识别“构建进行中”，避免误删正在使用的注入。
			SessionState.SetBool(ACTIVE_SESSION_KEY, true);
			if (!ExtractAll(paths, out error)) return false;

			AssetDatabase.Refresh();
			FuLogger.LogInfo($"渠道 {channel.ChannelId}：已注入 {paths.Length} 个 SDK 包到 {TARGET_ASSET_DIR}。");
			return true;
		}

		/// <summary>
		/// 回滚：删除注入目录 + 目录 `.meta` + 标记，并修剪变空的上级目录。
		/// </summary>
		/// <param name="refreshAssets">是否调用 AssetDatabase.Refresh（编辑器退出时为 false）。</param>
		public static void Rollback(bool refreshAssets)
		{
			var changed    = false;
			var marker     = ReadMarker();
			var targetMeta = TargetFullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + ".meta";

			// 目录与 .meta 分步删除：任一步失败就保留标记，留待下次启动重试。
			try
			{
				if (Directory.Exists(TargetFullPath)) { Directory.Delete(TargetFullPath, true); changed = true; }
			}
			catch (Exception e)
			{
				SessionState.EraseBool(ACTIVE_SESSION_KEY);
				FuLogger.LogError($"回滚渠道 SDK 目录失败：{e.Message}");
				return;
			}

			try
			{
				if (File.Exists(targetMeta)) { File.Delete(targetMeta); changed = true; }
			}
			catch (Exception e)
			{
				SessionState.EraseBool(ACTIVE_SESSION_KEY);
				FuLogger.LogError($"回滚渠道 SDK 目录 .meta 失败：{e.Message}");
				return;
			}

			try
			{
				if (File.Exists(MarkerFullPath)) { File.Delete(MarkerFullPath); changed = true; }
			}
			catch (Exception e)
			{
				SessionState.EraseBool(ACTIVE_SESSION_KEY);
				FuLogger.LogError($"删除渠道 SDK 注入标记失败：{e.Message}");
				return;
			}

			SessionState.EraseBool(ACTIVE_SESSION_KEY);

			// 只按标记里记录的「由本次创建」标志修剪父目录；无标记就不动父目录。
			if (marker != null)
			{
				var pluginsDir = Path.Combine(BuildStateStore.ProjectRoot, "Assets", "Plugins");
				if (marker.CreatedAndroid && DeleteIfEmpty(Path.Combine(pluginsDir, "Android"))) changed = true;
				if (marker.CreatedPlugins && DeleteIfEmpty(pluginsDir)) changed = true;
			}

			// 无残留时不刷新，避免默认渠道（无 SDK）每次构建都触发一次资源刷新。
			if (refreshAssets && changed) AssetDatabase.Refresh();
		}

		/// <summary>
		/// 编辑器启动 / 每次域重载：注册退出清理；若存在标记则启动清理。
		/// </summary>
		[InitializeOnLoadMethod]
		private static void OnInit()
		{
			// 每次域重载都会执行本方法：先退订再订阅，避免重复注册。
			EditorApplication.quitting -= OnEditorQuitting;
			EditorApplication.quitting += OnEditorQuitting;

			if (!File.Exists(MarkerFullPath)) return;

			// SessionState 跨域重载保留、编辑器重启清空：
			// 为 true 说明这是构建过程中的域重载，注入仍在使用，不能清理；
			// 为 false 且标记存在，说明编辑器重启/强杀后的残留，必须清理。
			if (SessionState.GetBool(ACTIVE_SESSION_KEY, false)) return;

			FuLogger.LogWarning("检测到残留的渠道 SDK 注入（上次构建或编辑器异常退出），正在清理。");
			Rollback(true);
		}

		/// <summary>
		/// 编辑器退出：物理清理，不刷新（退出阶段 AssetDatabase 不可用）。
		/// </summary>
		private static void OnEditorQuitting()
		{
			if (File.Exists(MarkerFullPath)) Rollback(false);
		}

		/// <summary>
		/// 写注入标记（先写临时文件再替换，原子写）。
		/// </summary>
		/// <param name="buildId">构建编号。</param>
		/// <param name="paths">包绝对路径。</param>
		/// <param name="hashes">包 SHA256。</param>
		/// <param name="createdPlugins">本次是否创建了 Assets/Plugins 目录。</param>
		/// <param name="createdAndroid">本次是否创建了 Assets/Plugins/Android 目录。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否成功。</returns>
		private static bool WriteMarker(string buildId, string[] paths, string[] hashes, bool createdPlugins, bool createdAndroid, out string error)
		{
			error = null;
			var path = MarkerFullPath;
			var temp = path + ".tmp";
			try
			{
				var directory = Path.GetDirectoryName(path);
				if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

				var marker = new ChannelSdkMarker
				{
					BuildId        = buildId,
					Target         = TARGET_ASSET_DIR,
					Packages       = paths,
					Sha256         = hashes,
					StartedAt      = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
					CreatedPlugins = createdPlugins,
					CreatedAndroid = createdAndroid,
				};

				File.WriteAllText(temp, JsonConvert.SerializeObject(marker, Formatting.Indented));
				if (File.Exists(path)) File.Replace(temp, path, null);
				else File.Move(temp, path);
				return true;
			}
			catch (Exception e)
			{
				try { if (File.Exists(temp)) File.Delete(temp); } catch { /* 临时文件清理失败不影响错误上报。 */ }
				error = $"写注入标记失败：{e.Message}";
				return false;
			}
		}

		/// <summary>
		/// 按序解压全部 zip 到目标目录；同名后者覆盖；防 Zip Slip。
		/// </summary>
		/// <param name="zipPaths">zip 绝对路径（按配置顺序）。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否成功。</returns>
		private static bool ExtractAll(string[] zipPaths, out string error)
		{
			error = null;
			var targetFull = Path.GetFullPath(TargetFullPath);
			try
			{
				Directory.CreateDirectory(targetFull);
			}
			catch (Exception e)
			{
				error = $"创建注入目录失败：{targetFull}（{e.Message}）";
				return false;
			}

			var targetPrefix = targetFull.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

			// 跨全部 zip 记录已写过的目标路径，重复时后者覆盖并告警。
			var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			for (var i = 0; i < zipPaths.Length; i++)
			{
				var zipPath = zipPaths[i];
				try
				{
					using var archive = ZipFile.OpenRead(zipPath);
					for (var j = 0; j < archive.Entries.Count; j++)
					{
						var entry = archive.Entries[j];
						if (string.IsNullOrEmpty(entry.Name)) continue; // 目录项跳过

						if (!IsSafeEntry(entry.FullName))
						{
							error = $"zip 含非法路径：{zipPath} → {entry.FullName}";
							return false;
						}

						var destination = Path.GetFullPath(Path.Combine(targetFull, entry.FullName));
						if (!destination.StartsWith(targetPrefix, StringComparison.OrdinalIgnoreCase))
						{
							error = $"zip 越界路径：{zipPath} → {entry.FullName}";
							return false;
						}

						if (!written.Add(destination)) FuLogger.LogWarning($"SDK 包文件重复，后者覆盖：{entry.FullName}（{zipPath}）");

						var directory = Path.GetDirectoryName(destination);
						if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

						using var input  = entry.Open();
						using var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None);
						input.CopyTo(output);
					}
				}
				catch (Exception e)
				{
					error = $"解压失败：{zipPath}（{e.Message}）";
					return false;
				}
			}

			return true;
		}

		/// <summary>
		/// 拒绝绝对路径、盘符与 `..` 段。
		/// </summary>
		/// <param name="entryName">zip 条目名。</param>
		/// <returns>是否安全。</returns>
		private static bool IsSafeEntry(string entryName)
		{
			if (string.IsNullOrEmpty(entryName)) return false;
			if (Path.IsPathRooted(entryName)) return false;

			var normalized = entryName.Replace('\\', '/');
			if (normalized.Length >= 2 && normalized[1] == ':') return false;
			if (normalized.StartsWith("/", StringComparison.Ordinal)) return false;

			var segments = normalized.Split('/');
			for (var i = 0; i < segments.Length; i++)
			{
				if (segments[i] == "..") return false;
			}

			return true;
		}

		/// <summary>
		/// 读取注入标记；缺失或解析失败返回 null。
		/// </summary>
		/// <returns>标记内容；无标记或读取失败时为 null。</returns>
		private static ChannelSdkMarker ReadMarker()
		{
			try
			{
				if (!File.Exists(MarkerFullPath)) return null;
				return JsonConvert.DeserializeObject<ChannelSdkMarker>(File.ReadAllText(MarkerFullPath));
			}
			catch (Exception e)
			{
				FuLogger.LogWarning($"读取渠道 SDK 注入标记失败，跳过父目录修剪：{e.Message}");
				return null;
			}
		}

		/// <summary>
		/// 目录为空时删除该目录及其 `.meta`。
		/// </summary>
		/// <param name="directory">待删除目录的绝对路径。</param>
		/// <returns>是否删除过目录。</returns>
		private static bool DeleteIfEmpty(string directory)
		{
			if (!Directory.Exists(directory)) return false;
			if (Directory.GetFileSystemEntries(directory).Length > 0) return false;

			try
			{
				Directory.Delete(directory);
				var meta = directory + ".meta";
				if (File.Exists(meta)) File.Delete(meta);
				return true;
			}
			catch (Exception e)
			{
				FuLogger.LogError($"修剪空目录失败：{directory}（{e.Message}）");
				return false;
			}
		}

		/// <summary>
		/// 复制配置中的包路径列表。
		/// </summary>
		/// <param name="packages">配置中的包路径。</param>
		/// <returns>数组。</returns>
		private static string[] CopyPackages(IReadOnlyList<string> packages)
		{
			var result = new string[packages.Count];
			for (var i = 0; i < packages.Count; i++) result[i] = packages[i] ?? string.Empty;
			return result;
		}

		/// <summary>
		/// 字节数组转小写十六进制串。
		/// </summary>
		/// <param name="bytes">字节数组。</param>
		/// <returns>十六进制串。</returns>
		private static string ToHex(byte[] bytes)
		{
			var builder = new StringBuilder(bytes.Length * 2);
			for (var i = 0; i < bytes.Length; i++) builder.Append(bytes[i].ToString("x2"));
			return builder.ToString();
		}
	}
}

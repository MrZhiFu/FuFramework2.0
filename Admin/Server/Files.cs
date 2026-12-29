using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 管理状态、网关配置与只读发行包的文件边界。
/// </summary>
internal static class Files
{
	/// <summary>
	/// 读取本地受信配置。
	/// </summary>
	/// <param name="path">文件路径。</param>
	/// <returns>配置对象。</returns>
	internal static JsonObject Read(string path) =>
		JsonNode.Parse(File.ReadAllBytes(path))?.AsObject() ?? throw new InvalidDataException("配置文件不能为空。");

	/// <summary>
	/// 在相同目录写完整再替换，避免网关读到半份配置。
	/// </summary>
	/// <param name="path">目标文件。</param>
	/// <param name="data">完整内容。</param>
	internal static void Write(string path, JsonObject data)
	{
		var temp = path + "." + Guid.NewGuid().ToString("N") + ".new";
		try
		{
			using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
				if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temp, UnixFileMode.UserRead | UnixFileMode.UserWrite);
				stream.Write(System.Text.Encoding.UTF8.GetBytes(data.ToJsonString()));
				stream.Flush(true);
			}
			File.Move(temp, path, true);
		}
		finally
		{
			File.Delete(temp);
		}
	}

	/// <summary>
	/// 版本是单一目录名，禁止路径、设备命名空间和相对跳转。
	/// </summary>
	/// <param name="name">版本名。</param>
	/// <returns>语法是否合法。</returns>
	private static bool ValidName(string name)
	{
		if (name.Length is 0 or > Limits.NAME_LIMIT || !char.IsAsciiLetterOrDigit(name[0]) ||
		    name.EndsWith('.') || name.Contains("..", StringComparison.Ordinal)) return false;
		foreach (var c in name)
			if (!char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_' and not '.') return false;
		return true;
	}

	/// <summary>
	/// 遍历时逐层拒绝符号链接与重解析点，禁止发布包覆盖托管启动配置。
	/// </summary>
	/// <param name="directory">发行包子树。</param>
	/// <param name="destination">目标目录，空表示仅校验。</param>
	private static void Walk(DirectoryInfo directory, string? destination)
	{
		if (directory.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new ApiError(400, "产物目录不能是链接。");
		if (destination != null) Directory.CreateDirectory(destination);
		foreach (var entry in directory.EnumerateFileSystemInfos())
		{
			if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new ApiError(400, "产物中禁止链接。");
			if (entry.Name.Equals("app_config.json", StringComparison.OrdinalIgnoreCase))
				throw new ApiError(400, "产物中不能包含固定启动配置。");
			var target = destination == null ? null : Path.Combine(destination, entry.Name);
			if (entry is DirectoryInfo nested) Walk(nested, target);
			else if (target != null) File.Copy(entry.FullName, target);
		}
	}

	/// <summary>
	/// 仅从实际发行目录精确匹配版本，避免 Windows 别名指向其他版本。
	/// </summary>
	/// <param name="root">产物根。</param>
	/// <param name="version">用户选择的版本。</param>
	/// <returns>已校验的发行目录。</returns>
	internal static DirectoryInfo Release(string root, string version)
	{
		if (ValidName(version))
		{
			foreach (var directory in new DirectoryInfo(root).EnumerateDirectories())
			{
				if (directory.Name == version && Complete(directory)) return directory;
			}
		}
		throw new ApiError(400, "请选择产物目录内的完整发行版本。");
	}

	/// <summary>
	/// 发行包和本地版本都需要检查必要文件与链接。
	/// </summary>
	/// <param name="directory">待检查的完整目录。</param>
	/// <returns>是否具备启动器和热更入口。</returns>
	private static bool Complete(DirectoryInfo directory)
	{
		Walk(directory, null);
		return File.Exists(Path.Combine(directory.FullName, Limits.LAUNCHER)) &&
		       File.Exists(Path.Combine(directory.FullName, "hotfix", Limits.HOTFIX));
	}

	/// <summary>
	/// 排除未发布完成的版本和包含链接的目录。
	/// </summary>
	/// <param name="root">产物根。</param>
	/// <returns>网页可以选择的发行版本。</returns>
	internal static JsonArray Catalog(string root)
	{
		var list = new JsonArray();
		foreach (var directory in new DirectoryInfo(root).EnumerateDirectories())
		{
			try
			{
				if (!ValidName(directory.Name) || !Complete(directory)) continue;
				var row = new JsonObject { ["version"] = directory.Name };
				var path = Path.Combine(directory.FullName, "manifest.json");
				if (File.Exists(path))
				{
					var manifest = Read(path);
					row["branch"] = manifest["branch"]?.ToString();
					row["commit"] = manifest["commit"]?.ToString();
					row["dirty"] = manifest["dirty"]?.DeepClone();
				}
				list.Add(row);
			}
			catch (Exception error) when (error is ApiError or InvalidDataException or System.Text.Json.JsonException or InvalidOperationException)
			{
				// 跳过无效清单、链接或包含固定配置的发行目录。
			}
		}
		return list;
	}

	/// <summary>
	/// 在环境私有目录保存完整版本。发布成功前任何中间文件都不参与启动。
	/// </summary>
	/// <param name="config">宿主配置。</param>
	/// <param name="instance">目标环境。</param>
	/// <param name="version">发布版本。</param>
	/// <returns>独立运行目录。</returns>
	internal static string Prepare(Configuration config, Instance instance, string version)
	{
		if (!ValidName(version)) throw new ApiError(400, "请指定合法的版本名。");
		var root = Path.Combine(config.Root, instance.Id);
		if (Directory.CreateDirectory(root).Attributes.HasFlag(FileAttributes.ReparsePoint))
			throw new ApiError(409, "环境目录不能是链接。");
		var target = Path.Combine(root, "release-" + version);
		if (Directory.Exists(target))
		{
			// 已部署的本地快照独立于外部产物保留策略，仍须拒绝文件系统别名。
			foreach (var candidate in new DirectoryInfo(root).EnumerateDirectories())
				if (candidate.Name == "release-" + version && Complete(candidate)) return target;
			throw new ApiError(409, "本地版本不完整或名称冲突。");
		}
		var source = Release(config.Artifacts, version);
		var staging = Path.Combine(root, Guid.NewGuid().ToString("N"));
		Walk(source, staging);
		VerifyManifest(staging, version);
		Directory.Move(staging, target);
		return target;
	}

	/// <summary>
	/// 对已复制的 ServerOps 发行包逐项核验。只枚举实际文件，清单内的文本不参与路径拼接。
	/// </summary>
	/// <param name="directory">尚未启用的暂存目录。</param>
	/// <param name="version">选中的版本。</param>
	private static void VerifyManifest(string directory, string version)
	{
		var path = Path.Combine(directory, "manifest.json");
		if (!File.Exists(path)) return;
		var manifest = Read(path);
		if (manifest["version"] != null && manifest["version"]?.GetValue<string>() != version)
			throw new ApiError(409, "产物清单与版本名称不一致。");
		if (manifest["files"] == null) return;
		var hashes = manifest["files"]!.AsObject();
		var count = 0;
		foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
		{
			var name = Path.GetRelativePath(directory, file).Replace('\\', '/');
			if (name == "manifest.json") continue;
			using var stream = File.OpenRead(file);
			if (hashes[name]?.GetValue<string>() != Convert.ToHexString(SHA256.HashData(stream)))
				throw new ApiError(409, "发行文件与清单摘要不一致，已取消发布。");
			count++;
		}
		if (count != hashes.Count) throw new ApiError(409, "发行文件数量与清单不一致。");
	}

	/// <summary>
	/// 读取已部署版本的可选分支描述。
	/// </summary>
	/// <param name="directory">完整发行目录。</param>
	/// <returns>分支名或空白。</returns>
	internal static string Branch(string directory)
	{
		var path = Path.Combine(directory, "manifest.json");
		if (!File.Exists(path)) return string.Empty;
		return Read(path)["branch"] is JsonValue value && value.TryGetValue<string>(out var branch) ? branch : string.Empty;
	}

	/// <summary>
	/// 热更只允许替换 hotfix 内文件，宿主、框架与配置变化必须整包部署。
	/// </summary>
	/// <param name="active">当前完整发布目录。</param>
	/// <param name="next">新版本目录。</param>
	/// <returns>供 Game 指定的单层目录名。</returns>
	internal static string StageHotfix(string active, string next)
	{
		var current = Fingerprints(active);
		foreach (var entry in Fingerprints(next))
		{
			if (!current.Remove(entry.Key, out var digest) || digest != entry.Value)
				throw new ApiError(409, "宿主或数据文件变化，请整包部署。");
		}
		if (current.Count != 0) throw new ApiError(409, "宿主或数据文件变化，请整包部署。");
		var name = "hf" + Guid.NewGuid().ToString("N");
		Walk(new DirectoryInfo(Path.Combine(next, "hotfix")), Path.Combine(active, name));
		return name;
	}

	/// <summary>
	/// 排除运行期间生成的日志、符号和临时文件。
	/// </summary>
	/// <param name="root">运行目录。</param>
	/// <returns>参与热更兼容性比较的文件指纹。</returns>
	private static Dictionary<string, string> Fingerprints(string root)
	{
		var result = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
		{
			var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
			if (relative.StartsWith("hotfix/", StringComparison.Ordinal) ||
			    (relative.StartsWith("hf", StringComparison.Ordinal) && relative.IndexOf('/') == 34)) continue;
			if (relative != "client.json" && !relative.StartsWith("Data/", StringComparison.Ordinal) &&
			    Path.GetExtension(path) is not (".dll" or ".so" or ".dylib") &&
			    !relative.EndsWith(".deps.json", StringComparison.Ordinal) &&
			    !relative.EndsWith(".runtimeconfig.json", StringComparison.Ordinal)) continue;
			using var stream = File.OpenRead(path);
			result.Add(relative, Convert.ToHexString(SHA256.HashData(stream)));
		}
		return result;
	}
}

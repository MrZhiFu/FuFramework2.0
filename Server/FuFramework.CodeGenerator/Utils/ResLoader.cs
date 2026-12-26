using System;
using System.IO;
using System.Reflection;
using System.Text;

// ReSharper disable once CheckNamespace
namespace FuFramework.CodeGenerator.Utils;

/// <summary>
/// 读取生成器程序集中嵌入的模板和依赖。
/// </summary>
public static class ResLoader
{
	/// <summary>
	/// 按 UTF-8 读取指定模板。
	/// </summary>
	/// <param name="resourceName">模板目录下的资源名称。</param>
	/// <returns>模板文本，资源不存在时返回空。</returns>
	public static string LoadTemplate(string resourceName)
	{
		var name = $"FuFramework.CodeGenerator.Template.{resourceName}";
		using var stream = typeof(ResLoader).Assembly.GetManifestResourceStream(name);
		if (stream == null) return null;

		using var reader = new StreamReader(stream, Encoding.UTF8);
		return reader.ReadToEnd();
	}

	/// <summary>
	/// 注册编译器依赖解析回调，优先复用已加载的同版本程序集。
	/// </summary>
	public static void LoadDll()
	{
		AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
		{
			var name = new AssemblyName(args.Name);
			foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				if (assembly.FullName == name.FullName) return assembly;
			}

			var resourceName = $"FuFramework.CodeGenerator.{name.Name}.dll";
			using var resourceStream = typeof(ResLoader).Assembly.GetManifestResourceStream(resourceName);
			if (resourceStream == null) return null;

			using var memoryStream = new MemoryStream();
			resourceStream.CopyTo(memoryStream);
			return Assembly.Load(memoryStream.ToArray());
		};
	}
}

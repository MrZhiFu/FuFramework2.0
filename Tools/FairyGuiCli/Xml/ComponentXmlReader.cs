using System.Xml.Linq;

namespace FairyGuiCli;

/// <summary>
/// 组件 XML 读取器 — 从 package.xml 查找组件路径并读取内容。
/// 翻译自 Python editor_tools._read_component_xml。
/// </summary>
public static class ComponentXmlReader
{
    /// <summary>
    /// 读取组件 XML 内容。
    /// 先从 package.xml 的 resources 里查找组件路径，找不到再直接尝试。
    /// </summary>
    public static string? ReadComponentXml(ProjectContext ctx, string packageName, string componentName)
    {
        var pkgDir = ctx.GetPackageDir(packageName);
        if (!Directory.Exists(pkgDir)) return null;

        // 从 package.xml 查找组件路径
        var packageXml = Path.Combine(pkgDir, "package.xml");
        if (File.Exists(packageXml))
        {
            try
            {
                var doc = XDocument.Load(packageXml);
                var resources = doc.Root?.Element("resources");
                if (resources != null)
                {
                    foreach (var res in resources.Elements())
                    {
                        if (res.Name.LocalName == "component")
                        {
                            var name = res.Attribute("name")?.Value ?? "";
                            if (name.Replace(".xml", "") == componentName || name == componentName)
                            {
                                var resPath = (res.Attribute("path")?.Value ?? "").Trim('/');
                                if (!string.IsNullOrEmpty(resPath))
                                {
                                    var compFile = Path.Combine(pkgDir, resPath, $"{componentName}.xml");
                                    if (File.Exists(compFile))
                                        return File.ReadAllText(compFile);
                                }
                                break;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        // 直接尝试 pkgDir/componentName.xml
        var directFile = Path.Combine(pkgDir, $"{componentName}.xml");
        if (File.Exists(directFile))
            return File.ReadAllText(directFile);

        return null;
    }
}

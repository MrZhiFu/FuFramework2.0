using System.Xml.Linq;

namespace FairyGuiCli;

/// <summary>
/// 组件解析器 — 将组件 XML 解析为自然语言结构描述。
/// 翻译自 Python xml_parser.py + description_gen.py（简化版，步骤3完善）。
/// </summary>
public static class ComponentParser
{
    public static string? Parse(ProjectContext ctx, string packageName, string componentName)
    {
        var xml = ComponentXmlReader.ReadComponentXml(ctx, packageName, componentName);
        if (xml == null) return null;

        try
        {
            var doc = XDocument.Parse(xml);
            var root = doc.Root!;
            var lines = new List<string>();

            // 基础属性
            var size = root.Attribute("size")?.Value ?? "未知";
            lines.Add($"# 组件: {packageName}/{componentName}");
            lines.Add($"- 尺寸: {size}");

            var ext = root.Attribute("extension")?.Value;
            if (!string.IsNullOrEmpty(ext))
                lines.Add($"- 扩展类型: {ext}");

            // 控制器
            var controllers = root.Elements("controller").ToList();
            if (controllers.Count > 0)
            {
                lines.Add($"\n## 控制器 ({controllers.Count})");
                foreach (var ctrl in controllers)
                {
                    var name = ctrl.Attribute("name")?.Value ?? "?";
                    var pages = ctrl.Attribute("pages")?.Value ?? "";
                    var pageNames = pages.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    var pageLabels = new List<string>();
                    for (int i = 1; i < pageNames.Length; i += 2) pageLabels.Add(pageNames[i]);
                    lines.Add($"  - {name}: {pageLabels.Count} 页 [{string.Join(", ", pageLabels)}]");
                }
            }

            // 显示列表
            var displayList = root.Element("displayList");
            if (displayList != null)
            {
                var elements = displayList.Elements().ToList();
                lines.Add($"\n## 显示列表 ({elements.Count} 个元素)");
                foreach (var elem in elements)
                {
                    var tag = elem.Name.LocalName;
                    var name = elem.Attribute("name")?.Value ?? "(无名)";
                    var id = elem.Attribute("id")?.Value ?? "";
                    var src = elem.Attribute("pkg") != null ? $" pkg={elem.Attribute("pkg")?.Value}" : "";
                    src += elem.Attribute("src") != null ? $" src={elem.Attribute("src")?.Value}" : "";
                    lines.Add($"  - [{tag}] {name} (id={id}){src}");
                }
            }

            return string.Join("\n", lines);
        }
        catch (Exception e)
        {
            return $"解析失败: {e.Message}\n\n原始 XML:\n{xml}";
        }
    }
}

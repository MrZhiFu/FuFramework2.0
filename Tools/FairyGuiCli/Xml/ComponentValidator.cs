using System.Xml.Linq;

namespace FairyGuiCli;

/// <summary>
/// 组件验证器 — 检查组件 XML 是否符合规范。
/// 翻译自 Python component_tools.fg_validate_component（简化版）。
/// </summary>
public sealed record ValidationIssue(string Severity, string Message);

public static class ComponentValidator
{
    public static List<ValidationIssue> Validate(string xml, string packageName, string componentName)
    {
        var issues = new List<ValidationIssue>();

        try
        {
            var doc = XDocument.Parse(xml);
            var root = doc.Root!;

            // 检查 size 属性
            if (root.Attribute("size") == null)
                issues.Add(new("warn", "缺少 size 属性"));

            // 检查 displayList
            var displayList = root.Element("displayList");
            if (displayList == null)
                issues.Add(new("info", "没有 displayList（空组件）"));

            // 检查元素 ID 重复
            var ids = new HashSet<string>();
            if (displayList != null)
            {
                foreach (var elem in displayList.Elements())
                {
                    var id = elem.Attribute("id")?.Value;
                    if (id != null)
                    {
                        if (ids.Contains(id))
                            issues.Add(new("error", $"元素 ID 重复: {id} ({elem.Attribute("name")?.Value})"));
                        ids.Add(id);
                    }
                }
            }
        }
        catch (Exception e)
        {
            issues.Add(new("error", $"XML 解析失败: {e.Message}"));
        }

        return issues;
    }
}

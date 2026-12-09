using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace FairyGuiCli.Commands;

/// <summary>
/// 包/资源查询命令 — 只读操作，直接解析 assets/ 下的 package.xml。
/// 所有数据用 JsonNode 构建（AOT 友好，不依赖 dynamic/反射）。
/// </summary>
public static class PackageCommands
{
    /// <summary>packages list — 列出所有 UI 包（直接解析文件）</summary>
    public static int List(ProjectContext ctx, OutputWriter output)
    {
        if (!Directory.Exists(ctx.AssetsPath))
            return output.Error($"UI 项目 assets 目录不存在: {ctx.AssetsPath}");

        var packages = new JsonArray();

        foreach (var pkgDir in Directory.GetDirectories(ctx.AssetsPath))
        {
            var packageXml = Path.Combine(pkgDir, "package.xml");
            if (!File.Exists(packageXml)) continue;

            var pkgName = Path.GetFileName(pkgDir);
            try
            {
                var doc = XDocument.Load(packageXml);
                var root = doc.Root!;
                var pkgId = root.Attribute("id")?.Value ?? "";
                var resources = root.Element("resources");
                var resCount = resources?.Elements().Count() ?? 0;

                packages.Add(new JsonObject { ["name"] = pkgName, ["id"] = pkgId, ["resources"] = resCount });
            }
            catch (Exception e)
            {
                packages.Add(new JsonObject { ["name"] = pkgName, ["id"] = "parse_error", ["error"] = e.Message });
            }
        }

        if (packages.Count == 0)
            return output.Text("未找到任何 UI 包");

        return output.Data(packages);
    }

    /// <summary>packages info — 包详情（含完整组件列表，不截断）</summary>
    public static int Info(ProjectContext ctx, OutputWriter output, string? packageName)
    {
        if (string.IsNullOrEmpty(packageName))
            return output.Error("用法: packages info <包名>");

        var pkgDir = ctx.GetPackageDir(packageName!);
        var packageXml = Path.Combine(pkgDir, "package.xml");

        if (!Directory.Exists(pkgDir))
            return output.Error($"包不存在: {packageName}");
        if (!File.Exists(packageXml))
            return output.Error($"package.xml 不存在: {packageXml}");

        try
        {
            var doc = XDocument.Load(packageXml);
            var root = doc.Root!;
            var pkgId = root.Attribute("id")?.Value ?? "";
            var resources = root.Element("resources");

            var counts = new JsonObject { ["components"] = 0, ["images"] = 0, ["fonts"] = 0, ["folders"] = 0 };
            var components = new JsonArray();

            if (resources != null)
            {
                foreach (var res in resources.Elements())
                {
                    var tag = res.Name.LocalName;
                    var name = res.Attribute("name")?.Value ?? "";
                    var id = res.Attribute("id")?.Value ?? "";
                    var exported = res.Attribute("exported")?.Value == "true";
                    var path = res.Attribute("path")?.Value ?? "/";

                    switch (tag)
                    {
                        case "component":
                            counts["components"] = counts["components"]!.GetValue<int>() + 1;
                            components.Add(new JsonObject
                            {
                                ["name"] = name,
                                ["id"] = id,
                                ["exported"] = exported,
                                ["path"] = path
                            });
                            break;
                        case "image": counts["images"] = counts["images"]!.GetValue<int>() + 1; break;
                        case "font": counts["fonts"] = counts["fonts"]!.GetValue<int>() + 1; break;
                        case "folder": counts["folders"] = counts["folders"]!.GetValue<int>() + 1; break;
                    }
                }
            }

            var info = new JsonObject
            {
                ["name"] = packageName,
                ["id"] = pkgId,
                ["counts"] = counts,
                ["components"] = components
            };

            return output.Data(info);
        }
        catch (Exception e)
        {
            return output.Error($"解析错误: {e.Message}");
        }
    }

    /// <summary>resources list — 列出包内资源</summary>
    public static int ListResources(ProjectContext ctx, OutputWriter output, string? packageName, string? typeFilter)
    {
        if (string.IsNullOrEmpty(packageName))
            return output.Error("用法: resources list <包名> [--type component|image|font|folder]");

        var pkgDir = ctx.GetPackageDir(packageName!);
        var packageXml = Path.Combine(pkgDir, "package.xml");

        if (!File.Exists(packageXml))
            return output.Error($"package.xml 不存在: {packageXml}");

        try
        {
            var doc = XDocument.Load(packageXml);
            var resources = doc.Root?.Element("resources");
            if (resources == null)
                return output.Text("包内没有资源");

            var items = new JsonArray();

            foreach (var res in resources.Elements())
            {
                var resType = res.Name.LocalName;
                if (typeFilter != null && resType != typeFilter) continue;

                items.Add(new JsonObject
                {
                    ["type"] = resType,
                    ["id"] = res.Attribute("id")?.Value ?? "",
                    ["name"] = res.Attribute("name")?.Value ?? "",
                    ["path"] = res.Attribute("path")?.Value ?? "/",
                    ["exported"] = res.Attribute("exported")?.Value == "true"
                });
            }

            if (items.Count == 0)
                return output.Text(typeFilter != null ? $"包内没有类型为 '{typeFilter}' 的资源" : "包内没有资源");

            return output.Data(items);
        }
        catch (Exception e)
        {
            return output.Error($"解析错误: {e.Message}");
        }
    }

    /// <summary>components search — 跨包模糊搜索组件（大小写不敏感）</summary>
    public static int SearchComponents(ProjectContext ctx, OutputWriter output, string? pattern)
    {
        if (string.IsNullOrEmpty(pattern))
            return output.Error("用法: components search <模式>");

        if (!Directory.Exists(ctx.AssetsPath))
            return output.Error($"assets 目录不存在: {ctx.AssetsPath}");

        var patternLower = pattern!.ToLowerInvariant();
        var results = new JsonArray();

        foreach (var pkgDir in Directory.GetDirectories(ctx.AssetsPath))
        {
            var packageXml = Path.Combine(pkgDir, "package.xml");
            if (!File.Exists(packageXml)) continue;

            var pkgName = Path.GetFileName(pkgDir);
            try
            {
                var doc = XDocument.Load(packageXml);
                var resources = doc.Root?.Element("resources");
                if (resources == null) continue;

                foreach (var res in resources.Elements())
                {
                    if (res.Name.LocalName != "component") continue;
                    var name = res.Attribute("name")?.Value ?? "";
                    // 大小写不敏感匹配：pattern 与 name 都转小写比较
                    if (name.ToLowerInvariant().Contains(patternLower))
                    {
                        results.Add(new JsonObject
                        {
                            ["package"] = pkgName,
                            ["name"] = name,
                            ["id"] = res.Attribute("id")?.Value ?? "",
                            ["exported"] = res.Attribute("exported")?.Value == "true"
                        });
                    }
                }
            }
            catch { }
        }

        if (results.Count == 0)
            return output.Text($"未找到匹配 '{pattern}' 的组件");

        return output.Data(results);
    }

    /// <summary>components read — 读取组件 XML</summary>
    public static int ReadComponent(ProjectContext ctx, OutputWriter output, string? packageName, string? componentName)
    {
        if (string.IsNullOrEmpty(packageName) || string.IsNullOrEmpty(componentName))
            return output.Error("用法: components read <包> <组件名>");

        var xml = ComponentXmlReader.ReadComponentXml(ctx, packageName!, componentName!);
        if (xml == null)
            return output.Error($"找不到组件: {packageName}/{componentName}");

        return output.Text(xml);
    }

    /// <summary>components parse — 解析组件结构</summary>
    public static int ParseComponent(ProjectContext ctx, OutputWriter output, string? packageName, string? componentName)
    {
        if (string.IsNullOrEmpty(packageName) || string.IsNullOrEmpty(componentName))
            return output.Error("用法: components parse <包> <组件名>");

        var desc = ComponentParser.Parse(ctx, packageName!, componentName!);
        if (desc == null)
            return output.Error($"找不到组件: {packageName}/{componentName}");

        return output.Text(desc);
    }

    /// <summary>components validate — 验证组件规范</summary>
    public static int ValidateComponent(ProjectContext ctx, OutputWriter output, string? packageName, string? componentName)
    {
        if (string.IsNullOrEmpty(packageName) || string.IsNullOrEmpty(componentName))
            return output.Error("用法: components validate <包> <组件名>");

        var xml = ComponentXmlReader.ReadComponentXml(ctx, packageName!, componentName!);
        if (xml == null)
            return output.Error($"找不到组件: {packageName}/{componentName}");

        var issues = ComponentValidator.Validate(xml, packageName!, componentName!);
        if (issues.Count == 0)
            return output.Text($"✓ 组件 {packageName}/{componentName} 验证通过，未发现问题");

        var arr = new JsonArray();
        foreach (var issue in issues)
        {
            arr.Add(new JsonObject
            {
                ["severity"] = issue.Severity,
                ["message"] = issue.Message
            });
        }
        return output.Data(new JsonObject { ["issues"] = arr, ["count"] = issues.Count });
    }
}

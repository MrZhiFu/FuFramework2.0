namespace FairyGuiCli;

/// <summary>
/// 轻量级命令行解析器（无第三方依赖，NativeAOT 友好）。
/// 支持: 命令路径（如 "packages list"）、位置参数、--option value、--flag。
/// </summary>
public sealed class ArgParser
{
    private readonly string[] _args;
    private readonly Dictionary<string, string> _options = new();
    private readonly HashSet<string> _flags = new();

    /// <summary>命令路径（args 中的非选项 token，如 ["packages", "list"]）</summary>
    public List<string> CommandTokens { get; } = new();

    public string Command => CommandTokens.Count > 0 ? string.Join(' ', CommandTokens) : "";

    public IReadOnlyList<string> Positionals { get; private set; } = Array.Empty<string>();

    public ArgParser(string[] args)
    {
        _args = args;

        var positionals = new List<string>();
        var tokens = new List<string>();

        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i];

            if (arg.StartsWith("--"))
            {
                // --option=value 或 --option value
                var eqIdx = arg.IndexOf('=');
                if (eqIdx > 0)
                {
                    var key = arg[..eqIdx];
                    var val = arg[(eqIdx + 1)..];
                    _options[key] = val;
                }
                else if (i + 1 < args.Length && !args[i + 1].StartsWith("--"))
                {
                    // 下一个 token 是值
                    _options[arg] = args[++i];
                }
                else
                {
                    // 布尔 flag
                    _flags.Add(arg);
                }
            }
            else if (arg is "-h")
            {
                _flags.Add("--help");
            }
            else
            {
                tokens.Add(arg);
            }
        }

        // 区分命令 token 和位置参数：
        // 前两个 token 作为命令路径（如 "packages list"），其余是位置参数
        if (tokens.Count >= 1) CommandTokens.Add(tokens[0]);
        if (tokens.Count >= 2)
        {
            // 第二个 token：如果它是已知的子命令词就归入命令路径，否则是位置参数
            if (IsKnownSubcommand(tokens[0], tokens[1]))
            {
                CommandTokens.Add(tokens[1]);
                positionals = tokens.Skip(2).ToList();
            }
            else
            {
                positionals = tokens.Skip(1).ToList();
            }
        }
        Positionals = positionals;
    }

    /// <summary>已知的子命令词，用于区分 "packages list" vs "packages ComponentA"</summary>
    private static bool IsKnownSubcommand(string cmd, string token) => cmd switch
    {
        "packages" => token is "list" or "info",
        "resources" => token is "list",
        "components" => token is "search" or "read" or "parse" or "validate",
        "editor" => token is "activate" or "reload" or "open" or "preview"
            or "screenshot" or "start-test" or "capture-preview" or "stop-test"
            or "list-controllers" or "switch-controller" or "select-element"
            or "save" or "close" or "status",
        "publish" => token is "package" or "all",
        "instances" => token is "list",
        "plugin" => token is "reload",
        _ => false
    };

    public string? GetOption(string name) => _options.TryGetValue($"--{name}", out var v) ? v : null;
    public bool HasOption(string name) => _options.ContainsKey($"--{name}") || _flags.Contains($"--{name}");
    public bool HasFlag(string name) => _flags.Contains($"--{name}");

    public int GetIntOption(string name, int defaultValue)
    {
        var v = GetOption(name);
        return int.TryParse(v, out var i) ? i : defaultValue;
    }

    public string? GetPositional(int index) =>
        index < Positionals.Count ? Positionals[index] : null;
}

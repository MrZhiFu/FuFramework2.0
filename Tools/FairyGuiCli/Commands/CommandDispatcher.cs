using FairyGuiCli.Bridge;

namespace FairyGuiCli.Commands;

/// <summary>
/// 命令分发器 — 根据解析的命令路由到对应的 handler，并处理 --help 路由。
/// </summary>
public sealed class CommandDispatcher
{
    private readonly ProjectContext _ctx;
    private readonly CommandQueue _queue;
    private readonly OutputWriter _out;
    private readonly int _timeoutOverride;

    public CommandDispatcher(ProjectContext ctx, CommandQueue queue, OutputWriter output, int timeoutOverride)
    {
        _ctx = ctx;
        _queue = queue;
        _out = output;
        _timeoutOverride = timeoutOverride;
    }

    public int Execute(ArgParser args)
    {
        // 帮助：优先按子命令路由专属帮助，命中则显示；否则显示全局帮助
        if (args.HasOption("help") || args.Command is "help")
        {
            var specific = HelpTexts.ForCommand(args.Command);
            Console.WriteLine(specific ?? HelpTexts.Global);
            return 0;
        }

        return args.Command switch
        {
            "status" => StatusCommand.Run(_ctx, _queue, _out, _timeoutOverride),
            "instances list" => InstancesCommand.List(_out, args.GetOption("root")),
            "packages list" => PackageCommands.List(_ctx, _out),
            "packages info" => PackageCommands.Info(_ctx, _out, args.GetPositional(0)),
            "resources list" => PackageCommands.ListResources(_ctx, _out, args.GetPositional(0), args.GetOption("type")),
            "components search" => PackageCommands.SearchComponents(_ctx, _out, args.GetPositional(0)),
            "components read" => PackageCommands.ReadComponent(_ctx, _out, args.GetPositional(0), args.GetPositional(1)),
            "components parse" => PackageCommands.ParseComponent(_ctx, _out, args.GetPositional(0), args.GetPositional(1)),
            "components validate" => PackageCommands.ValidateComponent(_ctx, _out, args.GetPositional(0), args.GetPositional(1)),

            "editor activate" => EditorCommands.Activate(_queue, _out, _timeoutOverride),
            "editor reload" => EditorCommands.Reload(_queue, _out, args.GetPositional(0), _timeoutOverride),
            "editor open" => EditorCommands.Open(_queue, _out, args.GetPositional(0), args.GetPositional(1), _timeoutOverride),
            "editor preview" => EditorCommands.Preview(_queue, _out, args.GetPositional(0), args.GetPositional(1), _timeoutOverride),
            "editor screenshot" => EditorCommands.Screenshot(_ctx, _queue, _out, args.GetOption("target") ?? "editor", args.GetOption("name"), _timeoutOverride),
            "editor start-test" => EditorCommands.StartTest(_queue, _out, args.GetPositional(0), args.GetPositional(1), args.GetOption("device"), _timeoutOverride),
            "editor capture-preview" => EditorCommands.CapturePreview(_queue, _out, args.GetOption("name"), args.GetOption("device"), _timeoutOverride),
            "editor stop-test" => EditorCommands.StopTest(_queue, _out, _timeoutOverride),
            "editor list-controllers" => EditorCommands.ListControllers(_queue, _out, _timeoutOverride),
            "editor switch-controller" => EditorCommands.SwitchController(_ctx, _queue, _out, args.GetPositional(0), args.GetIntOption("index", -1), args.GetOption("page"), _timeoutOverride),
            "editor select-element" => EditorCommands.SelectElement(_queue, _out, args.GetPositional(0), _timeoutOverride),
            "editor save" => EditorCommands.Save(_queue, _out, _timeoutOverride),
            "editor close" => EditorCommands.Close(_queue, _out, _timeoutOverride),

            "publish package" => PublishCommands.PublishPackage(_queue, _out, args.GetPositional(0), _timeoutOverride),
            "publish all" => PublishCommands.PublishAll(_queue, _out, _timeoutOverride),
            "plugin reload" => EditorCommands.ReloadPlugin(_ctx, _queue, _out, _timeoutOverride),

            "" => NoCommand(),
            _ => UnknownCommand(args.Command)
        };
    }

    private int NoCommand()
    {
        Console.WriteLine(HelpTexts.Global);
        return 0;
    }

    private int UnknownCommand(string cmd)
    {
        return _out.Error($"未知命令: {cmd}\n运行 fairygui-cli --help 查看可用命令。");
    }
}

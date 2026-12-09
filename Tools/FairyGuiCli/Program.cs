using FairyGuiCli.Bridge;
using FairyGuiCli.Commands;
using FairyGuiCli.Platform;

namespace FairyGuiCli;

public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine(HelpTexts.Global);
            return 0;
        }

        try
        {
            return Run(args);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // 顶层错误兜底：输出到 stderr，返回非零退出码
            Console.Error.WriteLine($"[fairygui-cli] 错误: {e}");
            return 1;
        }
    }

    private static int Run(string[] args)
    {
        var parser = new ArgParser(args);
        string? projectOverride = parser.GetOption("project");
        int timeoutOverride = parser.GetIntOption("timeout", 0);

        // 建立项目上下文（help/instances/status 不需要有效项目上下文）
        // status 是诊断命令，即使项目目录异常也应能运行并报告问题
        ProjectContext ctx;
        bool bypassValidation = parser.HasFlag("help") ||
                                parser.Command is "help" or "instances list" or "instances" or "status";
        try
        {
            ctx = new ProjectContext(projectOverride);
        }
        catch (DirectoryNotFoundException e)
        {
            if (bypassValidation)
            {
                ctx = new ProjectContext(projectOverride, ignoreValidation: true);
            }
            else
            {
                Console.Error.WriteLine(e.Message);
                return 2;
            }
        }

        var queue = new CommandQueue(ctx.BridgePath);
        var output = new OutputWriter();
        var dispatch = new CommandDispatcher(ctx, queue, output, timeoutOverride);

        return dispatch.Execute(parser);
    }
}

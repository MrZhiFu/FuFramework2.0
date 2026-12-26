using System;
using System.Threading.Tasks;
using Serilog;

// ReSharper disable once CheckNamespace
namespace FuFramework.Foundation.Logger;

/// <summary>
/// 管理默认日志目标，写入信息及警告，控制台输出可单独开启。
/// </summary>
public static partial class LogHelper
{
	/// <summary>
	/// 内部日志记录器实例
	/// </summary>
	private static ILogger s_logger;

	/// <summary>
	/// 将待写日志全部写出并关闭记录器。
	/// </summary>
	public static void FlushAndSave()
	{
		Log.CloseAndFlush();
	}

	/// <summary>
	/// 异步将待写日志全部写出并关闭记录器。
	/// </summary>
	/// <returns>日志文件关闭后完成。</returns>
	public static async ValueTask CloseAndFlushAsync()
	{
		await Log.CloseAndFlushAsync();
	}

	/// <summary>
	/// 设置日志记录器
	/// </summary>
	/// <param name="logger">要设置的日志记录器实例</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出此异常</exception>
	public static void SetLogger(ILogger logger)
	{
		ArgumentNullException.ThrowIfNull(logger);
		s_logger = logger;
	}

	/// <summary>
	/// 获取当前使用的日志记录器
	/// </summary>
	/// <returns>返回当前设置的日志记录器，如果未设置则返回Serilog的默认Logger</returns>
	private static ILogger GetLogger()
	{
		return s_logger ?? Log.Logger;
	}

	/// <summary>
	/// 将格式化后的消息写到控制台。
	/// </summary>
	/// <param name="message">要记录的信息消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void Console(string message, params object[] args)
	{
		System.Console.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}]{FormatMessage(message, args)}");
	}

	/// <summary>
	/// 外部文本可能包含未配对的花括号，格式无效时仍需保留原消息。
	/// </summary>
	/// <param name="message">原消息或带数字占位符的模板。</param>
	/// <param name="args">模板对应的参数。</param>
	/// <returns>可直接输出的文本。</returns>
	private static string FormatMessage(string message, object[] args)
	{
		if (args == null || args.Length == 0) return message;
		try
		{
			return string.Format(message, args);
		}
		catch (FormatException)
		{
			return message;
		}
	}

	/// <summary>
	/// 记录信息消息
	/// </summary>
	/// <param name="message">要记录的信息对象</param>
	public static void Info(object message)
	{
		GetLogger().Information(message?.ToString() ?? "null object");
	}

	/// <summary>
	/// 记录带有格式参数的信息消息。
	/// </summary>
	/// <param name="message">要记录的信息消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void Info(string message, params object[] args)
	{
		GetLogger().Information(message, args);
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有格式参数的信息消息
	/// </summary>
	/// <param name="logger">要使用的日志记录器实例</param>
	/// <param name="message">要记录的信息消息</param>
	/// <param name="args">消息的格式参数</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出此异常</exception>
	public static void Info(ILogger logger, string message, params object[] args)
	{
		ArgumentNullException.ThrowIfNull(logger);
		logger.Information(message, args);
	}

	/// <summary>
	/// 记录带有格式参数的信息消息并输出到控制台。
	/// </summary>
	/// <param name="message">要记录的信息消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void InfoConsole(string message, params object[] args)
	{
		Info(message, args);
		Console(message, args);
	}

	/// <summary>
	/// 记录信息消息。
	/// </summary>
	/// <param name="msg">要记录的异常对象。</param>
	public static void Info(Exception msg)
	{
		Info(GetLogger(), msg);
	}

	/// <summary>
	/// 使用指定的日志记录器记录异常信息
	/// </summary>
	/// <param name="logger">要使用的日志记录器实例</param>
	/// <param name="exception">要记录的异常对象</param>
	public static void Info(ILogger logger, Exception exception)
	{
		ArgumentNullException.ThrowIfNull(logger);
		logger.Information(exception, "{MessageText:l}", exception.Message);
	}

	/// <summary>
	/// 使用指定的日志记录器记录异常信息并输出到控制台
	/// </summary>
	/// <param name="logger">要使用的日志记录器实例</param>
	/// <param name="exception">要记录的异常对象</param>
	public static void InfoConsole(ILogger logger, Exception exception)
	{
		Info(logger, exception);
		Console(exception.ToString());
	}

	/// <summary>
	/// 记录带有标签的信息消息。
	/// </summary>
	/// <param name="tag">日志标签</param>
	/// <param name="message">要记录的信息消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void Info(string tag, string message, params object[] args)
	{
		Info("[" + tag + "] " + message, args);
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有标签的信息消息
	/// </summary>
	/// <param name="logger">要使用的日志记录器实例</param>
	/// <param name="tag">日志标签</param>
	/// <param name="message">要记录的信息消息</param>
	/// <param name="args">消息的格式参数</param>
	public static void Info(ILogger logger, string tag, string message, params object[] args)
	{
		Info(logger, "[" + tag + "] " + message, args);
	}

	/// <summary>
	/// 记录带有标签的信息消息并输出到控制台。
	/// </summary>
	/// <param name="tag">日志标签</param>
	/// <param name="message">要记录的信息消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void InfoConsole(string tag, string message, params object[] args)
	{
		Info(tag, message, args);
		Console("[" + tag + "] " + message, args);
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有标签的信息消息并输出到控制台
	/// </summary>
	/// <param name="logger">要使用的日志记录器实例</param>
	/// <param name="tag">日志标签</param>
	/// <param name="message">要记录的信息消息</param>
	/// <param name="args">消息的格式参数</param>
	public static void InfoConsole(ILogger logger, string tag, string message, params object[] args)
	{
		Info(logger, tag, message, args);
		Console("[" + tag + "] " + message, args);
	}

	/// <summary>
	/// 记录带有标签的对象信息。
	/// </summary>
	/// <param name="tag">日志标签</param>
	/// <param name="message">要记录的信息对象</param>
	public static void Info(string tag, object message)
	{
		GetLogger().Information("[" + tag + "] " + (message?.ToString() ?? "null object"));
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有标签的对象信息
	/// </summary>
	/// <param name="logger">要使用的日志记录器实例</param>
	/// <param name="tag">日志标签</param>
	/// <param name="message">要记录的信息对象</param>
	public static void Info(ILogger logger, string tag, object message)
	{
		logger.Information("[" + tag + "] " + (message?.ToString() ?? "null object"));
	}

	/// <summary>
	/// 记录警告消息。
	/// </summary>
	/// <param name="message">要记录的警告消息。</param>
	public static void Warn(string message)
	{
		GetLogger().Warning(message);
	}

	/// <summary>
	/// 使用指定的日志记录器记录警告消息。
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例。</param>
	/// <param name="message">要记录的警告消息。</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出。</exception>
	public static void Warn(ILogger logger, string message)
	{
		ArgumentNullException.ThrowIfNull(logger);
		logger.Warning(message);
	}

	/// <summary>
	/// 记录带有格式参数的警告消息。
	/// </summary>
	/// <param name="message">要记录的警告消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void Warn(string message, params object[] args)
	{
		GetLogger().Warning(message, args);
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有格式参数的警告消息。
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例。</param>
	/// <param name="message">要记录的警告消息。</param>
	/// <param name="args">消息的格式参数。</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出。</exception>
	public static void Warn(ILogger logger, string message, params object[] args)
	{
		ArgumentNullException.ThrowIfNull(logger);
		logger.Warning(message, args);
	}

	/// <summary>
	/// 记录带有格式参数的警告消息。
	/// </summary>
	/// <param name="message">要记录的警告消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void WarnConsole(string message, params object[] args)
	{
		Warn(message, args);
		System.Console.ForegroundColor = ConsoleColor.Yellow;
		Console(message, args);
		System.Console.ResetColor();
	}

	/// <summary>
	/// 记录带有标签的警告消息。
	/// </summary>
	/// <param name="tag">日志标签</param>
	/// <param name="message">要记录的警告消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void Warn(string tag, string message, params object[] args)
	{
		GetLogger().Warning("[" + tag + "] " + message, args);
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有标签的警告消息。
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例。</param>
	/// <param name="tag">日志标签。</param>
	/// <param name="message">要记录的警告消息。</param>
	/// <param name="args">消息的格式参数。</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出。</exception>
	public static void Warn(ILogger logger, string tag, string message, params object[] args)
	{
		ArgumentNullException.ThrowIfNull(logger);
		logger.Warning("[" + tag + "] " + message, args);
	}

	/// <summary>
	/// 记录带有标签的警告消息并输出到控制台。
	/// </summary>
	/// <param name="tag">日志标签</param>
	/// <param name="message">要记录的警告消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void WarnConsole(string tag, string message, params object[] args)
	{
		Warn(tag, message, args);
		System.Console.ForegroundColor = ConsoleColor.Yellow;
		Console("[" + tag + "] " + message, args);
		System.Console.ResetColor();
	}
}

using System;
using System.IO;
using Serilog;
using Serilog.Debugging;
using Serilog.Events;

// ReSharper disable once CheckNamespace
namespace FuFramework.Foundation.Logger;

/// <summary>
/// 按服务器角色建立文件日志和可选的控制台输出。
/// </summary>
public static class LogHandler
{
	/// <summary>
	/// 创建日志记录器，配置失败时把原异常交给调用方。
	/// </summary>
	/// <param name="logOptions">日志文件、轮换和输出级别设置。</param>
	/// <param name="isDefault">是否将新记录器设为进程默认目标。</param>
	/// <param name="configurationAction">添加额外日志目标的回调。</param>
	/// <returns>按指定选项创建的记录器。</returns>
	public static ILogger Create(LogOptions logOptions, bool isDefault = true, Action<LoggerConfiguration> configurationAction = null)
	{
		ArgumentNullException.ThrowIfNull(logOptions);
		// 日志服务本身出错时不能再调用同一个记录器。
		SelfLog.Enable(TextWriter.Synchronized(Console.Error));
		try
		{
			var role = logOptions.LogType ?? AppDomain.CurrentDomain.FriendlyName;
			Directory.CreateDirectory(logOptions.LogSavePath);
			var path = Path.Combine(logOptions.LogSavePath, $"_{role}.log");
			var configuration = new LoggerConfiguration()
				.Enrich.FromLogContext()
				.MinimumLevel.Override("Microsoft", LogEventLevel.Information)
				.MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
				.WriteTo.File(path,
					outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}",
					fileSizeLimitBytes: logOptions.FileSizeLimitBytes,
					rollingInterval: logOptions.RollingInterval,
					rollOnFileSizeLimit: logOptions.IsFileSizeLimit,
					retainedFileCountLimit: logOptions.RetainedFileCountLimit);
			configurationAction?.Invoke(configuration);
			configuration.MinimumLevel.Is(logOptions.LogEventLevel);
			if (logOptions.IsConsole)
			{
				configuration.WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}");
			}

			var logger = configuration.CreateLogger();
			if (isDefault)
			{
				Log.Logger = logger;
				LogHelper.SetLogger(logger);
			}
			return logger;
		}
		catch (Exception exception)
		{
			Log.Error(exception, "配置日志系统失败");
			throw;
		}
	}
}

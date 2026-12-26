using System.Threading.Tasks;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.StartUp.Abstractions;

/// <summary>
/// 程序启动器基类接口定义
/// </summary>
public interface IAppStartUp
{
	/// <summary>
	/// 应用退出
	/// </summary>
	Task<string> AppExitToken { get; }

	/// <summary>
	/// 服务器类型
	/// </summary>
	EServerType ServerType { get; }

	/// <summary>
	/// 配置信息
	/// </summary>
	AppSetting Setting { get; }

	/// <summary>
	/// 初始化
	/// </summary>
	/// <param name="serverType">服务器类型</param>
	/// <param name="setting">启动设置</param>
	/// <param name="args">启动参数</param>
	/// <returns>启动参数和服务配置初始化成功时返回真。</returns>
	bool Init(EServerType serverType, AppSetting setting, string[] args);

	/// <summary>
	/// 启动
	/// </summary>
	/// <returns>服务启动完成后结束，启动失败时向调用方报告异常。</returns>
	Task StartAsync();

	/// <summary>
	/// 终止服务器
	/// </summary>
	/// <param name="message">终止原因</param>
	/// <returns>服务完成停机处理后结束。</returns>
	Task StopAsync(string message = "");
}

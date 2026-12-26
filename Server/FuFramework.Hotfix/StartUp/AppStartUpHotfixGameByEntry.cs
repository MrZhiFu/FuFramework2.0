using FuFramework.StartUp;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.StartUp;

/// <summary>
/// 连接热更模块的生命周期与长期运行的游戏宿主。
/// </summary>
internal partial class AppStartUpHotfixGame : AppStartUpBase, IHotfixBridge
{
	/// <summary>
	/// 首次启动时激活全局组件并监听，热更时保留已有宿主。
	/// </summary>
	/// <param name="setting">首次启动时选中的配置。</param>
	/// <param name="reload">是否只替换热更新代码。</param>
	/// <returns>候选入口就绪后返回真，初始化异常交给宿主处理。</returns>
	public async Task<bool> OnLoadSuccess(AppSetting setting, bool reload)
	{
		if (reload)
		{
			return true;
		}


		Init(setting.ServerType, setting);
		await RunServer();
		// 启动定时器
		GlobalTimer.Start();
		await ComponentRegister.ActiveGlobalComponents();
		return true;
	}

	/// <summary>
	/// 由持有监听器的首个入口等待停服和最终回存。
	/// </summary>
	/// <param name="message">停止原因。</param>
	/// <returns>监听和定时回存全部结束后完成。</returns>
	public async Task Stop(string message = "")
	{
		await StopAsync(message);
	}
}

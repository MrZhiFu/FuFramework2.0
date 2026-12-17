// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Network
{
	/// <summary>
	/// 协议消息注册表提供者（框架定义，Game 层生成的 MessageRegistry 实现并在启动时注入）：
	/// 一次性写入全部消息编号、推送处理委托与框架外包处理器。
	/// </summary>
	public interface IMessageRegistryProvider
	{
		/// <summary>
		/// 注册全部协议消息、推送处理方法与框架外包处理器。
		/// </summary>
		void RegisterAll();
	}
}

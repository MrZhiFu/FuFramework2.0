using AOT.Framework.ModuleSetting.Runtime;
using Hotfix.Framework.Core;

namespace Hotfix.Game.Network
{
	/// <summary>
	/// 游戏 HTTP 接口地址拼接。
	/// 根地址统一来自 <see cref="GameSetting.ServerUrl"/>（按 <see cref="EEnvironment"/> 选择），
	/// 禁止在业务代码里硬编码 IP/端口——否则换环境、上真机时会出现"编辑器能连、设备连不上"。
	/// </summary>
	internal static class GameApiUrl
	{
		/// <summary>
		/// 游戏服务端 HTTP 接口的统一路径前缀。
		/// </summary>
		private const string API_PREFIX = "/game/api/";

		/// <summary>
		/// 把「服务器根地址 + 接口路径前缀 + 请求类型蛇形名」组合成该接口的完整地址。
		/// </summary>
		/// <param name="requestTypeName">请求消息类型名，如 <c>nameof(ReqUserLogin)</c></param>
		/// <returns>完整 URL，如 http://127.0.0.1:28080/game/api/req_user_login</returns>
		public static string Combine(string requestTypeName)
			=> GameSetting.Instance.ServerUrl + API_PREFIX + requestTypeName.ConvertToSnakeCase();
	}
}

#if UNITY_WEBGL

using UnityEditor;
using AOT.Framework.Core.Log;


// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 小游戏宏定义帮助类。
	/// 功能：
	///     1. 开启微信小游戏的适配。
	///     2. 关闭微信小游戏的适配。
	///     3. 开启抖音小游戏的适配。
	///     4. 关闭抖音小游戏的适配。
	/// </summary>
	public static class MiniGameDefineSymbolHelper
	{
		/// <summary>
		/// 开启微信小游戏的适配的宏定义
		/// </summary>
		public const string ENABLE_WE_CHAT_MINI_GAME_SCRIPTING_DEFINE_SYMBOL = "ENABLE_WECHAT_MINI_GAME";

		/// <summary>
		/// 开启抖音小游戏的适配的宏定义
		/// </summary>
		public const string ENABLE_DOU_YIN_MINI_GAME_SCRIPTING_DEFINE_SYMBOL = "ENABLE_DOUYIN_MINI_GAME";


		/// <summary>
		/// 开启微信小游戏的适配
		/// </summary>
		[MenuItem("FuFramework/MiniGame/WeChat/Open", false, FuMenuPriority.MINI_GAME_WECHAT_OPEN)]
		public static void OpenWeChatMiniGame()
		{
			// 微信与抖音互斥，同时存在时提示冲突
			if (ScriptingDefineSymbols.HasScriptingDefineSymbol(BuildTargetGroup.WebGL, ENABLE_WE_CHAT_MINI_GAME_SCRIPTING_DEFINE_SYMBOL)
			    && ScriptingDefineSymbols.HasScriptingDefineSymbol(BuildTargetGroup.WebGL, ENABLE_DOU_YIN_MINI_GAME_SCRIPTING_DEFINE_SYMBOL))
			{
				FuLogger.LogWarning($"微信小游戏宏定义 [{ENABLE_WE_CHAT_MINI_GAME_SCRIPTING_DEFINE_SYMBOL}] 与抖音小游戏宏定义 [{ENABLE_DOU_YIN_MINI_GAME_SCRIPTING_DEFINE_SYMBOL}] 同时存在，将移除抖音宏定义");
			}

			// 两者互斥，开启微信前先移除抖音宏定义，避免同时开启
			ScriptingDefineSymbols.RemoveScriptingDefineSymbol(ENABLE_DOU_YIN_MINI_GAME_SCRIPTING_DEFINE_SYMBOL);

			if (!ScriptingDefineSymbols.HasScriptingDefineSymbol(BuildTargetGroup.WebGL, ENABLE_WE_CHAT_MINI_GAME_SCRIPTING_DEFINE_SYMBOL))
			{
				ScriptingDefineSymbols.AddScriptingDefineSymbol(ENABLE_WE_CHAT_MINI_GAME_SCRIPTING_DEFINE_SYMBOL);
			}

			FuLogger.LogInfo($"微信小游戏宏定义 [{ENABLE_WE_CHAT_MINI_GAME_SCRIPTING_DEFINE_SYMBOL}] 已经打开");
		}


		/// <summary>
		/// 关闭微信小游戏的适配
		/// </summary>
		[MenuItem("FuFramework/MiniGame/WeChat/Close", false, FuMenuPriority.MINI_GAME_WECHAT_CLOSE)]
		public static void CloseWeChatMiniGame()
		{
			ScriptingDefineSymbols.RemoveScriptingDefineSymbol(ENABLE_WE_CHAT_MINI_GAME_SCRIPTING_DEFINE_SYMBOL);
		}

		/// <summary>
		/// 开启抖音小游戏的适配
		/// </summary>
		[MenuItem("FuFramework/MiniGame/DouYin/Open", false, FuMenuPriority.MINI_GAME_DOUYIN_OPEN)]
		public static void OpenDouYinMiniGame()
		{
			// 微信与抖音互斥，同时存在时提示冲突
			if (ScriptingDefineSymbols.HasScriptingDefineSymbol(BuildTargetGroup.WebGL, ENABLE_DOU_YIN_MINI_GAME_SCRIPTING_DEFINE_SYMBOL)
			    && ScriptingDefineSymbols.HasScriptingDefineSymbol(BuildTargetGroup.WebGL, ENABLE_WE_CHAT_MINI_GAME_SCRIPTING_DEFINE_SYMBOL))
			{
				FuLogger.LogWarning($"抖音小游戏宏定义 [{ENABLE_DOU_YIN_MINI_GAME_SCRIPTING_DEFINE_SYMBOL}] 与微信小游戏宏定义 [{ENABLE_WE_CHAT_MINI_GAME_SCRIPTING_DEFINE_SYMBOL}] 同时存在，将移除微信宏定义");
			}

			// 两者互斥，开启抖音前先移除微信宏定义，避免同时开启
			ScriptingDefineSymbols.RemoveScriptingDefineSymbol(ENABLE_WE_CHAT_MINI_GAME_SCRIPTING_DEFINE_SYMBOL);

			if (!ScriptingDefineSymbols.HasScriptingDefineSymbol(BuildTargetGroup.WebGL, ENABLE_DOU_YIN_MINI_GAME_SCRIPTING_DEFINE_SYMBOL))
			{
				ScriptingDefineSymbols.AddScriptingDefineSymbol(ENABLE_DOU_YIN_MINI_GAME_SCRIPTING_DEFINE_SYMBOL);
			}

			FuLogger.LogInfo($"抖音小游戏宏定义 [{ENABLE_DOU_YIN_MINI_GAME_SCRIPTING_DEFINE_SYMBOL}] 已经打开");
		}

		/// <summary>
		/// 关闭抖音小游戏的适配
		/// </summary>
		[MenuItem("FuFramework/MiniGame/DouYin/Close", false, FuMenuPriority.MINI_GAME_DOUYIN_CLOSE)]
		public static void CloseDouYinMiniGame()
		{
			ScriptingDefineSymbols.RemoveScriptingDefineSymbol(ENABLE_DOU_YIN_MINI_GAME_SCRIPTING_DEFINE_SYMBOL);
		}
	}
}

#endif
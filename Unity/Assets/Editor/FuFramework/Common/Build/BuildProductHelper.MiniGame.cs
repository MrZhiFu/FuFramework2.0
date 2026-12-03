using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产品帮助类——小游戏部分：微信 / 抖音小游戏的依赖检查与转换骨架。
	/// 当前为骨架：依赖未就绪即报错中止，不写小游戏宏、不切换 build target。
	/// </summary>
	public static partial class BuildProductHelper
	{
		#region 微信小游戏菜单

		/// <summary>
		/// 构建微信小游戏 Debug 产物（骨架，依赖未就绪时中止）。
		/// </summary>
		[MenuItem("FuFramework/Build/WeChat/Debug", false, FuMenuPriority.BUILD_WECHAT_DEBUG)]
		public static void BuildWeChatDebug()
		{
			BuildMiniGame(EBuildPlatform.WeChat, EBuildMode.Debug);
		}

		/// <summary>
		/// 构建微信小游戏 Release 产物（骨架，依赖未就绪时中止）。
		/// </summary>
		[MenuItem("FuFramework/Build/WeChat/Release", false, FuMenuPriority.BUILD_WECHAT_RELEASE)]
		public static void BuildWeChatRelease()
		{
			BuildMiniGame(EBuildPlatform.WeChat, EBuildMode.Release);
		}

		#endregion

		#region 抖音小游戏菜单

		/// <summary>
		/// 构建抖音小游戏 Debug 产物（骨架，依赖未就绪时中止）。
		/// </summary>
		[MenuItem("FuFramework/Build/Douyin/Debug", false, FuMenuPriority.BUILD_DOUYIN_DEBUG)]
		public static void BuildDouyinDebug()
		{
			BuildMiniGame(EBuildPlatform.Douyin, EBuildMode.Debug);
		}

		/// <summary>
		/// 构建抖音小游戏 Release 产物（骨架，依赖未就绪时中止）。
		/// </summary>
		[MenuItem("FuFramework/Build/Douyin/Release", false, FuMenuPriority.BUILD_DOUYIN_RELEASE)]
		public static void BuildDouyinRelease()
		{
			BuildMiniGame(EBuildPlatform.Douyin, EBuildMode.Release);
		}

		#endregion

		/// <summary>
		/// 小游戏构建入口：依赖检查 → 计算输出目录 → 执行转换。不写小游戏宏、不切换 build target。
		/// </summary>
		/// <param name="platform">小游戏平台</param>
		/// <param name="mode">构建模式</param>
		private static void BuildMiniGame(EBuildPlatform platform, EBuildMode mode)
		{
			if (!EnsureMiniGameReady(platform)) return;

			UpdateBuildTime();
			var buildOutput = BuildOutputPath(BuildTarget.WebGL, mode);
			if (!RunMiniGameConvert(platform, buildOutput)) return;

			Debug.Log($"[BuildProductHelper] 小游戏转换成功:{buildOutput}");
		}

		/// <summary>
		/// 检查小游戏依赖是否就绪：平台 SDK 程序集 + YooAsset 小游戏文件系统类型。
		/// 缺任一则输出三项待办清单并返回 false。
		/// </summary>
		/// <param name="platform">小游戏平台</param>
		/// <returns>依赖是否就绪</returns>
		private static bool EnsureMiniGameReady(EBuildPlatform platform)
		{
			var isWeChat = platform == EBuildPlatform.WeChat;
			var sdkKeyword         = isWeChat ? "WeChatWASM" : "TTSDK";
			var fileSystemTypeName = isWeChat ? "WechatFileSystemCreater" : "TiktokFileSystemCreater";

			// 抖音 SDK 的程序集名/类型名接入时需核对：程序集名或类型名含 TTSDK 任一命中即视为已安装
			var hasSdk         = isWeChat ? HasAssembly(sdkKeyword) : HasAssembly(sdkKeyword) || HasTypeBySimpleName(sdkKeyword);
			var hasFileSystem  = HasTypeBySimpleName(fileSystemTypeName);

			if (hasSdk && hasFileSystem) return true;

			var displayName = isWeChat ? "微信" : "抖音";
			Debug.LogError(
				$"[BuildProductHelper] {displayName}小游戏依赖未就绪，无法构建。待办清单：\n" +
				$"1. 安装并导入{displayName}小游戏 SDK（期望程序集/类型含：{sdkKeyword}）。\n" +
				"2. 导入 YooAsset Mini Game Sample（提供微信 / 抖音资源文件系统）。\n" +
				$"3. 适配 LaunchAssetHelper 到 YooAsset 3.0.5 API（期望文件系统类型：{fileSystemTypeName}）。");
			return false;
		}

		/// <summary>
		/// 执行小游戏转换（骨架）：SDK 未接入前统一报错返回 false。
		/// </summary>
		/// <param name="_platform">小游戏平台（待接入 SDK 后使用）</param>
		/// <param name="_buildOutput">WebGL 构建输出目录（待接入 SDK 后使用）</param>
		/// <returns>是否转换成功</returns>
		private static bool RunMiniGameConvert(EBuildPlatform _platform, string _buildOutput)
		{
			Debug.LogError("小游戏转换未接入：待安装 SDK 后实现");
			return false;
		}

		/// <summary>
		/// 检查已加载程序集名是否包含关键字（忽略大小写）。
		/// </summary>
		/// <param name="keyword">程序集名关键字</param>
		/// <returns>是否存在匹配的程序集</returns>
		private static bool HasAssembly(string keyword)
		{
			var assemblies = AppDomain.CurrentDomain.GetAssemblies();
			foreach (var assembly in assemblies)
			{
				var name = assembly.GetName().Name;
				if (!string.IsNullOrEmpty(name) && name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) return true;
			}

			return false;
		}

		/// <summary>
		/// 检查已加载程序集中是否存在指定简单类型名（反射查找，仅编辑器使用）。
		/// </summary>
		/// <param name="simpleName">类型简单名</param>
		/// <returns>是否存在匹配的类型</returns>
		private static bool HasTypeBySimpleName(string simpleName)
		{
			var assemblies = AppDomain.CurrentDomain.GetAssemblies();
			foreach (var assembly in assemblies)
			{
				Type[] types;
				try
				{
					types = assembly.GetTypes();
				}
				catch (ReflectionTypeLoadException exception)
				{
					types = exception.Types;
				}
				catch (NotSupportedException)
				{
					continue;
				}

				foreach (var type in types)
				{
					if (type != null && type.Name == simpleName) return true;
				}
			}

			return false;
		}
	}
}

using System.IO;
using UnityEditor;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 删除本地游戏数据帮助类。
	/// 功能：
	///     1. 删除本地游戏数据目录。
	/// </summary>
	public static class DeleteGameData
	{
		/// <summary>
		/// 删除本地游戏数据。
		/// </summary>
		[MenuItem("FuFramework/删除本地游戏数据", false, FuMenuPriority.TOOL_DELETE_GAME_DATA)]
		public static void DeleteGameDataMenu()
		{
			// 目录名与 Hotfix 侧 SaveModule.DIR_SAVE 保持一致（Editor 程序集不引用 Hotfix，无法直接复用该常量）
			var dataPath = Path.Combine(Application.persistentDataPath, "LocalData");

			if (Directory.Exists(dataPath))
			{
				// 永久删除不可恢复，删除前必须二次确认
				if (!EditorUtility.DisplayDialog("删除本地游戏数据", $"将永久删除:\n{dataPath}\n此操作不可恢复。", "删除", "取消"))
				{
					return;
				}

				if (FileUtil.DeleteFileOrDirectory(dataPath))
				{
					FuLogger.LogInfo($"成功删除游戏数据: {dataPath}");
				}
				else
				{
					FuLogger.LogError($"删除失败，请手动删除目录: {dataPath}");
					EditorUtility.RevealInFinder(dataPath);
				}
			}
			else
			{
				FuLogger.LogInfo($"游戏数据目录不存在: {dataPath}");
			}

			AssetDatabase.Refresh();
		}
	}
}
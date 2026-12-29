using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 桌面和编辑器共用启动器，工程资产中不保存管理凭证。
	/// </summary>
	internal static class OpenAdminMenu
	{
		/// <summary>
		/// 使用已绑定的本机研发服务打开独立窗口。
		/// </summary>
		[MenuItem("FuFramework/服务器/打开管理后台", priority = FuMenuPriority.SERVER_OPEN_ADMIN)]
		private static void Open()
		{
			var path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Tools/ServerOps/OpenAdmin.ps1"));
			try
			{
				if (Application.platform != RuntimePlatform.WindowsEditor || !File.Exists(path))
				{
					EditorUtility.DisplayDialog("管理后台", "请在 Windows 编辑器中使用本机启动器，并检查 Tools/ServerOps 目录。", "确定");
					return;
				}

				using var process = Process.Start(new ProcessStartInfo
				{
					FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell/v1.0/powershell.exe"),
					Arguments = $"-NoProfile -WindowStyle Hidden -File \"{path}\" -ShowErrors",
					UseShellExecute = false,
					CreateNoWindow = true
				});
			}
			catch (Exception error)
			{
				EditorUtility.DisplayDialog("启动失败", "请检查 Windows PowerShell 是否可用。\n" + error.Message, "确定");
			}
		}
	}
}

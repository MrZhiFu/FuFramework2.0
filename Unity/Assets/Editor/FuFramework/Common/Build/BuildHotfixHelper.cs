using System.Collections.Generic;
using System.IO;
using System.Text;
using HybridCLR.Editor.Commands;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 热更新编辑器帮助类。
	/// 功能：
	///     1. 复制热更新代码DLL到Assets/Bundles/Code目录。
	///     2. 复制AOT补充元数据DLL到Assets/Bundles/AOTCode目录。
	/// 两个菜单都取自 HybridCLR 的平台化编译产物，取源前需保证产物新鲜（跑过 HybridCLR/Compile 或 Generate/All）。
	/// </summary>
	public static class BuildHotfixHelper
	{
		/// <summary>
		/// HybridCLR 按目标平台编译的 Player 脚本输出目录（热更 DLL 的官方正源）
		/// </summary>
		private const string HOT_FIX_ASSEMBLIES_DIR = "HybridCLRData/HotUpdateDlls";

		/// <summary>
		/// 热更DLL名称数组
		/// </summary>
		private static readonly string[] sr_hotfixDlls = { "Hotfix.dll" };

		/// <summary>
		/// 热更代码存放位置
		/// </summary>
		private const string CODE_DIR = "Assets/Bundles/Code/";

		/// <summary>
		/// AOT补充代码存放位置
		/// </summary>
		private const string AOT_CODE_DIR = "Assets/Bundles/AOTCode/";

		/// <summary>
		/// 复制热更新代码Dll到Assets/Bundles/Code目录。
		/// 取源 HybridCLRData/HotUpdateDlls/{当前平台}/（Player 规则编译，UNITY_EDITOR 未定义、平台宏已定义）。
		/// 前置：先跑菜单 HybridCLR/Compile/* 或 Generate/All 保证产物新鲜。
		/// </summary>
		[MenuItem("FuFramework/Build/Copy Hotfix Code(复制热更新代码DLL到Assets>Bundles>Code)", false, FuMenuPriority.BUILD_HOTFIX_COPY_HOTFIX_CODE)]
		public static bool CopyHotfixCode()
		{
			// 源目录：Unity/HybridCLRData/HotUpdateDlls/{当前平台}。Unity编辑器运行时，当前工作目录自动设置为项目根目录。
			var srcDir = Path.Combine(HOT_FIX_ASSEMBLIES_DIR, EditorUserBuildSettings.activeBuildTarget.ToString());
			if (!Directory.Exists(srcDir))
			{
				Debug.LogError($"[BuildHotfixHelper] 热更DLL源目录不存在：{srcDir}。请先执行 HybridCLR/Compile/* 或 Generate/All 生成热更DLL。");
				return false;
			}

			// 先校验全部源DLL，任一缺失直接失败，避免清掉旧产物后复制到一半中止、留下半套资源。
			foreach (var hotfix in sr_hotfixDlls)
			{
				var srcRelativePath = Path.Combine(srcDir, hotfix);
				if (!File.Exists(srcRelativePath))
				{
					Debug.LogError($"[BuildHotfixHelper] 热更DLL不存在：{srcRelativePath}。请先执行 HybridCLR/Compile/* 或 Generate/All 生成热更DLL。");
					return false;
				}
			}

			if (!Directory.Exists(CODE_DIR))
			{
				Directory.CreateDirectory(CODE_DIR);
			}

			// 复制前清理旧产物：按 sr_hotfixDlls 期望清单做差集，只删本工具写出的 .bytes 与对应 .meta，
			// 避免热更DLL列表缩减后旧的 .bytes 仍残留被 YooAsset 打进包；目录下其它文件不碰。
			foreach (var staleFile in new DirectoryInfo(CODE_DIR).GetFiles("*.bytes*"))
			{
				var isExpected = false;
				foreach (var hotfix in sr_hotfixDlls)
				{
					// 数据文件及其对应的 .meta 都属期望产物，保留
					if (staleFile.Name == $"{hotfix}.bytes" || staleFile.Name == $"{hotfix}.bytes.meta")
					{
						isExpected = true;
						break;
					}
				}

				if (!isExpected)
				{
					staleFile.Delete();
					Debug.Log($"清理热更代码旧产物--{staleFile.FullName}");
				}
			}

			foreach (var hotfix in sr_hotfixDlls)
			{
				var srcRelativePath = Path.Combine(srcDir, hotfix);
				File.Copy(srcRelativePath, Path.Combine(CODE_DIR, $"{hotfix}.bytes"), true);
				Debug.Log($"复制热更代码DLL--{srcRelativePath}到{CODE_DIR}完成");
			}

			AssetDatabase.Refresh();
			return true;
		}

		/// <summary>
		/// 复制AOT补充元数据DLL到Assets/Bundles/AOTCode目录。
		/// 取源 "AssembliesPostIl2CppStrip/{当前平台}"（IL2CPP裁剪后的AOT程序集池），按 AOTGenericReferences.PatchedAOTAssemblyList
		/// 清单复制（运行时只加载清单内程序集，见 LaunchProcess.LoadHotfixAndHandoffAsync）；清单内缺失即报错中止，避免打包出缺文件的资源。
		/// </summary>
		[MenuItem("FuFramework/Build/Copy AOT Code(复制AOT代码DLL到Assets>Bundles>AOTCode)", false, FuMenuPriority.BUILD_HOTFIX_COPY_AOT_CODE)]
		public static bool CopyAOTCode()
		{
			var directoryInfo = new DirectoryInfo(Application.dataPath);
			if (directoryInfo.Parent == null)
			{
				Debug.LogError("[BuildHotfixHelper] 无法定位工程根目录，复制AOT代码中止。");
				return false;
			}

			var path = Path.Combine(directoryInfo.Parent.FullName, "HybridCLRData", "AssembliesPostIl2CppStrip", EditorUserBuildSettings.activeBuildTarget.ToString());
			if (!Directory.Exists(path))
			{
				Debug.LogError($"[BuildHotfixHelper] AOT裁剪程序集目录不存在：{path}。请先打一次主包（或执行 HybridCLR/Generate/AotDlls）生成裁剪AOT DLL。");
				return false;
			}

			var aotCodeDir = new DirectoryInfo(path);

			// 先完整校验清单内源文件都在裁剪池里，任一缺失直接失败，此时尚未创建/清空目标目录，目标保持原样。
			// 清单与裁剪池脱节（典型：新主包未随热更代码重跑 Generate/All）。宁可中止，不打包缺文件的资源。
			foreach (var aotDll in AOTGenericReferences.PatchedAOTAssemblyList)
			{
				var srcFile = new FileInfo(Path.Combine(aotCodeDir.FullName, aotDll));
				if (!srcFile.Exists)
				{
					Debug.LogError($"[BuildHotfixHelper] 补充元数据清单内的程序集在裁剪池中缺失：{aotDll}。请重跑 HybridCLR/Generate/All 后重试。");
					return false;
				}
			}

			if (!Directory.Exists(AOT_CODE_DIR))
			{
				Directory.CreateDirectory(AOT_CODE_DIR);
			}

			// 校验通过后才清空目录：残留的旧程序集（源头已消失的）不再累积。
			// 必须连 .bytes.meta 一起删——只删 .bytes 会留下孤儿 meta，YooAsset 收集时报 "not a valid Asset"。
			foreach (var staleFile in new DirectoryInfo(AOT_CODE_DIR).GetFiles("*.bytes*"))
			{
				staleFile.Delete();
			}

			var stringBuilder = new StringBuilder();
			foreach (var aotDll in AOTGenericReferences.PatchedAOTAssemblyList)
			{
				File.Copy(Path.Combine(aotCodeDir.FullName, aotDll), Path.Combine(AOT_CODE_DIR, $"{aotDll}.bytes"), true);
				stringBuilder.AppendLine(aotDll);
			}

			Debug.Log($"按 PatchedAOTAssemblyList 复制 {AOTGenericReferences.PatchedAOTAssemblyList.Count} 个AOT补充元数据DLL到{AOT_CODE_DIR}完成：\n{stringBuilder}");
			AssetDatabase.Refresh();
			return true;
		}
	}
}
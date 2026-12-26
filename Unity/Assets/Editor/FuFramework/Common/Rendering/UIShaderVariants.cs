using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using AOT.Framework.Core.Log;
using AOT.Framework.Rendering;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using Variant = UnityEngine.ShaderVariantCollection.ShaderVariant;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 从界面着色器收集实际使用的关键字组合，构建前核对首包中的集合。
	/// </summary>
	public sealed partial class UIShaderVariants : IPreprocessBuildWithReport
	{
		/// <summary>
		/// 使用默认的构建回调顺序。
		/// </summary>
		public int callbackOrder => 0;

		/// <summary>
		/// 重建集合时保留原有资产引用。
		/// </summary>
		[MenuItem(COLLECT_MENU, false, FuMenuPriority.TOOL_UI_VARIANTS)]
		public static void Collect()
		{
			var variants   = GetVariants();
			var collection = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(COLLECTION_PATH);
			if (!collection)
			{
				collection = new ShaderVariantCollection();
				AssetDatabase.CreateAsset(collection, COLLECTION_PATH);
			}

			collection.Clear();
			foreach (var variant in variants) collection.Add(variant);
			EditorUtility.SetDirty(collection);
			AssetDatabase.SaveAssetIfDirty(collection);
			FuLogger.LogInfo($"已收集 {collection.shaderCount} 个界面着色器，共 {collection.variantCount} 个变体");
		}

		/// <summary>
		/// 构建时不修改资产，缺少组合时报告具体着色器。
		/// </summary>
		/// <param name="_">各平台使用相同集合。</param>
		public void OnPreprocessBuild(BuildReport _)
		{
			var collection = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(COLLECTION_PATH);
			if (!collection) throw new BuildFailedException($"缺少界面变体集合，请执行 {COLLECT_MENU}");
			foreach (var variant in GetVariants())
			{
				if (!collection.Contains(variant))
					throw new BuildFailedException($"{variant.shader.name} 变体缺失，请执行 {COLLECT_MENU}");
			}
		}

		/// <summary>
		/// 内置界面使用无标记 Pass，背板显示和计算分别使用两个管线 Pass。
		/// </summary>
		/// <returns>待收集的变体。</returns>
		private static List<Variant> GetVariants()
		{
			var variants = new List<Variant>();
			var files    = Directory.GetFiles(FGUI_FOLDER, "*.shader", SearchOption.AllDirectories);
			Array.Sort(files, StringComparer.Ordinal);
			foreach (var file in files)
			{
				var shader = LoadShader(file.Replace('\\', '/'));
				var groups = new List<string[]>();
				foreach (var line in File.ReadLines(file))
				{
					var match = Regex.Match(line, KEYWORD_PATTERN);
					if (match.Success) groups.Add(match.Groups[1].Value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
				}

				Expand(shader, groups, 0, new List<string>(), variants);
			}

			var blur = LoadShader(BLUR_PATH);
			variants.Add(new Variant(blur, PassType.ScriptableRenderPipelineDefaultUnlit));
			variants.Add(new Variant(blur, PassType.ScriptableRenderPipelineDefaultUnlit, UICaptureConst.FADE_KEYWORD));
			variants.Add(new Variant(blur, PassType.ScriptableRenderPipeline));
			return variants;
		}

		/// <summary>
		/// 资源缺失或编译失败时禁止清空已有集合。
		/// </summary>
		/// <param name="path">着色器路径。</param>
		/// <returns>可用的着色器。</returns>
		private static Shader LoadShader(string path)
		{
			var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
			if (!shader || ShaderUtil.ShaderHasError(shader)) throw new BuildFailedException($"无法加载界面着色器 {path}");
			return shader;
		}

		/// <summary>
		/// 每组恰好选择一项，避免将灰度和颜色滤镜等互斥选项同时启用。
		/// </summary>
		/// <param name="shader">目标着色器。</param>
		/// <param name="groups">关键字组。</param>
		/// <param name="index">当前组序号。</param>
		/// <param name="keywords">已选关键字。</param>
		/// <param name="output">接收生成结果。</param>
		private static void Expand(Shader shader, List<string[]> groups, int index, List<string> keywords, List<Variant> output)
		{
			if (index == groups.Count)
			{
				output.Add(new Variant(shader, PassType.Normal, keywords.ToArray()));
				return;
			}

			foreach (var keyword in groups[index])
			{
				if (keyword != "_") keywords.Add(keyword);
				Expand(shader, groups, index + 1, keywords, output);
				if (keyword != "_") keywords.RemoveAt(keywords.Count - 1);
			}
		}
	}
}

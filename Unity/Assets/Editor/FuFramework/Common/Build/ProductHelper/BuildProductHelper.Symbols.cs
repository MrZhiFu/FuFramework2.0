using System.Collections.Generic;
using UnityEditor;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建产品帮助类——脚本宏部分：受管宏清理、变体宏与渠道宏合并。
	/// </summary>
	public static partial class BuildProductHelper
	{
		/// <summary>
		/// 计算应用模式设置后的脚本宏串（旧调用：无渠道宏）。
		/// </summary>
		/// <param name="currentSymbols">当前脚本宏串。</param>
		/// <param name="settings">模式设置。</param>
		/// <returns>应用后的脚本宏串。</returns>
		private static string ComposeSymbolString(string currentSymbols, BuildModeSettings settings)
		{
			return ComposeSymbolString(currentSymbols, settings, null);
		}

		/// <summary>
		/// 计算应用模式设置与渠道宏后的脚本宏串：先移除受管宏和所有渠道宏，再追加变体宏与当前渠道宏。
		/// </summary>
		/// <param name="currentSymbols">当前脚本宏串。</param>
		/// <param name="settings">模式设置。</param>
		/// <param name="channelDefines">当前渠道的显式宏。</param>
		/// <returns>应用后的脚本宏串。</returns>
		private static string ComposeSymbolString(string currentSymbols, BuildModeSettings settings,
		                                          IReadOnlyList<string> channelDefines)
		{
			var symbols           = new List<string>(currentSymbols.Split(';'));
			var allChannelDefines = BuildBaseConfig.EnsureBaseConfig().GetAllChannelDefines();

			// 先移除全部受管宏与所有渠道宏（含空串），保留 ENABLE_UI_FAIRYGUI、MOREMOUNTAINS_* 等非受管宏。
			for (var i = symbols.Count - 1; i >= 0; i--)
			{
				if (string.IsNullOrEmpty(symbols[i]) || IsManagedSymbol(symbols[i]) || IsListed(symbols[i], allChannelDefines))
					symbols.RemoveAt(i);
			}

			AppendSymbols(symbols, settings.ExtraDefineSymbols);
			AppendSymbols(symbols, channelDefines);
			return string.Join(";", symbols);
		}

		/// <summary>
		/// 判断是否属于构建管线的受管脚本宏。
		/// </summary>
		/// <param name="symbol">脚本宏。</param>
		/// <returns>是否受管。</returns>
		private static bool IsManagedSymbol(string symbol)
		{
			foreach (var managed in sr_managedSymbols)
			{
				if (managed == symbol) return true;
			}

			return false;
		}

		/// <summary>
		/// 追加一组脚本宏（跳过空串与重复项）。
		/// </summary>
		/// <param name="symbols">目标宏列表。</param>
		/// <param name="extra">要追加的宏。</param>
		private static void AppendSymbols(List<string> symbols, IReadOnlyList<string> extra)
		{
			if (extra == null) return;
			for (var i = 0; i < extra.Count; i++)
			{
				var symbol = extra[i];
				if (string.IsNullOrEmpty(symbol) || symbols.Contains(symbol)) continue;
				symbols.Add(symbol);
			}
		}

		/// <summary>
		/// 判断字符串是否在列表中。
		/// </summary>
		/// <param name="value">待查值。</param>
		/// <param name="list">列表。</param>
		/// <returns>是否存在。</returns>
		private static bool IsListed(string value, IReadOnlyList<string> list)
		{
			for (var i = 0; i < list.Count; i++)
			{
				if (list[i] == value) return true;
			}

			return false;
		}
	}
}

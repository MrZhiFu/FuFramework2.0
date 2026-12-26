using System;
using System.Collections.Generic;
using System.Threading;
using FuFramework.Foundation.Logger;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 在已完成的敏感词表中查找命中范围，允许词的字符之间夹有分隔符。
/// </summary>
public sealed class IllegalWordDetection
{
	/// <summary>
	/// 每个节点表示已匹配的前缀。构建完毕后所有读者只读。
	/// </summary>
	private sealed class WordNode
	{
		/// <summary>
		/// 根据下一个字符直接定位更长的前缀。
		/// </summary>
		public readonly Dictionary<char, WordNode> m_Children = new();

		/// <summary>
		/// 当前前缀本身是否也是一个完整的词。
		/// </summary>
		public bool m_IsWord;
	}

	/// <summary>
	/// 两个词内字符之间可忽略的标点和空白。
	/// </summary>
	private static readonly HashSet<char> sr_separators = new(" \t\r\n~!@#$%^&*()_+-=【】、{}|;':\"，。、《》？αβγδεζηθικλμνξοπρστυφχψωΑΒΓΔΕΖΗΘΙΚΛΜΝΞΟΠΡΣΤΥΦΧΨΩ。，、；：？！…—·ˉ\u00a8‘’“”々～‖∶＂＇\uff40｜〃〔〕〈〉《》「」『』．〖〗【】（）［］｛｝ⅠⅡⅢⅣⅤⅥⅦⅧⅨⅩⅪⅫ⒈⒉⒊⒋⒌⒍⒎⒏⒐⒑⒒⒓⒔⒕⒖⒗⒘⒙⒚⒛㈠㈡㈢㈣㈤㈥㈦㈧㈨㈩①②③④⑤⑥⑦⑧⑨⑩⑴⑵⑶⑷⑸⑹⑺⑻⑼⑽⑾⑿⒀⒁⒂⒃⒄⒅⒆⒇≈≡≠＝≤≥＜＞≮≯∷±＋－×÷／∫∮∝∞∧∨∑∏∪∩∈∵∴⊥∥∠⌒⊙≌∽√§№☆★○●◎◇◆□℃‰€■△▲※→←↑↓〓¤°＃＆＠＼︿\uff3f\uffe3―♂♀┌┍┎┐┑┒┓─┄┈├┝┞┟┠┡┢┣│┆┊┬┭┮┯┰┱┲┳┼┽┾┿╀╁╂╃└┕┖┗┘┙┚┛━┅┉┤┥┦┧┨┩┪┫┃┇┋┴┵┶┷┸┹┺┻╋╊╉╈╇╆╅╄");

	/// <summary>
	/// 未初始化和空词表都使用不含子节点的根。
	/// </summary>
	private static WordNode s_root = new();

	/// <summary>
	/// 从配置表读取字符串列，表损坏时保留上一次可用的词表。
	/// </summary>
	/// <param name="badData">包含列类型、列名和数据行的二进制表。</param>
	/// <param name="badIdx">敏感词所在的列，从零开始。</param>
	/// <param name="backThread">兼容旧调用。初始化同步完成，返回时已可查询。</param>
	public static void Init(byte[] badData, int badIdx = 1, bool backThread = true)
	{
		if (badData == null || badData.Length == 0)
		{
			Init(Array.Empty<string>(), backThread);
			return;
		}

		try
		{
			var offset = 0;
			var columns = badData.ReadInt(ref offset);
			if (columns > badData.Length - offset || badIdx < 0 || badIdx >= columns || badData[offset + badIdx] != 2)
			{
				throw new FormatException("[IllegalWordDetection] 词表缺少指定字符串列。");
			}

			var types = badData.AsSpan(offset, columns);
			offset += columns;
			for (var i = 0; i < columns; i++)
			{
				badData.ReadString(ref offset);
			}

			var root = new WordNode();
			while (offset < badData.Length)
			{
				for (var i = 0; i < columns; i++)
				{
					if (i == badIdx)
					{
						AddWord(root, badData.ReadString(ref offset));
						continue;
					}

					offset += types[i] switch
					{
						0 or 3 => sizeof(int),
						1      => sizeof(long),
						2      => ReadStringWidth(badData, offset),
						_      => throw new FormatException("[IllegalWordDetection] 词表列类型未知。")
					};
					if (offset > badData.Length) throw new FormatException("[IllegalWordDetection] 词表行不完整。");
				}
			}

			Volatile.Write(ref s_root, root);
		}
		catch (Exception error) when (error is FormatException or ArgumentException)
		{
			LogHelper.Error(error);
		}
	}

	/// <summary>
	/// 跳过无关的字符串列时同时计算长度前缀，避免解码分配。
	/// </summary>
	/// <param name="data">词表内容。</param>
	/// <param name="offset">长度前缀的位置。</param>
	/// <returns>该列占用的总字节数。</returns>
	private static int ReadStringWidth(byte[] data, int offset)
	{
		var length = data.ReadShort(ref offset);
		if (length < 0) throw new FormatException("[IllegalWordDetection] 词表字符串长度无效。");
		return sizeof(short) + length;
	}

	/// <summary>
	/// 使用新列表整体替换原词表，读取中的查询继续使用原词表。
	/// </summary>
	/// <param name="badWords">词条列表，空列表会清空词表。</param>
	/// <param name="backThread">兼容旧调用。初始化同步完成，返回时已可查询。</param>
	public static void Init(string[] badWords, bool backThread = true)
	{
		var root = new WordNode();
		foreach (var word in badWords ?? Array.Empty<string>())
		{
			AddWord(root, word);
		}

		Volatile.Write(ref s_root, root);
	}

	/// <summary>
	/// 共用相同前缀，转换字符大小写时保留调用方的原始字符串。
	/// </summary>
	/// <param name="root">尚未发布的词表。</param>
	/// <param name="word">待登记的敏感词。</param>
	private static void AddWord(WordNode root, string word)
	{
		if (string.IsNullOrEmpty(word)) return;
		var node = root;
		foreach (var character in word)
		{
			var key = char.ToLowerInvariant(character);
			if (!node.m_Children.TryGetValue(key, out var child))
			{
				child = new WordNode();
				node.m_Children.Add(key, child);
			}

			node = child;
		}

		node.m_IsWord = true;
	}

	/// <summary>
	/// 用指定字符替换所有命中的原文，包括词内分隔符。
	/// </summary>
	/// <param name="text">待检查的文本。</param>
	/// <param name="mask">用于遮挡的字符。</param>
	/// <returns>替换后的文本，未命中时返回原文。</returns>
	public static string Filter(string text, char mask = '*')
	{
		if (!DetectIllegalWords(text, false, out var hits)) return text;

		var filtered = text.ToCharArray();
		foreach (var hit in hits)
		{
			Array.Fill(filtered, mask, hit.Key, hit.Value);
		}

		return new string(filtered);
	}

	/// <summary>
	/// 检查到首个敏感词就返回。
	/// </summary>
	/// <param name="text">待检查的文本。</param>
	/// <returns>是否命中至少一个词。</returns>
	public static bool HasBlockWords(string text)
	{
		return DetectIllegalWords(text, true, out _);
	}

	/// <summary>
	/// 每次查询只读取一份完整词表，同一起点记录最长匹配。
	/// </summary>
	/// <param name="text">待检查的文本。</param>
	/// <param name="returnWhenFindFirst">是否只记录第一处命中。</param>
	/// <param name="findResult">原文起点和对应的遮挡长度。</param>
	/// <returns>是否命中至少一个词。</returns>
	public static bool DetectIllegalWords(string text, bool returnWhenFindFirst, out Dictionary<int, int> findResult)
	{
		findResult = new Dictionary<int, int>();
		var root = Volatile.Read(ref s_root);
		if (string.IsNullOrEmpty(text) || root.m_Children.Count == 0) return false;

		for (var start = 0; start < text.Length; start++)
		{
			if (!root.m_Children.TryGetValue(char.ToLowerInvariant(text[start]), out var node)) continue;

			var length = node.m_IsWord ? 1 : 0;
			for (var i = start + 1; i < text.Length && node.m_Children.Count > 0; i++)
			{
				if (sr_separators.Contains(text[i])) continue;
				if (!node.m_Children.TryGetValue(char.ToLowerInvariant(text[i]), out node)) break;
				if (node.m_IsWord) length = i - start + 1;
			}

			if (length == 0) continue;
			findResult.Add(start, length);
			if (returnWhenFindFirst) return true;
			start += length - 1;
		}

		return findResult.Count > 0;
	}
}

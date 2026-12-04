using System;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;
using Luban;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace AOT.Launch.Localization
{
	/// <summary>
	/// AOT 阶段本地化多语言门面。
	///     数据按语种拆分：每语种一个 key+value 文件（Resources/LaunchLocalizationText/tblocalizationaot_<语言名>.bytes），
	///     启动时按语言注册表定位当前语种文件加载；当前语种译文缺失时二段查询英语兜底文件。
	///     语种清单/系统语言映射/兜底全部来自配置生成的 LaunchLanguageRegistry（删语种零代码改动）。
	///     脱离 UIModule/EventModule 自包含运行（与 LaunchView 同一设计原则）；
	///     热更后仍可被 Hotfix 侧调用（Hotfix 程序集引用 AOT 程序集）。
	///     数据解析自包含（bin 用 Luban.ByteBuf 按记录数 + 2 字段顺序读取）。
	/// </summary>
	public static class LaunchLocalization
	{
		/// <summary>
		/// 语言偏好在 PlayerPrefs 中的存储键（值为语言枚举成员名字符串）。
		/// 热更侧切换语言时（LocalizationModule）须以本键同步写入，保证下次启动 AOT 阶段读到相同偏好。
		/// </summary>
		public const string LANGUAGE_PREF_KEY = "AOT_Localization_Language";

		/// <summary>
		/// Resources 下 AOT 本地化拆分文件的目录（不含文件名与扩展名）
		/// </summary>
		private const string DATA_DIRECTORY = "LaunchLocalizationText";

		/// <summary>
		/// 拆分文件名前缀（完整名 = 前缀_语言枚举成员名）
		/// </summary>
		private const string DATA_FILE_PREFIX = "tblocalizationaot_";

		/// <summary>
		/// 当前语种的行数据：key → 译文
		/// </summary>
		private static readonly Dictionary<string, string> sr_rows = new();

		/// <summary>
		/// 英语兜底行数据（当前语言为英语时不加载——回退分支按语言短路，无需该字典）：key → 译文
		/// </summary>
		private static readonly Dictionary<string, string> sr_englishRows = new();

		/// <summary>
		/// 当前使用的语言（Unspecified 仅存在于加载前；初始化完成后恒为注册表内的有效语种）
		/// </summary>
		public static ELanguage Language { get; private set; } = ELanguage.Unspecified;

		/// <summary>
		/// 初始化：确定当前语言 → 加载当前语种文件（+英语兜底文件）。
		/// 须在启动流程首次展示文本前 await 完成；数据缺失仅记录错误，不阻断启动。
		/// </summary>
		/// <remarks>数据走同步 Resources.Load（AOT 阶段 YooAsset 未就绪的既有通道），故本体同步完成</remarks>
		/// <returns>已完成的任务（保持 UniTask 签名，调用方统一 await）</returns>
		public static UniTask InitializeAsync()
		{
			Language = LoadLanguagePreference();

			// AOT 阶段注入 FGUI 声明式多语言解析委托（热更阶段会被 HotfixLauncher 覆盖为热更表版本）
			FairyGUI.GObject.GetL10nText = key => GetL10nText(key);

			sr_rows.Clear();
			sr_englishRows.Clear();

			try
			{
				LoadLanguageRows(Language, sr_rows);

				// 当前语言不是英语时额外加载英语兜底文件；英语文件加载失败仅记录错误（译文缺失时显示 key）
				if (Language != ELanguage.English)
				{
					LoadLanguageRows(ELanguage.English, sr_englishRows);
				}
			}
			catch (Exception e)
			{
				// 数据缺失/解析失败仅记录错误并清空半解析数据，不阻断启动流程
				FuLogger.LogError($"AOT 本地化数据加载失败，AOT 本地化不可用：{e.Message}");
				sr_rows.Clear();
				sr_englishRows.Clear();
			}

			return UniTask.CompletedTask;
		}

		/// <summary>
		/// 加载指定语种的拆分文件到目标字典（同步 Resources.Load：AOT 阶段 YooAsset 未就绪的既有通道）
		/// </summary>
		/// <param name="language">目标语言</param>
		/// <param name="rows">接收行数据的字典</param>
		private static void LoadLanguageRows(ELanguage language, Dictionary<string, string> rows)
		{
			var path      = $"{DATA_DIRECTORY}/{DATA_FILE_PREFIX}{language}";
			var textAsset = Resources.Load<TextAsset>(path);
			if (textAsset == null)
			{
				FuLogger.LogError($"Resources 下未找到 {path}，语种 {language} 数据不可用");
				return;
			}

			ParseBin(textAsset.bytes, rows);
		}

		/// <summary>
		/// 解析 bin 数据：记录数前置，之后按 2 字段顺序逐条读取（key=ReadString，value=ReadString）。
		/// </summary>
		/// <param name="bytes">表数据二进制</param>
		/// <param name="rows">接收行数据的字典（key → 译文）</param>
		private static void ParseBin(byte[] bytes, Dictionary<string, string> rows)
		{
			var buf = new ByteBuf(bytes);

			for (var n = buf.ReadSize(); n > 0; --n)
			{
				// 先读 value 再判空 key：空 key 跳过时 value 必须已消费，否则 ByteBuf 指针错位、后续记录全部错乱
				var key   = buf.ReadString();
				var value = buf.ReadString();
				if (string.IsNullOrEmpty(key)) continue;

				rows.TryAdd(key, value);
			}
		}

		/// <summary>
		/// 获取 AOT 本地化多语言文本：当前语种缺失或译文为空时二段查询英语兜底，再缺回退 key 本身（与 Hotfix 版同构）。
		/// </summary>
		/// <param name="key">多语言 key（使用 AOT 版 LaunchL10nKey 静态类字段）</param>
		/// <param name="args">格式化参数</param>
		/// <returns>本地化文本；key 在两个字典都缺失时记录告警并回退 key 本身</returns>
		public static string GetL10nText(string key, params object[] args)
		{
			if (string.IsNullOrEmpty(key)) return string.Empty;

			var hasText = sr_rows.TryGetValue(key, out var text);

			// 当前语种缺 key 或译文为空（未翻译）时二段查询英语兜底
			if ((!hasText || string.IsNullOrEmpty(text)) && Language != ELanguage.English)
			{
				if (sr_englishRows.TryGetValue(key, out var english))
				{
					text = english;
				}
			}

			// 两个字典都缺 key（或译文全空）：按规则回退 key 本身；key 缺失时记录告警
			if (string.IsNullOrEmpty(text))
			{
				if (!hasText)
				{
					FuLogger.LogWarning($"多语言key '{key}' 没找到，请检查AOT多语言配置表!");
				}

				text = key;
			}

			return args is { Length: > 0 } ? string.Format(text, args) : text;
		}

		/// <summary>
		/// 读取语言偏好：PlayerPrefs 存的语种名字符串 → 注册表校验；
		/// 无效/缺失时回落系统语言（再无效由注册表兜底到 English）。
		/// </summary>
		/// <returns>当前语言（恒为注册表内有效语种）</returns>
		private static ELanguage LoadLanguagePreference()
		{
			var name = PlayerPrefs.GetString(LANGUAGE_PREF_KEY, string.Empty);
			if (!string.IsNullOrEmpty(name) && LaunchLanguageRegistry.TryGetByName(name, out var byName))
			{
				return byName;
			}

			return LaunchLanguageRegistry.FromSystemLanguage(Application.systemLanguage);
		}
	}
}

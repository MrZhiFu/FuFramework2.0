#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Hotfix.Framework.DeviceProbe
{
	/// <summary>
	/// 探针返回值的最小 JSON 序列化器。
	/// 热更程序集没有引用 Newtonsoft，这里手写：支持基础类型、字典、可枚举对象，
	/// 其余回退 ToString；超过深度上限同样回退，避免循环引用打出无限嵌套。
	/// </summary>
	internal static class DeviceProbeJson
	{
		/// <summary>
		/// 序列化最大深度，超过即回退 ToString。
		/// </summary>
		private const int MAX_DEPTH = 5;

		/// <summary>
		/// 把任意对象序列化成 JSON 文本。
		/// </summary>
		/// <param name="value">待序列化的值，可为 null</param>
		/// <returns>JSON 文本</returns>
		public static string Serialize(object value)
		{
			var sb = new StringBuilder(256);
			Write(sb, value, 0);
			return sb.ToString();
		}

		/// <summary>
		/// 把字符串写成带转义的 JSON 字符串字面量。
		/// </summary>
		/// <param name="sb">输出缓冲</param>
		/// <param name="text">原始文本，可为 null</param>
		public static void WriteString(StringBuilder sb, string text)
		{
			if (text == null)
			{
				sb.Append("null");
				return;
			}

			sb.Append('"');
			for (var i = 0; i < text.Length; i++)
			{
				var c = text[i];
				switch (c)
				{
					case '"':  sb.Append("\\\""); break;
					case '\\': sb.Append("\\\\"); break;
					case '\b': sb.Append("\\b");  break;
					case '\f': sb.Append("\\f");  break;
					case '\n': sb.Append("\\n");  break;
					case '\r': sb.Append("\\r");  break;
					case '\t': sb.Append("\\t");  break;
					default:
						if (c < ' ')
						{
							sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
						}
						else
						{
							sb.Append(c);
						}
						break;
				}
			}
			sb.Append('"');
		}

		/// <summary>
		/// 递归写出一个值。
		/// </summary>
		/// <param name="sb">输出缓冲</param>
		/// <param name="value">待写出的值</param>
		/// <param name="depth">当前深度</param>
		private static void Write(StringBuilder sb, object value, int depth)
		{
			if (value == null)
			{
				sb.Append("null");
				return;
			}

			var type = value.GetType();

			if (value is string text)
			{
				WriteString(sb, text);
				return;
			}

			if (value is bool flag)
			{
				sb.Append(flag ? "true" : "false");
				return;
			}

			if (type.IsEnum)
			{
				WriteString(sb, value.ToString());
				return;
			}

			if (value is float single)
			{
				sb.Append(single.ToString("R", CultureInfo.InvariantCulture));
				return;
			}

			if (value is double number)
			{
				sb.Append(number.ToString("R", CultureInfo.InvariantCulture));
				return;
			}

			if (value is decimal dec)
			{
				sb.Append(dec.ToString(CultureInfo.InvariantCulture));
				return;
			}

			if (value is int || value is long || value is short || value is byte || value is sbyte
			    || value is uint || value is ulong || value is ushort)
			{
				sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
				return;
			}

			if (depth >= MAX_DEPTH)
			{
				WriteString(sb, value.ToString());
				return;
			}

			if (value is IDictionary dictionary)
			{
				sb.Append('{');
				var first = true;
				foreach (DictionaryEntry entry in dictionary)
				{
					if (!first)
					{
						sb.Append(',');
					}
					first = false;
					WriteString(sb, entry.Key == null ? string.Empty : entry.Key.ToString());
					sb.Append(':');
					Write(sb, entry.Value, depth + 1);
				}
				sb.Append('}');
				return;
			}

			if (value is IEnumerable sequence)
			{
				sb.Append('[');
				var first = true;
				foreach (var item in sequence)
				{
					if (!first)
					{
						sb.Append(',');
					}
					first = false;
					Write(sb, item, depth + 1);
				}
				sb.Append(']');
				return;
			}

			// 普通对象（含探针最常用的匿名类型）：按公开属性名逐个写出。
			// 不这样做，匿名类型会退化成 ToString()，PC 侧只能拿到一个字符串。
			if (WriteProperties(sb, value, type, depth))
			{
				return;
			}

			WriteString(sb, value.ToString());
		}

		/// <summary>
		/// 按公开实例属性写出对象；没有任何可读属性时返回 false，交由调用方回退 ToString。
		/// </summary>
		/// <param name="sb">输出缓冲</param>
		/// <param name="value">对象实例</param>
		/// <param name="type">对象类型</param>
		/// <param name="depth">当前深度</param>
		/// <returns>是否写出了至少一个属性</returns>
		private static bool WriteProperties(StringBuilder sb, object value, Type type, int depth)
		{
			var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
			var first = true;

			for (var i = 0; i < properties.Length; i++)
			{
				var property = properties[i];
				if (!property.CanRead || property.GetIndexParameters().Length > 0)
				{
					continue;
				}

				object propertyValue;
				try
				{
					propertyValue = property.GetValue(value);
				}
				catch (Exception)
				{
					// 属性取值抛异常时跳过，不让一个坏属性毁掉整条结果
					continue;
				}

				if (first)
				{
					sb.Append('{');
					first = false;
				}
				else
				{
					sb.Append(',');
				}

				WriteString(sb, property.Name);
				sb.Append(':');
				Write(sb, propertyValue, depth + 1);
			}

			if (first)
			{
				return false;
			}

			sb.Append('}');
			return true;
		}
	}
}
#endif

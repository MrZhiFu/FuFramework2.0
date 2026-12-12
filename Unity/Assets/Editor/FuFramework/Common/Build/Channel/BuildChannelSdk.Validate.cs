using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public static partial class BuildChannelSdk
	{
		/// <summary>
		/// 校验并计算哈希：存在、可读、zip 可打开、SHA256；配置了期望哈希时同时比对。
		/// </summary>
		/// <param name="packages">包路径列表。</param>
		/// <param name="expectedHashes">与包同序的期望 SHA-256；null 或空表示不锁定。</param>
		/// <param name="resolvedPaths">解析出的绝对路径（与哈希同序）。</param>
		/// <param name="hashes">SHA256（与路径同序）。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否通过；空列表返回空数组且成功。</returns>
		public static bool TryValidate(IReadOnlyList<string> packages, IReadOnlyList<string> expectedHashes, out string[] resolvedPaths, out string[] hashes, out string error)
		{
			resolvedPaths = Array.Empty<string>();
			hashes        = Array.Empty<string>();
			error         = null;
			if (packages == null || packages.Count == 0) return true;

			var pathList = new string[packages.Count];
			var hashList = new string[packages.Count];

			for (var i = 0; i < packages.Count; i++)
			{
				var full = ResolvePackagePath(packages[i]);
				if (string.IsNullOrEmpty(full))
				{
					error = "渠道 SDK 包路径为空。";
					return false;
				}

				if (!File.Exists(full))
				{
					error = $"渠道 SDK 包不存在：{full}";
					return false;
				}

				try
				{
					hashList[i] = BuildHashUtility.GetSha256(full);

					// 打开即校验 zip 中央目录；损坏包在此抛出。
					using (ZipFile.OpenRead(full)) { }
				}
				catch (Exception e)
				{
					error = $"渠道 SDK 包无效：{full}（{e.Message}）";
					return false;
				}

				pathList[i] = full;
			}

			// 注入前再比对一次锁定值：域重载续跑会跳过 Run 的预检，这里兜住。
			if (!TryCompareHashes(packages, expectedHashes, hashList, out error)) return false;

			resolvedPaths = pathList;
			hashes        = hashList;
			return true;
		}

		/// <summary>
		/// 比对实际哈希与锁定值；未配置锁定或对应项为空时跳过。
		/// </summary>
		/// <param name="packages">包路径列表。</param>
		/// <param name="expectedHashes">与包同序的期望 SHA-256。</param>
		/// <param name="actualHashes">与包同序的实际 SHA-256。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否全部匹配或未锁定。</returns>
		private static bool TryCompareHashes(IReadOnlyList<string> packages, IReadOnlyList<string> expectedHashes,
		                                     IReadOnlyList<string> actualHashes, out string error)
		{
			error = null;
			if (expectedHashes == null || expectedHashes.Count == 0) return true;
			if (expectedHashes.Count != packages.Count)
			{
				error = $"渠道 SDK 锁定哈希数量（{expectedHashes.Count}）与 SDK 包数量（{packages.Count}）不一致。";
				return false;
			}

			for (var i = 0; i < packages.Count; i++)
			{
				var expected = expectedHashes[i];
				if (string.IsNullOrEmpty(expected)) continue;

				var actual = i < actualHashes.Count ? actualHashes[i] : string.Empty;
				if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
				{
					error = $"渠道 SDK 包哈希与锁定值不符：{ResolvePackagePath(packages[i])}\r\n期望：{expected}\r\n实际：{actual}\r\n如确需更换 SDK，请同步更新 BuildBaseConfig 中该渠道的 m_sdkPackageHashes。";
					return false;
				}
			}

			return true;
		}

	}
}

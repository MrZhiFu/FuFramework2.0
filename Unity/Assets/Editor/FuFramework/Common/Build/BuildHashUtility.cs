using System.IO;
using System.Security.Cryptography;
using System.Text;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建期文件哈希工具，避免上传校验、产物清单、渠道 SDK 各写一份 SHA-256。
	/// </summary>
	internal static class BuildHashUtility
	{
		/// <summary>
		/// 计算文件 SHA-256。
		/// </summary>
		/// <param name="path">文件路径。</param>
		/// <returns>小写十六进制哈希。</returns>
		internal static string GetSha256(string path)
		{
			using var stream = File.OpenRead(path);
			using var sha    = SHA256.Create();
			var bytes   = sha.ComputeHash(stream);
			var builder = new StringBuilder(bytes.Length * 2);
			for (var i = 0; i < bytes.Length; i++) builder.Append(bytes[i].ToString("x2"));
			return builder.ToString();
		}
	}
}

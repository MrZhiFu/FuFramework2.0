using System.IO;
using System.Security.Cryptography;
using YooAsset;

// ReSharper disable once CheckNamespace
namespace AOT.Launch.Encryption
{
	/// <summary>
	/// 资源清单解密器（挂到文件系统参数的 ManifestDecryptor）。
	/// </summary>
	public sealed class ResourceManifestDecryptor : IManifestDecryptor
	{
		/// <summary>
		/// 密钥。
		/// </summary>
		private readonly byte[] m_key;

		/// <summary>
		/// 算法。
		/// </summary>
		private readonly EResourceEncryptionAlgorithm m_algorithm;

		/// <summary>
		/// 创建清单解密器。
		/// </summary>
		/// <param name="key">密钥（32 字节）。</param>
		/// <param name="algorithm">算法。</param>
		public ResourceManifestDecryptor(byte[] key, EResourceEncryptionAlgorithm algorithm)
		{
			m_key       = key;
			m_algorithm = algorithm;
		}

		/// <summary>
		/// 解密清单。
		/// </summary>
		/// <param name="fileData">清单密文。</param>
		/// <returns>清单明文。</returns>
		public byte[] Decrypt(byte[] fileData)
		{
			return ResourceEncryption.Decrypt(fileData, m_key, m_algorithm);
		}
	}

	/// <summary>
	/// 资源包流式解密器（本地内置/沙盒文件系统）。
	/// AES 使用 CryptoStream 边读边解密；XOR 回退为整文件解密（XOR 分支当前只用于 WebGL，Web 使用内存解密器）。
	/// </summary>
	public sealed class ResourceBundleStreamDecryptor : IBundleStreamDecryptor
	{
		/// <summary>
		/// 建议缓冲区大小。
		/// </summary>
		private const int BUFFER_SIZE = 64 * 1024;

		/// <summary>
		/// 密钥。
		/// </summary>
		private readonly byte[] m_key;

		/// <summary>
		/// 算法。
		/// </summary>
		private readonly EResourceEncryptionAlgorithm m_algorithm;

		/// <summary>
		/// 创建流式解密器。
		/// </summary>
		/// <param name="key">密钥（32 字节）。</param>
		/// <param name="algorithm">算法。</param>
		public ResourceBundleStreamDecryptor(byte[] key, EResourceEncryptionAlgorithm algorithm)
		{
			m_key       = key;
			m_algorithm = algorithm;
		}

		/// <summary>
		/// 获取缓冲区大小。
		/// </summary>
		/// <param name="args">解密参数（未使用）。</param>
		/// <returns>缓冲区字节数。</returns>
		public int GetBufferSize(BundleDecryptArgs args) => BUFFER_SIZE;

		/// <summary>
		/// 创建解密流。
		/// </summary>
		/// <param name="args">解密参数。</param>
		/// <returns>解密后的内存流。</returns>
		public Stream CreateDecryptionStream(BundleDecryptArgs args)
		{
			if (m_algorithm == EResourceEncryptionAlgorithm.AesCbc)
			{
				var file = new FileStream(args.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
				return new CryptoStream(file, ResourceEncryption.CreateAesDecryptor(m_key), CryptoStreamMode.Read);
			}

			// XOR 分支当前只用于 WebGL；Web 文件系统走 ResourceBundleMemoryDecryptor，这里仅作兜底。
			var cipher = File.ReadAllBytes(args.FilePath);
			var plain  = ResourceEncryption.Decrypt(cipher, m_key, m_algorithm);
			return new MemoryStream(plain, false);
		}
	}

	/// <summary>
	/// 资源包内存解密器（Web 文件系统）。
	/// </summary>
	public sealed class ResourceBundleMemoryDecryptor : IBundleMemoryDecryptor
	{
		/// <summary>
		/// 密钥。
		/// </summary>
		private readonly byte[] m_key;

		/// <summary>
		/// 算法。
		/// </summary>
		private readonly EResourceEncryptionAlgorithm m_algorithm;

		/// <summary>
		/// 创建内存解密器。
		/// </summary>
		/// <param name="key">密钥（32 字节）。</param>
		/// <param name="algorithm">算法。</param>
		public ResourceBundleMemoryDecryptor(byte[] key, EResourceEncryptionAlgorithm algorithm)
		{
			m_key       = key;
			m_algorithm = algorithm;
		}

		/// <summary>
		/// 解密资源包。
		/// </summary>
		/// <param name="args">解密参数。</param>
		/// <returns>解密后的字节。</returns>
		public byte[] GetDecryptedData(BundleDecryptArgs args)
		{
			var cipher = args.FileData ?? File.ReadAllBytes(args.FilePath);
			return ResourceEncryption.Decrypt(cipher, m_key, m_algorithm);
		}
	}
}

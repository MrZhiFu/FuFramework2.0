using System.IO;
using AOT.Launch.Encryption;
using YooAsset;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建期资源包加密器（YooAsset IBundleEncryptor 实现）。
	/// </summary>
	public sealed class ResourceBundleBuildEncryptor : IBundleEncryptor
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
		/// 创建资源包加密器。
		/// </summary>
		/// <param name="key">密钥（32 字节）。</param>
		/// <param name="algorithm">算法。</param>
		public ResourceBundleBuildEncryptor(byte[] key, EResourceEncryptionAlgorithm algorithm)
		{
			m_key       = key;
			m_algorithm = algorithm;
		}

		/// <summary>
		/// 加密资源包文件。
		/// </summary>
		/// <param name="args">加密参数。</param>
		/// <returns>加密结果。</returns>
		public BundleEncryptResult Encrypt(BundleEncryptArgs args)
		{
			var plain = File.ReadAllBytes(args.FilePath);
			var cipher = ResourceEncryption.Encrypt(plain, m_key, m_algorithm);
			return new BundleEncryptResult(true, cipher);
		}
	}

	/// <summary>
	/// 构建期资源清单加密器（YooAsset IManifestEncryptor 实现）。
	/// </summary>
	public sealed class ResourceManifestBuildEncryptor : IManifestEncryptor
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
		/// 创建清单加密器。
		/// </summary>
		/// <param name="key">密钥（32 字节）。</param>
		/// <param name="algorithm">算法。</param>
		public ResourceManifestBuildEncryptor(byte[] key, EResourceEncryptionAlgorithm algorithm)
		{
			m_key       = key;
			m_algorithm = algorithm;
		}

		/// <summary>
		/// 加密清单字节。
		/// </summary>
		/// <param name="fileData">清单明文。</param>
		/// <returns>清单密文。</returns>
		public byte[] Encrypt(byte[] fileData)
		{
			return ResourceEncryption.Encrypt(fileData, m_key, m_algorithm);
		}
	}
}

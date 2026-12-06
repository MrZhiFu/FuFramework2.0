using System;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 签名档案定义：一套 keyStore 与密码来源。密码只保存环境变量名，不落盘。
	/// </summary>
	[Serializable]
	public sealed class BuildSigningProfileDefinition
	{
		/// <summary>
		/// 档案编号（渠道通过 signingProfileId 引用）。
		/// </summary>
		[SerializeField] private string m_profileId = string.Empty;

		/// <summary>
		/// keystore 文件路径（相对 Unity 工程根）。
		/// </summary>
		[SerializeField] private string m_keystorePath = string.Empty;

		/// <summary>
		/// 密钥别名。
		/// </summary>
		[SerializeField] private string m_keyalias = string.Empty;

		/// <summary>
		/// keystore 密码的环境变量名。
		/// </summary>
		[SerializeField] private string m_keystorePassEnv = string.Empty;

		/// <summary>
		/// 密钥别名密码的环境变量名。
		/// </summary>
		[SerializeField] private string m_keyaliasPassEnv = string.Empty;

		/// <summary>
		/// 创建一个空的签名档案（供 Unity 序列化使用）。
		/// </summary>
		public BuildSigningProfileDefinition() { }

		/// <summary>
		/// 创建签名档案。
		/// </summary>
		/// <param name="profileId">档案编号。</param>
		/// <param name="keystorePath">keystore 路径。</param>
		/// <param name="keyalias">密钥别名。</param>
		/// <param name="keystorePassEnv">keystore 密码环境变量名。</param>
		/// <param name="keyaliasPassEnv">密钥别名密码环境变量名。</param>
		public BuildSigningProfileDefinition(string profileId, string keystorePath, string keyalias,
		                                      string keystorePassEnv, string keyaliasPassEnv)
		{
			m_profileId       = profileId;
			m_keystorePath    = keystorePath;
			m_keyalias        = keyalias;
			m_keystorePassEnv = keystorePassEnv;
			m_keyaliasPassEnv = keyaliasPassEnv;
		}

		/// <summary>
		/// 档案编号。
		/// </summary>
		public string ProfileId => m_profileId;

		/// <summary>
		/// keystore 路径。
		/// </summary>
		public string KeystorePath => m_keystorePath;

		/// <summary>
		/// 密钥别名。
		/// </summary>
		public string Keyalias => m_keyalias;

		/// <summary>
		/// keystore 密码环境变量名。
		/// </summary>
		public string KeystorePassEnv => m_keystorePassEnv;

		/// <summary>
		/// 密钥别名密码环境变量名。
		/// </summary>
		public string KeyaliasPassEnv => m_keyaliasPassEnv;
	}
}

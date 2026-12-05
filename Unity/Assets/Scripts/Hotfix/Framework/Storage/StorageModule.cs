using System;
using System.IO;
using UnityEngine;
using System.Collections.Generic;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using AOT.Framework.ModuleSetting.Runtime;
using UtilityAOT = AOT.Framework.Core.Utility.UtilityAOT;

namespace Hotfix.Framework.Storage
{
	/// <summary>
	/// 本地数据存储管理模块：按文件组织游戏本地存档，提供各类型数据的保存/获取接口。
	/// </summary>
	public sealed partial class StorageModule : ModuleBase
	{

		/// <summary>
		/// 数据存储辅助器字典，key为数据文件名，value为数据辅助器实例
		/// </summary>
		private readonly Dictionary<string, StorageHelper> m_helpers = new();

		/// <summary>
		/// 是否启用自动保存
		/// </summary>
		private bool m_enableAutoSave;

		/// <summary>
		/// 自动保存间隔(秒, 默认5分钟)
		/// </summary>
		private float m_autoSaveInterval;

		/// <summary>
		/// 是否启用加密
		/// </summary>
		private bool m_enableEncryption;

		/// <summary>
		/// 加密密钥
		/// </summary>
		private string m_encryptKey;

		/// <summary>
		/// 获取所有本地存储数据项的数量。
		/// </summary>
		public int Count => m_helpers.Count;


		/// <summary>
		/// 初始化
		/// </summary>
		protected internal override void OnInit()
		{
			// 读取系统配置
			m_enableAutoSave   = GameSetting.Instance.EnableAutoSave;
			m_autoSaveInterval = GameSetting.Instance.AutoSaveInterval;
			m_enableEncryption = GameSetting.Instance.EnableEncrypt;
			m_encryptKey       = GameSetting.Instance.EncryptKey;

			// 加载所有本地存储数据
			LoadAll();

			// 初始化所有Helper的自动保存配置
			foreach (var helper in m_helpers.Values)
			{
				helper.EnableAutoSave   = m_enableAutoSave;
				helper.AutoSaveInterval = m_autoSaveInterval;
			}
		}

		/// <summary>
		/// 帧更新
		/// </summary>
		/// <param name="deltaTime">帧间隔时间。</param>
		/// <param name="unscaledDeltaTime">无缩放的帧间隔时间。</param>
		protected internal override void OnUpdate(float deltaTime, float unscaledDeltaTime)
		{
			if (!m_enableAutoSave) return;

			// 驱动所有Helper的自动保存逻辑
			foreach (var helper in m_helpers.Values)
			{
				if (!helper.EnableAutoSave || !helper.IsDirty) continue;
				helper.UpdateAutoSave();
			}
		}

		/// <summary>
		/// 释放，释放时保存所有数据
		/// </summary>
		protected internal override void OnDispose()
		{
			SaveAll();
		}


		/// <summary>
		/// 获取或创建指定文件的数据辅助器
		/// </summary>
		/// <param name="fileName">文件名</param>
		/// <returns>数据辅助器实例</returns>
		public StorageHelper GetOrCreateHelper(string fileName)
		{
			if (string.IsNullOrEmpty(fileName)) throw new InvalidOperationException("[DataSaveModule] 文件名不能为空");
			if (m_helpers.TryGetValue(fileName, out var helper)) return helper;

			// 创建新的辅助器实例
			helper = new StorageHelper();
			helper.Init(fileName, m_enableAutoSave, m_autoSaveInterval, m_enableEncryption, m_encryptKey);

			m_helpers[fileName] = helper;
			return helper;
		}

		/// <summary>
		/// 获取指定文件的本地存储数据辅助器
		/// </summary>
		/// <param name="fileName">文件名</param>
		/// <returns>数据辅助器</returns>
		public StorageHelper GetHelper(string fileName)
		{
			if (string.IsNullOrEmpty(fileName)) throw new InvalidOperationException("[DataSaveModule] 文件名不能为空");
			return m_helpers.GetValueOrDefault(fileName);
		}

		/// <summary>
		/// 获取所有本地存储数据辅助器
		/// </summary>
		/// <returns>辅助器字典</returns>
		public Dictionary<string, StorageHelper> GetAllHelpers() => m_helpers;


		/// <summary>
		/// 加载本地存储数据。
		/// </summary>
		/// <returns>是否加载数据本地存储成功。</returns>
		public bool Load(string fileName = DEFAULT_FILE_NAME)
		{
			var helper = GetHelper(fileName);
			return helper != null && helper.Load();
		}

		/// <summary>
		/// 保存本地存储数据。
		/// </summary>
		/// <returns>是否保存数据本地存储成功。</returns>
		public bool Save(string fileName = DEFAULT_FILE_NAME)
		{
			var helper = GetHelper(fileName);
			return helper != null && helper.Save();
		}

		/// <summary>
		/// 加载所有本地存储数据, 并创建所有本地存储数据文件对应的辅助器实例。
		/// 注意：在游戏整个过程中，应当只调用一次此方法。当前在该模块初始化时已自动调用。
		/// </summary>
		public void LoadAll()
		{
			// 从PersistentDataPath/GameData 目录下找到所有数据的文件名，并创建对应的辅助器实例
			var path = Path.Combine(Application.persistentDataPath, DIR_ROOT);

			// 检查目录是否存在
			if (!Directory.Exists(path)) return;

			// 加载所有数据文件。数据文件恒由 StorageHelper 写在 DIR_ROOT 根层（FilePath = DIR_ROOT/文件名），
			// 故仅扫描根层：无需递归遍历（避免无谓 IO；也避免不同子目录下同名文件被 Path.GetFileName 合并）
			var files = Directory.GetFiles(path, "*", SearchOption.TopDirectoryOnly);
			foreach (var filePath in files)
			{
				var fileName = Path.GetFileName(filePath);

				// 跳过原子写留下的临时文件与替换备份：它们不是独立存档，读进来会多出幽灵存档
				if (fileName.EndsWith(StorageHelper.TEMP_FILE_SUFFIX, StringComparison.Ordinal) ||
					fileName.EndsWith(StorageHelper.BACKUP_FILE_SUFFIX, StringComparison.Ordinal)) continue;

				if (m_helpers.ContainsKey(fileName)) continue;

				var helper = GetOrCreateHelper(fileName);
				if (!helper.Load())
				{
					FuLogger.LogError($"加载数据文件失败，已按空数据继续: {fileName}");
				}
			}
		}

		/// <summary>
		/// 保存所有数据
		/// </summary>
		public void SaveAll()
		{
			foreach (var helper in m_helpers.Values)
			{
				helper.Save();
			}
		}


		/// <summary>
		/// 获取所有数据本地存储项的名称。
		/// </summary>
		/// <returns>所有数据本地存储项的名称。</returns>
		public string[] GetAllHelperNames()
		{
			var results = new List<string>();
			GetAllHelperNames(results);
			return results.ToArray();
		}

		/// <summary>
		/// 获取所有数据本地存储项的名称。
		/// </summary>
		/// <param name="results">所有数据本地存储项的名称。</param>
		public void GetAllHelperNames(List<string> results)
		{
			if (results is null)
			{
				FuLogger.LogError("结果列表为空，已忽略本次获取");
				return;
			}

			foreach (var helper in m_helpers)
			{
				results.Add(helper.Key);
			}
		}

		/// <summary>
		/// 移除指定文件的数据辅助器
		/// </summary>
		/// <param name="fileName">文件名</param>
		public void RemoveHelper(string fileName)
		{
			if (!m_helpers.TryGetValue(fileName, out var helper)) return;
			helper.RemoveAllData();

			// 删除数据文件：helper.FilePath 指向具体文件（非目录）且与保存路径完全一致（已规范化为 /），
			// 必须按文件删除，否则磁盘文件残留，下次启动 LoadAll 会把已删存档重新读回（存档复活）
			UtilityAOT.File.Delete(helper.FilePath);

			m_helpers.Remove(fileName);
		}

		/// <summary>
		/// 清空所有辅助器
		/// </summary>
		public void RemoveAllHelper()
		{
			foreach (var helper in m_helpers.Values)
			{
				helper.RemoveAllData();
			}

			// 删除整个数据文件夹GameData
			var dataPath = Path.Combine(Application.persistentDataPath, DIR_ROOT);
			if (Directory.Exists(dataPath))
				UtilityAOT.File.DeleteDir(dataPath);

			m_helpers.Clear();
		}

		/// <summary>
		/// 获取所有有未保存数据的Helper数量
		/// </summary>
		public int GetDirtyHelperCount()
		{
			var count = 0;
			foreach (var helper in m_helpers.Values)
			{
				if (helper.IsDirty)
					count++;
			}

			return count;
		}


		/// <summary>
		/// 检查是否存在指定本地存储项。
		/// </summary>
		/// <param name="dataName">要检查数据本地存储项的名称。</param>
		/// <param name="fileName">要检查数据本地存储项的文件名。</param>
		/// <returns>指定的数据本地存储项是否存在。</returns>
		public bool HasData(string dataName, string fileName = DEFAULT_FILE_NAME)
		{
			if (string.IsNullOrEmpty(dataName)) throw new InvalidOperationException("[DataSaveModule] 数据名称不能为空.");
			return m_helpers.TryGetValue(fileName, out var helper) && helper.HasData(dataName);
		}

		/// <summary>
		/// 移除指定数据本地存储项。
		/// </summary>
		/// <param name="dataName">要移除数据本地存储项的名称。</param>
		/// <param name="fileName">要移除数据本地存储项的文件名。</param>
		/// <returns>是否移除指定数据本地存储项成功。</returns>
		public bool RemoveData(string dataName, string fileName = DEFAULT_FILE_NAME)
		{
			if (string.IsNullOrEmpty(dataName))
			{
				FuLogger.LogError("数据名称为空，已忽略本次移除");
				return false;
			}

			return m_helpers.TryGetValue(fileName, out var helper) && helper.RemoveData(dataName);
		}

		/// <summary>
		/// 清空所有数据本地存储项。
		/// </summary>
		public void RemoveAllData()
		{
			foreach (var helper in m_helpers.Values)
			{
				helper.RemoveAllData();
			}
		}
	}
}

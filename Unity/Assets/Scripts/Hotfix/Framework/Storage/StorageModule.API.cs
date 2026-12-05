using System;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Storage
{
	/// <summary>
	/// 数据存储管理模块——存取接口分部：各类型数据项的批量 Get/Set 便捷 API。
	/// </summary>
	public sealed partial class StorageModule
	{
		#region Get

		/// <summary>
		/// 从指定本地存储项中读取布尔值。
		/// </summary>
		/// <param name="dataName">要获取数据本地存储项的名称。</param>
		/// <param name="defaultValue">当指定的数据本地存储项不存在时，返回此默认值。</param>
		/// <param name="fileName">要获取数据本地存储项的文件名。</param>
		/// <returns>读取的布尔值。</returns>
		public bool GetBool(string dataName, string fileName = DEFAULT_FILE_NAME, bool defaultValue = false)
		{
			if (string.IsNullOrEmpty(dataName)) throw new InvalidOperationException("[DataSaveModule] 数据名称不能为空.");
			return m_helpers.TryGetValue(fileName, out var helper) && helper.GetBool(dataName, defaultValue);
		}

		/// <summary>
		/// 从指定本地存储项中读取整数值。
		/// </summary>
		/// <param name="dataName">要获取数据本地存储项的名称。</param>
		/// <param name="fileName">要获取数据本地存储项的文件名。</param>
		/// <param name="defaultValue">当指定的数据本地存储项不存在时，返回此默认值。</param>
		/// <returns>读取的整数值。</returns>
		public int GetInt(string dataName, string fileName = DEFAULT_FILE_NAME, int defaultValue = 0)
		{
			if (string.IsNullOrEmpty(dataName)) throw new InvalidOperationException("[DataSaveModule] 数据名称不能为空.");
			return m_helpers.TryGetValue(fileName, out var helper) ? helper.GetInt(dataName, defaultValue) : defaultValue;
		}

		/// <summary>
		/// 从指定本地存储项中读取长整数值。
		/// </summary>
		/// <param name="dataName">数据项名称。</param>
		/// <param name="fileName">数据文件名。</param>
		/// <param name="defaultValue">数据项不存在时返回的默认值。</param>
		/// <exception cref="InvalidOperationException"></exception>
		public long GetLong(string dataName, string fileName = DEFAULT_FILE_NAME, long defaultValue = 0)
		{
			if (string.IsNullOrEmpty(dataName)) throw new InvalidOperationException("[DataSaveModule] 数据名称不能为空.");
			return m_helpers.TryGetValue(fileName, out var helper) ? helper.GetLong(dataName, defaultValue) : defaultValue;
		}

		/// <summary>
		/// 从指定本地存储项中读取浮点数值。
		/// </summary>
		/// <param name="dataName">要获取数据本地存储项的名称。</param>
		/// <param name="fileName">要获取数据本地存储项的文件名。</param>
		/// <param name="defaultValue">当指定的数据本地存储项不存在时，返回此默认值。</param>
		/// <returns>读取的浮点数值。</returns>
		public float GetFloat(string dataName, string fileName = DEFAULT_FILE_NAME, float defaultValue = 0)
		{
			if (string.IsNullOrEmpty(dataName)) throw new InvalidOperationException("[DataSaveModule] 数据名称不能为空.");
			return m_helpers.TryGetValue(fileName, out var helper) ? helper.GetFloat(dataName, defaultValue) : defaultValue;
		}

		/// <summary>
		/// 从指定本地存储项中读取双精度浮点数值。
		/// </summary>
		/// <param name="dataName">数据项名称。</param>
		/// <param name="fileName">数据文件名。</param>
		/// <param name="defaultValue">数据项不存在时返回的默认值。</param>
		/// <exception cref="InvalidOperationException"></exception>
		public double GetDouble(string dataName, string fileName = DEFAULT_FILE_NAME, double defaultValue = 0)
		{
			if (string.IsNullOrEmpty(dataName)) throw new InvalidOperationException("[DataSaveModule] 数据名称不能为空.");
			return m_helpers.TryGetValue(fileName, out var helper) ? helper.GetDouble(dataName, defaultValue) : defaultValue;
		}

		/// <summary>
		/// 从指定本地存储项中读取字符串值。
		/// </summary>
		/// <param name="dataName">要获取数据本地存储项的名称。</param>
		/// <param name="fileName">要获取数据本地存储项的文件名。</param>
		/// <param name="defaultValue">当指定的数据本地存储项不存在时，返回此默认值。</param>
		/// <returns>读取的字符串值。</returns>
		public string GetString(string dataName, string fileName = DEFAULT_FILE_NAME, string defaultValue = null)
		{
			if (string.IsNullOrEmpty(dataName)) throw new InvalidOperationException("[DataSaveModule] 数据名称不能为空.");
			return m_helpers.TryGetValue(fileName, out var helper) ? helper.GetString(dataName, defaultValue) : defaultValue;
		}

		/// <summary>
		/// 从指定本地存储项中读取对象。
		/// </summary>
		/// <param name="dataName">要获取数据本地存储项的名称。</param>
		/// <param name="fileName">要获取数据本地存储项的文件名。</param>
		/// <typeparam name="T">要读取对象的类型。</typeparam>
		/// <returns>读取的对象。</returns>
		public T GetObject<T>(string dataName, string fileName = DEFAULT_FILE_NAME) where T : class, new()
		{
			if (string.IsNullOrEmpty(dataName)) throw new InvalidOperationException("[DataSaveModule] 数据名称不能为空.");
			return m_helpers.TryGetValue(fileName, out var helper) ? helper.GetObject<T>(dataName) : null;
		}

		/// <summary>
		/// 从指定本地存储项中读取对象。
		/// </summary>
		/// <param name="dataName">要获取数据本地存储项的名称。</param>
		/// <param name="objectType">要读取对象的类型。</param>
		/// <param name="fileName">要获取数据本地存储项的文件名。</param>
		/// <returns>读取的对象。</returns>
		public object GetObject(string dataName, Type objectType, string fileName = DEFAULT_FILE_NAME)
		{
			if (string.IsNullOrEmpty(dataName)) throw new InvalidOperationException("[DataSaveModule] 数据名称不能为空.");
			if (objectType is null) throw new InvalidOperationException("[DataSaveModule] 要存储的数据对象不能为空.");
			return m_helpers.TryGetValue(fileName, out var helper) ? helper.GetObject(objectType, dataName) : null;
		}

		#endregion

		#region Set

		/// <summary>
		/// 向指定本地存储项写入布尔值。
		/// </summary>
		/// <param name="dataName">要写入数据本地存储项的名称。</param>
		/// <param name="value">要写入的布尔值。</param>
		/// <param name="fileName">要写入数据本地存储项的文件名。</param>
		public void SetBool(string dataName, bool value, string fileName = DEFAULT_FILE_NAME)
		{
			if (string.IsNullOrEmpty(dataName))
			{
				FuLogger.LogError("数据名称为空，已忽略本次写入");
				return;
			}

			if (!m_helpers.TryGetValue(fileName, out var helper)) helper = GetOrCreateHelper(fileName);
			helper.SetBool(dataName, value);
		}

		/// <summary>
		/// 向指定本地存储项写入整数值。
		/// </summary>
		/// <param name="dataName">要写入数据本地存储项的名称。</param>
		/// <param name="value">要写入的整数值。</param>
		/// <param name="fileName">要写入数据本地存储项的文件名。</param>
		public void SetInt(string dataName, int value, string fileName = DEFAULT_FILE_NAME)
		{
			if (string.IsNullOrEmpty(dataName))
			{
				FuLogger.LogError("数据名称为空，已忽略本次写入");
				return;
			}

			if (!m_helpers.TryGetValue(fileName, out var helper)) helper = GetOrCreateHelper(fileName);
			helper.SetInt(dataName, value);
		}

		/// <summary>
		/// 向指定本地存储项写入长整数值。
		/// </summary>
		/// <param name="dataName">数据项名称。</param>
		/// <param name="value">要写入的值。</param>
		/// <param name="fileName">数据文件名。</param>
		public void SetLong(string dataName, long value, string fileName = DEFAULT_FILE_NAME)
		{
			if (string.IsNullOrEmpty(dataName))
			{
				FuLogger.LogError("数据名称为空，已忽略本次写入");
				return;
			}

			if (!m_helpers.TryGetValue(fileName, out var helper)) helper = GetOrCreateHelper(fileName);
			helper.SetLong(dataName, value);
		}

		/// <summary>
		/// 向指定本地存储项写入浮点数值。
		/// </summary>
		/// <param name="dataName">要写入数据本地存储项的名称。</param>
		/// <param name="value">要写入的浮点数值。</param>
		/// <param name="fileName">要写入数据本地存储项的文件名。</param>
		public void SetFloat(string dataName, float value, string fileName = DEFAULT_FILE_NAME)
		{
			if (string.IsNullOrEmpty(dataName))
			{
				FuLogger.LogError("数据名称为空，已忽略本次写入");
				return;
			}

			if (!m_helpers.TryGetValue(fileName, out var helper)) helper = GetOrCreateHelper(fileName);
			helper.SetFloat(dataName, value);
		}

		/// <summary>
		/// 向指定本地存储项写入双精度浮点数值。
		/// </summary>
		/// <param name="dataName">数据项名称。</param>
		/// <param name="value">要写入的值。</param>
		/// <param name="fileName">数据文件名。</param>
		public void SetDouble(string dataName, double value, string fileName = DEFAULT_FILE_NAME)
		{
			if (string.IsNullOrEmpty(dataName))
			{
				FuLogger.LogError("数据名称为空，已忽略本次写入");
				return;
			}

			if (!m_helpers.TryGetValue(fileName, out var helper)) helper = GetOrCreateHelper(fileName);
			helper.SetDouble(dataName, value);
		}

		/// <summary>
		/// 向指定本地存储项写入字符串值。
		/// </summary>
		/// <param name="dataName">要写入数据本地存储项的名称。</param>
		/// <param name="value">要写入的字符串值。</param>
		/// <param name="fileName">要写入数据本地存储项的文件名。</param>
		public void SetString(string dataName, string value, string fileName = DEFAULT_FILE_NAME)
		{
			if (string.IsNullOrEmpty(dataName))
			{
				FuLogger.LogError("数据名称为空，已忽略本次写入");
				return;
			}

			if (!m_helpers.TryGetValue(fileName, out var helper)) helper = GetOrCreateHelper(fileName);
			helper.SetString(dataName, value);
		}

		/// <summary>
		/// 向指定本地存储项写入对象。
		/// </summary>
		/// <param name="dataName">要写入数据本地存储项的名称。</param>
		/// <param name="obj">要写入的对象。</param>
		/// <param name="fileName">要写入数据本地存储项的文件名。</param>
		/// <typeparam name="T">要写入对象的类型。</typeparam>
		public void SetObject<T>(string dataName, T obj, string fileName = DEFAULT_FILE_NAME) where T : class, new()
		{
			if (string.IsNullOrEmpty(dataName))
			{
				FuLogger.LogError("数据名称为空，已忽略本次写入");
				return;
			}

			if (!m_helpers.TryGetValue(fileName, out var helper)) helper = GetOrCreateHelper(fileName);
			helper.SetObject(dataName, obj);
		}

		/// <summary>
		/// 向指定本地存储项写入对象。
		/// </summary>
		/// <param name="dataName">要写入数据本地存储项的名称。</param>
		/// <param name="obj">要写入的对象。</param>
		/// <param name="fileName">要写入数据本地存储项的文件名。</param>
		public void SetObject(string dataName, object obj, string fileName = DEFAULT_FILE_NAME)
		{
			if (string.IsNullOrEmpty(dataName))
			{
				FuLogger.LogError("数据名称为空，已忽略本次写入");
				return;
			}

			if (!m_helpers.TryGetValue(fileName, out var helper)) helper = GetOrCreateHelper(fileName);
			helper.SetObject(dataName, obj);
		}

		#endregion
	}
}

using System;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace AOT.Launch.UpdateConfig
{
	/// <summary>
	/// 启动期稳定身份：用于灰度分桶，保证同一设备每次计算结果一致。
	/// 优先设备唯一标识；为空时用 PlayerPrefs 持久化 GUID（模拟器/WebGL 兜底）。
	/// </summary>
	public static class LaunchStableId
	{
		/// <summary>
		/// 本地兜底身份键。
		/// </summary>
		private const string PREF_KEY = "AOT_LAUNCH_DEVICE_ID";

		/// <summary>
		/// 获取稳定身份。
		/// </summary>
		/// <returns>稳定身份字符串。</returns>
		public static string Get()
		{
			var deviceId = SystemInfo.deviceUniqueIdentifier;
			if (!string.IsNullOrEmpty(deviceId)) return deviceId;

			var saved = PlayerPrefs.GetString(PREF_KEY, string.Empty);
			if (!string.IsNullOrEmpty(saved)) return saved;

			saved = Guid.NewGuid().ToString("N");
			PlayerPrefs.SetString(PREF_KEY, saved);
			PlayerPrefs.Save();
			return saved;
		}
	}
}

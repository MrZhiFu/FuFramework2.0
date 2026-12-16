#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using OpenFolder = FuFramework.Core.Editor.OpenFolder;

// ReSharper disable once CheckNamespace
namespace FuFramework.Save.Editor
{
	/// <summary>
	/// 存档调试面板——操作处理分部。
	/// </summary>
	public sealed partial class SaveModuleWindow
	{
		#region 全局操作

		/// <summary>
		/// 用资源管理器打开存档根目录
		/// </summary>
		private void DoOpenFolder()
		{
			if (string.IsNullOrEmpty(m_rootPath)) return;
			OpenFolder.Open(m_rootPath);
		}

		/// <summary>
		/// 发起异步落盘（FlushDirtyAsync）
		/// </summary>
		private void DoFlushDirty()
		{
			if (m_serviceInstance == null) return;
			var token = GetModuleToken();
			if (token == null)
			{
				SetGlobalMessage("无法取得 SaveModule.Token，已取消异步落盘");
				return;
			}

			var invoked = InvokeForget(m_flushDirtyAsyncMethod, m_serviceInstance, new object[] { token }, "异步落盘失败");
			SetGlobalMessage(invoked ? "已发起异步落盘（FlushDirtyAsync）" : "异步落盘调用失败（详见 Console）");
			m_refreshPending = true;
		}

		/// <summary>
		/// 同步落盘全部脏键（SaveSyncAll）
		/// </summary>
		private void DoFlushAllSync()
		{
			if (m_serviceInstance == null) return;
			InvokeOrLog(m_saveSyncAllMethod, m_serviceInstance, null, "同步落盘失败");
			SetGlobalMessage("已调用同步落盘（SaveSyncAll）");
			m_refreshPending = true;
		}

		/// <summary>
		/// 删除根目录下全部存档文件（二次确认）
		/// </summary>
		private void DoDeleteAll()
		{
			if (string.IsNullOrEmpty(m_rootPath)) return;
			if (!EditorUtility.DisplayDialog("删除所有存档", "确定删除 LocalData 目录下所有 .data/.bak/.tmp/.corrupt 文件吗？", "删除所有", "取消")) return;

			var deletedCount = 0;
			try
			{
				var slotDir = GetSlotDirectory();
				if (!string.IsNullOrEmpty(slotDir) && Directory.Exists(slotDir))
				{
					var files = Directory.GetFiles(slotDir);
					for (var i = 0; i < files.Length; i++)
					{
						if (TryStripKeySuffix(Path.GetFileName(files[i])) == null) continue;
						File.Delete(files[i]);
						deletedCount++;
					}
				}
			}
			catch (Exception e)
			{
				SetGlobalMessage($"删除所有存档失败：{e.Message}");
				m_refreshPending = true;
				return;
			}

			m_editJsons.Clear();
			m_editDtoTypes.Clear();
			m_editErrors.Clear();
			m_actionMessages.Clear();
			m_loadStatuses.Clear();
			m_loadPayloadSizes.Clear();
			SetGlobalMessage($"已删除 {deletedCount} 个存档文件");
			m_refreshPending = true;
		}

		#endregion

		#region 单键操作

		/// <summary>
		/// 立即保存单个存档键（异步或同步）
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="useAsync">true 走 SaveAsync，false 走 SaveSync。</param>
		private void DoSaveKey(string key, bool useAsync)
		{
			if (m_serviceInstance == null) return;
			if (!TryBuildDto(key, out var dto))
			{
				SetKeyMessage(key, "构建数据快照失败（未注册提供者或 provider 返回空）");
				return;
			}

			if (useAsync)
			{
				var token = GetModuleToken();
				if (token == null)
				{
					SetKeyMessage(key, "无法取得 SaveModule.Token，已取消异步保存");
					return;
				}

				var invoked = InvokeForget(m_saveAsyncMethod, m_serviceInstance, new object[] { key, dto, token }, $"存档 {key} 异步写盘失败");
				SetKeyMessage(key, invoked ? "已发起异步保存" : "发起异步保存失败（详见 Console）");
			}
			else
			{
				var result = InvokeOrLog(m_saveSyncMethod, m_serviceInstance, new object[] { key, dto }, $"存档 {key} 同步写盘失败");
				SetKeyMessage(key, result is bool saved && saved ? "同步保存成功" : "同步保存失败（详见 Console）");
			}

			m_refreshPending = true;
		}

		/// <summary>
		/// 标记单个存档键为脏
		/// </summary>
		/// <param name="key">存档键。</param>
		private void DoMarkDirty(string key)
		{
			if (m_serviceInstance == null) return;
			InvokeOrLog(m_markDirtyMethod, m_serviceInstance, new object[] { key }, $"标记存档 {key} 为脏失败");
			SetKeyMessage(key, "已标记为脏（等待自动保存或手动落盘）");
			m_refreshPending = true;
		}

		/// <summary>
		/// 校验读取单个存档键（SaveFileStore.Read，带主备回退与损坏隔离副作用）
		/// </summary>
		/// <param name="key">存档键。</param>
		private void DoVerifyRead(string key)
		{
			var store = Application.isPlaying
				? (m_serviceInstance != null ? m_storeField?.GetValue(m_serviceInstance) : null)
				: m_offlineStore;
			if (store == null)
			{
				SetKeyMessage(key, "存档文件读写器未就绪");
				return;
			}

			var args = new object[] { key, m_slotId, null, null, null };
			var result = InvokeOrLog(m_readMethod, store, args, $"校验读取存档 {key} 失败");
			if (result is not bool)
			{
				SetKeyMessage(key, "校验读取调用失败（详见 Console）");
				return;
			}

			var status = args[4]?.ToString() ?? "未知";
			var payload = args[3] as byte[];
			var payloadSize = payload?.Length ?? 0;
			m_loadStatuses[key] = status;
			m_loadPayloadSizes[key] = payloadSize;
			SetKeyMessage(key, $"校验读取结果：{status}（载荷 {payloadSize} B）");
			m_refreshPending = true;
		}

		/// <summary>
		/// 切换单键 JSON 编辑区（展开时取当前数据快照序列化为 JSON）
		/// </summary>
		/// <param name="key">存档键。</param>
		private void DoToggleEdit(string key)
		{
			if (!Application.isPlaying)
			{
				DoToggleEditOffline(key);
				return;
			}

			if (m_editJsons.ContainsKey(key))
			{
				DoCloseEdit(key);
				return;
			}

			if (!TryBuildDto(key, out var dto))
			{
				SetKeyMessage(key, "构建数据快照失败，无法编辑");
				return;
			}

			try
			{
				m_editJsons[key] = JsonConvert.SerializeObject(dto, Formatting.Indented);
				m_editDtoTypes[key] = dto.GetType();
				m_editErrors.Remove(key);
			}
			catch (Exception e)
			{
				SetKeyMessage(key, $"序列化为 JSON 失败：{e.Message}");
			}
		}

		/// <summary>
		/// 关闭单键 JSON 编辑区
		/// </summary>
		/// <param name="key">存档键。</param>
		private void DoCloseEdit(string key)
		{
			m_editJsons.Remove(key);
			m_editDtoTypes.Remove(key);
			m_editErrors.Remove(key);
			if (!Application.isPlaying) Repaint();
		}

		/// <summary>
		/// 应用 JSON 编辑：反序列化 → TryApplyDto 写回运行时 → MarkDirty → SaveSync 落盘
		/// </summary>
		/// <param name="key">存档键。</param>
		private void DoApplyEdited(string key)
		{
			if (Application.isPlaying && m_serviceInstance == null) return;
			if (!m_editJsons.TryGetValue(key, out var json)) return;
			if (!m_editDtoTypes.TryGetValue(key, out var dtoType))
			{
				m_editErrors[key] = "缺少 DTO 类型信息，请重新打开编辑";
				return;
			}

			object editedDto;
			try
			{
				editedDto = JsonConvert.DeserializeObject(json, dtoType);
			}
			catch (Exception e)
			{
				m_editErrors[key] = $"JSON 解析失败：{e.Message}";
				return;
			}

			if (editedDto == null)
			{
				m_editErrors[key] = "JSON 反序列化结果为空";
				return;
			}

			if (!Application.isPlaying)
			{
				ApplyEditedOffline(key, editedDto);
				return;
			}

			var applyResult = InvokeOrLog(m_tryApplyDtoMethod, m_serviceInstance, new object[] { key, editedDto }, $"写回存档 {key} 的运行时失败");
			if (applyResult is not bool applied || !applied)
			{
				m_editErrors[key] = applyResult is bool
					? "该键未注册写回回调或回调拒绝该数据（未写回、未落盘）"
					: "写回调用失败（详见 Console）";
				return;
			}

			m_editErrors.Remove(key);
			InvokeOrLog(m_markDirtyMethod, m_serviceInstance, new object[] { key }, $"标记存档 {key} 为脏失败");
			var saveResult = InvokeOrLog(m_saveSyncMethod, m_serviceInstance, new object[] { key, editedDto }, $"存档 {key} 同步写盘失败");
			SetKeyMessage(key, saveResult is bool saved && saved
				? "已写回运行时并落盘"
				: "已写回运行时，但同步落盘失败（保留脏标记，等待自动保存重试）");
			m_refreshPending = true;
		}

		/// <summary>
		/// 删除单键全部存档文件（二次确认）
		/// </summary>
		/// <param name="key">存档键。</param>
		private void DoDeleteKey(string key)
		{
			if (string.IsNullOrEmpty(m_rootPath)) return;
			if (!EditorUtility.DisplayDialog("删除存档", $"确定删除存档键 '{key}' 的全部文件（.data/.bak/.tmp/.corrupt）吗？", "删除", "取消")) return;

			var slotDir = GetSlotDirectory();
			var deleted = false;
			try
			{
				var dataPath = Path.Combine(slotDir, key + m_fileExt);
				var paths = new[] { dataPath, dataPath + m_backupSuffix, dataPath + m_tempSuffix, dataPath + m_corruptSuffix };
				for (var i = 0; i < paths.Length; i++)
				{
					if (!File.Exists(paths[i])) continue;
					File.Delete(paths[i]);
					deleted = true;
				}
			}
			catch (Exception e)
			{
				SetKeyMessage(key, $"删除存档失败：{e.Message}");
				m_refreshPending = true;
				return;
			}

			DoCloseEdit(key);
			m_loadStatuses.Remove(key);
			m_loadPayloadSizes.Remove(key);
			SetKeyMessage(key, deleted ? "已删除该键的存档文件" : "没有可删除的存档文件");
			m_refreshPending = true;
		}

		/// <summary>
		/// 模拟损坏：把主档最后一个字节取反，制造 CRC 校验失败（二次确认）
		/// </summary>
		/// <param name="key">存档键。</param>
		private void DoCorruptKey(string key)
		{
			if (string.IsNullOrEmpty(m_rootPath)) return;
			if (!EditorUtility.DisplayDialog("模拟损坏", $"把 '{key}{m_fileExt}' 的最后一个字节取反，制造 CRC 校验失败（用于测试 .bak 回退与 .corrupt 隔离）。继续？", "损坏", "取消")) return;

			var dataPath = Path.Combine(GetSlotDirectory(), key + m_fileExt);
			try
			{
				var bytes = File.ReadAllBytes(dataPath);
				if (bytes.Length == 0)
				{
					SetKeyMessage(key, "文件为空，无法模拟损坏");
					m_refreshPending = true;
					return;
				}

				bytes[bytes.Length - 1] ^= 0xFF;
				File.WriteAllBytes(dataPath, bytes);
				SetKeyMessage(key, "已损坏主档（可点击「校验读取」验证 .bak 回退）");
			}
			catch (Exception e)
			{
				SetKeyMessage(key, $"模拟损坏失败：{e.Message}");
			}

			m_refreshPending = true;
		}

		/// <summary>
		/// 恢复备份：用 .bak 覆盖主档（二次确认）
		/// </summary>
		/// <param name="key">存档键。</param>
		private void DoRestoreBackup(string key)
		{
			if (string.IsNullOrEmpty(m_rootPath)) return;
			if (!EditorUtility.DisplayDialog("恢复备份", $"确定用 '{key}{m_fileExt}{m_backupSuffix}' 覆盖主档吗？", "恢复", "取消")) return;

			var dataPath = Path.Combine(GetSlotDirectory(), key + m_fileExt);
			var backupPath = dataPath + m_backupSuffix;
			try
			{
				File.Copy(backupPath, dataPath, true);
				SetKeyMessage(key, "已用备份恢复主档");
			}
			catch (Exception e)
			{
				SetKeyMessage(key, $"恢复备份失败：{e.Message}");
			}

			m_refreshPending = true;
		}

		#endregion

		#region 辅助

		/// <summary>
		/// 调用 SaveService.TryBuildDto 构建数据快照
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="dto">成功时输出数据快照。</param>
		/// <returns>是否成功构建。</returns>
		private bool TryBuildDto(string key, out object dto)
		{
			dto = null;
			if (m_serviceInstance == null) return false;

			var args = new object[] { key, null };
			var result = InvokeOrLog(m_tryBuildDtoMethod, m_serviceInstance, args, $"读取存档 {key} 的数据快照失败");
			if (result is not bool ok || !ok) return false;

			dto = args[1];
			return dto != null;
		}

		/// <summary>
		/// 取得 SaveModule.Token（返回值是装箱的 CancellationToken；取不到返回 null）
		/// </summary>
		/// <returns>令牌对象。</returns>
		private object GetModuleToken()
		{
			if (m_tokenProperty == null || m_moduleInstance == null) return null;
			try
			{
				return m_tokenProperty.GetValue(m_moduleInstance);
			}
			catch (Exception)
			{
				return null;
			}
		}

		/// <summary>
		/// 反射调用返回 UniTask 的异步方法并 Forget（不阻塞 OnGUI）
		/// </summary>
		/// <param name="method">目标方法。</param>
		/// <param name="target">调用目标。</param>
		/// <param name="args">实参。</param>
		/// <param name="failMessage">失败日志前缀。</param>
		/// <returns>成功发起返回 true。</returns>
		private bool InvokeForget(MethodInfo method, object target, object[] args, string failMessage)
		{
			var result = InvokeOrLog(method, target, args, failMessage);
			if (result is UniTask task)
			{
				task.Forget();
				return true;
			}

			return false;
		}

		/// <summary>
		/// 设置单键操作结果消息
		/// </summary>
		/// <param name="key">存档键。</param>
		/// <param name="message">消息文本。</param>
		private void SetKeyMessage(string key, string message)
		{
			m_actionMessages[key] = message;
			if (!Application.isPlaying) Repaint();
		}

		/// <summary>
		/// 设置全局操作结果消息
		/// </summary>
		/// <param name="message">消息文本。</param>
		private void SetGlobalMessage(string message)
		{
			m_globalMessage = message;
			if (!Application.isPlaying) Repaint();
		}

		#endregion
	}
}
#endif

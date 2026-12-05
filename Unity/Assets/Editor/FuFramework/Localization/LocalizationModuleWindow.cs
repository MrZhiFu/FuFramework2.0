#if UNITY_EDITOR
using System;
using System.Reflection;
using System.Threading;
using UnityEditor;
using UnityEngine;
using FuMenuPriority   = FuFramework.Core.Editor.FuMenuPriority;
using DebugWindowBase  = FuFramework.Core.Editor.DebugWindowBase;
using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;

// ReSharper disable once CheckNamespace
namespace FuFramework.Localization.Editor
{
	/// <summary>
	/// 本地化调试面板。
	/// 仅在 Play 模式下可用，通过反射访问 Hotfix 中的 LocalizationModule。
	/// 临时验证入口（用户裁定）：设置界面语言切换 UI 后续项目再做，本面板仅用于验证 SetLanguageAsync 闭环。
	/// 功能：
	///     1. 展示当前语言与目标语种资源就绪状态（按 tag 查询下载量）。
	///     2. 各语种切换按钮（跳过“未指定”占位值）：经反射调用 SetLanguageAsync 异步切换（下载→重填→广播），切换期间按钮置灰。
	///     3. 最近一次切换结果提示（成功/失败/取消），切换后旧语言数据释放、全 UI 经事件重译。
	/// </summary>
	public sealed class LocalizationModuleWindow : DebugWindowBase
	{
		/// <summary>
		/// 打开调试面板
		/// </summary>
		[MenuItem("FuFramework/调试/本地化调试面板", false, FuMenuPriority.DEBUG_PANEL_LOCALIZATION)]
		public static void ShowWindow()
		{
			var window = GetWindow<LocalizationModuleWindow>("本地化调试");
			window.minSize = new Vector2(420, 480);
		}

		#region 基类配置

		/// <summary>
		/// 模块显示名（反射初始化失败提示用）
		/// </summary>
		protected override string ModuleDisplayName => "LocalizationModule";

		#endregion

		#region 私有字段

		/// <summary>
		/// 未指定语言枚举名（ELanguage.Unspecified，切换必失败，按钮渲染时跳过）
		/// </summary>
		private const string UNSPECIFIED_LANGUAGE_NAME = "Unspecified";

		/// <summary>
		/// 本地化模块类型（Hotfix 程序集）
		/// </summary>
		private System.Type m_moduleType;

		/// <summary>
		/// 本地化模块实例
		/// </summary>
		private object m_moduleInstance;

		/// <summary>
		/// 语言属性（模块 Language 属性，反射读当前语言）
		/// </summary>
		private PropertyInfo m_languageProperty;

		/// <summary>
		/// SetLanguageAsync 方法（反射调用异步切换）
		/// </summary>
		private MethodInfo m_setLanguageAsyncMethod;

		/// <summary>
		/// ELanguage 枚举类型（Hotfix 程序集，反射取值）
		/// </summary>
		private System.Type m_languageEnumType;

		/// <summary>
		/// 语种枚举值缓存（Enum.GetValues 排序后数组，索引即枚举值）
		/// </summary>
		private Array m_languageValues;

		/// <summary>
		/// 语种显示名缓存（枚举名，按钮文案）
		/// </summary>
		private string[] m_languageNames;

		/// <summary>
		/// 是否有切换正在进行（期间按钮置灰，OnRefresh 检测到任务结束后复位）
		/// </summary>
		private bool m_switching;

		/// <summary>
		/// 最近一次切换结果提示（空 = 无记录）
		/// </summary>
		private string m_lastResult = string.Empty;

		/// <summary>
		/// 最近一次结果是否成功（提示颜色用）
		/// </summary>
		private bool m_lastResultOk;

		#endregion

		/// <summary>
		/// 绘制主体：当前语言 + 切换按钮 + 结果提示
		/// </summary>
		protected override void DrawContent()
		{
			// 当前语言
			var currentLanguage = ReadCurrentLanguage();
			EditorGUILayout.LabelField("当前语言", currentLanguage, GUILayout.MinHeight(22f));

			// 切换进行中提示
			using (new EditorGUI.DisabledScope(m_switching))
			{
				EditorGUILayout.Space(6f);
				EditorGUILayout.LabelField("切换语言（SetLanguageAsync：下载→重填表→广播事件）", EditorStyles.boldLabel);

				// 语种按钮网格（4 列，跳过“未指定”占位值，避免点击后切换返回 false 卡灰）
				const int columns = 4;
				var visibleIndex = 0;
				for (var i = 0; i < m_languageNames.Length; i++)
				{
					if (IsUnspecifiedLanguage(i)) continue;

					if (visibleIndex % columns == 0) EditorGUILayout.BeginHorizontal();

					var isCurrent = m_languageNames[i] == currentLanguage;
					if (isCurrent)
					{
						// 当前语言按钮置灰（无操作意义）
						using (new EditorGUI.DisabledScope(true))
						{
							EditorGUILayout.LabelField(m_languageNames[i], GUI.skin.button, GUILayout.Height(24f));
						}
					}
					else if (GUILayout.Button(m_languageNames[i], GUILayout.Height(24f)))
					{
						StartSwitch(i);
					}

					visibleIndex++;
					if (visibleIndex % columns == 0) EditorGUILayout.EndHorizontal();
				}
				// 收尾：补齐最后一行未满的按钮行
				if (visibleIndex % columns != 0) EditorGUILayout.EndHorizontal();
			}

			EditorGUILayout.Space(8f);

			// 最近一次切换结果
			if (m_lastResult.Length > 0)
			{
				var style = new GUIStyle(EditorStyles.helpBox) { normal = { textColor = m_lastResultOk ? new Color(0.4f, 0.8f, 0.4f) : new Color(0.9f, 0.4f, 0.4f) } };
				EditorGUILayout.LabelField(m_lastResult, style, GUILayout.MinHeight(30f));
			}
		}

		/// <summary>
		/// 发起一次异步切换（反射调 SetLanguageAsync，Forget 不阻塞 GUI，完成后由 OnRefresh 更新结果与置灰状态）
		/// </summary>
		private void StartSwitch(int languageIndex)
		{
			if (m_switching || m_setLanguageAsyncMethod == null || m_moduleInstance == null) return;
			// 未指定占位值切换必失败，直接忽略（按钮已不渲染，此处兜底防御）
			if (IsUnspecifiedLanguage(languageIndex)) return;

			var languageValue = m_languageValues.GetValue(languageIndex);
			m_switching   = true;
			m_lastResult  = $"正在切换到 {m_languageNames[languageIndex]} ...（必要时下载语种资源）";
			m_lastResultOk = true;
			try
			{
				var task = m_setLanguageAsyncMethod.Invoke(m_moduleInstance, new[] { languageValue, CancellationToken.None });
				var taskType = task.GetType();
				// Preserve 后状态与结果可多次读取：Forget 消费一次，OnRefresh 仍能轮询 Status（避免源被回收）
				var preserveMethod = taskType.GetMethod("Preserve", BindingFlags.Public | BindingFlags.Instance);
				if (preserveMethod != null) task = preserveMethod.Invoke(task, null);
				// Hotfix 程序集为热更域（Editor 静态引用不到其类型），Forget 扩展按类型实例所在程序集定位。
				// Forget<T>(this UniTask<T>) 是泛型方法定义，binder 对泛型定义不自动实例化——
				// 须先取泛型定义再 MakeGenericMethod(闭包泛型参数) 后调用（.NET 反射标准行为）
				var extensionsType = taskType.Assembly.GetType("Cysharp.Threading.Tasks.UniTaskExtensions");
				System.Reflection.MethodInfo forgetDefinition = null;
				if (extensionsType != null)
				{
					var candidates = extensionsType.GetMethods(BindingFlags.Public | BindingFlags.Static);
					foreach (var candidate in candidates)
					{
						if (candidate.Name != "Forget" || !candidate.IsGenericMethodDefinition) continue;
						var parameterType = candidate.GetParameters()[0].ParameterType;
						if (parameterType.Name.StartsWith("UniTask`", StringComparison.Ordinal))
						{
							forgetDefinition = candidate;
							break;
						}
					}
				}
				if (forgetDefinition == null)
				{
					m_lastResult  = $"切换调用失败：Forget 扩展未找到（{taskType.Name}）";
					m_lastResultOk = false;
					m_switching    = false;
					return;
				}

				var forgetMethod = forgetDefinition.MakeGenericMethod(taskType.GetGenericArguments());
				forgetMethod.Invoke(null, new[] { task });
				m_pendingLanguageIndex = languageIndex;
				m_pendingTask          = task;
			}
			catch (Exception e)
			{
				m_lastResult  = $"切换调用异常：{e.Message}";
				m_lastResultOk = false;
				m_switching    = false;
			}
		}

		/// <summary>
		/// 待感知完成的切换目标索引（-1 = 无）；完成判定 = 在途任务结束
		/// </summary>
		private int m_pendingLanguageIndex = -1;

		/// <summary>
		/// 在途切换任务（Preserve 后缓存；Forget 已消费，OnRefresh 轮询其 Status 并读取 bool 结果）
		/// </summary>
		private object m_pendingTask;

		/// <summary>
		/// 自动刷新节拍：任务结束后按 SetLanguageAsync 的 bool 结果复位置灰并提示（成功/失败/取消）
		/// </summary>
		protected override void OnRefresh()
		{
			if (m_pendingLanguageIndex < 0) return;
			if (!TryReadPendingTaskResult(out var success, out var error)) return;

			var target = m_languageNames[m_pendingLanguageIndex];
			if (success)
			{
				m_lastResult  = $"切换到 {target} 成功（表已重填，全 UI 已重译）";
				m_lastResultOk = true;
			}
			else
			{
				m_lastResult  = error.Length > 0
					? $"切换到 {target} 失败：{error}"
					: $"切换到 {target} 失败（下载失败或语言未就绪），可重试";
				m_lastResultOk = false;
			}

			m_switching            = false;
			m_pendingLanguageIndex = -1;
			m_pendingTask          = null;
		}

		/// <summary>
		/// 读取在途切换任务的完成结果（Preserve 保证 Forget 消费后仍可读取）
		/// </summary>
		/// <param name="success">SetLanguageAsync 的 bool 结果</param>
		/// <param name="error">异常信息（无异常为空字符串）</param>
		/// <returns>任务已结束返回 true（未结束或不可读返回 false）</returns>
		private bool TryReadPendingTaskResult(out bool success, out string error)
		{
			success = false;
			error   = string.Empty;
			if (m_pendingTask == null) return false;

			var taskType = m_pendingTask.GetType();
			var statusProperty = taskType.GetProperty("Status");
			if (statusProperty == null) return false;

			var status = statusProperty.GetValue(m_pendingTask)?.ToString();
			if (status != "Succeeded" && status != "Faulted" && status != "Canceled") return false;

			try
			{
				var awaiter = taskType.GetMethod("GetAwaiter")?.Invoke(m_pendingTask, null);
				if (awaiter != null)
				{
					var result = awaiter.GetType().GetMethod("GetResult")?.Invoke(awaiter, null);
					success = result is bool value && value;
				}
			}
			catch (TargetInvocationException e)
			{
				// 任务异常/取消：取内层异常消息提示（Forget 已消费，Preserve 缓存可重复读取）
				error = e.InnerException?.Message ?? e.Message;
			}
			return true;
		}

		/// <summary>
		/// 是否为“未指定”占位语种（渲染时跳过、不允许切换）
		/// </summary>
		/// <param name="languageIndex">语种数组索引</param>
		/// <returns>是未指定返回 true</returns>
		private bool IsUnspecifiedLanguage(int languageIndex)
		{
			return m_languageNames != null
				&& languageIndex >= 0
				&& languageIndex < m_languageNames.Length
				&& m_languageNames[languageIndex] == UNSPECIFIED_LANGUAGE_NAME;
		}

		/// <summary>
		/// 反射读当前语言（Instance.Language 的枚举名）
		/// </summary>
		/// <returns>当前语言枚举名；反射不可用时返回占位</returns>
		private string ReadCurrentLanguage()
		{
			if (m_languageProperty == null || m_moduleInstance == null) return "<不可用>";
			var value = m_languageProperty.GetValue(m_moduleInstance);
			return value?.ToString() ?? "<不可用>";
		}

		/// <summary>
		/// 确保反射缓存已初始化
		/// </summary>
		/// <returns>初始化成功返回 true</returns>
		protected override bool EnsureReflection()
		{
			// 短路与最终判定共用 IsReflectionReady：避免实例已取到、成员缺失时被误判为初始化成功。
			if (IsReflectionReady()) return true;

			m_moduleType = HotfixReflection.LocalizationModule;
			if (m_moduleType == null) return false;

			m_moduleInstance = HotfixReflection.GetModuleInstance(m_moduleType);
			if (m_moduleInstance == null) return false;

			m_languageProperty      = m_moduleType.GetProperty("Language", BindingFlags.Public | BindingFlags.Instance);
			m_setLanguageAsyncMethod = m_moduleType.GetMethod("SetLanguageAsync", BindingFlags.Public | BindingFlags.Instance);
			var languagePropertyType = m_languageProperty?.PropertyType;
			if (languagePropertyType == null || !languagePropertyType.IsEnum) return false;

			m_languageEnumType = languagePropertyType;
			m_languageValues   = Enum.GetValues(m_languageEnumType);
			m_languageNames    = Enum.GetNames(m_languageEnumType);

			return IsReflectionReady();
		}

		/// <summary>
		/// 反射是否就绪：当前语言读取、语种按钮与切换调用所需的实例/成员全部找到。
		/// </summary>
		/// <returns>全部就绪返回 true</returns>
		private bool IsReflectionReady()
		{
			return m_moduleInstance != null
				&& m_languageProperty != null
				&& m_setLanguageAsyncMethod != null
				&& m_languageEnumType != null
				&& m_languageValues is { Length: > 0 }
				&& m_languageNames is { Length: > 0 };
		}

		/// <summary>
		/// 重置反射缓存（停止运行时调用，避免持有失效的热更实例）
		/// </summary>
		protected override void ResetReflection()
		{
			m_moduleType            = null;
			m_moduleInstance        = null;
			m_languageProperty      = null;
			m_setLanguageAsyncMethod = null;
			m_languageEnumType      = null;
			m_languageValues        = null;
			m_languageNames         = null;
			m_switching             = false;
			m_pendingLanguageIndex  = -1;
			m_pendingTask           = null;
			m_lastResult            = string.Empty;
		}
	}
}
#endif

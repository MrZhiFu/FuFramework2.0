#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FuMenuPriority  = FuFramework.Core.Editor.FuMenuPriority;
using DebugWindowBase = FuFramework.Core.Editor.DebugWindowBase;

// ReSharper disable once CheckNamespace
namespace FuFramework.Web.Editor
{
	/// <summary>
	/// Web 模块调试面板
	/// 仅在 Play 模式下可用，通过反射访问 Hotfix 中的 WebModule 调试埋点。
	/// 功能：
	///     1. 模块概览：累计计数（发起/成功/失败/超时/取消）、收发字节与速率、并发占用，超时/并发上限实时调整。
	///     2. 实时请求：展示当前等待/发送中的 JSON 与 Pb 请求，支持按 URL 过滤，调用方已取消的滞留请求红色告警。
	///     3. 最近请求记录：环形保留最近 200 条终结摘要，可按结果类型与关键字过滤；每行可复制 URL，含请求体/响应体的记录可展开查看/复制。
	///     4. 操作：重置统计/清空记录、清空等待并取消在途请求（急救，需二次确认）。
	///     5. 手动测试请求：输入 URL、GET/POST(JSON)/POST(Pb) 三态切换（POST 可填 JSON 请求体；Pb 模式由 URL 末段反推消息类型，响应解包为 JSON）直接发请求，展示响应/错误，并自动进入最近请求记录。
	/// </summary>
	public partial class WebModuleWindow : DebugWindowBase
	{
		/// <summary>
		/// 打开调试面板
		/// </summary>
		[MenuItem("FuFramework/调试/Web模块调试面板", false, FuMenuPriority.DEBUG_PANEL_WEB)]
		public static void ShowWindow()
		{
			var window = GetWindow<WebModuleWindow>("Web模块调试");
			window.minSize = new Vector2(900, 600);

			// 初始位置居中显示
			const float width  = 1100f;
			const float height = 700f;
			var         x      = (Screen.currentResolution.width  - width)  / 2f;
			var         y      = (Screen.currentResolution.height - height) / 2f;
			window.position = new Rect(x, y, width, height);
		}

		#region 私有字段

		/// <summary>
		/// 最近记录结果类型过滤（依次为 成功/超时/失败/取消）
		/// </summary>
		private readonly bool[] m_resultFilters = { true, true, true, true };

		/// <summary>
		/// 超时输入框内容（秒）
		/// </summary>
		private string m_timeoutText = "5";

		/// <summary>
		/// 并发上限输入框内容
		/// </summary>
		private string m_maxConnText = "8";

		/// <summary>
		/// 手动测试请求方法（0 GET / 1 POST）
		/// </summary>
		private int m_manualMethod;

		/// <summary>
		/// 手动测试请求 URL
		/// </summary>
		private string m_manualUrl = "";

		/// <summary>
		/// 手动测试请求的 POST JSON 请求体
		/// </summary>
		private string m_manualBody = "";

		/// <summary>
		/// 实时请求折叠状态缓存（以请求数据对象为键）
		/// </summary>
		private readonly Dictionary<object, bool> m_liveFoldoutStates = new();

		/// <summary>
		/// 最近记录 POST 行的折叠状态缓存（以记录唯一键为键）
		/// </summary>
		private readonly Dictionary<string, bool> m_logFoldoutStates = new();

		/// <summary>
		/// 上一帧统计数据（用于计算速率）
		/// </summary>
		private WebModuleDebugStat m_lastStat;

		#endregion

		#region 基类钩子实现

		/// <summary>
		/// 模块显示名（反射初始化失败提示中展示）
		/// </summary>
		protected override string ModuleDisplayName => "WebModule";

		/// <summary>
		/// 无全局展开/折叠需求（实时/记录区的折叠状态各自管理）
		/// </summary>
		protected override bool HasExpandCollapse => false;

		/// <summary>
		/// 工具栏搜索框宽度（URL 较长，加宽过滤输入）
		/// </summary>
		protected override int SearchFieldWidth => 200;

		/// <summary>
		/// 面板启用：开启模块调试记录开关
		/// </summary>
		protected override void OnPanelEnabled()
		{
			ApplyDebugRecording(true);
		}

		/// <summary>
		/// 面板禁用：关闭模块调试记录开关
		/// </summary>
		protected override void OnPanelDisabled()
		{
			ApplyDebugRecording(false);
		}

		/// <summary>
		/// 刷新动作：拉取调试快照与实时/记录列表（每节拍一次快照，
		/// 同帧 Layout 与 Repaint 两个 GUI 事件复用同一份数据，保证布局序列一致）
		/// </summary>
		protected override void OnRefresh()
		{
			// 录制开关补应用：面板开着进 Play（或域重载）时 OnEnable 早于 Hotfix 加载，OnPanelEnabled 里的
			// ApplyDebugRecording(true) 会因模块实例未就绪而静默跳过，之后再无人开启——面板"正常显示但永不录制"
			//（与 NetworkModuleWindow 审查 I-2 同款修复）。SetDebugRecording 幂等（重复开启不清历史），每节拍调用无害
			ApplyDebugRecording(true);

			m_debugInfo = GetDebugSnapshot();
			m_liveInfos = FetchAllLiveInfos();
			m_logInfos  = FetchAllLogInfos();
		}

		#endregion

		#region 嵌套类型

		/// <summary>
		/// 用于速率计算的上一帧统计快照
		/// </summary>
		private readonly struct WebModuleDebugStat
		{
			/// <summary>
			/// 采样时间（EditorApplication.timeSinceStartup）
			/// </summary>
			public double Time { get; }

			/// <summary>
			/// 上一帧累计发起数
			/// </summary>
			public int SubmitCount { get; }

			/// <summary>
			/// 上一帧累计发送字节
			/// </summary>
			public long SentBytes { get; }

			/// <summary>
			/// 上一帧累计接收字节
			/// </summary>
			public long RecvBytes { get; }

			/// <summary>
			/// 初始化统计快照
			/// </summary>
			/// <param name="time">采样时间</param>
			/// <param name="submitCount">累计发起数</param>
			/// <param name="sentBytes">累计发送字节</param>
			/// <param name="recvBytes">累计接收字节</param>
			public WebModuleDebugStat(double time, int submitCount, long sentBytes, long recvBytes)
			{
				Time        = time;
				SubmitCount = submitCount;
				SentBytes   = sentBytes;
				RecvBytes   = recvBytes;
			}
		}

		#endregion
	}
}
#endif

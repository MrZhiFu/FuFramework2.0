#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using FuMenuPriority  = FuFramework.Core.Editor.FuMenuPriority;
using DebugWindowBase = FuFramework.Core.Editor.DebugWindowBase;

// ReSharper disable once CheckNamespace
namespace FuFramework.Network.Editor
{
	/// <summary>
	/// 网络调试面板：实时查看 TCP 链路的请求/响应/推送/心跳收发历史，支撑联调排错。
	/// 功能：虚拟化消息列表（页签筛选/搜索/消息号忽略）+ 底部操作条（JSON 折叠视图 / Hex 视图 /
	/// JSON 重发 / 忽略消息号）+ 工具栏（触发断线 / 暂停 / 清空 / 连接状态指示）。
	/// 数据源为 Hotfix 侧 NetworkDebug 静态采集器（#if UNITY_EDITOR 不进包），经 HotfixReflection 反射访问；
	/// 面板打开即录制、关闭即停。HTTP 链路不在此面板——Web 模块调试面板已完整覆盖。
	/// 本文件为分部类主体（基类配置/页签/常量/字段/面板开闭/记录读取/数据刷新/忽略列表持久化）；
	/// 反射缓存见 NetworkModuleWindow.Reflection.cs，绘制区块见 NetworkModuleWindow.Draw.cs。
	/// </summary>
	public sealed partial class NetworkModuleWindow : DebugWindowBase
	{
		#region 基类配置

		/// <summary>
		/// 模块显示名（反射初始化失败提示用）
		/// </summary>
		protected override string ModuleDisplayName => "NetworkDebug";

		/// <summary>
		/// 自动刷新间隔 100ms（对齐参考工具 10FPS，兼顾实时性与重绘开销）
		/// </summary>
		protected override float RefreshInterval => 0.1f;

		/// <summary>
		/// 无展开/折叠需求
		/// </summary>
		protected override bool HasExpandCollapse => false;

		/// <summary>
		/// 打开调试面板
		/// </summary>
		[MenuItem("FuFramework/调试/网络调试面板", false, FuMenuPriority.DEBUG_PANEL_NETWORK)]
		public static void ShowWindow()
		{
			var window = GetWindow<NetworkModuleWindow>("网络调试面板");
			window.minSize = new Vector2(800, 600);

			// 初始位置居中显示
			const float width  = 1100f;
			const float height = 720f;
			var x = (Screen.currentResolution.width  - width)  / 2f;
			var y = (Screen.currentResolution.height - height) / 2f;
			window.position = new Rect(x, y, width, height);
		}

		#endregion

		#region 私有类型

		/// <summary>
		/// 列表筛选页签。
		/// </summary>
		private enum ETab
		{
			/// <summary>全部消息</summary>
			All,

			/// <summary>仅请求</summary>
			Request,

			/// <summary>仅响应</summary>
			Response,

			/// <summary>仅推送</summary>
			Notify,

			/// <summary>仅心跳（双实现心跳通知，如校时）</summary>
			HeartBeat,

			/// <summary>仅异常（超时/取消）</summary>
			Error,
		}

		#endregion

		#region 常量

		/// <summary>
		/// 列表行高（固定，虚拟化绘制按行号推算位置）。
		/// </summary>
		private const float ROW_HEIGHT = 25f;

		/// <summary>
		/// 忽略消息号列表的 EditorPrefs 键（逗号分隔存储）。
		/// </summary>
		private const string IGNORED_MESSAGES_KEY = "NetworkDebug_IgnoredMessages";

		/// <summary>
		/// 表头文字（前 8 列；第 9 列"备注"自适应宽度）。
		/// </summary>
		private static readonly string[] sr_headerLabels = { "序号", "时刻", "类型", "消息名", "UniqueId", "状态", "耗时", "大小" };

		/// <summary>
		/// 前 8 列列宽（表头与数据行共用；第 9 列备注自适应）。
		/// </summary>
		private static readonly float[] sr_columnWidths = { 100f, 125f, 85f, 250f, 110f, 105f, 100f, 100f };

		// 消息类型颜色（对齐参考工具；心跳绿色单独一类）
		private static readonly Color sr_requestTextColor = new(0xEE / 255f, 0x40 / 255f, 0x00 / 255f, 1f); // 请求：橙红
		private static readonly Color sr_responseTextColor = new(0xB3 / 255f, 0xEE / 255f, 0x3A / 255f, 1f); // 响应：黄绿
		private static readonly Color sr_notifyTextColor = new(0xF7 / 255f, 0x09 / 255f, 0xC7 / 255f, 1f); // 推送：粉红
		private static readonly Color sr_heartBeatTextColor = new(0x32 / 255f, 0xCD / 255f, 0x32 / 255f, 1f); // 心跳：LimeGreen
		private static readonly Color sr_errorStatusColor = new(1f, 0.35f, 0.35f, 1f);                     // 异常状态：红
		private static readonly Color sr_selectedRowColor = new(0.25f, 0.35f, 0.5f, 0.5f);                 // 选中行：半透明蓝
		private static readonly Color sr_connectionOkColor = new(0.3f, 0.85f, 0.4f, 1f);                   // 连接状态：绿

		#endregion

		#region 私有字段

		/// <summary>
		/// 当前页签。
		/// </summary>
		private ETab m_currentTab;

		/// <summary>
		/// 选中的记录序号（以 Seq 定位，列表滚动后保持稳定；-1=未选中）。
		/// </summary>
		private long m_selectedSeq = -1;

		/// <summary>
		/// 快照缓存（每次刷新整表拉取）。
		/// </summary>
		private object[] m_cachedRecords = Array.Empty<object>();

		/// <summary>
		/// 过滤后的显示列表（Tab+搜索+忽略 三重过滤产物，虚拟化绘制的数据源）。
		/// </summary>
		private List<object> m_displayRecords = new();

		/// <summary>
		/// 忽略的消息号集合（仅影响显示，不影响采集）。
		/// </summary>
		private readonly HashSet<int> m_ignoredMessageIds = new();

		/// <summary>
		/// 列表滚动位置（手工管理——虚拟化绘制需按滚动量推算可见行）。
		/// </summary>
		private Vector2 m_listScroll;

		/// <summary>
		/// GUI 样式（懒初始化，避免每帧构造）。行样式每行绘制前按消息类型改写 textColor（显式定色，不与主题叠加）。
		/// 注意：GUIStyle 会被 EditorWindow 序列化持久化——不加 [NonSerialized] 的话，样式在首次创建后被钉死，
		/// 后续改样式代码永远不生效（跨 domain reload 甚至跨编辑器重启都恢复旧值）。
		/// </summary>
		[NonSerialized] private GUIStyle m_rowStyle;

		/// <summary>
		/// 表头样式（固定浅灰白，不随消息类型变色）。
		/// </summary>
		[NonSerialized] private GUIStyle m_headerStyle;

		/// <summary>
		/// 底部操作条的选中摘要样式（按钮同源：垂直居中 + 颜色随选中消息类型）。
		/// </summary>
		[NonSerialized] private GUIStyle m_selectedSummaryStyle;

		/// <summary>
		/// 各页签的消息计数（与页签枚举值一一对应，每次刷新随快照重算）。
		/// </summary>
		private readonly int[] m_tabCounts = new int[(int)ETab.Error + 1];

		/// <summary>
		/// 录制开关是否已成功应用（OnEnable 失败时由刷新补应用一次，防"面板开着却永不录制"）。
		/// </summary>
		private bool m_enabledApplied;

		/// <summary>
		/// 工具栏连接状态指示样式（颜色随状态改写）。
		/// </summary>
		[NonSerialized] private GUIStyle m_connectionStyle;

		/// <summary>
		/// 数据行文本容器（虚拟化绘制每行复用，避免每帧每行分配数组）。
		/// </summary>
		[NonSerialized] private string[] m_rowCells;

		#endregion

		#region 面板开闭（录制开关接线）

		/// <summary>
		/// 面板启用：开启 Hotfix 侧录制（面板打开才录制、关闭即停，收敛运行时开销）
		/// </summary>
		protected override void OnPanelEnabled()
		{
			LoadIgnoredMessages();
			m_enabledApplied = false;
			SetDebugEnabled(true);
		}

		/// <summary>
		/// 面板禁用：关闭 Hotfix 侧录制
		/// </summary>
		protected override void OnPanelDisabled()
		{
			SetDebugEnabled(false);
			m_enabledApplied = false;
		}

		/// <summary>
		/// 反射设置录制开关（反射未就绪时静默跳过——OnEnable 早于首次 OnGUI，此处先尝试初始化）
		/// </summary>
		private void SetDebugEnabled(bool enabled)
		{
			if (m_setEnabledMethod == null && !EnsureReflection()) return;
			InvokeOrLog(m_setEnabledMethod, null, new object[] { enabled }, "设置网络调试录制开关失败");
		}

		#endregion

		#region 记录读取辅助（装箱实例的属性反射读取）

		/// <summary>读取记录序号</summary>
		private long RecSeq(object record) => (long)(m_recSeqProperty?.GetValue(record) ?? 0L);

		/// <summary>读取记录类型（Kind 枚举转字符串）</summary>
		private string RecKind(object record) => m_recKindProperty?.GetValue(record)?.ToString() ?? "";

		/// <summary>读取记录时刻</summary>
		private DateTime RecTime(object record) => (DateTime)(m_recTimeUtcProperty?.GetValue(record) ?? DateTime.MinValue);

		/// <summary>读取消息唯一号</summary>
		private int RecUniqueId(object record) => (int)(m_recUniqueIdProperty?.GetValue(record) ?? 0);

		/// <summary>读取消息 ID</summary>
		private int RecMessageId(object record) => (int)(m_recMessageIdProperty?.GetValue(record) ?? 0);

		/// <summary>读取消息类型名</summary>
		private string RecMessageName(object record) => m_recMessageNameProperty?.GetValue(record) as string ?? "";

		/// <summary>读取状态（Status 枚举转字符串）</summary>
		private string RecStatus(object record) => m_recStatusProperty?.GetValue(record)?.ToString() ?? "";

		/// <summary>读取耗时（毫秒）</summary>
		private long RecElapsedMs(object record) => (long)(m_recElapsedMsProperty?.GetValue(record) ?? 0L);

		/// <summary>读取包体大小</summary>
		private int RecBodySize(object record) => (int)(m_recBodySizeProperty?.GetValue(record) ?? 0);

		/// <summary>读取包体字节</summary>
		private byte[] RecBodyBytes(object record) => m_recBodyBytesProperty?.GetValue(record) as byte[];

		/// <summary>读取包体截断标记</summary>
		private bool RecBodyTruncated(object record) => (bool)(m_recBodyTruncatedProperty?.GetValue(record) ?? false);

		/// <summary>读取 JSON 快照</summary>
		private string RecJson(object record) => m_recJsonSnapshotProperty?.GetValue(record) as string ?? "";

		/// <summary>
		/// 是否异常记录（超时/取消）
		/// </summary>
		private static bool IsErrorStatus(string status) => status is "Timeout" or "Canceled" or "Error";

		#endregion

		#region 数据刷新与过滤

		/// <summary>
		/// 刷新动作：拉取快照缓存并重建过滤显示列表
		/// </summary>
		protected override void OnRefresh()
		{
			// 录制开关补应用：OnEnable 时 Hotfix 可能尚未加载（Play 启动窗口期），EnsureReflection 失败会静默跳过——
			// 反射就绪后的首次刷新补开一次，否则面板"正常显示但永不录制"（审查 I-2）
			if (!m_enabledApplied && Application.isPlaying && EnsureReflection())
			{
				m_enabledApplied = true;
				InvokeOrLog(m_setEnabledMethod, null, new object[] { true }, "补开网络调试录制失败");
			}

			if (m_getSnapshotMethod == null) return;

			m_cachedRecords = InvokeOrLog(m_getSnapshotMethod, null, null, "拉取网络调试快照失败") as object[] ?? Array.Empty<object>();
			CountTabRecords();
			RebuildDisplayRecords();
		}

		/// <summary>
		/// 统计各页签的消息计数（页签按钮上的数字；一次遍历产出全部计数）
		/// </summary>
		private void CountTabRecords()
		{
			Array.Clear(m_tabCounts, 0, m_tabCounts.Length);
			foreach (var record in m_cachedRecords)
			{
				if (record == null) continue;

				m_tabCounts[(int)ETab.All]++;
				switch (RecKind(record))
				{
					case "Request":   m_tabCounts[(int)ETab.Request]++;   break;
					case "Response":  m_tabCounts[(int)ETab.Response]++;  break;
					case "Notify":    m_tabCounts[(int)ETab.Notify]++;    break;
					case "HeartBeat": m_tabCounts[(int)ETab.HeartBeat]++; break;
				}

				if (IsErrorStatus(RecStatus(record))) m_tabCounts[(int)ETab.Error]++;
			}
		}

		/// <summary>
		/// 重建过滤显示列表（Tab + 搜索 + 忽略 三重过滤，保持快照的从新到旧顺序）
		/// </summary>
		private void RebuildDisplayRecords()
		{
			m_displayRecords.Clear();

			var search = m_searchFilter;
			var hasSearch = !string.IsNullOrEmpty(search);

			foreach (var record in m_cachedRecords)
			{
				if (record == null) continue;

				var kind  = RecKind(record);
				var status = RecStatus(record);

				// 页签过滤
				switch (m_currentTab)
				{
					case ETab.Request:   if (kind != "Request") continue;   break;
					case ETab.Response:  if (kind != "Response") continue;  break;
					case ETab.Notify:    if (kind != "Notify") continue;    break;
					case ETab.HeartBeat: if (kind != "HeartBeat") continue; break;
					case ETab.Error:     if (!IsErrorStatus(status)) continue; break;
				}

				// 忽略过滤（仅影响显示）
				if (m_ignoredMessageIds.Contains(RecMessageId(record))) continue;

				// 搜索过滤：消息名 / 消息号 / UniqueId 任一包含即命中（忽略大小写）
				if (hasSearch)
				{
					var messageIdStr = RecMessageId(record).ToString();
					var uniqueIdStr  = RecUniqueId(record).ToString();
					if (!RecMessageName(record).Contains(search, StringComparison.OrdinalIgnoreCase)
						&& !messageIdStr.Contains(search, StringComparison.Ordinal)
						&& !uniqueIdStr.Contains(search, StringComparison.Ordinal))
					{
						continue;
					}
				}

				m_displayRecords.Add(record);
			}
		}

		#endregion

		#region 忽略列表持久化

		/// <summary>
		/// 从 EditorPrefs 读出忽略消息号列表
		/// </summary>
		private void LoadIgnoredMessages()
		{
			m_ignoredMessageIds.Clear();
			var raw = EditorPrefs.GetString(IGNORED_MESSAGES_KEY, string.Empty);
			if (string.IsNullOrEmpty(raw)) return;

			foreach (var part in raw.Split(','))
			{
				if (int.TryParse(part, out var id)) m_ignoredMessageIds.Add(id);
			}
		}

		/// <summary>
		/// 把忽略消息号列表写入 EditorPrefs（逗号分隔）
		/// </summary>
		private void SaveIgnoredMessages()
		{
			var sb = new StringBuilder();
			foreach (var id in m_ignoredMessageIds)
			{
				if (sb.Length > 0) sb.Append(',');
				sb.Append(id);
			}

			EditorPrefs.SetString(IGNORED_MESSAGES_KEY, sb.ToString());
		}

		#endregion
	}
}
#endif

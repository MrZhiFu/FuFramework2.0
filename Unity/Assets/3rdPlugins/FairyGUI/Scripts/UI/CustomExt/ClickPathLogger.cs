#if UNITY_EDITOR
using UnityEngine;

namespace FairyGUI
{
    /// <summary>
    /// 点击路径日志（仅编辑器）：把点击命中的节点沿父链拼成「父.子.孙」形式打印到 Console，
    /// 方便开发时确认点中了哪个节点，并按节点名到 FairyGUI 工程的 XML 里定位。
    /// 本文件属于 FairyGUI 引擎程序集，无法引用项目日志服务（依赖方向相反），
    /// 故直接使用 UnityEngine.Debug，与引擎源码其余日志保持一致；整文件受 UNITY_EDITOR 裁剪，正式包零开销。
    /// </summary>
    internal static class ClickPathLogger
    {
        /// <summary>
        /// 打印一次点击命中的对象路径。
        /// gOwner 为空（命中非 GObject 的显示对象）时不打印。
        /// </summary>
        /// <param name="clickTarget">ClickTest 判定命中的显示对象。</param>
        public static void Log(DisplayObject clickTarget)
        {
            var obj = clickTarget != null ? clickTarget.gOwner : null;
            if (obj == null) return;

            var path   = obj.name ?? string.Empty;
            var parent = obj.parent;
            while (parent != null)
            {
                path   = (parent.name ?? string.Empty) + "." + path;
                parent = parent.parent;
            }

            Debug.LogWarning("点击对象路径：" + path);
        }
    }
}
#endif

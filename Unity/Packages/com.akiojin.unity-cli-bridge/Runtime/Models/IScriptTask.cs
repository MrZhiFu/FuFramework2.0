using System.Threading.Tasks;

namespace UnityCliBridge.Models
{
    /// <summary>
    /// 跨帧脚本执行上下文契约。Editor 与真机探针共用同一类型，探针代码两端同型；
    /// 两侧各自提供实现（Editor: ScriptTaskContext + EditorFrameScheduler；真机: DeviceScriptTaskContext + MonoBehaviour 帧驱动）。
    /// </summary>
    public interface IScriptTask
    {
        Task NextFrame();
        Task DelayFrames(int n);
        Task DelaySeconds(double seconds);
        bool IsCancelled { get; }
        int Frame { get; }
    }
}

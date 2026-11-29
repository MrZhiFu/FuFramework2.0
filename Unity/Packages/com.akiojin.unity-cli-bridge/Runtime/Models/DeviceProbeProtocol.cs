namespace UnityCliBridge.Models
{
    /// <summary>设备探针协议常量。PC 侧（UnityCliBridge.Editor）与设备侧（热更域 Game.Runtime）共用同一事实源。</summary>
    public static class DeviceProbeProtocol
    {
        /// <summary>回环地址：设备侧监听绑定地址，也是 PC 侧（经 adb forward）默认连接地址。仅本机可达，设备外网络不可直达。</summary>
        public const string LoopbackHost = "127.0.0.1";

        /// <summary>监听端口。独立于 Bridge 端口段（6400-6499）、网关 23001、GM 8280。</summary>
        public const int ListenPort = 6500;

        /// <summary>帧头长度：4 字节大端长度前缀（与 Editor Bridge 帧协议一致）。</summary>
        public const int FrameHeaderSize = 4;

        /// <summary>单帧字节上限（防异常长度前缀分配）。</summary>
        public const int MaxFrameBytes = 8 * 1024 * 1024;

        /// <summary>探针程序集名前缀（PC 侧编译时拼接请求 GUID，保证与 6 个热更程序集不同名）。</summary>
        public const string AssemblyNamePrefix = "DeviceProbe_";

        /// <summary>默认执行超时毫秒（设备侧 CTS 与 PC 侧总闸同值起算）。</summary>
        public const int DefaultTimeoutMs = 30000;

        /// <summary>日志捕获默认上限。</summary>
        public const int DefaultLogLimit = 500;
    }
}

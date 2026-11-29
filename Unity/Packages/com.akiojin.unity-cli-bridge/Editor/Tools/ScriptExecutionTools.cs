using Newtonsoft.Json.Linq;
using UnityCliBridge.Handlers;

namespace UnityCliBridge.Tools
{
    /// <summary>
    /// 把脚本执行能力暴露成 bridge 侧自定义工具。
    /// unity-cli 连上编辑器后会向 bridge 要工具清单，因此这里注册的名字可以直接
    /// 用 <c>unity-cli raw &lt;名字&gt;</c> 调用，不需要定制 CLI 二进制。
    /// 自定义工具必须是同步方法（bridge 会拒绝返回 Task 的方法）。
    /// </summary>
    public static class ScriptExecutionTools
    {
        /// <summary>
        /// 在编辑器进程内编译并执行 C# 探针。
        /// </summary>
        /// <param name="code">探针源码，需包含一个公开静态无参方法作为入口</param>
        /// <param name="class_name">入口类型全名，省略则自动探测</param>
        /// <param name="method_name">入口方法名，省略则自动探测</param>
        /// <param name="capture_logs">是否捕获执行期间的日志</param>
        /// <param name="timeout_ms">超时毫秒，0 表示用默认值</param>
        /// <returns>与 script_execute 同构的结果对象</returns>
        [UnityCliTool("script_execute", Description = "在编辑器进程内编译并执行 C# 探针（同步入口）")]
        public static object ScriptExecute(
            string code,
            string class_name = null,
            string method_name = null,
            bool capture_logs = true,
            int timeout_ms = 0)
        {
            var parameters = new JObject { ["code"] = code };
            if (class_name != null) parameters["class_name"] = class_name;
            if (method_name != null) parameters["method_name"] = method_name;
            parameters["capture_logs"] = capture_logs;
            if (timeout_ms > 0) parameters["timeout_ms"] = timeout_ms;
            return ScriptExecutionHandler.Execute(parameters);
        }

        /// <summary>
        /// 把 C# 探针编译成 DLL 后投递到设备执行。
        /// </summary>
        /// <param name="code">探针源码，需包含一个公开静态无参方法作为入口</param>
        /// <param name="class_name">入口类型全名，省略则自动探测</param>
        /// <param name="method_name">入口方法名，省略则自动探测</param>
        /// <param name="capture_logs">是否捕获执行期间的日志</param>
        /// <param name="timeout_ms">超时毫秒，0 表示用默认值</param>
        /// <param name="host">设备侧地址，省略则用默认回环地址</param>
        /// <param name="port">设备侧端口，0 表示用默认值</param>
        /// <returns>与 script_execute 同构的结果对象</returns>
        [UnityCliTool("device_script_execute", Description = "编译 C# 探针并投递到真机执行（需 adb forward 到设备 6500 端口）")]
        public static object DeviceScriptExecute(
            string code,
            string class_name = null,
            string method_name = null,
            bool capture_logs = true,
            int timeout_ms = 0,
            string host = null,
            int port = 0)
        {
            var parameters = new JObject { ["code"] = code };
            if (class_name != null) parameters["class_name"] = class_name;
            if (method_name != null) parameters["method_name"] = method_name;
            parameters["capture_logs"] = capture_logs;
            if (timeout_ms > 0) parameters["timeout_ms"] = timeout_ms;
            if (host != null) parameters["host"] = host;
            if (port > 0) parameters["port"] = port;
            return DeviceScriptExecutionHandler.Execute(parameters);
        }
    }
}

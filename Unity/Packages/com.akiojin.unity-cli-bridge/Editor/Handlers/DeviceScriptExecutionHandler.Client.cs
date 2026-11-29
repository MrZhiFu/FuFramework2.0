using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityCliBridge.Models;

namespace UnityCliBridge.Handlers
{
    public static partial class DeviceScriptExecutionHandler
    {
        internal static class DeviceProbeClient
        {
            private const int ConnectTimeoutMs = 8000;

            /// <summary>短连接单请求：连接 → 发帧 → 等响应帧。总超时 = timeoutMs + 5s（设备侧 CTS 同值超时，留余量）。</summary>
            public static async Task<string> SendProbeAsync(string host, int port, string requestJson, int timeoutMs)
            {
                var tcp = new TcpClient();
                try
                {
                    Task connectTask = tcp.ConnectAsync(host, port);
                    Task completed = await Task.WhenAny(connectTask, Task.Delay(ConnectTimeoutMs));
                    if (completed != connectTask)
                    {
                        throw new TimeoutException($"connect to {host}:{port} timed out");
                    }
                    if (connectTask.IsFaulted)
                    {
                        throw connectTask.Exception.GetBaseException();
                    }

                    NetworkStream stream = tcp.GetStream();
                    tcp.ReceiveTimeout = timeoutMs + 5000;
                    tcp.SendTimeout = timeoutMs;
                    await WriteFrameAsync(stream, requestJson);
                    return await ReadFrameAsync(stream, timeoutMs + 5000);
                }
                finally
                {
                    try { tcp.Close(); } catch { }
                }
            }

            /// <summary>
            /// 同步版本：连接 → 发帧 → 等响应帧。
            /// 供 bridge 侧自定义工具（unity-cli 直接调用）使用，会在调用线程上阻塞到设备返回。
            /// </summary>
            public static string SendProbe(string host, int port, string requestJson, int timeoutMs)
            {
                var tcp = new TcpClient();
                try
                {
                    Task connectTask = tcp.ConnectAsync(host, port);
                    bool finished;
                    try
                    {
                        // Task.Wait(ms) 在任务故障时抛 AggregateException，而不是返回 false，
                        // 这里必须先接住再统一按传输失败处理。
                        finished = connectTask.Wait(ConnectTimeoutMs);
                    }
                    catch (AggregateException)
                    {
                        finished = true;
                    }
                    if (!finished)
                    {
                        throw new TimeoutException($"connect to {host}:{port} timed out");
                    }
                    if (connectTask.IsFaulted)
                    {
                        throw connectTask.Exception.GetBaseException();
                    }

                    NetworkStream stream = tcp.GetStream();
                    stream.ReadTimeout = timeoutMs + 5000;
                    stream.WriteTimeout = timeoutMs;
                    WriteFrameSync(stream, requestJson);
                    return ReadFrameSync(stream);
                }
                finally
                {
                    try { tcp.Close(); } catch { }
                }
            }

            /// <summary>同步写一帧。</summary>
            private static void WriteFrameSync(NetworkStream stream, string message)
            {
                byte[] payload = Encoding.UTF8.GetBytes(message);
                var frame = new byte[DeviceProbeProtocol.FrameHeaderSize + payload.Length];
                frame[0] = (byte)(payload.Length >> 24);
                frame[1] = (byte)(payload.Length >> 16);
                frame[2] = (byte)(payload.Length >> 8);
                frame[3] = (byte)payload.Length;
                Array.Copy(payload, 0, frame, DeviceProbeProtocol.FrameHeaderSize, payload.Length);
                stream.Write(frame, 0, frame.Length);
                stream.Flush();
            }

            /// <summary>同步读一帧。</summary>
            private static string ReadFrameSync(NetworkStream stream)
            {
                byte[] header = new byte[DeviceProbeProtocol.FrameHeaderSize];
                ReadExactlySync(stream, header);
                int length = (header[0] << 24) | (header[1] << 16) | (header[2] << 8) | header[3];
                if (length <= 0 || length > DeviceProbeProtocol.MaxFrameBytes)
                {
                    throw new IOException($"invalid frame length {length}");
                }
                byte[] payload = new byte[length];
                ReadExactlySync(stream, payload);
                return Encoding.UTF8.GetString(payload);
            }

            /// <summary>同步把缓冲区填满。</summary>
            private static void ReadExactlySync(NetworkStream stream, byte[] buffer)
            {
                int offset = 0;
                while (offset < buffer.Length)
                {
                    int read = stream.Read(buffer, offset, buffer.Length - offset);
                    if (read <= 0)
                    {
                        throw new EndOfStreamException("connection closed mid-frame");
                    }
                    offset += read;
                }
            }

            private static async Task WriteFrameAsync(NetworkStream stream, string message)
            {
                byte[] payload = Encoding.UTF8.GetBytes(message);
                var frame = new byte[DeviceProbeProtocol.FrameHeaderSize + payload.Length];
                frame[0] = (byte)(payload.Length >> 24);
                frame[1] = (byte)(payload.Length >> 16);
                frame[2] = (byte)(payload.Length >> 8);
                frame[3] = (byte)payload.Length;
                Array.Copy(payload, 0, frame, DeviceProbeProtocol.FrameHeaderSize, payload.Length);
                await stream.WriteAsync(frame, 0, frame.Length, CancellationToken.None);
                await stream.FlushAsync(CancellationToken.None);
            }

            private static async Task<string> ReadFrameAsync(NetworkStream stream, int timeoutMs)
            {
                byte[] header = await ReadExactlyAsync(stream, DeviceProbeProtocol.FrameHeaderSize, timeoutMs);
                int length = (header[0] << 24) | (header[1] << 16) | (header[2] << 8) | header[3];
                if (length <= 0 || length > DeviceProbeProtocol.MaxFrameBytes)
                {
                    throw new IOException($"invalid frame length {length}");
                }
                byte[] payload = await ReadExactlyAsync(stream, length, timeoutMs);
                return Encoding.UTF8.GetString(payload);
            }

            private static async Task<byte[]> ReadExactlyAsync(NetworkStream stream, int count, int timeoutMs)
            {
                var buffer = new byte[count];
                int offset = 0;
                while (offset < count)
                {
                    Task<int> readTask = stream.ReadAsync(buffer, offset, count - offset);
                    Task completed = await Task.WhenAny(readTask, Task.Delay(timeoutMs));
                    if (completed != readTask)
                    {
                        throw new TimeoutException("device response timed out");
                    }
                    int read = await readTask;
                    if (read <= 0)
                    {
                        throw new EndOfStreamException("connection closed mid-frame");
                    }
                    offset += read;
                }
                return buffer;
            }
        }
    }
}

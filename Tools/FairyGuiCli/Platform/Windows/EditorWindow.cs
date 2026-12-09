using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace FairyGuiCli.Platform;

/// <summary>
/// FairyGUI 编辑器窗口管理 — Win32 P/Invoke 实现（NativeAOT 友好）。
/// 翻译自 Python utils/window_manager.py。
/// 使用经典 [DllImport]（AOT 兼容，支持复杂类型封送）。
/// </summary>
[SupportedOSPlatform("windows")]
public static class EditorWindow
{
    private const int SW_RESTORE = 9;
    private const int SW_MINIMIZE = 6;
    private const int PW_RENDERFULLCONTENT = 2;

    // user32
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, int nFlags);

    // gdi32
    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr ho);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint cLines, IntPtr lpvBits, ref BITMAPINFO lpbmi, uint uUsage);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256 * 4)]
        public byte[] bmiColors;
    }

    // 窗口标题匹配关键词
    private static readonly string[] WindowPatterns = { "ui_project", "FairyGUI", "FairyEditor" };

    /// <summary>查找 FairyGUI 编辑器窗口句柄</summary>
    public static IntPtr FindWindow()
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((hWnd, _) =>
        {
            if (IsWindowVisible(hWnd))
            {
                var title = GetWindowTitle(hWnd);
                foreach (var pattern in WindowPatterns)
                {
                    if (title.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                    {
                        found = hWnd;
                        return false;
                    }
                }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    public static bool IsRunning() => FindWindow() != IntPtr.Zero;
    public static bool IsActive() => GetForegroundWindow() == FindWindow();

    /// <summary>激活编辑器窗口</summary>
    public static bool Activate(double waitSec = 0.5)
    {
        var hwnd = FindWindow();
        if (hwnd == IntPtr.Zero) return false;

        try
        {
            if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);

            try { SetForegroundWindow(hwnd); }
            catch
            {
                ShowWindow(hwnd, SW_MINIMIZE);
                Thread.Sleep(100);
                ShowWindow(hwnd, SW_RESTORE);
            }

            Thread.Sleep((int)(waitSec * 1000));
            return true;
        }
        catch { return false; }
    }

    /// <summary>截取编辑器窗口截图（PrintWindow）</summary>
    public static bool CaptureScreenshot(string savePath)
    {
        var hwnd = FindWindow();
        if (hwnd == IntPtr.Zero) return false;

        if (!GetWindowRect(hwnd, out var rect)) return false;
        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;
        if (width <= 0 || height <= 0) return false;

        IntPtr hdcWindow = GetWindowDC(hwnd);
        IntPtr hdcMem = CreateCompatibleDC(hdcWindow);
        IntPtr hBitmap = CreateCompatibleBitmap(hdcWindow, width, height);
        IntPtr hOld = SelectObject(hdcMem, hBitmap);

        PrintWindow(hwnd, hdcMem, PW_RENDERFULLCONTENT);

        bool success = SaveBitmapAsPng(hdcMem, hBitmap, width, height, savePath);

        SelectObject(hdcMem, hOld);
        DeleteObject(hBitmap);
        DeleteDC(hdcMem);
        ReleaseDC(hwnd, hdcWindow);

        return success;
    }

    private static string GetWindowTitle(IntPtr hWnd)
    {
        int len = GetWindowTextLength(hWnd);
        if (len == 0) return "";
        var sb = new StringBuilder(len + 1);
        GetWindowText(hWnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static bool SaveBitmapAsPng(IntPtr hdc, IntPtr hBitmap, int width, int height, string savePath)
    {
        var bi = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = width,
                biHeight = -height, // top-down
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0
            },
            bmiColors = new byte[256 * 4]
        };

        var pixels = new byte[width * height * 4];
        IntPtr pPixels = Marshal.AllocHGlobal(pixels.Length);
        try
        {
            GetDIBits(hdc, hBitmap, 0, (uint)height, pPixels, ref bi, 0);
            Marshal.Copy(pPixels, pixels, 0, pixels.Length);
        }
        finally
        {
            Marshal.FreeHGlobal(pPixels);
        }

        // BGRA → RGBA
        for (int i = 0; i < pixels.Length; i += 4)
            (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);

        Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
        return PngWriter.Write(savePath, width, height, pixels);
    }
}

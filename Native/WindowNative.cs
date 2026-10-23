using System.Runtime.InteropServices;

namespace VolumeClick.Native;

/// <summary>Funções do Windows usadas pelo overlay (estilos de janela, monitores, posição).</summary>
internal static class WindowNative
{
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TRANSPARENT = 0x00000020; // cliques "atravessam" a janela
    public const int WS_EX_TOOLWINDOW = 0x00000080;  // fora do Alt+Tab e da barra de tarefas
    public const int WS_EX_NOACTIVATE = 0x08000000;  // nunca recebe foco

    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork; // área útil: o monitor MENOS a barra de tarefas
        public uint dwFlags;
    }

    /// <summary>Retorna a área útil (sem a barra de tarefas) e o DPI do monitor onde o cursor está.</summary>
    public static (RECT work, uint dpi) GetCursorMonitor()
    {
        GetCursorPos(out var pt);
        var monitor = MonitorFromPoint(pt, 2 /* MONITOR_DEFAULTTONEAREST */);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(monitor, ref info);
        uint dpi = 96;
        try { GetDpiForMonitor(monitor, 0 /* MDT_EFFECTIVE_DPI */, out dpi, out _); } catch { }
        return (info.rcWork, dpi == 0 ? 96 : dpi);
    }

    public static int GetExStyle(IntPtr hwnd) => GetWindowLong(hwnd, GWL_EXSTYLE);
    public static void SetExStyle(IntPtr hwnd, int style) => SetWindowLong(hwnd, GWL_EXSTYLE, style);

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
}

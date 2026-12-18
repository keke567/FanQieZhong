using System.Runtime.InteropServices;

namespace FanQieZhong.Companion;

/// <summary>统一使用窗口和显示器的桌面坐标，支持副屏负坐标及不同大小的工作区。</summary>
internal static class OverlayPlacement
{
    private const uint NearestMonitor = 2;
    private const uint KeepSizeAndFocus = 0x0001 | 0x0004 | 0x0010; // NOSIZE | NOZORDER | NOACTIVATE

    public static OverlayPosition? Capture(nint window)
    {
        var monitor = MonitorFromWindow(window, NearestMonitor);
        if (!TryGetArea(monitor, window, out var area, out var bounds))
            return null;

        return new OverlayPosition(area.Display,
            Math.Clamp((bounds.Left - area.Left) / (double)Math.Max(1, area.TravelX), 0, 1),
            Math.Clamp((bounds.Top - area.Top) / (double)Math.Max(1, area.TravelY), 0, 1));
    }

    public static bool Restore(nint window, OverlayPosition position)
    {
        nint display = 0;
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info) || info.Device != position.Display) return true;
            display = monitor;
            return false;
        }, 0);

        if (display == 0 || !TryGetArea(display, window, out var area, out _)) return false;
        int x = area.Left + (int)Math.Round(Math.Clamp(position.X, 0, 1) * area.TravelX);
        int y = area.Top + (int)Math.Round(Math.Clamp(position.Y, 0, 1) * area.TravelY);
        return SetWindowPos(window, 0, x, y, 0, 0, KeepSizeAndFocus);
    }

    private readonly record struct Area(string Display, int Left, int Top, int TravelX, int TravelY);

    private static bool TryGetArea(nint monitor, nint window, out Area area, out Bounds bounds)
    {
        area = default;
        bounds = default;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info) || !GetWindowRect(window, out bounds)) return false;
        var work = info.Work;
        area = new Area(info.Device, work.Left, work.Top,
            Math.Max(0, work.Width - bounds.Width), Math.Max(0, work.Height - bounds.Height));
        return true;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds
    {
        public int Left, Top, Right, Bottom;
        public readonly int Width => Right - Left;
        public readonly int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public Bounds Monitor, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Device;
    }

    private delegate bool MonitorCallback(nint monitor, nint dc, nint bounds, nint data);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorCallback callback, nint data);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out Bounds bounds);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}

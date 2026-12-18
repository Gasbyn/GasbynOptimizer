using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using GasbynOptimizer.Core;

namespace GasbynOptimizer.UI;

/// <summary>
/// Pamatuje si, kde a jak velké bylo okno (včetně přichycení k půlce nebo čtvrtině obrazovky), na kterém monitoru a při
/// jakém rozlišení. Při prvním spuštění nebo změně monitoru zvolí velikost podle rozlišení a DPI.
/// </summary>
internal static class WindowPlacement
{
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int Size;
        public RECT Monitor;
        public RECT Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr dc, ref RECT rect, IntPtr data);

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFOEX info);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT point);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT point, uint flags);

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

    private const uint MonitorDefaultToNearest = 2;
    private const uint SwpNoZOrder = 0x0004, SwpNoActivate = 0x0010;

    private sealed record Mon(string Device, RECT Monitor, RECT Work);

    private static List<Mon> Monitors()
    {
        var list = new List<Mon>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr m, IntPtr dc, ref RECT r, IntPtr d) =>
        {
            var info = new MONITORINFOEX { Size = Marshal.SizeOf<MONITORINFOEX>(), Device = "" };
            if (GetMonitorInfo(m, ref info)) list.Add(new Mon(info.Device, info.Monitor, info.Work));
            return true;
        }, IntPtr.Zero);
        return list;
    }

    private static Mon? MonitorOf(IntPtr handle)
    {
        var info = new MONITORINFOEX { Size = Marshal.SizeOf<MONITORINFOEX>(), Device = "" };
        return handle != IntPtr.Zero && GetMonitorInfo(handle, ref info) ? new Mon(info.Device, info.Monitor, info.Work) : null;
    }

    private static int W(RECT r) => r.Right - r.Left;
    private static int H(RECT r) => r.Bottom - r.Top;

    private static bool Visible(RECT r, IEnumerable<Mon> monitors) =>
        monitors.Any(m =>
        {
            var w = Math.Min(r.Right, m.Work.Right) - Math.Max(r.Left, m.Work.Left);
            var h = Math.Min(r.Bottom, m.Work.Bottom) - Math.Max(r.Top, m.Work.Top);
            return w >= 200 && h >= 120;
        });

    /// <summary>Zavolat v SourceInitialized (okno ještě není vidět).</summary>
    public static void Restore(Window window, AppSettings settings)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            var monitors = Monitors();
            if (monitors.Count == 0) return;

            var scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
            RECT? target = null;

            if (settings.WinW > 0 && settings.WinH > 0)
            {
                var saved = new RECT { Left = settings.WinX, Top = settings.WinY, Right = settings.WinX + settings.WinW, Bottom = settings.WinY + settings.WinH };
                var sameMonitor = monitors.FirstOrDefault(m => m.Device == settings.WinMonitor);
                if (sameMonitor != null && W(sameMonitor.Monitor) == settings.WinMonW && H(sameMonitor.Monitor) == settings.WinMonH)
                {
                    if (Visible(saved, monitors)) target = saved;
                }
                else if (sameMonitor != null && settings.WinMonW > 0 && settings.WinMonH > 0)
                {
                    // Rozlišení monitoru se změnilo: velikost i poloha se přepočítají poměrem rozlišení.
                    var fx = (double)W(sameMonitor.Monitor) / settings.WinMonW;
                    var fy = (double)H(sameMonitor.Monitor) / settings.WinMonH;
                    var scaled = new RECT
                    {
                        Left = sameMonitor.Monitor.Left + (int)((settings.WinX - sameMonitor.Monitor.Left) * fx),
                        Top = sameMonitor.Monitor.Top + (int)((settings.WinY - sameMonitor.Monitor.Top) * fy),
                    };
                    scaled.Right = scaled.Left + (int)(settings.WinW * fx);
                    scaled.Bottom = scaled.Top + (int)(settings.WinH * fy);
                    if (Visible(scaled, monitors)) target = scaled;
                }
            }

            if (target == null)
            {
                GetCursorPos(out var cursor);
                var current = MonitorOf(MonitorFromPoint(cursor, MonitorDefaultToNearest)) ?? monitors[0];
                var workW = W(current.Work) / scale;
                var workH = H(current.Work) / scale;
                // Výchozí velikost podle rozlišení: na malém displeji skoro celé, na velkém rozumná část.
                var wDip = Math.Min(Math.Max(1120, workW * 0.62), Math.Min(1700, workW));
                var hDip = Math.Min(Math.Max(760, workH * 0.8), Math.Min(1000, workH));
                var wPx = (int)(wDip * scale);
                var hPx = (int)(hDip * scale);
                var x = current.Work.Left + (W(current.Work) - wPx) / 2;
                var y = current.Work.Top + (H(current.Work) - hPx) / 2;
                target = new RECT { Left = x, Top = y, Right = x + wPx, Bottom = y + hPx };
            }

            SetWindowPos(hwnd, IntPtr.Zero, target.Value.Left, target.Value.Top, W(target.Value), H(target.Value), SwpNoZOrder | SwpNoActivate);
            if (settings.WinMaximized) window.WindowState = WindowState.Maximized;
        }
        catch (Exception ex) { Log.Write("Obnovení polohy okna selhalo: " + ex.Message); }
    }

    /// <summary>Zavolat při zavírání okna.</summary>
    public static void Save(Window window, AppSettings settings)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            var mon = MonitorOf(MonitorFromWindow(hwnd, MonitorDefaultToNearest));
            if (mon == null) return;

            settings.WinMaximized = window.WindowState == WindowState.Maximized;
            if (window.WindowState == WindowState.Normal && GetWindowRect(hwnd, out var rect))
            {
                settings.WinX = rect.Left;
                settings.WinY = rect.Top;
                settings.WinW = W(rect);
                settings.WinH = H(rect);
            }
            else if (settings.WinW <= 0)
            {
                // Zavřeno maximalizované nebo minimalizované a nikdy nebylo uložené normální okno: zůstane výchozí velikost.
                return;
            }

            settings.WinMonitor = mon.Device;
            settings.WinMonW = W(mon.Monitor);
            settings.WinMonH = H(mon.Monitor);
            settings.Save();
        }
        catch (Exception ex) { Log.Write("Uložení polohy okna selhalo: " + ex.Message); }
    }
}

using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

internal sealed partial class PetWindow
{
    internal bool AutoHideFullscreen { get; private set; }
    internal bool DockEnabled { get; private set; }
    private bool FullscreenHidden;
    private double nextFullscreenCheck;
    private IntPtr dockWindow;
    private double dockFraction;

    internal void SetAutoHideFullscreen(bool value)
    {
        AutoHideFullscreen = value;
        nextFullscreenCheck = 0;
        if (!value && FullscreenHidden) SetFullscreenHidden(false);
        SavePosition();
    }

    internal void SetDockEnabled(bool value)
    {
        DockEnabled = value;
        if (!value && artwork.Docked) LeaveEdge();
        SavePosition();
    }

    private void SetFullscreenHidden(bool hide)
    {
        FullscreenHidden = hide;
        if (hide)
        {
            SilenceForFullscreen();
            Hide();
        }
        else Show();
    }

    private void CheckDesktopEdges(double now)
    {
        if (AutoHideFullscreen && !mouseHeld && now >= nextFullscreenCheck)
        {
            nextFullscreenCheck = now + .25;
            bool hide = ForegroundCoversDisplay();
            if (hide != FullscreenHidden) SetFullscreenHidden(hide);
        }
        if (!FullscreenHidden && handoff == null && artwork.Docked && !mouseHeld) FollowEdge();
    }

    private bool ForegroundCoversDisplay()
    {
        // Compare the client area, not the resize border of a maximized window.
        IntPtr hwnd = GetForegroundWindow();
        EdgeRect client;
        var origin = new Drawing.Point();
        if (hwnd == IntPtr.Zero || hwnd == source.Handle || IsIconic(hwnd)
            || !GetClientRect(hwnd, out client) || !ClientToScreen(hwnd, ref origin)) return false;
        var screen = CurrentDisplay.Bounds;
        return origin.X <= screen.Left + 1 && origin.Y <= screen.Top + 1
            && origin.X + client.Right >= screen.Right - 1 && origin.Y + client.Bottom >= screen.Bottom - 1
            && !IsShell(hwnd);
    }

    private static bool IsShell(IntPtr hwnd)
    {
        var name = new StringBuilder(80);
        GetClassName(hwnd, name, name.Capacity);
        switch (name.ToString())
        {
            case "Progman": case "WorkerW": case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd":
                return true;
            default: return false;
        }
    }

#if MODERN_PREVIEW || MODERN_WINDOWS
    private bool WindowFrame(IntPtr hwnd, out EdgeRect rect)
#else
    private static bool WindowFrame(IntPtr hwnd, out EdgeRect rect)
#endif
    {
        rect = new EdgeRect();
        int cloaked;
        if (!IsWindowVisible(hwnd) || IsIconic(hwnd)
            || (DwmGetWindowAttribute(hwnd, 14, out cloaked, 4) == 0 && cloaked != 0)) return false;
#if MODERN_PREVIEW || MODERN_WINDOWS
        // DWM extended frames are always physical. GetWindowRect, the work area, and the pet
        // use caller DPI space. Across monitor boundaries take that already-compatible fallback.
        if (!GetWindowRect(hwnd, out rect)) return false;
        var ownMonitor = MonitorFromWindow(source.Handle, 0);
        EdgeRect physical;
        if (ownMonitor == IntPtr.Zero || ownMonitor != MonitorFromWindow(hwnd, 0)
            || DwmGetWindowAttribute(hwnd, 9, out physical, 16) != 0) return true;

        var first = new Drawing.Point(physical.Left, physical.Top);
        var last = new Drawing.Point(physical.Right, physical.Bottom);
        if (PhysicalToLogicalPointForPerMonitorDPI(source.Handle, ref first) &&
            PhysicalToLogicalPointForPerMonitorDPI(source.Handle, ref last) &&
            first.X < last.X && first.Y < last.Y &&
            // Avoid a race where either window crosses a monitor while the bounds are being queried.
            MonitorFromWindow(source.Handle, 0) == ownMonitor && MonitorFromWindow(hwnd, 0) == ownMonitor &&
            // The transformed visible frame must meet the matching logical outer rectangle.
            first.X < rect.Right && first.Y < rect.Bottom && last.X > rect.Left && last.Y > rect.Top &&
            Math.Abs((long)first.Y - rect.Top) <= 24)
            rect = new EdgeRect { Left = first.X, Top = first.Y, Right = last.X, Bottom = last.Y };
        return true;
#else
        return DwmGetWindowAttribute(hwnd, 9, out rect, 16) == 0 || GetWindowRect(hwnd, out rect);
#endif
    }

    private double FreeBaseline
    {
        get { return ShowPeripherals ? DeskArtwork.Keyboard.Bottom : motion.FrogKeyboard ? EggBody.FrogBase + Naidan.FrogFreeStandOffset : 195; }
    }

    private void Undock()
    {
        artwork.Docked = artwork.OnWindowEdge = false;
        dockWindow = IntPtr.Zero;
    }

    private void TryDock()
    {
        EdgeRect pet;
        if (!DockEnabled || source == null || !GetWindowRect(source.Handle, out pet)) return;
        double unit = (pet.Right - pet.Left) / (double)Naidan.SceneSize;
        int x = pet.Left + (int)Math.Round(Naidan.BodyCenter * unit);
        double y = pet.Top + (Naidan.TopClearance + FreeBaseline) * unit;
        var work = Forms.Screen.FromPoint(new Drawing.Point(x, pet.Top + (pet.Bottom - pet.Top) / 2)).WorkingArea;
        double snap = Naidan.Limit(desiredSize * .10, 11, 30) * source.CompositionTarget.TransformToDevice.M22;
        Undock();
        // Catch either the feet or the seat when dragging a seated character sideways.
        double seat = y - Math.Max(0, FreeBaseline - artwork.DockBaseline) * unit;
        if (work.Bottom >= seat - snap && work.Bottom <= y + snap) artwork.Docked = true;
        else
        {
            // Inspect z-order only on release. A covered window cannot catch the pet.
            IntPtr panel = settings == null ? IntPtr.Zero : new WindowInteropHelper(settings).Handle;
            EnumWindows((hwnd, data) =>
            {
                EdgeRect box;
                if (hwnd == source.Handle || hwnd == panel || (Native.GetWindowLong(hwnd, -20) & 0x80) != 0
                    || !WindowFrame(hwnd, out box) || x < box.Left || x >= box.Right
                    || box.Top > y + snap || box.Bottom < y || IsShell(hwnd)) return true;
                if (box.Top >= seat - snap && box.Top - work.Top >= Naidan.TopClearance * unit)
                {
                    dockWindow = hwnd;
                    dockFraction = (x - box.Left) / (double)(box.Right - box.Left);
                    artwork.Docked = artwork.OnWindowEdge = true;
                }
                return false;
            }, IntPtr.Zero);
        }
        if (artwork.Docked) FollowEdge();
    }

    private void FollowEdge()
    {
        EdgeRect pet;
        if (!GetWindowRect(source.Handle, out pet)) return;
        double unit = (pet.Right - pet.Left) / (double)Naidan.SceneSize;
        double x = pet.Left + Naidan.BodyCenter * unit;
        double line = CurrentDisplay.WorkingArea.Bottom;
        if (artwork.OnWindowEdge)
        {
            EdgeRect box;
            if (!WindowFrame(dockWindow, out box)) { LeaveEdge(); return; }
            x = box.Left + (box.Right - box.Left) * dockFraction;
            line = box.Top;
        }
        var display = Forms.Screen.FromPoint(new Drawing.Point((int)x, (int)line + (artwork.OnWindowEdge ? 1 : -1)));
        double baseY = artwork.DockBaseline;
        var work = display.WorkingArea;
        if (artwork.OnWindowEdge && (x < work.Left || x >= work.Right || line > work.Bottom
            || line - work.Top < baseY * unit)) { LeaveEdge(); return; }
        // Leave enough space for the feet on auto-hidden or shallow taskbars.
        double bottom = motion.FrogKeyboard && !ShowPeripherals
            ? (artwork.OnWindowEdge ? EggBody.FrogBase : 148) : FreeBaseline;
        line = Math.Min(line, display.Bounds.Bottom - Math.Max(0, bottom - baseY) * unit);
        MoveEdge(pet, work, x - Naidan.BodyCenter * unit, line - (Naidan.TopClearance + baseY) * unit);
    }

    private void LeaveEdge()
    {
        Undock();
        EdgeRect pet;
        if (source == null || !GetWindowRect(source.Handle, out pet)) return;
        double unit = (pet.Right - pet.Left) / (double)Naidan.SceneSize;
        var work = CurrentDisplay.WorkingArea;
        double y = Naidan.Limit(pet.Top, work.Top, Math.Max(work.Top, work.Bottom - (Naidan.TopClearance + FreeBaseline) * unit));
        MoveEdge(pet, work, pet.Left, y);
    }

    private void MoveEdge(EdgeRect pet, Drawing.Rectangle work, double left, double top)
    {
        left = Naidan.Limit(left, work.Left, Math.Max(work.Left, work.Right - (pet.Right - pet.Left)));
        var delta = source.CompositionTarget.TransformFromDevice.Transform(
            new Vector(Math.Round(left) - pet.Left, Math.Round(top) - pet.Top));
        if (delta.X != 0) Left += delta.X;
        if (delta.Y != 0) Top += delta.Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EdgeRect { internal int Left, Top, Right, Bottom; }
    private delegate bool VisitWindow(IntPtr hwnd, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(VisitWindow callback, IntPtr data);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out EdgeRect box);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out EdgeRect box);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hwnd, ref Drawing.Point point);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int count);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out EdgeRect box, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
#if MODERN_PREVIEW || MODERN_WINDOWS
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] private static extern bool PhysicalToLogicalPointForPerMonitorDPI(IntPtr hwnd, ref Drawing.Point point);
#endif
}

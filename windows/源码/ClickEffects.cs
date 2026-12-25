using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

internal sealed partial class PetWindow
{
    private ClickEffects clickEffects;
    private bool CanShowClick
    {
        get { return NaidanCursor.CanChangeSystem && ClickEffectsEnabled && !PrivacyMode && !passwordFocused && !paused && !FullscreenHidden && !FocusTimer.Running
            && (settings == null || !settings.CursorSwitching); }
    }
    internal bool ClickEffectsEnabled { get; private set; }

    internal void SetClickEffects(bool enabled)
    {
        ClickEffectsEnabled = enabled;
        if (!enabled) CancelClicks();
        SavePosition();
    }

    internal void CancelClicks()
    {
        if (clickEffects != null) clickEffects.Cancel();
    }

    private void ShowClick(int button, bool down, double at, Point screen)
    {
        if ((button != -1 && button != 1) || !CanShowClick) return;
        if (clickEffects == null)
        {
            if (!down) return;
            clickEffects = new ClickEffects(clock);
        }
        clickEffects.Edge(button, down, at, screen);
    }
}

// Only the two installed animated roles change temporarily. CopyImage drops the
// animation, so keep a fresh, owned handle to the complete original for release.
internal sealed class ClickCursor
{
    [StructLayout(LayoutKind.Sequential)]
    private struct CursorInfo { internal int size, flags; internal IntPtr handle; internal int x, y; }
    [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref CursorInfo info);
    [DllImport("user32.dll", EntryPoint="LoadCursorW")] private static extern IntPtr Stock(IntPtr instance, int id);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern IntPtr LoadImage(IntPtr module, string path, int type, int width, int height, int flags);
    [DllImport("user32.dll")] private static extern bool SetSystemCursor(IntPtr cursor, int id);
    [DllImport("user32.dll")] private static extern bool DestroyCursor(IntPtr cursor);

    private string role, path;
    private int id;
    private Task<IntPtr> original;
    internal bool Active { get { return original != null; } }

    internal static int Current()
    {
        var info = new CursorInfo { size = Marshal.SizeOf(typeof(CursorInfo)) };
        if (!GetCursorInfo(ref info) || info.flags != 1) return 0;
        if (info.handle == Stock(IntPtr.Zero, 32649)) return 32649;
        return info.handle == Stock(IntPtr.Zero, 32512) ? 32512 : -1;
    }

    private static IntPtr Load(string file)
    {
        return LoadImage(IntPtr.Zero, file, 2, 0, 0, 0x10 | 0x40);
    }

    internal void Press(int cursor, string file)
    {
        id = cursor;
        role = id == 32649 ? "Hand" : "Arrow";
        path = file;
        // Load the full animation in parallel with the short press, off the UI thread.
        if (Play("Down")) original = Task.Run(() => Load(file));
    }

    internal bool Play(string phase)
    {
        if (NaidanCursor.CurrentFile(role) != path) return false;
        var h = Load(Path.Combine(Naidan.Home, "素材", "点击特效", role + phase + ".ani"));
        if (h == IntPtr.Zero) return false;
        if (SetSystemCursor(h, id)) return true; // The system takes ownership.
        DestroyCursor(h);
        return false;
    }

    internal void Restore()
    {
        if (!Active) return;
        var h = original.Result;
        original = null;
        bool unchanged = NaidanCursor.CurrentFile(role) == path;
        if (h != IntPtr.Zero)
        {
            if (unchanged && SetSystemCursor(h, id)) return;
            DestroyCursor(h);
        }
        if (unchanged) NaidanCursor.Reload(0x57, 0, IntPtr.Zero, 2);
    }
}

internal sealed class ClickEffects : Window
{
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    private readonly Stopwatch clock;
    private readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
    private readonly ClickCursor cursor = new ClickCursor();
    internal bool Running { get { return timer.IsEnabled; } }
    private int held;
    private double started, lastClick = -10, lastLeft = -10;
    private Point origin, previous;
    private bool pink, twice, rapid, right, fallback;

    internal ClickEffects(Stopwatch clock)
    {
        this.clock = clock;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowActivated = ShowInTaskbar = Focusable = IsHitTestVisible = false;
        Topmost = true;
        Width = Height = 160;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SourceInitialized += (s, e) => {
            var h = new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x08000000 | 0x80 | 0x20);
        };
        timer.Interval = TimeSpan.FromMilliseconds(15);
        timer.Tick += (s, e) => Tick();
        Closed += (s, e) => { timer.Stop(); cursor.Restore(); };
    }

    private void Place(Point p)
    {
        if (!IsVisible) Show();
        var hwnd = new WindowInteropHelper(this).Handle;
        var scale = HwndSource.FromHwnd(hwnd).CompositionTarget.TransformToDevice;
        SetWindowPos(hwnd, new IntPtr(-1), (int)Math.Round(p.X - 80 * scale.M11),
            (int)Math.Round(p.Y - 80 * scale.M22), 0, 0, 0x0011);
        InvalidateVisual();
    }

    internal void Edge(int button, bool down, double at, Point p)
    {
        if (down)
        {
            if (held == button) return;
            Stop();
            int id = ClickCursor.Current();
            if (id == 0) return;
            pink = id == 32649;
            var file = NaidanCursor.CurrentFile(pink ? "Hand" : "Arrow");
            if (file == null) return;
            held = button;
            right = button == 1;
            started = at;
            origin = p;
            if (!right && id > 0) cursor.Press(id, file);
            fallback = !right && !cursor.Active;
            if (fallback) Place(p);
            timer.Start();
            return;
        }
        if (held != button) return;
        if (Dragged(p) || at - started > .65 || !NaidanCursor.Enabled) { Cancel(); return; }
        var rect = Forms.SystemInformation.DoubleClickSize;
        twice = !right && at - lastLeft <= Forms.SystemInformation.DoubleClickTime / 1000.0
            && Math.Abs(p.X - previous.X) <= rect.Width / 2 && Math.Abs(p.Y - previous.Y) <= rect.Height / 2;
        rapid = at - lastClick < .16;
        previous = p;
        lastLeft = right || twice ? -10 : at;
        lastClick = at;
        held = 0;
        if (cursor.Active && !cursor.Play("Up")) cursor.Restore();
        started = clock.Elapsed.TotalSeconds;
        Place(p);
    }

    private bool Dragged(Point p)
    {
        return Math.Abs(p.X-origin.X) > SystemParameters.MinimumHorizontalDragDistance ||
               Math.Abs(p.Y-origin.Y) > SystemParameters.MinimumVerticalDragDistance;
    }

    private void Tick()
    {
        double age = clock.Elapsed.TotalSeconds - started;
        if (held != 0)
        {
            if (age > .65 || Dragged(Native.Cursor())) { Cancel(); return; }
        }
        else
        {
            if (age >= (pink ? .255 : .18)) cursor.Restore();
            if (age >= (twice ? .43 : .26)) { Stop(); return; }
        }
        if (IsVisible) InvalidateVisual();
    }

    private void Stop()
    {
        held = 0;
        timer.Stop();
        cursor.Restore();
        if (IsVisible) Hide();
    }

    internal void Cancel()
    {
        Stop();
        lastLeft = lastClick = -10;
        previous = origin = new Point();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.PushTransform(new TranslateTransform(80, 80));
        Paint(dc, clock.Elapsed.TotalSeconds - started, held != 0, pink, twice, rapid, right, fallback);
        dc.Pop();
    }

    private static readonly Brush Milk = new LinearGradientBrush(Color.FromRgb(255,244,166), Color.FromRgb(255,164,38), 70);
    private static readonly Brush Berry = new LinearGradientBrush(Color.FromRgb(255,183,197), Color.FromRgb(255,64,110), 75);
    private static readonly Pen Cocoa = new Pen(new SolidColorBrush(Color.FromRgb(94,52,23)), 1.22);
    private static readonly Pen Rose = new Pen(new SolidColorBrush(Color.FromRgb(156,35,67)), 1.12);
    private static readonly Pen Rim = new Pen(Brushes.FloralWhite, 2.7);
    private static readonly Geometry Droplet = Geometry.Parse("M0,5 C-1,3 -4,1 -4,-1.5 C-4,-6 4,-6 4,-1.5 C4,1 1,3 0,5Z");
    private static readonly Geometry Heart = Geometry.Parse("M0,4 C-11,-3 -4,-8 0,-4 C4,-8 11,-3 0,4Z");
    private static readonly Geometry Egg = Geometry.Parse("M0,-10 C6,-10 10,0 10,4 C10,12 -10,12 -10,4 C-10,0 -6,-10 0,-10Z");
    private static readonly Geometry Smile = Geometry.Parse("M-6,-2 Q-4,-5 -2,-2 M2,-2 Q4,-5 6,-2 M-2,0 Q0,4 2,0Z");
    private static readonly Geometry Wave = Geometry.Parse("M-16,0 C-17,-9 -8,-15 0,-15 C10,-16 17,-8 16,0 C15,9 10,14 1,15 C-10,16 -16,9 -16,0Z");
    private static readonly Vector[] Speeds = { new Vector(-177,-66), new Vector(-65,-260),
        new Vector(147,-156), new Vector(-160,28), new Vector(54,-272) };

    private static void Draw(DrawingContext dc, Geometry shape, bool pink)
    {
        dc.DrawGeometry(null, Rim, shape);
        dc.DrawGeometry(pink ? Berry : Milk, pink ? Rose : Cocoa, shape);
    }

    private static void Baby(DrawingContext dc, double x, double y, double sx, double sy, double angle, bool pink)
    {
        dc.PushTransform(new TranslateTransform(x,y));
        dc.PushTransform(new RotateTransform(angle));
        dc.PushTransform(new ScaleTransform(sx,sy));
        Draw(dc, Egg, pink);
        dc.DrawEllipse(Brushes.White, null, new Point(-3,-7), 1.6, .8);
        dc.DrawEllipse(Brushes.Coral, null, new Point(-6,0), 1.7, 1);
        dc.DrawEllipse(Brushes.Coral, null, new Point(6,0), 1.7, 1);
        dc.DrawGeometry(Brushes.SaddleBrown, Cocoa, Smile);
        dc.Pop(); dc.Pop(); dc.Pop();
    }

    internal static void Paint(DrawingContext dc, double age, bool held, bool pink, bool twice, bool rapid, bool right, bool fallback)
    {
        if (held)
        {
            if (fallback)
            {
                double k = Math.Min(1,age/.058);
                Baby(dc,-10,-9+3*k,.68+.24*k,.75-.27*k,-7,pink);
            }
            return;
        }
        double t = Math.Min(1, age/.26);
        if (right)
        {
            double r = .32+1.62*t*(2-t);
            dc.PushOpacity(1-t*t);
            dc.PushTransform(new ScaleTransform(r,r));
            dc.DrawGeometry(null, new Pen(Brushes.FloralWhite, 3.6/r), Wave);
            dc.DrawGeometry(null, new Pen(Brushes.Goldenrod, 1.85/r), Wave);
            dc.Pop(); dc.Pop();
            return;
        }
        if (twice)
        {
            double u = Math.Min(1,age/.43), size = Math.Min(1,.5+u*5)*Math.Min(1,(1-u)*5.4);
            double squash = Math.Min(1,Math.Max(0,(u-.78)/.16));
            Baby(dc,-7-15*u,-6-186*u*(1-u),size*(1+.48*squash),size*(1-.61*squash),-360*Naidan.Ease(u),false);
        }
        else if (fallback && t<.59)
        {
            double scale = 1-t/.59;
            Baby(dc,-10,-7-12*Math.Sin(t*5),scale*.96,scale*(.52+1.26*Math.Sin(t*5)),8,pink);
        }
        if (t>=1) return;
        dc.PushOpacity(Math.Min(1,(1-t)*3.8));
        int count = rapid ? 2 : pink || twice ? 3 : 5;
        for(int i=0;i<count;i++)
        {
            Vector v = Speeds[i];
            double x = v.X*age, y = v.Y*age+520*age*age;
            double radius = (.50+.52*Math.Sin(Math.PI*Math.Pow(t,.63)))*(i==1 ? 1.08 : i>2 ? .73 : .93);
            double angle = pink ? x*1.05 : Math.Atan2(v.X,-v.Y-1040*age)*180/Math.PI;
            dc.PushTransform(new TranslateTransform(x,y));
            dc.PushTransform(new RotateTransform(angle));
            dc.PushTransform(new ScaleTransform(radius,radius*(pink ? 1 : 1.26-.42*t)));
            Draw(dc,pink ? Heart : Droplet,pink);
            dc.DrawEllipse(Brushes.White,null,new Point(-1.56,-2.55),1.08,.85);
            dc.Pop(); dc.Pop(); dc.Pop();
        }
        dc.Pop();
    }
}

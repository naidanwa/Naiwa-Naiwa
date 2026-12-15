using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Threading;

internal sealed class KeyBubble
{
    private sealed class Request
    {
        internal IntPtr Window;
        internal double Time;
        internal double Started;
        internal int Generation;
        internal int Cap;
        internal int Key;
        internal Point Origin;
        internal string MouseLabel;
        internal string Text;
        internal Stroke Strike;
        internal bool Released;
    }

    private sealed class Stroke
    {
        internal IntPtr Window;
        internal int Generation;
        internal bool Played;
    }

    private const double Duration = .65;
    private sealed class BubblePalette
    {
        internal readonly Brush Face;
        internal readonly Pen Border;
        internal BubblePalette(Color face)
        {
            var light = Color.FromRgb((byte)(face.R + (255 - face.R) * .42),
                (byte)(face.G + (255 - face.G) * .42), (byte)(face.B + (255 - face.B) * .46));
            var low = Color.FromRgb((byte)(face.R * .91), (byte)(face.G * .84), (byte)(face.B * .72));
            var gradient = new LinearGradientBrush(light, low, 90);
            gradient.GradientStops.Insert(1, new GradientStop(face, .58));
            Face = gradient;
            Border = new Pen(new SolidColorBrush(Color.FromRgb((byte)(face.R * .58), (byte)(face.G * .46),
                (byte)(face.B * .34))), .90);
            Face.Freeze();
            Border.Freeze();
        }
    }

    private static readonly BubblePalette SharedPalette = new BubblePalette(CharacterPalette.FrogBase);
    private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(61, 41, 20));
    private static readonly Brush Iris = new SolidColorBrush(Color.FromRgb(107, 119, 60));
    private static readonly Brush Eye = new SolidColorBrush(Color.FromRgb(34, 31, 22));
    private static readonly FontFamily BubbleFamily = new FontFamily("Segoe UI, Segoe UI Symbol");
    private static readonly Typeface BubbleFont = new Typeface(BubbleFamily,
        FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Typeface MouseFont = new Typeface(new FontFamily("Microsoft YaHei UI, Segoe UI"),
        FontStyles.Normal, FontWeights.ExtraBold, FontStretches.Normal);
    private readonly Dispatcher dispatcher;
    private readonly Stopwatch clock;
    private readonly Func<double, int, int> pressKey;
    private const int MaxPending = 32;
    private readonly Queue<Request> pending = new Queue<Request>();
    private readonly List<Request> shown = new List<Request>();
    private readonly Action<int, bool> playKey;
    private readonly Dictionary<int, Stroke> held = new Dictionary<int, Stroke>();
    private int soundGeneration;
    private bool checking;
    private int generation;

    internal KeyBubble(Dispatcher dispatcher, Stopwatch clock, Func<double, int, int> pressKey, Action<int, bool> playKey)
    {
        this.dispatcher = dispatcher;
        this.clock = clock;
        this.pressKey = pressKey;
        this.playKey = playKey;
    }

    internal void Submit(int key, int scan, bool extended, bool showLabel, double time, bool released, bool sound)
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero)
        {
            Clear();
            if (!released) pressKey(time, -1);
            return;
        }
        int physical = scan == 0 ? 0x10000 + key : scan + (extended ? 0x200 : 0);
        Stroke strike = null;
        if (released)
        {
            if (!held.TryGetValue(physical, out strike)) return;
            held.Remove(physical);
            if (!sound || strike.Window != window) return;
        }
        else if (sound && !held.ContainsKey(physical))
        {
            strike = new Stroke { Window = window, Generation = soundGeneration };
            held.Add(physical, strike);
        }
        var layout = GetKeyboardLayout(GetWindowThreadProcessId(window, IntPtr.Zero));
        if (key == 0 || key == 0xe5)
            key = (int)MapVirtualKeyEx((uint)(scan | (extended ? 0xe000 : 0)), 3, layout);
        key = DeskKeys.LogicalCode(key, scan, extended);
        var label = !released && showLabel ? Label(key, extended, Down(0x11), Down(0x10), Down(0x12),
            Down(0x5b) || Down(0x5c), layout) : null;
        if (pending.Count >= MaxPending) pending.Dequeue();
        pending.Enqueue(new Request
        {
            Window = window, Time = time, Text = label, Key = key, Cap = DeskKeys.ForKey(key), Generation = generation,
            Strike = strike, Released = released
        });
        if (!checking) CheckNext();
    }

    internal void ShowClicked(int cap, double time)
    {
        Add(new Request { Window = GetForegroundWindow(), Time = time, Text = LabelForCap(cap), Cap = cap });
    }

    internal static string MouseLabel(int button)
    {
        return button == 2 ? "后退键" : button == 3 ? "前进键" : button < 0 ? "左键" : button > 0 ? "右键" : "中键";
    }

    internal void ShowMouse(int button, Point origin, double time)
    {
        Add(new Request { Window = GetForegroundWindow(), Time = time, Origin = origin,
            MouseLabel = MouseLabel(button) });
    }

    private void Add(Request item)
    {
        shown.RemoveAll(b => (b.MouseLabel == null && b.Window != item.Window) || item.Time - b.Time >= Duration);
        int repeat = shown.FindIndex(b => b.Window == item.Window && b.Cap == item.Cap &&
            b.Text == item.Text && b.MouseLabel == item.MouseLabel);
        item.Started = repeat < 0 ? item.Time : shown[repeat].Started;
        if (repeat >= 0) shown.RemoveAt(repeat);
        var x = BubbleOrigin(item).X;
        int neighbors = 0;
        for (int i = shown.Count - 1; i >= 0; i--)
            if (Math.Abs(BubbleOrigin(shown[i]).X - x) < 32 && ++neighbors >= 2)
                shown.RemoveAt(i);
        if (shown.Count >= 3) shown.RemoveAt(0);
        shown.Add(item);
    }

    internal void Clear()
    {
        generation++;
        pending.Clear();
        shown.Clear();
        ResetStrikes();
    }

    internal void ResetStrikes()
    {
        soundGeneration++;
        held.Clear();
    }

    private void CheckNext()
    {
        var queueTime = clock.Elapsed.TotalSeconds;
        var window = GetForegroundWindow();
        while (pending.Count > 0 && (pending.Peek().Window != window || queueTime - pending.Peek().Time >= .38))
            pending.Dequeue();
        if (pending.Count == 0) return;
        var request = pending.Dequeue();
        checking = true;
        ThreadPool.QueueUserWorkItem(ignored =>
        {
            bool display = MayShow(request.Window);
            dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                checking = false;
                var now = clock.Elapsed.TotalSeconds;
                if (generation == request.Generation && GetForegroundWindow() == request.Window
                    && now - request.Time < .38)
                {
                    if (!request.Released)
                    {
                        request.Cap = pressKey(now, display ? request.Cap : -1);
                        request.Time = now;
                        if (!display) shown.RemoveAll(b => b.MouseLabel == null);
                        else if (request.Text != null) Add(request);
                    }
                    var strike = request.Strike;
                    if (display && strike != null && strike.Generation == soundGeneration &&
                        (!request.Released || strike.Played))
                    {
                        playKey(request.Key, request.Released);
                        strike.Played = !request.Released;
                    }
                }
                CheckNext();
            }));
        });
    }

    internal static IntPtr Foreground() { return GetForegroundWindow(); }

    // Check focused-control metadata only. Never request Value, Text, or password length.
    // -1 = no reliable context; 0 = regular; 1 = protected.
    internal static int FocusKind(IntPtr expectedWindow)
    {
        if (expectedWindow == IntPtr.Zero || GetForegroundWindow() != expectedWindow) return -1;
        try
        {
            var focused = AutomationElement.FocusedElement;
            if (focused == null) return -1;
            var flag = focused.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty);
            if (GetForegroundWindow() != expectedWindow || !(flag is bool)) return -1;
            return (bool)flag ? 1 : 0;
        }
        catch (ElementNotAvailableException) { return -1; }
        catch (InvalidOperationException) { return -1; }
        catch (COMException) { return -1; }
        catch (UnauthorizedAccessException) { return -1; }
    }

    internal static bool MayShow(IntPtr expectedWindow) { return FocusKind(expectedWindow) == 0; }

    internal void Paint(DrawingContext drawing, double time, double pixelsPerDip)
    {
        if (shown.Count == 0) return;
        var window = GetForegroundWindow();
        shown.RemoveAll(b => time - b.Time >= Duration || (b.MouseLabel == null && b.Window != window));
        for (int i = 0; i < shown.Count; i++)
        {
            var b = shown[i];
            var origin = BubbleOrigin(b);
            double extraLift = 0;
            for (int j = i + 1; j < shown.Count; j++)
            {
                var next = shown[j];
                var neighbor = BubbleOrigin(next);
                double near = 1 - Naidan.Ease((Math.Abs(origin.X - neighbor.X) - 12) / 23);
                extraLift += 27 * near * Naidan.Ease((time - next.Time) / .085);
            }
            PaintLabel(drawing, b.Text ?? b.MouseLabel, origin, time - b.Time,
                pixelsPerDip, extraLift, b.MouseLabel != null, b.Time - b.Started);
        }
    }

    private static Point BubbleOrigin(Request b)
    {
        return b.MouseLabel == null ? DeskKeys.Target(b.Cap).Point : b.Origin;
    }

    internal static void PaintLabel(DrawingContext drawing, string label, Point key, double age,
        double pixelsPerDip, double extraLift = 0, bool mouse = false, double previousAge = 0)
    {
        if (label == null || age < 0 || age >= Duration) return;

        const double scale = .765, height = 29;
        double fontSize = mouse ? 11 : 12;
        var text = new FormattedText(label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            mouse ? MouseFont : BubbleFont, fontSize, Ink, pixelsPerDip)
            { MaxTextWidth = 162, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
        double width = Math.Max(27, text.Width + 15);
        double halfWidth = width * scale / 2;
        double centerX = Naidan.Limit(key.X, 4 + halfWidth, Naidan.SceneSize - 4 - halfWidth);
        double rising = Math.Min(Duration, age + previousAge);
        double rise = 13 + 11 * Naidan.Ease(rising / .17) + 16 * (rising / Duration);
        double centerY = Math.Max(height * scale / 2 + 2, key.Y - rise * .85 - extraLift * scale);
        double pop = scale * (previousAge > 0 ? 1 + .12 * Math.Sin(Math.PI * Math.Min(1, age / .14))
            : .70 + .30 * Naidan.Ease(age / .115));
        double opacity = 1 - Naidan.Ease((age - .40) / (Duration - .40));
        drawing.PushOpacity(opacity);
        drawing.PushTransform(new MatrixTransform(pop, 0, 0, pop, centerX, centerY));
        var palette = SharedPalette;
        double x = width * .5, y = height * .5;
        var shell = new StreamGeometry();
        using (var g = shell.Open())
        {
            g.BeginFigure(new Point(0, -y), true, true);
            g.BezierTo(new Point(x * .52, -y), new Point(x * .89, -y * .49), new Point(x * .98, y * .18), true, false);
            g.BezierTo(new Point(x * 1.10, y * .78), new Point(x * .56, y), new Point(0, y), true, false);
            g.BezierTo(new Point(-x * .56, y), new Point(-x * 1.10, y * .78), new Point(-x * .98, y * .18), true, false);
            g.BezierTo(new Point(-x * .89, -y * .49), new Point(-x * .52, -y), new Point(0, -y), true, false);
        }
        drawing.PushOpacity(.79);
        drawing.DrawGeometry(palette.Face, palette.Border, shell);
        drawing.Pop();

        PaintEggEye(drawing, new Point(-4.1, -4.5));
        PaintEggEye(drawing, new Point(4.1, -4.5));
        drawing.DrawText(text, new Point(-text.Width / 2, 6.0 - text.Height / 2));
        drawing.Pop();
        drawing.Pop();
    }

    private static void PaintEggEye(DrawingContext drawing, Point center)
    {
        drawing.DrawEllipse(Iris, null, center, 2.45, 2.90);
        drawing.DrawEllipse(Eye, null, center + new Vector(.09, .24), 1.87, 2.23);
        drawing.DrawEllipse(Brushes.White, null, center + new Vector(-.53, -.73), .55, .65);
    }

    internal static string Label(int key, bool extended, bool control, bool shift, bool alt, bool win, IntPtr layout)
    {
        string label;
        if (key >= 0x30 && key <= 0x39 || key >= 0x41 && key <= 0x5a)
            label = ((char)key).ToString();
        else if (key >= 0x70 && key <= 0x87)
            label = "F" + (key - 0x6f);
        else if (key >= 0x60 && key <= 0x69)
            label = "Num" + (key - 0x60);
        else if (key == DeskKeys.NumpadEnter || (key == 0x0d && extended))
            label = "Num↵";
        else if (key >= 0xba && key <= 0xc0 || key >= 0xdb && key <= 0xde)
        {
            var mapped = MapVirtualKeyEx((uint)key, 2, layout) & 0xffff;
            label = mapped == 0 || char.IsControl((char)mapped) ? Names[key] : ((char)mapped).ToString();
        }
        else if (!Names.TryGetValue(key, out label))
        {
            if (key == 0 || key == 0xff || key == 0xe5 || key == 0xe7) return null;
            var mapped = MapVirtualKeyEx((uint)key, 2, layout) & 0xffff;
            if (mapped == 0 || char.IsControl((char)mapped)) return null;
            label = ((char)mapped).ToString();
        }
        return (control && label != "Ctrl" ? "Ctrl+" : "")
            + (shift && label != "⇧" ? "⇧+" : "")
            + (alt && label != "Alt" ? "Alt+" : "")
            + (win && label != "Win" ? "Win+" : "") + label;
    }

    internal static string LabelForCap(int cap)
    {
        var key = DeskKeys.All[cap];
        string label;
        return Names.TryGetValue(key.Code, out label) ? label : key.Name;
    }

    private static readonly Dictionary<int, string> Names = new Dictionary<int, string>
    {
        {0x08,"⌫"}, {0x09,"Tab"}, {0x0d,"↵"}, {0x10,"⇧"}, {0x11,"Ctrl"},
        {0x12,"Alt"}, {0x13,"Pause"}, {0x14,"Caps"}, {0x1b,"Esc"}, {0x20,"␣"},
        {0x21,"PgUp"}, {0x22,"PgDn"}, {0x23,"End"}, {0x24,"Home"},
        {0x25,"←"}, {0x26,"↑"}, {0x27,"→"}, {0x28,"↓"}, {0x2c,"PrtSc"},
        {0x2d,"Ins"}, {0x2e,"Del"}, {0x5b,"Win"}, {0x5c,"Win"}, {0x5d,"Menu"},
        {0x6a,"Num*"}, {0x6b,"Num+"}, {0x6d,"Num-"}, {0x6e,"Num."}, {0x6f,"Num/"},
        {0x90,"Num"}, {0x91,"ScrLk"}, {0xa0,"⇧"}, {0xa1,"⇧"},
        {0xa2,"Ctrl"}, {0xa3,"Ctrl"}, {0xa4,"Alt"}, {0xa5,"Alt"},
        {0xa6,"浏览器后退"}, {0xa7,"浏览器前进"}, {0xa8,"刷新"}, {0xac,"浏览器主页"}, {0xb4,"邮件"},
        {0xba,";"}, {0xbb,"="}, {0xbc,","}, {0xbd,"-"}, {0xbe,"."}, {0xbf,"/"}, {0xc0,"`"},
        {0xdb,"["}, {0xdc,"\\"}, {0xdd,"]"}, {0xde,"'"},
        {0xad,"静音"}, {0xae,"音量 −"}, {0xaf,"音量 +"},
        {0xb0,"下一首"}, {0xb1,"上一首"}, {0xb2,"停止播放"}, {0xb3,"播放 / 暂停"}
    };

    private static bool Down(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr processId);
    [DllImport("user32.dll")] private static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint MapVirtualKeyEx(uint key, uint mode, IntPtr layout);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
}

internal sealed class StrikeAudio : IDisposable
{
    private readonly Dictionary<string, byte[]> clips = new Dictionary<string, byte[]>();
    private readonly WaveVoice[] voices = new WaveVoice[24];
    private const int EggVoiceSamples = 44100;
    private readonly WaveVoice eggVoice = new WaveVoice(EggVoiceSamples * 4);
    private const int FrogLaughSamples = 44100 * 10;
    private readonly WaveVoice frogLaugh = new WaveVoice(FrogLaughSamples * 4);
    private WaveVoice shiftVoice, smallFrogReactionVoice;
    private double lastEggCheer = -10;
    private readonly Random random = new Random();
    private MouseAudioOutput mouseOutput;
    private int keyVariant, spaceVariant, upVariant;
    internal int KeyboardVolume = 100, MouseVolume = 100;

    internal void PlayKey(int key, bool released)
    {
        if (KeyboardVolume == 0) return;
        bool enter = key == 0x0d || key == DeskKeys.NumpadEnter;
        var name = released
            ? (key == 0x20 ? "space_up" : enter ? "enter_up" : "up" + ((upVariant++) & 3))
            : (key == 0x20 ? "space" + ((spaceVariant++) & 1)
                : enter ? "enter" : key == 0x08 ? "backspace" : "k" + ((keyVariant++) & 7));
        Play(name, (released ? .52 : .58) * Range(.93, 1.05) * KeyboardVolume / 100, Range(.985, 1.015), KeyPan(key));
    }

    internal bool TryPlayEggCheer(double now)
    {
        if (MouseVolume == 0 || now - lastEggCheer < ShiftTimeline.EggDuration) return false;
        try
        {
            var pcm = ClipSamples(GetClip("naidan-cheer"), .24 * MouseVolume / 100, 1, 0, EggVoiceSamples);
            if (!eggVoice.TryPlay(pcm)) return false;
            lastEggCheer = now;
            return true;
        }
        catch (InvalidDataException) { }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return false;
    }

    internal void StopEggCheer() { eggVoice.Stop(); lastEggCheer = -10; }

    internal bool TryPlaySmallFrogReaction(bool hop)
    {
        if (MouseVolume == 0) return false;
        const int maxSamples = 8192;
        try
        {
            var pcm = ClipSamples(GetClip(hop ? "small-frog-hop" : "small-frog-peace"),
                .24 * MouseVolume / 100, 1, 0, maxSamples);
            if (smallFrogReactionVoice == null) smallFrogReactionVoice = new WaveVoice(maxSamples * 4);
            return smallFrogReactionVoice.TryPlay(pcm);
        }
        catch (InvalidDataException) { }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return false;
    }

    internal void StopSmallFrogReaction()
    {
        if (smallFrogReactionVoice != null) smallFrogReactionVoice.Stop();
    }

    internal void PrewarmShift()
    {
        try { GetClip("naidan-cheer"); GetClip("frog-shift-laugh"); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal bool TryPlayShiftVoice(bool egg)
    {
        if (MouseVolume == 0) return false;
        try
        {
            var pcm = ClipSamples(GetClip(egg ? "naidan-cheer" : "frog-shift-laugh"),
                .24 * MouseVolume / 100, 1, 0, EggVoiceSamples);
            if (shiftVoice == null) shiftVoice = new WaveVoice(EggVoiceSamples * 4);
            return shiftVoice.TryPlay(pcm);
        }
        catch (InvalidDataException) { }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return false;
    }

    internal void StopShiftVoice()
    {
        if (shiftVoice == null) return;
        shiftVoice.Dispose();
        shiftVoice = null;
    }

    internal void PlayFrogLaugh()
    {
        if (MouseVolume == 0) return;
        try
        {
            var pcm = ClipSamples(GetClip("frog-laugh-v2"), .24 * MouseVolume / 100, 1, 0, FrogLaughSamples);
            frogLaugh.TryPlay(pcm);
        }
        catch (InvalidDataException) { }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal void StopFrogLaugh() { frogLaugh.Stop(); }

    internal void PlayMouse(int button, bool released)
    {
        if (MouseVolume == 0) return;
        // KuroCat v5.1.3 audio.ts: left has its own down sample, right/middle share
        // the alternate down sample, and all buttons share the same release sample.
        bool alternate = button >= 0;
        double rate = !released && alternate ? Range(.96, .99) : Range(.985, 1.015);
        double gain = (released ? .48 : .44) * Range(.94, 1.04) * MouseVolume / 100;
        try
        {
            byte[] clip = ClipSamples(GetClip(released ? "mouse_up0" : alternate ? "mouse_down1" : "mouse_down0"),
                gain, rate, .24);
            if (mouseOutput == null) mouseOutput = new MouseAudioOutput();
            if (!mouseOutput.TryPlay(clip)) PlayPcm(clip);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private double Range(double low, double high) { return low + (high - low) * random.NextDouble(); }

    internal void PrewarmMouse()
    {
        if (mouseOutput == null) mouseOutput = new MouseAudioOutput();
        foreach (var name in new[] { "mouse_down0", "mouse_down1", "mouse_up0" })
        {
            try { GetClip(name); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private byte[] GetClip(string name)
    {
        byte[] wav;
        if (!clips.TryGetValue(name, out wav))
        {
            wav = File.ReadAllBytes(Path.Combine(Naidan.Home, "素材", "键鼠音效", name + ".wav"));
            clips.Add(name, wav);
        }
        return wav;
    }

    private void Play(string name, double gain, double rate, double pan)
    {
        try
        {
            PlayPcm(ClipSamples(GetClip(name), gain, rate, pan));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void PlayPcm(byte[] clip)
    {
        for (int i = 0; i < voices.Length; i++)
        {
            if (voices[i] == null) voices[i] = new WaveVoice();
            if (voices[i].TryPlay(clip)) return;
        }
    }

    internal static byte[] ClipSamples(byte[] wav, double gain, double rate, double pan, int maxSamples = 4096)
    {
        if (wav.Length < 44 || BitConverter.ToUInt32(wav, 0) != 0x46464952 ||
            BitConverter.ToUInt32(wav, 8) != 0x45564157 ||
            BitConverter.ToUInt32(wav, 36) != 0x61746164 ||
            BitConverter.ToUInt16(wav, 20) != 1 || BitConverter.ToUInt16(wav, 22) != 1 ||
            BitConverter.ToUInt16(wav, 34) != 16 || BitConverter.ToInt32(wav, 24) != 44100)
            throw new InvalidDataException("Unexpected strike-sound WAV format.");
        int count = Math.Min(wav.Length - 44, BitConverter.ToInt32(wav, 40)) / 2;
        if (count <= 0 || count > maxSamples) throw new InvalidDataException("Unexpected WAV duration.");
        int frames = (int)Math.Ceiling(count / rate);
        var pcm = new byte[frames * 4];
        // KuroCat bypasses the stereo panner altogether for centered and unmapped keys.
        double angle = (1 + pan) * Math.PI / 4;
        double left = gain * (Math.Abs(pan) <= .001 ? 1 : Math.Cos(angle));
        double right = gain * (Math.Abs(pan) <= .001 ? 1 : Math.Sin(angle));
        for (int i = 0; i < frames; i++)
        {
            double at = i * rate;
            int j = Math.Min((int)at, count - 1);
            int a = BitConverter.ToInt16(wav, 44 + j * 2);
            int b = j + 1 < count ? BitConverter.ToInt16(wav, 46 + j * 2) : 0;
            double sample = a + (b - a) * (at - j);
            WriteSample(pcm, i * 4, sample * left);
            WriteSample(pcm, i * 4 + 2, sample * right);
        }
        return pcm;
    }

    private static void WriteSample(byte[] pcm, int start, double amplitude)
    {
        short sample = (short)Math.Round(amplitude);
        pcm[start] = (byte)sample;
        pcm[start + 1] = (byte)(sample >> 8);
    }
    // Default KuroCat v5.1.3 65% key centers, from keyboardLayout.ts.
    private static double KeyPan(int key)
    {
        double center;
        switch (key)
        {
            case 0x1b: case 0xc0: center = 0.5; break;
            case 0x11: case 0xa2: center = 0.625; break;
            case 0x9: center = 0.75; break;
            case 0x14: center = 0.875; break;
            case 0x10: case 0xa0: center = 1.125; break;
            case 0x31: case 0x61: case 0x70: center = 1.5; break;
            case 0x5b: case 0x5c: center = 1.875; break;
            case 0x51: center = 2; break;
            case 0x41: center = 2.25; break;
            case 0x32: case 0x62: case 0x71: center = 2.5; break;
            case 0x5a: center = 2.75; break;
            case 0x57: center = 3; break;
            case 0x12: case 0xa4: center = 3.125; break;
            case 0x53: center = 3.25; break;
            case 0x33: case 0x63: case 0x72: center = 3.5; break;
            case 0x58: center = 3.75; break;
            case 0x45: center = 4; break;
            case 0x44: center = 4.25; break;
            case 0x34: case 0x64: case 0x73: center = 4.5; break;
            case 0x43: center = 4.75; break;
            case 0x52: center = 5; break;
            case 0x46: center = 5.25; break;
            case 0x35: case 0x65: case 0x74: center = 5.5; break;
            case 0x56: center = 5.75; break;
            case 0x54: center = 6; break;
            case 0x47: center = 6.25; break;
            case 0x36: case 0x66: case 0x75: center = 6.5; break;
            case 0x42: center = 6.75; break;
            case 0x20: center = 6.875; break;
            case 0x59: center = 7; break;
            case 0x48: center = 7.25; break;
            case 0x37: case 0x67: case 0x76: center = 7.5; break;
            case 0x4e: center = 7.75; break;
            case 0x55: center = 8; break;
            case 0x4a: center = 8.25; break;
            case 0x38: case 0x68: case 0x77: center = 8.5; break;
            case 0x4d: center = 8.75; break;
            case 0x49: center = 9; break;
            case 0x4b: center = 9.25; break;
            case 0x39: case 0x69: case 0x78: center = 9.5; break;
            case 0xbc: center = 9.75; break;
            case 0x4f: center = 10; break;
            case 0x4c: center = 10.25; break;
            case 0x30: case 0x60: case 0x79: case 0xa3: case 0xa5: center = 10.5; break;
            case 0x6e: case 0xbe: center = 10.75; break;
            case 0x50: center = 11; break;
            case 0xba: center = 11.25; break;
            case 0x23: case 0x25: case 0x6d: case 0x7a: case 0xbd: center = 11.5; break;
            case 0x6f: case 0xbf: center = 11.75; break;
            case 0xdb: center = 12; break;
            case 0xde: center = 12.25; break;
            case 0x22: case 0x28: case 0x6b: case 0x7b: case 0x7c: case 0x7d: case 0x7e: case 0x7f: case 0x80: case 0x81: case 0x82: case 0x83: case 0x84: case 0x85: case 0x86: case 0x87: case 0xbb: center = 12.5; break;
            case 0xdd: center = 13; break;
            case 0x21: case 0x26: center = 13.5; break;
            case 0xa1: center = 13.625; break;
            case 0xd: case DeskKeys.NumpadEnter: center = 13.875; break;
            case 0x8: case 0x2e: center = 14; break;
            case 0x24: case 0x2d: case 0xdc: center = 14.25; break;
            case 0x27: center = 14.5; break;
            default: return 0;
        }
        return (center / 15 * 2 - 1) * .35;
    }

    private void StopMouse()
    {
        if (mouseOutput == null) return;
        mouseOutput.Dispose();
        mouseOutput = null;
    }

    internal void Hush(bool stopCharacterVoices = true)
    {
        StopShiftVoice();
        if (stopCharacterVoices)
        {
            StopEggCheer();
            StopFrogLaugh();
        }
        StopMouse();
        foreach (var voice in voices) if (voice != null) voice.Stop();
    }

    public void Dispose()
    {
        StopShiftVoice();
        eggVoice.Dispose();
        frogLaugh.Dispose();
        if (smallFrogReactionVoice != null) smallFrogReactionVoice.Dispose();
        StopMouse();
        foreach (var voice in voices) if (voice != null) voice.Dispose();
    }
}

// WinMM gives each voice its own shared-mode stream, so a mouse click need not cut off a key.
internal sealed class WaveVoice : IDisposable
{
    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WaveFormat
    {
        internal ushort Format, Channels;
        internal uint Rate, BytesPerSecond;
        internal ushort BlockAlign, Bits, Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        internal IntPtr Data;
        internal uint Length, Recorded;
        internal IntPtr User;
        internal uint Flags, Loops;
        internal IntPtr Next, Reserved;
    }

    private static readonly uint HeaderSize = (uint)Marshal.SizeOf(typeof(WaveHeader));
    private static readonly int FlagsOffset = Marshal.OffsetOf(typeof(WaveHeader), "Flags").ToInt32();
    private IntPtr output, header, data;
    private readonly int bufferSize;
    private bool prepared;

    internal WaveVoice(int bufferSize = 18432) { this.bufferSize = bufferSize; }

    internal bool TryPlay(byte[] pcm)
    {
        if (pcm.Length == 0 || pcm.Length > bufferSize) return false;
        if (output == IntPtr.Zero)
        {
            var format = new WaveFormat { Format = 1, Channels = 2, Rate = 44100,
                BytesPerSecond = 176400, BlockAlign = 4, Bits = 16 };
            if (waveOutOpen(out output, uint.MaxValue, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0)
            {
                output = IntPtr.Zero;
                return false;
            }
            header = Marshal.AllocHGlobal((int)HeaderSize);
            data = Marshal.AllocHGlobal(bufferSize);
        }
        if (prepared)
        {
            if ((Marshal.ReadInt32(header, FlagsOffset) & 1) == 0) return false;
            if (waveOutUnprepareHeader(output, header, HeaderSize) != 0) return false;
            prepared = false;
        }
        Marshal.Copy(pcm, 0, data, pcm.Length);
        Marshal.StructureToPtr(new WaveHeader { Data = data, Length = (uint)pcm.Length }, header, false);
        if (waveOutPrepareHeader(output, header, HeaderSize) != 0) return false;
        prepared = true;
        if (waveOutWrite(output, header, HeaderSize) == 0) return true;
        Stop();
        return false;
    }

    internal void Stop()
    {
        if (output == IntPtr.Zero || !prepared) return;
        waveOutReset(output);
        if (waveOutUnprepareHeader(output, header, HeaderSize) == 0) prepared = false;
    }

    public void Dispose()
    {
        if (output == IntPtr.Zero) return;
        Stop();
        if (waveOutClose(output) != 0) return;
        Marshal.FreeHGlobal(header);
        Marshal.FreeHGlobal(data);
        output = header = data = IntPtr.Zero;
    }

    [DllImport("winmm.dll")] private static extern uint waveOutOpen(out IntPtr handle, uint device,
        ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll")] private static extern uint waveOutPrepareHeader(IntPtr handle, IntPtr header, uint size);
    [DllImport("winmm.dll")] private static extern uint waveOutUnprepareHeader(IntPtr handle, IntPtr header, uint size);
    [DllImport("winmm.dll")] private static extern uint waveOutWrite(IntPtr handle, IntPtr header, uint size);
    [DllImport("winmm.dll")] private static extern uint waveOutReset(IntPtr handle);
    [DllImport("winmm.dll")] private static extern uint waveOutClose(IntPtr handle);
}
// Dedicated shared-mode output for mouse clicks. Keep the stream open across the very
// short samples, and reconnect if Windows changes or invalidates the output device.
internal sealed class MouseAudioOutput : IDisposable
{
    private sealed class Clip
    {
        internal byte[] Pcm;
        internal int Offset;
    }

    private readonly object gate = new object();
    private readonly AutoResetEvent wake = new AutoResetEvent(false);
    private readonly Queue<byte[]> pending = new Queue<byte[]>();
    private bool closed;
    private bool ready;

    internal MouseAudioOutput()
    {
        var thread = new Thread(Run) { IsBackground = true, Name = "Naidan mouse audio" };
        thread.Start();
    }

    internal bool TryPlay(byte[] pcm)
    {
        lock (gate)
        {
            if (closed || !ready || pending.Count >= 32) return false;
            pending.Enqueue(pcm);
            wake.Set();
            return true;
        }
    }

    private bool IsClosed
    {
        get { lock (gate) return closed; }
    }

    private void Run()
    {
        try
        {
            while (!IsClosed)
            {
                try { Render(); }
                catch (COMException) { }
                catch (InvalidCastException) { }
                finally
                {
                    lock (gate) { ready = false; pending.Clear(); }
                }
                if (!IsClosed) wake.WaitOne(300);
            }
        }
        finally { wake.Dispose(); }
    }

    private void Render()
    {
        var devices = (DeviceEnumerator)new MMDeviceEnumerator();
        AudioDevice device = null;
        AudioClient client = null;
        RenderClient renderer = null;
        bool started = false;
        try
        {
            devices.GetDefaultAudioEndpoint(0, 1, out device);
            string endpoint;
            device.GetId(out endpoint);
            var iid = typeof(AudioClient).GUID;
            object obj;
            device.Activate(ref iid, 23, IntPtr.Zero, out obj);
            client = (AudioClient)obj;
            var format = new PcmFormat { Tag = 1, Channels = 2, SamplesPerSec = 44100,
                BytesPerSec = 176400, BytesPerFrame = 4, Bits = 16 };
            var session = Guid.Empty;
            // Shared event-driven output. Windows converts to the endpoint format if needed.
            client.Initialize(0, 0x88040000u, 0, 0, ref format, ref session);
            uint bufferFrames;
            client.GetBufferSize(out bufferFrames);
            long period, minimum;
            client.GetDevicePeriod(out period, out minimum);
            uint target = Math.Min(bufferFrames, (uint)Math.Max(1, Math.Ceiling(period * .00882)));
            iid = typeof(RenderClient).GUID;
            client.GetService(ref iid, out obj);
            renderer = (RenderClient)obj;
            var playing = new List<Clip>();
            var samples = new short[target * 2];
            using (var eventReady = new AutoResetEvent(false))
            {
                client.SetEventHandle(eventReady.SafeWaitHandle.DangerousGetHandle());
                var waits = new WaitHandle[] { wake, eventReady };
                Fill(client, renderer, target, playing, samples);
                client.Start();
                started = true;
                try
                {
                    lock (gate) { if (!closed) ready = true; }
                    var check = Stopwatch.StartNew();
                    while (!IsClosed)
                    {
                        WaitHandle.WaitAny(waits, 100);
                        if (IsClosed) break;
                        if (check.ElapsedMilliseconds >= 1500)
                        {
                            AudioDevice current = null;
                            try
                            {
                                devices.GetDefaultAudioEndpoint(0, 1, out current);
                                string id;
                                current.GetId(out id);
                                if (id != endpoint) break;
                            }
                            finally { Release(current); }
                            check.Restart();
                        }
                        Fill(client, renderer, target, playing, samples);
                    }
                }
                finally
                {
                    started = false;
                    try { client.Stop(); }
                    catch (COMException) { }
                }
            }
        }
        finally
        {
            if (started) { try { client.Stop(); } catch (COMException) { } }
            Release(renderer);
            Release(client);
            Release(device);
            Release(devices);
        }
    }

    private void Fill(AudioClient client, RenderClient renderer, uint target, List<Clip> playing, short[] samples)
    {
        uint padded;
        client.GetCurrentPadding(out padded);
        if (padded >= target) return;
        int frames = (int)(target - padded);
        lock (gate)
        {
            while (playing.Count < 32 && pending.Count != 0)
                playing.Add(new Clip { Pcm = pending.Dequeue() });
        }
        bool silent = playing.Count == 0;
        IntPtr buffer;
        renderer.GetBuffer((uint)frames, out buffer);
        if (!silent)
        {
            for (int i = 0; i < frames; i++)
            {
                int left = 0, right = 0;
                for (int j = playing.Count - 1; j >= 0; j--)
                {
                    var clip = playing[j];
                    left += BitConverter.ToInt16(clip.Pcm, clip.Offset);
                    right += BitConverter.ToInt16(clip.Pcm, clip.Offset + 2);
                    clip.Offset += 4;
                    if (clip.Offset >= clip.Pcm.Length) playing.RemoveAt(j);
                }
                samples[i * 2] = (short)Math.Min(short.MaxValue, Math.Max(short.MinValue, left));
                samples[i * 2 + 1] = (short)Math.Min(short.MaxValue, Math.Max(short.MinValue, right));
            }
            Marshal.Copy(samples, 0, buffer, frames * 2);
        }
        renderer.ReleaseBuffer((uint)frames, silent ? 2u : 0u);
    }

    private static void Release(object value)
    {
        if (value != null) Marshal.ReleaseComObject(value);
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (closed) return;
            closed = true;
            pending.Clear();
            wake.Set();
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct PcmFormat
    {
        internal ushort Tag, Channels;
        internal uint SamplesPerSec, BytesPerSec;
        internal ushort BytesPerFrame, Bits, Extra;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface DeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, int mask, out IntPtr unused);
        void GetDefaultAudioEndpoint(int flow, int role, out AudioDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface AudioDevice
    {
        void Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
        void OpenPropertyStore(int access, out IntPtr unused);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface AudioClient
    {
        void Initialize(int mode, uint flags, long duration, long period, ref PcmFormat format, ref Guid session);
        void GetBufferSize(out uint frames);
        void GetStreamLatency(out long latency);
        void GetCurrentPadding(out uint frames);
        void IsFormatSupported(int mode, IntPtr format, out IntPtr closest);
        void GetMixFormat(out IntPtr format);
        void GetDevicePeriod(out long period, out long minimum);
        void Start();
        void Stop();
        void Reset();
        void SetEventHandle(IntPtr ready);
        void GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
    }

    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface RenderClient
    {
        void GetBuffer(uint frames, out IntPtr buffer);
        void ReleaseBuffer(uint frames, uint flags);
    }
}

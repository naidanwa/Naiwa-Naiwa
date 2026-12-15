using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class ShiftTimeline
{
    internal const double Duration = 2.30;
    internal const double EggDuration = 40439d / 44100;
    internal const double FrogDuration = .55;
    internal static double EggCue(bool toEgg) { return toEgg ? .25 : 1.10; }
    internal static double FrogCue(bool toEgg) { return toEgg ? 1.205 : .30; }
    internal static double Ease(double t, double start, double end) { return Naidan.Ease((t - start) / (end - start)); }
    internal static double To(double a, double b, double t) { return a + (b - a) * t; }
    internal static double Bump(double t, double start, double end, double rise)
    {
        if (t <= start || t >= end) return 0;
        return rise * Math.Sin(Math.PI * (t - start) / (end - start));
    }
    internal struct Actor
    {
        internal double X, Y, Scale, Tilt, Gaze, Pitch, Turn, Seat, Work, Smile, Close;
        internal bool Visible;
    }
    internal static Actor Sample(bool toEgg, bool frog, double elapsed, bool desk)
    {
        double t = Naidan.Limit(elapsed, 0, Duration);
        var a = new Actor { Scale = 1, Seat = desk ? 1 : 0, Visible = true };
        if (toEgg && frog)
        {
            double exit = Ease(t, 1.755, 2.10);
            a.X = -138 * exit; a.Scale = To(1, .12, exit);
            a.Y = -7 * exit - Bump(t, 1.76, 2.10, 4);
            a.Gaze = .86 * Ease(t, .29, .47) * (1 - Ease(t, 1.72, 1.83)) - .52 * exit;
            a.Turn = .75 * Ease(t, .39, .72) * (1 - Ease(t, 1.75, 1.95)) - .65 * exit;
            a.Tilt = -3.4 * exit; a.Smile = Ease(t, .71, 1.20) * (1 - exit * .4);
            a.Work = 1 - Ease(t, 0, .245);
            if (desk) a.Seat = 1 - .65 * exit;
            a.Visible = t < 2.10;
        }
        else if (toEgg)
        {
            double peek = Ease(t, 0, .29), advance = Ease(t, 1.69, 2.10), appear = Ease(t, 0, .19);
            a.X = To(116 - 51 * peek, 0, advance);
            a.Scale = To(To(.10, .82, appear), 1, advance);
            a.Y = To(12 * (1 - peek), 0, advance) - Bump(t, .62, .89, 11)
                - Bump(t, 1.69, 1.88, 11) - Bump(t, 1.88, 2.10, 9)
                - Bump(t, 2.10, 2.28, 3.5);
            a.Gaze = -.93 * (1 - Ease(t, 1.73, 2.15));
            a.Turn = -.51 * (1 - Ease(t, 1.75, 2.20));
            a.Tilt = -7 * Ease(t, .15, .34) * (1 - Ease(t, .82, 1.05)) + 3 * Bump(t, 1.69, 2.10, 1);
            a.Pitch = .27 * Bump(t, .25, .64, 1);
            a.Close = Ease(t, 1.22, 1.37) * (1 - Ease(t, 1.64, 1.79));
            a.Smile = .82 * Ease(t, 1.13, 1.36) * (1 - Ease(t, 2.08, Duration));
            a.Visible = t > 0;
        }
        else if (frog)
        {
            double peek = Ease(t, 0, .30), appear = Ease(t, 0, .20), advance = Ease(t, 1.19, 2.02);
            a.X = To(-120 + 51 * peek, 0, advance);
            a.Scale = To(To(.10, .85, appear), 1, advance);
            a.Y = To(10 * (1 - peek), 0, advance) - Bump(t, 1.24, 1.70, 5);
            a.Gaze = .93 * (1 - Ease(t, 1.55, 2.11));
            a.Turn = .74 * (1 - Ease(t, 1.58, 2.18));
            a.Tilt = 3 * (1 - Ease(t, 1.34, 2.13));
            a.Smile = .58 * Ease(t, .56, .83) * (1 - Ease(t, 2.04, Duration));
            a.Work = Ease(t, 2.02, Duration);
            if (desk) a.Seat = .64 + .36 * Ease(t, 1.55, 2.11);
            a.Visible = t > 0;
        }
        else
        {
            double exit = Ease(t, 1.12, 2.10);
            a.X = 141 * exit;
            a.Scale = To(To(1, .54, exit), .10, Ease(t, 1.96, 2.23));
            a.Y = -9 * exit - Bump(t, 1.09, 1.59, 17) - Bump(t, 1.62, 2.03, 13);
            a.Gaze = -.88 * Ease(t, .34, .55) * (1 - Ease(t, 1.23, 1.72));
            a.Turn = -.71 * Ease(t, .43, .73) * (1 - Ease(t, 1.18, 1.79)) + .69 * exit;
            a.Tilt = -6 * Bump(t, .85, 1.14, 1) + 5.2 * exit;
            a.Pitch = -.37 * Bump(t, .85, 1.14, 1);
            a.Smile = .62 * Ease(t, .86, 1.12);
            a.Visible = t < 2.23;
        }
        if (!desk)
        {
            // Different native rest heights; align feet to a common floor during contact.
            double floor = Floor(toEgg, t);
            a.Y += floor - (frog ? EggBody.FrogBase : 195);
        }
        return a;
    }
    internal static double Floor(bool toEgg, double t)
    {
        double frogFloor = EggBody.FrogBase + Naidan.FrogFreeStandOffset;
        return toEgg ? To(frogFloor, 195, Ease(t, .02, 2.12))
            : To(195, frogFloor, Ease(t, .15, 2.12));
    }
    internal static double X(Actor a, double extent, double left, double right)
    {
        double radius = a.Scale * extent;
        return Naidan.Limit(Naidan.BodyCenter + a.X, left + radius, right - radius) - Naidan.BodyCenter;
    }
}
internal sealed class ShiftScene
{
    private readonly Artwork frog, egg;
    private readonly Motion frogMotion = new Motion { FrogKeyboard = true }, eggMotion = new Motion();
    private readonly DeskArtwork desk = new DeskArtwork();
    private readonly DrawingGroup frontHands = new DrawingGroup();
    private readonly double initialFrogMouse, initialLeft, initialRight, initialReady, initialTyping, initialLook, initialPitch;
    private readonly Vector initialGaze;
    private readonly int initialLeftCap, initialRightCap;
    private readonly bool hasDesk, scheduledPreviewSpeech;
    private readonly bool docked;
    private readonly double dockFloor;
    private readonly double mouseX, mouseY;
    internal readonly bool ToEgg;
    internal readonly double LeftMargin, RightMargin;
    internal double EggStarted = -1, FrogStarted = -1;
    internal bool Secret;
    private static readonly double[] LaughEnvelope =
    {
        0.000, 0.000, 0.000, 0.000, 0.000, 0.000, 0.891, 0.915, 0.456, 0.163, 0.239, 0.414,
        0.407, 0.371, 0.355, 0.302, 0.214, 0.192, 0.196, 0.138, 0.031, 0.037, 0.036, 0.180,
        1.000, 1.000, 0.989, 0.589, 0.284, 0.378, 0.392, 0.447, 0.366, 0.262, 0.145, 0.149,
        0.201, 0.163, 0.057, 0.004, 0.000, 0.267, 0.955, 1.000, 1.000, 1.000, 0.433, 0.212,
        0.227, 0.096, 0.002, 0.000, 0.000, 0.000, 0.000, 0.000,
    };
    private static double LaughOpening(double age)
    {
        if (age < 0 || age >= ShiftTimeline.FrogDuration) return 0;
        var pos = age * 100;
        var i = (int)pos;
        return ShiftTimeline.To(LaughEnvelope[i], LaughEnvelope[Math.Min(LaughEnvelope.Length - 1, i + 1)], pos - i);
    }
    internal ShiftScene(Artwork current, Motion pose, bool toEgg, double now, double left, double right,
        bool scheduledPreviewSpeech = false)
    {
        ToEgg = toEgg;
        this.scheduledPreviewSpeech = scheduledPreviewSpeech;
        LeftMargin = left; RightMargin = right;
        int frogIndex = Array.FindIndex(current.Roles, role => role.IsFrog);
        int eggIndex = Array.FindIndex(current.Roles, role => role.Id == "standard");
        if (frogIndex < 0 || eggIndex < 0) throw new ArgumentException("The original two roles are required.");
        hasDesk = current.ShowPeripherals;
        docked = current.Docked && !hasDesk;
        dockFloor = current.DockBaseline;
        // Daily and handoff renderers share the same graded, immutable frog textures.
        frog = new Artwork(current.Roles) { RoleIndex = frogIndex, ShowPeripherals = hasDesk };
        egg = new Artwork(current.Roles) { RoleIndex = eggIndex, ShowPeripherals = hasDesk,
            Outfit = current.Outfit, ShellColor = current.ShellColor };
        mouseX = pose.MouseX; mouseY = pose.MouseY;
        initialFrogMouse = Naidan.Ease(pose.MouseOrigin(now));
        initialLeft = pose.Left; initialRight = pose.Right;
        initialReady = pose.FrogReady; initialTyping = pose.Typing;
        initialLook = pose.LookX; initialPitch = pose.LookY; initialGaze = pose.Gaze;
        initialLeftCap = pose.LeftCap; initialRightCap = pose.RightCap;
    }
    internal void CancelSpeech() { EggStarted = FrogStarted = -1; }

    private double SpeechAge(double elapsed, bool egg)
    {
        double actual = egg ? EggStarted : FrogStarted;
        if (actual >= 0) return elapsed - actual;
        return scheduledPreviewSpeech ? elapsed - (egg ? ShiftTimeline.EggCue(ToEgg) : ShiftTimeline.FrogCue(ToEgg)) : -10;
    }

    internal void Paint(DrawingContext dc, double elapsed)
    {
        var f = ShiftTimeline.Sample(ToEgg, true, elapsed, hasDesk);
        var e = ShiftTimeline.Sample(ToEgg, false, elapsed, hasDesk);
        if (docked)
        {
            // Keep both roles on the original screen-space dock line until the app commits the role.
            double correction = dockFloor - ShiftTimeline.Floor(ToEgg, elapsed);
            f.Y += correction; e.Y += correction;
        }
        double frogAge = SpeechAge(elapsed, false);
        double eggAge = SpeechAge(elapsed, true);
        double laugh = Secret ? 0 : LaughOpening(frogAge);
        double laughBeat = Secret ? 0 : Breathe(frogAge);
        f.Pitch -= .38 * laughBeat;
        f.Tilt += (ToEgg ? -1.9 : 1.7) * laughBeat;
        f.Y -= 1.9 * laughBeat;
        f.Close = .76 * laughBeat;
        SetPose(frogMotion, f, elapsed, true);
        SetPose(eggMotion, e, elapsed, false);
        frogMotion.FrogLaughMouth = laugh * .81;
        frogMotion.PatContent = Secret || frogMotion.FrogLaughMouth > .045 ? 0 : .57 * f.Smile;
        frogMotion.Clap = .14 * f.Smile + .10 * laughBeat;
        frogMotion.PatNod = -.49 * laughBeat;
        frogMotion.Sitting = 0;
        eggMotion.EggVoiceAt = Secret || eggAge < 0 || eggAge >= ShiftTimeline.EggDuration + .055 ? -10 : elapsed - eggAge;
        eggMotion.ShiftEggSmile = Secret ? 0 : e.Smile;
        // Outgoing body remains in front until its path clears, never flip a shared silhouette.
        bool eggFront = !ToEgg && e.Visible;
        using (var hands = frontHands.Open())
        {
            if (eggFront)
            {
                DrawRole(dc, frog, frogMotion, f, elapsed, true);
                DrawRole(dc, egg, eggMotion, e, elapsed, false);
            }
            else
            {
                DrawRole(dc, egg, eggMotion, e, elapsed, false);
                DrawRole(dc, frog, frogMotion, f, elapsed, true, hands);
            }
        }
        if (hasDesk) desk.PaintShiftHardware(dc, mouseX, mouseY);
        dc.DrawDrawing(frontHands);
    }
    private static double Breathe(double age)
    {
        double opening = LaughOpening(age), tail = LaughOpening(age - .035);
        return Math.Min(1, (opening + tail) * .80);
    }
    private void SetPose(Motion m, ShiftTimeline.Actor a, double t, bool isFrog)
    {
        double old = (ToEgg == isFrog) ? 1 - ShiftTimeline.Ease(t, 0, .31) : 0;
        m.Gaze = new Vector(a.Gaze + initialGaze.X * old, initialGaze.Y * old);
        m.LookX = a.Turn + initialLook * old; m.LookY = a.Pitch + initialPitch * old;
        m.Tilt = a.Tilt; m.PasswordLids = Secret ? 1 : 0;
        m.HeavyLids = Secret ? 1 : a.Close;
        m.MouseX = mouseX; m.MouseY = mouseY;
        if (!isFrog) return;
        m.LeftCap = ToEgg ? initialLeftCap : DeskKeys.HomeLeft;
        m.RightCap = ToEgg ? initialRightCap : DeskKeys.HomeRight;
        m.Left = initialLeft * (ToEgg ? a.Work : 0);
        m.Right = initialRight * (ToEgg ? a.Work : 0);
        m.FrogReady = ToEgg ? initialReady * a.Work : .80 * a.Work;
        m.Typing = ToEgg ? initialTyping * a.Work : 0;
        m.ShiftFrogMouse = (ToEgg ? initialFrogMouse : Naidan.Ease(.67)) * a.Work;
    }
    private void DrawRole(DrawingContext dc, Artwork a, Motion m, ShiftTimeline.Actor p, double t, bool isFrog,
        DrawingContext hands = null)
    {
        if (!p.Visible) return;
        double extent = isFrog ? 78 : (a.Outfit == EggOutfit.Angel ? 102 : 84);
        double x = ShiftTimeline.X(p, extent, -LeftMargin, Naidan.SceneSize + RightMargin);
        // Upper-screen headroom also accounts for the angel halo while the egg rebounds.
        double y = Math.Max(p.Y, docked ? -95 : -26);
        var transform = new MatrixTransform(p.Scale, 0, 0, p.Scale,
            Naidan.BodyCenter * (1 - p.Scale) + x,
            (isFrog ? EggBody.FrogBase : 195) * (1 - p.Scale) + y);
        dc.PushTransform(transform);
        if (hands != null) hands.PushTransform(transform);
        a.Paint(dc, m, t, true, p.Seat, hands);
        if (hands != null) hands.Pop();
        dc.Pop();
    }
    internal static void Export(string directory, Artwork original, bool extra)
    {
        var versions = extra ? new[] { .40, 1.0, 3.0 } : new[] { 1.0 };
        foreach (var toEgg in new[] { true, false })
        foreach (var fps in new[] { 30, 60 })
        foreach (var hasDesk in new[] { true, false })
        foreach (var size in versions)
        {
            if (extra && Math.Abs(size - 1) < .01) continue;
            var assets = new Artwork(original.Roles) { ShowPeripherals = hasDesk,
                Outfit = extra ? (size > 1 ? EggOutfit.Angel : EggOutfit.Christmas) : EggOutfit.Plain,
                ShellColor = extra ? (size > 1 ? EggColor.Strawberry : EggColor.Mint) : EggColor.Original };
            var motion = new Motion { FrogReady = .75, MouseReach = .67 };
            double left = extra && size > 1 ? 0 : 120, right = extra && size < 1 ? 0 : 120;
            var scene = new ShiftScene(assets, motion, toEgg, 0, left, right, true);
            var name = (toEgg ? "frog-to-egg" : "egg-to-frog") + "-" + fps +
                (hasDesk ? "" : "-no-desk") + (extra ? "-scale-" + (int)(50 * size) : "");
            var path = Path.Combine(directory, name);
            Directory.CreateDirectory(path);
            double sceneWidth = Naidan.SceneSize + left + right, sceneHeight = Naidan.SceneSize + Naidan.TopClearance;
            double factor = size * 2;
            int frames = (int)Math.Round(ShiftTimeline.Duration * fps);
            for (int frame = 0; frame < frames; frame++)
            {
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.PushTransform(new MatrixTransform(factor, 0, 0, factor, left * factor, Naidan.TopClearance * factor));
                    scene.Paint(dc, frame / (double)fps);
                    dc.Pop();
                }
                var bitmap = new RenderTargetBitmap((int)Math.Ceiling(sceneWidth * factor),
                    (int)Math.Ceiling(sceneHeight * factor), 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(visual);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using (var output = File.Create(Path.Combine(path, "frame" + frame.ToString("D4", CultureInfo.InvariantCulture) + ".png")))
                    encoder.Save(output);
            }
        }
    }
}

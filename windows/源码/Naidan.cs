using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

internal static class Naidan
{
#if MODERN_PREVIEW
    internal const string AppName = "奶蛙 · Win10 / Win11 预览";
    internal const string DataFolder = "NaidanWindowsModernPreview";
#elif COMPANION_PREVIEW
    internal const string AppName = "奶蛙 · 陪伴预览";
    internal const string DataFolder = "NaidanCompanionPreview";
#else
    internal const string AppName = "奶蛙桌宠";
    internal const string DataFolder = "NaidanDesktopPet";
#endif
    internal const string Version = "0.4.0-preview";
    internal const int SceneSize = 240, TopClearance = 48;
    internal const double BodyCenter = 135;
    // Preserve the seated workspace, and keep the standing frog's upper body near it.
    internal const double FrogFreeStandOffset = 46;
    internal static readonly string Home = AppDomain.CurrentDomain.BaseDirectory;

    [STAThread]
    private static void Main(string[] args)
    {
        if (!File.Exists(Path.Combine(Home, "素材", "body-standard.png")))
        {
            MessageBox.Show("缺少角色素材，请先按 README 生成示例资源或放入已获授权的完整素材包。", AppName);
            return;
        }
#if COMPANION_PREVIEW
        // This binary is a standalone preview irrespective of its filename or arguments.
        // The normal settings, mutex, export paths and instance remain untouched.
        bool acquired;
        using (var instance = new System.Threading.Mutex(true, "Local\\" + DataFolder, out acquired))
        {
            if (!acquired) return;
            var app = new Application();
            var assets = new Artwork();
            int frog = Array.FindIndex(assets.Roles, role => role.IsFrog);
            if (frog >= 0) assets.SwitchRole(frog);
            var pet = new PetWindow(assets);
            pet.Loaded += (s, e) => pet.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                new Action(pet.OpenCompanionPreview));
            app.Run(pet);
        }
#else
        var assets = new Artwork();
        if (args.Length == 2 && (args[0] == "--preview-shifts" || args[0] == "--preview-shifts-qa"))
        {
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            ShiftScene.Export(args[1], assets, args[0] == "--preview-shifts-qa");
            return;
        }
        if (args.Length == 2 && args[0] == "--preview")
        {
            RenderPreviews(args[1], assets);
            return;
        }
        bool acquired;
        bool handoffTest = args.Length == 1 && args[0] == "--handoff-test";
        using (var instance = new System.Threading.Mutex(true,
            handoffTest ? "Local\\NaidanHandoffPreview" : "Local\\NaidanDesktopPet", out acquired))
        {
            if (!acquired) return;
            var app = new Application();
            var testPath = handoffTest ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NaidanHandoffPreview", "position.txt") : null;
            var pet = new PetWindow(assets, testPath);
            if (args.Length == 1 && args[0] == "--settings")
                pet.Loaded += (s, e) => pet.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(pet.OpenSettings));
            app.Run(pet);
        }
#endif
    }

    private static void RenderPreviews(string directory, Artwork assets)
    {
        foreach (var demo in new[] { "typing", "cursor", "function-keys" })
        {
            var path = Path.Combine(directory, demo);
            Directory.CreateDirectory(path);
            var motion = new Motion();
            var functionDemo = demo == "function-keys";
            var beats = functionDemo ? new[] { 10, 26, 42, 58, 74, 90, 106, 122, 138 }
                : new[] { 16, 30, 43, 63, 67, 71, 75, 79, 83, 87, 91, 95, 99 };
            var keys = functionDemo ? new[] { 0x1B, 0x70, 0x75, 0x7B, 0x87, 0x24, 0x25, 0x67, DeskKeys.NumpadEnter }
                : new[] { 0x41, 0x0d, 0x26, 0x48, 0x45, 0x4c, 0x4c, 0x4f, 0x20, 0x4e, 0x41, 0x49, 0x53 };
            string shownKey = null;
            double shownAt = -1;
            int shownCap = DeskKeys.HomeLeft;
            for (var frame = 0; frame < 150; frame++)
            {
                var time = frame / 30.0;
                double x = 0, y = 0, near = 0;
                var beat = demo != "cursor" ? Array.IndexOf(beats, frame) : -1;
                if (beat >= 0)
                {
                    shownCap = motion.Key(time, DeskKeys.ForKey(keys[beat]));
                    shownKey = KeyBubble.Label(keys[beat], false, !functionDemo && beat == keys.Length - 1,
                        false, false, false, IntPtr.Zero);
                    shownAt = time;
                }
                if (demo == "cursor")
                {
                    if (time > .47 && time < 3.18)
                    {
                        x = Math.Sin(time * 3.0);
                        y = Math.Cos(time * 2.4) * .48;
                        motion.MoveMouse(time, Math.Cos(time * 3.0) * 8, -Math.Sin(time * 2.4) * 4);
                    }
                    if (frame == 53) motion.ClickMouse(time, -1);
                    if (frame == 79) motion.ClickMouse(time, 1);
                }
                motion.Update(time, x, y, near);
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(36, 38, 42)), null,
                        new Rect(0, 0, SceneSize, SceneSize));
                    assets.Paint(dc, motion, time);
                    KeyBubble.PaintLabel(dc, shownKey, DeskKeys.Target(shownCap).Point, time - shownAt, 2);
                }
                var bitmap = new RenderTargetBitmap(SceneSize * 2, SceneSize * 2, 192, 192, PixelFormats.Pbgra32);
                bitmap.Render(visual);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using (var output = File.Create(Path.Combine(path, frame.ToString("D4") + ".png")))
                    encoder.Save(output);
            }
        }
        PetSettings.RenderWardrobeSheet(assets, directory);
    }

    internal static double Limit(double value, double min, double max)
    {
        return Math.Min(max, Math.Max(min, value));
    }

    internal static double Ease(double value)
    {
        value = Limit(value, 0, 1);
        return value * value * (3 - 2 * value);
    }
}

internal sealed class Motion
{
    internal readonly SiliconePress Squeeze = new SiliconePress();
    internal Vector Gaze;
    internal double Left, Right, LeftPress, RightPress, LookX, LookY, Sleep;
    internal int LeftCap = DeskKeys.HomeLeft, RightCap = DeskKeys.HomeRight;
    internal double MouseReach, MouseX, MouseY, MousePress;
    internal int MouseButton = -1;
    internal double Tilt, Stretch = 1, Lift, Clap, TouchLeft, TouchRight;
    internal double EggVoiceAt = -10;
    internal double PatZoom, PatTurn, PatDodge, PatSquint, PatBlink, PatSmile, PatShy, PatEyeAway;
    internal double PatNod, PatSettle, PatLid, PatSmileCorner, PatContent, PatLegTurn;
    internal bool Dragging;
    internal double DragLean;
    internal Point GrabPoint;
    internal double GrabAmount, GrabSwing, GrabLanding;
    private bool grabActive;
    private double grabStarted = -10, grabReleased = -10, grabAtRelease;
    private const double GrabLiftTime = .23, GrabReleaseTime = .28;
    private double grabLastStep = -1, grabLastMove = -10, grabDrive, grabSwingSpeed;

    internal bool FrogKeyboard;
    internal bool SmallFrogKeyboard;
    internal bool OnLedge;
    internal double LedgeRest;
    // Password focus only affects eyelids; don't alter the character's limb pose.
    internal double PasswordLids;
    private double lidProgress, lidAt = -1;
    internal void UpdatePasswordLids(double now, bool close)
    {
        double dt = lidAt < 0 ? 0 : Naidan.Limit(now - lidAt, 0, .05);
        lidAt = now;
        lidProgress = Naidan.Limit(lidProgress + (close ? dt / .14 : -dt / .18), 0, 1);
        PasswordLids = Naidan.Ease(lidProgress);
    }
    internal double FrogReady, Typing, BellyRub, Sitting, Drowsy, Yawn, HeavyLids;
    private double lastUpdate = -1, mouseAtKey;
    internal double FrogMouse;
    internal double ShiftFrogMouse, FrogLaughMouth, ShiftEggSmile;
    internal double MouseOrigin(double time) { return time - lastLeft < FrogContactTime ? mouseAtKey : MouseReach; }
    private double lastEnter = -10, lastErase = -10, leftRepeat = -10, rightRepeat = -10, cadence;
    private const double FrogContactTime = .155, FrogReleaseTime = .261, FrogKeyCycle = .425;
    private const double RepeatHold = .22, RepeatCycle = RepeatHold + FrogKeyCycle - FrogReleaseTime;
    private double LeftHandFreeAt { get { return Math.Max(lastLeft + FrogKeyCycle, leftRepeat + RepeatCycle); } }
    private const double FrogWakeTime = .26;
    internal const double FrogPatZoomTime = .45;
    private const double FrogPatReturnTime = 5.37, FrogPatDuration = 6;
    private int hand = 1;
    private double lastKey = -10, lastBeat = -10, lastAction, released = -10;
    private double tap = -10, cheer = -10;
    private int tapSide;
    private double lastLeft = -10, lastRight = -10, lastMouse = -10, mouseClick = -10;
    private double mouseTargetX, mouseTargetY, mouseImpactAt = -10;
    internal double MouseImpact(double time) { return Press(time - mouseImpactAt); }
    private double frogWakeStarted = -1, frogWakeFrom;
    private double frogPat = -10, frogPatReturn = double.PositiveInfinity;
    private double frogRub, frogRubAt = -10, frogRubFrame = -10;
    private int phraseLength;
    private readonly double[] capPulse = new double[DeskKeys.All.Length];

    internal Motion()
    {
        ResetCapPulses();
    }

    private void ResetCapPulses()
    {
        for (var i = 0; i < capPulse.Length; i++) capPulse[i] = -10;
    }

    internal int Key(double time, int cap = -1)
    {
        if (time - lastKey > 0.4) phraseLength = 0;
        cadence = Naidan.Ease((.32 - (time - lastKey)) / .19);
        phraseLength++;
        lastKey = lastAction = time;
        double split = FrogKeyboard || SmallFrogKeyboard ? Naidan.BodyCenter : DeskArtwork.Keyboard.Left + DeskArtwork.Keyboard.Width / 2;
        double keyX = cap >= 0 ? DeskKeys.Target(cap).Point.X : split;
        var next = cap >= 0 ? (keyX < split ? -1 : 1) : -hand;
        if (FrogKeyboard && phraseLength > 1 && cap >= 0
            && Math.Abs(keyX - split) < 7
            && time - (hand > 0 ? lastLeft : lastRight) >= FrogKeyCycle) next = -hand;
        if (MouseReach > (FrogKeyboard ? .12 : .27) && (!FrogKeyboard || keyX >= split - 7))
            next = 1;
        if (cap < 0) cap = next < 0 ? DeskKeys.HomeLeft : DeskKeys.HomeRight;
        if (Dragging) return cap;
        capPulse[DeskKeys.Target(cap).Cap] = time;
        if (time - cheer < 1.05) return cap;
        if (FrogPatPlaying(time))
        {
            frogPatReturn = Math.Min(frogPatReturn, time);
            return cap;
        }
        if (FrogKeyboard && Sleep <= .21)
        {
            if (DeskKeys.Matches(cap, 0x0D) || cap == DeskKeys.ForKey(DeskKeys.NumpadEnter)) lastEnter = time;
            if (DeskKeys.Matches(cap, 0x08)) lastErase = time;
            // Repeat from the same cap while the palm is still there. Never restart the arm in mid-stroke.
            double lastHit = next < 0 ? Math.Max(lastLeft, leftRepeat) : Math.Max(lastRight, rightRepeat);
            if (cap == (next < 0 ? LeftCap : RightCap) && time - lastHit < RepeatHold)
            {
                if (next < 0) leftRepeat = time; else rightRepeat = time;
                return cap;
            }
            if (time - (next < 0 ? leftRepeat : rightRepeat) < RepeatCycle) return cap;
        }
        double handInterval = FrogKeyboard ? FrogKeyCycle : .247;
        if ((FrogKeyboard && Sleep > .21) || (!FrogKeyboard && time - lastBeat < .147)
            || time - (next < 0 ? lastLeft : lastRight) < handInterval)
            return cap;

        hand = next;
        lastBeat = time;
        if (hand < 0)
        {
            mouseAtKey = MouseReach;
            lastLeft = time;
            leftRepeat = -10;
            LeftCap = cap;
        }
        else
        {
            lastRight = time;
            rightRepeat = -10;
            RightCap = cap;
        }
        return cap;
    }

    internal int KeyWithoutKeyboard(double time, int cap)
    {
        Wake(time);
        if (FrogPatPlaying(time)) frogPatReturn = Math.Min(frogPatReturn, time);
        return cap < 0 ? DeskKeys.HomeLeft : cap;
    }

    internal void ClearKeyboard()
    {
        lastKey = lastBeat = lastLeft = lastRight = -10;
        lastEnter = lastErase = leftRepeat = rightRepeat = -10;
        Typing = 0;
        Left = Right = LeftPress = RightPress = FrogReady = 0;
        phraseLength = 0;
        ResetCapPulses();
    }

    internal double CapDepth(int index, double time)
    {
        var handDepth = Math.Max(DeskKeys.Target(LeftCap).Cap == index ? LeftPress : 0,
            DeskKeys.Target(RightCap).Cap == index ? RightPress : 0);
        return Math.Max(handDepth, Press(time - capPulse[index]));
    }

    internal void ClearPeripherals()
    {
        ClearKeyboard();
        lastMouse = mouseClick = -10;
        mouseImpactAt = -10;
        MouseReach = MousePress = MouseX = MouseY = mouseTargetX = mouseTargetY = 0;
    }

    internal void MoveMouse(double time, double dx, double dy, bool showPeripherals = true)
    {
        lastMouse = lastAction = time;
        if (!showPeripherals) return;
        mouseTargetX = Naidan.Limit(mouseTargetX + dx * .18, -8, 8);
        mouseTargetY = Naidan.Limit(mouseTargetY + dy * .17, -5, 5);
    }

    internal void ClickMouse(double time, int button)
    {
        lastMouse = lastAction = time;
        double reachStart = FrogKeyboard ? Math.Max(time, LeftHandFreeAt) : time;
        if (FrogPatPlaying(time))
        {
            frogPatReturn = Math.Min(frogPatReturn, time);
            reachStart = Math.Max(reachStart, frogPatReturn + .25);
        }
        if (FrogKeyboard && Sleep > .21) reachStart = Math.Max(reachStart, time + FrogWakeTime);
        var contact = reachStart + (MouseReach < .8 ? .18 : .035);
        mouseClick = mouseClick > time ? Math.Min(mouseClick, contact) : contact;
        mouseImpactAt = time;
        MouseButton = button;
    }

    internal void Touch(double time, int side)
    {
        tap = lastAction = time;
        tapSide = side;
    }

    private double hoverPettingAt = -10, hoverPettingEnded = -10;

    internal void SetPettingContact(double time, bool touching, int side)
    {
        bool wasTouching = double.IsPositiveInfinity(hoverPettingEnded);
        if (touching && !wasTouching)
        {
            hoverPettingAt = time;
            hoverPettingEnded = double.PositiveInfinity;
        }
        else if (!touching && wasTouching)
            hoverPettingEnded = time;

        if (touching && (!wasTouching || GreetingAge(time) >= 1.20))
            Touch(time, side);
    }

    internal double GreetingAge(double time) { return time - tap; }
    internal double PetStartAge(double time)
    {
        return double.IsPositiveInfinity(hoverPettingEnded) ? time - hoverPettingAt : 10;
    }
    internal double CelebrateAge(double time) { return time - cheer; }
    internal double Petting(double time)
    {
        double age = GreetingAge(time);
        double tapSmile = Naidan.Ease(age / .14) * (1 - Naidan.Ease((age - .76) / .32));
        double hoverSmile = Naidan.Ease((time - hoverPettingAt) / .14)
            * (1 - Naidan.Ease((time - hoverPettingEnded) / .32));
        return Math.Max(tapSmile, hoverSmile);
    }

    internal void Wake(double time)
    {
        lastAction = time;
    }

    private double laughStart = double.NegativeInfinity;
    internal const int LaughEntryFrames = 15, LaughExitFrames = 34; internal const double LaughDuration = 158 / 24.0, LaughEntry = LaughEntryFrames / 24.0, LaughExit = LaughExitFrames / 24.0;
    internal bool Laughing(double time) { return time - laughStart < LaughDuration + LaughExit; }
    internal double LaughAge(double time) { return Laughing(time) ? time - laughStart : -10; }
    internal void EndLaugh() { laughStart = double.NegativeInfinity; }

    internal const double LaughPrepare = .31;
    private const double StandTime = .18;
    internal double DockRest(double time)
    {
        double age = time - laughStart;
        return Naidan.Ease(Math.Max(-LaughEntry - age, age - LaughDuration - LaughExit) / StandTime);
    }

    internal void BeginLaugh(double time, bool showPeripherals = true)
    {
        Pause(time, true);
        tap = cheer = -10;
        Squeeze.Reset();
        laughStart = time + LaughEntry + (showPeripherals ? LaughPrepare : StandTime);
    }

    private bool FrogPatPlaying(double time)
    {
        return FrogKeyboard && time - frogPat < FrogPatDuration && time - frogPatReturn < .25;
    }

    internal void RubFrogHead(double time, double travel)
    {
        if (!FrogKeyboard || Dragging || Laughing(time) || travel < .65 || FrogPatPlaying(time)) return;
        lastAction = time;
        if (Sleep > .21) return;
        frogRubAt = time;
        frogRub = Math.Min(1, frogRub + Math.Min(travel, 14) / 132);
        if (frogRub < 1) return;

        // The pointer has already supplied the zoom. Start the existing reaction at full size.
        frogPat = time - FrogPatZoomTime;
        frogPatReturn = double.PositiveInfinity;
        frogRub = 0;
    }

    internal void Celebrate(double time)
    {
        cheer = lastAction = time;
        tap = -10;
        frogPat = -10;
    }

    internal void Release(double time)
    {
        if (grabActive)
        {
            grabAtRelease = Naidan.Ease((time - grabStarted) / GrabLiftTime);
            grabReleased = time;
        }
        grabActive = false;
        Dragging = false;
        released = lastAction = time;
    }

    internal void BeginGrab(double time, Point point)
    {
        Pause(time);
        tap = cheer = hoverPettingAt = hoverPettingEnded = -10;
        GrabPoint = point;
        grabStarted = grabLastStep = time;
        grabLastMove = grabReleased = -10;
        grabDrive = GrabSwing = grabSwingSpeed = GrabLanding = grabAtRelease = 0;

        grabActive = true;
        Dragging = true;
    }

    internal void PullGrab(double time, double speed)
    {
        double interval = Naidan.Limit(time - grabLastMove, .008, .06);
        grabLastMove = time;
        double target = 20 * Math.Tanh(speed / 470);
        grabDrive += (target - grabDrive) * (1 - Math.Exp(-interval / .045));
    }

    private void UpdateDragMovement(double time)
    {
        double sinceRelease = Math.Max(0, time - grabReleased);
        GrabAmount = grabActive ? Naidan.Ease((time - grabStarted) / GrabLiftTime)
            : grabAtRelease * (1 - Naidan.Ease(sinceRelease / GrabReleaseTime));
        double target = grabActive ? grabDrive * Math.Exp(-Math.Max(0, time - grabLastMove) / .10)
            * Naidan.Ease((GrabAmount - .62) / .34) : 0;
        double step = Naidan.Limit(time - grabLastStep, 0, .04);
        grabLastStep = time;
        // An underdamped spring carries the angular velocity through both reversal and release.
        const double frequency = 10.5, damping = 5.1;
        double wave = Math.Sqrt(frequency * frequency - damping * damping);
        double decay = Math.Exp(-damping * step), cosine = Math.Cos(wave * step), sine = Math.Sin(wave * step);
        double offset = GrabSwing - target;
        GrabSwing = target + decay * (offset * cosine + (grabSwingSpeed + damping * offset) * sine / wave);
        grabSwingSpeed = decay * (grabSwingSpeed * cosine - (damping * grabSwingSpeed
            + frequency * frequency * offset) * sine / wave);
        GrabLanding = grabAtRelease * Naidan.Ease((sinceRelease - .15) / .11)
            * (1 - Naidan.Ease((sinceRelease - .26) / .20));
    }

    internal void Pause(double time, bool finishStroke = false)
    {
        EndLaugh();
        if (!finishStroke) ClearKeyboard();
        lastMouse = mouseClick = -10;

        mouseImpactAt = -10;
        mouseTargetX = MouseX;
        mouseTargetY = MouseY;
        lastAction = time;
        frogPat = frogRubAt = -10;
        frogRub = 0;
        Drowsy = Yawn = HeavyLids = BellyRub = 0;
    }

    internal void SeedShiftWork(double time)
    {
        FrogReady = .80;
        MouseReach = .67;
        lastMouse = time - .07;
    }

    internal void ChangeRole(double time)
    {
        Squeeze.Reset();
        Pause(time);
        tap = cheer = EggVoiceAt = released = hoverPettingAt = hoverPettingEnded = -10;
        Sleep = LookX = LookY = MouseReach = 0;
        PatZoom = PatTurn = PatDodge = PatSquint = PatBlink = PatSmile = PatShy = PatEyeAway = 0;
        PatNod = PatSettle = PatLid = PatSmileCorner = PatContent = PatLegTurn = 0;
        frogWakeStarted = -1;
        Gaze = new Vector();
        Left = Right = LeftPress = RightPress = TouchLeft = TouchRight = Clap = Lift = Tilt = 0;
        DragLean = 0;
        GrabAmount = GrabSwing = GrabLanding = grabAtRelease = grabSwingSpeed = 0;
        grabActive = false;
        grabStarted = grabReleased = -10;


        Stretch = 1;
    }

    private static double Beat(double elapsed)
    {
        return Naidan.Ease(elapsed / 0.06) * (1 - Naidan.Ease((elapsed - 0.06) / 0.14));
    }

    private static double KeyReach(double age)
    {
        return Naidan.Ease(age / .105) * (1 - Naidan.Ease((age - .165) / .115));
    }

    private static double Press(double age)
    {
        return Naidan.Ease(age / .043) * (1 - Naidan.Ease((age - .062) / .095));
    }

    private static double FrogKeyReach(double age, double repeatAge)
    {
        var release = Math.Min(age - FrogReleaseTime, repeatAge - RepeatHold);
        return Naidan.Ease(age / FrogContactTime) * (1 - Naidan.Ease(release / (FrogKeyCycle - FrogReleaseTime)));
    }

    private static double FrogKeyPress(double age)
    {
        double contactAge = age - FrogContactTime;
        return Naidan.Ease(contactAge / .034) * (1 - Naidan.Ease((contactAge - .052) / .054));
    }

    private static double PatBeat(double action, double start, double rise, double fall)
    {
        return Naidan.Ease((action - start) / rise)
            * (1 - Naidan.Ease((action - start - rise) / fall));
    }

    // Keep the original 30 Hz response when changing display rate.
    private static double Response(double amount, double frames)
    {
        return frames == 1 ? amount : 1 - Math.Pow(1 - amount, frames);
    }

    internal void Update(double time, double cursorX, double cursorY, double near, Vector? gazeTarget = null,
        bool faceFrontAtRest = false, bool showPeripherals = true)
    {
        double frames = FrogKeyboard && lastUpdate >= 0 ? Naidan.Limit((time - lastUpdate) * 30, 0, 3) : 1;
        lastUpdate = time;
        if (Dragging) lastAction = time;
        var sinceKey = time - lastKey;
        var idle = time - lastAction;
        // A short glance after a phrase. New input immediately takes priority.
        double finish = lastAction == lastKey && phraseLength >= 5 ? PatBeat(sinceKey, .32, .40, .84) : 0;
        Typing += ((phraseLength >= 3 && sinceKey < .23 ? cadence : 0) - Typing) * Response(.22, frames);
        var ready = phraseLength >= 5 ? .38 * Naidan.Ease((sinceKey - .25) / .14)
            * (1 - Naidan.Ease((sinceKey - .48) / .16)) : 0;
        Left = Math.Max(KeyReach(time - lastLeft), hand > 0 ? ready : 0);
        Right = Math.Max(KeyReach(time - lastRight), hand < 0 ? ready : 0);
        LeftPress = Press(time - lastLeft - .099) * Naidan.Ease((Left - .89) / .11);
        RightPress = Press(time - lastRight - .099) * Naidan.Ease((Right - .89) / .11);
        if (FrogKeyboard)
        {
            var leftAge = time - lastLeft;
            var rightAge = time - lastRight;
            Left = FrogKeyReach(leftAge, time - leftRepeat);
            Right = FrogKeyReach(rightAge, time - rightRepeat);
            LeftPress = Math.Max(FrogKeyPress(leftAge), Press(time - leftRepeat) * Left);
            RightPress = Math.Max(FrogKeyPress(rightAge), Press(time - rightRepeat) * Right);
            var keepHandsReady = showPeripherals && !Dragging && Sleep < .21
                && !FrogPatPlaying(time) && (phraseLength >= 2 || sinceKey < .25 && FrogReady > .05);
            var readyTarget = keepHandsReady ? 1 - Naidan.Ease((sinceKey - .31) / .38) : 0;
            FrogReady += (readyTarget - FrogReady) * Response(.25, frames);
        }

        bool resting = idle > 45;
        if (FrogKeyboard && !resting && Sleep > 0)
        {
            if (frogWakeStarted < 0)
            {
                frogWakeStarted = time;
                frogWakeFrom = Sleep;
            }
            Sleep = frogWakeFrom * (1 - Naidan.Ease((time - frogWakeStarted) / FrogWakeTime));
        }
        else
        {
            Sleep += ((resting ? 1.0 : 0.0) - Sleep) * Response(.05, frames);
            frogWakeStarted = -1;
            if (FrogKeyboard && Sleep > .995) Sleep = 1;
        }
        // Vary the side and the timing once per idle spell, independently of the display frame rate.
        double seed = Math.Sin(lastAction * 5.23);
        double glance = Math.Sign(seed + .01) * PatBeat(idle, 11 + seed, .68, 1.42);
        double fidget = PatBeat(idle, 16 - seed, .75, 1.4);
        BellyRub = FrogKeyboard ? fidget : 0;
        Drowsy = Naidan.Ease((idle - 20) / 25);
        Yawn = Math.Max(Yawn - .22 * frames, Naidan.Ease((idle - 30 - seed) / .92)
            * (1 - Naidan.Ease((idle - 31.65 - seed) / .84)));
        double nod = PatBeat(idle, 37 + seed, 1.18, .48);
        double enter = PatBeat(time - lastEnter, .06, .15, .28);
        double erase = PatBeat(time - lastErase, 0, .13, .36);
        double droop = Math.Max(.50 * Drowsy, Math.Max(PatBeat(idle, 24, .54, .50),
            Math.Max(Yawn * 1.22, Math.Max(nod, Naidan.Ease((idle - 42) / 3)))));
        HeavyLids = Math.Max(HeavyLids - .22 * frames, Math.Max(.25 * erase, Math.Min(1, droop)));
        var turn = faceFrontAtRest ? 1 - Naidan.Ease((time - lastMouse - .55) / .55) : 1;
        var focus = Math.Max(Typing, Math.Max(Math.Abs(glance), Math.Max(finish, Drowsy)));
        var down = .49 * Typing + .32 * enter - .38 * finish + .48 * BellyRub + .55 * nod - .47 * Yawn;
        if (FrogKeyboard && Laughing(time))
        {
            focus = 1;
            down = 0;
        }
        var attention = new Vector(glance, Math.Min(1, down * 1.6));
        if (SmallFrogKeyboard)
        {
            // Cursor position only; its velocity never tips the body or injects spring bounce.
            LookX += (cursorX - LookX) * .17;
            LookY += (cursorY - LookY) * .17;
            Gaze += ((gazeTarget ?? new Vector(cursorX, cursorY)) - Gaze) * .29;
        }
        else
        {
            double follow = Response(.20, frames);
            LookX += (cursorX * turn * (1 - focus) + .63 * glance - LookX) * follow;
            LookY += (cursorY * turn * (1 - focus) + down - LookY) * follow;
            Gaze += ((gazeTarget ?? new Vector(cursorX, cursorY)) * (1 - focus) + attention - Gaze) * Response(.36, frames);
        }
        var leftHandFree = !FrogKeyboard || time >= LeftHandFreeAt;
        var useMouse = showPeripherals && !Dragging && leftHandFree && (!FrogKeyboard || Sleep <= .21) && time - cheer >= 1.05 &&
            !FrogPatPlaying(time) &&
            (time - mouseClick < .22 || (!SmallFrogKeyboard && (FrogKeyboard || sinceKey > .34) && time - lastMouse < .68));
        if (FrogKeyboard && lastMouse <= lastLeft) useMouse = false;
        if (FrogKeyboard && time - lastLeft < FrogKeyCycle)
            MouseReach = mouseAtKey * (1 - Naidan.Ease((time - lastLeft) / FrogContactTime));
        else if (FrogKeyboard)
            MouseReach = Naidan.Limit(MouseReach + frames / 30 * (useMouse ? 1 / .24 : -1 / .29), 0, 1);
        else
            MouseReach += ((useMouse ? 1 : 0) - MouseReach) * Response(useMouse ? .26 : .18, frames);
        if (useMouse && MouseReach > .92)
        {
            double follow = Response(.31, frames);
            MouseX += (mouseTargetX - MouseX) * follow;
            MouseY += (mouseTargetY - MouseY) * follow;
        }
        MousePress = Press(time - mouseClick) * Naidan.Ease((MouseReach - .80) / .13);
        if (MouseReach > .2) LeftPress *= 1 - Naidan.Ease((MouseReach - .20) / .43);
        var tapPose = Beat((time - tap) * 0.56);
        TouchLeft = tapSide < 0 ? tapPose : 0;
        TouchRight = tapSide > 0 ? tapPose : 0;

        var age = time - cheer;
        var hop = age < 0.12 || age > 0.53 ? 0 : Math.Sin((age - 0.12) / 0.41 * Math.PI);
        var squash = 0.1 * Beat(age * 1.25) + 0.05 * Beat((age - 0.50) * 1.25)
            + 0.08 * Beat((time - released) * 0.85);
        if (FrogKeyboard)
        {
            double elapsed = time - frogPat;
            double uninterrupted = 1 - Naidan.Ease((time - frogPatReturn) / .25);
            double ending = (1 - Naidan.Ease((elapsed - FrogPatReturnTime) / (FrogPatDuration - FrogPatReturnTime)))
                * uninterrupted;
            double idleRub = Math.Max(0, time - Math.Max(frogRubFrame, frogRubAt + .09));
            frogRub = Math.Max(0, frogRub - idleRub / .56);
            frogRubFrame = time;
            PatZoom = Math.Max(Naidan.Ease(frogRub), Naidan.Ease(elapsed / FrogPatZoomTime) * ending);
            double rubSmile = .55 * Naidan.Ease((frogRub - .10) / .85);
            double contentSmile = (.55 + .45 * Naidan.Ease((elapsed - FrogPatZoomTime) / .24))
                * Naidan.Ease(elapsed / FrogPatZoomTime) * (1 - Naidan.Ease((elapsed - 1.12) / .43)) * ending;
            PatContent = Math.Max(rubSmile, contentSmile);
            PatShy = Naidan.Ease((elapsed - .74) / .43)
                * (1 - Naidan.Ease((elapsed - 1.80) / .24)) * ending;
            PatNod = .92 * Naidan.Ease((elapsed - .94) / .55)
                * (1 - Naidan.Ease((elapsed - 1.83) / .32)) * ending;
            PatDodge = Naidan.Ease((elapsed - 1.55) / .25)
                * (1 - Naidan.Ease((elapsed - 1.91) / .26)) * ending;
            PatBlink = (Naidan.Ease((elapsed - 1.60) / .21)
                * (1 - Naidan.Ease((elapsed - 2.015) / .18))
                + Naidan.Ease((elapsed - FrogPatReturnTime) / .072)
                * (1 - Naidan.Ease((elapsed - 5.68) / .18))) * uninterrupted;
            PatTurn = Naidan.Ease((elapsed - 1.78) / .30) * ending;
            PatLegTurn = Naidan.Ease((elapsed - 1.69) / .55) * ending;
            PatSquint = Naidan.Ease((elapsed - 2.00) / .19) * ending;
            PatSettle = (PatBeat(elapsed, 1.99, .09, .17) - .32 * PatBeat(elapsed, 2.25, .09, .16)) * ending;
            // Keep the glance under a lowered lid, with a short look away before the smile.
            PatEyeAway = (1 - Naidan.Ease((elapsed - 2.12) / .24)
                + .72 * Naidan.Ease((elapsed - 3.16) / .23)
                * (1 - Naidan.Ease((elapsed - 3.67) / .25))) * PatSquint;
            PatSmileCorner = Naidan.Ease((elapsed - 4.14) / .26) * ending;
            PatSmile = Naidan.Ease((elapsed - 4.29) / .32) * ending;
            PatLid = (PatBeat(elapsed, 2.15, .10, .19) * .34
                + PatBeat(elapsed, 3.19, .09, .16) * .27
                + PatBeat(elapsed, 3.68, .10, .17) * .25) * ending + .51 * PatSmileCorner;
            squash += .017 * PatDodge;
        }
        Lift = 13 * hop;
        Clap = Math.Max(Beat((age - 0.57) * 1.2), Beat((age - 0.80) * 1.2));
        if (grabStarted >= 0) UpdateDragMovement(time);
        Tilt = (FrogKeyboard ? 0 : -MouseReach * 3) + (Dragging && !grabActive ? DragLean : 0) - (faceFrontAtRest ? 0 : Sleep * 4)
            + 2.25 * PatSettle - .8 * PatDodge;
        Stretch = 1 - squash - Sleep * (FrogKeyboard ? .035 : .11) + .025 * hop
            + (.006 + (FrogKeyboard ? Sleep * .006 : 0)) * Math.Sin(time * 2.1);
        Stretch += .026 * Yawn - .048 * nod - .018 * Drowsy * (1 - Sleep);
        if (FrogKeyboard)
            Stretch -= .026 * Typing + .032 * enter;
        else if (SmallFrogKeyboard)
        {
            Tilt = Dragging && !grabActive ? DragLean : 0;
            // Keep intentional hop/sleep poses, without idle stretch, lean or rebound.
            Stretch = 1 - squash - .11 * Sleep + .025 * hop;
        }
        else
        {
            Tilt += 2.4 * fidget;
            Stretch += .032 * finish * Math.Sin(13 * sinceKey);
        }
        if (Dragging)
        {
            Left = Right = LeftPress = RightPress = TouchLeft = TouchRight = 0;
        }
    }
}

internal enum EggOutfit { Plain, Christmas, Angel, Bow, Nightcap, Onsen }
internal enum EggColor { Original, Strawberry, Mint, Taro, Sky }

internal sealed class Artwork
{
    internal readonly CharacterArt[] Roles;
    internal Artwork() : this(CharacterArt.LoadRoles()) { }
    internal Artwork(CharacterArt[] roles) { Roles = roles; }
    internal int RoleIndex = 0;
    internal bool ShowPeripherals = true;
    internal bool Docked, OnWindowEdge;
    internal double DockBaseline
    {
        get
        {
            if (ShowPeripherals) return DeskArtwork.Keyboard.Bottom;
            if (Roles[RoleIndex].IsFrog) return OnWindowEdge ? 108 : 113;
            return HasSmallFrog ? 178 : 195;
        }
    }
    private EggOutfit outfit;
    internal EggOutfit Outfit
    {
        get { return outfit; }
        set
        {
            if (outfit == value) return;
            outfit = value;
            clothing = null;
            angelClothing = null;
        }
    }
    internal EggColor ShellColor;

    internal int KeyAt(Point scene)
    {
        return ShowPeripherals ? DeskKeys.At(scene) : -1;
    }
    private readonly DeskArtwork desk = new DeskArtwork();
    private FabricClothing clothing;
    private AngelClothing angelClothing;
    private readonly EggBody[] eggs = new EggBody[2];
    private EggColor eggBodyColor;
    private bool WearsChristmas { get { return Outfit == EggOutfit.Christmas && Roles[RoleIndex].Id == "standard"; } }
    private bool WearsAngel { get { return Outfit == EggOutfit.Angel && Roles[RoleIndex].Id == "standard"; } }
    private Matrix bodyMatrix = Matrix.Identity;
    private Rect bodyBox;
    private double peripheralBlend = 1, lastPaintTime = -1;
    private double frogBodyBottom = Naidan.SceneSize;
    private FrogSleepArtwork frogSleep;
    private double frogSleepAmount;
    private FrogLaughArtwork frogLaugh;
    private bool showingLaugh;
    private FrogPatProfile frogPatProfile;
    private System.Threading.Tasks.Task<FrogPatProfile> frogPatLoad;
    private bool frogPatQueued;
    private double frogProfileOpacity;
    private Rect smallFrogBox;
    internal bool HasSmallFrog { get { return Roles[RoleIndex].IsSmallFrog; } }
    private SmallFrogSurface smallFrogSurface;
    internal void SwitchRole(int index)
    {
        if (HasModel && !Roles[RoleIndex].IsFrog) eggs[RoleIndex] = null;
        smallFrogBox = new Rect();
        smallFrogSurface = null;
        frogSleep = null;
        frogLaugh = null;
        showingLaugh = false;
        frogProfileOpacity = 0;
        clothing = null;
        angelClothing = null;
        RoleIndex = index;
    }

    // A single frog front mesh per Artwork; no audio or laugh frames are cached here.
    internal void WarmFrogBody()
    {
        for (int i = 0; i < Math.Min(eggs.Length, Roles.Length); i++)
            if (Roles[i].IsFrog && eggs[i] == null)
            {
                eggs[i] = new EggBody(Roles[i]);
                return;
            }
    }

    private void PrepareFrogPat(bool needed)
    {
        if (frogPatProfile != null) return;
        if (!frogPatQueued)
        {
            frogPatQueued = true;
            frogPatLoad = FrogPatProfile.LoadInBackground();
        }
        if (frogPatLoad == null || !frogPatLoad.IsCompleted) return;
        if (frogPatLoad.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
        {
            frogPatProfile = frogPatLoad.Result;
            frogPatLoad = null;
        }
        else
        {
            // Preserve the original synchronous fallback only for an actual pat if background preparation fails.
            if (!needed) return;
            Debug.WriteLine(frogPatLoad.Exception);
            frogPatProfile = new FrogPatProfile();
            frogPatLoad = null;
        }
    }

    internal bool HasModel { get { return RoleIndex < eggs.Length; } }
    internal bool SupportsGrab { get { return HasModel || HasSmallFrog; } }
    internal double EyeLevel
    {
        get { if (HasSmallFrog && smallFrogSurface != null)
                return bodyMatrix.Transform(smallFrogSurface.Project(
                    new Point(Naidan.BodyCenter, smallFrogBox.Top + smallFrogBox.Height * .20))).Y;
            if (!Roles[RoleIndex].IsFrog) return 74;
            double y = EggBody.FrogBase - EggBody.FrogHeight * (1 - Roles[RoleIndex].Eyes[0].Y);
            return bodyMatrix.Transform(new Point(Naidan.BodyCenter, y)).Y; }
    }

    private bool TryBodyPoint(Point scene, out Point point)
    {
        point = new Point();
        if (!HasModel || eggs[RoleIndex] == null ||
            (Roles[RoleIndex].IsFrog && (scene.Y >= frogBodyBottom || frogProfileOpacity > .55 ||
                FrogSleepArtwork.FrontOpacity(frogSleepAmount) < .6))) return false;
        var inverse = bodyMatrix;
        inverse.Invert();
        point = inverse.Transform(scene);
        return true;
    }

    internal bool BodyContact(Point scene, out Point3D contact)
    {
        contact = new Point3D();
        Point point;
        return TryBodyPoint(scene, out point) && eggs[RoleIndex].Hit(point, out contact);
    }

    internal bool ClothingHit(Point scene, bool headOnly)
    {
        if (Outfit == EggOutfit.Plain || Roles[RoleIndex].Id != "standard") return false;
        Point local;
        if (!TryBodyPoint(scene, out local)) return false;
        return WearsAngel
            ? angelClothing != null && (headOnly ? angelClothing.HeadwearHit(local) : angelClothing.Hit(local))
            : clothing != null && clothing.Outfit == Outfit && clothing.Contains(local, headOnly);
    }

    internal bool FrogHeadRubPoint(Point scene, out Point head)
    {
        head = scene;
        Point point, contact;
        if (!Roles[RoleIndex].IsFrog || !TryBodyPoint(scene, out point)
            || !eggs[RoleIndex].FrogHeadRubHit(point, out contact)) return false;
        head = bodyMatrix.Transform(contact);
        return true;
    }

    internal bool BodyHit(Point scene)
    {
        if (showingLaugh) return scene.Y <= frogBodyBottom && frogLaugh.Hit(scene);
        if (ClothingHit(scene, false)) return true;
        if (HasSmallFrog)
        {
            if (smallFrogBox.Width <= 0) return false;
            var inverse = bodyMatrix;
            inverse.Invert();
            var center = new Point(smallFrogBox.X + smallFrogBox.Width / 2, smallFrogBox.Y + smallFrogBox.Height * .49);
            return new EllipseGeometry(smallFrogSurface.Project(center), smallFrogBox.Width * .47,
                smallFrogBox.Height * .51).FillContains(inverse.Transform(scene));
        }
        if (Roles[RoleIndex].IsFrog && scene.Y >= frogBodyBottom) return false;
        if (Roles[RoleIndex].IsFrog && frogPatProfile != null && frogProfileOpacity > .24)
        {
            var inverse = bodyMatrix;
            inverse.Invert();
            if (frogPatProfile.Hit(inverse.Transform(scene))) return true;
        }
        if (Roles[RoleIndex].IsFrog && frogSleep != null && frogSleepAmount > .21)
        {
            var inverse = bodyMatrix;
            inverse.Invert();
            if (frogSleep.Hit(inverse.Transform(scene), frogSleepAmount)) return true;
        }
        Point3D contact;
        return BodyContact(scene, out contact);
    }
    private readonly Brush iris = new RadialGradientBrush(Color.FromRgb(132, 142, 100), Color.FromRgb(157, 160, 109));
    private readonly Brush pupil = new LinearGradientBrush(Color.FromRgb(52, 37, 21), Color.FromRgb(35, 23, 14), 90);
    private readonly Brush eyelid = new SolidColorBrush(Color.FromRgb(245, 212, 129));
    private static readonly Geometry Heart = Geometry.Parse(
        "M 0,.83 C -.30,.57 -1,.14 -1,-.40 C -1,-1 -.29,-1.06 0,-.56 C .29,-1.06 1,-1 1,-.40 C 1,.14 .30,.57 0,.83 Z");
    private static readonly Brush HeartPink = new LinearGradientBrush(Color.FromRgb(255, 182, 193),
        Color.FromRgb(232, 95, 125), 90);

    // Reuse the last pose instead of rendering the entire 3D scene again to position the panel.
    internal Rect PanelBounds(Motion motion)
    {
        var bounds = bodyBox;
        if (WearsAngel && angelClothing != null) bounds.Union(angelClothing.WingBounds);
        if (Roles[RoleIndex].Id == "standard" && clothing != null && clothing.Outfit == Outfit)
            bounds.Union(clothing.Bounds);
        bounds.Transform(bodyMatrix);
        if (ShowPeripherals || (Roles[RoleIndex].IsFrog && peripheralBlend > 0))
        {
            var mouse = DeskArtwork.Mouse;
            mouse.Offset(motion.MouseX, motion.MouseY);
            bounds.Union(mouse);
            bounds.Union(DeskArtwork.Keyboard);
        }
        return bounds;
    }

    internal static BitmapImage Load(string file, int decodeWidth = 0)
    {
        return CharacterArt.ReadImage(Path.Combine(Naidan.Home, "素材", file), decodeWidth);
    }

    internal void Paint(DrawingContext dc, Motion motion, double time,
        bool handoff = false, double shiftSeat = 0, DrawingContext shiftHands = null)
    {
        var role = Roles[RoleIndex];
        bool christmas = WearsChristmas, angel = WearsAngel;
        bool perched = Docked && !ShowPeripherals && !motion.Dragging;
        motion.OnLedge = perched && OnWindowEdge && role.IsFrog;
        motion.LedgeRest = motion.OnLedge ? motion.DockRest(time) : 0;
        if (!handoff)
            motion.Sitting = role.IsSmallFrog && !ShowPeripherals ? (perched ? 1 : motion.Sleep)
                : perched && !OnWindowEdge && role.IsFrog ? motion.DockRest(time) : 0;
        var body = role.Body;
        const double center = Naidan.BodyCenter;
        double laughAge = role.IsFrog ? motion.LaughAge(time) : -10;
        bool performing = role.IsFrog && motion.Laughing(time);
        double target = ShowPeripherals && !performing ? 1 : 0;
        if (lastPaintTime < 0 || !role.IsFrog) peripheralBlend = target;
        else
        {
            double step = Math.Max(0, time - lastPaintTime) / (performing ? Motion.LaughPrepare : .34);
            peripheralBlend += Naidan.Limit(target - peripheralBlend, -step, step);
        }
        lastPaintTime = time;
        // Anchor the same body as the keyboard fades, including the lead-in and
        // recovery of the double-click laugh; the frame pack uses the same offset.
        double freeOffset = role.IsFrog && !handoff && !Docked
            ? Naidan.FrogFreeStandOffset * (1 - Naidan.Ease(peripheralBlend)) : 0;
        showingLaugh = performing && laughAge >= -Motion.LaughEntry;
        if (showingLaugh)
        {
            if (frogLaugh == null) frogLaugh = new FrogLaughArtwork();
            frogBodyBottom = motion.OnLedge ? DockBaseline + .8 : Naidan.SceneSize;
            if (motion.OnLedge) dc.PushClip(new RectangleGeometry(new Rect(0, -Naidan.TopClearance,
                Naidan.SceneSize, frogBodyBottom + Naidan.TopClearance)));
            frogLaugh.Paint(dc, laughAge, perched ? DockBaseline : EggBody.FrogBase, freeOffset);
            if (motion.OnLedge) dc.Pop();
            return;
        }
        double seated = role.IsFrog ? (handoff ? shiftSeat : Naidan.Ease(peripheralBlend)) : 0;
        // Both the shoulder mesh and the palm use the same starting pose during a key handoff.
        motion.FrogMouse = role.IsFrog ? (handoff ? motion.ShiftFrogMouse : Naidan.Ease(motion.MouseOrigin(time)))
            * DeskArtwork.HandReach(seated) : 0;
        double bodyHeight = role.IsFrog ? EggBody.FrogHeight : 164;
        double baseY = role.IsFrog ? EggBody.FrogBase : 195;
        var width = body.PixelWidth * bodyHeight / body.PixelHeight;
        var baseBox = new Rect(center - width / 2, baseY - bodyHeight, width, bodyHeight);
        var matrix = Matrix.Identity;
        if (perched && role.Id == "standard")
        {
            double squish = .04 + .024 * motion.GrabLanding;
            matrix.ScaleAt(1 + squish * .62, 1 - squish, center, baseY);
        }
        var builtIn = HasModel;
        double depth = builtIn ? motion.Squeeze.Depth(time) : 0;
        matrix.ScaleAt(1 + (1 - motion.Stretch) * .42 + depth * .045,
            motion.Stretch * (1 - depth * .075), center, baseY);
        matrix.RotateAt(motion.Tilt, center, baseY);
        matrix.Translate(2.6 * motion.PatSettle, -motion.Lift);
        if (role.IsFrog && motion.PatZoom > 0)
        {
            double zoom = 1 + .22 * motion.PatZoom;
            matrix.ScaleAt(zoom, zoom, center, perched ? DockBaseline : 54 + 56 * seated);
        }
        // Keep the keyboard at its original coordinates; sit the frog behind its rear rim.
        matrix.Translate(0, 56 * seated);
        if (role.IsSmallFrog && ShowPeripherals)
        {
            double left = motion.Left;
            double right = motion.Right;
            double lean = Naidan.Ease(Math.Max(left, right));
            matrix.Translate(3 * (right - left), 15 * lean);
        }
        if (SupportsGrab && (motion.GrabAmount > .001 || motion.GrabLanding > .001 || Math.Abs(motion.GrabSwing) > .01))
        {
            var anchor = motion.GrabPoint;
            double squeeze = role.IsSmallFrog ? .049 : role.IsFrog ? .026 : .065;
            double stretch = role.IsSmallFrog ? .085 : role.IsFrog ? .051 : .105;
            double swing = role.IsFrog ? motion.GrabSwing * .72 : motion.GrabSwing;
            double lift = role.IsSmallFrog ? 5 : role.IsFrog ? 16 : 10;
            matrix.ScaleAt(1 - squeeze * motion.GrabAmount, 1 + stretch * motion.GrabAmount, anchor.X, anchor.Y);
            matrix.RotateAt(Naidan.Limit(swing, -24, 24), anchor.X, anchor.Y);
            matrix.Translate(0, -lift * motion.GrabAmount + 2 * motion.GrabLanding);
            matrix.ScaleAt(1 + .054 * motion.GrabLanding, 1 - .063 * motion.GrabLanding, center, baseY);
        }
        // Grow from the rear edge of the keyboard so the larger frog remains seated.
        double seatedScale = role.IsFrog ? 1.05 + .215 * seated : 1;
        if (role.IsFrog) matrix.ScaleAt(seatedScale, seatedScale, center, baseY + (DeskArtwork.Keyboard.Top - baseY) * seated);
        matrix.Translate(0, freeOffset);
        bodyMatrix = matrix;
        bodyBox = baseBox;
        frogBodyBottom = Naidan.SceneSize - (35 - 22 * motion.GrabAmount) * seated;
        if (motion.OnLedge) frogBodyBottom = DockBaseline + .8;
        frogSleepAmount = role.IsFrog ? motion.Sleep : 0;
        // Prepare the sleep atlas during idle time, away from the role switch.
        if (role.IsFrog && frogSleep == null && (motion.Drowsy > .8 || frogSleepAmount > .21))
            frogSleep = new FrogSleepArtwork();
        if (role.IsFrog && !handoff) PrepareFrogPat(motion.PatLegTurn > .012 || motion.PatTurn > .56);
        frogProfileOpacity = role.IsFrog && frogPatProfile != null ? Naidan.Ease((motion.PatTurn - .56) / .42) : 0;
        double frontOpacity = frogProfileOpacity > 0 ? 0 : FrogSleepArtwork.FrontOpacity(frogSleepAmount);
        double gesture = 0;
        if (seated > 0 || motion.OnLedge) dc.PushClip(new RectangleGeometry(new Rect(0, -Naidan.TopClearance,
            Naidan.SceneSize, frogBodyBottom + Naidan.TopClearance)));
        dc.PushTransform(new MatrixTransform(matrix));
        if (builtIn)
        {
            if (role.Id == "standard")
            {
                var color = CharacterPalette.MacaronColor(ShellColor);
                if (eggs[RoleIndex] == null || eggBodyColor != ShellColor)
                {
                    eggs[RoleIndex] = new EggBody(color.HasValue ? role.WithMacaron(color.Value) : role);
                    eggBodyColor = ShellColor;
                }
            }
            else if (eggs[RoleIndex] == null) eggs[RoleIndex] = new EggBody(role);
            var egg = eggs[RoleIndex];
            bool movingLegs = role.IsFrog && frogPatProfile != null && frogPatProfile.BeginLegTurn(dc, motion.PatLegTurn);
            if (frontOpacity > 0)
            {
                if (frontOpacity < 1) dc.PushOpacity(frontOpacity);
                if (angel)
                {
                    if (angelClothing == null) angelClothing = new AngelClothing();
                    angelClothing.Position(motion, time, egg.PoseMatrix(motion), matrix);
                    angelClothing.PaintWings(dc);
                }
                egg.Paint(dc, motion, time);
                if (angel) angelClothing.PaintHalo(dc);
                if (role.Id == "standard" && !angel && Outfit != EggOutfit.Plain)
                {
                    var fabricColor = Outfit == EggOutfit.Bow || Outfit == EggOutfit.Nightcap
                        ? ShellColor : EggColor.Original;
                    if (clothing == null || clothing.Outfit != Outfit || clothing.FabricColor != fabricColor)
                        clothing = new FabricClothing(Outfit, fabricColor);
                    clothing.Paint(dc, motion, time, egg.TurnMatrix, ShowPeripherals);
                }
                if (frontOpacity < 1) dc.Pop();
            }
            if (frogSleepAmount > .21)
                frogSleep.Paint(dc, frogSleepAmount);
            if (frogProfileOpacity > 0 && frogPatProfile != null)
            {
                if (frogProfileOpacity < 1) frogPatProfile.PaintTurn(dc, frogProfileOpacity);
                else frogPatProfile.Paint(dc, motion);
            }
            if (movingLegs)
            {
                dc.Pop();
                if (freeOffset > 0) dc.PushTransform(new TranslateTransform(0, freeOffset));
                frogPatProfile.PaintLegTurn(dc, motion.PatLegTurn);
                if (freeOffset > 0) dc.Pop();
            }
        }
        else if (role.IsSmallFrog)
        {
            smallFrogBox = baseBox;
            if (smallFrogSurface == null) smallFrogSurface = new SmallFrogSurface(role);
            gesture = smallFrogSurface.Paint(dc, role, baseBox, motion, time, ShowPeripherals);
        }
        else
        {
            dc.DrawImage(body, baseBox);
            DrawEyes(dc, role, baseBox, motion, time);
        }
        dc.Pop();
        if (seated > 0 || motion.OnLedge) dc.Pop();
        FrogArmJoint? leftElbow = role.IsFrog && frontOpacity > 0 ? eggs[RoleIndex].FrogElbow(-1, matrix) : (FrogArmJoint?)null;
        FrogArmJoint? rightElbow = role.IsFrog && frontOpacity > 0 ? eggs[RoleIndex].FrogElbow(1, matrix) : (FrogArmJoint?)null;
        // Fixed desk hardware is painted by the scene exactly once. Keep the original connected
        // elbow-to-palm path for the frog, and never add hands or keyboard balls to the egg on stage.
        desk.Paint(shiftHands ?? dc, matrix, motion, center, time, builtIn && !role.IsFrog ? null : role.Hand,
            leftElbow, rightElbow, role.IsSmallFrog || (role.Id == "standard" && (!ShowPeripherals || handoff)) ? 0 : frontOpacity,
            role.IsFrog ? seated : target, seatedScale, role.IsLittleDumpling,
            role.Id == "standard" ? ShellColor : EggColor.Original, christmas, !handoff, role.UsesFrogLaughPalette);
        if (role.IsSmallFrog && ShowPeripherals && gesture < 1)
            desk.PaintSmallFrogHands(dc, role, smallFrogSurface, matrix, baseBox, motion, 1 - gesture);
        if (role.Id == "standard") PaintPettingHearts(dc, matrix, motion.GreetingAge(time));
    }

    private static void PaintPettingHearts(DrawingContext dc, Matrix body, double age)
    {
        if (age < 0 || age >= 1.15) return;
        for (int i = 0; i < 3; i++)
        {
            double t = (age - .10 - i * .087) / .78;
            if (t <= 0 || t >= 1) continue;
            double side = i == 1 ? -1 : 1;
            double size = (i == 0 ? 5.8 : i == 1 ? 4.4 : 3.4) * (.60 + .40 * Naidan.Ease(t / .18));
            var where = body.Transform(new Point(Naidan.BodyCenter + side * (33 + 7 * i), 63 + 3 * i))
                + new Vector(side * (5 + 13 * t), -29 * t);
            var placement = Matrix.Identity;
            placement.Scale(size, size);
            placement.Rotate(side * (10 - 14 * t));
            placement.Translate(where.X, where.Y);
            dc.PushOpacity(.94 * Naidan.Ease(t / .10) * (1 - Naidan.Ease((t - .52) / .48)));
            dc.PushTransform(new MatrixTransform(placement));
            dc.DrawGeometry(HeartPink, null, Heart);
            dc.Pop();
            dc.Pop();
        }
    }

    private void DrawEyes(DrawingContext dc, CharacterArt role, Rect box, Motion pose, double time)
    {
        var blink = Math.Pow(Math.Max(0, 1 - Math.Abs((time % 6.7) - 6.4) / 0.12), 2);
        var closure = Math.Max(blink, pose.Sleep);
        if (closure < 0.015 && Math.Abs(pose.LookX) + Math.Abs(pose.LookY) < 0.12) return;
        for (var index = 0; index < role.Eyes.Length; index++)
        {
            var eye = role.Eyes[index];
            var center = new Point(box.X + box.Width * eye.X, box.Y + box.Height * eye.Y);
            var radius = box.Width * eye.Z;
            if (closure > 0.01)
            {
                dc.DrawEllipse(eyelid, null, center, radius * 1.12, radius * 1.14);
                if (closure > 0.82)
                {
                    dc.DrawEllipse(pupil, null, center + new Vector(0, radius * 0.24), radius * 0.65, 0.75);
                    continue;
                }
            }
            dc.DrawEllipse(iris, null, center, radius * .84, radius * .84 * (1 - closure));
            var offset = new Vector(pose.LookX * radius * 0.24, pose.LookY * radius * 0.18);
            dc.DrawEllipse(pupil, null, center + offset, radius * 0.56, radius * 0.56 * (1 - closure));
            dc.DrawEllipse(Brushes.White, null, center + offset + new Vector(
                (index == 0 ? -0.30 : 0.30) * radius, -radius * 0.27),
                radius * 0.13, radius * 0.13 * (1 - closure));
        }
    }

}

internal sealed partial class PetWindow : Window
{
    private readonly Motion motion = new Motion();
    private bool passwordFocused, passwordProbeInFlight;
    private double nextPasswordProbe;
    private int latestFocusKind = -1;
    private IntPtr latestFocusWindow;
    private double latestFocusAt = -10;
    private ShiftScene handoff;
    private int requestedRole = -1;
    private double switchRequestAt, handoffAt, handoffLeft, handoffTop;
    private int handoffTo;
    private bool eggCueDone, frogCueDone;
    private double handoffVoiceUntil;
    private IntPtr handoffVoiceWindow;
    internal int SelectedRoleIndex { get { return requestedRole >= 0 ? requestedRole : handoff == null ? artwork.RoleIndex : handoffTo; } }

    private void PollPasswordFocus(double now)
    {
        if (passwordProbeInFlight || now < nextPasswordProbe) return;
        nextPasswordProbe = now + (handoff != null || requestedRole >= 0 || HasSmallFrogCue(now) ? .045 : .14);
        passwordProbeInFlight = true;
        var foreground = KeyBubble.Foreground();
        System.Threading.ThreadPool.QueueUserWorkItem(ignored =>
        {
            var state = KeyBubble.FocusKind(foreground);
            if (Dispatcher.HasShutdownStarted) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                passwordProbeInFlight = false;
                if (KeyBubble.Foreground() != foreground) { nextPasswordProbe = 0; return; }
                latestFocusWindow = foreground;
                latestFocusAt = clock.Elapsed.TotalSeconds;
                latestFocusKind = state;
                bool panelFocus = settings != null && settings.IsVisible && settings.OwnsClickTarget(foreground);
                // Opening our own panel is not a signal that the previous protected field stopped being protected.
                bool secret = state > 0 || (state < 0 || panelFocus) && passwordFocused;
                if (handoff != null && (state != 0 || secret))
                {
                    StopHandoffSpeech();
                    handoff.Secret |= secret;
                }
                if (secret == passwordFocused) return;
                passwordFocused = secret;
                if (!secret) return;
                StopEggActionVoice();
                StopSmallFrogCue();
                laughSoundPending = false;
                strikes.StopFrogLaugh();
                keyBubble.Clear();
                motion.ClearKeyboard();
            }));
        });
    }
    private readonly Artwork artwork;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    internal const double StandardSize = 176;
    internal const double StandardScale = 50, MinScale = 20, MaxScale = 150;
    private readonly DispatcherTimer timer = new DispatcherTimer();
    private readonly DispatcherTimer appearanceSave = new DispatcherTimer();
    private readonly DispatcherTimer mousePoll = new DispatcherTimer(DispatcherPriority.Input);
    private readonly MouseButtonEdges mouseEdges = new MouseButtonEdges();
    private WindowsMouseClicks mouseClicks;
    private readonly PetView view;
    private readonly KeyBubble keyBubble;
    private readonly Forms.NotifyIcon tray;
    private readonly StrikeAudio strikes = new StrikeAudio();
    internal readonly CompanionProgress Progress;
    internal readonly FocusSession FocusTimer = new FocusSession();
    internal int KeyboardVolume { get { return strikes.KeyboardVolume; } }
    internal int MouseVolume { get { return strikes.MouseVolume; } }
    internal bool StrikeSound { get; private set; }
    private readonly IntPtr rawBuffer = Marshal.AllocHGlobal(128);
    private PetSettings settings;
    internal Artwork Art { get { return artwork; } }
    internal bool ShowPeripherals { get { return artwork.ShowPeripherals; } }
    internal bool ShowBubbles { get { return showKeyBubbles; } }
    internal bool Paused { get { return paused; } }
    internal bool Passthrough { get { return passthrough; } }
    internal bool PrivacyMode { get; private set; }
    internal bool SmoothFrames { get; private set; }
    internal double PetOpacity { get; private set; }
    private double desiredSize = StandardSize;
    private double Headroom { get { return desiredSize * Naidan.TopClearance / Naidan.SceneSize; } }
    internal double ScalePercent { get { return desiredSize * StandardScale / StandardSize; } }
    internal TimeSpan RenderInterval { get { return timer.Interval; } }
    private bool paused, passthrough, mouseHeld, dragging, rawInput, showKeyBubbles = true;
    private Point grabPoint;
    private double grabPressedAt, pointerSampleAt;
    private Point? previousCursor;
    private Point pressedAt;
    private double pressedLeft, pressedTop, lastClick = -10;
    private int pressedSide;
    private bool pressedHead, pointerOnFrogHead;
    private bool pressedBelly, lastClickBelly, laughSoundPending;
    private bool pressedSmallFrog, smallFrogCueHop;
    private double smallFrogCueAt = double.PositiveInfinity, smallFrogCueUntil;
    private IntPtr smallFrogCueWindow;
    private HwndSource source;
    private readonly string positionFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Naidan.DataFolder, "position.txt");

    internal PetWindow(Artwork assets, string preferencesPath = null)
    {
        artwork = assets;
        if (preferencesPath != null) positionFile = preferencesPath;
        Progress = new CompanionProgress(Path.ChangeExtension(positionFile, "companion"));
        appearanceSave.Interval = TimeSpan.FromMilliseconds(250);
        appearanceSave.Tick += (s, e) => { appearanceSave.Stop(); SavePosition(); };
        Title = Naidan.AppName;
        ApplySize(StandardSize);
        PetOpacity = 1;
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
#if COMPANION_PREVIEW
        // Do not echo the everyday app's key sounds or keystroke labels on first run.
        StrikeSound = false;
        showKeyBubbles = false;
        AutoHideFullscreen = true;
#else
        StrikeSound = true;
#endif
        LoadPosition();
        ConfigureUpdates(preferencesPath == null);
        if (CanStrike) strikes.PrewarmMouse();
        motion.FrogKeyboard = artwork.Roles[artwork.RoleIndex].IsFrog;
        motion.SmallFrogKeyboard = artwork.HasSmallFrog;
        keyBubble = new KeyBubble(Dispatcher, clock, RespondToKey, PlayKeyStrike);
        view = new PetView(assets, motion, clock, keyBubble) { Opacity = PetOpacity };
        Content = view;
        tray = new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(
            System.Reflection.Assembly.GetExecutingAssembly().Location) ?? System.Drawing.SystemIcons.Application,
            Text = Naidan.AppName,
#if COMPANION_QA
            Visible = false };
#else
            Visible = true };
#endif
        tray.MouseUp += OnTrayMouseUp;
        tray.MouseDoubleClick += (s, e) =>
        {
            if (e.Button != Forms.MouseButtons.Left) return;
            if (passthrough) SetPassthrough(false);
            OpenSettings();
        };
        view.MouseRightButtonUp += OnPetRightClick;
        view.MouseLeftButtonDown += BeginPress;
        view.MouseMove += MovePress;
        view.MouseLeftButtonUp += EndPress;
        view.LostMouseCapture += (s, e) =>
        {
            if (!mouseHeld) return;
            bool moved = dragging;
            mouseHeld = dragging = false;
            motion.Squeeze.End(clock.Elapsed.TotalSeconds, true);
            motion.Release(clock.Elapsed.TotalSeconds);
            if (moved) SavePosition();
        };
        SourceInitialized += (s, e) =>
        {
            source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            source.AddHook(OnMessage);
            ApplyStyles();
            rawInput = Native.RegisterInput(source.Handle);
            mouseClicks = new WindowsMouseClicks((button, pressed, screen, target) =>
            {
                if (Dispatcher.HasShutdownStarted) return;
                var panel = pressed ? PanelToDismiss(button, target) : null;
                if (panel == null && (paused || FullscreenHidden)) return;
                var at = clock.Elapsed.TotalSeconds;
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
                {
                    if (panel != null && panel == settings && panel.IsVisible) panel.Hide();
                    if (!HasWindowsMouseClicks || paused || FullscreenHidden || !IsVisible) return;
                    bool overPet = !passthrough && source.Handle == target;
#if MODERN_PREVIEW || MODERN_WINDOWS
                    // Low-level hook positions are physical. WPF PointFromScreen expects our caller DPI space.
                    if (pressed && overPet) screen = WindowsMouseClicks.ToPetScreen(source.Handle, screen);
#endif
                    ApplyMouseEdge(button, pressed, at, screen, overPet);
                }));
            });
            if (!rawInput) tray.Text = Naidan.AppName + " · 按压同步不可用";
        };
        Closed += (s, e) =>
        {
            if (handoff != null || requestedRole >= 0) FinishHandoff(clock.Elapsed.TotalSeconds);
            timer.Stop();
            appearanceSave.Stop();
            mousePoll.Stop();
            if (mouseClicks != null) mouseClicks.Dispose();
            if (settings != null) settings.Close();
            tray.Dispose();
            motion.EndLaugh();
            strikes.Dispose();
            Marshal.FreeHGlobal(rawBuffer);
            Progress.Save();
            SavePosition();
        };
        UpdateRenderInterval();
        timer.Tick += (s, e) => Update();
        timer.Start();
        mousePoll.Interval = TimeSpan.FromMilliseconds(12);
        mousePoll.Tick += (s, e) => PollMouseButtons();
        Loaded += (s, e) => { if (!HasWindowsMouseClicks) mousePoll.Start(); };
        ContentRendered += (s, e) => Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            if (!IsVisible || settings != null) return;
            PrepareSettings();
            // Reclaim the large temporary pixel buffers once after startup, before the low-allocation idle loop.
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, false);
        }));
    }

    private void OnPetRightClick(object sender, MouseButtonEventArgs e)
    {
        if (passthrough) return;
        e.Handled = true;
        if (settings != null && settings.IsVisible)
        {
            settings.Hide();
            return;
        }
        if (PresentationSource.FromVisual(view) == null)
        {
            OpenSettingsNear(Forms.Cursor.Position);
            return;
        }
        var click = view.PointToScreen(e.GetPosition(view));
        OpenSettingsNear(new System.Drawing.Point((int)Math.Round(click.X), (int)Math.Round(click.Y)));
    }

    private void OnTrayMouseUp(object sender, Forms.MouseEventArgs e)
    {
        if (e.Button == Forms.MouseButtons.Right) OpenSettingsNear(Forms.Cursor.Position);
    }

    internal void OpenSettings() { OpenSettingsNear(null); }
#if COMPANION_PREVIEW
    internal void OpenCompanionPreview()
    {
        OpenSettings();
        settings.SelectCompanionPage();
    }
#endif

    private void PrepareSettings()
    {
        if (settings != null) return;
        settings = new PetSettings(this);
        settings.Closed += (s, e) => settings = null;
    }

    private void OpenSettingsNear(System.Drawing.Point? click)
    {
        PrepareSettings();
        if (settings.WindowState == WindowState.Minimized) settings.WindowState = WindowState.Normal;
        if (click.HasValue || !settings.IsVisible) settings.PlaceNear(click);
        settings.RefreshDisplays();
        if (!settings.IsVisible)
        {
            settings.RefreshState();
            settings.Show();
        }
        settings.Activate();
        if (view.UpdateNotice && view.FocusNoticeOpacity > 0) settings.ShowUpdates();
        // The menu can paint first; prepare only the front model before the user chooses a role.
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            if (IsVisible && settings != null && settings.IsVisible) artwork.WarmFrogBody();
        }));
    }

    // Keep the previous choreography for development, but do not play it when selecting a role.
    private static readonly bool PlayShiftOnRoleSelection = false;

    // Only the control-panel role selector enters this route. Rapid selections update one pending target.
    internal void SelectRole(int index)
    {
        if (index < 0 || index >= artwork.Roles.Length || index == SelectedRoleIndex) return;
        double now = clock.Elapsed.TotalSeconds;
        if (handoff != null)
            requestedRole = index;
        else if (index == artwork.RoleIndex)
            requestedRole = -1;
        else if (PlayShiftOnRoleSelection && CanHandoff(index))
        {
            requestedRole = index;
            switchRequestAt = now;
            nextPasswordProbe = 0;
        }
        else
        {
            requestedRole = -1;
            ApplyRole(index, now);
        }
        if (settings != null) settings.RefreshState();
    }

    private bool CanHandoff(int target)
    {
        var from = artwork.Roles[artwork.RoleIndex];
        var to = artwork.Roles[target];
        return (from.IsFrog && to.Id == "standard" || from.Id == "standard" && to.IsFrog)
            && source != null && IsVisible && !paused && !FullscreenHidden && !mouseHeld;
    }

    private void ApplyRole(int index, double now, bool workPose = false)
    {
        if (index == artwork.RoleIndex) return;
        strikes.StopEggCheer();
        strikes.StopFrogLaugh();
        StopSmallFrogCue();
        artwork.SwitchRole(index);
        pointerOnFrogHead = false;
        keyBubble.Clear();
        motion.ChangeRole(now);
        motion.FrogKeyboard = artwork.Roles[index].IsFrog;
        motion.SmallFrogKeyboard = artwork.HasSmallFrog;
        if (workPose && motion.FrogKeyboard && ShowPeripherals)
            motion.SeedShiftWork(now);
        if (passwordFocused)
        {
            // Never let swapping the underlying role open the eyes for one frame.
            motion.PasswordLids = 1;
        }
        lastClick = -10;
        SaveAppearanceSoon();
        view.InvalidateVisual();
    }

    private void BeginHandoff(int target, double now)
    {
        handoffLeft = Left; handoffTop = Top;
        var work = CurrentDisplay.WorkingArea;
        var a = PointFromScreen(new Point(work.Left, work.Top));
        var b = PointFromScreen(new Point(work.Right, work.Bottom));
        double unit = desiredSize / Naidan.SceneSize;
        double left = Naidan.Limit(-a.X / unit, 0, 120);
        double right = Naidan.Limit((b.X - desiredSize) / unit, 0, 120);
        double up = Naidan.Limit(-a.Y / unit, 0, 39);
        var scene = new ShiftScene(artwork, motion, artwork.Roles[target].Id == "standard", now, left, right);
        scene.Secret = passwordFocused;
        ResetStrikePlayback();
        keyBubble.Clear();
        motion.ChangeRole(now);
        previousCursor = null;
        pointerOnFrogHead = false;
        requestedRole = -1;
        handoffTo = target;
        eggCueDone = frogCueDone = false;
        handoffVoiceUntil = 0;
        Width = desiredSize + (left + right) * unit;
        Height = desiredSize + Headroom + up * unit;
        Left = handoffLeft - left * unit;
        Top = handoffTop - up * unit;
        handoff = scene;
        // Reuse the same two native models through the handoff.
        var warmup = new DrawingVisual();
        using (var dc = warmup.RenderOpen()) scene.Paint(dc, .025);
        if (!scene.Secret && !PrivacyMode && StrikeSound) strikes.PrewarmShift();
        handoffAt = clock.Elapsed.TotalSeconds;
        view.BeginHandoff(handoff, handoffAt, up);
    }

    private void FinishHandoff(double now)
    {
        var scene = handoff;
        int target = requestedRole >= 0 ? requestedRole : scene != null ? handoffTo : artwork.RoleIndex;
        requestedRole = -1;
        bool completed = scene != null && now - handoffAt >= ShiftTimeline.Duration && target == handoffTo;
        if (scene != null)
        {
            double oldDockBaseline = artwork.DockBaseline;
            handoff = null;
            strikes.StopShiftVoice();
            handoffVoiceUntil = 0;
            view.EndHandoff();
            ApplySize(desiredSize);
            Left = handoffLeft;
            Top = handoffTop;
            if (artwork.Docked && !ShowPeripherals && target != artwork.RoleIndex)
            {
                double newDockBaseline = artwork.Roles[target].IsFrog ? (artwork.OnWindowEdge ? 108 : 113)
                    : artwork.Roles[target].IsSmallFrog ? 178 : 195;
                Top += (oldDockBaseline - newDockBaseline) * desiredSize / Naidan.SceneSize;
            }
        }
        ApplyRole(target, now, completed);
        if (CanStrike && !passwordFocused) strikes.PrewarmMouse();
        if (settings != null) settings.RefreshState();
    }

    private bool TickHandoff(double now)
    {
        if (handoff == null && requestedRole >= 0 && now - switchRequestAt >= .10)
        {
            var target = requestedRole;
            if (CanHandoff(target)) BeginHandoff(target, now);
            else FinishHandoff(now);
        }
        if (handoff == null) return false;
        double elapsed = now - handoffAt;
        if (elapsed >= ShiftTimeline.Duration)
        {
            FinishHandoff(now);
            return false;
        }
        handoff.Secret |= passwordFocused;
        IntPtr foreground = KeyBubble.Foreground();
        bool allow = !handoff.Secret && !PrivacyMode && StrikeSound && MouseVolume > 0
            && !paused && !FullscreenHidden && latestFocusKind == 0 && latestFocusWindow == foreground
            && now - latestFocusAt < .15;
        if (handoffVoiceUntil > elapsed && (!allow || handoffVoiceWindow != foreground))
            StopHandoffSpeech();
        PlayHandoffCue(elapsed, foreground, allow, true);
        PlayHandoffCue(elapsed, foreground, allow, false);
        view.InvalidateVisual();
        return true;
    }

    private void StopHandoffSpeech()
    {
        strikes.StopShiftVoice();
        handoffVoiceUntil = 0;
        if (handoff != null) handoff.CancelSpeech();
    }

    private void PlayHandoffCue(double elapsed, IntPtr foreground, bool allow, bool egg)
    {
        if (egg ? eggCueDone : frogCueDone) return;
        double at = egg ? ShiftTimeline.EggCue(handoff.ToEgg) : ShiftTimeline.FrogCue(handoff.ToEgg);
        if (elapsed < at || handoffVoiceUntil > elapsed) return;
        // A wave device may still be draining the previous clip after its nominal end.
        // Keep a short retry window; consume the cue only on success or when too late/blocked.
        double duration = egg ? ShiftTimeline.EggDuration : ShiftTimeline.FrogDuration;
        bool tooLate = elapsed - at > .085 || elapsed + duration > ShiftTimeline.Duration;
        bool started = allow && !tooLate && strikes.TryPlayShiftVoice(egg);
        if (!started && !tooLate && allow) return;
        if (egg) eggCueDone = true;
        else frogCueDone = true;
        if (!started) return;
        elapsed = clock.Elapsed.TotalSeconds - handoffAt;
        if (egg) handoff.EggStarted = elapsed;
        else handoff.FrogStarted = elapsed;
        handoffVoiceWindow = foreground;
        handoffVoiceUntil = elapsed + duration;
    }

    internal void SetPaused(bool value)
    {
        paused = value;
        if (value && (handoff != null || requestedRole >= 0)) FinishHandoff(clock.Elapsed.TotalSeconds);
        if (value) ResetStrikePlayback();
        keyBubble.Clear();
        motion.Pause(clock.Elapsed.TotalSeconds);
        SavePosition();
        if (settings != null) settings.RefreshState();
    }

    internal void SetWardrobe(EggOutfit outfit, EggColor color)
    {
        if (handoff != null) FinishHandoff(clock.Elapsed.TotalSeconds);
        if (artwork.Roles[artwork.RoleIndex].Id != "standard"
            || (artwork.Outfit == outfit && artwork.ShellColor == color)) return;
        artwork.Outfit = outfit;
        artwork.ShellColor = color;
        SavePosition();
        view.InvalidateVisual();
        if (settings != null) settings.RefreshState();
    }

    internal void SetPeripherals(bool value)
    {
        if (handoff != null) FinishHandoff(clock.Elapsed.TotalSeconds);
        artwork.ShowPeripherals = value;
        keyBubble.Clear();
        if (!value) ResetStrikePlayback(false);
        else if (CanStrike) strikes.PrewarmMouse();
        motion.ClearPeripherals();
        SavePosition();
        view.InvalidateVisual();
        if (settings != null) settings.RefreshState();
    }

    internal void SetPrivacy(bool value)
    {
        PrivacyMode = value;
        if (value) CancelReleaseCheck();
        keyBubble.Clear();
        double now = clock.Elapsed.TotalSeconds;
        if (!motion.Laughing(now)) motion.Pause(now);
        if (value) ResetStrikePlayback();
        SavePosition();
        view.InvalidateVisual();
        if (settings != null) settings.RefreshState();
    }

    internal void SetBubbles(bool value)
    {
        showKeyBubbles = value;
        keyBubble.Clear();
        SavePosition();
        if (settings != null) settings.RefreshState();
    }

    internal void SetStrikeSound(bool value)
    {
        StrikeSound = value;
        if (!value) ResetStrikePlayback();
        else if (CanStrike) strikes.PrewarmMouse();
        SavePosition();
        if (settings != null) settings.RefreshState();
    }


    private int virtualKeyHeld = -1;

    internal void SetKeyboardVolume(int value)
    {
        strikes.KeyboardVolume = Math.Max(0, Math.Min(100, value));
        SaveAppearanceSoon();
    }

    internal void SetMouseVolume(int value)
    {
        strikes.MouseVolume = Math.Max(0, Math.Min(100, value));
        if (strikes.MouseVolume == 0)
        {
            StopEggActionVoice();
            strikes.StopFrogLaugh();
            StopHandoffSpeech();
            StopSmallFrogCue();
            laughSoundPending = false;
        }
        SaveAppearanceSoon();
    }

    private void SilenceForFullscreen()
    {
        if (handoff != null || requestedRole >= 0) FinishHandoff(clock.Elapsed.TotalSeconds);
        ResetStrikePlayback();
        keyBubble.Clear();
        motion.Pause(clock.Elapsed.TotalSeconds);
        motion.SetPettingContact(clock.Elapsed.TotalSeconds, false, 0);
        previousCursor = null;
        pointerOnFrogHead = false;
    }

    private bool CanShowBubbles { get { return !FocusTimer.Running && handoff == null && ShowPeripherals && ShowBubbles && !PrivacyMode && !paused && !FullscreenHidden; } }
    private bool CanStrike { get { return !FocusTimer.Running && handoff == null && ShowPeripherals && StrikeSound && !PrivacyMode && !paused && !FullscreenHidden; } }
    // A voice belongs to a character action, not to the displayed keyboard and mouse.
    private bool CanPlayCharacterVoice { get { return handoff == null && StrikeSound && MouseVolume > 0
        && !PrivacyMode && !passwordFocused && !paused && !FullscreenHidden; } }
    private bool CanPlayFrogLaugh { get { return CanPlayCharacterVoice; } }
    // Gesture cues belong to the body, not to the keyboard/mouse display.
    private bool CanPlaySmallFrogCue { get { return artwork.HasSmallFrog && CanPlayCharacterVoice
        && IsVisible && !passthrough; } }
    private bool HasSmallFrogCue(double now)
    {
        return !double.IsPositiveInfinity(smallFrogCueAt) || smallFrogCueUntil > now;
    }

    private void QueueSmallFrogCue(double now, bool hop)
    {
        if (!CanPlaySmallFrogCue) return;
        StopSmallFrogCue();
        var foreground = KeyBubble.Foreground();
        if (foreground == IntPtr.Zero) return;
        smallFrogCueWindow = foreground;
        smallFrogCueHop = hop;
        // Midpoints of the corresponding SmallFrogArtwork pose blends.
        smallFrogCueAt = now + (hop ? .14 : .07);
        nextPasswordProbe = 0;
    }

    private void StopSmallFrogCue()
    {
        smallFrogCueAt = double.PositiveInfinity;
        smallFrogCueUntil = 0;
        smallFrogCueWindow = IntPtr.Zero;
        strikes.StopSmallFrogReaction();
    }

    private void UpdateSmallFrogCue(double now)
    {
        if (!HasSmallFrogCue(now)) return;
        if (!CanPlaySmallFrogCue || smallFrogCueWindow != KeyBubble.Foreground())
        {
            StopSmallFrogCue();
            return;
        }
        if (now < smallFrogCueAt && smallFrogCueUntil <= now) return;
        bool focusConfirmed = latestFocusKind == 0 && latestFocusWindow == smallFrogCueWindow
            && now - latestFocusAt <= .18
            && (smallFrogCueUntil > now || latestFocusAt + .001 >= smallFrogCueAt - (smallFrogCueHop ? .14 : .07));
        if (smallFrogCueUntil > now)
        {
            if (!focusConfirmed) StopSmallFrogCue();
            return;
        }
        if (now - smallFrogCueAt > .055)
        {
            StopSmallFrogCue();
            return;
        }
        if (!focusConfirmed) return;
        smallFrogCueAt = double.PositiveInfinity;
        if (strikes.TryPlaySmallFrogReaction(smallFrogCueHop))
            smallFrogCueUntil = now + (smallFrogCueHop ? .160 : .095);
    }

    private bool HasWindowsMouseClicks { get { return mouseClicks != null && mouseClicks.Active; } }

    private void PlayKeyStrike(int key, bool released)
    {
        if (CanStrike) strikes.PlayKey(key, released);
    }

    private void StopEggActionVoice()
    {
        strikes.StopEggCheer();
        motion.EggVoiceAt = -10;
    }

    private void ResetStrikePlayback(bool stopCharacterVoices = true)
    {
        keyBubble.ResetStrikes();

        virtualKeyHeld = -1;
        strikes.Hush(stopCharacterVoices);
        if (stopCharacterVoices)
        {
            laughSoundPending = false;
            motion.EggVoiceAt = -10;
            StopSmallFrogCue();
        }
        if (handoff != null) StopHandoffSpeech();
    }

    private void ReleaseVirtualKeyStrike()
    {
        if (virtualKeyHeld < 0) return;
        PlayKeyStrike(virtualKeyHeld, true);
        virtualKeyHeld = -1;
    }

    internal void SetPassthrough(bool value)
    {
        passthrough = value;
        ApplyStyles();
        SavePosition();
        if (settings != null) settings.RefreshState();
    }

    private void ApplyStyles()
    {
        if (source == null) return;
        var style = Native.GetWindowLong(source.Handle, -20) | 0x08000000 | 0x80;
        Native.SetWindowLong(source.Handle, -20, passthrough ? style | 0x20 : style & ~0x20);
    }

    private IntPtr OnMessage(IntPtr hwnd, int message, IntPtr wparam, IntPtr lparam, ref bool handled)
    {
        if (message != 0x00FF || !rawInput || paused || FullscreenHidden || handoff != null) return IntPtr.Zero;
        int key, scan;
        bool extended;
        var input = Native.ReadAction(lparam, rawBuffer, out key, out scan, out extended);
        var time = clock.Elapsed.TotalSeconds;
        if (input == InputAction.KeyDown || input == InputAction.KeyUp)
        {
            if (passwordFocused) return IntPtr.Zero;
            bool released = input == InputAction.KeyUp;
            if (PrivacyMode || !ShowPeripherals)
            {
                if (!released) RespondToKey(time, -1);
            }
            else if (!released || CanStrike)
            {
                bool feedback = !motion.Laughing(time);
                keyBubble.Submit(key, scan, extended, feedback && CanShowBubbles, time, released, feedback && CanStrike);
            }
        }
        else if (!HasWindowsMouseClicks)
        {
            if ((input & InputAction.LeftUp) != 0) HandleMouseEdge(-1, false, true, time);
            if ((input & InputAction.RightUp) != 0) HandleMouseEdge(1, false, true, time);
            if ((input & InputAction.MiddleUp) != 0) HandleMouseEdge(0, false, true, time);
            if ((input & InputAction.LeftDown) != 0) HandleMouseEdge(-1, true, true, time);
            if ((input & InputAction.RightDown) != 0) HandleMouseEdge(1, true, true, time);
            if ((input & InputAction.MiddleDown) != 0) HandleMouseEdge(0, true, true, time);
            if ((input & InputAction.BackUp) != 0) HandleMouseEdge(2, false, true, time);
            if ((input & InputAction.ForwardUp) != 0) HandleMouseEdge(3, false, true, time);
            if ((input & InputAction.BackDown) != 0) HandleMouseEdge(2, true, true, time);
            if ((input & InputAction.ForwardDown) != 0) HandleMouseEdge(3, true, true, time);
        }
        return IntPtr.Zero;
    }

    private void PollMouseButtons()
    {
        if (source == null || !IsVisible || FullscreenHidden) return;
        double now = clock.Elapsed.TotalSeconds;
        HandleMouseEdge(-1, Native.MouseButtonDown(0x01), false, now);
        HandleMouseEdge(0, Native.MouseButtonDown(0x04), false, now);
        HandleMouseEdge(1, Native.MouseButtonDown(0x02), false, now);
        HandleMouseEdge(2, Native.MouseButtonDown(0x05), false, now);
        HandleMouseEdge(3, Native.MouseButtonDown(0x06), false, now);
    }

    private void HandleMouseEdge(int button, bool down, bool raw, double time)
    {
        if (HasWindowsMouseClicks || !mouseEdges.Accept(button, down, raw, time)) return;
        var screen = Native.Cursor();
        if (down)
        {
            var panel = PanelToDismiss(button, WindowsMouseClicks.WindowAt(screen));
            if (panel != null) panel.Hide();
        }
        if (!paused) ApplyMouseEdge(button, down, time, screen, !passthrough && view.IsMouseOver);
    }

    private PetSettings PanelToDismiss(int button, IntPtr target)
    {
        var panel = settings;
        if (panel == null || !panel.IsVisible || panel.OwnsClickTarget(target)) return null;
        // A right click on the pet is handled by its own toggle on button-up.
        if (button == 1 && !passthrough && source != null && target == source.Handle) return null;
        return panel;
    }

    private void ApplyMouseEdge(int button, bool down, double time, Point screen, bool overPet)
    {
        if (handoff != null || motion.Laughing(clock.Elapsed.TotalSeconds)) return;
        // Like KuroCat, every accepted mouse down/up gets its own sound, independently
        // of which window or sprite was clicked and without requiring a down/up pair.
        if (CanStrike) strikes.PlayMouse(button, !down);
        if (!down)
        {
            if (button == -1) ReleaseVirtualKeyStrike();
            return;
        }
        var hit = overPet ? view.ToScene(view.PointFromScreen(screen)) : new Point();
        // Keep the virtual key bubble on a virtual key click, but do not suppress mouse audio.
        if (button == -1 && overPet && !mouseHeld && artwork.KeyAt(hit) >= 0) return;
        bool animate = !mouseHeld && (!overPet || (ShowPeripherals && DeskArtwork.MouseHit(hit, motion)));
        RespondToMouse(time, button, animate);
    }

    private void RespondToMouse(double time, int button, bool animate)
    {
        if (animate)
        {
            if (ShowPeripherals) motion.ClickMouse(time, button);
            else motion.Wake(time);
        }
        if (CanShowBubbles)
            keyBubble.ShowMouse(button, DeskArtwork.MouseBubbleOrigin(motion), time);
    }

    private int RespondToKey(double time, int cap)
    {
        if (cap >= 0 && !paused && !PrivacyMode && !FullscreenHidden) Progress.Keys++;
        if (motion.Laughing(time)) return cap;
        return artwork.ShowPeripherals ? motion.Key(time, cap) : motion.KeyWithoutKeyboard(time, cap);
    }

    private void BeginPress(object sender, MouseButtonEventArgs e)
    {
        if (handoff != null) return;
        var location = e.GetPosition(view);
        var scene = view.ToScene(location);
        bool laughing = motion.Laughing(clock.Elapsed.TotalSeconds);
        var cap = laughing ? -1 : artwork.KeyAt(scene);
        if (cap >= 0)
        {
            if (!paused)
            {
                var now = clock.Elapsed.TotalSeconds;
                RespondToKey(now, PrivacyMode ? -1 : cap);
                if (CanShowBubbles) keyBubble.ShowClicked(cap, now);
                if (CanStrike)
                {
                    virtualKeyHeld = DeskKeys.All[cap].Code;
                    PlayKeyStrike(virtualKeyHeld, false);
                }
            }
            e.Handled = true;
            return;
        }

        if (!laughing && ShowPeripherals && DeskArtwork.MouseHit(scene, motion))
        {
            HandleMouseEdge(-1, true, false, clock.Elapsed.TotalSeconds);
            e.Handled = true;
            return;
        }

        pressedAt = Native.Cursor();
        grabPoint = scene;
        pressedLeft = Left;
        pressedTop = Top;
        pressedSide = scene.X < Naidan.BodyCenter ? -1 : 1;
        pressedHead = pressedBelly = false;
        mouseHeld = view.CaptureMouse();
        pressedSmallFrog = mouseHeld && artwork.HasSmallFrog && artwork.BodyHit(scene);
        if (pressedSmallFrog) StopSmallFrogCue();
        Point3D contact;
        if (mouseHeld)
        {
            var now = clock.Elapsed.TotalSeconds;
            grabPressedAt = now;
            if (!laughing && motion.FrogKeyboard) motion.Wake(now);
            if (!laughing && artwork.BodyContact(scene, out contact))
            {
                pressedHead = motion.FrogKeyboard && motion.Sleep <= .21 && contact.Y >= EggBody.FrogHeadContactY;
                pressedBelly = motion.FrogKeyboard && !paused && Math.Abs(contact.X) <= 31
                    && contact.Y >= -25 && contact.Y <= 30;
                motion.Squeeze.Begin(now, contact);
            }
        }
        e.Handled = true;
    }

    private void MovePress(object sender, MouseEventArgs e)
    {
        if (!mouseHeld || source == null) return;
        var delta = Native.Cursor() - pressedAt;
        var dip = source.CompositionTarget.TransformFromDevice.Transform(delta);
        if (!dragging && (artwork.SupportsGrab ? dip.Length < 6 : delta.Length < 5)) return;
        double now = clock.Elapsed.TotalSeconds;
        if (!dragging) StartDrag(now);
        var newLeft = pressedLeft + dip.X;
        if (!artwork.SupportsGrab) motion.DragLean = Naidan.Limit((Left - newLeft) * 1.1, -8, 8);
        Left = newLeft;
        Top = pressedTop + dip.Y;
    }

    private void StartDrag(double now)
    {
        Undock();
        motion.Squeeze.End(now, true);
        dragging = motion.Dragging = true;
        StopEggActionVoice();
        StopSmallFrogCue();
        if (!artwork.SupportsGrab) return;
        keyBubble.Clear();
        strikes.StopFrogLaugh();
        motion.BeginGrab(now, grabPoint);
    }

    private void EndPress(object sender, MouseButtonEventArgs e)
    {
        HandleMouseEdge(-1, false, false, clock.Elapsed.TotalSeconds);
        ReleaseVirtualKeyStrike();
        if (!mouseHeld) return;
        mouseHeld = false;
        view.ReleaseMouseCapture();
        var now = clock.Elapsed.TotalSeconds;
        motion.Squeeze.End(now, dragging);
        if (dragging)
        {
            dragging = false;
            lastClick = -10;
            motion.Release(now);
            TryDock();
            SavePosition();
        }
        else if (motion.Laughing(now)) lastClick = -10;
        else if (now - lastClick < Forms.SystemInformation.DoubleClickTime / 1000.0)
        {
            if (pressedBelly && lastClickBelly && !paused && !FullscreenHidden && !passwordFocused)
            {
                keyBubble.Clear();
                pointerOnFrogHead = false;
                motion.BeginLaugh(now, ShowPeripherals);
                laughSoundPending = CanPlayFrogLaugh;
            }
            else
            {
                bool egg = artwork.Roles[artwork.RoleIndex].Id == "standard";
                // A second request while speaking cannot restart or cut the same original voice.
                if (!egg || now - motion.EggVoiceAt >= ShiftTimeline.EggDuration)
                {
                    if (egg && CanPlayCharacterVoice && strikes.TryPlayEggCheer(now))
                    {
                        double began = clock.Elapsed.TotalSeconds;
                        motion.Celebrate(began);
                        motion.EggVoiceAt = began;
                    }
                    else motion.Celebrate(now);
                }
                if (pressedSmallFrog) QueueSmallFrogCue(now, true);
            }
            lastClick = -10;
        }
        else
        {
            if (!pressedHead) motion.Touch(now, pressedSide);
            if (pressedSmallFrog) QueueSmallFrogCue(now, false);
            if (artwork.HasSmallFrog && !paused) Progress.Pat(now);
            lastClickBelly = pressedBelly;
            lastClick = now;
        }
        e.Handled = true;
    }

    private void UpdateFrogHeadRub(Point cursor, Vector movement, bool overPet, double now)
    {
        var scene = view.ToScene(cursor);
        Point head = scene;
        bool onHead = motion.FrogKeyboard && !mouseHeld && !paused && !passthrough
            && artwork.FrogHeadRubPoint(scene, out head);
        if (onHead && !overPet && source != null)
        {
            // Check the visible point on the head while the cursor itself is over transparent pixels.
            var visiblePoint = cursor + (head - scene) * (view.ActualWidth / Naidan.SceneSize);
            onHead = WindowsMouseClicks.WindowAt(view.PointToScreen(visiblePoint)) == source.Handle;
        }
        if (onHead && pointerOnFrogHead)
        {
            motion.RubFrogHead(now, movement.Length * Naidan.SceneSize / Width);
            if (movement.Length > 0 && motion.Sleep < .21) Progress.Pat(now);
        }
        pointerOnFrogHead = onHead;
    }

    private void UpdatePettingContact(Point cursor, bool overPet, double now)
    {
        if (mouseHeld) return;
        var scene = view.ToScene(cursor);
        Point3D contact;
        bool touching = overPet && !paused && !passthrough && artwork.Roles[artwork.RoleIndex].Id == "standard"
            && (artwork.ClothingHit(scene, true) || (artwork.BodyContact(scene, out contact) && contact.Y >= 0));
        motion.SetPettingContact(now, touching, scene.X < Naidan.BodyCenter ? -1 : 1);
        if (touching) Progress.Pat(now);
    }

    internal void ToggleFocus()
    {
        FocusTimer.Toggle(clock.Elapsed.TotalSeconds);
        if (FocusTimer.Running)
        {
            // Quiet only incidental keyboard/mouse feedback; retain the user's saved switches,
            // intentional character actions and ordinary controls.
            keyBubble.Clear();
            virtualKeyHeld = -1;
            view.FocusNoticeOpacity = 0;
        }
    }

    internal void TickFocus(double now)
    {
        if (FocusTimer.Tick(now) && settings != null && settings.IsVisible)
            settings.RefreshFocus();
        double opacity = FocusTimer.NoticeOpacity(now);
        // Paint on the pet's existing input-transparent headroom; never open or activate another window.
        // Check even when auto-hide is disabled, and fail closed on stale or unknown input focus.
        view.UpdateNotice = opacity <= 0 && !FocusTimer.Running && !FocusTimer.Paused
            && Updates.NoticeOpacity(now) > 0;
        if (view.UpdateNotice) opacity = Updates.NoticeOpacity(now);
        view.FocusNoticeOpacity = opacity > 0 && CanPaintNotice(now) ? opacity : 0;
    }

    private void Update()
    {
        if (source == null) return;
        var now = clock.Elapsed.TotalSeconds;
        CheckDesktopEdges(now);
        if (IsVisible && !FullscreenHidden) PollPasswordFocus(now);
        TickFocus(now);
        if (Progress.Tick(now, IsVisible && !paused && !FullscreenHidden) && settings != null)
            settings.RefreshCompanion();
        if (!IsVisible || FullscreenHidden) return;
        if (TickHandoff(now)) return;
        UpdateSmallFrogCue(now);
        var screenCursor = Native.Cursor();
        if (mouseHeld && !dragging && artwork.SupportsGrab && now - grabPressedAt >= .32)
            StartDrag(now);
        bool laughing = motion.Laughing(now);
        if (laughSoundPending && (!laughing || motion.LaughAge(now) >= 0))
        {
            laughSoundPending = false;
            if (laughing && CanPlayFrogLaugh) strikes.PlayFrogLaugh();
        }
        var movement = new Vector();
        if (previousCursor.HasValue)
        {
            var delta = screenCursor - previousCursor.Value;
            movement = source.CompositionTarget.TransformFromDevice.Transform(delta);
            if (dragging && artwork.SupportsGrab)
                motion.PullGrab(now, movement.X / Math.Max(.008, now - pointerSampleAt));
            else if (!laughing && !paused && !mouseHeld && delta.LengthSquared >= 2)
                motion.MoveMouse(now, delta.X, delta.Y, ShowPeripherals);
        }
        pointerSampleAt = now;
        previousCursor = screenCursor;
        var cursor = PointFromScreen(screenCursor);
        UpdatePettingContact(cursor, view.IsMouseOver, now);
        if (!laughing) UpdateFrogHeadRub(cursor, movement, view.IsMouseOver, now);
        view.Cursor = dragging && artwork.SupportsGrab ? Cursors.Hand : null;
        var dx = (cursor.X - Width * Naidan.BodyCenter / Naidan.SceneSize) / Width;
        var dy = (cursor.Y - Headroom - desiredSize * 113 / Naidan.SceneSize) / desiredSize;
        var distance = Math.Sqrt(dx * dx + dy * dy);
        var near = paused ? 0 : 1 - Naidan.Ease((distance - .25) / .42);
        // Distant cursor positions still change the bearing instead of pinning both axes to a corner.
        var reach = paused ? 0 : 1 / Math.Sqrt(.28 + distance * distance);
        motion.DragLean *= 0.82;
        // Aim from the face so a pointer over the eyes keeps the pupils centered.
        var gaze = new Vector(dx, dy + (113 - artwork.EyeLevel) / Naidan.SceneSize);
        gaze *= paused ? 0 : 1 / Math.Sqrt(.19 + gaze.LengthSquared);
        motion.Update(now, dx * reach, dy * reach, near, gaze, artwork.Roles[artwork.RoleIndex].IsFrog, ShowPeripherals);
        motion.UpdatePasswordLids(now, passwordFocused);
        view.InvalidateVisual();
    }

    internal void SetScale(double percent)
    {
        ResizePet(StandardSize * Naidan.Limit(percent, MinScale, MaxScale) / StandardScale);
    }

    internal void ResizePet(double size)
    {
        if (double.IsNaN(size) || double.IsInfinity(size) || Math.Abs(desiredSize - size) < .0001) return;
        if (handoff != null) FinishHandoff(clock.Elapsed.TotalSeconds);
        double left = Left - (size - desiredSize) / 2;
        double sceneTop = Top + Headroom - (size - desiredSize);
        if (source != null && IsVisible)
        {
            var work = CurrentDisplay.WorkingArea;
            var a = PointFromScreen(new Point(work.Left, work.Top));
            var b = PointFromScreen(new Point(work.Right, work.Bottom));
            double minLeft = Left + a.X, minTop = Top + a.Y;
            left = Naidan.Limit(left, minLeft, Math.Max(minLeft, Left + b.X - size));
            sceneTop = Naidan.Limit(sceneTop, minTop, Math.Max(minTop, Top + b.Y - size));
        }
        Left = left;
        ApplySize(size);
        Top = sceneTop - Headroom;
        SaveAppearanceSoon();
        if (settings != null) settings.RefreshState();
    }

    private void ApplySize(double size)
    {
        desiredSize = Width = size;
        Height = size + Headroom;
    }

    internal void SetPetOpacity(double percent)
    {
        PetOpacity = Naidan.Limit(percent / 100, .20, 1);
        view.Opacity = PetOpacity;
        SaveAppearanceSoon();
        if (settings != null) settings.RefreshState();
    }

    private void SaveAppearanceSoon()
    {
        appearanceSave.Stop();
        appearanceSave.Start();
    }

    internal void SetFrameMode(bool smooth)
    {
        SmoothFrames = smooth;
        UpdateRenderInterval();
        SavePosition();
        if (settings != null) settings.RefreshState();
    }

    private void UpdateRenderInterval()
    {
        timer.Interval = TimeSpan.FromSeconds(1d / (SmoothFrames ? 60 : 30));
    }

    internal void SetAlwaysOnTop(bool value)
    {
        Topmost = value;
        SavePosition();
        if (settings != null) settings.RefreshState();
    }

    internal Forms.Screen CurrentDisplay
    {
        get { return source == null ? Forms.Screen.PrimaryScreen : Forms.Screen.FromHandle(source.Handle); }
    }

    internal void MoveToDisplay(Forms.Screen display)
    {
        if (display == null || source == null) return;
        if (handoff != null) FinishHandoff(clock.Elapsed.TotalSeconds);
        Undock();
        var work = display.WorkingArea;
        var edge = new Point(work.Right, work.Bottom);
        if (PresentationSource.FromVisual(this) == null)
        {
            var corner = source.CompositionTarget.TransformFromDevice.Transform(edge);
            Left = corner.X - Width - 22;
            Top = corner.Y - Height - 14;
        }
        else
        {
            var corner = PointFromScreen(edge);
            Left += corner.X - Width - 22;
            Top += corner.Y - Height - 14;
        }
        SavePosition();
        if (settings != null) settings.RefreshDisplays();
    }

    private void LoadPosition()
    {
        var work = SystemParameters.WorkArea;
        Left = work.Right - Width - 22;
        Top = work.Bottom - Height - 14;
        if (!File.Exists(positionFile))
        {
#if COMPANION_PREVIEW
            Left = work.Left + 22;
#endif
            return;
        }
        var saved = File.ReadAllLines(positionFile);
        if (saved.Length >= 4) showKeyBubbles = saved[3] != "0";
        if (saved.Length >= 6) artwork.ShowPeripherals = saved[5] != "0";
        if (saved.Length >= 7) PrivacyMode = saved[6] == "1";
        if (saved.Length >= 8) paused = saved[7] == "1";
        if (saved.Length >= 9) passthrough = saved[8] == "1";
        if (saved.Length >= 10) StrikeSound = saved[9] != "0";
        double opacity;
        if (saved.Length >= 11 && double.TryParse(saved[10], NumberStyles.Float, CultureInfo.InvariantCulture, out opacity) &&
            !double.IsNaN(opacity) && !double.IsInfinity(opacity))
            PetOpacity = Naidan.Limit(opacity, .20, 1);
        if (saved.Length >= 12) SmoothFrames = saved[11] == "1";
        if (saved.Length >= 13) Topmost = saved[12] != "0";
        if (saved.Length >= 14)
        {
            EggOutfit outfit;
            if (string.Equals(saved[13], "painter", StringComparison.OrdinalIgnoreCase))
                artwork.Outfit = EggOutfit.Onsen;
            else if (Enum.TryParse(saved[13], true, out outfit) && Enum.IsDefined(typeof(EggOutfit), outfit))
                artwork.Outfit = outfit;
            // Older builds stored the chosen color in the single outfit slot.
            EggColor color;
            var colorName = saved.Length >= 15 ? saved[14] : saved[13];
            if (Enum.TryParse(colorName, true, out color) && Enum.IsDefined(typeof(EggColor), color))
                artwork.ShellColor = color;
        }
        int volume;
        if (saved.Length >= 16 && int.TryParse(saved[15], out volume)) strikes.KeyboardVolume = Math.Max(0, Math.Min(100, volume));
        if (saved.Length >= 17 && int.TryParse(saved[16], out volume)) strikes.MouseVolume = Math.Max(0, Math.Min(100, volume));
        AutoHideFullscreen = saved.Length >= 18 && saved[17] == "1";
        DockEnabled = saved.Length >= 19 && saved[18] == "1";
        artwork.Docked = DockEnabled && saved.Length >= 20 && saved[19] == "1";
        if (saved.Length >= 5)
        {
            var savedRole = Array.FindIndex(artwork.Roles, role => role.Id == saved[4]);
            if (savedRole >= 0) artwork.RoleIndex = savedRole;
        }
        double x, y, size;
        if (saved.Length < 3 || !double.TryParse(saved[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
            || !double.TryParse(saved[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)
            || !double.TryParse(saved[2], NumberStyles.Float, CultureInfo.InvariantCulture, out size)) return;
        if (double.IsNaN(size) || double.IsInfinity(size)) size = StandardSize;
        ApplySize(Naidan.Limit(size, StandardSize * MinScale / StandardScale, StandardSize * MaxScale / StandardScale));
        Left = work.Right - Width - 22;
        Top = work.Bottom - Height - 14;
        if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y)) return;
        if (x < SystemParameters.VirtualScreenLeft - Width * .5 ||
            x > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - Width * .5 ||
            y < SystemParameters.VirtualScreenTop - desiredSize * .4 ||
            y > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - desiredSize * .65) return;
        Left = x;
        Top = y - Headroom;
    }

    private void SavePosition()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(positionFile));
        var saved = Array.ConvertAll(new[] {handoff == null ? Left : handoffLeft,
            (handoff == null ? Top : handoffTop) + Headroom, desiredSize, showKeyBubbles ? 1d : 0d},
            value => value.ToString(CultureInfo.InvariantCulture));
        Array.Resize(ref saved, 20);
        saved[4] = artwork.Roles[artwork.RoleIndex].Id;
        saved[5] = ShowPeripherals ? "1" : "0";
        saved[6] = PrivacyMode ? "1" : "0";
        saved[7] = paused ? "1" : "0";
        saved[8] = passthrough ? "1" : "0";
        saved[9] = StrikeSound ? "1" : "0";
        saved[10] = PetOpacity.ToString(CultureInfo.InvariantCulture);
        saved[11] = SmoothFrames ? "1" : "0";
        saved[12] = Topmost ? "1" : "0";
        saved[13] = artwork.Outfit.ToString().ToLowerInvariant();
        saved[14] = artwork.ShellColor.ToString().ToLowerInvariant();
        saved[15] = KeyboardVolume.ToString(CultureInfo.InvariantCulture);
        saved[16] = MouseVolume.ToString(CultureInfo.InvariantCulture);
        saved[17] = AutoHideFullscreen ? "1" : "0";
        saved[18] = DockEnabled ? "1" : "0";
        saved[19] = artwork.Docked && !artwork.OnWindowEdge ? "1" : "0";
        File.WriteAllLines(positionFile, saved);
    }
}

internal sealed class PetView : FrameworkElement
{
    private readonly Artwork artwork;
    private readonly Motion motion;
    private readonly Stopwatch time;
    private readonly KeyBubble keyBubble;
    private ShiftScene handoff;
    private double handoffAt, extraHeadroom;
    internal double FocusNoticeOpacity;
    internal bool UpdateNotice;
    private bool paintedUpgrade;
    private FormattedText focusNotice;
    private double noticeSize, noticeDpi;
    private readonly Brush noticeBackground = new SolidColorBrush(Color.FromRgb(255, 246, 207));
    private readonly Pen noticeEdge = new Pen(new SolidColorBrush(Color.FromRgb(208, 175, 84)), 1);

    internal void BeginHandoff(ShiftScene scene, double start, double up)
    {
        handoff = scene; handoffAt = start; extraHeadroom = up;
        InvalidateVisual();
    }

    internal void EndHandoff()
    {
        handoff = null; extraHeadroom = 0;
        InvalidateVisual();
    }

    internal PetView(Artwork artwork, Motion motion, Stopwatch time, KeyBubble keyBubble)
    {
        this.artwork = artwork;
        this.motion = motion;
        this.time = time;
        this.keyBubble = keyBubble;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        System.Windows.Automation.AutomationProperties.SetName(this, "奶蛋角色");
    }

    protected override void OnRender(DrawingContext dc)
    {
        var now = time.Elapsed.TotalSeconds;
        var scene = handoff;
        if (scene != null)
        {
            double factor = ActualWidth / (Naidan.SceneSize + scene.LeftMargin + scene.RightMargin);
            dc.PushTransform(new MatrixTransform(factor, 0, 0, factor, scene.LeftMargin * factor,
                (Naidan.TopClearance + extraHeadroom) * factor));
            scene.Paint(dc, now - handoffAt);
            dc.Pop();
            return;
        }
        var scale = ActualWidth / Naidan.SceneSize;
        // Extend the transparent window above the scene without moving its desktop anchor.
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, 0, Naidan.TopClearance * scale));
        artwork.Paint(dc, motion, now);
        if (artwork.ShowPeripherals && !motion.Laughing(now))
            keyBubble.Paint(dc, now, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.Pop();
        if (FocusNoticeOpacity > 0 && ActualWidth >= 50) PaintFocusNotice(dc);
    }

    private void PaintFocusNotice(DrawingContext dc)
    {
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        double size = ActualWidth < 150 ? 10 : 12;
        if (focusNotice == null || noticeDpi != dpi || noticeSize != size || paintedUpgrade != UpdateNotice)
        {
            noticeDpi = dpi;
            noticeSize = size;
            paintedUpgrade = UpdateNotice;
            string label = UpdateNotice ? (size < 12 ? "有新版" : "有新版 · 右键查看")
                : (size < 12 ? "歇一会儿" : "专注完成，歇一会儿吧");
            focusNotice = new FormattedText(label,
                CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface("Microsoft YaHei UI, Segoe UI"), size, Brushes.SaddleBrown, dpi);
        }
        var w = focusNotice.Width + (size < 12 ? 12 : 18);
        var h = focusNotice.Height + (size < 12 ? 2 : 6);
        var x = (ActualWidth - w) * .5;
        var y = Math.Max(1, Math.Min(ActualWidth * .20, 58) - h - 3);
        dc.PushOpacity(FocusNoticeOpacity);
        dc.DrawRoundedRectangle(noticeBackground, noticeEdge, new Rect(x, y, w, h), h / 2, h / 2);
        dc.DrawText(focusNotice, new Point(x + (w - focusNotice.Width) / 2, y + (h - focusNotice.Height) / 2));
        dc.Pop();
    }

    internal Point ToScene(Point point)
    {
        var scene = handoff;
        var scale = (Naidan.SceneSize + (scene == null ? 0 : scene.LeftMargin + scene.RightMargin)) / ActualWidth;
        return new Point(point.X * scale - (scene == null ? 0 : scene.LeftMargin),
            point.Y * scale - Naidan.TopClearance - extraHeadroom);
    }

    internal Rect PanelBounds()
    {
        var bounds = artwork.PanelBounds(motion);
        var scene = handoff;
        double scale = ActualWidth / (Naidan.SceneSize + (scene == null ? 0 : scene.LeftMargin + scene.RightMargin));
        return new Rect((bounds.X + (scene == null ? 0 : scene.LeftMargin)) * scale, 0, bounds.Width * scale, ActualHeight);
    }

    protected override HitTestResult HitTestCore(PointHitTestParameters hit)
    {
        if (ActualWidth <= 0) return null;
        var point = ToScene(hit.HitPoint);
        if (handoff != null)
            return point.X >= 68 && point.X <= 205 && point.Y >= 11 && point.Y <= 198
                ? new PointHitTestResult(this, hit.HitPoint) : null;
        var x = (point.X - Naidan.BodyCenter) / 77;
        var y = (point.Y - 117) / 82;
        bool body = artwork.HasModel || artwork.HasSmallFrog ? artwork.BodyHit(point) : x * x + y * y <= 1;
        return body || (!motion.Laughing(time.Elapsed.TotalSeconds) && artwork.KeyAt(point) >= 0)
            ? new PointHitTestResult(this, hit.HitPoint) : null;
    }
}

// Observe five button transitions only. Never consume a click or keep pointer history.
internal sealed class WindowsMouseClicks : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint { internal int X, Y; }
    private delegate IntPtr MouseCallback(int code, IntPtr message, IntPtr data);
    private readonly MouseCallback callback;
    private readonly Action<int, bool, Point, IntPtr> deliver;
    private IntPtr handle;

    internal bool Active { get { return handle != IntPtr.Zero; } }

    internal static IntPtr WindowAt(Point screen)
    {
        return WindowFromPoint(new ScreenPoint { X = (int)Math.Round(screen.X), Y = (int)Math.Round(screen.Y) });
    }

    internal WindowsMouseClicks(Action<int, bool, Point, IntPtr> deliver)
    {
        this.deliver = deliver;
        callback = Receive;
        handle = SetWindowsHookEx(14, callback, GetModuleHandle(null), 0);
    }

    internal static bool Decode(int message, out int button, out bool down, int xButton = 0)
    {
        switch (message)
        {
            case 0x0201: button = -1; down = true; return true;
            case 0x0202: button = -1; down = false; return true;
            case 0x0204: button = 1; down = true; return true;
            case 0x0205: button = 1; down = false; return true;
            case 0x0207: button = 0; down = true; return true;
            case 0x0208: button = 0; down = false; return true;
            case 0x020B:
            case 0x020C:
                button = xButton == 1 ? 2 : 3;
                down = message == 0x020B;
                return xButton == 1 || xButton == 2;
            default: button = 0; down = false; return false;
        }
    }

    private IntPtr Receive(int code, IntPtr message, IntPtr data)
    {
        int button;
        bool down;
        if (code >= 0 && Decode(message.ToInt32(), out button, out down, (int)((uint)Marshal.ReadInt32(data, 8) >> 16)))
        {
            var screen = new ScreenPoint { X = Marshal.ReadInt32(data), Y = Marshal.ReadInt32(data, 4) };
            // Snapshot the target before focus changes or the pointer moves. Audio and rendering
            // are deferred by the receiver; the Windows callback does not run either.
#if MODERN_PREVIEW || MODERN_WINDOWS
            // Keep the click target lookup in the same physical coordinates as MSLLHOOKSTRUCT.
            var target = down ? WindowFromPhysicalPoint(screen) : IntPtr.Zero;
#else
            var target = down ? WindowFromPoint(screen) : IntPtr.Zero;
#endif
            deliver(button, down, new Point(screen.X, screen.Y), target);
        }
        return CallNextHookEx(handle, code, message, data);
    }

    public void Dispose()
    {
        if (handle != IntPtr.Zero) UnhookWindowsHookEx(handle);
        handle = IntPtr.Zero;
        GC.KeepAlive(callback);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int type, MouseCallback handler, IntPtr module, uint thread);
    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr handle);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr handle, int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(ScreenPoint point);
#if MODERN_PREVIEW || MODERN_WINDOWS
    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPhysicalPoint(ScreenPoint point);

    internal static Point ToPetScreen(IntPtr petHandle, Point physical)
    {
        var cursor = new ScreenPoint { X = (int)physical.X, Y = (int)physical.Y };
        // A failed transform cannot safely interpret physical coordinates as caller space.
        // This only runs for a pet-owned click, where the current caller-space cursor is a safe fallback.
        return PhysicalToLogicalPointForPerMonitorDPI(petHandle, ref cursor)
            ? new Point(cursor.X, cursor.Y) : Native.Cursor();
    }

    [DllImport("user32.dll")]
    private static extern bool PhysicalToLogicalPointForPerMonitorDPI(IntPtr hwnd, ref ScreenPoint point);
#endif
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string name);
}

// If the click listener cannot register, a Raw Input edge and a matching poll count once.
internal sealed class MouseButtonEdges
{
    private readonly bool[] down = new bool[5];
    private readonly double[] lastRaw = { -1, -1, -1, -1, -1 };

    internal bool Accept(int button, bool pressed, bool raw, double time)
    {
        int i = button + 1;
        if (raw) lastRaw[i] = time;
        else if (time - lastRaw[i] < .024) return false;
        if (down[i] == pressed) return false;
        down[i] = pressed;
        return true;
    }
}

[Flags]
internal enum InputAction
{
    None = 0, LeftDown = 1, LeftUp = 2, RightDown = 4, RightUp = 8,
    MiddleDown = 16, MiddleUp = 32, BackDown = 64, BackUp = 128, ForwardDown = 256,
    ForwardUp = 512, KeyDown = 1024, KeyUp = 2048
}

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RawDevice
    {
        internal ushort Page, Usage;
        internal uint Flags;
        internal IntPtr Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawHeader
    {
        internal uint Type, Size;
        internal IntPtr Device, WParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CursorPoint { internal int X, Y; }

    [DllImport("user32.dll")]
    private static extern bool RegisterRawInputDevices(RawDevice[] devices, uint count, uint size);
    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(IntPtr input, uint command, IntPtr data, ref uint size, uint header);
    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out CursorPoint point);
    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    internal static bool MouseButtonDown(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }
    [DllImport("user32.dll")]
    internal static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")]
    internal static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    private static readonly uint HeaderSize = (uint)Marshal.SizeOf(typeof(RawHeader));

    internal static bool RegisterInput(IntPtr target)
    {
        var keyboard = new RawDevice { Page = 1, Usage = 6, Flags = 0x100, Target = target };
        var mouse = new RawDevice { Page = 1, Usage = 2, Flags = 0x100, Target = target };
        return RegisterRawInputDevices(new[] { keyboard, mouse }, 2, (uint)Marshal.SizeOf(typeof(RawDevice)));
    }

    internal static InputAction ReadAction(IntPtr input, IntPtr buffer, out int key, out int scan, out bool extended)
    {
        key = 0;
        scan = 0;
        extended = false;
        uint size = 128;
        var copied = GetRawInputData(input, 0x10000003, buffer, ref size, HeaderSize);
        if (copied == uint.MaxValue || copied < HeaderSize + 6) return InputAction.None;
        var data = (int)HeaderSize;
        var type = Marshal.ReadInt32(buffer);
        if (type == 0)
        {
            var buttons = Marshal.ReadInt16(buffer, data + 4);
            return (InputAction)(buttons & 0x3ff);
        }
        if (type != 1 || copied < HeaderSize + 8) return InputAction.None;
        var flags = Marshal.ReadInt16(buffer, data + 2);
        scan = (ushort)Marshal.ReadInt16(buffer, data);
        key = (ushort)Marshal.ReadInt16(buffer, data + 6);
        extended = (flags & 2) != 0;
        if (key == 0xff) return InputAction.None;
        return (flags & 1) == 0 ? InputAction.KeyDown : InputAction.KeyUp;
    }

    internal static Point Cursor()
    {
        CursorPoint point;
        GetCursorPos(out point);
        return new Point(point.X, point.Y);
    }
}

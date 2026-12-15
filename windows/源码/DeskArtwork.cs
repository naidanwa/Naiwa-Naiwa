using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal struct FrogArmJoint
{
    internal readonly Point Center, OuterStart, OuterElbow, InnerStart, InnerElbow;

    internal FrogArmJoint(Point center, Point outerStart, Point outerElbow, Point innerStart, Point innerElbow)
    {
        Center = center;
        OuterStart = outerStart;
        OuterElbow = outerElbow;
        InnerStart = innerStart;
        InnerElbow = innerElbow;
    }
}

internal sealed class DeskArtwork
{
    internal static readonly Rect Keyboard = new Rect(80, 166, 142, 60);
    internal static readonly Rect Mouse = new Rect(41, 174, 29, 38);
    private static Point SideTarget(Rect box, int button)
    {
        return new Point(box.X + box.Width * .16, box.Y + box.Height * (button == 2 ? .49 : .61));
    }

    internal static Point MouseBubbleOrigin(Motion pose)
    {
        return new Point(Mouse.X + Mouse.Width * .5 + pose.MouseX, Mouse.Top + pose.MouseY);
    }

    internal static bool MouseHit(Point scene, Motion pose)
    {
        var box = Mouse;
        box.Offset(pose.MouseX, pose.MouseY);
        double x = (scene.X - box.X) / box.Width * 2 - 1;
        double y = (scene.Y - box.Y) / box.Height * 2 - 1;
        return x * x + y * y <= 1;
    }
    private static readonly BitmapImage keyboard = Artwork.Load("keyboard-naidan.png");
    private static readonly BitmapImage mouse = Artwork.Load("mouse-naidan.png");
    private readonly Brush contactShadow = new RadialGradientBrush(Color.FromArgb(143, 102, 68, 21),
        Color.FromArgb(0, 102, 68, 21));
    private readonly Brush palmFeather = new LinearGradientBrush(Colors.Transparent, Colors.Black,
        new Point(.5, 0), new Point(.5, .18));
    private readonly Brush frogPalmFeather = new LinearGradientBrush(Colors.Transparent, Colors.Black,
        new Point(.5, .075), new Point(.5, .295));
    // Same coverage as before. Unlike the old single orange wash, the two
    // wrist ends follow the different lighting of DrawFrogForearm on each side.
    private static readonly Brush LeftFrogPalm = PalmTone(Color.FromArgb(132, 226, 201, 91), Color.FromArgb(107, 223, 194, 88));
    private static readonly Brush RightFrogPalm = PalmTone(Color.FromArgb(132, 205, 185, 81), Color.FromArgb(107, 203, 183, 80));

    private static Brush PalmTone(Color wrist, Color heel)
    {
        var tone = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(wrist, 0),
            new GradientStop(heel, .36),
            new GradientStop(Color.FromArgb(94, 110, 86, 39), .64),
            new GradientStop(Color.FromArgb(188, 103, 81, 40), 1)
        }, new Point(.5, 0), new Point(.5, .68));
        tone.Freeze();
        return tone;
    }

    private static readonly Brush Ball = BallMaterial();

    private static readonly Brush ChristmasBall = BallMaterial(true);

    private static readonly Brush StrawberryBall = BallMaterial(true, CharacterPalette.MacaronColor(EggColor.Strawberry));
    private static readonly Brush MintBall = BallMaterial(true, CharacterPalette.MacaronColor(EggColor.Mint));
    private static readonly Brush TaroBall = BallMaterial(true, CharacterPalette.MacaronColor(EggColor.Taro));
    private static readonly Brush SkyBall = BallMaterial(true, CharacterPalette.MacaronColor(EggColor.Sky));

    private static Brush OutfitBall(EggColor color, bool christmas)
    {
        switch (color)
        {
            case EggColor.Strawberry: return StrawberryBall;
            case EggColor.Mint: return MintBall;
            case EggColor.Taro: return TaroBall;
            case EggColor.Sky: return SkyBall;
            default: return christmas ? ChristmasBall : Ball;
        }
    }

    private static Brush BallMaterial(bool christmas = false, Color? macaron = null)
    {
        var skin = new RadialGradientBrush { Center = new Point(.43, .4), GradientOrigin = new Point(.29, .23),
            RadiusX = .68, RadiusY = .71 };
        skin.GradientStops.Add(new GradientStop(christmas ? Color.FromRgb(250, 232, 112) : CharacterPalette.Skin(Color.FromRgb(255, 237, 169), true), 0));
        skin.GradientStops.Add(new GradientStop(christmas ? CharacterPalette.FrogBase : CharacterPalette.Skin(Color.FromRgb(255, 221, 127), true), .48));
        skin.GradientStops.Add(new GradientStop(christmas ? Color.FromRgb(219, 183, 75) : CharacterPalette.Skin(Color.FromRgb(239, 184, 77), true), .80));
        skin.GradientStops.Add(new GradientStop(christmas ? Color.FromRgb(194, 157, 65) : CharacterPalette.Skin(Color.FromRgb(201, 143, 55), true), 1));
        if (macaron.HasValue)
            foreach (var stop in skin.GradientStops)
                stop.Color = CharacterPalette.MacaronShade(stop.Color, macaron.Value);
        skin.Freeze();
        return skin;
    }
    private static readonly Brush KeyWell = new LinearGradientBrush(Color.FromRgb(160, 99, 22),
        Color.FromRgb(211, 153, 54), 90);

    internal static double HandReach(double seated) { return Naidan.Ease((seated - .45) / .55); }

    internal void Paint(DrawingContext dc, Matrix body, Motion pose, double center, double time,
        BitmapSource palm, FrogArmJoint? leftElbow, FrogArmJoint? rightElbow, double handOpacity, double peripheralOpacity,
        double seatedScale, bool relaxedArms, EggColor eggColor, bool christmas, bool drawHardware = true, bool shiftLaugh = false)
    {
        var mouseBox = Mouse;
        mouseBox.Offset(pose.MouseX, pose.MouseY);
        var button = new Point(mouseBox.X + mouseBox.Width * (pose.MouseButton < 0 ? .34 : pose.MouseButton > 0 ? .66 : .50),
            mouseBox.Y + mouseBox.Height * .65);
        if (pose.MouseButton >= 2) button = SideTarget(mouseBox, pose.MouseButton);
        var mouseTarget = leftElbow.HasValue
            ? new Point(mouseBox.X + mouseBox.Width * .38, mouseBox.Y + mouseBox.Height * .61)
            : Lerp(new Point(mouseBox.X + mouseBox.Width * .46, mouseBox.Y + mouseBox.Height * .52), button, pose.MousePress);

        if (drawHardware && peripheralOpacity > 0)
        {
            if (peripheralOpacity < 1) dc.PushOpacity(peripheralOpacity);
            DrawMirroredImage(dc, keyboard, Keyboard, 1);
            for (int i = 0; i < DeskKeys.All.Length; i++)
                DrawKeyContact(dc, DeskKeys.All[i], pose.CapDepth(i, time));
            DrawMirroredImage(dc, mouse, mouseBox, -1);
            if (!leftElbow.HasValue) DrawContactShadow(dc, button, Math.Max(pose.MousePress, pose.MouseImpact(time)), 4.7, 3.8);
            if (peripheralOpacity < 1) dc.Pop();
        }

        if (handOpacity <= 0) return;
        if (handOpacity < 1) dc.PushOpacity(handOpacity);
        // The frog's elbows must settle behind the keyboard before reaching out from standing height.
        double seated = leftElbow.HasValue ? HandReach(peripheralOpacity) : 1;
        DrawHand(dc, body, pose, center, time, -1, DeskKeys.Target(pose.LeftCap).Point, mouseTarget,
            palm, leftElbow, seatedScale, seated, relaxedArms, eggColor, christmas, shiftLaugh);
        DrawHand(dc, body, pose, center, time, 1, DeskKeys.Target(pose.RightCap).Point, mouseTarget,
            palm, rightElbow, seatedScale, seated, relaxedArms, eggColor, christmas, shiftLaugh);
        if (handOpacity < 1) dc.Pop();
    }

    internal void PaintShiftHardware(DrawingContext dc, double x, double y)
    {
        var mouseBox = Mouse;
        mouseBox.Offset(x, y);
        DrawMirroredImage(dc, keyboard, Keyboard, 1);
        DrawMirroredImage(dc, mouse, mouseBox, -1);
    }

    private void DrawKeyContact(DrawingContext dc, DeskKey key, double press)
    {
        if (press < .015) return;
        double depth = DeskKeys.Travel * press;
        dc.PushClip(key.Face);
        dc.DrawRectangle(KeyWell, null, key.Face.Bounds);
        dc.PushTransform(new TranslateTransform(0, depth));
        dc.PushClip(key.Face);
        DrawMirroredImage(dc, keyboard, Keyboard, 1);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    internal void PaintSmallFrogHands(DrawingContext dc, CharacterArt role, SmallFrogSurface surface, Matrix body, Rect box,
        Motion pose, double opacity)
    {
        dc.PushOpacity(opacity);
        for (int side = -1; side <= 1; side += 2)
        {
            double keyReach = side < 0 ? pose.Left : pose.Right;
            double mouseReach = side < 0 ? Naidan.Ease(pose.MouseReach) : 0;
            double reach = SmallFrogArtwork.Reach(pose, side);
            if (reach <= .025) continue;
            double keyDepth = side < 0 ? pose.LeftPress : pose.RightPress;
            var key = DeskKeys.Target(side < 0 ? pose.LeftCap : pose.RightCap).Point;
            key.Y += DeskKeys.Travel * keyDepth;
            var mouse = new Point(Mouse.X + Mouse.Width * (pose.MouseButton < 0 ? .36 : pose.MouseButton > 0 ? .64 : .50) + pose.MouseX,
                Mouse.Y + Mouse.Height * (.52 + .13 * pose.MousePress) + pose.MouseY);
            if (pose.MouseButton >= 2)
            {
                var boxAtMouse = Mouse;
                boxAtMouse.Offset(pose.MouseX, pose.MouseY);
                mouse = Lerp(mouse, SideTarget(boxAtMouse, pose.MouseButton), pose.MousePress);
            }
            double mouseWeight = mouseReach / Math.Max(.001, keyReach * (1 - mouseReach) + mouseReach);
            DrawContactShadow(dc, key, keyDepth * (1 - mouseReach) * .42, 5, 2.6);
            SmallFrogArtwork.PaintArm(dc, role, surface.ProjectShoulder(body, box, side),
                box, side, reach, Lerp(key, mouse, mouseWeight));
        }
        dc.Pop();
    }

    private static void DrawMirroredImage(DrawingContext dc, ImageSource image, Rect bounds, int vertical)
    {
        dc.PushTransform(new ScaleTransform(-1, vertical,
            bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2));
        dc.DrawImage(image, bounds);
        dc.Pop();
    }

    private void DrawContactShadow(DrawingContext dc, Point point, double press, double width, double height)
    {
        if (press < .015) return;
        dc.PushOpacity(press);
        dc.DrawEllipse(contactShadow, null, point + new Vector(.65, 1.3), width, height);
        dc.Pop();
    }

    private void DrawHand(DrawingContext dc, Matrix body, Motion pose, double center, double time,
        int side, Point key, Point mouseTarget, BitmapSource palm, FrogArmJoint? frogElbow,
        double seatedScale, double seated, bool relaxedArms, EggColor eggColor, bool christmas, bool shiftLaugh)
    {
        var keyReach = (side < 0 ? pose.Left : pose.Right) * seated;
        var keyDepth = (side < 0 ? pose.LeftPress : pose.RightPress) * seated;
        var touch = side < 0 ? pose.TouchLeft : pose.TouchRight;
        var useMouse = side < 0 ? Naidan.Ease(pose.MouseReach) * seated : 0;
        if (palm == null)
        {
            // The bottom of the sphere is the contact point for both the cap and the mouse.
            // Match the center of the old palm at rest, in front of the chest.
            var idle = body.Transform(new Point(center + side * (35 - 25 * pose.Clap - 7 * touch
                - 3 * pose.GrabAmount) + pose.LookX * 3 - .26 * pose.GrabSwing,
                123 + 11 * pose.Sleep - 8 * touch - 9 * pose.Clap + 16 * pose.GrabAmount));
            if (christmas)
            {
                // Rest below the rolled scarf, leaving room for the tassel as the body turns.
                var ready = new Point(center + side * 52 + 10 * pose.LookX, 144 + 4 * pose.LookY - 4 * touch);
                idle = Lerp(body.Transform(ready), idle, Math.Max(pose.Clap, pose.GrabAmount));
            }
            var pressure = keyDepth * (1 - useMouse) + useMouse * pose.MousePress;
            double radiusY = 9.5 - 1.65 * pressure, radiusX = 9.5 + 1.05 * pressure;
            key.Y += DeskKeys.Travel * keyDepth - radiusY;
            mouseTarget.Y += 1.25 * pose.MousePress - radiusY;
            var ball = Lerp(Lerp(idle, key, keyReach), mouseTarget, useMouse);
            double arc = 7;
            if (christmas)
            {
                // Pass below the fringe before crossing the keyboard. Keep both endpoints fixed.
                double across = side < 0 ? 0 : Naidan.Ease((idle.X - key.X) / 20);
                ball.X += (idle.X - key.X) * across * keyReach * (1 - keyReach);
                arc = side < 0 ? 1 : 3 - 10.5 * across;
            }
            ball.Y -= arc * Math.Sin(Math.PI * keyReach) * (1 - useMouse) + 9 * Math.Sin(Math.PI * useMouse);
            DrawContactShadow(dc, ball + new Vector(0, radiusY - 1), Math.Min(1, keyReach + useMouse),
                radiusX, 3.3);
            dc.DrawEllipse(OutfitBall(eggColor, christmas), null, ball, radiusX, radiusY);
            return;
        }
        bool frog = frogElbow.HasValue;
        if (frog && side < 0) useMouse = pose.FrogMouse;
        var resting = body.Transform(frog
            ? new Point(center + side * (7.6 - 7 * pose.Clap + 1.6 * touch - 1.8 * pose.PatTurn
                - 1.5 * pose.PatDodge - .85 * pose.PatShy + 6 * pose.GrabAmount)
                + pose.LookX * 3 + pose.PatTurn * (side < 0 ? 14 : 6),
                95 - 4 * pose.Clap - 3 * touch + pose.LookY * 2 - side * 1.06 * pose.PatTurn
                - 1.35 * pose.PatDodge + .60 * pose.PatShy + 8 * pose.GrabAmount)
            : relaxedArms ? new Point(center + side * (49 - 26 * pose.Clap - 7 * touch),
                148 - 14 * pose.Clap - 7 * touch + 5 * pose.Sleep)
            : new Point(
            center + side * (27 - 21 * pose.Clap - 6 * touch + (pose.Dragging ? 24 : 0)),
            114 - 11 * touch + 31 * pose.Sleep + (pose.Dragging ? 23 : 0)));
        key.Y += DeskKeys.Travel * keyDepth;
        if (!frog) mouseTarget.Y += 1.25 * pose.MousePress;

        var fingertips = Lerp(Lerp(resting, key, keyReach), mouseTarget, useMouse);
        double typing = 0, keyAngle = side * 8;
        if (frog)
        {
            if (pose.OnLedge) resting = Lerp(resting, body.Transform(new Point(center + side * 17, 114)), pose.LedgeRest);
            else
            {
                resting.X += side * 2.8 * pose.BellyRub * Math.Sin(time * 5);
                resting.Y += 4.4 * pose.BellyRub * Math.Cos(time * 5);
            }
            // Let the palm face the keyboard as it settles behind the keys.
            var home = DeskKeys.Target(side < 0 ? DeskKeys.HomeLeft : DeskKeys.HomeRight).Point;
            home.Y = Keyboard.Top - 6 + 9 * pose.Typing;
            var ready = pose.FrogReady * (1 - .84 * useMouse) * seated;
            var prepared = Lerp(resting, home, ready);
            // Travel straight from the current mouse pose to the cap, without detouring via the belly.
            fingertips = Lerp(FrogHandArc(prepared, mouseTarget, side, useMouse), key, keyReach);
            fingertips.Y -= (5 - 3 * pose.Typing) * Math.Sin(Math.PI * keyReach);
            useMouse *= 1 - keyReach;
            typing = Math.Max(keyReach, ready);
            // Roll the palm as it arcs around the elbow, before computing the wrist.
            double across = (fingertips.X - frogElbow.Value.Center.X) / seatedScale;
            double clearance = frogElbow.Value.Center.Y + seatedScale * (28 - .041 * across * across);
            fingertips.Y += Math.Max(0, clearance - fingertips.Y) * Naidan.Ease(Math.Max(typing, useMouse) / .23);
            var toHand = fingertips - frogElbow.Value.Center;
            // The waiting palm points along the bent forearm and rolls down only as it reaches a key.
            double turnLimit = 65 - 29 * Naidan.Ease(keyReach);
            keyAngle = Naidan.Limit(-Math.Atan2(toHand.X, toHand.Y) * 180 / Math.PI, -turnLimit, turnLimit);
        }
        else
        {
            fingertips.Y -= 5 * Math.Sin(Math.PI * keyReach) * (1 - useMouse)
                + 7 * Math.Sin(Math.PI * useMouse);
        }
        double roll = frog ? Naidan.Ease(typing) : keyReach;
        var angle = AngleBetween(side * (frog ? 78 - 46 * pose.LedgeRest + 12 * pose.Clap - 19 * pose.GrabAmount
            : relaxedArms ? 12 + 57 * pose.Clap + 12 * touch : 146 - 104 * pose.Sleep + 17 * touch)
            + pose.Tilt + (!frog && pose.Dragging ? side * 81 : 0), keyAngle, frog ? Naidan.Ease(Math.Max(typing * 3.25, useMouse * 2.45)) : roll);
        double grip = frog ? Naidan.Ease((useMouse - .42) / .55) : 0;
        if (grip > 0)
        {
            var toMouse = mouseTarget - frogElbow.Value.Center;
            double direction = Math.Atan2(-toMouse.X, toMouse.Y) * 180 / Math.PI;
            angle = AngleBetween(angle, Naidan.Limit(direction + 3, 7, 39), grip);
        }
        else if (!frog) angle = AngleBetween(angle, 40 - 8 * pose.MousePress, useMouse);
        var radians = angle * Math.PI / 180.0;
        var pointing = new Vector(-Math.Sin(radians), Math.Cos(radians));

        double departure = Math.Max(Math.Max(keyReach, useMouse), typing);
        double restingWeight = 1 - Naidan.Ease(departure);
        double armZoom = frog ? seatedScale * (1 + .22 * pose.PatZoom) : 1;
        double farArm = frog && side > 0 ? pose.PatTurn : 0;
        double palmSize = frog ? (18.7 + 3.5 * restingWeight + 1.2 * grip) * armZoom : 23;
        double palmHeight = frog ? palmSize - 1.8 * keyDepth * (1 - useMouse) : palmSize;
        var palmWidth = palmSize * palm.PixelWidth / palm.PixelHeight * (frog ? 1.08 + .045 * roll + .065 * grip - .23 * farArm : 1);
        // Mirror the palm so the two thumbs point inward in the resting pose.
        var indexX = side > 0 ? .60 : .40;
        var wristX = frog ? (side > 0 ? .586 : .414) : (side > 0 ? .49 : .51);
        double wristAcross = (wristX - indexX) * palmWidth;
        var wrist = PalmWrist(fingertips, pointing, palmHeight, wristAcross, frog ? .775 : .82);
        if (frog)
        {
            var elbow = frogElbow.Value;
            var upperAxis = body.Transform(new Vector(side * .17 - .56 * farArm, 1));
            upperAxis.Normalize();
            if (useMouse > 0)
            {
                var movingAxis = (elbow.OuterElbow - elbow.OuterStart) + (elbow.InnerElbow - elbow.InnerStart);
                movingAxis.Normalize();
                upperAxis += (movingAxis - upperAxis) * useMouse;
                upperAxis.Normalize();
                // Keep the wrist planted while the fingers roll onto the selected button.
                double press = grip * pose.MousePress;
                if (press > 0)
                {
                    angle += (pose.MouseButton < 0 ? 2 : pose.MouseButton > 0 ? -2 : 0) * press;
                    palmHeight += 1.45 * press;
                    double pressed = angle * Math.PI / 180;
                    var axis = new Vector(-Math.Sin(pressed), Math.Cos(pressed));
                    fingertips = wrist + axis * (.775 * palmHeight) - new Vector(axis.Y, -axis.X) * wristAcross;
                }
                DrawContactShadow(dc, Lerp(wrist, fingertips, .69), .34 * grip, 10, 6.5);
            }
            DrawFrogForearm(dc, elbow, wrist, upperAxis, pointing, side, restingWeight,
                armZoom * (1 - .25 * farArm), palmWidth * .245, palmHeight, roll * (1 - useMouse), farArm, Naidan.Ease(useMouse / .75), shiftLaugh);
            DrawContactShadow(dc, Lerp(wrist, fingertips, .55) + new Vector(0, 3),
                .45 * (1 - Naidan.Ease(departure / .45)) * (1 - pose.Clap), 11.5, 4);
            DrawContactShadow(dc, key, keyDepth * (1 - useMouse) * .45, 5, 2.6);
        }
        else DrawArm(dc, body.Transform(relaxedArms
            ? new Point(center + side * 39, 113 + 5 * pose.Sleep)
            : new Point(center + side * 42, 140 + 9 * pose.Sleep)), wrist, pointing);
        dc.PushTransform(new RotateTransform(angle, fingertips.X, fingertips.Y));
        var palmBox = new Rect(fingertips.X - palmWidth * indexX,
            fingertips.Y - palmHeight * .988, palmWidth, palmHeight);
        bool mirror = side < 0;
        if (mirror)
            dc.PushTransform(new ScaleTransform(-1, 1, palmBox.X + palmWidth / 2, fingertips.Y));
        dc.PushOpacityMask(frog ? frogPalmFeather : palmFeather);
        dc.DrawImage(palm, palmBox);
        if (frog)
        {
            dc.PushOpacityMask(new ImageBrush(palm));
            dc.DrawRectangle(side < 0 ? LeftFrogPalm : RightFrogPalm, null, palmBox);
            dc.Pop();
        }
        dc.Pop();
        if (mirror) dc.Pop();
        dc.Pop();
    }

    private static Point PalmWrist(Point fingertips, Vector pointing, double palmHeight, double across, double depth)
    {
        return fingertips - pointing * (palmHeight * depth) + new Vector(pointing.Y, -pointing.X) * across;
    }

    private static Point FrogHandArc(Point start, Point target, int side, double travel)
    {
        // Pull away from the belly first, then approach the key or button from above.
        var liftOff = start + new Vector(side * 7, 31);
        var hover = target + new Vector(0, -Math.Min(15, Math.Abs(target.Y - start.Y) * .18));
        var middle = Lerp(liftOff, hover, travel);
        var departure = Lerp(Lerp(start, liftOff, travel), middle, travel);
        var arrival = Lerp(middle, Lerp(hover, target, travel), travel);
        return Lerp(departure, arrival, travel);
    }

    private static void DrawFrogForearm(DrawingContext dc, FrogArmJoint joint, Point wrist,
        Vector upperAxis, Vector pointing, int side, double restingWeight, double widthScale, double wristWidth, double palmHeight, double typing, double farArm, double grip, bool shiftLaugh)
    {
        var elbow = joint.Center + new Vector(-2.75 * farArm, 0);
        var reach = wrist - elbow;
        double reachLength = reach.Length;
        var seam = elbow - upperAxis * (9 * widthScale);
        var lowerAxis = reachLength > .001 ? reach / reachLength : upperAxis;
        var lowerOuter = new Vector(lowerAxis.Y * side, -lowerAxis.X * side);
        var bendStart = elbow + upperAxis * Math.Min(17, reachLength * .62)
            + new Vector(side * Math.Min(3.4, reachLength * .17), 0);
        bendStart = Lerp(bendStart, elbow + upperAxis * Math.Min(13, reachLength * .46)
            + lowerAxis * Math.Min(5.4, reachLength * .21), typing);
        double aligned = Naidan.Ease((Vector.Multiply(pointing, lowerAxis) - .32) / .64);
        var bendEnd = wrist - pointing * (Math.Min(18, reachLength * .40) * (.26 + .74 * aligned));
        var upperOuter = new Vector(upperAxis.Y * side, -upperAxis.X * side);
        var wristOuter = new Vector(pointing.Y * side, -pointing.X * side);
        var cuffWidth = wristOuter * wristWidth;
        double approachLength = Math.Min(5.8 * widthScale, reachLength * .27);
        var beforeWrist = wrist - pointing * approachLength;
        var wristHandle = pointing * (approachLength / 3);
        double forearmHandle = Math.Min(5.4 * widthScale, reachLength * .19);
        var outerApproach = beforeWrist + wristOuter * (wristWidth + (.95 - .55 * grip) * widthScale);
        // The sprite widens into the thumb. Carry that slope back into the wrist.
        double thumbSpread = (1.12 + .43 * restingWeight) * wristWidth / palmHeight;
        var innerWristAxis = pointing - wristOuter * (thumbSpread * (1 - grip));
        var innerApproach = wrist - cuffWidth - innerWristAxis * approachLength
            - wristOuter * ((1.15 - .69 * grip) * widthScale * (1 - restingWeight));
        var innerWristHandle = innerWristAxis * (approachLength / 3);
        var forearm = new StreamGeometry();
        using (var path = forearm.Open())
        {
            var outerStart = joint.OuterStart;
            var outerElbow = joint.OuterElbow + upperOuter * (.25 * widthScale);
            var outerTangent = outerElbow - outerStart;
            outerTangent.Normalize();
            // Blend the elbow into the line of the extended arm, keeping the wrist tangent continuous.
            var elbowAxis = outerTangent + (lowerAxis - outerTangent) * (.44 * grip);
            var elbowHandle = elbowAxis * Math.Min(12 * widthScale, reachLength * .32);
            var fullness = lowerOuter * ((2.1 - 1.75 * grip) * widthScale * Naidan.Ease((reachLength / widthScale - 18) / 24));
            path.BeginFigure(outerStart, true, true);
            path.LineTo(outerElbow, true, true);
            path.BezierTo(outerElbow + elbowHandle, outerApproach - pointing * forearmHandle + fullness, outerApproach, true, true);
            path.BezierTo(outerApproach + wristHandle, wrist + cuffWidth - wristHandle, wrist + cuffWidth, true, true);
            path.QuadraticBezierTo(wrist + pointing * (.235 * palmHeight), wrist - cuffWidth, true, true);
            path.BezierTo(wrist - cuffWidth - innerWristHandle, innerApproach + innerWristHandle, innerApproach, true, true);
            var crease = joint.InnerElbow - joint.InnerStart;
            var creaseAxis = crease / crease.Length;
            var toWrist = wrist - cuffWidth - joint.InnerElbow;
            toWrist /= Math.Max(4 * widthScale, toWrist.Length);
            var innerAxis = creaseAxis * .68 + toWrist * .32;
            innerAxis.Normalize();
            innerAxis += (lowerAxis - innerAxis) * (.51 * grip);
            var innerHandle = innerAxis * Math.Min(8 * widthScale, reachLength * .22);
            path.BezierTo(innerApproach - innerWristAxis * forearmHandle - fullness,
                joint.InnerElbow + innerHandle, joint.InnerElbow, true, true);
            path.BezierTo(joint.InnerElbow - innerAxis * (crease.Length / 3),
                joint.InnerStart + crease / 3, joint.InnerStart, true, true);
        }
        forearm.Freeze();
        double light = Vector.Multiply(lowerOuter, new Vector(-.32, -.94));
        var mid = Lerp(Lerp(seam, bendStart, .75), Lerp(wrist, bendEnd, .75), .5);
        var across = lowerOuter * (8.1 * widthScale);
        var lowerSkin = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute,
            StartPoint = mid + across, EndPoint = mid - across };
        var outerColor = side < 0 ? Color.FromRgb(216, 169, 70) : Color.FromRgb(204, 154, 61);
        var litColor = side < 0 ? Color.FromRgb(237, 205, 88) : Color.FromRgb(227, 191, 79);
        var innerColor = side < 0 ? Color.FromRgb(207, 149, 57) : Color.FromRgb(199, 139, 53);
        lowerSkin.GradientStops.Add(new GradientStop(shiftLaugh ? CharacterPalette.FrogLaughSkin(outerColor) : outerColor, 0));
        lowerSkin.GradientStops.Add(new GradientStop(shiftLaugh ? CharacterPalette.FrogLaughSkin(litColor) : litColor, .46 - .13 * light));
        lowerSkin.GradientStops.Add(new GradientStop(shiftLaugh ? CharacterPalette.FrogLaughSkin(innerColor) : innerColor, 1));

        // Follow the bend so the elbow blend stays off the palm when the arm folds.
        var fadeAxis = upperAxis + lowerAxis * .65;
        fadeAxis.Normalize();
        var attachment = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute, StartPoint = seam,
            EndPoint = seam + fadeAxis * ((8.3 + 2.2 * typing) * widthScale)
        };
        attachment.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
        attachment.GradientStops.Add(new GradientStop(Color.FromArgb(36, 0, 0, 0), .27));
        attachment.GradientStops.Add(new GradientStop(Color.FromArgb(220, 0, 0, 0), .79));
        attachment.GradientStops.Add(new GradientStop(Colors.Black, 1));
        dc.PushOpacityMask(attachment);
        dc.DrawGeometry(lowerSkin, null, forearm);
        dc.Pop();
    }

    private static void DrawArm(DrawingContext dc, Point shoulder, Point wrist, Vector pointing)
    {
        var length = (wrist - shoulder).Length;
        if (length < 1.3) return;
        var travel = (wrist - shoulder) / length;
        var across = new Vector(-travel.Y, travel.X);
        var cuff = new Vector(-pointing.Y, pointing.X);
        if (Vector.Multiply(across, cuff) < 0) cuff = -cuff;
        var stretch = Naidan.Limit((length - 13) / 68, 0, 1);
        var upperWidth = 8.7 - 2.1 * stretch;
        var wristWidth = 6.2 - 1.1 * stretch;

        var bend = (wrist - shoulder).X > 0 ? -1 : 1;
        var elbow = Lerp(shoulder, wrist, .38) + across * (bend * Math.Min(5.0, length * .10));
        var forearm = wrist - pointing * Math.Min(10, length * .22);
        var sleeve = new StreamGeometry();
        using (var g = sleeve.Open())
        {
            var a = shoulder + across * upperWidth;
            var b = wrist + cuff * wristWidth;
            var c = wrist - cuff * wristWidth;
            var d = shoulder - across * upperWidth;
            g.BeginFigure(a, true, true);
            g.BezierTo(elbow + across * upperWidth, forearm + cuff * wristWidth, b, true, false);
            g.QuadraticBezierTo(wrist + pointing * 6, c, true, false);
            g.BezierTo(forearm - cuff * wristWidth, elbow - across * upperWidth, d, true, false);
            g.QuadraticBezierTo(shoulder - travel * (upperWidth + 2), a, true, false);
        }
        sleeve.Freeze();
        var lightSide = across.Y > 0.08 ? -across : across;
        if (Math.Abs(across.Y) <= .08 && across.X > 0) lightSide = -across;
        var mid = Lerp(shoulder, wrist, .5);
        var skin = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = mid + lightSide * (upperWidth + 2),
            EndPoint = mid - lightSide * (upperWidth + 3)
        };
        skin.GradientStops.Add(new GradientStop(CharacterPalette.Skin(Color.FromRgb(250, 216, 133)), 0));
        skin.GradientStops.Add(new GradientStop(CharacterPalette.Skin(Color.FromRgb(255, 224, 148)), .31));
        skin.GradientStops.Add(new GradientStop(CharacterPalette.Skin(Color.FromRgb(250, 210, 121)), .65));
        skin.GradientStops.Add(new GradientStop(CharacterPalette.Skin(Color.FromRgb(229, 172, 74)), 1));
        var fade = new LinearGradientBrush(Colors.Transparent, Colors.Black, 0)
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = shoulder - travel * 4,
            EndPoint = shoulder + travel * Math.Min(8, length * .56)
        };
        dc.PushOpacityMask(fade);
        dc.DrawGeometry(skin, null, sleeve);
        dc.Pop();
    }

    private static Point Lerp(Point from, Point to, double amount)
    {
        return from + (to - from) * amount;
    }

    private static double AngleBetween(double from, double to, double amount)
    {
        return from + ((to - from + 540) % 360 - 180) * amount;
    }
}

internal sealed class DeskKey
{
    internal readonly int Code;
    internal readonly string Name;
    internal readonly Point Center;
    internal readonly Geometry Face;

    internal DeskKey(int code, string name, double x, double y, double width = 76, double height = 76)
    {
        Code = code;
        Name = name;
        var board = DeskArtwork.Keyboard;
        // Coordinates are measured on the display sprite before its horizontal mirror.
        Center = new Point(board.Right - x * board.Width / 920, board.Top + y * board.Height / 391);
        var size = new Size(width * board.Width / 920, height * board.Height / 391);
        Face = code == 0x20 ? (Geometry)new RectangleGeometry(
            new Rect(Center - new Vector(size.Width / 2, size.Height / 2), size), 3.6, 3.6)
            : new EllipseGeometry(Center, size.Width / 2, size.Height / 2);
        Face.Freeze();
    }
}

internal struct KeyTarget
{
    internal readonly int Cap;
    internal readonly Point Point;

    internal KeyTarget(int cap, Point point)
    {
        Cap = cap;
        Point = point;
    }
}

internal static class DeskKeys
{
    internal const double Travel = 2.05;
    // Windows emits VK_RETURN for both Enter keys. Use a separate logical code for E0 Enter.
    internal const int NumpadEnter = 0x100;
    internal static readonly DeskKey[] All = MakeKeys();
    internal static readonly int HomeLeft = IndexOf('D');
    internal static readonly int HomeRight = IndexOf('J');
    private static readonly KeyLayout Layout = new KeyLayout();

    private sealed class KeyLayout
    {
        internal readonly Dictionary<int, int> ByCode = new Dictionary<int, int>();
        internal readonly List<KeyTarget> Positions = new List<KeyTarget>();

        internal KeyLayout()
        {
            // The first targets keep the visible keycaps directly clickable.
            for (var i = 0; i < All.Length; i++)
                Positions.Add(new KeyTarget(i, All[i].Center));

            Add(0x1B, .056, .099);
            for (var i = 0; i < 12; i++)
            {
                var x = .129 + i * .045 + (i / 4) * .022;
                Add(0x70 + i, x, .104);
                Add(0x7C + i, x + .012, .161);
            }
            Row(new[] { 0x2C, 0x91, 0x13 }, .734, .825, .104);

            Row(new[] { 0xC0, '1', '2', '3', '4', '5', '6', '7', '8', '9', '0', 0xBD, 0xBB, 0x08 },
                .056, .707, .266);
            Row(new[] { 0x09, 'Q', 'W', 'E', 'R', 'T', 'Y', 'U', 'I', 'O', 'P', 0xDB, 0xDD, 0xDC },
                .059, .707, .397);
            Row(new[] { 0x14, 'A', 'S', 'D', 'F', 'G', 'H', 'J', 'K', 'L', 0xBA, 0xDE, 0x0D },
                .061, .718, .529);
            Row(new[] { 0xA0, 'Z', 'X', 'C', 'V', 'B', 'N', 'M', 0xBC, 0xBE, 0xBF, 0xA1 },
                .058, .721, .662);

            Row(new[] { 0xA2, 0x5B, 0xA4 }, .051, .207, .797);
            ByCode.Add(0x20, IndexOf(0x20));
            Row(new[] { 0xA5, 0x5C, 0x5D, 0xA3 }, .643, .751, .797);
            Row(new[] { 0x2D, 0x24, 0x21 }, .749, .843, .340);
            Row(new[] { 0x2E, 0x23, 0x22 }, .749, .843, .482);
            Add(0x26, .796, .660);
            Row(new[] { 0x25, 0x28, 0x27 }, .744, .847, .803);

            Row(new[] { 0x90, 0x6F, 0x6A, 0x6D }, .863, .970, .272);
            Row(new[] { 0x67, 0x68, 0x69 }, .863, .935, .398);
            Row(new[] { 0x64, 0x65, 0x66 }, .863, .935, .527);
            Row(new[] { 0x61, 0x62, 0x63 }, .863, .935, .665);
            Add(0x6B, .970, .463);
            Add(NumpadEnter, .970, .707);
            Add(0x60, .881, .812);
            Add(0x6E, .935, .812);

            Row(new[] { 0xA6, 0xA7, 0xA8, 0xAC, 0xB4, 0xB1, 0xB3, 0xB0, 0xB2, 0xAD, 0xAE, 0xAF },
                .099, .887, .057);
        }

        private void Row(int[] codes, double left, double right, double y)
        {
            for (var i = 0; i < codes.Length; i++)
                Add(codes[i], left + (right - left) * i / (codes.Length - 1), y);
        }

        private void Add(int code, double x, double y)
        {
            var board = DeskArtwork.Keyboard;
            var wanted = new Point(board.X + board.Width * x, board.Y + board.Height * y);
            var nearest = At(wanted);
            if (nearest < 0)
            {
                nearest = 0;
                for (var i = 1; i < All.Length; i++)
                    if ((All[i].Center - wanted).LengthSquared < (All[nearest].Center - wanted).LengthSquared)
                        nearest = i;
            }

            var cap = All[nearest];
            var offset = wanted - cap.Center;
            var ratio = 1d;
            for (var i = 0; i < 10 && !cap.Face.FillContains(cap.Center + offset * ratio); i++)
                ratio *= .72;
            ByCode.Add(code, Positions.Count);
            Positions.Add(new KeyTarget(nearest, cap.Center + offset * ratio * .81));
        }
    }

    private static DeskKey[] MakeKeys()
    {
        var keys = new System.Collections.Generic.List<DeskKey>();
        AddRow(keys, "QWERTYUIO", 72, new[] {804, 721, 636, 550, 466, 383, 298, 210, 125});
        AddRow(keys, "ASDFGHJKL", 148, new[] {791, 699, 613, 526, 441, 354, 268, 181, 94});
        AddRow(keys, "ZXCVBNM.P", 226, new[] {828, 738, 648, 558, 469, 382, 293, 206, 116});
        keys.Add(new DeskKey(0x11, "Ctrl", 829, 306));
        keys.Add(new DeskKey(0x10, "Shift", 740, 306));
        keys.Add(new DeskKey(0x20, "Space", 457, 307, 454, 66));
        keys.Add(new DeskKey(0x08, "Backspace", 178, 306));
        keys.Add(new DeskKey(0x0D, "Enter", 89, 306));
        return keys.ToArray();
    }

    private static void AddRow(System.Collections.Generic.List<DeskKey> keys, string labels, int y, int[] x)
    {
        for (var i = 0; i < labels.Length; i++)
        {
            var label = labels[i];
            keys.Add(new DeskKey(label == '.' ? 0xBE : label, label.ToString(), x[i], y));
        }
    }

    private static int IndexOf(int code)
    {
        return Array.FindIndex(All, cap => cap.Code == code);
    }

    internal static KeyTarget Target(int index) { return Layout.Positions[index]; }
    internal static bool Matches(int index, int code)
    {
        return index < All.Length ? All[index].Code == code : index == ForKey(code);
    }

    internal static int ForKey(int code)
    {
        int index;
        return Layout.ByCode.TryGetValue(code, out index) ? index : -1;
    }

    internal static int LogicalCode(int code, int scan, bool extended)
    {
        if (code == 0x10) return scan == 0x36 ? 0xA1 : 0xA0;
        if (code == 0x11) return extended ? 0xA3 : 0xA2;
        if (code == 0x12) return extended ? 0xA5 : 0xA4;
        if (code == 0x0D && extended) return NumpadEnter;
        if (extended || scan == 0) return code;
        // With Num Lock off the keypad sends non-E0 navigation keys.
        switch (code)
        {
            case 0x2D: return scan == 0x52 ? 0x60 : code;
            case 0x23: return scan == 0x4F ? 0x61 : code;
            case 0x28: return scan == 0x50 ? 0x62 : code;
            case 0x22: return scan == 0x51 ? 0x63 : code;
            case 0x25: return scan == 0x4B ? 0x64 : code;
            case 0x0C: return scan == 0x4C ? 0x65 : code;
            case 0x27: return scan == 0x4D ? 0x66 : code;
            case 0x24: return scan == 0x47 ? 0x67 : code;
            case 0x26: return scan == 0x48 ? 0x68 : code;
            case 0x21: return scan == 0x49 ? 0x69 : code;
            case 0x2E: return scan == 0x53 ? 0x6E : code;
            default: return code;
        }
    }

    internal static int At(Point point)
    {
        if (!DeskArtwork.Keyboard.Contains(point)) return -1;
        return Array.FindIndex(All, cap => cap.Face.FillContains(point));
    }
}

using System;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// An offset table and independent Pbgra32 frames let the animation seek straight to the audio clock.
internal sealed class FrogLaughArtwork
{
    private const int Width = 288, Height = 296, Count = 158;
    private readonly byte[] pixels = new byte[Width * Height * 4];
    private readonly WriteableBitmap image = new WriteableBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32, null);
    private int current = -1;
    private Rect box;

    internal void Paint(DrawingContext dc, double age, double floor, double freeOffset)
    {
        int index = (int)Naidan.Limit(age * 24, 0, Count - 1);
        double dock = floor < EggBody.FrogBase ? 1 : 0;
        if (age < 0)
        {
            double phase = Naidan.Limit((age + Motion.LaughEntry) / Motion.LaughEntry, 0, .999999);
            index = Count + (int)(phase * Motion.LaughEntryFrames);
            dock *= Naidan.Ease(phase);
        }
        else if (age >= Motion.LaughDuration)
        {
            double phase = Naidan.Limit((age - Motion.LaughDuration) / Motion.LaughExit, 0, .999999);
            index = Count + Motion.LaughEntryFrames + (int)(phase * Motion.LaughExitFrames);
            dock *= 1 - Naidan.Ease((phase - .70) / .30);
        }
        if (current != index)
        {
            using (var reader = new BinaryReader(File.OpenRead(Path.Combine(Naidan.Home, "素材", "frog-laugh-v5.frames"))))
            {
                reader.BaseStream.Position = index * 4;
                reader.BaseStream.Position = reader.ReadInt32();
                using (var zip = new DeflateStream(reader.BaseStream, CompressionMode.Decompress))
                {
                    int offset = 0;
                    while (offset < pixels.Length)
                    {
                        int read = zip.Read(pixels, offset, pixels.Length - offset);
                        if (read == 0) throw new EndOfStreamException();
                        offset += read;
                    }
                }
            }
            image.WritePixels(new Int32Rect(0, 0, Width, Height), pixels, Width * 4, 0);
            current = index;
        }
        floor = EggBody.FrogBase + (floor - EggBody.FrogBase) * dock + freeOffset;
        double scale = .575 - .035 * dock;
        box = new Rect(Naidan.BodyCenter - 162 * scale, floor - 291 * scale, Width * scale, Height * scale);
        dc.DrawImage(image, box);
    }

    internal bool Hit(Point point)
    {
        if (!box.Contains(point)) return false;
        int x = Math.Min(Width - 1, (int)((point.X - box.X) * Width / box.Width));
        int y = Math.Min(Height - 1, (int)((point.Y - box.Y) * Height / box.Height));
        return pixels[(y * Width + x) * 4 + 3] > 32;
    }
}

internal sealed class FrogPatArtwork
{
    private static readonly Brush PupilTone = new LinearGradientBrush(
        Color.FromRgb(32, 30, 19), Color.FromRgb(6, 8, 4), 68);
    private static readonly Brush PupilGlint = new SolidColorBrush(Color.FromRgb(255, 247, 221));
    private static readonly Brush LidTone = new SolidColorBrush(Color.FromRgb(118, 78, 28));
    static FrogPatArtwork()
    {
        PupilTone.Freeze();
        PupilGlint.Freeze();
        LidTone.Freeze();
    }

    private readonly CharacterArt role;
    private readonly RectangleGeometry[] lidCovers = new RectangleGeometry[2];
    private readonly GeometryDrawing[] lidLines = new GeometryDrawing[2];
    private readonly DrawingGroup[] lidInk = new DrawingGroup[2];
    private readonly DrawingGroup mouth = new DrawingGroup { Opacity = 0 };
    private static readonly Int32Rect ContentMouthArea = new Int32Rect(282, 119, 152, 71);
    private readonly ImageDrawing contentMouth = new ImageDrawing();
    private readonly byte[] mouthPixels;
    private readonly BitmapSource[] contentFrames = new BitmapSource[21];
    private readonly PathFigure mouthCurve;
    private readonly QuadraticBezierSegment mouthSmile;

    internal FrogPatArtwork(CharacterArt role, BitmapSource skinWithoutEyes, DrawingGroup expression)
    {
        this.role = role;
        var box = new Rect(0, 0, role.Body.PixelWidth, role.Body.PixelHeight);
        for (int i = 0; i < role.Eyes.Length; i++)
        {
            var eye = role.Eyes[i];
            var center = new Point(eye.X * box.Width, eye.Y * box.Height);
            double radius = eye.Z * box.Width;
            var visibleEye = new DrawingGroup {
                ClipGeometry = new EllipseGeometry(center, radius * 1.15, radius * 1.20)
            };
            var slant = new RotateTransform(-15, center.X, center.Y);
            lidCovers[i] = new RectangleGeometry(Rect.Empty) { Transform = slant };
            var cover = new DrawingGroup { ClipGeometry = lidCovers[i] };
            cover.Children.Add(new ImageDrawing(skinWithoutEyes, box));
            visibleEye.Children.Add(cover);
            lidInk[i] = new DrawingGroup { Transform = slant };
            lidLines[i] = new GeometryDrawing(LidTone, null, Geometry.Empty);
            lidInk[i].Children.Add(lidLines[i]);
            visibleEye.Children.Add(lidInk[i]);
            expression.Children.Add(visibleEye);
        }

        var area = ContentMouthArea;
        contentMouth.Rect = new Rect(area.X, area.Y, area.Width, area.Height);
        mouthPixels = new byte[area.Width * area.Height * 4];
        var paintedFace = new FormatConvertedBitmap(role.Body, PixelFormats.Bgra32, null, 0);
        paintedFace.CopyPixels(area, mouthPixels, area.Width * 4, 0);
        expression.Children.Add(contentMouth);

        var skin = new DrawingGroup();
        var edge = new RadialGradientBrush(Colors.Black, Colors.Transparent);
        edge.GradientStops.Insert(1, new GradientStop(Colors.Black, .80));
        skin.OpacityMask = edge;
        var litSkin = CharacterPalette.Skin(Color.FromRgb(246, 202, 72), true);
        var shadedSkin = CharacterPalette.Skin(Color.FromRgb(222, 171, 49), true);
        if (role.UsesFrogLaughPalette)
        {
            litSkin = CharacterPalette.FrogLaughSkin(litSkin);
            shadedSkin = CharacterPalette.FrogLaughSkin(shadedSkin);
        }
        var paint = new LinearGradientBrush(litSkin, shadedSkin, 90);
        skin.Children.Add(new GeometryDrawing(paint, null, new EllipseGeometry(new Point(358, 158), 72, 23)));
        mouth.Children.Add(skin);

        mouthCurve = new PathFigure { StartPoint = new Point(325, 158), IsFilled = false };
        mouthSmile = new QuadraticBezierSegment(new Point(358, 160), new Point(391, 157), true);
        mouthCurve.Segments.Add(mouthSmile);
        var ink = new Pen(new SolidColorBrush(Color.FromRgb(82, 48, 14)), 4.1)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        mouth.Children.Add(new GeometryDrawing(null, ink, new PathGeometry(new[] { mouthCurve })));
        expression.Children.Add(mouth);
    }

    internal void Update(Motion pose)
    {
        for (int i = 0; i < role.Eyes.Length; i++)
        {
            var eye = role.Eyes[i];
            double x = eye.X * role.Body.PixelWidth, y = eye.Y * role.Body.PixelHeight;
            double radius = eye.Z * role.Body.PixelWidth;
            double farEye = i == 1 ? pose.PatTurn : 0;
            double edge = y + radius * (-1.65 + 3.12 * pose.PatBlink);
            double lineY = Math.Min(edge, y + radius * .12);
            lidCovers[i].Rect = new Rect(x - radius * 1.8, y - radius * 1.8,
                radius * 3.6, edge - (y - radius * 1.8));
            double crease = Naidan.Ease((pose.PatBlink - .41) / .48);
            lidInk[i].Opacity = (1 - farEye) * crease;
            if (crease > 0)
                lidLines[i].Geometry = LidCrease(new Point(x - radius * .75, lineY - radius * .09),
                    new Point(x + radius * .73, lineY - radius * .06), radius * .46, radius * .16);
        }

        int content = (int)Math.Round(pose.PatContent * (contentFrames.Length - 1));
        contentMouth.ImageSource = content == 0 ? null : ContentSmile(content);
        mouth.Opacity = pose.PatTurn;
        mouthCurve.StartPoint = new Point(326 - 17 * pose.PatSmile, 158 - 7 * pose.PatSmile);
        mouthSmile.Point1 = new Point(359, 158 + 21 * pose.PatSmile);
        mouthSmile.Point2 = new Point(393 + 15 * pose.PatSmile, 156 - 10 * pose.PatSmile);
    }

    private BitmapSource ContentSmile(int step)
    {
        if (contentFrames[step] != null) return contentFrames[step];
        int width = ContentMouthArea.Width, height = ContentMouthArea.Height, stride = width * 4;
        double smile = (double)step / (contentFrames.Length - 1);
        var patch = (byte[])mouthPixels.Clone();
        // Follow one continuous curve up to the visible right corner of the painted mouth.
        for (int x = 1; x < width - 1; x++)
        {
            double offset = x - (width - 1) * .5;
            double curve = Math.Max(0, (offset + 5) / 52);
            double lift = 12 * smile * curve * curve * (1 - Naidan.Ease((offset - 54) / 21));
            if (lift <= 0) continue;
            for (int y = 1; y < height - 1; y++)
            {
                double vertical = Naidan.Ease(Math.Min(y, height - 1 - y) / 22d);
                double sample = y + vertical * lift;
                int top = (int)sample;
                int dest = y * stride + x * 4;
                int source = top * stride + x * 4;
                for (int channel = 0; channel < 3; channel++)
                    patch[dest + channel] = (byte)Math.Round(mouthPixels[source + channel]
                        + (mouthPixels[source + stride + channel] - mouthPixels[source + channel]) * (sample - top));
            }
        }
        var result = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, patch, stride);
        result.Freeze();
        return contentFrames[step] = result;
    }

    internal static DrawingGroup Pupil(Point center, double rx, double ry)
    {
        var pupil = new DrawingGroup();
        using (var dc = pupil.Open()) PaintPupil(dc, center, rx, ry);
        return pupil;
    }

    internal static void PaintPupil(DrawingContext dc, Point center, double rx, double ry)
    {
        dc.DrawEllipse(PupilTone, null, center, rx, ry);
        dc.DrawEllipse(PupilGlint, null, center - new Vector(rx * .37, ry * .33), rx * .18, ry * .16);
    }

    internal static Geometry LidCrease(Point left, Point right, double curve, double thickness)
    {
        var mid = left + (right - left) * .5;
        var arc = new StreamGeometry();
        using (var path = arc.Open())
        {
            path.BeginFigure(left, true, true);
            path.QuadraticBezierTo(mid + new Vector(0, curve), right, true, true);
            path.QuadraticBezierTo(mid + new Vector(0, curve + thickness), left, true, true);
        }
        arc.Freeze();
        return arc;
    }
}

internal sealed class FrogPatProfile
{
    private const int Width = 628, Height = 1251;
    private const double Scale = EggBody.FrogHeight / Height;
    private static readonly Rect Bounds = new Rect(Naidan.BodyCenter - Width * Scale / 2,
        EggBody.FrogBase - EggBody.FrogHeight, Width * Scale, EggBody.FrogHeight);
    private static readonly Rect SkinPixels = new Rect(0, 0, Width, Height);
    private static readonly Geometry NearIris = Geometry.Parse(
        "M 388,157 L 484,134 C 488,158 471,180 447,185 C 424,191 402,180 388,157 Z");
    private static readonly Geometry FarIris = Geometry.Parse(
        "M 566,111 L 582,102 C 585,112 583,128 579,138 C 573,133 568,123 566,111 Z");
    private static readonly Brush IrisTone = new LinearGradientBrush(
        Color.FromRgb(156, 172, 103), Color.FromRgb(106, 128, 63), 86);
    private static readonly Brush ClosedLidInk = new SolidColorBrush(Color.FromRgb(112, 74, 24));
    private const int SmileSteps = 12;
    private static readonly Int32Rect MouthArea = new Int32Rect(374, 101, 134, 84);

    private const int LegWidth = 224, LegHeight = 119, LegColumns = 6, LegFrames = 33;
    private static readonly Rect LegsBox = new Rect(79, 105.5, LegWidth / 2d, LegHeight / 2d);
    private readonly BitmapSource[] turnLegs = new BitmapSource[LegFrames];
    private readonly LinearGradientBrush torsoMask = new LinearGradientBrush(Colors.Black, Colors.Transparent, 90)
        { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 114), EndPoint = new Point(0, 122) };
    private readonly LinearGradientBrush legMask = new LinearGradientBrush(Colors.Transparent, Colors.Black, 90)
        { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 106), EndPoint = new Point(0, 120) };
    private readonly BitmapSource[] turnFrames;
    private readonly BitmapSource profile;
    private readonly byte[] pixels;
    private readonly byte[,][] smiles = new byte[SmileSteps + 1, SmileSteps + 1][];
    private WriteableBitmap smileProfile;
    private int lastSmileCorner = -1, lastSmile = -1;

    static FrogPatProfile()
    {
        NearIris.Freeze();
        FarIris.Freeze();
        IrisTone.Freeze();
        ClosedLidInk.Freeze();
    }

    internal static System.Threading.Tasks.Task<FrogPatProfile> LoadInBackground()
    {
        var result = new System.Threading.Tasks.TaskCompletionSource<FrogPatProfile>();
        var loader = new System.Threading.Thread(() =>
        {
            try { result.SetResult(new FrogPatProfile()); }
            catch (Exception error) { result.SetException(error); }
        });
        loader.IsBackground = true;
        loader.Priority = System.Threading.ThreadPriority.BelowNormal;
        loader.SetApartmentState(System.Threading.ApartmentState.STA);
        loader.Start();
        return result.Task;
    }

    internal FrogPatProfile()
    {
        // The profile is the approved sleeping pose, mirrored to the direction of the pat reaction.
        var original = Artwork.Load("frog-pat-original-profile.png");
        var reversed = new TransformedBitmap(original, new ScaleTransform(-1, 1));
        var image = new FormatConvertedBitmap(reversed, PixelFormats.Bgra32, null, 0);
        pixels = new byte[Width * Height * 4];
        image.CopyPixels(pixels, Width * 4, 0);
        byte[] originalPixels = (byte[])pixels.Clone();
        ClearMark(originalPixels, new Point(375, 88), 49, 34);
        ClearMark(originalPixels, new Point(479, 106), 25, 21);
        MatchFrontPalette();
        CharacterPalette.TintPixels(pixels, true, true);
        CharacterPalette.PreserveFrogShading(pixels, originalPixels, Width * 4, new Int32Rect(350, 465, 278, 224));
        CharacterPalette.PreserveFrogShading(pixels, originalPixels, Width * 4, new Int32Rect(0, 715, Width, Height - 715));
        CharacterPalette.ApplyFrogLaughPalette(pixels, Width, Height);
        profile = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Bgra32, null, pixels, Width * 4);
        profile.Freeze();
        var legs = CharacterPalette.FrogLaughPaletteBitmap(Artwork.Load("frog-pat-leg-turn.png"), null);
        for (int i = 0; i < LegFrames; i++)
        {
            var rect = new Int32Rect(i % LegColumns * LegWidth, i / LegColumns * LegHeight, LegWidth, LegHeight);
            turnLegs[i] = new CroppedBitmap(legs, rect);
            turnLegs[i].Freeze();
        }
        torsoMask.Freeze();
        legMask.Freeze();
        var turn = Artwork.Load("frog-pat-profile-turn.png");
        turnFrames = new BitmapSource[turn.PixelWidth / 224];
        for (int index = 0; index < turnFrames.Length; index++)
        {
            turnFrames[index] = TurnWithClosedLids(new CroppedBitmap(turn,
                new Int32Rect(224 * index, 0, 224, 330)), index / (double)(turnFrames.Length - 1));
        }
    }

    internal bool BeginLegTurn(DrawingContext dc, double phase)
    {
        // The endpoint frames line up with the standing and side poses, so the legs stay opaque.
        if (phase <= .012 || phase >= .988) return false;
        dc.PushOpacityMask(torsoMask);
        return true;
    }

    internal void PaintLegTurn(DrawingContext dc, double phase)
    {
        dc.PushOpacityMask(legMask);
        dc.DrawImage(turnLegs[(int)Math.Round(phase * (LegFrames - 1))], LegsBox);
        dc.Pop();
    }
    internal void PaintTurn(DrawingContext dc, double phase)
    {
        // The reference's quick snap is rendered as a single turning outline.
        int frame = (int)Math.Round(phase * (turnFrames.Length - 1));
        dc.DrawImage(turnFrames[frame], new Rect(79, 0, 112, 165));
    }

    internal bool Hit(Point point)
    {
        if (!Bounds.Contains(point)) return false;
        int x = Math.Min(Width - 1, (int)((point.X - Bounds.Left) / Scale));
        int y = Math.Min(Height - 1, (int)((point.Y - Bounds.Top) / Scale));
        return pixels[(y * Width + x) * 4 + 3] > 32;
    }

    internal void Paint(DrawingContext dc, Motion pose)
    {
        dc.PushTransform(new MatrixTransform(Scale, 0, 0, Scale, Bounds.X, Bounds.Y));
        double settle = 1 - .70 * pose.PatBlink;
        int corner = (int)Math.Round(pose.PatSmileCorner * settle * SmileSteps);
        int smile = (int)Math.Round(pose.PatSmile * settle * SmileSteps);
        if (corner > 0 || smile > 0)
        {
            if (smileProfile == null) smileProfile = new WriteableBitmap(profile);
            if (corner != lastSmileCorner || smile != lastSmile)
            {
                smileProfile.WritePixels(MouthArea, SmilePatch(corner, smile), MouthArea.Width * 4, 0);
                lastSmileCorner = corner;
                lastSmile = smile;
            }
            dc.DrawImage(smileProfile, SkinPixels);
        }
        else dc.DrawImage(profile, SkinPixels);
        // Keep the angled eye opening while the pupil and its reflection travel together.
        dc.PushTransform(new MatrixTransform(.83, 0, 0, .83, 8, -42));
        dc.PushClip(NearIris);
        var away = pose.PatEyeAway;
        dc.DrawGeometry(IrisTone, null, NearIris);
        FrogPatArtwork.PaintPupil(dc, new Point(427 + 16 * away, 161 - 4 * away), 24.84, 21.6);
        double lowering = 5 * pose.PatSquint + 8 * pose.PatLid + 60 * pose.PatBlink;
        if (lowering > .01)
        {
            var eyelid = new StreamGeometry();
            using (var path = eyelid.Open())
            {
                path.BeginFigure(new Point(384, 128), true, true);
                path.LineTo(new Point(486, 126), true, false);
                path.LineTo(new Point(486, 134 + lowering), true, false);
                path.QuadraticBezierTo(new Point(437, 145 + lowering),
                    new Point(384, 158 + lowering), true, true);
            }
            dc.PushClip(eyelid);
            dc.DrawImage(profile, new Rect(-8 / .83, 42 / .83, Width / .83, Height / .83));
            dc.Pop();
        }
        dc.Pop();
        dc.PushOpacity(Naidan.Ease((pose.PatBlink - .42) / .45));
        double rising = 8 * (1 - pose.PatBlink);
        dc.DrawGeometry(ClosedLidInk, null, FrogPatArtwork.LidCrease(
            new Point(395, 151 - rising), new Point(476, 144 - rising), 34, 12));
        dc.Pop();
        dc.Pop();

        double farBlink = Naidan.Ease(pose.PatBlink / .74);
        dc.PushOpacity(1 - farBlink);
        dc.PushTransform(new MatrixTransform(.66, 0, 0, .72, 96, 9));
        dc.PushClip(FarIris);
        dc.DrawGeometry(IrisTone, null, FarIris);
        FrogPatArtwork.PaintPupil(dc, new Point(574 + 3 * away, 116), 8.5, 12);
        dc.Pop();
        dc.Pop();
        dc.Pop();

        dc.PushOpacity(farBlink);
        dc.DrawGeometry(ClosedLidInk, null,
            FrogPatArtwork.LidCrease(new Point(473, 91), new Point(483, 94), 2.2, 1.9));
        dc.Pop();

        dc.Pop();
    }

    private static BitmapSource TurnWithClosedLids(BitmapSource frame, double phase)
    {
        const int width = 224, height = 330, stride = width * 4;
        var raw = new byte[stride * height];
        new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0).CopyPixels(raw, stride, 0);
        var graded = (byte[])raw.Clone();
        CharacterPalette.TintPixels(graded, true, true);
        CharacterPalette.PreserveFrogShading(graded, raw, stride, new Int32Rect(52, 125, 122, 82));
        raw = graded;
        var skin = (byte[])raw.Clone();
        double left = 103 + 16 * phase, right = 113 + 18 * phase;
        double centerY = 54.8 - 2.4 * phase;
        for (int y = 47; y < 61; y++)
        for (int x = 99; x < 152; x++)
        {
            bool near = x < 135;
            double distance = near ? Math.Abs(x - (left + right) * .5) / (9 + 4 * phase)
                : Math.Abs(x - (143.5 + 3 * phase)) / 5.5;
            double row = near ? centerY : 53.5;
            double mix = Naidan.Ease((1 - distance) * 3) * Naidan.Ease((1 - Math.Abs(y - row) / 6) * 3);
            if (mix <= 0) continue;
            int pixel = y * stride + x * 4;
            int upper = 47 * stride + x * 4, lower = 60 * stride + x * 4;
            if (raw[upper + 3] < 200 || raw[lower + 3] < 200) continue;
            for (int c = 0; c < 3; c++)
            {
                double fill = raw[upper + c] + (raw[lower + c] - raw[upper + c]) * (y - 47) / 13d;
                skin[pixel + c] = (byte)(raw[pixel + c] + (fill - raw[pixel + c]) * mix);
            }
        }
        CharacterPalette.ApplyFrogLaughPalette(skin, width, height);
        var layer = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, skin, stride);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(layer, new Rect(0, 0, width, height));
            dc.PushOpacity(.77);
            dc.DrawGeometry(ClosedLidInk, null, FrogPatArtwork.LidCrease(
                new Point(left - .6, centerY), new Point(right + .9, centerY - 2.8), 5.5 + .5 * phase, 2.6));
            dc.DrawGeometry(ClosedLidInk, null, FrogPatArtwork.LidCrease(
                new Point(140 + 3 * phase, 53.6 - 4 * phase), new Point(145 + 3 * phase, 52.1 - 3 * phase), 2, 1.2));
            dc.Pop();
        }
        var result = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }

    private byte[] SmilePatch(int corner, int smile)
    {
        if (smiles[corner, smile] != null) return smiles[corner, smile];
        int stride = MouthArea.Width * 4;
        var patch = new byte[stride * MouthArea.Height];
        double lift = (9.1 * corner + 3.3 * smile) / SmileSteps;
        // Move the original lip texture together with the cheek. Feather the motion into the skin.
        for (int col = 0; col < MouthArea.Width; col++)
        {
            int x = MouthArea.X + col;
            double proximity = Naidan.Limit((471d - x) / 67, 0, 1);
            double cheekLift = lift * Naidan.Ease((x - 387d) / 30) * proximity * proximity;
            for (int row = 0; row < MouthArea.Height; row++)
            {
                int y = MouthArea.Y + row, target = row * stride + col * 4;
                int original = (y * Width + x) * 4;
                double movement = cheekLift * Naidan.Ease((y - 117d) / 17) * Naidan.Ease((177d - y) / 28);
                double sampleY = y + movement;
                int topRow = (int)sampleY;
                int top = (topRow * Width + x) * 4, bottom = top + Width * 4;
                double fraction = sampleY - topRow;
                patch[target + 3] = pixels[original + 3];
                if (movement == 0 || pixels[original + 3] < 224 || pixels[top + 3] < 224 || pixels[bottom + 3] < 224)
                {
                    for (int channel = 0; channel < 3; channel++)
                        patch[target + channel] = pixels[original + channel];
                    continue;
                }
                for (int channel = 0; channel < 3; channel++)
                {
                    double light = pixels[top + channel];
                    patch[target + channel] = (byte)Math.Round(light + (pixels[bottom + channel] - light) * fraction);
                }
            }
        }
        return smiles[corner, smile] = patch;
    }

    private void MatchFrontPalette()
    {
        // Match the front's bright forehead, golden body shadows, and separate cream belly.
        for (int y = 0; y < Height; y++)
        {
            double crown = 1 - Naidan.Ease((y - 115d) / 235);
            double flank = Naidan.Ease((y - 485d) / 370)
                * (1 - .65 * Naidan.Ease((y - 875d) / 240));
            double lipBand = Naidan.Ease((y - 123d) / 11) * (1 - Naidan.Ease((y - 151d) / 12));
            for (int x = 0; x < Width; x++)
            {
                int p = (y * Width + x) * 4;
                if (pixels[p + 3] == 0) continue;
                double red = pixels[p + 2], blue = pixels[p];
                double lit = Naidan.Ease((red - 154) / 51);
                double cream = 1 - Naidan.Ease((red - blue - 101) / 32);
                // Reflective pixels along the lips belong to the yellow skin, not the cream belly.
                if (lipBand > 0) cream *= 1 - lipBand * Naidan.Ease((x - 409d) / 23);
                double skin = lit * (1 - cream), belly = lit * cream;
                pixels[p] = (byte)Naidan.Limit(blue + skin * (-21 + 14 * crown - 5 * flank) + belly * (51 + 6 * flank), 0, 255);
                pixels[p + 1] = (byte)Naidan.Limit(pixels[p + 1] + skin * (7 + 16 * crown - 8 * flank) + belly * (26 + 2 * flank), 0, 255);
                pixels[p + 2] = (byte)Naidan.Limit(red + skin * (2 + 4 * crown - 10 * flank) + belly * (11 + 3 * flank), 0, 255);
            }
        }
    }

    private void ClearMark(byte[] original, Point center, double radiusX, double radiusY)
    {
        // Fill around the closed lids without editing the alpha mask or the original asset.
        const int samples = 28;
        var rim = new Point[samples];
        var offsets = new int[samples];
        for (int i = 0; i < samples; i++)
        {
            double angle = i * Math.PI * 2 / samples;
            rim[i] = center + new Vector(radiusX * Math.Cos(angle), radiusY * Math.Sin(angle));
            offsets[i] = ((int)Math.Round(rim[i].Y) * Width + (int)Math.Round(rim[i].X)) * 4;
        }
        for (int y = (int)(center.Y - radiusY); y <= center.Y + radiusY; y++)
        for (int x = (int)(center.X - radiusX); x <= center.X + radiusX; x++)
        {
            double dx = (x - center.X) / radiusX, dy = (y - center.Y) / radiusY;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            int p = (y * Width + x) * 4;
            if (distance >= 1 || pixels[p + 3] == 0) continue;
            double blue = 0, green = 0, red = 0, total = 0;
            var point = new Point(x, y);
            for (int i = 0; i < samples; i++)
            {
                int from = offsets[i];
                if (original[from + 3] < 220) continue;
                double d = 12 + (point - rim[i]).LengthSquared;
                double weight = 1 / (d * d);
                blue += original[from] * weight;
                green += original[from + 1] * weight;
                red += original[from + 2] * weight;
                total += weight;
            }
            if (total <= 0) continue;
            double opacity = Naidan.Ease((1 - distance) / .13);
            pixels[p] = (byte)(pixels[p] + (blue / total - pixels[p]) * opacity);
            pixels[p + 1] = (byte)(pixels[p + 1] + (green / total - pixels[p + 1]) * opacity);
            pixels[p + 2] = (byte)(pixels[p + 2] + (red / total - pixels[p + 2]) * opacity);
        }
    }
}

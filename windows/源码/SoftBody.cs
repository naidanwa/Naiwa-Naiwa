using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

// Press and release use the same displacement and velocity, including on rapid taps.
internal sealed class SiliconePress
{
    internal Point3D Contact;
    private double started = double.NegativeInfinity, released = double.PositiveInfinity;
    private double initial, speed;

    internal void Begin(double time, Point3D contact)
    {
        double velocity;
        initial = Sample(time, out velocity);
        speed = velocity;
        Contact = contact;
        started = time;
        released = double.PositiveInfinity;
    }

    internal void End(double time, bool dragged)
    {
        if (double.IsPositiveInfinity(released))
            released = dragged ? time : Math.Max(time, started + .080);
    }

    internal void Reset() { started = double.NegativeInfinity; }

    internal double Depth(double time)
    {
        double velocity;
        return Sample(time, out velocity);
    }

    private double Sample(double time, out double velocity)
    {
        velocity = 0;
        if (double.IsNegativeInfinity(started) || time - released > .88) return 0;
        double age = Math.Max(0, Math.Min(time, released) - started);
        double b = speed + 32 * (initial - 1);
        double decay = Math.Exp(-32 * age);
        double value = 1 + (initial - 1 + b * age) * decay;
        velocity = (speed - 32 * b * age) * decay;
        if (time <= released) return value;
        double t = time - released;
        b = (velocity + 9 * value) / 21;
        decay = Math.Exp(-9 * t);
        double wave = value * Math.Cos(21 * t) + b * Math.Sin(21 * t);
        velocity = decay * (21 * (b * Math.Cos(21 * t) - value * Math.Sin(21 * t)) - 9 * wave);
        return decay * wave;
    }
}

internal sealed class FrogSleepArtwork
{
    private const int FrameWidth = 224, FrameHeight = 330, Columns = 8, FrameCount = 41;
    private static readonly Rect Bounds = new Rect(79, 0, FrameWidth / 2d, FrameHeight / 2d);
    private readonly CroppedBitmap[] frames = new CroppedBitmap[FrameCount];
    private readonly byte[] hitPixel = new byte[4];

    internal FrogSleepArtwork()
    {
        var sheet = Artwork.Load("frog-sleep-turn.png");
        int stride = sheet.PixelWidth * 4;
        var pixels = new byte[stride * sheet.PixelHeight];
        new FormatConvertedBitmap(sheet, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, stride, 0);
        // The turn atlas predates the awake palette. Grade each frame without changing its alpha or timing.
        var graded = (byte[])pixels.Clone();
        for (int i = 0; i < frames.Length; i++)
        {
            var rect = new Int32Rect(i % Columns * FrameWidth, i / Columns * FrameHeight, FrameWidth, FrameHeight);
            double correction = Naidan.Ease((i - 2d) / 30);
            if (correction <= 0) continue;
            for (int y = rect.Y; y < rect.Y + rect.Height; y++)
            for (int x = rect.X; x < rect.X + rect.Width; x++)
            {
                int p = y * stride + x * 4;
                if (graded[p + 3] == 0) continue;
                double red = graded[p + 2], blue = graded[p];
                double lit = Naidan.Ease((red - 146) / 70);
                double cream = 1 - Naidan.Ease((red - blue - 94) / 41);
                double amount = correction * lit;
                graded[p + 2] = (byte)Math.Round(Naidan.Limit(red + amount * (7 + 7 * cream), 0, 255));
                graded[p + 1] = (byte)Math.Round(Naidan.Limit(graded[p + 1] + amount * (21 + 5 * cream), 0, 255));
                graded[p] = (byte)Math.Round(Naidan.Limit(blue + amount * (-10 + 55 * cream), 0, 255));
            }
        }
        CharacterPalette.TintPixels(graded, true, true);
        for (int i = 0; i < frames.Length; i++)
        {
            int x = i % Columns * FrameWidth, y = i / Columns * FrameHeight;
            CharacterPalette.PreserveFrogShading(graded, pixels, stride, new Int32Rect(x + 49, y + 125, 126, 82));
            CharacterPalette.PreserveFrogShading(graded, pixels, stride, new Int32Rect(x, y + 211, FrameWidth, 119));
        }
        CharacterPalette.ApplyFrogLaughPalette(graded, sheet.PixelWidth, sheet.PixelHeight);
        var correctedSheet = BitmapSource.Create(sheet.PixelWidth, sheet.PixelHeight, sheet.DpiX, sheet.DpiY,
            PixelFormats.Bgra32, null, graded, stride);
        correctedSheet.Freeze();
        for (int i = 0; i < frames.Length; i++)
        {
            frames[i] = new CroppedBitmap(correctedSheet, new Int32Rect(
                i % Columns * FrameWidth, i / Columns * FrameHeight, FrameWidth, FrameHeight));
            frames[i].Freeze();
        }
    }

    private static double Blend(double sleep) { return Naidan.Ease((sleep - .21) / .12); }

    internal static double FrontOpacity(double sleep)
    {
        // Keep the cross-fade from briefly dimming the solid body against the desktop.
        double mix = Blend(sleep);
        return Math.Sqrt(1 - mix * mix);
    }

    // The atlas aligns the facial features, arms and feet between the three painted poses.
    private static int FrameIndex(double sleep)
    {
        return (int)Math.Round((FrameCount - 1) * Naidan.Limit((sleep - .33) / .61, 0, 1));
    }

    internal void Paint(DrawingContext dc, double sleep)
    {
        dc.PushOpacity(Math.Sqrt(Blend(sleep)));
        dc.DrawImage(frames[FrameIndex(sleep)], Bounds);
        dc.Pop();
    }

    internal bool Hit(Point point, double sleep)
    {
        if (!Bounds.Contains(point) || Blend(sleep) < .06) return false;
        int x = Math.Min(FrameWidth - 1, (int)((point.X - Bounds.Left) * 2));
        int y = Math.Min(FrameHeight - 1, (int)((point.Y - Bounds.Top) * 2));
        frames[FrameIndex(sleep)].CopyPixels(new Int32Rect(x, y, 1, 1), hitPixel, 4, 0);
        return hitPixel[3] > 32;
    }
}

internal sealed class EggBody
{
    internal const double FrogHeight = 148, FrogBase = 164;
    private const int Slices = 64, Rings = 40;
    internal const double FrogHeadContactY = 49;
    private const double HeadRubPadding = 7;
    private const double HeadRubDiagonal = HeadRubPadding * .7071067811865476;
    private static readonly Vector[] HeadRubOffsets =
    {
        new Vector(0, 0), new Vector(HeadRubPadding, 0), new Vector(-HeadRubPadding, 0),
        new Vector(0, HeadRubPadding), new Vector(0, -HeadRubPadding),
        new Vector(HeadRubDiagonal, HeadRubDiagonal), new Vector(-HeadRubDiagonal, HeadRubDiagonal),
        new Vector(HeadRubDiagonal, -HeadRubDiagonal), new Vector(-HeadRubDiagonal, -HeadRubDiagonal)
    };
    private readonly MeshGeometry3D mesh = new MeshGeometry3D();
    private readonly Point3DCollection rest = new Point3DCollection();
    private readonly Viewport3DVisual viewport = new Viewport3DVisual();
    private readonly MatrixTransform3D turn = new MatrixTransform3D();
    internal Matrix3D TurnMatrix { get { return turn.Matrix; } }
    private readonly DiffuseMaterial skin = new DiffuseMaterial();
    private readonly Brush[] lids = new Brush[7];
    private readonly Brush[] contentLids = new Brush[13];
    private readonly TranslateTransform[] pupils = { new TranslateTransform(), new TranslateTransform() };
    private BitmapSource closedFace;
    private byte[] paintedMouth;
    private readonly VisualBrush surface;
    private readonly CharacterArt role;
    private FrogPatArtwork patExpression;
    private double[] patHeadDepth;
    private double[] armWeight;
    private Vector lastArm;
    private double lastPatTurn, lastPatDodge, lastPatNod;
    private double lastSeat;
    private readonly byte[] hitPixel = new byte[4];
    private double lastDepth;
    private Point3D lastContact;

    internal EggBody(CharacterArt role)
    {
        this.role = role;
        if (role.IsFrog) BuildFigure();
        else BuildSurface();
        lids[0] = OpenEyes();
        skin.Brush = lids[0];
        var material = new MaterialGroup();
        material.Children.Add(skin);
        if (!role.IsFrog)
            material.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(39, 33, 22)), 20));
        var model = new GeometryModel3D(mesh, material) { Transform = turn };
        var models = new Model3DGroup();
        models.Children.Add(new AmbientLight(Color.FromRgb(226, 226, 226)));
        models.Children.Add(new DirectionalLight(Color.FromRgb(111, 104, 90), new Vector3D(.46, -.77, -.62)));
        models.Children.Add(model);
        viewport.Camera = new OrthographicCamera(new Point3D(120, -120, 420), new Vector3D(0, 0, -1),
            new Vector3D(0, 1, 0), Naidan.SceneSize);
        viewport.Viewport = new Rect(0, 0, Naidan.SceneSize, Naidan.SceneSize);
        viewport.Children.Add(new ModelVisual3D { Content = models });
        surface = new VisualBrush(viewport) { ViewboxUnits = BrushMappingMode.Absolute,
            Viewbox = viewport.Viewport, Stretch = Stretch.Fill };
    }

    // A curved front mesh preserves the gaps between the feet in this limited-angle desktop pose.
    private void BuildFigure()
    {
        var image = new FormatConvertedBitmap(role.Body, PixelFormats.Bgra32, null, 0);
        var figurePixels = new byte[image.PixelWidth * image.PixelHeight * 4];
        image.CopyPixels(figurePixels, image.PixelWidth * 4, 0);
        double width = FrogHeight * image.PixelWidth / image.PixelHeight;
        // Inner edge of frog-upper-arms.png, sampled at rows 14..21 (armpit to elbow).
        double[] crease = { .191, .181, .166, .153, .141, .131, .118, .103 };
        patHeadDepth = new double[(Rings + 1) * (Rings + 1)];
        armWeight = new double[patHeadDepth.Length];
        for (int row = 0; row <= Rings; row++)
        {
            double v = row / (double)Rings;
            double head = (v - .13) / .15, belly = (v - .50) / .22;
            double depth = 4 + 15 * Math.Exp(-head * head) + 28 * Math.Exp(-belly * belly);
            int scan = (int)Math.Round(v * (image.PixelHeight - 1)) * image.PixelWidth;
            int left = 0, right = image.PixelWidth - 1;
            while (left < right && figurePixels[(scan + left) * 4 + 3] < 180) left++;
            while (right > left && figurePixels[(scan + right) * 4 + 3] < 180) right--;
            double center = (left + right) / (2d * image.PixelWidth);
            double half = Math.Max(.035, (right - left) / (2d * image.PixelWidth));
            double headAmount = 1 - Naidan.Ease((v - .14) / .14);
            for (int col = 0; col <= Rings; col++)
            {
                double u = col / (double)Rings;
                // Coincident UVs on the two sides let the arm lift away without stretching the belly.
                if (row >= 14 && row <= 21 && col > 1 && col < 10)
                {
                    double edge = crease[row - 14];
                    u = col <= 5 ? .025 + (edge - .025) * (col - 1) / 4
                        : edge + (.25 - edge) * (col - 6) / 4;
                }
                if (col <= 5 && row < 21)
                {
                    double inside = Naidan.Ease((u - .035) / .15);
                    double start = .23 + .13 * inside;
                    double t = Naidan.Limit((v - start) / (.50 - start), 0, 1);
                    armWeight[row * (Rings + 1) + col] = t * t * (1.45 - .45 * t);
                }
                rest.Add(new Point3D((u - .5) * width, (.5 - v) * FrogHeight, depth * 4 * u * (1-u)));
                double aroundHead = Naidan.Limit((u - center) / half, -1, 1);
                double muzzleX = (u - .505) / .082, muzzleY = (v - .126) / .035;
                patHeadDepth[row * (Rings + 1) + col] = headAmount *
                    ((.46 - .73 * aroundHead * aroundHead) * half * width * .79
                     + 4 * Math.Exp(-muzzleX * muzzleX - muzzleY * muzzleY));
                mesh.TextureCoordinates.Add(new Point(u, v));
                // Stop the upper arm under the forearm, before the transparent end of the texture.
                if (row == Rings || col == Rings || (row == 20 && col <= 5)) continue;
                int i = row * (Rings + 1) + col;
                int below = i + Rings + 1;
                mesh.TriangleIndices.Add(i);
                mesh.TriangleIndices.Add(below);
                mesh.TriangleIndices.Add(i + 1);
                mesh.TriangleIndices.Add(i + 1);
                mesh.TriangleIndices.Add(below);
                mesh.TriangleIndices.Add(below + 1);
            }
        }
        FreezeMesh();
    }

    private void BuildSurface()
    {
        var image = new FormatConvertedBitmap(role.Body, PixelFormats.Bgra32, null, 0);
        int w = image.PixelWidth, h = image.PixelHeight;
        var pixels = new byte[w * h * 4];
        image.CopyPixels(pixels, w * 4, 0);
        double scale = 164d / h;
        // Revolve the actual front silhouette. The thick side reference is about as deep as it is wide.
        for (int i = 0; i <= Rings; i++)
        {
            double v = (1 - Math.Cos(i * Math.PI / Rings)) * .5;
            int y = (int)Math.Round(Naidan.Limit(v, .005, .995) * (h - 1));
            int left = 0, right = w - 1;
            while (left < w - 1 && pixels[(y * w + left) * 4 + 3] < 170) left++;
            while (right > left && pixels[(y * w + right) * 4 + 3] < 170) right--;
            double mid = (left + right) * .5, radius = (right - left) * .5;
            if (i == 0 || i == Rings) radius = 0;
            for (int j = 0; j < Slices; j++)
            {
                double angle = j * 2 * Math.PI / Slices;
                double s = Math.Sin(angle), c = Math.Cos(angle);
                rest.Add(new Point3D((mid - w * .5 + radius * s) * scale,
                    82 - 164 * v, radius * c * scale));
                // Back-facing vertices pick the skin at the rim, keeping the face on the front.
                double u = c >= 0 ? s : (s >= 0 ? 1 : -1);
                mesh.TextureCoordinates.Add(new Point((mid + radius * u * .986) / w, (y + .5) / h));
                if (i == Rings) continue;
                int a = i * Slices + j, b = i * Slices + (j + 1) % Slices;
                if (i != 0) { mesh.TriangleIndices.Add(a); mesh.TriangleIndices.Add(a + Slices); mesh.TriangleIndices.Add(b); }
                if (i != Rings - 1) { mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(a + Slices); mesh.TriangleIndices.Add(b + Slices); }
            }
        }
        FreezeMesh();
    }

    private void FreezeMesh()
    {
        rest.Freeze();
        mesh.TriangleIndices.Freeze();
        mesh.TextureCoordinates.Freeze();
        mesh.Positions = rest;
    }

    private Brush OpenEyes()
    {
        var body = role.Body;
        var box = new Rect(0, 0, body.PixelWidth, body.PixelHeight);
        var drawing = new DrawingGroup();
        drawing.Children.Add(new ImageDrawing(WithoutEyeDetails(role, .74), box));
        for (int i = 0; i < role.Eyes.Length; i++)
        {
            var eye = role.Eyes[i];
            double radius = eye.Z * box.Width;
            // The standard painting has a slightly larger pupil on the left.
            bool standard = role.Id == "standard";
            double pupilRadius = radius * (role.IsFrog ? .6264 : standard ? (i == 0 ? .63 : .605) : .577);
            var center = new Point(eye.X * box.Width - (standard && i == 0 ? radius * .046 : 0),
                eye.Y * box.Height - radius * (standard && i == 0 ? .036 : .017));
            if (role.IsFrog)
            {
                var eyeSocket = new DrawingGroup { ClipGeometry = new EllipseGeometry(center, radius, radius) };
                var movingPupil = new DrawingGroup { Transform = pupils[i] };
                movingPupil.Children.Add(FrogPatArtwork.Pupil(center, pupilRadius, pupilRadius));
                eyeSocket.Children.Add(movingPupil);
                drawing.Children.Add(eyeSocket);
                continue;
            }
            var mask = new RadialGradientBrush(Colors.Black, Colors.Transparent);
            mask.GradientStops.Insert(1, new GradientStop(Colors.Black, .89));
            var pupil = new DrawingGroup
            {
                ClipGeometry = new EllipseGeometry(center, pupilRadius + 1, pupilRadius + 1),
                OpacityMask = mask,
                Transform = pupils[i]
            };
            int left = (int)Math.Floor(center.X - pupilRadius - 2);
            int top = (int)Math.Floor(center.Y - pupilRadius - 2);
            int size = (int)Math.Ceiling(2 * pupilRadius + 5);
            pupil.Children.Add(new ImageDrawing(new CroppedBitmap(body, new Int32Rect(left, top, size, size)),
                new Rect(left, top, size, size)));
            drawing.Children.Add(pupil);
        }
        if (role.IsFrog)
        {
            closedFace = WithoutEyeDetails(role, 1.43);
            patExpression = new FrogPatArtwork(role, closedFace, drawing);
        }
        return new DrawingBrush(drawing);
    }

    // Rebuild the iris behind the pupil or the skin behind a closed eye from the surrounding pixels.
    internal static BitmapSource WithoutEyeDetails(CharacterArt role, double radiusScale)
    {
        var image = new FormatConvertedBitmap(role.Body, PixelFormats.Bgra32, null, 0);
        int w = image.PixelWidth, h = image.PixelHeight;
        var pixels = new byte[w * h * 4];
        image.CopyPixels(pixels, w * 4, 0);
        foreach (var eye in role.Eyes)
        {
            double cx = eye.X * w, cy = eye.Y * h, radius = eye.Z * w * radiusScale;
            var rim = new Point[32];
            var colors = new int[rim.Length];
            for (int i = 0; i < rim.Length; i++)
            {
                double a = i * 2 * Math.PI / rim.Length;
                rim[i] = new Point(cx + radius * Math.Cos(a), cy + radius * Math.Sin(a));
                colors[i] = 4 * ((int)Math.Round(rim[i].Y) * w + (int)Math.Round(rim[i].X));
            }
            for (int y = (int)(cy-radius); y <= cy+radius; y++)
            for (int x = (int)(cx-radius); x <= cx+radius; x++)
            {
                double dx = x - cx, dy = y - cy, distance = Math.Sqrt(dx*dx + dy*dy) / radius;
                if (distance >= 1) continue;
                double blue = 0, green = 0, red = 0, total = 0;
                var point = new Point(x, y);
                for (int i = 0; i < rim.Length; i++)
                {
                    double d = 4 + (rim[i] - point).LengthSquared;
                    double weight = 1 / (d*d);
                    int p = colors[i];
                    if (role.IsFrog && pixels[p + 3] < 220) continue;
                    blue += pixels[p] * weight;
                    green += pixels[p+1] * weight;
                    red += pixels[p+2] * weight;
                    total += weight;
                }
                if (total == 0) continue;
                int offset = 4 * (y*w+x);
                double blend = Naidan.Ease((1 - distance) / .09);
                pixels[offset] = (byte)(pixels[offset]*(1-blend) + blue/total*blend);
                pixels[offset+1] = (byte)(pixels[offset+1]*(1-blend) + green/total*blend);
                pixels[offset+2] = (byte)(pixels[offset+2]*(1-blend) + red/total*blend);
            }
        }
        var bare = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w*4);
        bare.Freeze();
        return bare;
    }

    private Brush Eyelids(int step, bool content = false)
    {
        var cache = content ? contentLids : lids;
        double joy = content ? step / (double)(cache.Length - 1) : 0;
        if (cache[step] != null) return cache[step];
        var image = role.Body;
        // Share the body texture across blink and smile frames.
        var drawing = new DrawingGroup();
        var box = new Rect(0, 0, image.PixelWidth, image.PixelHeight);
        using (var dc = drawing.Open())
        {
            if (closedFace == null) closedFace = WithoutEyeDetails(role, 1.43);
            dc.DrawImage(closedFace, box);
            if (content)
                PaintContentSmile(dc, box, Naidan.Ease(joy / .84));
            foreach (var eye in role.Eyes)
            {
                var center = new Point(eye.X * box.Width, eye.Y * box.Height);
                double radius = eye.Z * box.Width * 1.17;
                if (content)
                {
                    dc.PushOpacity(Naidan.Ease((joy - .40) / .48));
                    var tip = center + new Vector(0, radius * .22);
                    var lid = new LinearGradientBrush(Color.FromRgb(133, 62, 22), Color.FromRgb(77, 35, 13), 90);
                    lid.GradientStops.Insert(1, new GradientStop(Color.FromRgb(157, 81, 38), .31));
                    lid.GradientStops.Insert(2, new GradientStop(Color.FromRgb(112, 51, 18), .69));
                    DrawSoftArc(dc, tip, radius * 1.01, -radius * 1.16, -radius * .45, lid);
                    dc.Pop();
                    if (joy >= .80) continue;
                }
                if (!content)
                {
                    // A slow blink exposes distortions if the pupil is squeezed with the eyelids.
                    double shut = step / (double)(lids.Length - 1);
                    if (shut < 1)
                    {
                        var slit = SmallFrogLids.Opening(center, radius, shut);
                        dc.PushClip(slit);
                        dc.DrawImage(image, box);
                        dc.Pop();
                        dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(97, 124, 80, 22)), radius * .09), slit);
                    }
                    else
                        DrawSoftArc(dc, center + new Vector(0, radius * .14), radius * .83,
                            radius * .43, radius * .70, new SolidColorBrush(Color.FromRgb(99, 62, 23)));
                    continue;
                }
                dc.PushOpacity(1 - Naidan.Ease((joy - .53) / .24));
                dc.PushClip(SmallFrogLids.Opening(center, radius, Naidan.Ease(joy / .80)));
                dc.DrawImage(image, box);
                dc.Pop();
                dc.Pop();
            }
        }
        cache[step] = new DrawingBrush(drawing);
        cache[step].Freeze();
        return cache[step];
    }

    private void PaintContentSmile(DrawingContext dc, Rect face, double amount)
    {
        if (role.HasBlush)
        {
            var peach = new RadialGradientBrush(Color.FromArgb(132, 247, 137, 118), Colors.Transparent);
            peach.GradientStops.Insert(1, new GradientStop(Color.FromArgb(70, 248, 142, 119), .55));
            double cheekY = face.Height * .345;
            double cheekWidth = face.Width * .111, cheekHeight = face.Height * .076;
            dc.PushOpacity(amount);
            dc.DrawEllipse(peach, null, new Point(face.Width * .256, cheekY), cheekWidth, cheekHeight);
            dc.DrawEllipse(peach, null, new Point(face.Width * .744, cheekY), cheekWidth, cheekHeight);
            dc.Pop();
        }

        PaintMouth(dc, amount);
    }

    private static double VoiceClosure(double age, double rest)
    {
        // “安” opens wide, then the jaw lifts for the nasal ending before “迪～”.
        double an = Naidan.Ease(age / .11) * (1 - Naidan.Ease((age - .29) / .23));
        double di = Naidan.Ease((age - .57) / .10) * (1 - Naidan.Ease((age - .72) / .19));
        double blend = Naidan.Ease(age / .09) * (1 - Naidan.Ease((age - .90) / .09));
        return rest + (.96 - 2.55 * an - 1.75 * di - rest) * blend;
    }

    private void PaintMouth(DrawingContext dc, double amount)
    {
        // Keep the painted upper lip fixed. Leave space below the lower lip for an open jaw.
        var area = new Int32Rect(239, 224, 135, 90);
        int stride = area.Width * 4;
        if (paintedMouth == null)
        {
            paintedMouth = new byte[stride * area.Height];
            new FormatConvertedBitmap(role.Body, PixelFormats.Bgra32, null, 0)
                .CopyPixels(area, paintedMouth, stride, 0);
        }
        if (amount >= 0) area.Height = 58;
        var mouth = (byte[])paintedMouth.Clone();
        for (int x = 0; x < area.Width; x++)
        {
            double corner = Math.Min(1, Math.Abs(area.X + x - 306d) / 61);
            double upperEdge = 237 - 8 * corner * corner * corner - area.Y;
            double height = 18 * (1 - corner * corner);
            double closure = amount * .85 * height;
            double opening = height - closure;
            if (opening < .01) continue;
            for (int y = (int)Math.Ceiling(upperEdge); y < area.Height - 1; y++)
            {
                double below = y - upperEdge;
                double shift = below < opening ? closure * below / opening
                    : closure * (1 - Naidan.Ease((below - opening) / (area.Height - 2 - upperEdge - opening)));
                double sample = y + shift;
                int top = (int)sample;
                int source = top * stride + x * 4;
                int dest = y * stride + x * 4;
                for (int channel = 0; channel < 3; channel++)
                    mouth[dest + channel] = (byte)Math.Round(paintedMouth[source + channel]
                        + (paintedMouth[source + stride + channel] - paintedMouth[source + channel]) * (sample - top));
            }
        }
        var patch = BitmapSource.Create(area.Width, area.Height, 96, 96, PixelFormats.Bgra32, null, mouth, stride);
        patch.Freeze();
        dc.DrawImage(patch, new Rect(area.X, area.Y, area.Width, area.Height));
    }

    private static void DrawSoftArc(DrawingContext dc, Point center, double width, double outer,
        double inner, Brush fill)
    {
        var arc = new StreamGeometry();
        using (var path = arc.Open())
        {
            path.BeginFigure(center - new Vector(width, 0), true, true);
            path.QuadraticBezierTo(center + new Vector(0, outer), center + new Vector(width, 0), true, true);
            path.QuadraticBezierTo(center + new Vector(0, inner), center - new Vector(width, 0), true, true);
        }
        dc.DrawGeometry(fill, null, arc);
    }

    // The mouth is drawn in the face texture so the lips follow the same curved surface as the eyes.
    private static readonly Geometry OpenJaw = Geometry.Parse(
        "M -1,.12 C -1,-.26 -.58,-.39 0,-.39 C .58,-.39 1,-.26 1,.12 C 1,.55 .60,.61 0,.61 C -.60,.61 -1,.55 -1,.12 Z");
    private static readonly Brush Inside = new LinearGradientBrush(Color.FromRgb(112, 47, 29),
        Color.FromRgb(52, 16, 10), 90);
    private static readonly Brush Tongue = new LinearGradientBrush(Color.FromRgb(220, 120, 82),
        Color.FromRgb(155, 60, 39), 90);
    internal static void PaintYawn(DrawingContext dc, BitmapSource image, Rect mouth, double opening)
    {
        double half = mouth.Width * .5, h = mouth.Height;
        dc.PushTransform(new TranslateTransform(mouth.X, mouth.Y));
        // Blend skin just below the smile across its corners while the rounded opening narrows.
        dc.PushOpacity(Naidan.Ease(opening * 3));
        dc.PushOpacityMask(new RadialGradientBrush(new GradientStopCollection {
            new GradientStop(Colors.Black, .76), new GradientStop(Colors.Transparent, 1) }));
        dc.DrawRectangle(new ImageBrush(image) {
            Viewbox = new Rect((mouth.X - half * 1.5) / image.PixelWidth, (mouth.Y + h * .50) / image.PixelHeight,
                half * 3 / image.PixelWidth, h * .18 / image.PixelHeight) },
            null, new Rect(-half * 1.5, -h * .61, half * 3, h * 1.29));
        dc.Pop();
        dc.PushTransform(new ScaleTransform(half * (1 - .28 * opening), h * opening));
        dc.DrawGeometry(Inside, new Pen(new SolidColorBrush(Color.FromArgb(158, 162, 93, 39)), .055), OpenJaw);
        dc.PushClip(OpenJaw);
        dc.DrawEllipse(Tongue, null, new Point(0, .67), .77, .34);
        dc.Pop();
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    internal Matrix3D PoseMatrix(Motion pose)
    {
        var matrix = Matrix3D.Identity;
        double look = (1 - pose.Sleep) * (1 - .68 * pose.GrabAmount);
        double yaw = pose.LookX * 12 * look;
        if (role.IsFrog) yaw = yaw * (1 - Math.Max(pose.PatTurn, pose.PatShy))
            + 35 * pose.PatTurn - 13 * pose.PatDodge - 6.1 * Naidan.Ease(pose.Sleep / .21);
        matrix.Rotate(new Quaternion(new Vector3D(0, 1, 0), yaw));
        double pitch = pose.LookY * 7 * look + 4 * pose.PatDodge - 4 * pose.GrabAmount;
        matrix.Rotate(new Quaternion(new Vector3D(1, 0, 0), pitch));
        double centerY = role.IsFrog ? FrogBase - FrogHeight * .5 : 113;
        matrix.Translate(new Vector3D(Naidan.BodyCenter, -centerY, 0));
        return matrix;
    }

    internal void Paint(DrawingContext dc, Motion pose, double time)
    {
        turn.Matrix = PoseMatrix(pose);
        double blink = Math.Pow(Math.Max(0, 1 - Math.Abs((time % 6.7) - 6.4) / .12), 2);
        double closing = role.IsFrog ? Naidan.Ease(pose.Sleep / .24) : pose.Sleep;
        double ordinaryBlink = Math.Max(blink, pose.HeavyLids) * (1 - pose.PatZoom);
        double sleepSmile = Math.Max(pose.Sleep, Naidan.Ease((pose.Drowsy - .95) / .05));
        int content = role.Id == "standard"
            ? (int)Math.Round(Math.Max(Math.Max(sleepSmile, pose.Petting(time)), pose.ShiftEggSmile)
                * (contentLids.Length - 1)) : 0;
        int lid = (int)Math.Round(Math.Max(Math.Max(ordinaryBlink, closing), .81 * pose.GrabLanding) * 6);
        if (role.IsFrog || role.Id == "standard")
            lid = Math.Max(lid, (int)Math.Round(6 * pose.PasswordLids));
        if (lid == 0)
        {
            for (int i = 0; i < pupils.Length; i++)
            {
                double radius = role.Eyes[i].Z * role.Body.PixelWidth;
                double liveGaze = 1 - Math.Max(Math.Max(pose.PatTurn, pose.PatShy), .82 * pose.PatContent);
                pupils[i].X = (pose.Gaze.X * .30 * liveGaze - .12 * pose.PatShy
                    + .10 * pose.PatNod - .13 * pose.PatContent + (-.34 + .76 * pose.PatEyeAway) * pose.PatTurn) * radius;
                pupils[i].Y = (pose.Gaze.Y * .28 * liveGaze + .28 * pose.PatShy + .06 * pose.PatNod - .35 * pose.PatContent
                    + .09 * pose.PatTurn) * radius;
            }
            if (patExpression != null) patExpression.Update(pose);
        }
        var face = content > 0 && pose.PasswordLids < .01 ? Eyelids(content, true) : Eyelids(lid);
        double voiceAge = time - pose.EggVoiceAt;
        bool speaking = role.Id == "standard" && pose.PasswordLids < .01 && voiceAge >= 0 && voiceAge < .99;
        bool shiftFrog = role.IsFrog && pose.PasswordLids == 0 && pose.FrogLaughMouth > .045;
        if (speaking || pose.Yawn > .005 || shiftFrog)
        {
            var expression = new DrawingGroup();
            using (var paint = expression.Open())
            {
                paint.DrawRectangle(face, null, new Rect(0, 0, role.Body.PixelWidth, role.Body.PixelHeight));
                if (speaking)
                {
                    double rest = Naidan.Ease(content / (double)(contentLids.Length - 1) / .84);
                    PaintMouth(paint, VoiceClosure(voiceAge, rest));
                }
                else if (shiftFrog)
                    PaintYawn(paint, role.Body, new Rect(359, 158, 103, 66), pose.FrogLaughMouth);
                else PaintYawn(paint, role.Body, role.IsFrog ? new Rect(359, 158, 103, 66)
                        : new Rect(306, 242, 122, 84), pose.Yawn);
            }
            skin.Brush = new DrawingBrush(expression);
        }
        else skin.Brush = face;
        double depth = pose.Squeeze.Depth(time);
        if (Math.Abs(depth) < .002) depth = 0;
        var contact = pose.Squeeze.Contact;
        double seat = role.IsFrog ? pose.Sitting : 0;
        double reach = role.IsFrog ? pose.FrogMouse * (1 - pose.Left) : 0;
        var arm = new Vector();
        if (reach > .0005)
        {
            // Lead with the elbow, then lower it as the hand settles on the mouse.
            double lead = reach * (2 - reach);
            arm.X = (-8.4 + .34 * pose.MouseX) * lead;
            arm.Y = (-2.4 - .3 * pose.MouseY) * reach + 2.6 * Math.Sin(Math.PI * reach);
        }
        bool armChanged = (arm - lastArm).LengthSquared > .0004 || (arm.LengthSquared == 0 && lastArm.LengthSquared != 0);
        if (armChanged || seat != lastSeat || Math.Abs(lastDepth - depth) >= .001 || (lastDepth != 0 && depth == 0) || lastContact != contact
            || Math.Abs(lastPatTurn - pose.PatTurn) >= .001 || Math.Abs(lastPatDodge - pose.PatDodge) >= .001
            || Math.Abs(lastPatNod - pose.PatNod) >= .001 || (pose.PatNod == 0 && lastPatNod != 0)
            || (pose.PatTurn == 0 && lastPatTurn != 0) || (pose.PatDodge == 0 && lastPatDodge != 0))
        {
            if (arm.LengthSquared == 0 && seat == 0 && depth == 0 && pose.PatTurn == 0 && pose.PatDodge == 0 && pose.PatNod == 0) mesh.Positions = rest;
            else
            {
                var points = new Point3DCollection(rest.Count);
                var normal = role.IsFrog
                    ? new Vector3D(contact.X / 130, contact.Y / 220, 1)
                    : new Vector3D(contact.X / 72, contact.Y / 82, contact.Z / 72);
                if (depth != 0) normal.Normalize();
                for (int i = 0; i < rest.Count; i++)
                {
                    var point = rest[i];
                    if (depth != 0)
                    {
                        var delta = point - contact;
                        double weight = Math.Exp(-delta.LengthSquared / (2 * 22 * 22)) * depth;
                        point -= (normal * 17 + delta * .27) * weight;
                    }
                    if (patHeadDepth != null)
                    {
                        point.X += arm.X * armWeight[i];
                        point.Y += arm.Y * armWeight[i];
                        // Let the arm turn around its own depth instead of the curved flank.
                        point.Z += (8.3 - point.Z) * armWeight[i] * reach;
                        double crown = 1 - Naidan.Ease((.5 - rest[i].Y / FrogHeight - .105) / .16);
                        point.X -= 6 * crown * pose.PatDodge;
                        point.Y -= crown * (3.4 * pose.PatDodge + 2.3 * pose.PatNod);
                        point.Z += patHeadDepth[i] * pose.PatTurn;
                        // Project the thighs forward from the hips; leave the calves hanging below the seat.
                        if (seat > 0 && point.Y < -22)
                        {
                            double thigh = Naidan.Limit((-22 - point.Y) / 29, 0, 1);
                            double bend = seat * thigh * (1.18 - .18 * thigh);
                            point.Y += 17 * bend;
                            point.Z += 25 * bend;
                            point.X += 2.7 * bend * Naidan.Limit(point.X / 10, -1, 1);
                        }
                    }
                    points.Add(point);
                }
                points.Freeze();
                mesh.Positions = points;
            }
            lastDepth = depth;
            lastSeat = seat;
            lastArm = arm;
            lastContact = contact;
            lastPatTurn = pose.PatTurn;
            lastPatDodge = pose.PatDodge;
            lastPatNod = pose.PatNod;
        }
        // Let WPF antialias the opening as one curve instead of exposing two jagged triangle edges.
        if (lastArm.X < -.01)
        {
            var opening = new StreamGeometry { FillRule = FillRule.EvenOdd };
            using (var path = opening.Open())
            {
                path.BeginFigure(new Point(0, 0), true, true);
                path.LineTo(new Point(Naidan.SceneSize, 0), true, false);
                path.LineTo(new Point(Naidan.SceneSize, Naidan.SceneSize), true, false);
                path.LineTo(new Point(0, Naidan.SceneSize), true, false);
                var tip = ProjectFrogUv(.15, .39);
                var innerArm = ProjectFrogUv(.125, .50);
                var belly = ProjectFrogUv(.15, .50);
                path.BeginFigure(innerArm, true, true);
                path.BezierTo(ProjectFrogUv(.125, .46), ProjectFrogUv(.125, .417), tip, true, true);
                path.BezierTo(ProjectFrogUv(.15, .414), ProjectFrogUv(.15, .455), belly + new Vector(.35, 0), true, true);
                // Close outside the triangle strip so its filtered edge cannot leave a dotted line.
                path.LineTo(belly + new Vector(.18, 1.6), true, false);
                path.LineTo(innerArm + new Vector(-.45, 1.6), true, false);
            }
            opening.Freeze();
            dc.DrawGeometry(surface, null, opening);
        }
        else dc.DrawRectangle(surface, null, viewport.Viewport);
    }

    internal FrogArmJoint FrogElbow(int side, Matrix body)
    {
        // Follow the silhouette and the crease where the arm meets the belly.
        double outer = side < 0 ? .007 : .987;
        double innerStart = side < 0 ? .125 : .853;
        double innerElbow = side < 0 ? .125 : .864;
        return new FrogArmJoint(
            body.Transform(ProjectFrogUv(side < 0 ? .0721 : .9280, .484)),
            body.Transform(ProjectFrogUv(outer, .436)),
            body.Transform(ProjectFrogUv(outer, side < 0 ? .478 : .490)),
            body.Transform(ProjectFrogUv(innerStart, .436)),
            body.Transform(ProjectFrogUv(innerElbow, .490)));
    }

    private Point ProjectFrogUv(double x, double y)
    {
        double col = x * Rings;
        double row = y * Rings;
        double u = col - (int)col, v = row - (int)row;
        int top = (int)row * (Rings + 1) + (int)col, bottom = top + Rings + 1;
        var vertices = mesh.Positions;
        var a = vertices[top + 1];
        var b = vertices[bottom];
        var c = u + v <= 1 ? vertices[top] : vertices[bottom + 1];
        var point = u + v <= 1 ? c + (a - c) * u + (b - c) * v
            : c + (a - c) * (1 - v) + (b - c) * (1 - u);
        point = turn.Transform(point);
        return new Point(point.X, -point.Y);
    }

    internal bool FrogHeadRubHit(Point point, out Point head)
    {
        head = point;
        double top = FrogBase - FrogHeight;
        double chin = FrogBase - FrogHeight * .5 - FrogHeadContactY;
        // Limit the ray checks to the head, with room for the camera tilt and the outer ring.
        if (point.Y < top - 2 * HeadRubPadding || point.Y > chin + 3 * HeadRubPadding
            || Math.Abs(point.X - Naidan.BodyCenter) > FrogHeight * .42) return false;
        foreach (var offset in HeadRubOffsets)
        {
            var candidate = point + offset;
            Point3D contact;
            if (Hit(candidate, out contact) && contact.Y >= FrogHeadContactY)
            {
                head = candidate;
                return true;
            }
        }
        return false;
    }

    internal bool Hit(Point point, out Point3D contact)
    {
        var hit = VisualTreeHelper.HitTest(viewport, point) as RayMeshGeometry3DHitTestResult;
        contact = new Point3D();
        if (hit == null) return false;
        if (role.IsFrog)
        {
            var aUv = mesh.TextureCoordinates[hit.VertexIndex1];
            var uv = aUv + (mesh.TextureCoordinates[hit.VertexIndex2] - aUv) * hit.VertexWeight2
                + (mesh.TextureCoordinates[hit.VertexIndex3] - aUv) * hit.VertexWeight3;
            int w = role.Body.PixelWidth, h = role.Body.PixelHeight;
            int x = (int)Naidan.Limit(uv.X * w, 0, w - 1);
            int y = (int)Naidan.Limit(uv.Y * h, 0, h - 1);
            role.Body.CopyPixels(new Int32Rect(x, y, 1, 1), hitPixel, 4, 0);
            if (hitPixel[3] < 32) return false;
        }
        var a = rest[hit.VertexIndex1];
        contact = a + (rest[hit.VertexIndex2] - a) * hit.VertexWeight2
            + (rest[hit.VertexIndex3] - a) * hit.VertexWeight3;
        return true;
    }
}

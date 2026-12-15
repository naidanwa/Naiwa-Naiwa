using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Media.Imaging;

internal static class SmallFrogArtwork
{
    private static readonly Brush Iris = new RadialGradientBrush(new GradientStopCollection
    {
        new GradientStop(Color.FromRgb(248, 247, 187), 0),
        new GradientStop(Color.FromRgb(239, 242, 173), .55),
        new GradientStop(Color.FromRgb(224, 226, 154), .77),
        new GradientStop(Color.FromRgb(174, 180, 112), 1)
    }) { GradientOrigin = new Point(.40, .32) };
    private static readonly Brush Pupil = new LinearGradientBrush(
        Color.FromRgb(26, 28, 18), Color.FromRgb(5, 7, 4), 74);
    private static readonly Brush EyeGlint = new RadialGradientBrush(new GradientStopCollection
    {
        new GradientStop(Color.FromArgb(217, 233, 236, 226), 0),
        new GradientStop(Color.FromArgb(170, 230, 232, 222), .56),
        new GradientStop(Color.FromArgb(0, 230, 232, 222), 1)
    });
    // Follow the underarm fold, then taper outside the belly silhouette before closing the cut.
    private static readonly Geometry LeftArm = Geometry.Parse(
        "M -2,247 L 31,247 C 47,259 59,276 55,302 C 53,328 45,352 44.5,374 C 44.5,390 45.5,405 48,420 L -2,420 Z");
    private static readonly Geometry RightArm = Geometry.Parse(
        "M 420,247 L 386,247 C 371,258 360,277 364,304 C 366,328 373,351 373.5,374 C 373.5,389 372.5,405 369,420 L 420,420 Z");
    private static readonly Geometry SourceBox = new RectangleGeometry(new Rect(0, 0, 418, 538));
    private static readonly Geometry BelowShoulders = Geometry.Parse(
        "M 0,278 Q 27,278 56,299 L 362,299 Q 391,278 418,278 L 418,538 L 0,538 Z");
    private static readonly Geometry WithoutLeft = WithoutArm(SourceBox, LeftArm);
    private static readonly Geometry WithoutRight = WithoutArm(SourceBox, RightArm);
    private static readonly Geometry Torso = WithoutArm(WithoutLeft, RightArm);
    private static readonly Rect Sprite = new Rect(0, 0, 418, 538);

    private static double Hold(double age, double start, double end)
    {
        return Naidan.Ease((age - start) / .10) * (1 - Naidan.Ease((age - end) / .12));
    }

    internal static double Reach(Motion pose, int side)
    {
        return side < 0 ? Math.Max(pose.Left, Naidan.Ease(pose.MouseReach)) : pose.Right;
    }

    internal static double Paint(DrawingContext dc, CharacterArt role, SmallFrogLids lids, BitmapSource[] grabFrames,
        Rect box, Motion pose, double time, bool showPeripherals)
    {
        double skip = Hold(pose.CelebrateAge(time), .09, .47);
        double peace = Hold(pose.GreetingAge(time), .02, .79);
        if (grabFrames != null)
        {
            int index = (int)Math.Round(pose.GrabAmount * (grabFrames.Length - 1));
            if (index > 0 && index < grabFrames.Length - 1)
            {
                // The pickup frames deform corresponding landmarks into a single outline.
                double width = box.Height * 576 / 538;
                dc.DrawImage(grabFrames[index], new Rect(box.X + (box.Width - width) * .5,
                    box.Y, width, box.Height));
                return 1;
            }
        }
        bool grabbed = pose.GrabAmount >= (grabFrames != null ? .95 : .47);
        double amount = grabbed ? 1 : Math.Max(skip, peace);
        if (amount < 1)
        {
            if (amount > 0) dc.PushOpacity(1 - amount);
            bool left = showPeripherals && Reach(pose, -1) > .025;
            bool right = showPeripherals && Reach(pose, 1) > .025;
            if (pose.Sitting > 0)
                dc.PushClip(new RectangleGeometry(new Rect(box.X, box.Y, box.Width, box.Height - 17 * pose.Sitting)));
            if (left || right) PaintLayer(dc, role, box, left && right ? Torso : left ? WithoutLeft : WithoutRight);
            else dc.DrawImage(role.Body, box);
            if (pose.Sitting > 0)
            {
                dc.Pop();
                PaintFeet(dc, pose);
            }
            PaintEyes(dc, role, lids, box, pose, time);
            if (pose.Yawn > .005)
            {
                dc.PushTransform(new MatrixTransform(box.Width / 418, 0, 0, box.Height / 538, box.X, box.Y));
                EggBody.PaintYawn(dc, role.Body, new Rect(209, 173, 99, 61), pose.Yawn);
                dc.Pop();
            }
            if (amount > 0) dc.Pop();
        }
        if (amount > 0)
        {
            bool skipping = grabbed || skip > peace;
            var picture = grabbed ? role.Grabbed : skipping ? role.Skip : role.Peace;
            double height = grabbed ? box.Height * .95 : box.Height;
            double width = height * picture.PixelWidth / picture.PixelHeight;
            double offset = grabbed || !skipping ? width * .064 : 0;
            double top = grabbed ? box.Y + 3 : box.Y;
            dc.PushOpacity(amount);
            dc.DrawImage(picture, new Rect(box.X + (box.Width - width) * .5 + offset, top, width, height));
            dc.Pop();
        }
        return amount;
    }

    private static readonly Brush Leg = new RadialGradientBrush(new GradientStopCollection {
        new GradientStop(Color.FromRgb(251, 227, 113), .13),
        new GradientStop(Color.FromRgb(230, 199, 93), .73),
        new GradientStop(Color.FromRgb(195, 160, 66), 1)
    }) { GradientOrigin = new Point(.65, .06), RadiusX = .60, RadiusY = .67 };
    private static readonly Brush Sole = new RadialGradientBrush(Color.FromRgb(230, 196, 87),
        Color.FromRgb(238, 211, 96)) { GradientOrigin = new Point(.34, .78), RadiusX = .57, RadiusY = .60 };
    private static readonly Brush FootShadow = new RadialGradientBrush(Color.FromArgb(160, 173, 132, 48),
        Color.FromArgb(0, 173, 132, 48));
    private static void PaintFeet(DrawingContext dc, Motion pose)
    {
        // Let the feet roll forward into a resting pose, without swinging.
        dc.PushOpacity(Naidan.Ease(pose.Sitting / .48));
        for (int side = -1; side <= 1; side += 2)
        {
            
            var hip = new Point(Naidan.BodyCenter + side * 27, 175);
            dc.PushTransform(new ScaleTransform(side, 1, hip.X, hip.Y));
            dc.PushTransform(new RotateTransform(-14 * pose.Sitting, hip.X, hip.Y));
            dc.DrawEllipse(FootShadow, null, hip + new Vector(-5, -7), 22, 17);
            dc.DrawEllipse(Leg, null, hip, 18, 19);
            dc.DrawEllipse(Sole, null, hip + new Vector(2, 1), 14, 15.8);
            dc.Pop();
            dc.Pop();
        }
        dc.Pop();
    }

    private static Geometry WithoutArm(Geometry body, Geometry arm)
    {
        var cut = Geometry.Combine(arm, BelowShoulders, GeometryCombineMode.Intersect, null);
        return Geometry.Combine(body, cut, GeometryCombineMode.Exclude, null);
    }

    private static void PaintLayer(DrawingContext dc, CharacterArt role, Rect box, Geometry cut)
    {
        dc.PushTransform(new MatrixTransform(box.Width / 418, 0, 0, box.Height / 538, box.X, box.Y));
        dc.PushClip(cut);
        dc.DrawImage(role.Body, Sprite);
        dc.Pop();
        dc.Pop();
    }

    internal static void PaintArm(DrawingContext dc, CharacterArt role, Matrix body, Rect box,
        int side, double reach, Point target)
    {
        var shoulder = body.Transform(new Point(box.X + box.Width * (side < 0 ? .092 : .909),
            box.Y + box.Height * .506));
        var rest = body.Transform(new Point(box.X + box.Width * (side < 0 ? .080 : .920),
            box.Y + box.Height * .724));
        Vector original = rest - shoulder;
        var tip = rest + (target - rest) * reach;
        tip.Y -= 6 * Math.Sin(reach * Math.PI);
        var direction = tip - shoulder;
        double length = direction.Length;
        if (length < .001) return;
        // A small shift at the shoulder keeps the original arm close to the body.
        double extension = Math.Min(3, Math.Max(0, length - 1.50 * original.Length));
        var offset = direction * (extension / length);
        var arm = Matrix.Identity;
        double heading = Vector.AngleBetween(new Vector(0, 1), original);
        arm.RotateAt(-heading, shoulder.X, shoulder.Y);
        arm.ScaleAt(1 + .06 * reach, (length - extension) / original.Length, shoulder.X, shoulder.Y);
        arm.RotateAt(Vector.AngleBetween(new Vector(0, 1), direction), shoulder.X, shoulder.Y);
        arm.Translate(offset.X, offset.Y);
        var frame = new Matrix(box.Width / 418, 0, 0, box.Height / 538, box.X, box.Y);
        frame.Append(body);
        var moved = frame;
        moved.Append(arm);
        var cut = side < 0 ? LeftArm : RightArm;
        double seamX = side < 0 ? 30 : 388;
        // Keep the top of each arm in register with the torso, then bend toward the moving hand.
        const int bendStart = 278, bendEnd = 347, band = 6;
        PaintArmBand(dc, role, cut, frame, 247, bendStart + 1);
        for (int start = bendStart; start < bendEnd; start += band)
        {
            int end = Math.Min(start + band, bendEnd);
            var top = JoinPoint(frame, moved, seamX, start, bendStart, bendEnd);
            var bottom = JoinPoint(frame, moved, seamX, end, bendStart, bendEnd);
            double middle = (start + end) * .5;
            var across = JoinPoint(frame, moved, seamX + 1, middle, bendStart, bendEnd)
                - JoinPoint(frame, moved, seamX, middle, bendStart, bendEnd);
            var down = (bottom - top) / (end - start);
            var origin = top - across * seamX - down * start;
            var section = new Matrix(across.X, across.Y, down.X, down.Y, origin.X, origin.Y);
            PaintArmBand(dc, role, cut, section, start - 1, end + 1);
        }
        PaintArmBand(dc, role, cut, moved, bendEnd - 1, 420);
    }

    private static Point JoinPoint(Matrix frame, Matrix moved, double x, double y, double start, double end)
    {
        var point = new Point(x, y);
        var fixedPoint = frame.Transform(point);
        return fixedPoint + (moved.Transform(point) - fixedPoint) * Naidan.Ease((y - start) / (end - start));
    }

    private static void PaintArmBand(DrawingContext dc, CharacterArt role, Geometry cut, Matrix matrix, int top, int bottom)
    {
        dc.PushTransform(new MatrixTransform(matrix));
        dc.PushClip(new RectangleGeometry(new Rect(0, top, 418, bottom - top)));
        dc.PushClip(cut);
        dc.DrawImage(role.Body, Sprite);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    private static void PaintEyes(DrawingContext dc, CharacterArt role, SmallFrogLids lids,
        Rect box, Motion pose, double time)
    {
        double blinkTime = time % 5.7 - 5.4;
        double blink = 1 - Naidan.Ease(Math.Abs(blinkTime) / (blinkTime < 0 ? .10 : .14));
        double closure = Math.Max(Math.Max(blink, pose.Sleep), Math.Max(pose.HeavyLids, .57 * pose.GrabLanding));
        closure = Math.Max(closure, pose.PasswordLids);
        int step = (int)Math.Round(closure * SmallFrogLids.Steps);
        closure = step / (double)SmallFrogLids.Steps;
        lids.Paint(dc, box, step);
        if (step == SmallFrogLids.Steps) return;

        var gaze = pose.Gaze / Math.Max(1, pose.Gaze.Length);
        foreach (var eye in role.Eyes)
        {
            var center = new Point(box.X + box.Width * eye.X, box.Y + box.Height * eye.Y);
            double radius = box.Width * eye.Z, height = radius * 1.05;
            dc.PushClip(SmallFrogLids.Opening(center, radius, closure));
            dc.DrawEllipse(Iris, null, center, radius, height);
            var offset = new Vector(gaze.X * .105, gaze.Y * .105 - .07 * pose.GrabAmount) * radius;
            var pupil = center + offset;
            double rx = radius * .75, ry = height * .78;
            dc.DrawEllipse(Pupil, null, pupil, rx, ry);
            double reflection = eye.X < .5 ? .34 : -.34;
            var glint = center + .80 * offset + new Vector(rx * reflection, -ry * .42);
            dc.DrawEllipse(EyeGlint, null, glint, rx * .23, ry * .195);
            dc.Pop();
        }
    }

}

internal sealed class SmallFrogLids
{
    internal const int Steps = 48;
    private readonly int width, height, stride;
    private readonly Int32Rect area, openArea;
    private readonly Point3D[] eyes;
    private readonly byte[] openSkin, bareSkin;
    private readonly BitmapSource openRims;
    private readonly BitmapSource[] patches = new BitmapSource[Steps + 1];

    internal SmallFrogLids(CharacterArt role)
    {
        width = role.Body.PixelWidth;
        height = role.Body.PixelHeight;
        stride = width * 4;
        eyes = role.Eyes;
        openSkin = new byte[height * stride];
        bareSkin = new byte[height * stride];
        new FormatConvertedBitmap(role.Body, PixelFormats.Bgra32, null, 0).CopyPixels(openSkin, stride, 0);
        EggBody.WithoutEyeDetails(role, 1.43).CopyPixels(bareSkin, stride, 0);
        Rect bounds = Rect.Empty;
        foreach (var eye in eyes)
        {
            double r = eye.Z * width * 1.45;
            bounds.Union(new Rect(eye.X * width - r, eye.Y * height - r, 2 * r, 2 * r));
        }
        int left = (int)Math.Max(0, Math.Floor(bounds.Left)), top = (int)Math.Max(0, Math.Floor(bounds.Top));
        area = new Int32Rect(left, top, Math.Min(width, (int)Math.Ceiling(bounds.Right)) - left,
            Math.Min(height, (int)Math.Ceiling(bounds.Bottom)) - top);
        var clean = CharacterPalette.CleanSmallFrogEyeRims(role.Body,
            new Rect(97, 72, 64, 70), new Rect(258, 72, 64, 70));
        openArea = new Int32Rect(area.X - 14, area.Y - 14, area.Width + 28, area.Height + 28);
        int patchStride = openArea.Width * 4;
        var pixels = new byte[openArea.Height * patchStride];
        clean.CopyPixels(openArea, pixels, patchStride, 0);
        for (int y = 0; y < openArea.Height; y++)
        for (int x = 0; x < openArea.Width; x++)
        {
            int original = (openArea.Y + y) * stride + (openArea.X + x) * 4;
            int i = y * patchStride + x * 4;
            if (pixels[i + 3] < 250 ||
                (openSkin[original] == pixels[i] && openSkin[original + 1] == pixels[i + 1]
                && openSkin[original + 2] == pixels[i + 2])) pixels[i + 3] = 0;
        }
        openRims = BitmapSource.Create(openArea.Width, openArea.Height, 96, 96, PixelFormats.Bgra32, null, pixels, patchStride);
        openRims.Freeze();
    }

    private static double Span(double closure) { return .92 - .08 * closure; }
    private static double RimHeight(double closure, double side)
    {
        return .345 * closure + side * 1.05 * (1 - closure);
    }

    internal static Geometry Opening(Point center, double radius, double closure)
    {
        double half = radius * Span(closure), top = radius * RimHeight(closure, -1);
        double bottom = radius * RimHeight(closure, 1);
        if (closure == 0) return new EllipseGeometry(center, half, bottom);
        double corner = radius * .14 * closure;
        var left = center + new Vector(-half, corner);
        var right = center + new Vector(half, corner);
        var opening = new StreamGeometry();
        using (var path = opening.Open())
        {
            path.BeginFigure(left, true, true);
            path.ArcTo(right, new Size(half, Math.Abs(top)), 0, false,
                top <= 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, true);
            path.ArcTo(left, new Size(half, bottom), 0, false, SweepDirection.Clockwise, true, true);
        }
        return opening;
    }

    internal void Paint(DrawingContext dc, Rect box, int step)
    {
        double closure = step / (double)Steps;
        double sx = box.Width / width, sy = box.Height / height;
        var target = new Rect(box.X + area.X * sx, box.Y + area.Y * sy, area.Width * sx, area.Height * sy);
        if (closure < .20)
        {
            dc.PushOpacity(.94 * (1 - Naidan.Ease(closure / .20)));
            dc.DrawImage(openRims, new Rect(box.X + openArea.X * sx, box.Y + openArea.Y * sy,
                openArea.Width * sx, openArea.Height * sy));
            dc.Pop();
        }
        if (step == 0) return;
        if (patches[step] == null) patches[step] = MakePatch(closure);
        dc.DrawImage(patches[step], target);
    }

    private BitmapSource MakePatch(double closure)
    {
        int patchStride = area.Width * 4;
        var patch = new byte[area.Height * patchStride];
        double half = Span(closure);
        double alpha = Naidan.Ease(closure / .14);
        double upper = RimHeight(closure, -1), lower = RimHeight(closure, 1);
        double meeting = Naidan.Ease((closure - .74) / .26);
        foreach (var eye in eyes)
        {
            double cx = eye.X * width, cy = eye.Y * height, r = eye.Z * width;
            int left = Math.Max(area.X, (int)Math.Floor(cx - 1.43 * r));
            int right = Math.Min(area.X + area.Width, (int)Math.Ceiling(cx + 1.43 * r));
            int top = Math.Max(area.Y, (int)Math.Floor(cy - 1.43 * r));
            int bottom = Math.Min(area.Y + area.Height, (int)Math.Ceiling(cy + 1.43 * r));
            for (int x = left; x < right; x++)
            {
                double u = (x - cx) / r;
                double across = u / half;
                double arc = Math.Sqrt(Math.Max(0, 1 - across * across));
                int oldX = (int)Math.Round(cx + u * (.92 / half) * r);
                double above = .14 * closure + upper * arc, below = .14 * closure + lower * arc;
                double rim = Naidan.Ease((half - Math.Abs(u)) / .27);
                for (int y = top; y < bottom; y++)
                {
                    double v = (y - cy) / r;
                    double mask = alpha * (1 - Naidan.Ease((u * u + v * v - 1.53) / .52));
                    int original = y * stride + x * 4;
                    if (mask <= 0 || openSkin[original + 3] < 232) continue;
                    double shade = 0;
                    if (rim > 0 && (v <= above || v >= below))
                    {
                        bool isUpper = v <= above;
                        double offset = v - (isUpper ? above : below);
                        double rest = arc * (isUpper ? -1.13 : 1.02);
                        // Carry the baked rim's light and shadow with the closing skin.
                        double sourceY = cy + (rest + offset) * r;
                        int row = (int)sourceY, sample = row * stride + oldX * 4;
                        double strength = rim * (1 - Naidan.Ease(Math.Abs(offset) / .57));
                        double first = LidShading(sample), next = LidShading(sample + stride);
                        shade = (first + (next - first) * (sourceY - row)) * strength * (1 - .72 * meeting);
                        // The two contours merge into one fine crease when the lid edges touch.
                        shade -= 90 * meeting * rim * (1 - Naidan.Ease(Math.Abs(offset) / .10));
                    }
                    int i = (y - area.Y) * patchStride + (x - area.X) * 4;
                    patch[i] = Channel(bareSkin[original] + .63 * shade);
                    patch[i + 1] = Channel(bareSkin[original + 1] + .88 * shade);
                    patch[i + 2] = Channel(bareSkin[original + 2] + .80 * shade);
                    patch[i + 3] = Channel(255 * mask);
                }
            }
        }
        var image = BitmapSource.Create(area.Width, area.Height, 96, 96, PixelFormats.Bgra32, null, patch, patchStride);
        image.Freeze();
        return image;
    }

    private double LidShading(int i)
    {
        return .21 * (openSkin[i + 2] - bareSkin[i + 2])
            + .71 * (openSkin[i + 1] - bareSkin[i + 1]) + .08 * (openSkin[i] - bareSkin[i]);
    }

    private static byte Channel(double value) { return (byte)Math.Round(Naidan.Limit(value, 0, 255)); }
}

internal sealed class SmallFrogSurface
{
    private const int GridSize = 32;
    private static readonly Rect Scene = new Rect(0, 0, Naidan.SceneSize, Naidan.SceneSize);
    private static readonly Rect TextureBounds = new Rect(48, 25, 174, 175);
    private static readonly Point Pivot = new Point(Naidan.BodyCenter, 113);
    private readonly DrawingGroup artwork = new DrawingGroup();
    private readonly MatrixTransform3D rotation = new MatrixTransform3D();
    private readonly VisualBrush surface;
    private SmallFrogLids lids;
    private readonly Task<BitmapSource[]> grabFrames;

    internal SmallFrogSurface(CharacterArt role)
    {
        grabFrames = Task.Run(() => role.LoadGrabFrames());
        var mesh = new MeshGeometry3D();
        for (int row = 0; row <= GridSize; row++)
        for (int col = 0; col <= GridSize; col++)
        {
            double u = col / (double)GridSize, v = row / (double)GridSize;
            mesh.Positions.Add(Vertex(new Point(TextureBounds.Left + TextureBounds.Width * u,
                TextureBounds.Top + TextureBounds.Height * v)));
            mesh.TextureCoordinates.Add(new Point(u, v));
            if (row == GridSize || col == GridSize) continue;
            int a = row * (GridSize + 1) + col, b = a + GridSize + 1;
            mesh.TriangleIndices.Add(a);
            mesh.TriangleIndices.Add(b);
            mesh.TriangleIndices.Add(a + 1);
            mesh.TriangleIndices.Add(a + 1);
            mesh.TriangleIndices.Add(b);
            mesh.TriangleIndices.Add(b + 1);
        }
        mesh.Freeze();
        var texture = new DrawingBrush(artwork) { Viewbox = TextureBounds, ViewboxUnits = BrushMappingMode.Absolute };
        var model = new GeometryModel3D(mesh, new DiffuseMaterial(texture)) { Transform = rotation };
        var models = new Model3DGroup();
        models.Children.Add(new AmbientLight(Colors.White));
        models.Children.Add(model);
        var viewport = new Viewport3DVisual
        {
            Viewport = Scene,
            Camera = new OrthographicCamera(new Point3D(120, -120, 420), new Vector3D(0, 0, -1),
                new Vector3D(0, 1, 0), Naidan.SceneSize)
        };
        viewport.Children.Add(new ModelVisual3D { Content = models });
        surface = new VisualBrush(viewport) { Viewbox = Scene, ViewboxUnits = BrushMappingMode.Absolute };
    }

    private static Point3D Vertex(Point point)
    {
        double x = (point.X - Pivot.X) / 65;
        double head = (point.Y - 66) / 40, belly = (point.Y - 150) / 45;
        double depth = (9 + 18 * Math.Exp(-head * head) + 25 * Math.Exp(-belly * belly))
            * Math.Exp(-1.65 * x * x) - 9;
        return new Point3D(point.X - Pivot.X, Pivot.Y - point.Y, depth);
    }

    internal Point Project(Point point)
    {
        var vertex = rotation.Matrix.Transform(Vertex(point));
        return new Point(vertex.X, -vertex.Y);
    }

    internal Matrix ProjectShoulder(Matrix body, Rect box, int side)
    {
        var anchor = new Point(box.X + box.Width * (side < 0 ? .092 : .909), box.Y + box.Height * .506);
        var projected = Project(anchor);
        var across = Project(anchor + new Vector(1, 0)) - projected;
        var down = Project(anchor + new Vector(0, 1)) - projected;
        var origin = projected - across * anchor.X - down * anchor.Y;
        var joint = new Matrix(across.X, across.Y, down.X, down.Y, origin.X, origin.Y);
        joint.Append(body);
        return joint;
    }

    internal double Paint(DrawingContext dc, CharacterArt role, Rect box, Motion motion, double time, bool showPeripherals)
    {
        var aim = Matrix3D.Identity;
        double look = 1 - .72 * motion.GrabAmount;
        aim.Rotate(new Quaternion(new Vector3D(0, 1, 0), 8 * Naidan.Limit(motion.LookX, -1, 1) * look));
        aim.Rotate(new Quaternion(new Vector3D(1, 0, 0), 4 * Naidan.Limit(motion.LookY, -1, 1) * look - 5 * motion.GrabAmount));
        aim.Translate(new Vector3D(Pivot.X, -Pivot.Y, 0));
        rotation.Matrix = aim;
        if (lids == null) lids = new SmallFrogLids(role);
        double gesture;
        using (var painting = artwork.Open())
            gesture = SmallFrogArtwork.Paint(painting, role, lids, motion.GrabAmount > 0 ? grabFrames.Result : null,
                box, motion, time, showPeripherals);
        dc.DrawRectangle(surface, null, Scene);
        return gesture;
    }
}

using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

// The outfit uses the approved artwork for the fabric, wrapped onto curved surfaces in the egg's coordinates.
internal sealed class FabricClothing
{
    internal readonly EggOutfit Outfit;
    internal readonly EggColor FabricColor;
    private const double ReferenceScale = .172, ReferenceCenter = 624, ReferenceTop = 198;
    private const double EggTop = 31, EggCenterY = 113;
    private readonly Viewport3DVisual viewport = new Viewport3DVisual();
    private readonly MatrixTransform3D turn = new MatrixTransform3D();
    private readonly Model3DGroup pieces;
    internal Rect Bounds
    {
        get
        {
            var b = pieces.Bounds;
            return new Rect(b.X, -b.Y - b.SizeY, b.SizeX, b.SizeY);
        }
    }
    private readonly VisualBrush image;
    private readonly Fabric hat, collar, tail;
    private double lastTime = -1, swing, velocity;

    internal FabricClothing(EggOutfit outfit, EggColor fabricColor)
    {
        Outfit = outfit;
        FabricColor = fabricColor;
        BitmapSource reference = Artwork.Load(outfit.ToString().ToLowerInvariant() + "-outfit-reference.png",
            outfit == EggOutfit.Onsen ? 600 : 0);
        var dye = CharacterPalette.MacaronColor(fabricColor);
        if (dye.HasValue) reference = TintFabric(reference, dye.Value, outfit == EggOutfit.Nightcap);
        if (outfit == EggOutfit.Bow)
            hat = new Fabric(reference, new Rect(359, 60, 521, 269),
                "M 385,297 C 355,241 360,178 397,104 Q 425,51 486,71 Q 526,85 586,149 " +
                "Q 623,140 662,149 Q 748,54 805,69 C 866,80 897,246 855,303 " +
                "C 823,360 704,277 665,268 Q 624,274 578,266 C 510,281 423,363 385,297 Z",
                29, 16, HatDepth, (x, y) => (x - 620) / 250 * Naidan.Ease((310 - y) / 170));
        else if (outfit == EggOutfit.Nightcap)
            hat = new Fabric(reference, new Rect(121, 12, 788, 534),
                "M 181,419 C 193,218 318,69 462,22 C 560,-6 689,78 823,222 " +
                "C 887,241 919,321 897,352 C 830,276 398,263 297,416 " +
                "C 258,395 282,324 325,291 L 331,273 Q 251,327 215,424 " +
                "C 279,461 239,552 174,537 C 108,521 108,427 181,419 Z",
                40, 27, HatDepth, (x, y) => Naidan.Ease((299 - x) / 95) * Naidan.Ease((y - 70) / 360),
                (x, y) => 3.6 * Naidan.Ease((560 - x) / 220));
        else if (outfit == EggOutfit.Onsen)
            hat = new Fabric(reference, new Rect(324, 128, 600, 254),
                "M 356,308 C 348,220 468,139 623,139 C 782,139 895,216 888,307 " +
                "Q 885,361 837,347 Q 820,359 794,342 C 690,258 541,256 416,347 " +
                "Q 360,375 356,308 Z",
                36, 16, TowelDepth, (x, y) => .24 * (x - 624) / 260, towel: true);
        else
        {
            hat = new Fabric(reference, new Rect(163, 41, 787, 454),
            "M 239,337 C 250,277 283,214 327,168 C 389,96 460,48 548,47 " +
            "C 650,39 751,108 835,192 C 884,218 920,268 935,322 " +
            "C 946,354 951,385 931,411 C 916,379 895,351 867,330 " +
            "C 836,307 785,296 731,298 C 618,294 498,331 394,392 " +
            "C 343,422 303,448 284,488 C 276,484 272,474 269,466 " +
            "C 253,475 233,478 216,472 C 187,466 170,445 171,412 " +
            "C 171,375 196,343 222,337 C 229,335 235,335 239,337 Z",
            40, 26, HatDepth, (x, y) => Naidan.Ease((424 - x) / 226) * Naidan.Ease((510 - y) / 120),
            (x, y) => 4.6 * Naidan.Ease((x - 817) / 104) * Naidan.Ease((y - 245) / 108));
            collar = new Fabric(reference, new Rect(218, 508, 806, 246),
            "M 275,522 C 255,528 252,543 249,559 C 246,581 225,604 227,630 " +
            "C 228,657 252,676 287,690 C 337,715 409,733 479,742 " +
            "C 568,753 671,754 761,741 C 841,732 912,712 964,685 " +
            "C 993,671 1016,648 1017,626 C 1020,601 1001,579 996,554 " +
            "C 992,537 984,520 973,516 C 975,539 946,558 908,573 " +
            "C 842,598 752,618 662,622 C 571,629 469,614 388,589 " +
            "C 329,571 275,548 275,522 Z",
            84, 18, (x, y) => ScarfDepth(x, y, 2.7), wrapScarf: true);
            tail = new Fabric(reference, new Rect(720, 705, 185, 215),
            "M 743,721 C 778,717 822,714 853,710 C 859,755 868,791 875,832 " +
            "C 872,844 889,870 895,885 L 891,900 C 888,900 885,895 884,901 " +
            "Q 878,906 875,901 Q 870,910 865,903 Q 859,913 853,906 Q 845,918 842,907 " +
            "Q 832,917 829,908 Q 822,919 817,909 Q 809,918 805,910 Q 800,917 794,911 " +
            "Q 788,918 782,910 Q 775,918 772,908 Q 765,918 758,905 Q 752,913 748,904 " +
            "Q 742,908 739,902 Q 732,906 728,900 C 735,875 738,851 741,832 " +
            "C 739,791 739,752 743,721 Z",
            18, 18, (x, y) => ScarfDepth(x, y, 1.1 + 3.7 * Naidan.Ease((y - 740) / 150)),
            (x, y) => .55 * Naidan.Ease((y - 733) / 176));
        }

        pieces = new Model3DGroup { Transform = turn };
        if (tail != null) pieces.Children.Add(tail.Model);
        if (collar != null) pieces.Children.Add(collar.Model);
        pieces.Children.Add(hat.Model);
        var scene = new Model3DGroup();
        scene.Children.Add(new AmbientLight(Colors.White));
        scene.Children.Add(pieces);
        viewport.Viewport = new Rect(0, 0, Naidan.SceneSize, Naidan.SceneSize + Naidan.TopClearance);
        viewport.Camera = new OrthographicCamera(new Point3D(120, -96, 420),
            new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), Naidan.SceneSize);
        viewport.Children.Add(new ModelVisual3D { Content = scene });
        image = new VisualBrush(viewport) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = viewport.Viewport };
    }

    private static BitmapSource TintFabric(BitmapSource reference, Color dye, bool nightcap)
    {
        // Keep the reference coordinates, but only sample the rows used by the headwear.
        int width = nightcap ? 909 : 880, height = nightcap ? 546 : 329;
        var pixels = new byte[width * height * 4];
        new FormatConvertedBitmap(reference, PixelFormats.Bgra32, null, 0)
            .CopyPixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);

        // Preserve the fleece highlights and fold shadows with a slightly richer midtone.
        var tones = new Color[256];
        for (int i = 0; i < tones.Length; i++)
        {
            double light = Math.Min(1, i / 214d);
            double depth = (1.23 + .8 * (1 - light)) * Math.Min(1, (255 - i) / 41d);
            tones[i] = Color.FromRgb((byte)(light * (255 - depth * (255 - dye.R))),
                (byte)(light * (255 - depth * (255 - dye.G))), (byte)(light * (255 - depth * (255 - dye.B))));
        }
        for (int x = nightcap ? 121 : 359; x < width; x++)
        {
            // At the cream cuff and pom, use the fabric colour to follow the fuzzy seam.
            double edge = x < 270 ? 420 : 201 + .00066 * (x - 680) * (x - 680);
            for (int y = 0; y < height && (!nightcap || y < edge + 12); y++)
            {
                int p = (y * width + x) * 4;
                int r = pixels[p + 2], g = pixels[p + 1], b = pixels[p];
                double amount = nightcap && y > edge - 12 ? Naidan.Ease((r - b - 44) / 45d) : 1;
                var tone = tones[(24 * r + 63 * g + 13 * b) / 100];
                pixels[p + 2] = (byte)(r + amount * (tone.R - r));
                pixels[p + 1] = (byte)(g + amount * (tone.G - g));
                pixels[p] = (byte)(b + amount * (tone.B - b));
            }
        }
        var result = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        result.Freeze();
        return result;
    }

    private static double X(double x) { return (x - ReferenceCenter) * ReferenceScale; }
    private static double Y(double y) { return EggTop + (y - ReferenceTop) * ReferenceScale; }

    private double HatDepth(double refX, double refY)
    {
        double x = X(refX);
        double front = Math.Sqrt(Math.Max(0, 1 - x * x / (67 * 67)));
        double crown = 13 + (24 + 13 * Naidan.Ease((Y(refY) - 12) / 48)) * front;
        double across = refX - 720;
        double cuffEdge = 297 + across * across * (across < 0 ? .00094 : .00115 + .0000057 * across);
        if (Outfit == EggOutfit.Bow) cuffEdge = 264 + .0012 * Math.Pow(refX - 624, 2);
        if (Outfit == EggOutfit.Nightcap) cuffEdge = 295 + .00086 * Math.Pow(refX - 658, 2);
        double height = Y(cuffEdge) - EggTop;
        double radiusSquared = 76 * height - .32 * height * height;
        double fitted = .8 + Math.Sqrt(Math.Max(4, radiusSquared - x * x));
        // Hold the fur's lower edge to the head while leaving the filled cap and pom above it.
        double fit = Naidan.Ease((refX - 267) / 49) * Naidan.Ease((refY - cuffEdge + 110) / 102);
        return crown + (fitted - crown) * fit;
    }

    private static double TowelDepth(double refX, double refY)
    {
        // The back rests on the crown. The folded front curves down against the forehead.
        double side = Math.Pow((refX - ReferenceCenter) / 260, 2);
        return (33 - 23 * side) * Naidan.Ease((refY - 137 - 93 * side) / 141);
    }

    private static double ScarfDepth(double refX, double refY, double fabric)
    {
        double x = X(refX), y = Y(refY) - 108;
        double radius = 70.1 + .212 * y - .0054 * y * y + fabric;
        return Math.Sqrt(Math.Max(4, radius * radius - x * x));
    }

    // Continue the knit around the sides so the far end stays behind the silhouette on turns.
    private static Point3D WrapScarf(Point3D p)
    {
        double radius = Math.Sqrt(p.X * p.X + p.Z * p.Z);
        double edge = Math.Abs(p.X) / radius - .65;
        if (edge <= 0) return p;
        double angle = Math.Asin(.65) + edge * (1.316 + 9.8 * edge);
        // Round the rolled edges back into the neck on both sides.
        double y = EggCenterY - p.Y, side = Naidan.Ease(edge / .18);
        radius -= side * (4.7 * Naidan.Ease((96.5 - y) / 10) + 2.8 * Naidan.Ease((y - 102) / 8));
        p.Y -= 2.4 * side * Naidan.Ease((95.5 - y) / 9);
        return new Point3D(Math.Sign(p.X) * radius * Math.Sin(angle), p.Y, radius * Math.Cos(angle));
    }

    private sealed class Fabric
    {
        internal readonly GeometryModel3D Model;
        private readonly MeshGeometry3D mesh = new MeshGeometry3D();
        private readonly Geometry outline;
        private readonly Rect bounds;
        private readonly Point3DCollection rest = new Point3DCollection();
        private readonly double[] weights;

        internal Fabric(BitmapSource reference, Rect bounds, string path, int columns, int rows,
            Func<double, double, double> depth, Func<double, double, double> swingWeight = null,
            Func<double, double, double> lower = null, bool wrapScarf = false, bool towel = false)
        {
            this.bounds = bounds;
            outline = Geometry.Parse(path);
            outline.Freeze();
            var drawing = new DrawingGroup();
            if (towel)
            {
                // Keep the contact shadow on the same surface, outside the towel's hit area.
                var center = new Point(610, 606);
                var shadow = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute,
                    Center = center, GradientOrigin = center, RadiusX = 363, RadiusY = 343 };
                var clear = Color.FromArgb(0, 129, 67, 24);
                shadow.GradientStops.Add(new GradientStop(clear, .91));
                shadow.GradientStops.Add(new GradientStop(Color.FromArgb(82, 129, 67, 24), .965));
                shadow.GradientStops.Add(new GradientStop(clear, 1));
                drawing.Children.Add(new GeometryDrawing(shadow, null,
                    Geometry.Parse("M 400,245 H 830 V 345 Q 614,265 400,345 Z")));
                drawing.Children.Add(new ImageDrawing(reference, bounds));
            }
            else
            {
                drawing.ClipGeometry = outline;
                drawing.Children.Add(new ImageDrawing(reference, new Rect(0, 0, reference.PixelWidth, reference.PixelHeight)));
            }
            var brush = new DrawingBrush(drawing) { Viewbox = bounds, ViewboxUnits = BrushMappingMode.Absolute };
            var material = new DiffuseMaterial(brush);
            material.Freeze();
            if (swingWeight != null) weights = new double[(rows + 1) * (columns + 1)];
            for (int row = 0; row <= rows; row++)
            for (int column = 0; column <= columns; column++)
            {
                double u = column / (double)columns, v = row / (double)rows;
                double x = bounds.X + bounds.Width * u, y = bounds.Y + bounds.Height * v;
                if (weights != null) weights[rest.Count] = swingWeight(x, y);
                var point = new Point3D(X(x), EggCenterY - Y(y) - (lower == null ? 0 : lower(x, y)), depth(x, y));
                rest.Add(wrapScarf ? WrapScarf(point) : point);
                mesh.TextureCoordinates.Add(new Point(u, v));
                if (column == columns || row == rows) continue;
                int a = row * (columns + 1) + column, b = a + 1, c = a + columns + 1;
                mesh.TriangleIndices.Add(a); mesh.TriangleIndices.Add(c); mesh.TriangleIndices.Add(b);
                mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(c); mesh.TriangleIndices.Add(c + 1);
            }
            rest.Freeze();
            mesh.Positions = rest;
            mesh.TextureCoordinates.Freeze();
            mesh.TriangleIndices.Freeze();
            Model = new GeometryModel3D(mesh, material);
        }

        internal bool Contains(RayMeshGeometry3DHitTestResult hit)
        {
            if (hit.ModelHit != Model) return false;
            var uv = mesh.TextureCoordinates;
            Point a = uv[hit.VertexIndex1];
            Point p = a + (uv[hit.VertexIndex2] - a) * hit.VertexWeight2
                + (uv[hit.VertexIndex3] - a) * hit.VertexWeight3;
            return outline.FillContains(new Point(bounds.X + bounds.Width * p.X, bounds.Y + bounds.Height * p.Y));
        }

        internal void Bend(double shift, double drop = .24)
        {
            if (Math.Abs(shift) < .02)
            {
                mesh.Positions = rest;
                return;
            }
            var points = new Point3DCollection(rest.Count);
            for (int i = 0; i < rest.Count; i++)
            {
                var p = rest[i];
                double bend = shift * weights[i];
                points.Add(new Point3D(p.X + bend, p.Y - drop * bend, p.Z));
            }
            points.Freeze();
            mesh.Positions = points;
        }
    }

    private double drawnSwing;
    private void UpdateSwing(Motion pose, double time)
    {
        double dt = time - lastTime;
        if (lastTime < 0 || dt < 0 || dt > .35) swing = velocity = 0;
        else if (dt > 0)
        {
            double age = pose.PetStartAge(time);
            double target = Naidan.Limit(.44 * pose.GrabSwing, -8, 8);
            if (age >= 0 && age < .6) target += 5 * Math.Sin(age * Math.PI / .3);
            if (Outfit == EggOutfit.Bow) target += 6 * pose.GrabLanding;
            if (Outfit == EggOutfit.Nightcap) target += 4 * pose.Sleep + 3 * pose.Yawn;
            double offset = swing - target, decay = Math.Exp(-8 * dt);
            double c = Math.Cos(13 * dt), s = Math.Sin(13 * dt);
            swing = target + decay * (offset * c + (velocity + 8 * offset) * s / 13);
            velocity = decay * (velocity * c - (8 * velocity + 233 * offset) * s / 13);
        }
        lastTime = time;
        double sample = Math.Abs(swing) < .04 ? 0 : swing;
        if (Math.Abs(sample - drawnSwing) < .06 && (sample != 0 || drawnSwing == 0)) return;
        drawnSwing = sample;
        hat.Bend(sample, Outfit == EggOutfit.Bow ? 1 : Outfit == EggOutfit.Nightcap ? 1.35 : .24);
        if (tail != null) tail.Bend(swing);
    }

    private bool tucked;
    internal void Paint(DrawingContext dc, Motion pose, double time, Matrix3D bodyTurn, bool working)
    {
        if (tail != null && tucked != working)
        {
            // Tuck the loose end under the collar to clear the right hand and the top row.
            tucked = working;
            var fold = Matrix3D.Identity;
            if (working)
            {
                fold.ScaleAt(new Vector3D(1, .74, 1), new Point3D(0, -5, 0));
                fold.Translate(new Vector3D(-7.5, 0, 0));
            }
            tail.Model.Transform = new MatrixTransform3D(fold);
        }
        UpdateSwing(pose, time);
        turn.Matrix = bodyTurn;
        var surface = viewport.Viewport;
        surface.Offset(0, -Naidan.TopClearance);
        dc.DrawRectangle(image, null, surface);
        if (Outfit != EggOutfit.Christmas) return;
        double age = pose.PetStartAge(time);
        if (age < 0 || age > 1.65) return;
        for (int i = 0; i < 3; i++)
        {
            double t = (age - i * .19) / 1.25;
            if (t <= 0 || t >= 1) continue;
            dc.PushOpacity(Math.Sin(t * Math.PI) * .92);
            dc.PushTransform(new TranslateTransform(130 + (i == 1 ? -82 : 73 + 8 * i) + Math.Sin(5 * t) * 5, 9 + 67 * t));
            dc.PushTransform(new RotateTransform(65 * t));
            for (int n = 0; n < 3; n++)
            {
                dc.DrawRoundedRectangle(Brushes.White, null, new Rect(-.75, -3.5, 1.5, 7), .7, .7);
                dc.PushTransform(new RotateTransform(60));
            }
            for (int n = 0; n < 6; n++) dc.Pop();
        }
    }

    internal bool Contains(Point local, bool headOnly)
    {
        local.Y += Naidan.TopClearance;
        bool found = false;
        VisualTreeHelper.HitTest(viewport, null, result =>
        {
            var hit = result as RayMeshGeometry3DHitTestResult;
            if (hit == null || !(hat.Contains(hit) || (!headOnly && collar != null && (collar.Contains(hit) || tail.Contains(hit)))))
                return HitTestResultBehavior.Continue;
            found = true;
            return HitTestResultBehavior.Stop;
        }, new PointHitTestParameters(local));
        return found;
    }

}


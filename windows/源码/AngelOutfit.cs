using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

internal sealed class AngelClothing
{
    private readonly Accessory left = new Accessory("angel-wing-left.png", new Rect(-60, -41, 66, 66 * 690 / 696d));
    private readonly Accessory right = new Accessory("angel-wing-right.png", new Rect(-6, -41, 66, 66 * 690 / 696d));
    private readonly Accessory halo = new Accessory("angel-halo.png", new Rect(-38, -14.45, 76, 76 * 356 / 936d));
    private const double ModelCenterY = 113;
    private double delight;

    internal void Position(Motion pose, double time, Matrix3D turn, Matrix body)
    {
        var xAxis = turn.Transform(new Vector3D(1, 0, 0));
        var yAxis = turn.Transform(new Vector3D(0, -1, 0));
        var plane = new Matrix(xAxis.X, -xAxis.Y, yAxis.X, -yAxis.Y, 0, 0);
        var bodySway = -.22 * pose.GrabSwing;
        double age = pose.PetStartAge(time);
        delight = age < 0 || age >= 1.15 ? 0 : Math.Sin(Math.PI * age / 1.15);
        double flex = 1.4 * Math.Sin(time * 2.6) * (1 - pose.Sleep) + 16 * pose.Sleep
            - 12 * delight * Math.Sin(2 * Math.PI * age / 1.15);
        left.Position(plane, Project(turn, new Point3D(-36, ModelCenterY - 92, -23)), bodySway - flex, body);
        right.Position(plane, Project(turn, new Point3D(36, ModelCenterY - 92, -23)), bodySway + flex, body);
        double floatY = 15 + 1.55 * Math.Sin(time * 2.1) - 4 * delight;
        halo.Position(plane, Project(turn, new Point3D(0, ModelCenterY - floatY, 12)), -.12 * pose.GrabSwing, body);
    }

    private static Point Project(Matrix3D turn, Point3D location)
    {
        var point = turn.Transform(location);
        return new Point(point.X, -point.Y);
    }

    internal void PaintWings(DrawingContext dc)
    {
        left.Paint(dc);
        right.Paint(dc);
    }

    internal void PaintHalo(DrawingContext dc)
    {
        halo.Paint(dc);
        if (delight <= 0) return;
        dc.PushOpacity(delight);
        halo.Paint(dc);
        dc.Pop();
    }
    internal bool Hit(Point point) { return halo.Hit(point) || left.Hit(point) || right.Hit(point); }
    internal bool HeadwearHit(Point point) { return halo.Hit(point); }
    internal Rect WingBounds { get { return Rect.Union(left.Bounds, right.Bounds); } }

    private sealed class Accessory
    {
        private readonly BitmapSource image;
        private readonly Rect bounds;
        private readonly byte[] hitPixel = new byte[4];
        private readonly MatrixTransform placement = new MatrixTransform();
        internal Rect Bounds { get { return placement.TransformBounds(bounds); } }

        internal Accessory(string file, Rect bounds)
        {
            this.bounds = bounds;
            image = new FormatConvertedBitmap(Artwork.Load(file), PixelFormats.Bgra32, null, 0);
        }

        internal void Position(Matrix plane, Point origin, double angle, Matrix body)
        {
            var matrix = Matrix.Identity;
            matrix.Rotate(angle);
            matrix.Append(plane);
            matrix.Translate(origin.X, origin.Y);
            var projected = matrix * body;
            var span = new MatrixTransform(projected).TransformBounds(bounds);
            double pivot = projected.OffsetX;
            double rightEdge = Naidan.SceneSize - 2;
            double fitLeft = (pivot - 2) / Math.Max(1, pivot - span.Left);
            double fitRight = (rightEdge - pivot) / Math.Max(1, span.Right - pivot);
            double fold = Math.Min(fitLeft, fitRight);
            // Tuck the outside wing at the limits of a wide drag, with its root still pinned to the body.
            if (fold < 1)
            {
                projected.ScaleAt(Math.Max(.10, fold), 1, pivot, projected.OffsetY);
                body.Invert();
                matrix = projected * body;
            }
            placement.Matrix = matrix;
        }

        internal void Paint(DrawingContext dc)
        {
            dc.PushTransform(placement);
            dc.DrawImage(image, bounds);
            dc.Pop();
        }

        internal bool Hit(Point point)
        {
            var inverse = placement.Matrix;
            inverse.Invert();
            point = inverse.Transform(point);
            if (!bounds.Contains(point)) return false;
            int x = Math.Min(image.PixelWidth - 1, (int)((point.X - bounds.X) * image.PixelWidth / bounds.Width));
            int y = Math.Min(image.PixelHeight - 1, (int)((point.Y - bounds.Y) * image.PixelHeight / bounds.Height));
            image.CopyPixels(new Int32Rect(x, y, 1, 1), hitPixel, 4, 0);
            return hitPixel[3] >= 48;
        }
    }
}

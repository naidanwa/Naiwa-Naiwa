using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Media.Imaging;

internal sealed class CharacterArt
{
    internal readonly string Id;
    internal readonly string Name;
    internal readonly BitmapSource Body;
    internal readonly BitmapSource Hand;
    internal readonly bool HasBlush = true;
    internal readonly bool UsesFrogLaughPalette;
    internal bool IsFrog { get { return Id == "frog"; } }
    // Preserve the saved role ID while updating the artwork and resting pose.
    internal bool IsLittleDumpling { get { return Id == "local:花花奶娃"; } }
    internal bool IsSmallFrog { get { return Id == "local:小奶蛙"; } }
    internal readonly BitmapSource Peace, Skip, Grabbed;
    private readonly string grabAtlas;
    // X/Y are normalized within the body; Z is the eye radius as a fraction of body width.
    internal readonly Point3D[] Eyes;

    private CharacterArt(string id, string name, string body, string hand, string eyes)
    {
        Id = id;
        Name = name;
        var originalBody = ReadImage(body);
        bool usesPetPalette = id == "standard" || IsFrog || IsSmallFrog;
        Body = usesPetPalette ? CharacterPalette.Tint(originalBody, IsFrog || IsSmallFrog, true, IsFrog) : originalBody;
        if (IsSmallFrog)
        {
            Body = CharacterPalette.SoftSmallFrogFeet(Body);
            var folder = Path.GetDirectoryName(body);
            Peace = CharacterPalette.SmallFrogIrises(CharacterPalette.Tint(ReadImage(Path.Combine(folder, "peace.png")), true, true),
                new Rect(32, 129, 66, 78), new Rect(155, 46, 74, 70));
            Skip = CharacterPalette.CleanSmallFrogEyeRims(
                CharacterPalette.Tint(ReadImage(Path.Combine(folder, "skip.png")), true, true),
                new Rect(111, 75, 56, 71), new Rect(266, 54, 66, 66));
            Grabbed = Skip;
            grabAtlas = Path.Combine(folder, "grab-turn.png");
        }
        else if (IsFrog) Hand = CharacterPalette.FrogPalm(ReadImage(hand));
        else Hand = usesPetPalette ? CharacterPalette.Tint(ReadImage(hand), false, true) : ReadImage(hand);
        var rows = File.ReadAllLines(eyes);
        if (rows.Length != 2) throw new FormatException("Expected two eye positions.");
        Eyes = Array.ConvertAll(rows, row =>
        {
            var values = row.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (values.Length != 3) throw new FormatException("Expected eye x, y and radius.");
            double x, y, radius;
            if (!double.TryParse(values[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                !double.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) ||
                !double.TryParse(values[2], NumberStyles.Float, CultureInfo.InvariantCulture, out radius) ||
                !(x > 0 && x < 1 && y > 0 && y < 1 && radius > 0 && radius < .2))
                throw new FormatException("Invalid normalized eye position.");
            return new Point3D(x, y, radius);
        });
        if (id == "standard") Body = CharacterPalette.GreenIrises(Body, Eyes);
    }

    // Only the active small frog needs the pickup animation. Its endpoints use Body and Skip.
    internal BitmapSource[] LoadGrabFrames()
    {
        if (!File.Exists(grabAtlas)) return null;
        const int columns = 4, frameWidth = 432, frameHeight = 404;
        BitmapSource atlas;
        try { atlas = ReadImage(grabAtlas); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (NotSupportedException) { return null; }
        catch (FormatException) { return null; }
        if (atlas.PixelWidth != columns * frameWidth || atlas.PixelHeight != 3 * frameHeight) return null;
        var tinted = CharacterPalette.Tint(atlas, true, true);
        var frames = new BitmapSource[columns * 3];
        for (int i = 1; i < frames.Length - 1; i++)
        {
            var bounds = new Int32Rect(i % columns * frameWidth,
                i / columns * frameHeight, frameWidth, frameHeight);
            var frame = new CroppedBitmap(tinted, bounds);
            double phase = i / (double)(frames.Length - 1);
            frames[i] = CharacterPalette.CleanSmallFrogEyeRims(frame,
                new Rect(132 + 6 * phase, 53 + 7.2 * phase, 46 - 4.4 * phase, 53),
                new Rect(254 - 6.2 * phase, 54 - 11 * phase, 48, 52));
        }
        return frames;
    }

    private readonly Dictionary<Color, CharacterArt> macaronBodies = new Dictionary<Color, CharacterArt>();

    internal CharacterArt WithMacaron(Color color)
    {
        CharacterArt body;
        if (!macaronBodies.TryGetValue(color, out body))
            macaronBodies[color] = body = new CharacterArt(this, CharacterPalette.MacaronBody(Body, color, Eyes));
        return body;
    }

    internal CharacterArt WithFrogLaughPalette()
    {
        return new CharacterArt(this, CharacterPalette.FrogLaughPaletteBitmap(Body, Eyes), true);
    }

    private CharacterArt(CharacterArt original, BitmapSource body, bool shiftLaugh = false)
    {
        Id = original.Id;
        Name = original.Name;
        Body = body;
        Hand = original.Hand; // FrogPalm already maps the raw hand, including its olive shadows.
        Eyes = original.Eyes;
        HasBlush = shiftLaugh && original.HasBlush;
        UsesFrogLaughPalette = shiftLaugh;
    }

    internal static CharacterArt[] LoadRoles()
    {
        var assets = Path.Combine(Naidan.Home, "素材");
        var roles = new List<CharacterArt>
        {
            new CharacterArt("standard", "奶蛋", Path.Combine(assets, "body-standard.png"),
                Path.Combine(assets, "hand-standard-four.png"), Path.Combine(assets, "eyes-standard.txt")),
            new CharacterArt("frog", "奶蛙", Path.Combine(assets, "frog-upper-arms.png"),
                Path.Combine(assets, "frog-hand.png"), Path.Combine(assets, "eyes-frog-upper-arms.txt")).WithFrogLaughPalette()
        };
        var directory = Path.Combine(Naidan.Home, "角色");
        if (!Directory.Exists(directory)) return roles.ToArray();
        var folders = Directory.GetDirectories(directory);
        Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
        foreach (var folder in folders)
        {
            var name = Path.GetFileName(folder);
            try
            {
                roles.Add(new CharacterArt("local:" + name, name, Path.Combine(folder, "body.png"),
                    Path.Combine(folder, "hand.png"), Path.Combine(folder, "eyes.txt")));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (FormatException) { }
            catch (NotSupportedException) { }
        }
        return roles.ToArray();
    }

    internal static BitmapImage ReadImage(string file, int decodeWidth = 0)
    {
        using (var input = File.OpenRead(file))
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.DecodePixelWidth = decodeWidth;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = input;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
    }
}

internal static class CharacterPalette
{
    // Shared role midtones, also used by the keyboard and mouse bubbles.
    internal static readonly Color PaleBase = Color.FromRgb(245, 228, 136);
    internal static readonly Color FrogBase = Color.FromRgb(239, 211, 89);

    // Reference body midtone #F5E488: pale yellow highlights, warm gold shadows.
    private static double Tone(double red, double midtone, double shadow, double highlight)
    {
        return red * midtone / PaleBase.R - shadow * Naidan.Ease((PaleBase.R - red) / 29)
            + highlight * Naidan.Ease((red - PaleBase.R) / 10);
    }

    // Frog reference: gold shadow #D59B3C, midtone #EFD359, and lit forehead #FAEC73.
    private static double FrogTone(double red, double shadow, double middle, double light)
    {
        return red <= FrogBase.R ? middle + (middle - shadow) * (red - FrogBase.R) / 26
            : middle + (light - middle) * (red - FrogBase.R) / 11;
    }

    internal static BitmapSource Tint(BitmapSource source, bool preserveCream, bool frog = false, bool preserveLegs = false)
    {
        int stride = source.PixelWidth * 4;
        var pixels = new byte[stride * source.PixelHeight];
        new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, stride, 0);
        var painted = preserveLegs ? (byte[])pixels.Clone() : null;
        TintPixels(pixels, preserveCream, frog);
        if (preserveLegs)
        {
            int start = (int)(source.PixelHeight * .60);
            PreserveFrogShading(pixels, painted, stride,
                new System.Windows.Int32Rect(0, start, source.PixelWidth, source.PixelHeight - start));
        }
        var result = BitmapSource.Create(source.PixelWidth, source.PixelHeight, source.DpiX, source.DpiY,
            PixelFormats.Bgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }

    // Only the small frog's lower-body shading is cooled; the face and silhouette are untouched.
    internal static BitmapSource SoftSmallFrogFeet(BitmapSource source)
    {
        int width = source.PixelWidth, height = source.PixelHeight, stride = width * 4;
        var pixels = new byte[stride * height];
        new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, stride, 0);
        int start = (int)(height * .795);
        for (int y = start; y < height; y++)
        {
            double lowerBody = Naidan.Ease((y - start) / (height * .095));
            for (int x = 0; x < width; x++)
            {
                int i = y * stride + x * 4;
                if (pixels[i + 3] == 0) continue;
                double r = pixels[i + 2], g = pixels[i + 1], b = pixels[i];
                double skin = lowerBody * Naidan.Ease((r - 113) / 67)
                    * Naidan.Ease((r - b - 45) / 31);
                if (skin <= 0) continue;
                pixels[i + 1] = Channel(g + skin * Naidan.Limit(.925 * r - 12 - g, 0, 23));
                pixels[i] = Channel(b + skin * Naidan.Limit(.60 * r - 37 - b, 0, 20));
            }
        }
        MergeSmallFrogLegShading(pixels, width, height);
        var image = BitmapSource.Create(width, height, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, pixels, stride);
        image.Freeze();
        return image;
    }

    private static void MergeSmallFrogLegShading(byte[] pixels, int width, int height)
    {
        int top = (int)(height * .745);
        int stride = width * 4;
        var smoothed = new float[(height - top) * stride];
        const int reach = 16;
        var kernel = new double[reach + 1];
        for (int i = 0; i <= reach; i++) kernel[i] = Math.Exp(-(i * i) / 124.0);

        // Ignore transparent neighbours: the feet meet the belly, not the background between them.
        for (int y = top; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            double sum = 0, blue = 0, green = 0, red = 0;
            for (int dx = Math.Max(-reach, -x); dx <= Math.Min(reach, width - 1 - x); dx++)
            {
                int s = y * stride + (x + dx) * 4;
                double w = kernel[Math.Abs(dx)] * Naidan.Ease((pixels[s + 3] - 30) / 200.0);
                sum += w; blue += pixels[s] * w; green += pixels[s + 1] * w; red += pixels[s + 2] * w;
            }
            if (sum < .001) continue;
            int j = (y - top) * stride + x * 4;
            smoothed[j] = (float)(blue / sum);
            smoothed[j + 1] = (float)(green / sum);
            smoothed[j + 2] = (float)(red / sum);
            smoothed[j + 3] = (float)sum;
        }
        for (int y = top; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int p = y * stride + x * 4;
            if (pixels[p + 3] == 0) continue;
            double f = y / (double)height;
            double xNorm = x / (double)width;
            double lowerBelly = Naidan.Ease((f - .755) / .127);
            double nearRoot = 1 - .66 * Naidan.Ease((f - .917) / .071);
            double sides = Naidan.Ease((xNorm - .115) / .095) * Naidan.Ease((.885 - xNorm) / .095);
            double weight = lowerBelly * nearRoot * sides;
            if (weight < .001) continue;
            double sum = 0, r = 0, g = 0, b = 0;
            for (int dy = Math.Max(-reach, top - y); dy <= Math.Min(reach, height - 1 - y); dy++)
            {
                int s = (y + dy - top) * stride + x * 4;
                double w = kernel[Math.Abs(dy)] * smoothed[s + 3];
                sum += w; b += smoothed[s] * w; g += smoothed[s + 1] * w; r += smoothed[s + 2] * w;
            }
            if (sum < .001) continue;
            r /= sum; g /= sum; b /= sum;
            // Let the seam retain a soft natural shadow, but suppress the isolated dark orange rim.
            double r0 = pixels[p + 2], g0 = pixels[p + 1], b0 = pixels[p];
            double mix = weight * .80;
            double rr = r0 + (r - r0) * mix;
            double gg = g0 + (g - g0) * weight * .96;
            double bb = b0 + (b - b0) * weight * .96;
            bb += weight * Naidan.Limit(.55 * rr - 27 - bb, 0, 8);
            pixels[p] = Channel(bb);
            pixels[p + 1] = Channel(gg);
            pixels[p + 2] = Channel(rr);
        }
    }


    internal static BitmapSource SmallFrogIrises(BitmapSource source, Rect left, Rect right)
    {
        int width = source.PixelWidth, height = source.PixelHeight, stride = width * 4;
        var pixels = new byte[stride * height];
        new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, stride, 0);
        foreach (var eye in new[] { left, right })
        for (int y = (int)eye.Top; y < Math.Min(height, eye.Bottom); y++)
        for (int x = (int)eye.Left; x < Math.Min(width, eye.Right); x++)
        {
            double dx = 2 * (x - eye.Left) / eye.Width - 1;
            double dy = 2 * (y - eye.Top) / eye.Height - 1;
            int p = y * stride + x * 4;
            if (pixels[p + 3] == 0) continue;
            int red = pixels[p + 2], green = pixels[p + 1], blue = pixels[p];
            // Keep the adjustment inside the iris and off the neutral pupil and reflections.
            double iris = (1 - Naidan.Ease((dx * dx + dy * dy - .76) / .25))
                * Naidan.Ease((green - 62d) / 56) * Naidan.Ease((green - blue - 18d) / 24)
                * (1 - Naidan.Ease((red - green - 9d) / 12));
            pixels[p + 2] = Channel(red + 14 * iris);
            pixels[p + 1] = Channel(green + 17 * iris);
            pixels[p] = Channel(blue + 24 * iris);
        }
        var result = BitmapSource.Create(width, height, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }

    internal static BitmapSource CleanSmallFrogEyeRims(BitmapSource source, Rect left, Rect right)
    {
        int width = source.PixelWidth, height = source.PixelHeight, stride = width * 4;
        var pixels = new byte[height * stride];
        new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, stride, 0);
        var clean = (byte[])pixels.Clone();
        foreach (var eye in new[] { left, right })
        {
            double rx = eye.Width / 2, ry = eye.Height / 2, cx = eye.X + rx, cy = eye.Y + ry;
            var rim = new Point[24];
            var offsets = new int[rim.Length];
            for (int i = 0; i < rim.Length; i++)
            {
                double angle = i * 2 * Math.PI / rim.Length;
                rim[i] = new Point(cx + 1.66 * rx * Math.Cos(angle), cy + 1.66 * ry * Math.Sin(angle));
                offsets[i] = (int)Math.Round(rim[i].Y) * stride + 4 * (int)Math.Round(rim[i].X);
            }

            for (int y = (int)(cy - 1.62 * ry); y <= cy + 1.62 * ry; y++)
            for (int x = (int)(cx - 1.62 * rx); x <= cx + 1.62 * rx; x++)
            {
                double u = (x - cx) / rx, v = (y - cy) / ry, distance = Math.Sqrt(u * u + v * v);
                int p = y * stride + x * 4;
                double mix = Naidan.Ease((distance - .68) / .15) * (1 - Naidan.Ease((distance - 1.36) / .26));
                if (mix <= 0 || pixels[p + 3] < 232 || (distance < .80 && pixels[p + 1] < 88)) continue;

                // The original pupil and its glint sit inside a single softly shaded iris rim.
                double shade = Naidan.Ease((distance - .73) / .27);
                double light = 6 * Naidan.Limit(-v, -1, 1);
                double red = 245 - 84 * shade + light, green = 245 - 85 * shade + light, blue = 181 - 87 * shade + light;
                double skin = Naidan.Ease((distance - .955) / .12);
                if (skin > 0)
                {
                    double sr = 0, sg = 0, sb = 0, total = 0;
                    for (int i = 0; i < rim.Length; i++)
                    {
                        int sample = offsets[i];
                        if (pixels[sample + 3] < 232 || pixels[sample + 2] < 208) continue;
                        double d = 4 + (rim[i] - new Point(x, y)).LengthSquared;
                        double weight = 1 / (d * d);
                        sr += pixels[sample + 2] * weight;
                        sg += pixels[sample + 1] * weight;
                        sb += pixels[sample] * weight;
                        total += weight;
                    }
                    if (total <= 0) continue;
                    red += (sr / total - red) * skin;
                    green += (sg / total - green) * skin;
                    blue += (sb / total - blue) * skin;
                }
                clean[p] = Channel(pixels[p] + (blue - pixels[p]) * mix);
                clean[p + 1] = Channel(pixels[p + 1] + (green - pixels[p + 1]) * mix);
                clean[p + 2] = Channel(pixels[p + 2] + (red - pixels[p + 2]) * mix);
            }
        }
        var result = BitmapSource.Create(width, height, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, clean, stride);
        result.Freeze();
        return result;
    }

    internal static BitmapSource GreenIrises(BitmapSource source, Point3D[] eyes)
    {
        int width = source.PixelWidth, height = source.PixelHeight, stride = width * 4;
        var pixels = new byte[stride * height];
        new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, stride, 0);
        foreach (var eye in eyes)
        {
            double cx = eye.X * width, cy = eye.Y * height, radius = eye.Z * width;
            int reach = (int)Math.Ceiling(radius * 1.08);
            for (int y = (int)cy - reach; y <= cy + reach; y++)
            for (int x = (int)cx - reach; x <= cx + reach; x++)
            {
                int p = y * stride + x * 4;
                double dx = x - cx, dy = y - cy;
                double distance = Math.Sqrt(dx * dx + dy * dy) / radius;
                double ring = Naidan.Ease((distance - .58) / .10) * (1 - Naidan.Ease((distance - .97) / .11));
                int blue = pixels[p], green = pixels[p + 1], red = pixels[p + 2];
                // Match the frog's yellow-green iris while preserving the brown pupil and its reflections.
                double olive = Naidan.Ease((green - 80) / 36) * (1 - Naidan.Ease((red - green - 16) / 30))
                    * (1 - Naidan.Ease((blue - 127) / 26));
                double tone = ring * olive;
                pixels[p] = Channel(blue - 28 * tone);
                pixels[p + 1] = Channel(green + 27 * tone);
                pixels[p + 2] = Channel(red - 12 * tone);
            }
        }
        var result = BitmapSource.Create(width, height, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }

    internal static void TintPixels(byte[] pixels, bool preserveCream, bool frog = false)
    {
        double threshold = preserveCream ? 82 : 48;
        for (int p = 0; p < pixels.Length; p += 4)
        {
            int red = pixels[p + 2], green = pixels[p + 1], blue = pixels[p];
            int chroma = red - blue;
            if (pixels[p + 3] == 0 || red < 125 || chroma <= threshold || green <= blue || green > red) continue;
            // Limit the grade to yellow areas, leaving eyes, mouth, blush and cream ungraded.
            double hue = (green - blue) / (double)chroma;
            double weight = .86 * Naidan.Ease((hue - .46) / .18) * Naidan.Ease((chroma - threshold) / 28)
                * Naidan.Ease((red - 125) / 65);
            pixels[p + 1] = Channel(green + weight * ((frog ? FrogTone(red, 155, FrogBase.G, 236) : Tone(red, PaleBase.G, 19, 8)) - green));
            pixels[p] = Channel(blue + weight * ((frog ? FrogTone(red, 60, FrogBase.B, 115) : Tone(red, PaleBase.B, 14, 11)) - blue));
        }
    }

    internal static void PreserveFrogShading(byte[] graded, byte[] source, int stride, System.Windows.Int32Rect band)
    {
        // Keep the original warm-to-olive falloff on wrists and legs where the yellow grade creates ridges.
        double feather = band.Height * .17;
        for (int y = band.Y; y < band.Y + band.Height; y++)
        {
            double vertical = Naidan.Ease((y - band.Y) / feather)
                * Naidan.Ease((band.Y + band.Height - y) / feather);
            for (int x = band.X; x < band.X + band.Width; x++)
            {
                int p = y * stride + x * 4;
                if (source[p + 3] == 0) continue;
                double warm = 1 - Naidan.Ease((source[p] - 80d) / 30);
                double horizontal = Naidan.Ease((x - band.X) / feather)
                    * Naidan.Ease((band.X + band.Width - x) / feather);
                double mix = vertical * horizontal * warm;
                double tone = Naidan.Limit((source[p + 2] - 120d) / 115, 0, 1);
                graded[p] = Channel(graded[p] + (source[p] - 5 * tone - graded[p]) * mix);
                graded[p + 1] = Channel(graded[p + 1] + (source[p + 1] + 4 * tone - graded[p + 1]) * mix);
                graded[p + 2] = Channel(graded[p + 2] + (source[p + 2] - graded[p + 2]) * mix);
            }
        }
    }

    private static readonly Color TaroBase = Color.FromRgb(211, 197, 234);

    internal static Color? MacaronColor(EggColor color)
    {
        switch (color)
        {
            case EggColor.Sky: return Color.FromRgb(183, 224, 255);
            case EggColor.Mint: return Color.FromRgb(207, 234, 220);
            case EggColor.Strawberry: return Color.FromRgb(254, 222, 225);
            case EggColor.Taro: return TaroBase;
            default: return null;
        }
    }

    internal static Color MacaronShade(Color original, Color color)
    {
        byte r, g, b;
        MacaronRgb(original.R, original.G, original.B, color, out r, out g, out b);
        return Color.FromArgb(original.A, r, g, b);
    }

    // The body texture already contains sRGB bytes. Avoid two WPF scRGB conversions per pixel.
    private static void MacaronRgb(int r, int g, int b, Color color, out byte red, out byte green, out byte blue)
    {
        double shade = .23 * (r - FrogBase.R) + .69 * (g - FrogBase.G) + .08 * (b - FrogBase.B);
        // Blend pale highlights toward white without clipping individual channels.
        if (shade > 0 && color != TaroBase)
        {
            double light = shade / 78;
            red = Channel(color.R + (255 - color.R) * light);
            green = Channel(color.G + (255 - color.G) * light);
            blue = Channel(color.B + (255 - color.B) * light);
            return;
        }
        red = Channel(color.R + .74 * shade);
        green = Channel(color.G + .86 * shade);
        blue = Channel(color.B + .78 * shade);
    }

    internal static BitmapSource MacaronBody(BitmapSource source, Color color, Point3D[] eyes)
    {
        int stride = 4 * source.PixelWidth;
        var pixels = new byte[stride * source.PixelHeight];
        new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, stride, 0);
        var cleanShell = (byte[])pixels.Clone();
        for (int p = 0; p < pixels.Length; p += 4)
        {
            int r = pixels[p + 2], g = pixels[p + 1], b = pixels[p];
            int chroma = r - b;
            if (pixels[p + 3] == 0 || r < 110 || chroma < 23 || g > r || g <= b) continue;
            double hue = (g - b) / (double)chroma;
            // Grade the yellow shell without changing the eyes or the inside of the mouth.
            double weight = Naidan.Ease((hue - .46) / .19) * Naidan.Ease((chroma - 23d) / 34)
                * Naidan.Ease((r - 110d) / 56);
            // The base shadow is amber, outside the yellow range used around the face.
            if (p > pixels.Length * .90) weight = 1;
            // The original lip shading crosses from yellow to orange. Fade by redness
            // around the smile so the tint follows both lips up to the dark mouth line.
            int x = (p % stride) / 4, y = p / stride;
            bool lips = x >= 239 && x < 374 && y >= 216 && y < 265;
            if (lips) weight = Naidan.Ease((124d - (r - g)) / 38) * Naidan.Ease((g - 72d) / 52);
            if (weight <= 0) continue;
            byte red, green, blue;
            MacaronRgb(r, g, b, color, out red, out green, out blue);
            if (lips)
            {
                double rose = .36 * Naidan.Ease((r - g - 34d) / 58);
                red = Channel(red + rose * (255 - red));
                green = Channel(green + rose * (158 - green));
                blue = Channel(blue + rose * (169 - blue));
            }
            pixels[p + 2] = Channel(r + weight * (red - r));
            pixels[p + 1] = Channel(g + weight * (green - g));
            pixels[p] = Channel(b + weight * (blue - b));
        }
        for (int p = (int)(source.PixelHeight * .258) * stride;
            p < (int)Math.Ceiling(source.PixelHeight * .438) * stride; p += 4)
        {
            if (pixels[p + 3] == 0) continue;
            int x = (p % stride) / 4, y = p / stride;
            double u = x / (double)source.PixelWidth, v = y / (double)source.PixelHeight;
            double dx = (u - (u < .5 ? .256 : .746)) / .137, dy = (v - .348) / .09;
            double cheek = 1 - Naidan.Ease((Math.Sqrt(dx * dx + dy * dy) - .53) / .47);
            if (cheek > 0)
            {
                var eye = eyes[u < .5 ? 0 : 1];
                double ex = (u - eye.X) / eye.Z;
                double ey = (v - eye.Y) * source.PixelHeight / (eye.Z * source.PixelWidth);
                cheek *= Naidan.Ease((Math.Sqrt(ex * ex + ey * ey) - 1.12) / .26);
                // Fill the painted blush with clean shell tone from just below it.
                int clean = (int)(source.PixelHeight * .448) * stride + x * 4;
                byte red, green, blue;
                MacaronRgb(cleanShell[clean + 2], cleanShell[clean + 1], cleanShell[clean], color, out red, out green, out blue);
                pixels[p + 2] = Channel(pixels[p + 2] + cheek * (red - pixels[p + 2]));
                pixels[p + 1] = Channel(pixels[p + 1] + cheek * (green - pixels[p + 1]));
                pixels[p] = Channel(pixels[p] + cheek * (blue - pixels[p]));
            }
        }
        var body = BitmapSource.Create(source.PixelWidth, source.PixelHeight, source.DpiX, source.DpiY,
            PixelFormats.Bgra32, null, pixels, stride);
        body.Freeze();
        return body;
    }

    internal static Color Skin(Color original, bool frog = false)
    {
        return Color.FromArgb(original.A, original.R,
            Channel(original.G + .86 * ((frog ? FrogTone(original.R, 155, FrogBase.G, 236) : Tone(original.R, PaleBase.G, 19, 8)) - original.G)),
            Channel(original.B + .86 * ((frog ? FrogTone(original.R, 60, FrogBase.B, 115) : Tone(original.R, PaleBase.B, 14, 11)) - original.B)));
    }

    // Conditional skin midtones sampled from the actual packed double-click laugh, not a flat fill.
    private static readonly double[] LaughRed = { 175, 198, 212, 224, 234, 242, 247, 252, 255 };
    private static readonly double[] LaughGreenDelta = { 0, 7, 17, 19, 8, 1, -4, -3, 0 };
    private static readonly double[] LaughBlueDelta = { 0, 5, 12, 14, 11, 9, 4, 2, 0 };
    internal static Color FrogLaughSkin(Color original)
    {
        int r = original.R, g = original.G, b = original.B;
        if (original.A == 0 || r <= 175 || r <= g || r - b <= 72 || g - b <= 35) return original;
        double weight = Naidan.Ease((r - b - 72) / 24d) * Naidan.Ease((g - b - 35) / 27d)
            * Naidan.Ease((r - g - 4) / 9d);
        weight *= 1 - Naidan.Ease((b - 101) / 14d) * Naidan.Ease((120 - (r - b)) / 13d);
        int hi = 1;
        while (hi < LaughRed.Length - 1 && r > LaughRed[hi]) hi++;
        double fit = (r - LaughRed[hi - 1]) / (LaughRed[hi] - LaughRed[hi - 1]);
        double dg = LaughGreenDelta[hi - 1] + (LaughGreenDelta[hi] - LaughGreenDelta[hi - 1]) * fit;
        double db = LaughBlueDelta[hi - 1] + (LaughBlueDelta[hi] - LaughBlueDelta[hi - 1]) * fit;
        return Color.FromArgb(original.A, original.R, Channel(g + weight * dg), Channel(b + weight * db));
    }

    // The general body grade extrapolates the yellow ramp into the darker finger
    // roots. Start from the original palm instead; this runs once at role load.
    internal static BitmapSource FrogPalm(BitmapSource source)
    {
        int width = source.PixelWidth, height = source.PixelHeight, stride = width * 4;
        var pixels = new byte[stride * height];
        new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, stride, 0);
        GradeFrogPalm(pixels, width, height);
        var result = BitmapSource.Create(width, height, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }

    internal static void GradeFrogPalm(byte[] pixels, int width, int height)
    {
        for (int y = 0; y < height; y++)
        {
            double v = (y + .5) / height;
            // The wrist is at .988 - .775 of palm height. Carry the forearm's
            // cross-light through this overlap, then fade into the painted palm.
            double wrist = .84 * (1 - Naidan.Ease((v - .215) / .23));
            // Round the RGB shoulders of the existing .68-high shadow wash
            // without changing its opacity, silhouette, or feathering.
            double heel = Math.Max(0, 1 - Math.Abs(v - .36 * .68) / .08);
            double pad = Math.Max(0, 1 - Math.Abs(v - .64 * .68) / .06);
            heel *= heel;
            pad *= pad;
            for (int x = 0; x < width; x++)
            {
                int p = (y * width + x) * 4;
                if (pixels[p + 3] == 0 || pixels[p + 2] <= 125) continue;
                double r = pixels[p + 2], light = Naidan.Ease((r - 125) / 115);
                double g = pixels[p + 1] + 16 * light, b = pixels[p] + 38 * light;
                double u = (x + .5) / width;
                double across = Naidan.Ease((u - .315) / .345) - .30 * Naidan.Ease((u - .67) / .20);
                double mix = wrist * light;
                pixels[p + 2] = Channel(r + mix * (206 + 38 * across - r) + light * (-5.5 * heel + .85 * pad));
                pixels[p + 1] = Channel(g + mix * (156 + 63 * across - g) + light * (-4.8 * heel + .60 * pad));
                pixels[p] = Channel(b + mix * (62 + 39 * across - b) + light * (-2.3 * heel + .25 * pad));
            }
        }
    }

    internal static BitmapSource FrogLaughPaletteBitmap(BitmapSource source, Point3D[] eyes)
    {
        int width = source.PixelWidth, height = source.PixelHeight, stride = width * 4;
        var pixels = new byte[stride * height];
        new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, stride, 0);
        ApplyFrogLaughPalette(pixels, width, height, eyes);
        var result = BitmapSource.Create(width, height, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }

    // Only straight BGRA buffers owned by the frog renderer reach this method.
    internal static void ApplyFrogLaughPalette(byte[] pixels, int width, int height, Point3D[] eyes = null)
    {
        int stride = width * 4;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int p = y * stride + x * 4;
            if (pixels[p + 3] == 0 || pixels[p + 2] - pixels[p] <= 72) continue;
            // Keep the eye ring, pupil and their native antialiasing unchanged.
            bool eyePixel = false;
            if (eyes != null)
            {
                foreach (var eye in eyes)
                {
                    double ex = x - eye.X * width, ey = y - eye.Y * height;
                    double radius = eye.Z * width * 1.20;
                    if (ex * ex + ey * ey <= radius * radius) { eyePixel = true; break; }
                }
            }
            if (eyePixel) continue;
            var color = FrogLaughSkin(Color.FromArgb(pixels[p + 3], pixels[p + 2], pixels[p + 1], pixels[p]));
            pixels[p] = color.B;
            pixels[p + 1] = color.G;
        }
    }

    private static byte Channel(double value)
    {
        return (byte)Math.Round(Naidan.Limit(value, 0, 255));
    }
}

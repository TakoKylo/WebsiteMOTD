using System.Numerics;
using SkiaSharp;

/// <summary>
/// A film poster in the making: a canvas in poster units (560 x 830), the photos of its characters (characters/*.png, taken
/// by the studio in the game itself) and the camera they were taken with, so that what is painted stands on the same ice.
/// </summary>
sealed class Stage : IDisposable
{
    public const float W = 560f, H = 830f;
    public readonly SKCanvas C;
    readonly SKSurface surface;
    readonly int wide, high;
    readonly Dictionary<string, SKImage> photos = new();
    Vector3 eye, right, up, ahead; float tan = 0.4f;

    public static string Photos => Path.Combine(Program.Home, "characters");

    /// <summary>How many units it is wide and high. A poster unless told otherwise.</summary>
    public readonly float Across, Tall;

    public Stage(int w, int h, float across = W, float tall = H)
    {
        wide = w; high = h; Across = across; Tall = tall; surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul)); C = surface.Canvas; C.Scale(w / across, h / tall); C.Clear(SKColors.Black);
    }

    public void Dispose() { foreach (var p in photos.Values) p.Dispose(); surface.Dispose(); }

    /// <summary>Hands it over.</summary>
    public void Give(SKCanvas to, float w, float h) { using var image = surface.Snapshot(); to.DrawImage(image, SKRect.Create(0, 0, w, h), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)); }

    // ---- the camera ----

    public Stage Camera(string photo)
    {
        var n = File.ReadAllText(Path.Combine(Photos, photo + ".cam")).Split(' ').Select(float.Parse).ToArray();
        eye = new Vector3(n[2], n[3], n[4]); ahead = Vector3.Normalize(new Vector3(n[5], n[6], n[7]) - eye); tan = MathF.Tan(n[8] * MathF.PI / 360f);
        // Unity's axes: to the right is up x ahead
        var r = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, ahead)); var u = Vector3.Cross(ahead, r); float a = n[9] * MathF.PI / 180f; right = r * MathF.Cos(a) + u * MathF.Sin(a); up = u * MathF.Cos(a) - r * MathF.Sin(a); return this;
    }
    Vector3 Seen(Vector3 p) { p -= eye; return new Vector3(Vector3.Dot(p, right), Vector3.Dot(p, up), Vector3.Dot(p, ahead)); }
    /// <summary>Where a place of the set is on the poster.</summary>
    public SKPoint At(float x, float y, float z) { var c = Seen(new Vector3(x, y, z)); float k = 1f / (c.Z * tan); return new SKPoint(W / 2f + c.X * k * H / 2f, H / 2f - c.Y * k * H / 2f); }
    /// <summary>How many units one metre is there.</summary>
    public float Metre(float x, float y, float z) => H / 2f / (Seen(new Vector3(x, y, z)).Z * tan);
    public float Horizon => At(eye.X + ahead.X * 9999f, eye.Y, eye.Z + ahead.Z * 9999f).Y;

    /// <summary>To paint on a flat surface of the set in metres: from a place, along two directions.</summary>
    public SKMatrix On(Vector3 from, Vector3 along, Vector3 across)
    {
        Vector3 o = Seen(from), a = Seen(from + along) - o, b = Seen(from + across) - o; float k = H / 2f / tan;
        return new SKMatrix(W / 2f * a.Z + k * a.X, W / 2f * b.Z + k * b.X, W / 2f * o.Z + k * o.X, H / 2f * a.Z - k * a.Y, H / 2f * b.Z - k * b.Y, H / 2f * o.Z - k * o.Y, a.Z, b.Z, o.Z);
    }
    /// <summary>The ice: x to the right, y is the set's z.</summary>
    public SKMatrix Ice => On(Vector3.Zero, Vector3.UnitX, Vector3.UnitZ);
    /// <summary>Paints on a surface; the clip keeps it in front of the camera.</summary>
    public void Paint(SKMatrix on, SKRect clip, Action paint) { C.Save(); C.Concat(on); C.ClipRect(clip, SKClipOperation.Intersect, true); paint(); C.Restore(); }

    // ---- photos ----

    SKImage Picture(string name) => photos.TryGetValue(name, out var p) ? p : photos[name] = SKImage.FromEncodedData(Path.Combine(Photos, name + ".png")) ?? throw new FileNotFoundException("no photo " + name);

    /// <summary>A layer of the set, where it was.</summary>
    public void Photo(string name, float alpha = 1f, SKColorFilter grade = null, SKBlendMode mode = SKBlendMode.SrcOver, float blur = 0f, float blurX = -1f, SKRect? at = null)
    {
        using var p = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255f * alpha + 0.5f)), ColorFilter = grade, BlendMode = mode, IsAntialias = true }; if (blur > 0f || blurX > 0f) p.ImageFilter = SKImageFilter.CreateBlur(blurX >= 0f ? blurX : blur, MathF.Max(0.01f, blur));
        C.DrawImage(Picture(name), at ?? SKRect.Create(0, 0, Across, Tall), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), p);
    }
    /// <summary>What has been painted.</summary>
    public SKImage Taken() => surface.Snapshot();
    public SKSize Size(string name) => new(Picture(name).Width, Picture(name).Height);

    readonly Dictionary<string, SKRect> bounds = new();
    /// <summary>Where in a photo there is anything, in its own pixels.</summary>
    public SKRect Bounds(string name)
    {
        if (bounds.TryGetValue(name, out var b)) return b; var image = Picture(name); using var map = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Alpha8, SKAlphaType.Premul)); image.ReadPixels(map.Info, map.GetPixels(), map.RowBytes, 0, 0); var a = map.GetPixelSpan(); int l = image.Width, t = image.Height, r = 0, d = 0;
        for (int y = 0; y < image.Height; y++) for (int x = 0; x < image.Width; x++) if (a[y * map.RowBytes + x] > 10) { l = Math.Min(l, x); r = Math.Max(r, x + 1); t = Math.Min(t, y); d = Math.Max(d, y + 1); }
        return bounds[name] = new SKRect(l, t, r, d);
    }
    /// <summary>Where a photo has to be so that what is in it stands there, so high.</summary>
    public SKRect Standing(string name, float x, float foot, float height) { var b = Bounds(name); var image = Picture(name); float k = height / b.Height; return SKRect.Create(x - b.MidX * k, foot - b.Bottom * k, image.Width * k, image.Height * k); }

    /// <summary>Everything that is painted meanwhile fades between two heights: there at one, gone at the other.</summary>
    public void Fading(float there, float gone, Action paint, float least = 0f, SKBlendMode mode = SKBlendMode.SrcOver)
    {
        using var how = new SKPaint { BlendMode = mode }; C.SaveLayer(how); paint(); using var g = SKShader.CreateLinearGradient(new SKPoint(0, there), new SKPoint(0, gone), [SKColors.Black, SKColors.Black.WithAlpha((byte)(least * 255f))], SKShaderTileMode.Clamp); using var p = new SKPaint { Shader = g, BlendMode = SKBlendMode.DstIn }; C.DrawRect(-50, -50, Across + 100, Tall + 100, p); C.Restore();
    }
    /// <summary>Only where a layer of the set is.</summary>
    public void Within(string photo, Action paint, SKBlendMode mode = SKBlendMode.SrcOver) { using var how = new SKPaint { BlendMode = mode }; C.SaveLayer(how); paint(); using var p = new SKPaint { BlendMode = SKBlendMode.DstIn }; C.DrawImage(Picture(photo), SKRect.Create(0, 0, Across, Tall), new SKSamplingOptions(SKFilterMode.Linear), p); C.Restore(); }

    /// <summary>Less or more colourful, tinted, darker, harder.</summary>
    public static SKColorFilter Grade(float colour = 1f, float r = 1f, float g = 1f, float b = 1f, float hard = 1f, float lift = 0f)
    {
        float s = 1f - colour, R = 0.30f * s, G = 0.59f * s, B = 0.11f * s, o = 0.5f - 0.5f * hard + lift; return SKColorFilter.CreateColorMatrix([(R + colour) * r * hard, G * r * hard, B * r * hard, 0, o, R * g * hard, (G + colour) * g * hard, B * g * hard, 0, o, R * b * hard, G * b * hard, (B + colour) * b * hard, 0, o, 0, 0, 0, 1, 0]);
    }
    /// <summary>By brightness from one colour to another.</summary>
    public static SKColorFilter Between(SKColor dark, SKColor light, float hard = 1f)
    {
        float o = 0.5f - 0.5f * hard; float[] Row(byte d, byte l) { float k = (l - d) / 255f * hard; return [0.30f * k, 0.59f * k, 0.11f * k, 0, d / 255f + (l - d) / 255f * o]; }
        return SKColorFilter.CreateColorMatrix([.. Row(dark.Red, light.Red), .. Row(dark.Green, light.Green), .. Row(dark.Blue, light.Blue), 0, 0, 0, 1, 0]);
    }
    public static SKColorFilter Curve(Func<float, float> f) { var t = new byte[256]; for (int i = 0; i < 256; i++) t[i] = (byte)(Math.Clamp(f(i / 255f), 0f, 1f) * 255f + 0.5f); var same = new byte[256]; for (int i = 0; i < 256; i++) same[i] = (byte)i; return SKColorFilter.CreateTable(same, t, t, t); }
    /// <summary>The same, but nothing quite reaches white.</summary>
    public static SKColorFilter Soft(SKColorFilter grade, float knee = 0.62f, float top = 0.84f) => SKColorFilter.CreateCompose(Curve(v => v < knee ? v : knee + (top - knee) * (1f - MathF.Exp(-(v - knee) / (top - knee)))), grade);

    // ---- air ----

    public void Sky(params (float at, SKColor color)[] steps) => Sky(0f, Tall, steps);
    public void Sky(float top, float bottom, params (float at, SKColor color)[] steps) { using var g = SKShader.CreateLinearGradient(new SKPoint(0, top), new SKPoint(0, bottom), steps.Select(s => s.color).ToArray(), steps.Select(s => s.at).ToArray(), SKShaderTileMode.Clamp); using var p = new SKPaint { Shader = g }; C.DrawRect(0, top, Across, bottom - top, p); }

    /// <summary>Uneven haze. It is thickest at one place and gone at the other.</summary>
    public void Mist(SKColor color, float strength, float wideness, float height, int seed, SKPoint thick, SKPoint gone, float holes = 0.42f, SKBlendMode mode = SKBlendMode.SrcOver, float k = 2.2f)
    {
        using var noise = SKShader.CreatePerlinNoiseFractalNoise(1f / wideness, 1f / height, 4, seed); using var alpha = SKColorFilter.CreateColorMatrix([0, 0, 0, 0, color.Red / 255f, 0, 0, 0, 0, color.Green / 255f, 0, 0, 0, 0, color.Blue / 255f, k * strength, 0, 0, 0, -holes * k * strength]);
        using var haze = noise.WithColorFilter(alpha); using var mask = SKShader.CreateLinearGradient(thick, gone, [SKColors.Black, SKColors.Black.WithAlpha(128), SKColors.Transparent], [0f, 0.45f, 1f], SKShaderTileMode.Clamp); using var both = SKShader.CreateCompose(haze, mask, SKBlendMode.DstIn); using var p = new SKPaint { Shader = both, BlendMode = mode }; C.DrawRect(0, 0, Across, Tall, p);
    }
    public void Glow(SKPoint at, float r, SKColor color, SKBlendMode mode = SKBlendMode.Screen, float flat = 1f)
    {
        C.Save(); C.Translate(at.X, at.Y); C.Scale(1f, flat); using var g = SKShader.CreateRadialGradient(new SKPoint(0, 0), r, [color, color.WithAlpha((byte)(color.Alpha * 0.55f)), color.WithAlpha((byte)(color.Alpha * 0.18f)), color.WithAlpha(0)], [0f, 0.22f, 0.55f, 1f], SKShaderTileMode.Clamp); using var p = new SKPaint { Shader = g, BlendMode = mode }; C.DrawCircle(0, 0, r, p); C.Restore();
    }
    /// <summary>Light in the air, from a to b, so wide here and there.</summary>
    public void Shaft(SKPoint a, float from, SKPoint b, float to, SKColor color, float blur = 6f, SKBlendMode mode = SKBlendMode.Screen)
    {
        var d = b - a; float l = MathF.Sqrt(d.X * d.X + d.Y * d.Y); var n = new SKPoint(-d.Y / l, d.X / l); using var path = new SKPath(); path.MoveTo(a.X + n.X * from, a.Y + n.Y * from); path.LineTo(b.X + n.X * to, b.Y + n.Y * to); path.LineTo(b.X - n.X * to, b.Y - n.Y * to); path.LineTo(a.X - n.X * from, a.Y - n.Y * from); path.Close();
        using var g = SKShader.CreateLinearGradient(a, b, [color, color.WithAlpha((byte)(color.Alpha * 0.45f)), color.WithAlpha(0)], [0f, 0.4f, 1f], SKShaderTileMode.Clamp); using var p = new SKPaint { Shader = g, BlendMode = mode, IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blur) }; C.DrawPath(path, p);
    }
    /// <summary>A lamp that shines into the lens.</summary>
    public void Flare(SKPoint at, float size, SKColor color, float streak = 1f)
    {
        Glow(at, size * 5f, color.WithAlpha((byte)(color.Alpha * 0.35f))); Glow(at, size * 2.2f, color.WithAlpha((byte)(color.Alpha * 0.8f))); Glow(at, size, SKColors.White.WithAlpha(color.Alpha)); Glow(at, size * 0.6f, SKColors.White.WithAlpha(color.Alpha));
        if (streak > 0f) { Glow(at, size * 7f * streak, color.WithAlpha((byte)(color.Alpha * 0.75f)), SKBlendMode.Screen, 0.022f); Glow(at, size * 3.2f * streak, SKColors.White.WithAlpha((byte)(color.Alpha * 0.8f)), SKBlendMode.Screen, 0.02f); }
    }
    /// <summary>The soft dark under something that stands there.</summary>
    public void Shade(float x, float y, float rx, float ry, float strength, float blur = 6f, SKColor color = default) { using var p = new SKPaint { Color = (color == default ? SKColors.Black : color).WithAlpha((byte)(strength * 255f)), IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blur) }; C.DrawOval(x, y, rx, ry, p); }
    public void Specks(int count, SKRect box, float small, float large, SKColor color, int seed, float blur = 0f, SKBlendMode mode = SKBlendMode.Screen, float stretch = 1f, float slant = 0f)
    {
        using var p = new SKPaint { IsAntialias = true, BlendMode = mode }; if (blur > 0f) p.MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blur);
        for (int i = 0; i < count; i++) { float r = small + (large - small) * MathF.Pow(Model.Random(i, seed + 3), 3f), x = box.Left + box.Width * Model.Random(i, seed + 1), y = box.Top + box.Height * Model.Random(i, seed + 2); p.Color = color.WithAlpha((byte)(color.Alpha * (0.35f + 0.65f * Model.Random(i, seed + 4)))); C.Save(); C.Translate(x, y); C.RotateDegrees(slant); C.DrawOval(0, 0, r, r * stretch, p); C.Restore(); }
    }
    /// <summary>Scratches of skates on the ice, in metres. Call it while painting on the ice.</summary>
    public void Scratches(int count, SKRect box, SKColor color, int seed, float width = 0.008f)
    {
        using var p = new SKPaint { IsAntialias = true, IsStroke = true, StrokeCap = SKStrokeCap.Round };
        for (int i = 0; i < count; i++) { float x = box.Left + box.Width * Model.Random(i, seed), y = box.Top + box.Height * Model.Random(i, seed + 1), a = MathF.Tau * Model.Random(i, seed + 2), l = 0.3f + 2.4f * Model.Random(i, seed + 3), bend = (Model.Random(i, seed + 4) - 0.5f) * l; p.StrokeWidth = width * (0.4f + 1.4f * Model.Random(i, seed + 5)); p.Color = color.WithAlpha((byte)(color.Alpha * (0.25f + 0.75f * Model.Random(i, seed + 6)))); using var path = new SKPath(); path.MoveTo(x, y); float dx = MathF.Cos(a), dy = MathF.Sin(a); path.QuadTo(x + dx * l / 2 - dy * bend, y + dy * l / 2 + dx * bend, x + dx * l, y + dy * l); C.DrawPath(path, p); }
    }

    // ---- the whole ----

    /// <summary>What is bright shines over its edges.</summary>
    public void Bloom(float blur, float strength, float over = 0.6f)
    {
        using var image = surface.Snapshot(); float k = 1f / (1f - over); using var bright = SKColorFilter.CreateColorMatrix([k, 0, 0, 0, -over * k, 0, k, 0, 0, -over * k, 0, 0, k, 0, -over * k, 0, 0, 0, 1, 0]); using var first = SKImageFilter.CreateColorFilter(bright); using var soft = SKImageFilter.CreateBlur(blur, blur, first); using var p = new SKPaint { ImageFilter = soft, BlendMode = SKBlendMode.Screen, Color = SKColors.White.WithAlpha((byte)(strength * 255f)) }; C.DrawImage(image, SKRect.Create(0, 0, Across, Tall), new SKSamplingOptions(SKFilterMode.Linear), p);
    }
    public void Through(SKColorFilter filter) { using var image = surface.Snapshot(); using var p = new SKPaint { ColorFilter = filter, BlendMode = SKBlendMode.Src }; C.DrawImage(image, SKRect.Create(0, 0, Across, Tall), new SKSamplingOptions(SKFilterMode.Linear), p); }
    public void Dark(float strength, float from = 0.45f, float cx = 0.5f, float cy = 0.45f, SKColor color = default) { if (color == default) color = SKColors.Black; using var g = SKShader.CreateRadialGradient(new SKPoint(Across * cx, Tall * cy), MathF.Max(Tall, Across * 0.62f) * 0.72f, [color.WithAlpha(0), color.WithAlpha((byte)(strength * 80f)), color.WithAlpha((byte)(strength * 255f))], [from, from + (1f - from) * 0.5f, 1f], SKShaderTileMode.Clamp); using var p = new SKPaint { Shader = g }; C.DrawRect(0, 0, Across, Tall, p); }
    /// <summary>The grain of film.</summary>
    public void Film(float strength, int seed)
    {
        using var noise = new SKBitmap(new SKImageInfo(wide, high, SKColorType.Rgba8888, SKAlphaType.Opaque)); var random = new Random(seed); var px = new byte[wide * high * 4]; for (int i = 0; i < wide * high; i++) { double v = (random.NextDouble() + random.NextDouble() + random.NextDouble() - 1.5) * 0.9; byte b = (byte)Math.Clamp(128 + v * 127 * strength, 0, 255); px[i * 4] = px[i * 4 + 1] = px[i * 4 + 2] = b; px[i * 4 + 3] = 255; }
        System.Runtime.InteropServices.Marshal.Copy(px, 0, noise.GetPixels(), px.Length); using var p = new SKPaint { BlendMode = SKBlendMode.Overlay }; using var image = SKImage.FromBitmap(noise); C.DrawImage(image, SKRect.Create(0, 0, Across, Tall), new SKSamplingOptions(SKFilterMode.Linear), p);
    }

    // ---- letters ----

    /// <summary>A word as an outline that fits into a box; squeezed: fills all of it.</summary>
    public static SKPath Word(string text, string face, float x, float y, float w, float h, float spacing = 0f, bool squeeze = false)
    {
        var path = Letters.Text(text, face, spacing); var b = path.TightBounds; float sx = w / b.Width, sy = h / b.Height; if (!squeeze) sx = sy = MathF.Min(sx, sy);
        path.Transform(SKMatrix.CreateTranslation(-b.MidX, -b.MidY).PostConcat(SKMatrix.CreateScale(sx, sy)).PostConcat(SKMatrix.CreateTranslation(x + w / 2f, y + h / 2f))); return path;
    }
    public void Ink(SKPath p, SKColor color, SKBlendMode mode = SKBlendMode.SrcOver, float blur = 0f) { using var ink = new SKPaint { Color = color, IsAntialias = true, BlendMode = mode }; if (blur > 0f) ink.MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blur); C.DrawPath(p, ink); }
    public void Ink(SKPath p, params (float at, SKColor color)[] steps) { var b = p.TightBounds; using var g = SKShader.CreateLinearGradient(new SKPoint(0, b.Top), new SKPoint(0, b.Bottom), steps.Select(s => s.color).ToArray(), steps.Select(s => s.at).ToArray(), SKShaderTileMode.Clamp); using var ink = new SKPaint { Shader = g, IsAntialias = true }; C.DrawPath(p, ink); }
    public void Edge(SKPath p, SKColor color, float width, SKBlendMode mode = SKBlendMode.SrcOver, float blur = 0f, bool round = false) { using var pen = new SKPaint { Color = color, IsAntialias = true, IsStroke = true, StrokeWidth = width, StrokeJoin = round ? SKStrokeJoin.Round : SKStrokeJoin.Miter, StrokeMiter = 3f, BlendMode = mode }; if (blur > 0f) pen.MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blur); C.DrawPath(p, pen); }
    public void Drop(SKPath p, float dx, float dy, float blur, SKColor color) { C.Save(); C.Translate(dx, dy); Ink(p, color, SKBlendMode.SrcOver, blur); C.Restore(); }
    /// <summary>Letters with cut edges: light on one side, shade on the other.</summary>
    public void Cut(SKPath p, float depth, SKColor light, SKColor shade)
    {
        C.Save(); C.ClipPath(p, SKClipOperation.Intersect, true); foreach (var (dx, dy, color) in new[] { (depth, depth, light), (-depth, -depth, shade) }) { using var all = new SKPath(); all.AddRect(SKRect.Create(-Across, -Tall, 3 * Across, 3 * Tall)); using var moved = new SKPath(p); moved.Transform(SKMatrix.CreateTranslation(dx, dy)); all.AddPath(moved); all.FillType = SKPathFillType.EvenOdd; using var ink = new SKPaint { Color = color, IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, depth * 0.35f) }; C.DrawPath(all, ink); } C.Restore();
    }
    /// <summary>What is painted meanwhile is worn: holes where a noise is low.</summary>
    public void Worn(float amount, float size, int seed, Action paint, float hard = 14f)
    {
        C.SaveLayer(); paint(); using var noise = SKShader.CreatePerlinNoiseFractalNoise(1f / size, 1f / size, 5, seed); using var a = SKColorFilter.CreateColorMatrix([0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -hard, 0, 0, 0, hard * amount]); using var holes = noise.WithColorFilter(a); using var p = new SKPaint { Shader = holes, BlendMode = SKBlendMode.DstOut }; C.DrawRect(-Across, -Tall, 3 * Across, 3 * Tall, p); C.Restore();
    }
    public void Line(string text, string face, float y, float size, SKColor color, float spacing = 0f, float x = W / 2f, float shadow = 0f, SKTextAlign align = SKTextAlign.Center, float thin = 1f)
    {
        using var font = new SKFont(Atlas.Face(face), size) { Subpixel = true, Edging = SKFontEdging.Antialias, ScaleX = thin }; using var ink = new SKPaint { Color = color, IsAntialias = true }; float wide = text.Sum(ch => font.MeasureText(ch.ToString()) + spacing * size) - spacing * size; float at = align == SKTextAlign.Center ? x - wide / 2f : align == SKTextAlign.Right ? x - wide : x;
        for (int pass = shadow > 0f ? 0 : 1; pass < 2; pass++) { float q = at; using var paint = pass == 0 ? new SKPaint { Color = SKColors.Black.WithAlpha(200), IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, shadow) } : ink.Clone(); foreach (char ch in text) { C.DrawText(ch.ToString(), q, y, SKTextAlign.Left, font, paint); q += font.MeasureText(ch.ToString()) + spacing * size; } }
    }

    /// <summary>The small print: tall thin letters, names twice as high as what they did. {Names} in braces.</summary>
    public void Billing(float y, SKColor color, string[] lines, float height = 15f, float width = 0.84f)
    {
        foreach (var line in lines)
        {
            var parts = new List<(string text, bool name)>(); int k = 0; while (k < line.Length) { bool name = line[k] == '{'; int end = line.IndexOf(name ? '}' : '{', k); if (end < 0) end = line.Length; parts.Add((name ? line[(k + 1)..end] : line[k..end], name)); k = name ? end + 1 : end; }
            float thin = 0.46f; using var big = new SKFont(Atlas.Face("BebasNeue"), height * 1.42f) { Subpixel = true, Edging = SKFontEdging.Antialias }; using var small = new SKFont(Atlas.Face("BebasNeue"), height * 0.74f) { Subpixel = true, Edging = SKFontEdging.Antialias };
            float All(float t) { big.ScaleX = t; small.ScaleX = t * 1.25f; return parts.Sum(p => (p.name ? big : small).MeasureText(p.text)); } float wide = All(thin); if (wide > W * width) { thin *= W * width / wide; wide = All(thin); } float x = (W - wide) / 2f; using var ink = new SKPaint { Color = color, IsAntialias = true };
            foreach (var (text, name) in parts) { var f = name ? big : small; C.DrawText(text, x, y - (name ? 0f : height * 0.47f), SKTextAlign.Left, f, ink); x += f.MeasureText(text); } y += height * 1.32f;
        }
    }
    /// <summary>Who may see it, bottom left; who made it, bottom right.</summary>
    public void Marks(float y, SKColor color, string rating, string why, string made)
    {
        using var pen = new SKPaint { Color = color, IsAntialias = true, IsStroke = true, StrokeWidth = 1f }; using var ink = new SKPaint { Color = color, IsAntialias = true }; float w = 78f, h = 22f, x = W * 0.08f; C.DrawRect(x, y, w, h, pen); C.DrawLine(x + 21f, y, x + 21f, y + h, pen);
        Atlas.Text(C, rating, "BebasNeue", SKRect.Create(x + 2f, y + 3f, 17f, h - 6f), color); var words = why.Split('|'); for (int i = 0; i < words.Length; i++) Line(words[i], "BarlowBold", y + 7.2f + i * 5.4f, i == 0 ? 5.6f : 4.2f, color, 0f, x + 24f, 0f, SKTextAlign.Left);
        Line(made, "BarlowBold", y + 13.5f, 6.4f, color, 0.08f, W * 0.92f, 0f, SKTextAlign.Right);
    }
}

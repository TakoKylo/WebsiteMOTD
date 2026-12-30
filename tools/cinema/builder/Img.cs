using System.Numerics;
using System.Runtime.InteropServices;
using SkiaSharp;

/// <summary>A picture in linear light, four floats a pixel. Coordinates wrap around: nearly all of these tile.</summary>
sealed class Img
{
    public readonly int W, H;
    public readonly Vector4[] P;

    public Img(int w, int h) { W = w; H = h; P = new Vector4[w * h]; }

    public Vector4 this[int x, int y]
    {
        get => P[Wrap(y, H) * W + Wrap(x, W)];
        set => P[Wrap(y, H) * W + Wrap(x, W)] = value;
    }

    static int Wrap(int v, int n) { v %= n; return v < 0 ? v + n : v; }

    public static readonly float[] FromSrgb = Enumerable.Range(0, 256).Select(i => ToLinear(i / 255f)).ToArray();
    public static float ToLinear(float v) => v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);
    public static float ToSrgb(float v) => v <= 0.0031308f ? v * 12.92f : 1.055f * MathF.Pow(v, 1f / 2.4f) - 0.055f;

    /// <summary>Colour pictures come in as linear light, data (normals, roughness) as the plain numbers.</summary>
    public static Img Load(string file, bool data = false)
    {
        using var bitmap = SKBitmap.Decode(file) ?? throw new FileNotFoundException(file);
        using var rgba = bitmap.ColorType == SKColorType.Rgba8888 ? bitmap.Copy() : bitmap.Copy(SKColorType.Rgba8888);
        return From(rgba, data);
    }

    /// <summary>A smaller copy of a large one.</summary>
    public static Img Load(string file, int w, int h)
    {
        using var bitmap = SKBitmap.Decode(file) ?? throw new FileNotFoundException(file);
        using var small = bitmap.Resize(new SKImageInfo(w, h, SKColorType.Rgba8888), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return From(small);
    }

    public static Img From(SKBitmap rgba, bool data = false)
    {
        var img = new Img(rgba.Width, rgba.Height);
        var bytes = rgba.Bytes;
        int stride = rgba.RowBytes;
        bool premultiplied = rgba.AlphaType == SKAlphaType.Premul;
        Parallel.For(0, img.H, y =>
        {
            for (int x = 0; x < img.W; x++)
            {
                int i = y * stride + x * 4;
                float a = bytes[i + 3] / 255f, k = premultiplied && a > 0f ? 1f / a : 1f;
                img.P[y * img.W + x] = data
                    ? new Vector4(bytes[i] / 255f, bytes[i + 1] / 255f, bytes[i + 2] / 255f, a)
                    : new Vector4(ToLinear(Math.Min(1f, bytes[i] / 255f * k)), ToLinear(Math.Min(1f, bytes[i + 1] / 255f * k)), ToLinear(Math.Min(1f, bytes[i + 2] / 255f * k)), a);
            }
        });
        return img;
    }

    public void Save(string file, bool data = false)
    {
        var bytes = new byte[W * H * 4];
        Parallel.For(0, H, y =>
        {
            for (int x = 0; x < W; x++)
            {
                var p = P[y * W + x];
                int i = (y * W + x) * 4;
                bytes[i] = Byte(data ? p.X : ToSrgb(p.X)); bytes[i + 1] = Byte(data ? p.Y : ToSrgb(p.Y)); bytes[i + 2] = Byte(data ? p.Z : ToSrgb(p.Z)); bytes[i + 3] = Byte(p.W);
            }
        });
        using var bitmap = new SKBitmap(new SKImageInfo(W, H, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        Marshal.Copy(bytes, 0, bitmap.GetPixels(), bytes.Length);
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        using var stream = File.Create(file);
        encoded.SaveTo(stream);
    }

    static byte Byte(float v) => (byte)Math.Clamp(v * 255f + 0.5f, 0f, 255f);

    /// <summary>Between the pixels, with coordinates in pixels.</summary>
    public Vector4 At(float x, float y)
    {
        x -= 0.5f; y -= 0.5f;
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float fx = x - x0, fy = y - y0;
        return Vector4.Lerp(Vector4.Lerp(this[x0, y0], this[x0 + 1, y0], fx), Vector4.Lerp(this[x0, y0 + 1], this[x0 + 1, y0 + 1], fx), fy);
    }

    public Vector4 Uv(float u, float v) => At(u * W, v * H);

    public Img Each(Func<int, int, Vector4, Vector4> f)
    {
        var made = new Img(W, H);
        Parallel.For(0, H, y => { for (int x = 0; x < W; x++) made.P[y * W + x] = f(x, y, P[y * W + x]); });
        return made;
    }

    public Img Resize(int w, int h)
    {
        var made = new Img(w, h);
        float sx = W / (float)w, sy = H / (float)h;
        int nx = Math.Max(1, (int)MathF.Ceiling(sx)), ny = Math.Max(1, (int)MathF.Ceiling(sy));
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                var sum = Vector4.Zero;
                for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) sum += At((x + (i + 0.5f) / nx) * sx, (y + (j + 0.5f) / ny) * sy);
                made.P[y * w + x] = sum / (nx * ny);
            }
        });
        return made;
    }

    /// <summary>Three box blurs, which is close to a gaussian, around the edges.</summary>
    public Img Blur(int radius) => Blur(radius, radius);

    public Img Blur(int rx, int ry)
    {
        var from = this;
        for (int pass = 0; pass < 3; pass++) { from = from.Box(rx, true); from = from.Box(ry, false); }
        return from;
    }

    Img Box(int r, bool across)
    {
        if (r < 1) return this;
        var made = new Img(W, H);
        int n = across ? W : H, lines = across ? H : W;
        Parallel.For(0, lines, line =>
        {
            Vector4 Get(int i) => across ? this[i, line] : this[line, i];
            var sum = Vector4.Zero;
            for (int i = -r; i <= r; i++) sum += Get(i);
            for (int i = 0; i < n; i++)
            {
                if (across) made.P[line * W + i] = sum / (2 * r + 1); else made.P[i * W + line] = sum / (2 * r + 1);
                sum += Get(i + r + 1) - Get(i - r);
            }
        });
        return made;
    }

    public Vector4 Average()
    {
        double r = 0, g = 0, b = 0, a = 0;
        foreach (var p in P) { r += p.X; g += p.Y; b += p.Z; a += p.W; }
        return new Vector4((float)(r / P.Length), (float)(g / P.Length), (float)(b / P.Length), (float)(a / P.Length));
    }

    public static float Luma(Vector4 c) => 0.2126f * c.X + 0.7152f * c.Y + 0.0722f * c.Z;
}

using System.Numerics;
using SkiaSharp;

/// <summary>Printed and painted things: signs, banners, papers. Drawn here, packed into one picture.</summary>
sealed class Atlas
{
    public readonly int W, H;
    readonly SKBitmap bitmap;
    readonly SKCanvas canvas;
    readonly Dictionary<string, SKRectI> places = new();

    const int Edge = 4;             // so many pixels of each go on around it
    readonly int[] line;            // how far down each column is used, by fours

    public Atlas(int w, int h)
    {
        W = w; H = h;
        bitmap = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        canvas = new SKCanvas(bitmap);
        canvas.Clear(new SKColor(128, 128, 128, 255));
        line = new int[w / 4];
    }

    static readonly Dictionary<string, SKTypeface> faces = new();
    static readonly string FontFolder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../fonts"));

    public static SKTypeface Face(string name)
    {
        if (faces.TryGetValue(name, out var face)) return face;
        var file = Directory.EnumerateFiles(FontFolder, "*.ttf", SearchOption.AllDirectories).First(f => Path.GetFileNameWithoutExtension(f).StartsWith(name, StringComparison.OrdinalIgnoreCase));
        return faces[name] = SKTypeface.FromFile(file);
    }

    /// <summary>Where a picture is, as texture coordinates: left, bottom, right, top.</summary>
    public Vector4 this[string name]
    {
        get { var r = places[name]; return new Vector4(r.Left / (float)W, 1f - r.Bottom / (float)H, r.Right / (float)W, 1f - r.Top / (float)H); }
    }
    public float Aspect(string name) => places[name].Width / (float)places[name].Height;

    /// <summary>Into the lowest gap there is. The largest should come first.</summary>
    public void Add(string name, int w, int h, Action<SKCanvas, float, float> draw)
    {
        int cells = (w + 2 * Edge + 3) / 4, at = -1, top = int.MaxValue;
        for (int x = 0; x + cells <= line.Length; x++)
        {
            int down = 0; for (int k = x; k < x + cells && down < top; k++) down = Math.Max(down, line[k]);
            if (down < top) { top = down; at = x; }
        }
        if (at < 0 || top + h + 2 * Edge > H) throw new InvalidOperationException($"the atlas is full at {name} ({w} x {h})");
        for (int k = at; k < at + cells; k++) line[k] = (top + h + 2 * Edge + 3) / 4 * 4;
        var place = SKRectI.Create(at * 4 + Edge, top + Edge, w, h);
        places[name] = place;
        // Drawn on its own first, so that its edge can be carried on outwards: small sizes of the picture mix neighbours.
        using var own = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var c = new SKCanvas(own)) { c.Clear(SKColors.Gray); draw(c, w, h); }
        using var image = SKImage.FromBitmap(own);
        var sampling = new SKSamplingOptions(SKFilterMode.Nearest);
        foreach (int dx in new[] { -4, 4, 0 }) foreach (int dy in new[] { -4, 4, 0 })
            canvas.DrawImage(image, SKRect.Create(place.Left + dx, place.Top + dy, w, h), sampling);
        canvas.DrawImage(image, SKRect.Create(place.Left, place.Top, w, h), sampling);
    }

    public void Save(string file)
    {
        using var image = SKImage.FromBitmap(bitmap); using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.Create(file); encoded.SaveTo(stream);
    }

    /// <summary>How much of it is taken, and how far down.</summary>
    public (float filled, float down) Used => (places.Values.Sum(r => (float)r.Width * r.Height) / ((float)W * H), line.Max() / (float)H);

    // ---- drawing helpers ----

    public static SKPaint Fill(SKColor color) => new() { Color = color, IsAntialias = true };
    public static SKPaint Line(SKColor color, float width) => new() { Color = color, IsAntialias = true, IsStroke = true, StrokeWidth = width, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };

    /// <summary>Text in the middle of a box, as large as fits. Returns its size.</summary>
    public static float Text(SKCanvas c, string text, string face, SKRect box, SKColor color, float size = 0f, SKTextAlign align = SKTextAlign.Center, float outline = 0f, SKColor outlineColor = default)
    {
        using var font = new SKFont(Face(face), 100f) { Subpixel = true, Edging = SKFontEdging.Antialias };
        font.MeasureText(text, out var measured);
        if (size <= 0f) size = 100f * MathF.Min((box.Width - 2f * outline) / measured.Width, (box.Height - 2f * outline) / measured.Height);
        font.Size = size;
        font.MeasureText(text, out measured);
        float x = align == SKTextAlign.Center ? box.MidX - measured.MidX : align == SKTextAlign.Left ? box.Left - measured.Left : box.Right - measured.Right;
        float y = box.MidY - measured.MidY;
        if (outline > 0f) { using var pen = Line(outlineColor, outline * 2f); c.DrawText(text, x, y, SKTextAlign.Left, font, pen); }
        using var ink = Fill(color);
        c.DrawText(text, x, y, SKTextAlign.Left, font, ink);
        return size;
    }

    /// <summary>Text on a baseline.</summary>
    public static void Write(SKCanvas c, string text, string face, float x, float y, float size, SKColor color, SKTextAlign align = SKTextAlign.Left)
    {
        using var font = new SKFont(Face(face), size) { Subpixel = true, Edging = SKFontEdging.Antialias };
        using var ink = Fill(color);
        c.DrawText(text, x, y, align, font, ink);
    }

    /// <summary>A bit of unevenness over a whole piece, so that nothing is one flat colour.</summary>
    public static void Grain(SKCanvas c, float w, float h, int seed, float strength, float scale = 0.02f)
    {
        using var noise = SKShader.CreatePerlinNoiseFractalNoise(scale, scale, 3, seed);
        using var paint = new SKPaint { Shader = noise, BlendMode = SKBlendMode.SoftLight, Color = SKColors.White.WithAlpha((byte)(255 * strength)) };
        // Grey, or the noise would bring colours of its own.
        using var grey = SKColorFilter.CreateColorMatrix([0.6f, 0.6f, 0.6f, 0f, -0.35f, 0.6f, 0.6f, 0.6f, 0f, -0.35f, 0.6f, 0.6f, 0.6f, 0f, -0.35f, 0f, 0f, 0f, 0f, 1f]);
        paint.ColorFilter = grey;
        c.DrawRect(0, 0, w, h, paint);
    }
}

/// <summary>Letters as distances to their edge, so that they stay sharp from up close. For what is painted on walls.</summary>
sealed class Letters
{
    /// <summary>How high the picture of them is. A power of two: others can't be packed with their smaller copies.</summary>
    public const int High = 2048;

    public readonly int W, H;
    public const float Reach = 10f;     // pixels from the edge to the end of the scale
    readonly float[] value;
    readonly Dictionary<string, SKRectI> places = new();
    int x = 2, y = 2, line;

    public Letters(int w, int h) { W = w; H = h; value = new float[w * h]; }

    public Vector4 this[string name]
    {
        get { var r = places[name]; return new Vector4(r.Left / (float)W, 1f - r.Bottom / (float)H, r.Right / (float)W, 1f - r.Top / (float)H); }
    }
    public float Aspect(string name) => places[name].Width / (float)places[name].Height;

    /// <summary>One line of text, h pixels high with its border.</summary>
    public void Add(string name, string text, string face, int h, float spacing = 0f)
    {
        using var path = Text(text, face, spacing);
        Add(name, path, h, 0f);
    }

    /// <summary>The outline of a line of text, 400 units to the size of the letters.</summary>
    public static SKPath Text(string text, string face, float spacing = 0f)
    {
        using var font = new SKFont(Atlas.Face(face), 400f) { Edging = SKFontEdging.Antialias };
        var path = new SKPath();
        float at = 0f;
        foreach (var letter in text)
        {
            using var one = font.GetTextPath(letter.ToString(), new SKPoint(at, 0f));
            path.AddPath(one);
            at += font.MeasureText(letter.ToString()) + spacing * 400f;
        }
        return path;
    }

    /// <summary>One letter of a set that belongs together, with a capital so many pixels high. Sizes in heights of a capital, from the pen's place on the line.</summary>
    public (Vector4 uv, float lead, float drop, float width, float height, float advance) Glyph(char letter, string face, float capital)
    {
        using var font = new SKFont(Atlas.Face(face), 400f) { Edging = SKFontEdging.Antialias };
        using var tall = font.GetTextPath("H", new SKPoint(0f, 0f)); using var path = font.GetTextPath(letter.ToString(), new SKPoint(0f, 0f));
        float scale = capital / tall.TightBounds.Height; var box = path.TightBounds;
        string name = "glyph " + letter;
        Add(name, path, (int)MathF.Ceiling(box.Height * scale + 2f * Reach), scale);
        var r = places[name];
        return (this[name], (box.Left * scale - Reach) / capital, (-box.Bottom * scale - Reach) / capital, r.Width / capital, r.Height / capital, font.MeasureText(letter.ToString()) * scale / capital);
    }

    /// <summary>Any outline. Without a scale it is made to fit the height.</summary>
    public void Add(string name, SKPath path, int h, float scale)
    {
        const int fine = 4;
        var box = path.TightBounds;
        if (scale <= 0f) scale = (h - 2f * Reach) / box.Height;
        int w = (int)MathF.Ceiling(box.Width * scale + 2f * Reach);
        if (x + w > W) { x = 2; y += line + 2; line = 0; }
        if (x + w > W || y + h > H) throw new InvalidOperationException($"no room for \"{name}\": {w} x {h}");
        using var bitmap = new SKBitmap(new SKImageInfo(w * fine, h * fine, SKColorType.Gray8, SKAlphaType.Opaque));
        using (var c = new SKCanvas(bitmap))
        {
            c.Clear(SKColors.Black);
            c.Scale(scale * fine); c.Translate(-box.Left + Reach / scale, -box.Top + Reach / scale);
            using var ink = Atlas.Fill(SKColors.White);
            c.DrawPath(path, ink);
        }
        var inside = bitmap.Bytes;
        int W4 = w * fine, H4 = h * fine, stride = bitmap.RowBytes;
        var toIn = Distance(W4, H4, (px, py) => inside[py * stride + px] > 127);
        var toOut = Distance(W4, H4, (px, py) => inside[py * stride + px] <= 127);
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w; i++)
        {
            float sum = 0f;
            for (int b = 0; b < fine; b++) for (int a = 0; a < fine; a++) { int k = (j * fine + b) * W4 + i * fine + a; sum += MathF.Sqrt(toOut[k]) - MathF.Sqrt(toIn[k]); }
            value[(y + j) * W + x + i] = Math.Clamp(0.5f + sum / (fine * fine) / fine / (2f * Reach), 0f, 1f);
        }
        places[name] = SKRectI.Create(x, y, w, h);
        x += w + 2; line = Math.Max(line, h);
    }

    /// <summary>Squared distance to the nearest pixel that is <paramref name="on"/> (Felzenszwalb).</summary>
    static float[] Distance(int w, int h, Func<int, int, bool> on)
    {
        const float far = 1e12f;
        var d = new float[w * h];
        Parallel.For(0, w, x =>
        {
            var f = new float[h]; var r = new float[h];
            for (int y = 0; y < h; y++) f[y] = on(x, y) ? 0f : far;
            Line(f, r, h);
            for (int y = 0; y < h; y++) d[y * w + x] = r[y];
        });
        Parallel.For(0, h, y =>
        {
            var f = new float[w]; var r = new float[w];
            Array.Copy(d, y * w, f, 0, w);
            Line(f, r, w);
            Array.Copy(r, 0, d, y * w, w);
        });
        return d;
    }

    static void Line(float[] f, float[] d, int n)
    {
        var v = new int[n]; var z = new float[n + 1];
        int k = 0; z[0] = float.NegativeInfinity; z[1] = float.PositiveInfinity;
        for (int q = 1; q < n; q++)
        {
            float s;
            do { s = (f[q] + (float)q * q - (f[v[k]] + (float)v[k] * v[k])) / (2f * q - 2f * v[k]); } while (s <= z[k] && --k >= 0);
            if (k < 0) k = 0; else k++;
            v[k] = q; z[k] = k == 0 ? float.NegativeInfinity : s; z[k + 1] = float.PositiveInfinity;
        }
        k = 0;
        for (int q = 0; q < n; q++) { while (z[k + 1] < q) k++; d[q] = (q - v[k]) * (float)(q - v[k]) + f[v[k]]; }
    }

    public Img Picture()
    {
        var img = new Img(W, H);
        for (int i = 0; i < value.Length; i++) img.P[i] = new Vector4(value[i], value[i], value[i], 1f);
        return img;
    }
}

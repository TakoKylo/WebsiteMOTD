using System.Numerics;
using SkiaSharp;

/// <summary>
/// What the photo booth puts around those who sit in it. Each scene is two pictures, one behind them and one before them,
/// 768 x 576. Their heads are at half the height, one in the middle or two 158 to both sides of it, about 160 to 230 high;
/// hats reach up to 100. So whatever is to be read stands above 100 or below 430.
/// </summary>
sealed partial class Art
{
    const int SceneW = 768, SceneH = 576, ScenesAcross = 4;
    public const int Scenes = 10;

    /// <summary>All in one picture: scene * 2 is what is behind, scene * 2 + 1 what is before them. look: where to put each scene on its own, with somebody in it, to look at.</summary>
    public static void Backdrops(string file, string look = null)
    {
        (Action<Stage, SKCanvas> behind, Action<Stage, SKCanvas> before)[] all = [(Theatre, BoothWords), (CentreIce, BoothCard), (DoubleMinor, DoubleMinorTitle), (Planks, Wanted), (LineUp, Slate), (Orbit, Moon), (Seaside, Postcard), (Metropolis, Rooftops), (Cell, CellBars), (Hearts, Sweethearts)];
        var made = new SKImage[all.Length * 2]; Parallel.For(0, made.Length, i => { using var s = new Stage(SceneW * 2, SceneH * 2, SceneW, SceneH); if (i % 2 == 1) s.C.Clear(SKColors.Transparent); (i % 2 == 0 ? all[i / 2].behind : all[i / 2].before)?.Invoke(s, s.C); made[i] = s.Taken(); });
        var fine = new SKSamplingOptions(SKCubicResampler.Mitchell); int rows = (made.Length + ScenesAcross - 1) / ScenesAcross;
        if (file != null)
        {
            using var bitmap = new SKBitmap(new SKImageInfo(SceneW * ScenesAcross, SceneH * rows, SKColorType.Rgba8888, SKAlphaType.Premul)); using (var c = new SKCanvas(bitmap)) { c.Clear(SKColors.Transparent); for (int i = 0; i < made.Length; i++) { c.Save(); var at = R(i % ScenesAcross * SceneW, i / ScenesAcross * SceneH, SceneW, SceneH); c.ClipRect(at); c.DrawImage(made[i], at, fine); c.Restore(); } }
            using var image = SKImage.FromBitmap(Bled(bitmap)); using var data = image.Encode(SKEncodedImageFormat.Png, 100); using var f = File.Create(file); data.SaveTo(f); Console.WriteLine($"{Path.GetFileName(file)}: {bitmap.Width} x {bitmap.Height}");
        }
        if (look != null)
        {
            Directory.CreateDirectory(look); var tones = new Dictionary<int, SKColorFilter> { [3] = Stage.Between(C(0x2a1808), C(0xf6e6c4), 1.05f), [4] = Stage.Grade(0f, 1f, 1f, 1f, 1.08f) };
            using var sheet = new SKBitmap(new SKImageInfo(SceneW * 4, SceneH * 5, SKColorType.Rgba8888, SKAlphaType.Premul)); using (var c = new SKCanvas(sheet)) for (int i = 0; i < all.Length; i++) for (int two = 0; two < 2; two++)
            {
                using var one = new SKBitmap(new SKImageInfo(SceneW, SceneH, SKColorType.Rgba8888, SKAlphaType.Premul)); using (var o = new SKCanvas(one))
                {
                    o.DrawImage(made[i * 2], R(0, 0, SceneW, SceneH), fine); if (two == 0) { Someone(o, "line-" + (1 + i % 5), SKRect.Create(0, 0, 620, 620), R(384 - 270, 100, 540, 540)); } else { Someone(o, "line-" + (1 + (i + 1) % 5), SKRect.Create(0, 0, 620, 620), R(226 - 190, 162, 380, 380)); Someone(o, "line-" + (1 + (i + 3) % 5), SKRect.Create(0, 0, 620, 620), R(542 - 190, 162, 380, 380)); }
                    if (i > 1) o.DrawImage(made[i * 2 + 1], R(0, 0, SceneW, SceneH), fine);
                }
                using var p = new SKPaint { ColorFilter = tones.TryGetValue(i, out var t) ? t : null }; c.DrawImage(SKImage.FromBitmap(one), R(i % 2 * 2 * SceneW + two * SceneW, i / 2 * SceneH, SceneW, SceneH), fine, p);
            }
            using (var image = SKImage.FromBitmap(sheet)) using (var data = image.Encode(SKEncodedImageFormat.Png, 100)) using (var f = File.Create(Path.Combine(look, "scenes.png"))) data.SaveTo(f);
            using var ui = new SKBitmap(new SKImageInfo(SceneW * 2, SceneH, SKColorType.Rgba8888, SKAlphaType.Premul)); using (var c = new SKCanvas(ui)) { c.Clear(C(0x303a48)); c.DrawImage(made[1], R(0, 0, SceneW, SceneH), fine); c.DrawImage(made[3], R(SceneW, 0, SceneW, SceneH), fine); } using (var image = SKImage.FromBitmap(ui)) using (var data = image.Encode(SKEncodedImageFormat.Png, 100)) using (var f = File.Create(Path.Combine(look, "scenes-ui.png"))) data.SaveTo(f);
        }
        foreach (var m in made) m.Dispose();
    }

    /// <summary>Where nothing is painted there is still a colour, the one beside it: the game mixes neighbours, and black would show as a rim.</summary>
    static SKBitmap Bled(SKBitmap from)
    {
        int w = from.Width, h = from.Height; var px = new byte[w * h * 4]; var to = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul)); using (var image = SKImage.FromBitmap(from)) image.ReadPixels(to.Info, to.GetPixels(), to.RowBytes, 0, 0); System.Runtime.InteropServices.Marshal.Copy(to.GetPixels(), px, 0, px.Length);
        for (int cell = 0; cell < w / SceneW * (h / SceneH); cell++)
        {
            int x0 = cell % (w / SceneW) * SceneW, y0 = cell / (w / SceneW) * SceneH; var known = new bool[SceneW * SceneH]; var next = new Queue<int>(); for (int y = 0; y < SceneH; y++) for (int x = 0; x < SceneW; x++) if (px[((y0 + y) * w + x0 + x) * 4 + 3] > 8) { known[y * SceneW + x] = true; next.Enqueue(y * SceneW + x); }
            while (next.Count > 0) { int at = next.Dequeue(), x = at % SceneW, y = at / SceneW, a = ((y0 + y) * w + x0 + x) * 4; foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= SceneW || ny >= SceneH || known[ny * SceneW + nx]) continue; known[ny * SceneW + nx] = true; int b = ((y0 + ny) * w + x0 + nx) * 4; px[b] = px[a]; px[b + 1] = px[a + 1]; px[b + 2] = px[a + 2]; next.Enqueue(ny * SceneW + nx); } }
        }
        System.Runtime.InteropServices.Marshal.Copy(px, 0, to.GetPixels(), px.Length); return to;
    }

    // ---- 0: the red curtain, as in every booth ----

    static void Theatre(Stage s, SKCanvas c)
    {
        Velvet(c, 0, SceneW, 0, SceneH, C(0x3a040a), C(0xa81626), C(0xe0404c), 511, 58f); s.Glow(P(384, 250), 470, C(0xffb890, 0.42f)); s.Sky((0f, C(0x120104, 0.62f)), (0.3f, C(0x120104, 0.10f)), (0.8f, C(0x120104, 0f)), (1f, C(0x120104, 0.55f)));
        // A pelmet with a fringe
        for (int i = -1; i < 5; i++)
        {
            float w = 192, x = i * w + w / 2f; const float deep = 74; using var swag = new SKPath(); swag.MoveTo(x, -10); swag.LineTo(x + w, -10); swag.CubicTo(x + w * 0.92f, deep * 0.75f, x + w * 0.70f, deep, x + w / 2f, deep); swag.CubicTo(x + w * 0.30f, deep, x + w * 0.08f, deep * 0.75f, x, -10); swag.Close(); s.Drop(swag, 0, 8, 8, C(0x000000, 0.6f)); c.Save(); c.ClipPath(swag, SKClipOperation.Intersect, true); s.Sky(-10, deep, (0f, C(0x5a0610)), (0.7f, C(0xb81a2c)), (1f, C(0xe04450)));
            for (int f = 1; f < 5; f++) { using var fold = new SKPath(); float d = deep * f / 5f; fold.MoveTo(x, -10 - 6 * (5 - f)); fold.CubicTo(x + w * 0.2f, d * 1.18f, x + w * 0.8f, d * 1.18f, x + w, -10 - 6 * (5 - f)); s.Edge(fold, C(0x2a0207, 0.55f), 5f, SKBlendMode.SrcOver, 2.4f); } c.Restore();
            using var rim = new SKPath(); rim.MoveTo(x + w, -10); rim.CubicTo(x + w * 0.92f, deep * 0.75f, x + w * 0.70f, deep, x + w / 2f, deep); rim.CubicTo(x + w * 0.30f, deep, x + w * 0.08f, deep * 0.75f, x, -10); using (var m = new SKPathMeasure(rim)) for (float q = 0; q < m.Length; q += 3f) { m.GetPosition(q, out var a); if (a.Y > 2) Line(c, a.X, a.Y - 1, a.X + 0.8f * MathF.Sin(q), a.Y + 12, C(((int)(q / 3f) & 1) == 0 ? 0xf0bc56u : 0xb07a26u), 2.2f); } s.Edge(rim, C(0xf6cf74), 4f); s.Edge(rim, C(0x8a5a14), 1f);
        }
        s.Dark(0.42f, 0.5f);
    }

    /// <summary>What the glass says besides: counting down, and while it works. In quarters: 3 2 1, and below them the words.</summary>
    static void BoothWords(Stage s, SKCanvas c)
    {
        for (int i = 0; i < 3; i++) { using var p = Stage.Word((3 - i).ToString(), "Righteous", i * 256 + 28, 24, 200, 336); s.Drop(p, 0, 8, 14, C(0x000000, 0.65f)); s.Edge(p, C(0x5a0c14), 26, SKBlendMode.SrcOver, 0f, true); s.Ink(p, (0f, C(0xffffff)), (0.5f, C(0xffe9b0)), (1f, C(0xffb43c))); }
        using (var p = Stage.Word("SMILE!", "Righteous", 18, 398, 348, 104)) { s.Drop(p, 0, 5, 9, C(0x000000, 0.6f)); s.Edge(p, C(0x5a0c14), 14, SKBlendMode.SrcOver, 0f, true); s.Ink(p, (0f, C(0xffffff)), (1f, C(0xffc850))); } using (var p = Stage.Word("developing", "Pacifico", 400, 402, 352, 96)) { s.Drop(p, 0, 4, 7, C(0x000000, 0.6f)); s.Ink(p, C(0xfff2d8)); }
        using (var p = Stage.Word("HERE IT COMES", "Righteous", 18, 516, 348, 44)) { s.Drop(p, 0, 3, 5, C(0x000000, 0.6f)); s.Ink(p, C(0xffd66e)); } using (var p = Stage.Word("HOLD STILL", "Righteous", 420, 516, 312, 44)) { s.Drop(p, 0, 3, 5, C(0x000000, 0.6f)); s.Ink(p, C(0xffd66e)); }
    }

    // ---- 1: centre ice ----

    static void CentreIce(Stage s, SKCanvas c)
    {
        // The rink itself, out of focus as behind a portrait
        const float k = SceneW / 984f; s.Photo("overtime-rink", 1f, Stage.Grade(1.5f, 1.66f, 1.74f, 1.86f, 1.12f, 0.02f), SKBlendMode.SrcOver, 1.3f, 1.3f, SKRect.Create(-6 * k, -462 * k, 1008 * k, 1494 * k)); s.Glow(P(850, -60), 520, C(0xe8f4ff, 0.50f)); s.Glow(P(-60, -80), 480, C(0xe8f4ff, 0.42f));
        // The crowd is only dots of light
        for (int i = 0; i < 26; i++) { float x = SceneW * Model.Random(i, 521), y = 30 + 200 * Model.Random(i, 522), r = 7 + 12 * Model.Random(i, 523); using var p = new SKPaint { Color = C(new[] { 0xfff2d0u, 0xbfe0ffu, 0xffd890u }[i % 3], 0.16f + 0.18f * Model.Random(i, 524)), BlendMode = SKBlendMode.Screen, IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 1.2f) }; c.DrawCircle(x, y, r, p); }
        // Banners from the roof
        foreach (var (x, tone, n) in new[] { (74f, 0xc92634u, "1"), (694f, 0x1c62b8u, "27") }) { using var cloth = new SKPath(); cloth.MoveTo(x - 50, -6); cloth.LineTo(x + 50, -6); cloth.LineTo(x + 50, 118); cloth.LineTo(x, 146); cloth.LineTo(x - 50, 118); cloth.Close(); s.Drop(cloth, 3, 7, 8, C(0x000000, 0.45f)); s.Ink(cloth, C(tone)); s.Edge(cloth, C(0xffe9b8), 3f); Text(c, "PUCK PALACE", "BebasNeue", x - 40, 10, 80, 17, C(0xffffff)); Text(c, n, "Graduate", x - 34, 38, 68, 60, C(0xffffff)); }
        s.Specks(120, R(0, 0, SceneW, SceneH), 0.5f, 2f, C(0xffffff, 0.65f), 525); s.Dark(0.34f, 0.55f);
    }

    /// <summary>What the glass shows while nobody sits there.</summary>
    static void BoothCard(Stage s, SKCanvas c)
    {
        Down(c, 0, 0, SceneW, SceneH, C(0x0a4650), C(0x05252c)); Rays(c, 384, 300, 900, 36, C(0x0e5c68, 0.75f)); s.Glow(P(384, 300), 420, C(0x74e4e8, 0.22f)); Deco(c, 18, 18, SceneW - 36, SceneH - 36, C(0xf0c667), 1.5f);
        // Where a face belongs
        using (var dash = new SKPaint { Color = C(0xfff2d8), IsStroke = true, StrokeWidth = 7, IsAntialias = true, StrokeCap = SKStrokeCap.Round, PathEffect = SKPathEffect.CreateDash([20, 18], 0) }) { using var head = new SKPath(); head.MoveTo(384 - 78, 208); head.CubicTo(384 - 82, 120, 384 + 82, 120, 384 + 78, 208); head.LineTo(384 + 66, 282); head.CubicTo(384 + 40, 330, 384 - 40, 330, 384 - 66, 282); head.Close(); c.DrawPath(head, dash); using var body = new SKPath(); body.MoveTo(384 - 176, 452); body.CubicTo(384 - 196, 360, 384 - 160, 346, 384 - 92, 344); body.LineTo(384 + 92, 344); body.CubicTo(384 + 160, 346, 384 + 196, 360, 384 + 176, 452); c.DrawPath(body, dash); }
        using (var p = Stage.Word("?", "Righteous", 340, 178, 88, 106)) { s.Drop(p, 0, 4, 6, C(0x000000, 0.5f)); s.Ink(p, C(0xffd66e)); }
        using (var p = Stage.Word("YOUR FACE HERE", "Limelight", 104, 48, 560, 54)) { s.Drop(p, 0, 4, 6, C(0x000000, 0.6f)); s.Ink(p, (0f, C(0xfff8dc)), (1f, C(0xf6c25a))); } using (var p = Stage.Word("Sit down. It's on the house.", "Pacifico", 134, 470, 500, 54)) { s.Drop(p, 0, 3, 5, C(0x000000, 0.6f)); s.Ink(p, C(0xbdf3fb)); }
    }

    // ---- 2: on a film poster ----

    static void DoubleMinor(Stage s, SKCanvas c)
    {
        s.Sky((0f, C(0x04222c)), (0.34f, C(0x0b5a66)), (0.62f, C(0xd8661c)), (0.86f, C(0x7a1c0a)), (1f, C(0x1a0604))); s.Glow(P(384, 352), 520, C(0xffb040, 0.85f)); s.Glow(P(384, 342), 270, C(0xfff0b8, 0.95f));
        using (var soft = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(3, 3) }) { c.SaveLayer(soft); Rays(c, 384, 350, 900, 30, C(0xffd070, 0.26f), 0.07f); c.Restore(); }
        s.Mist(C(0x240a06), 0.95f, 240, 120, 531, P(384, 0), P(384, 560), 0.44f); s.Mist(C(0xffa040), 0.62f, 170, 110, 532, P(384, 560), P(384, 120), 0.45f, SKBlendMode.Screen);
        // What flies out of it: pucks, pieces of a stick, sparks
        for (int i = 0; i < 15; i++)
        {
            float a = MathF.Tau * Model.Random(i, 533), far = 210 + 230 * Model.Random(i, 534), x = 384 + MathF.Cos(a) * far * 1.15f, y = 330 + MathF.Sin(a) * far * 0.8f, r = 9 + 20 * Model.Random(i, 535); c.Save(); c.Translate(x, y); c.RotateDegrees(a * 57.3f + 90); if (i % 3 == 0) { Round(c, -r * 1.9f, -r * 0.24f, r * 3.8f, r * 0.48f, 2, C(0x3a1c08)); Round(c, -r * 1.9f, -r * 0.24f, r * 3.8f, r * 0.16f, 2, C(0xffbe6a)); } else { Puck(c, 0, 0, r, C(0x0a0605), C(0x2a1812)); using var rim = Atlas.Line(C(0xffb860, 0.9f), 1.8f); c.DrawArc(R(-r, -r * 0.42f, 2 * r, r * 0.84f), 0, 180, false, rim); } c.Restore();
        }
        for (int i = 0; i < 130; i++) { float a = MathF.Tau * Model.Random(i, 536), far = 90 + 420 * Model.Random(i, 537), l = 6 + 26 * Model.Random(i, 538), x = 384 + MathF.Cos(a) * far * 1.2f, y = 345 + MathF.Sin(a) * far * 0.85f; Line(c, x, y, x + MathF.Cos(a) * l, y + MathF.Sin(a) * l, C(i % 4 == 0 ? 0xfffbe0u : 0xffc050u, 0.85f), 1f + 1.6f * Model.Random(i, 539)); }
        s.Bloom(9, 0.34f, 0.62f); s.Dark(0.62f, 0.45f); s.Film(0.05f, 540);
    }
    static void DoubleMinorTitle(Stage s, SKCanvas c)
    {
        s.Sky(384, 576, (0f, C(0x120302, 0f)), (0.42f, C(0x120302, 0.72f)), (1f, C(0x080101, 0.97f))); s.Sky(0, 96, (0f, C(0x04141a, 0.86f)), (1f, C(0x04141a, 0f)));
        using (var p = Stage.Word("THEY SERVED IT TOGETHER", "BarlowBold", 164, 22, 440, 22, 0.14f)) { s.Drop(p, 0, 2, 3, C(0x000000, 0.8f)); s.Ink(p, C(0xffe6c0)); }
        using (var p = Stage.Word("DOUBLE MINOR", "BebasNeue", 60, 430, 648, 88, 0.02f)) { s.Drop(p, 0, 6, 9, C(0x000000, 0.85f)); s.Edge(p, C(0x3a0a02), 7, SKBlendMode.SrcOver, 0f, true); s.Ink(p, (0f, C(0xffffff)), (0.44f, C(0xffe08a)), (0.52f, C(0xe88a24)), (1f, C(0xfff0b0))); s.Cut(p, 1.4f, C(0xffffff, 0.8f), C(0x7a2a04, 0.8f)); }
        s.Line("PUCK PALACE PICTURES PRESENTS A FROZEN POND PRODUCTION   MUSIC BY LEE GOLEY   STUNTS BY EVERYBODY", "BebasNeue", 541, 15.5f, C(0xf2d8b4, 0.95f), 0.05f, 384, 0f, SKTextAlign.Center, 0.72f); s.Line("FOUR MINUTES.  NO PAROLE.", "BarlowBold", 561, 12.5f, C(0xffb868), 0.20f, 384);
    }

    // ---- 3: wanted ----

    static void Planks(Stage s, SKCanvas c)
    {
        for (int i = 0; i < 9; i++) { float x = i * 88 - 12, k = Model.Random(i, 541); Down(c, x, 0, 86, SceneH, Mix(C(0x8a6238), C(0xb48a54), k), Mix(C(0x6a4626), C(0x94683a), k)); for (int g = 0; g < 12; g++) { float gx = x + 86 * Model.Random(g + i * 20, 542); Line(c, gx, 0, gx + 9 * (Model.Random(g + i * 20, 543) - 0.5f), SceneH, C(0x3a2210, 0.10f + 0.16f * Model.Random(g + i * 20, 544)), 1f + 2f * Model.Random(g + i * 20, 545)); } Rect(c, x + 86, 0, 3, SceneH, C(0x1c0e06, 0.9f)); foreach (float y in new[] { 34f, 540f }) Dot(c, x + 43, y, 3.4f, C(0x2a1608)); }
        s.Glow(P(384, 270), 460, C(0xffe9c0, 0.40f)); s.Dark(0.55f, 0.4f);
    }
    static void Wanted(Stage s, SKCanvas c)
    {
        // Old paper, torn all round, with a window in it
        using var paper = new SKPath(); const int n = 150; for (int i = 0; i <= n; i++) { float t = i / (float)n * 4f, q = t % 1f; int side = (int)t % 4; float d = 7f + 9f * Model.Random(i, 551) + (Model.Random(i, 552) < 0.06f ? 12f : 0f); var a = side switch { 0 => P(d + (SceneW - 2 * d) * q, d), 1 => P(SceneW - d, d + (SceneH - 2 * d) * q), 2 => P(SceneW - d - (SceneW - 2 * d) * q, SceneH - d), _ => P(d, SceneH - d - (SceneH - 2 * d) * q) }; if (i == 0) paper.MoveTo(a); else paper.LineTo(a); } paper.Close();
        const float wx = 112, wy = 122, ww = 544, wh = 316; using var window = new SKPath(); window.AddRect(R(wx, wy, ww, wh)); using var sheet = paper.Op(window, SKPathOp.Difference); s.Drop(sheet, 4, 7, 8, C(0x000000, 0.6f)); s.Ink(sheet, (0f, C(0xf0dcae)), (0.5f, C(0xe6cc94)), (1f, C(0xd4b478)));
        c.Save(); c.ClipPath(sheet, SKClipOperation.Intersect, true); Grain(c, SceneW, SceneH, 553, 0.9f); s.Mist(C(0x7a4a1c), 0.42f, 210, 170, 554, P(0, 576), P(500, 60), 0.46f); s.Mist(C(0x7a4a1c), 0.38f, 190, 160, 555, P(768, 0), P(330, 420), 0.46f); foreach (var (x, y, r) in new[] { (694f, 500f, 44f), (62f, 76f, 34f) }) { using var ring = new SKPaint { Color = C(0x6a3c14, 0.30f), IsStroke = true, StrokeWidth = 5, IsAntialias = true }; c.DrawCircle(x, y, r, ring); } c.Restore();
        var ink = C(0x2a160a); using (var rim = new SKPaint { Color = C(0x3a2210, 0.85f), IsStroke = true, StrokeWidth = 4, IsAntialias = true }) c.DrawRect(R(wx - 6, wy - 6, ww + 12, wh + 12), rim); using (var rim = new SKPaint { Color = C(0x3a2210, 0.7f), IsStroke = true, StrokeWidth = 1.6f, IsAntialias = true }) c.DrawRect(R(wx - 12, wy - 12, ww + 24, wh + 24), rim);
        s.Worn(0.33f, 5, 556, () => { Text(c, "WANTED", "Rye", 176, 24, 416, 76, ink); foreach (int e in new[] { -1, 1 }) { Poly(c, ink, 384 + e * 256, 44, 384 + e * 256 + 5, 58, 384 + e * 256 + 19, 58, 384 + e * 256 + 8, 67, 384 + e * 256 + 12, 81, 384 + e * 256, 72, 384 + e * 256 - 12, 81, 384 + e * 256 - 8, 67, 384 + e * 256 - 19, 58, 384 + e * 256 - 5, 58); } });
        s.Worn(0.31f, 4, 557, () => { Text(c, "FOR GOALTENDER INTERFERENCE", "Rye", 150, 456, 468, 30, ink); Text(c, "REWARD: 2 MINUTES OF POWER PLAY", "Rye", 176, 500, 416, 24, ink); Text(c, "DOES NOT PASS.  DO NOT APPROACH.", "BarlowBold", 240, 536, 288, 13, ink); });
        foreach (var (x, y) in new[] { (34f, 32f), (734f, 34f), (36f, 542f), (732f, 540f) }) { s.Shade(x + 2, y + 4, 9, 7, 0.55f, 3); Dot(c, x, y, 7, C(0x4a4844)); Dot(c, x - 2, y - 2, 3.4f, C(0xb8b4ac)); }
    }

    // ---- 4: the line-up ----

    static void LineUp(Stage s, SKCanvas c)
    {
        Down(c, 0, 0, SceneW, SceneH, C(0xd8dcdc), C(0xaab0b2)); Grain(c, SceneW, SceneH, 561, 0.4f);
        // How tall everybody is, in pucks
        for (int i = 0; i < 13; i++) { float y = 20 + i * 44; bool big = i % 2 == 0; Rect(c, 0, y, SceneW, big ? 5 : 2, C(0x20262a, big ? 0.9f : 0.5f)); if (big) foreach (float x in new[] { 46f, 722f }) { Rect(c, x - 34, y - 15, 68, 34, C(0xc8cecf)); Text(c, (78 - i).ToString(), "BarlowBold", x - 28, y - 10, 56, 25, C(0x1a2024)); } } Text(c, "HEIGHT IN PUCKS", "BarlowBold", 264, 70, 240, 22, C(0x1a2024, 0.85f));
        s.Glow(P(384, 230), 420, C(0xffffff, 0.45f)); s.Dark(0.66f, 0.42f); s.Shade(384, 330, 150, 210, 0.15f, 40);
    }
    static void Slate(Stage s, SKCanvas c)
    {
        // The board everybody has to hold. It hangs on a chain
        foreach (int e in new[] { -1, 1 }) for (int i = 0; i < 9; i++) { using var link = Atlas.Line(i % 2 == 0 ? C(0x9aa0a4) : C(0x5c6266), 3.4f); c.Save(); c.Translate(384 + e * (190 - i * 0f), 356 + i * 9.4f); c.DrawOval(R(-3.4f, -6.4f, 6.8f, 12.8f), link); c.Restore(); }
        using var board = new SKPath(); board.AddRoundRect(R(162, 438, 444, 118), 9, 9); s.Drop(board, 0, 7, 9, C(0x000000, 0.6f)); s.Ink(board, (0f, C(0x26292c)), (1f, C(0x101214))); s.Edge(board, C(0x7c8286), 4f); c.Save(); c.ClipPath(board, SKClipOperation.Intersect, true); s.Mist(C(0xffffff), 0.13f, 160, 40, 562, P(160, 440), P(620, 600), 0.4f); c.Restore();
        s.Worn(0.30f, 3, 563, () => { Text(c, "PUCK CITY POLICE", "Graduate", 184, 450, 400, 28, C(0xf4f4ee)); Text(c, "2-5-14-2", "Graduate", 184, 486, 178, 28, C(0xf4f4ee)); Text(c, "12-30-27", "Graduate", 406, 486, 178, 28, C(0xf4f4ee)); Text(c, "TRIPPING, HOOKING, SMILING", "Graduate", 192, 524, 384, 20, C(0xf4f4ee)); });
    }

    // ---- 5: on the moon ----

    static void Orbit(Stage s, SKCanvas c)
    {
        s.Sky((0f, C(0x05061c)), (0.55f, C(0x140f3e)), (1f, C(0x2a1a58))); s.Mist(C(0x8a3ac8), 0.62f, 330, 210, 571, P(768, 0), P(120, 460), 0.46f, SKBlendMode.Screen); s.Mist(C(0x2a8ad8), 0.55f, 300, 190, 572, P(0, 160), P(620, 420), 0.46f, SKBlendMode.Screen); s.Specks(420, R(0, 0, SceneW, SceneH), 0.4f, 1.9f, C(0xffffff, 0.95f), 573); foreach (var (x, y, r) in new[] { (96f, 64f, 7f), (420f, 34f, 5f), (706f, 250f, 6f), (54f, 330f, 5f) }) s.Flare(P(x, y), r, C(0xdceaff, 0.9f), 0.8f);
        // Home
        c.Save(); using (var ball = new SKPath()) { ball.AddCircle(104, 196, 62); s.Glow(P(104, 196), 118, C(0x6ab8ff, 0.55f)); s.Ink(ball, C(0x1c62c4)); c.ClipPath(ball, SKClipOperation.Intersect, true); s.Mist(C(0x3aa04a), 1f, 74, 62, 574, P(60, 170), P(230, 330), 0.52f, SKBlendMode.SrcOver, 9f); s.Mist(C(0xffffff), 0.9f, 90, 26, 575, P(40, 130), P(250, 330), 0.5f, SKBlendMode.SrcOver, 4f); using var night = SKShader.CreateRadialGradient(P(80, 168), 112, [SKColors.Transparent, C(0x02030e, 0.25f), C(0x02030e, 0.96f)], [0.35f, 0.62f, 1f], SKShaderTileMode.Clamp); using var np = new SKPaint { Shader = night }; c.DrawRect(R(30, 120, 150, 150), np); } c.Restore();
        // A planet that is a puck, with a ring around it
        c.Save(); c.Translate(640, 116); c.RotateDegrees(-17); using (var ring = new SKPaint { IsStroke = true, StrokeWidth = 11, Color = C(0xffc870, 0.75f), IsAntialias = true }) using (var thin = new SKPaint { IsStroke = true, StrokeWidth = 3, Color = C(0xfff0c8, 0.85f), IsAntialias = true }) { c.DrawArc(R(-134, -30, 268, 60), 180, 180, false, ring); c.DrawArc(R(-150, -36, 300, 72), 180, 180, false, thin); s.Glow(P(0, 0), 130, C(0xff9a4a, 0.30f)); Oval(c, 0, 24, 74, 27, C(0x0c0b10)); Rect(c, -74, -14, 148, 38, C(0x14131a)); for (int i = 0; i < 46; i++) { float x = -73 + i * 3.2f; Line(c, x, -8, x + 3, 32 - 0.004f * x * x, C(0x3a3846, 0.75f), 1.1f); } Oval(c, 0, -14, 74, 27, C(0x3a3a46)); Oval(c, 0, -14, 50, 18, C(0x4a4a58)); Text(c, "PP", "Limelight", -17, -23, 34, 18, C(0xffd98a)); Glow(c, -36, -24, 60, C(0xffd0a0, 0.42f)); c.DrawArc(R(-134, -30, 268, 60), 0, 180, false, ring); c.DrawArc(R(-150, -36, 300, 72), 0, 180, false, thin); } c.Restore();
        s.Bloom(6, 0.25f, 0.6f);
    }
    static void Moon(Stage s, SKCanvas c)
    {
        // Dust and craters, and somebody was here before
        using var ground = new SKPath(); ground.MoveTo(-10, 600); ground.LineTo(-10, 474); for (int i = 0; i <= 40; i++) { float x = i / 40f * 788 - 10; ground.LineTo(x, 470 + 11 * MathF.Sin(i * 0.42f + 1f) + 6 * MathF.Sin(i * 1.1f) - 16 * MathF.Exp(-MathF.Pow((x - 90) / 70, 2))); } ground.LineTo(790, 600); ground.Close(); s.Drop(ground, 0, -4, 8, C(0x05061c, 0.5f)); s.Ink(ground, (0f, C(0xdcdce6)), (0.35f, C(0xa8a8b8)), (1f, C(0x5c5c70)));
        c.Save(); c.ClipPath(ground, SKClipOperation.Intersect, true); Grain(c, SceneW, SceneH, 576, 1.4f); foreach (var (x, y, r) in new[] { (236f, 516f, 40f), (424f, 548f, 58f), (610f, 508f, 34f), (706f, 556f, 46f), (120f, 562f, 36f), (330f, 494f, 17f), (520f, 494f, 14f) }) { Oval(c, x, y, r, r * 0.34f, C(0xeeeef6, 0.85f)); Oval(c, x + r * 0.04f, y + r * 0.03f, r * 0.9f, r * 0.29f, C(0x484858)); Oval(c, x + r * 0.10f, y + r * 0.09f, r * 0.76f, r * 0.20f, C(0x8a8a9a)); }
        s.Edge(ground, C(0xffffff, 0.8f), 3f, SKBlendMode.SrcOver, 1f); c.Restore();
        // A stick with a flag on it
        Line(c, 84, 476, 96, 330, C(0x2a1a0c), 8); Line(c, 84, 476, 96, 330, C(0xd8a860), 5); Pen(c, C(0x2a1a0c), 11, 85, 470, 72, 480, 50, 482); Pen(c, C(0xd8a860), 7, 85, 470, 72, 480, 50, 482); using var flag = new SKPath(); flag.MoveTo(95, 332); flag.CubicTo(118, 318, 136, 348, 166, 332); flag.LineTo(161, 382); flag.CubicTo(134, 398, 116, 368, 91, 382); flag.Close(); s.Drop(flag, 2, 4, 5, C(0x000000, 0.5f)); s.Ink(flag, (0f, C(0xe83a48)), (1f, C(0xa01626))); c.Save(); c.RotateDegrees(2, 128, 357); Text(c, "PUCK", "Righteous", 104, 344, 50, 24, C(0xffffff)); c.Restore();
        // The puck they came for
        s.Shade(560, 474, 34, 6, 0.6f, 3); Puck(c, 560, 460, 27, C(0x08080c), C(0x34343e));
        using (var p = Stage.Word("ONE SMALL SHIFT FOR A PLAYER", "Righteous", 214, 537, 430, 24, 0.03f)) { s.Edge(p, C(0x14122a), 8, SKBlendMode.SrcOver, 0f, true); s.Ink(p, C(0xffe08a)); }
    }

    // ---- 6: a postcard from the beach ----

    static void Seaside(Stage s, SKCanvas c)
    {
        const float sea = 296, sand = 372; s.Sky(0, sea, (0f, C(0x1a86d8)), (0.6f, C(0x74ccf0)), (1f, C(0xffeec8))); s.Glow(P(610, 92), 250, C(0xfff4c0, 0.95f)); Dot(c, 610, 92, 40, C(0xfffbe4));
        foreach (var (x, y, k) in new[] { (150f, 84f, 1f), (420f, 58f, 0.7f), (320f, 150f, 0.55f) }) { using var soft = new SKPaint { Color = C(0xffffff, 0.93f), IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 3f * k) }; foreach (var (dx, dy, r) in new[] { (-52f, 8f, 22f), (-22f, -6f, 32f), (18f, -2f, 28f), (50f, 10f, 20f) }) c.DrawOval(x + dx * k, y + dy * k, r * k * 1.25f, r * k * 0.8f, soft); }
        s.Sky(sea, sand + 10, (0f, C(0x0c78b4)), (0.6f, C(0x18a8c8)), (1f, C(0x8ae4dc))); for (int i = 0; i < 46; i++) { float y = sea + 4 + (sand - sea - 14) * Model.Random(i, 581), x = SceneW * Model.Random(i, 582), l = 16 + 70 * Model.Random(i, 583) * (y - sea + 20) / 90; Line(c, x, y, x + l, y, C(0xffffff, 0.30f + 0.35f * Model.Random(i, 584)), 1.6f); } s.Glow(P(610, sea + 14), 170, C(0xfff8d8, 0.7f), SKBlendMode.Screen, 0.22f);
        s.Sky(sand, SceneH, (0f, C(0xf6dca0)), (0.3f, C(0xf0cc84)), (1f, C(0xd8a45c))); using (var foam = new SKPath()) { foam.MoveTo(-10, sand + 4); for (int i = 0; i <= 24; i++) foam.LineTo(i * 34 - 10, sand + 4 + 5 * MathF.Sin(i * 0.9f)); foam.LineTo(800, sand - 12); foam.LineTo(-10, sand - 12); foam.Close(); s.Ink(foam, C(0xffffff, 0.92f)); } s.Specks(500, R(0, sand + 10, SceneW, 200), 0.5f, 1.6f, C(0x9a6a30, 0.5f), 585, 0f, SKBlendMode.SrcOver);
        // Somebody drives his machine up and down until there is ice
        var at = s.Standing("resurfacer-machine", 92, 440, 150); s.Shade(92, 440, 82, 9, 0.42f, 6); s.Photo("resurfacer-machine", 1f, Stage.Grade(1.1f, 2.7f, 2.9f, 3.3f, 0.9f, 0.10f), SKBlendMode.SrcOver, 0, -1, at);
        // Palms
        foreach (var (x, top, lean) in new[] { (724f, 84f, -46f), (668f, 170f, 36f) }) Palm(c, x, 430, top, lean);
        // The umbrella nobody needs
        c.Save(); c.Translate(196, 384); c.RotateDegrees(-9); Line(c, 0, 40, 0, -66, C(0xf4f0e6), 5); for (int i = 0; i < 6; i++) { using var part = new SKPath(); float a = -60 + i * 20, b = a + 20; part.MoveTo(0, -108); part.QuadTo(a * 0.9f, -102, a, -62); part.QuadTo((a + b) / 2, -70, b, -62); part.QuadTo(b * 0.9f, -102, 0, -108); part.Close(); s.Ink(part, i % 2 == 0 ? C(0xe8384a) : C(0xfdf6e8)); } c.Restore();
        s.Bloom(7, 0.16f, 0.74f);
    }
    static void Palm(SKCanvas c, float x, float foot, float top, float lean)
    {
        using var trunk = new SKPath(); trunk.MoveTo(x - 11, foot); trunk.CubicTo(x - 9, foot - (foot - top) * 0.4f, x + lean * 0.4f - 7, top + (foot - top) * 0.3f, x + lean - 5, top); trunk.LineTo(x + lean + 6, top); trunk.CubicTo(x + lean * 0.4f + 8, top + (foot - top) * 0.3f, x + 9, foot - (foot - top) * 0.4f, x + 13, foot); trunk.Close(); using (var p = Atlas.Fill(C(0x8a5c34))) c.DrawPath(trunk, p); c.Save(); c.ClipPath(trunk, SKClipOperation.Intersect, true); for (float y = top; y < foot; y += 11) Line(c, x - 60, y + 4, x + 70, y - 2, C(0x4a2c14, 0.6f), 2.4f); c.Restore();
        float hx = x + lean, hy = top; for (int i = 0; i < 9; i++) { float a = (-172 + i * 20.5f) * MathF.PI / 180f, l = 92 + 14 * MathF.Sin(i * 2.3f), ex = hx + MathF.Cos(a) * l, ey = hy + MathF.Sin(a) * l * 0.55f + 34, mx = hx + MathF.Cos(a) * l * 0.55f, my = hy + MathF.Sin(a) * l * 0.95f - 6; using var leaf = new SKPath(); leaf.MoveTo(hx, hy); leaf.QuadTo(mx, my - 11, ex, ey); leaf.QuadTo(mx, my + 13, hx, hy); using var p = Atlas.Fill(i % 2 == 0 ? C(0x1f8a3c) : C(0x34a84a)); c.DrawPath(leaf, p); for (int k = 1; k < 9; k++) { float t = k / 9f, u = 1 - t, px = u * u * hx + 2 * u * t * mx + t * t * ex, py = u * u * hy + 2 * u * t * my + t * t * ey; Line(c, px, py, px + 3, py + 15 * MathF.Sin(t * MathF.PI) + 4, C(0x1a7434), 2.6f); } } foreach (var (dx, dy) in new[] { (-7f, 6f), (6f, 8f), (0f, 13f) }) Dot(c, hx + dx, hy + dy, 7, C(0x5a3818));
    }
    static void Postcard(Stage s, SKCanvas c)
    {
        // White round it, as cards had, and big letters with a picture in them
        using var all = new SKPath(); all.AddRect(R(0, 0, SceneW, SceneH)); using var hole = new SKPath(); hole.AddRoundRect(R(16, 16, SceneW - 32, SceneH - 32), 9, 9); using var rim = all.Op(hole, SKPathOp.Difference); s.Ink(rim, C(0xfdf8ec)); s.Edge(hole, C(0x3a2a1c, 0.35f), 1.4f);
        c.Save(); c.RotateDegrees(-4, 200, 60); using (var p = Stage.Word("Greetings from", "Lobster", 40, 34, 260, 52)) { s.Edge(p, C(0x14406a), 9, SKBlendMode.SrcOver, 0f, true); s.Ink(p, C(0xffffff)); } c.Restore();
        using (var p = Stage.Word("THE CREASE", "Slab", 66, 440, 636, 96, 0.01f)) { for (int i = 9; i > 0; i--) { c.Save(); c.Translate(i * 0.9f, i * 0.9f); s.Edge(p, C(0x8a1420), 7, SKBlendMode.SrcOver, 0f, true); c.Restore(); } s.Edge(p, C(0xffffff), 9, SKBlendMode.SrcOver, 0f, true); c.Save(); c.ClipPath(p, SKClipOperation.Intersect, true); s.Sky(436, 540, (0f, C(0xffe07a)), (0.5f, C(0xff9a3a)), (0.52f, C(0x2a9cd0)), (0.72f, C(0x1a78b0)), (1f, C(0x0e4c7c))); for (int i = 0; i < 22; i++) Line(c, 60 + 650 * Model.Random(i, 591), 494 + 40 * Model.Random(i, 592), 90 + 650 * Model.Random(i, 591), 494 + 40 * Model.Random(i, 592), C(0xffffff, 0.5f), 1.6f); s.Sky(490, 496, (0f, C(0xffffff, 0f)), (1f, C(0xffffff, 0.4f))); c.Restore(); s.Cut(p, 1.1f, C(0xffffff, 0.7f), C(0x5a1a10, 0.5f)); }
    }

    // ---- 7: giants over the city ----

    static void Metropolis(Stage s, SKCanvas c)
    {
        s.Sky((0f, C(0x12082c)), (0.42f, C(0x5a1a58)), (0.72f, C(0xe0563c)), (1f, C(0xffc060))); s.Glow(P(384, 520), 620, C(0xffb050, 0.6f)); s.Specks(110, R(0, 0, SceneW, 200), 0.4f, 1.6f, C(0xffffff, 0.8f), 601); s.Mist(C(0x2a0a34), 0.8f, 260, 90, 602, P(384, 0), P(384, 520), 0.46f);
        foreach (var (x, to, w) in new[] { (110f, 20f, 44f), (300f, 420f, 38f), (690f, 560f, 48f) }) s.Shaft(P(x, 560), 7, P(to, -60), w, C(0xfff0c8, 0.40f), 7);
        // Someone is bigger still, and far away; a blimp keeps its distance
        var at = s.Standing("giant-goalie", 654, 566, 452); s.Photo("giant-goalie", 0.96f, Stage.Grade(0.72f, 0.72f, 0.44f, 0.52f, 1.05f, 0.05f), SKBlendMode.SrcOver, 1.1f, 1.1f, at); c.Save(); c.Translate(112, 104); c.RotateDegrees(-5); Poly(c, C(0x5a3a5c), 60, -4, 98, -30, 92, 0, 98, 28, 60, 6); Oval(c, 0, 0, 84, 28, C(0x6a4668)); s.Glow(P(-14, -14), 78, C(0xffc090, 0.55f), SKBlendMode.Screen, 0.36f); s.Glow(P(0, 22), 70, C(0x1a0a20, 0.5f), SKBlendMode.Multiply, 0.3f); Round(c, -20, 26, 40, 11, 4, C(0x1a0e20)); Text(c, "GAME NIGHT", "BarlowBold", -56, -8, 112, 16, C(0xffe6a8)); c.Restore();
        // Towers far back
        Skyline(c, 604, 330, 470, 26, 0x3a1438u, 0x5a2048u, 0.16f, 611); Skyline(c, 604, 410, 500, 34, 0x220c2au, 0x3a1638u, 0.22f, 612); s.Bloom(7, 0.18f, 0.68f);
    }
    static void Skyline(SKCanvas c, float foot, float low, float high, float wide, uint top, uint bottom, float lit, int seed)
    {
        float x = -10; int i = 0; while (x < SceneW + 10) { float w = wide * (0.8f + 1.1f * Model.Random(i, seed)), y = low + (high - low) * Model.Random(i, seed + 1); Down(c, x, y, w, foot - y, C(top), C(bottom)); int kind = (int)(Model.Random(i, seed + 2) * 4f); if (kind == 0) { Rect(c, x + w / 2 - 1.2f, y - 22, 2.4f, 22, C(top)); Dot(c, x + w / 2, y - 22, 2.2f, C(0xff4a3a)); } else if (kind == 1) { Rect(c, x + w * 0.18f, y - 9, w * 0.64f, 9, C(top)); Rect(c, x + w * 0.34f, y - 16, w * 0.32f, 8, C(top)); } else if (kind == 2) Poly(c, C(top), x, y, x + w / 2, y - 18, x + w, y); for (float wy = y + 7; wy < foot; wy += 9) for (float wx = x + 5; wx < x + w - 6; wx += 7.5f) if (Model.Random((int)(wx * 7 + wy * 131), seed + 3) < lit) Rect(c, wx, wy, 3.8f, 5.2f, C(Model.Random((int)(wx * 5 + wy * 17), seed + 4) < 0.7f ? 0xffd880u : 0xfff4d0u)); x += w + 1; i++; }
    }
    static void Rooftops(Stage s, SKCanvas c)
    {
        // Their knees are behind the houses, and down there they run
        Skyline(c, 600, 452, 512, 46, 0x140a1eu, 0x2a1428u, 0.34f, 613); s.Sky(516, 576, (0f, C(0x1a0c1e, 0f)), (0.35f, C(0x2a1424, 0.92f)), (1f, C(0x140810)));
        for (int i = 0; i < 5; i++) { float x = 60 + i * 164; s.Glow(P(x, 548), 62, C(0xffc060, 0.55f)); Line(c, x, 578, x, 530, C(0x0c0610), 3); Dot(c, x, 528, 4.6f, C(0xfff2c8)); }
        var b = s.Bounds("giant-crowd"); float k = 94f / b.Height; for (int i = 0; i < 4; i++) { c.Save(); float x = 98 + i * 190; c.Translate(x, 578); if (i % 2 == 1) c.Scale(-1, 1); s.Photo("giant-crowd", 1f, Stage.Grade(0.95f, 0.86f, 0.78f, 0.84f, 1.05f), SKBlendMode.SrcOver, 0, -1, SKRect.Create(-b.MidX * k, -b.Bottom * k + 6, 1008 * k, 1494 * k)); c.Restore(); }
        using var p = Stage.Word("TOO BIG FOR THE RINK!", "Bangers", 164, 14, 440, 54, 0.02f); s.Drop(p, 0, 4, 6, C(0x000000, 0.7f)); s.Edge(p, C(0x3a0820), 8, SKBlendMode.SrcOver, 0f, true); s.Ink(p, (0f, C(0xfff6b0)), (1f, C(0xffb02a)));
    }

    // ---- 8: the penalty box ----

    static void Cell(Stage s, SKCanvas c)
    {
        Rect(c, 0, 0, SceneW, SceneH, C(0x1a2030)); s.Sky((0f, C(0x34425e)), (0.6f, C(0x5a6c8e)), (1f, C(0x2a3448))); for (int row = 0; row < 16; row++) for (int i = -1; i < 11; i++) { float x = i * 76 + (row % 2) * 38, y = row * 38 + 2; Round(c, x + 1.5f, y + 1.5f, 73, 35, 2, C(0xffffff, 0.02f + 0.07f * Model.Random(i * 13 + row, 621))); Line(c, x, y, x + 76, y, C(0x0a0e18, 0.55f), 2.2f); Line(c, x, y, x, y + 38, C(0x0a0e18, 0.55f), 2.2f); }
        s.Glow(P(384, -20), 560, C(0xffe0a0, 0.62f)); s.Shaft(P(384, -60), 40, P(384, 640), 330, C(0xffe6b0, 0.34f), 22);
        // How long it lasts; and those before counted the days
        c.Save(); c.Translate(384, 62); Round(c, -92, -42, 184, 84, 8, C(0x07090c)); Frame(c, -92, -42, 184, 84, 8, C(0x7e8ca4), 3f); Down(c, -83, -33, 166, 66, C(0x160606), C(0x090303)); Digits(s, "2:00", 0, 24, 54, C(0xff2a18)); c.Restore(); s.Glow(P(384, 62), 230, C(0xff2a18, 0.40f));
        foreach (var (x, y, n) in new[] { (92f, 150f, 9), (668f, 196f, 7), (60f, 330f, 5) }) for (int i = 0; i < n; i++) { float gx = x - 36 + i % 5 * 11 + i / 5 * 66; if (i % 5 == 4) Line(c, gx - 50, y + 27, gx - 3, y + 3, C(0xe8ecf4, 0.75f), 3f); else Line(c, gx, y, gx + 1.5f, y + 30, C(0xe8ecf4, 0.75f), 3f); } c.Save(); c.RotateDegrees(-5, 676, 330); Write(c, "I was", "Marker", 676, 322, 24, C(0xe8ecf4, 0.75f)); Write(c, "offside", "Marker", 676, 350, 24, C(0xe8ecf4, 0.75f)); c.Restore();
        s.Dark(0.5f, 0.45f);
    }
    static void CellBars(Stage s, SKCanvas c)
    {
        // So far apart that a head fits between two of them, one as well as two
        void Bar(float x0, float y0, float x1, float y1, float w, bool upright) { using (var shade = new SKPaint { Color = SKColors.Black.WithAlpha(120), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 6) }) c.DrawRect(upright ? R(x0 - w / 2 + 9, y0, w, y1 - y0) : R(x0, y0 - w / 2 + 11, x1 - x0, w), shade); using var g = upright ? SKShader.CreateLinearGradient(P(x0 - w / 2, 0), P(x0 + w / 2, 0), [C(0x0c0e12), C(0x8a94a4), C(0x343a46), C(0x05060a)], [0f, 0.28f, 0.6f, 1f], SKShaderTileMode.Clamp) : SKShader.CreateLinearGradient(P(0, y0 - w / 2), P(0, y0 + w / 2), [C(0x20242c), C(0x9aa4b4), C(0x3a404c), C(0x05060a)], [0f, 0.25f, 0.6f, 1f], SKShaderTileMode.Clamp); using var p = new SKPaint { Shader = g, IsAntialias = true }; c.DrawRect(upright ? R(x0 - w / 2, y0, w, y1 - y0) : R(x0, y0 - w / 2, x1 - x0, w), p); }
        for (int i = -2; i <= 2; i++) if (i != 0) { float x = 384 + (i > 0 ? i - 0.5f : i + 0.5f) * 158; Bar(x, 0, x, SceneH, 17, true); } foreach (float x in new[] { 384 - 2.5f * 158 + 6, 384 + 2.5f * 158 - 6 }) Bar(x, 0, x, SceneH, 17, true); foreach (float y in new[] { 14f, 446f }) Bar(0, y, SceneW, y, 22, false);
        // The sign on it
        using var plate = new SKPath(); plate.AddRoundRect(R(150, 462, 468, 96), 8, 8); s.Drop(plate, 0, 7, 9, C(0x000000, 0.65f)); s.Ink(plate, (0f, C(0xfdf6e0)), (1f, C(0xe6d8b0))); s.Edge(plate, C(0xc22030), 6f); Text(c, "PENALTY BOX", "Graduate", 176, 474, 416, 38, C(0xc22030)); Text(c, "TWO MINUTES FOR BEING TOO HANDSOME", "BarlowBold", 180, 524, 408, 20, C(0x2a1a14)); foreach (float x in new[] { 163f, 605f }) foreach (float y in new[] { 475f, 545f }) { Dot(c, x, y, 4, C(0x6a6458)); Dot(c, x - 1, y - 1, 1.8f, C(0xe8e4d8)); }
    }

    // ---- 9: line mates ----

    static SKPath Heart(float x, float y, float w, float h) { var p = new SKPath(); p.MoveTo(x, y + h * 0.5f); p.CubicTo(x - w * 0.20f, y + h * 0.33f, x - w * 0.52f, y + h * 0.10f, x - w * 0.5f, y - h * 0.18f); p.CubicTo(x - w * 0.48f, y - h * 0.56f, x - w * 0.10f, y - h * 0.60f, x, y - h * 0.28f); p.CubicTo(x + w * 0.10f, y - h * 0.60f, x + w * 0.48f, y - h * 0.56f, x + w * 0.5f, y - h * 0.18f); p.CubicTo(x + w * 0.52f, y + h * 0.10f, x + w * 0.20f, y + h * 0.33f, x, y + h * 0.5f); p.Close(); return p; }
    static void Hearts(Stage s, SKCanvas c)
    {
        s.Sky((0f, C(0xffc6d4)), (0.55f, C(0xff9ab4)), (1f, C(0xe85a84))); s.Glow(P(384, 250), 440, C(0xfff2ec, 0.75f)); for (int i = 0; i < 34; i++) { float x = SceneW * Model.Random(i, 631), y = SceneH * Model.Random(i, 632), r = 16 + 46 * Model.Random(i, 633); c.Save(); c.RotateDegrees(-24 + 48 * Model.Random(i, 634), x, y); using var h = Heart(x, y, r, r * 0.92f); s.Ink(h, C(i % 3 == 0 ? 0xffffffu : i % 3 == 1 ? 0xff5a8au : 0xffd8e2u, 0.34f), SKBlendMode.SrcOver, 1f + 3f * Model.Random(i, 635)); c.Restore(); }
        s.Specks(130, R(0, 0, SceneW, SceneH), 0.6f, 2.6f, C(0xffffff, 0.8f), 636);
    }
    static void Sweethearts(Stage s, SKCanvas c)
    {
        using var all = new SKPath(); all.AddRect(R(-20, -20, SceneW + 40, SceneH + 40)); using var hole = Heart(384, 270, 690, 470); using var paper = all.Op(hole, SKPathOp.Difference); s.Drop(paper, 0, 6, 12, C(0x5a0a24, 0.6f)); s.Ink(paper, (0f, C(0xd81e4a)), (1f, C(0x9a0c30)));
        c.Save(); c.ClipPath(paper, SKClipOperation.Intersect, true); for (int j = 0; j < 14; j++) for (int i = 0; i < 18; i++) { using var h = Heart(i * 46 + (j % 2) * 23, j * 44 + 12, 15, 14); s.Ink(h, C(0xff7a9a, 0.34f)); } s.Dark(0.35f, 0.5f, 0.5f, 0.5f, C(0x3a0214)); c.Restore();
        // Lace around it
        using (var m = new SKPathMeasure(hole)) for (float q = 0; q < m.Length; q += 17.5f) { m.GetPosition(q, out var a); Dot(c, a.X, a.Y, 11, C(0xfff4f2)); } s.Edge(hole, C(0xfff4f2), 13f); using (var m = new SKPathMeasure(hole)) for (float q = 0; q < m.Length; q += 17.5f) { m.GetPosition(q, out var a); Dot(c, a.X, a.Y, 3.4f, C(0xd81e4a)); } s.Edge(hole, C(0xe8bc62), 2.4f);
        using (var ribbon = new SKPath()) { ribbon.MoveTo(122, 486); ribbon.QuadTo(384, 528, 646, 486); ribbon.LineTo(646, 536); ribbon.QuadTo(384, 578, 122, 536); ribbon.Close(); foreach (int e in new[] { -1, 1 }) Poly(c, C(0xb8902e), 384 + e * 238, 500, 384 + e * 330, 478, 384 + e * 306, 508, 384 + e * 330, 534, 384 + e * 238, 554); s.Drop(ribbon, 0, 5, 7, C(0x3a0214, 0.6f)); s.Ink(ribbon, (0f, C(0xfff0c4)), (0.5f, C(0xf0c667)), (1f, C(0xd49a3a))); using var font = new SKFont(Atlas.Face("Pacifico"), 34) { Subpixel = true, Edging = SKFontEdging.Antialias }; using var line = new SKPath(); line.MoveTo(140, 526); line.QuadTo(384, 566, 628, 526); using var ink = Atlas.Fill(C(0x8a1230)); c.DrawTextOnPath("Line mates forever", line, new SKPoint(0, 0), SKTextAlign.Center, font, ink); }
        // An arrow with a blade
        c.Save(); c.Translate(704, 96); c.RotateDegrees(-32); Line(c, -76, 0, 40, 0, C(0x5a3010), 8); Line(c, -76, 0, 40, 0, C(0xe8b870), 5); Pen(c, C(0x5a3010), 13, 40, 0, 56, 8, 72, 8); Pen(c, C(0xe8b870), 8, 40, 0, 56, 8, 72, 8); for (int i = 0; i < 4; i++) foreach (int e in new[] { -1, 1 }) Line(c, -72 + i * 8, 0, -84 + i * 8, e * 13, C(0xffffff), 3.4f); c.Restore();
        foreach (var (x, y, k) in new[] { (62f, 74f, 60f), (112f, 122f, 32f) }) { c.Save(); c.RotateDegrees(-14, x, y); using var h = Heart(x, y, k, k * 0.92f); s.Drop(h, 0, 4, 5, C(0x3a0214, 0.6f)); s.Ink(h, (0f, C(0xffb0c4)), (1f, C(0xff4a78))); s.Cut(h, 1.4f, C(0xffffff, 0.8f), C(0x8a0a30, 0.5f)); c.Restore(); }
    }
}

using System.Numerics;
using SkiaSharp;

/// <summary>
/// What the big screen shows while no film runs. The people are the game's own, photographed in the game (studio/), and
/// the snacks are the ones from the snack bar.
/// </summary>
sealed partial class Art
{
    const float SlideW = 1280f, SlideH = 720f;

    /// <summary>All four in one picture. look: where to put each on its own, to look at.</summary>
    public static void Slides(string file, string look = null)
    {
        Action<Stage, SKCanvas>[] all = [Welcome, YouPick, SnackBar, GoalHorns]; var made = new SKImage[all.Length];
        Parallel.For(0, all.Length, i => { using var s = new Stage(2560, 1440, SlideW, SlideH); all[i](s, s.C); made[i] = s.Taken(); });
        using var bitmap = new SKBitmap(new SKImageInfo(4096, 2048, SKColorType.Rgba8888, SKAlphaType.Premul)); using (var c = new SKCanvas(bitmap)) for (int i = 0; i < made.Length; i++) c.DrawImage(made[i], R(i % 2 * 2048, i / 2 * 1024, 2048, 1024), new SKSamplingOptions(SKCubicResampler.Mitchell));
        if (file != null) Img.From(bitmap).Save(file);
        for (int i = 0; i < made.Length; i++) { if (look != null) { using var data = made[i].Encode(SKEncodedImageFormat.Png, 100); using var f = File.Create(Path.Combine(look, "slide-" + i + ".png")); data.SaveTo(f); } made[i].Dispose(); }
    }

    /// <summary>The house's golden letters.</summary>
    static void Golden(Stage s, string text, string face, float x, float y, float w, float h, float spacing = 0f)
    {
        using var p = Stage.Word(text, face, x, y, w, h, spacing); float k = p.TightBounds.Height; s.Drop(p, 0, k * 0.07f, k * 0.09f, C(0x000000, 0.80f)); s.Edge(p, C(0x3a1002), MathF.Max(3f, k * 0.075f), SKBlendMode.SrcOver, 0f, true);
        s.Ink(p, (0f, C(0xfff8dc)), (0.40f, C(0xf9d680)), (0.50f, C(0xd59a38)), (0.58f, C(0xf0bf5c)), (1f, C(0xffedb8))); s.Cut(p, MathF.Max(0.7f, k * 0.012f), C(0xffffff, 0.75f), C(0x7a4208, 0.7f));
    }
    static void Script(Stage s, string text, string face, float x, float y, float w, float h, SKColor color) { using var p = Stage.Word(text, face, x, y, w, h); s.Drop(p, 0, 4, 6, C(0x000000, 0.75f)); s.Ink(p, color); }

    /// <summary>Velvet in folds, from one height to another.</summary>
    static void Velvet(SKCanvas c, float x0, float x1, float top, float bottom, SKColor deep, SKColor full, SKColor lit, int seed, float wide = 52f)
    {
        c.Save(); c.ClipRect(new SKRect(x0, top, x1, bottom)); for (float x = x0 - 20f; x < x1; )
        {
            float w = wide * (0.62f + 0.8f * Model.Random((int)(x * 3f), seed)), at = 0.28f + 0.3f * Model.Random((int)(x * 3f), seed + 1); using var g = SKShader.CreateLinearGradient(P(x, 0), P(x + w, 0), [deep, full, lit, full, deep], [0f, at * 0.62f, at, at + (1f - at) * 0.42f, 1f], SKShaderTileMode.Clamp); using var p = new SKPaint { Shader = g }; c.DrawRect(x, top, w + 0.6f, bottom - top, p); x += w;
        }
        c.Restore();
    }

    static void Welcome(Stage s, SKCanvas c)
    {
        const float floor = 596f, him = 968f;
        // The curtain is down, the footlights are on
        Velvet(c, 0, 1280, 0, floor, C(0x2c0308), C(0x8e1220), C(0xc62a38), 311); s.Sky(0, floor, (0f, C(0x140104, 0.72f)), (0.45f, C(0x140104, 0.30f)), (0.8f, C(0x140104, 0f)), (1f, C(0x140104, 0.10f))); s.Glow(P(him, 330), 520, C(0xff9a4a, 0.42f));
        // Boards, with what stands on them in their varnish
        s.Sky(floor, 720, (0f, C(0x9a5424)), (0.22f, C(0x6e3514)), (1f, C(0x200c05))); for (int i = -30; i <= 30; i++) Line(c, 640 + i * 38, floor, 640 + i * 66, 720, C(0x230c04, 0.80f), 1.5f); Rect(c, 0, floor - 3, 1280, 5, C(0x1a0503, 0.8f));
        s.Shaft(P(300, -90), 16, P(him, floor + 24), 250, C(0xfff0cc, 0.34f), 16); s.Glow(P(him, floor + 30), 330, C(0xffe0a0, 0.75f), SKBlendMode.Screen, 0.17f); s.Glow(P(him, 330), 300, C(0xffe2a8, 0.55f));
        var at = s.Standing("hattrick-man", him, floor + 56, 444); var down = SKRect.Create(at.Left, 0, at.Width, at.Height); float foot = floor + 56;
        s.Fading(foot - 4, foot + 74, () => { c.Save(); c.Translate(0, 2 * foot - 6); c.Scale(1, -1); s.Photo("hattrick-man", 0.42f, Stage.Grade(1f, 0.9f, 0.7f, 0.6f), SKBlendMode.SrcOver, 2.2f, 1.2f, at); c.Restore(); });
        s.Shade(him, foot - 4, 176, 13, 0.62f, 9); s.Photo("hattrick-man", 0.55f, Stage.Between(C(0x000000), C(0x000000)), SKBlendMode.SrcOver, 14, 14, SKRect.Create(at.Left + 20, at.Top + 14, at.Width, at.Height)); s.Photo("hattrick-man", 1f, Stage.Grade(1.08f, 1.07f, 1.0f, 0.92f, 1.08f), SKBlendMode.SrcOver, 0, -1, at);
        // Three pucks that he makes fly
        var fly = Around(s, "hattrick-pucks", him, 202, 460); foreach (var (x, y) in new[] { (him - 189f, 238f), (him, 162f), (him + 189f, 238f) }) s.Glow(P(x, y), 84, C(0xffcf6a, 0.62f));
        s.Photo("hattrick-pucks", 1f, Stage.Grade(1f, 1.1f, 1.03f, 0.95f, 1.12f), SKBlendMode.SrcOver, 0, -1, fly);
        s.Specks(150, R(560, 30, 700, 590), 0.5f, 2.0f, C(0xffe2b0, 0.8f), 313);
        // Lamps along the edge
        for (int i = 0; i < 21; i++) { float x = 40 + i * 60; s.Glow(P(x, 700), 74, C(0xffc068, 0.62f)); Oval(c, x, 712, 19, 12, C(0x1c0b06)); Oval(c, x, 703, 11, 10, C(0xfff4cf)); }
        // A pelmet with a golden fringe
        for (int layer = 0; layer < 2; layer++) for (int i = 0; i < 6 - layer; i++)
        {
            float w = 1280f / 5f, x = i * w - w / 2f + (layer == 1 ? w / 2f : 0f), deepest = layer == 0 ? 96f : 84f; using var swag = new SKPath(); swag.MoveTo(x, -10); swag.LineTo(x + w, -10); swag.CubicTo(x + w * 0.92f, deepest * 0.75f, x + w * 0.70f, deepest, x + w / 2f, deepest); swag.CubicTo(x + w * 0.30f, deepest, x + w * 0.08f, deepest * 0.75f, x, -10); swag.Close(); s.Drop(swag, 0, 9, 9, C(0x000000, 0.6f));
            c.Save(); c.ClipPath(swag, SKClipOperation.Intersect, true); s.Sky(-10, deepest, (0f, C(0x3a040a)), (0.7f, C(0xa01626)), (1f, C(0xd23a46))); for (int f = 1; f < 6; f++) { using var fold = new SKPath(); float d = deepest * f / 6f; fold.MoveTo(x, -10 - 6 * (6 - f)); fold.CubicTo(x + w * 0.2f, d * 1.18f, x + w * 0.8f, d * 1.18f, x + w, -10 - 6 * (6 - f)); s.Edge(fold, C(0x2a0207, 0.55f), 6f, SKBlendMode.SrcOver, 3f); c.Save(); c.Translate(0, 5); s.Edge(fold, C(0xff7a72, 0.28f), 2.5f, SKBlendMode.SrcOver, 1.6f); c.Restore(); } c.Restore();
            using var rim = new SKPath(); rim.MoveTo(x + w, -10); rim.CubicTo(x + w * 0.92f, deepest * 0.75f, x + w * 0.70f, deepest, x + w / 2f, deepest); rim.CubicTo(x + w * 0.30f, deepest, x + w * 0.08f, deepest * 0.75f, x, -10); using (var m = new SKPathMeasure(rim)) for (float q = 0; q < m.Length; q += 3.4f) { m.GetPosition(q, out var a); if (a.Y > 2) Line(c, a.X, a.Y - 1, a.X + 0.8f * MathF.Sin(q), a.Y + 14, C(((int)(q / 3.4f) & 1) == 0 ? 0xe8b24cu : 0xa8701eu), 2.6f); } s.Edge(rim, C(0xf6cf74), 4.6f); s.Edge(rim, C(0x8a5a14), 1.1f);
        }
        s.Bloom(8, 0.24f, 0.66f); s.Dark(0.55f, 0.55f);
        using (var p = Stage.Word("WELCOME TO THE", "Federo", 92, 168, 520, 42, 0.16f)) { s.Drop(p, 0, 3, 5, C(0x000000, 0.8f)); s.Ink(p, C(0xffe9bd)); }
        Golden(s, "PUCK", "Limelight", 92, 232, 520, 124, 0.05f); Golden(s, "PALACE", "Limelight", 72, 374, 560, 112, 0.03f); Script(s, "The coolest seats in town", "Pacifico", 122, 512, 460, 60, C(0xffe3a8)); s.Film(0.05f, 21);
    }
    /// <summary>So that what is in a photo is in the middle of there, so wide.</summary>
    static SKRect Around(Stage s, string photo, float x, float y, float width) { var b = s.Bounds(photo); var all = s.Size(photo); float k = width / b.Width; return SKRect.Create(x - b.MidX * k, y - b.MidY * k, all.Width * k, all.Height * k); }

    static void YouPick(Stage s, SKCanvas c)
    {
        // The hall as the screen sees it: dark, and over everybody's heads the light of the projector
        s.Sky((0f, C(0x052a35)), (0.5f, C(0x07303c)), (1f, C(0x020b0f))); c.Save(); using (var soft = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(5, 5) }) { c.SaveLayer(soft); Rays(c, 640, -60, 1500, 34, C(0x6fd6ea, 0.17f), 0.05f); c.Restore(); } c.Restore(); s.Glow(P(640, -40), 760, C(0x8fe8fa, 0.48f)); s.Mist(C(0xa8eefc), 0.34f, 300, 120, 321, P(640, 0), P(640, 760), 0.44f, SKBlendMode.Screen);
        // Those further back
        for (int row = 0; row < 2; row++) for (int i = 0; i < 9; i++) { float x = 640 + (i - 4 + (row == 0 ? 0.5f : 0f)) * (150 + row * 34), foot = 634 + row * 40; int who = 1 + (i * 3 + row * 2) % 5; Seat(s, c, x, foot - 96 - row * 14, 92 + row * 22, C(0x10060a)); if (Model.Random(i + row * 11, 323) < 0.8f) s.Photo("line-" + who, 1f, Stage.Grade(0.45f, 0.13f + row * 0.09f, 0.21f + row * 0.11f, 0.26f + row * 0.13f), SKBlendMode.SrcOver, 2.4f - row, -1, s.Standing("line-" + who, x, foot, 172 + row * 40)); }
        s.Sky(430, 720, (0f, C(0x031318, 0f)), (1f, C(0x020b0f, 0.55f))); s.Bloom(8, 0.18f, 0.68f); s.Dark(0.5f, 0.6f); Deco(c, 30, 26, SlideW - 60, SlideH - 52, C(0xe8bc62), 1.7f);
        // The best seats: whoever came first
        for (int i = 0; i < 5; i++) { float x = 128 + i * 256; Seat(s, c, x, 536, 214, C(0x7a1220)); }
        for (int i = 0; i < 5; i++) { float x = 128 + i * 256; int who = new[] { 2, 5, 1, 4, 3 }[i]; var at = s.Standing("line-" + who, x, 768, 336); s.Photo("line-" + who, 0.5f, Stage.Between(C(0x000000), C(0x000000)), SKBlendMode.SrcOver, 10, 10, SKRect.Create(at.Left, at.Top + 10, at.Width, at.Height)); s.Photo("line-" + who, 1f, Stage.Grade(0.96f, 0.92f, 1.0f, 1.06f, 1.05f), SKBlendMode.SrcOver, 0, -1, at); }
        foreach (var (x, what, high) in new[] { (92f, "snack-red", 196f), (384f, "snack-popcorn", 166f), (708f, "snack-fizz", 196f), (884f, "snack-popcorn", 166f), (1190f, "snack-blue", 196f) }) { var at = s.Standing(what, x, 726, high); s.Photo(what, 0.6f, Stage.Between(C(0x000000), C(0x000000)), SKBlendMode.SrcOver, 8, 8, SKRect.Create(at.Left + 4, at.Top + 6, at.Width, at.Height)); s.Photo(what, 1f, Stage.Grade(1f, 0.97f, 1.0f, 1.03f), SKBlendMode.SrcOver, 0, -1, at); }
        s.Sky(600, 720, (0f, C(0x020b0f, 0f)), (1f, C(0x020b0f, 0.45f)));
        Golden(s, "WHAT ARE WE WATCHING?", "Limelight", 150, 66, 980, 72); Script(s, "You pick.", "Pacifico", 520, 142, 240, 62, C(0xbdf3fb));
        Key(s, c, 452, 216, 192, 104, "CTRL"); Key(s, c, 700, 216, 128, 104, "F2"); using (var plus = Stage.Word("+", "BarlowBold", 654, 246, 36, 36)) { s.Drop(plus, 0, 2, 4, C(0x000000, 0.7f)); s.Ink(plus, C(0xffd98a)); }
        s.Line("Open the browser, find a video, add it to the queue.", "BarlowMedium", 368, 35, C(0xf6fdfd), 0f, 640, 6); s.Line("Then sit down. The house lights go out by themselves.", "BarlowMedium", 408, 27, C(0xa9e2ec), 0f, 640, 6);
        s.Film(0.05f, 22);
    }

    /// <summary>The back of a cinema seat, from the front.</summary>
    static void Seat(Stage s, SKCanvas c, float x, float top, float wide, SKColor velvet)
    {
        float k = wide / 214f; Round(c, x - wide / 2f - 5 * k, top - 5 * k, wide + 10 * k, 400 * k, 46 * k, C(0x1c0c08)); using var g = SKShader.CreateRadialGradient(P(x, top + 40 * k), wide * 0.75f, [Mix(velvet, C(0xffb0a0), 0.22f), velvet, Mix(velvet, C(0x000000), 0.72f)], [0f, 0.42f, 1f], SKShaderTileMode.Clamp); using var p = new SKPaint { Shader = g, IsAntialias = true }; c.DrawRoundRect(R(x - wide / 2f, top, wide, 400 * k), 42 * k, 42 * k, p);
    }
    static SKColor Mix(SKColor a, SKColor b, float t) => new((byte)(a.Red + (b.Red - a.Red) * t), (byte)(a.Green + (b.Green - a.Green) * t), (byte)(a.Blue + (b.Blue - a.Blue) * t), a.Alpha);

    /// <summary>A key of a keyboard.</summary>
    static void Key(Stage s, SKCanvas c, float x, float y, float w, float h, string text)
    {
        using (var under = new SKPath()) { under.AddRoundRect(R(x, y + 4, w, h), 17, 17); s.Drop(under, 0, 9, 12, C(0x000000, 0.75f)); } Round(c, x, y, w, h, 17, C(0x4c5a60)); using (var g = SKShader.CreateLinearGradient(P(0, y), P(0, y + h), [C(0xd4dcdc), C(0x9fabae), C(0x74838a)], [0f, 0.72f, 1f], SKShaderTileMode.Clamp)) using (var p = new SKPaint { Shader = g, IsAntialias = true }) c.DrawRoundRect(R(x + 1.5f, y + 1.5f, w - 3, h - 5), 16, 16, p);
        var top = R(x + 11, y + 6, w - 22, h - 25); using (var g = SKShader.CreateLinearGradient(P(0, top.Top), P(0, top.Bottom), [C(0xe9eeec), C(0xffffff), C(0xf0f3f0)], [0f, 0.35f, 1f], SKShaderTileMode.Clamp)) using (var p = new SKPaint { Shader = g, IsAntialias = true }) c.DrawRoundRect(top, 12, 12, p); using (var rim = Atlas.Line(C(0xffffff, 0.9f), 1.2f)) c.DrawRoundRect(top, 12, 12, rim);
        using var word = Stage.Word(text, "BarlowBold", top.Left + 14, top.Top + 17, top.Width - 28, top.Height - 34); s.Ink(word, C(0x14323a));
    }

    static void SnackBar(Stage s, SKCanvas c)
    {
        // Where the photo of the snacks is, and how far back its table goes
        const float k = 0.71f, left = 640 - 1080 * k, top = 116; const float edge = top + 505 * k; var at = SKRect.Create(left, top, 2048 * k, 1024 * k);
        s.Sky(0, edge, (0f, C(0x4a070c)), (0.5f, C(0x9c1a1a)), (1f, C(0xd8481e))); using (var soft = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(3, 3) }) { c.SaveLayer(soft); Rays(c, 640, edge, 1300, 44, C(0xffb24a, 0.17f), 0.03f); c.Restore(); } s.Glow(P(640, edge), 760, C(0xffc264, 0.72f), SKBlendMode.Screen, 0.62f);
        // Whoever sells it all
        foreach (var (who, x, high) in new[] { ("snack-seller", 1064f, 372f) }) { var stands = s.Standing(who, x, edge + 86, high); s.Photo(who, 0.5f, Stage.Between(C(0x2a0404), C(0x2a0404)), SKBlendMode.SrcOver, 14, 14, SKRect.Create(stands.Left + 12, stands.Top + 10, stands.Width, stands.Height)); s.Photo(who, 1f, Stage.Grade(1.02f, 1.08f, 0.99f, 0.90f, 1.05f), SKBlendMode.SrcOver, 0, -1, stands); }
        // The counter: red lacquer, with everything in it once more
        s.Sky(edge, 720, (0f, C(0xb0301c)), (0.10f, C(0x7c1414)), (0.55f, C(0x4c080c)), (1f, C(0x26040a))); s.Glow(P(560, edge + 20), 620, C(0xffb060, 0.40f), SKBlendMode.Screen, 0.12f); Rect(c, 0, edge - 1.5f, 1280, 3, C(0xffd9a0, 0.85f));
        s.Fading(edge + 60, 760, () => s.Photo("snack-group-below", 0.44f, Stage.Grade(0.95f, 1f, 0.72f, 0.66f), SKBlendMode.SrcOver, 2.4f, 0.9f, at)); s.Photo("snack-group", 0.5f, Stage.Between(C(0x1c0204), C(0x1c0204)), SKBlendMode.SrcOver, 9, 9, SKRect.Create(at.Left + 7, at.Top + 5, at.Width, at.Height)); s.Photo("snack-group", 1f, Stage.Grade(1.07f, 1.05f, 1.02f, 0.97f, 1.06f), SKBlendMode.SrcOver, 0, -1, at);
        s.Bloom(8, 0.18f, 0.72f); s.Dark(0.45f, 0.62f);
        Golden(s, "LET THE GAMES WAIT", "Limelight", 230, 62, 820, 74); Script(s, "Visit our snack bar", "Lobster", 380, 140, 520, 68, C(0xffffff));
        s.Line("Gummy pucks are not game pucks.", "BarlowMedium", 667, 27, C(0xffe2b8), 0.01f, 640, 5);
        Deco(c, 30, 26, SlideW - 60, SlideH - 52, C(0xf0c667), 1.7f); s.Film(0.05f, 23);
    }

    static void GoalHorns(Stage s, SKCanvas c)
    {
        s.Sky((0f, C(0x0b0826)), (0.6f, C(0x1d1656)), (1f, C(0x07051a))); using (var soft = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(4, 4) }) { c.SaveLayer(soft); Rays(c, 900, 800, 1500, 44, C(0x5a48c8, 0.20f), 0.03f); c.Restore(); } s.Glow(P(900, 330), 560, C(0x5a4ad0, 0.45f));
        // The box where the last one sits who didn't
        var box = R(92, 76, 432, 568); c.Save(); using (var hole = new SKPath()) { hole.AddRoundRect(box, 10, 10); c.ClipPath(hole, SKClipOperation.Intersect, true); }
        float k = 640f / 830f; c.Save(); c.Translate(box.Left, box.Top - 14); c.Scale(k); const float floor = 640;
        Rect(c, 0, 0, 560, 830, C(0x1a2030)); s.Sky(0, floor, (0f, C(0x2c3850)), (0.6f, C(0x465674)), (1f, C(0x1e2638))); for (int row = 0; row < 17; row++) for (int i = -1; i < 9; i++) { float x = i * 74 + (row % 2) * 37, y = row * 38 + 2; Round(c, x + 1.5f, y + 1.5f, 71, 35, 2, C(0xffffff, 0.02f + 0.06f * Model.Random(i * 13 + row, 331))); Line(c, x, y, x + 74, y, C(0x0a0e18, 0.55f), 2.2f); Line(c, x, y, x, y + 38, C(0x0a0e18, 0.55f), 2.2f); }
        c.Save(); c.ClipRect(R(0, floor, 560, 200)); Down(c, 0, floor, 560, 190, C(0x2a3244), C(0x0e121c)); c.Restore();
        s.Glow(P(280, 30), 560, C(0xffe0a0, 0.60f)); s.Shaft(P(280, -30), 36, P(280, 720), 290, C(0xffe6b0, 0.40f), 20); s.Glow(P(280, 690), 300, C(0xffdf9a, 0.42f), SKBlendMode.Screen, 0.24f);
        c.Save(); c.Translate(280, 118); Round(c, -74, -40, 148, 74, 7, C(0x07090c)); Frame(c, -74, -40, 148, 74, 7, C(0x7e8ca4), 2.4f); Down(c, -67, -33, 134, 60, C(0x160606), C(0x090303)); Digits(s, "2:00", 0, 21, 48, C(0xff2a18)); c.Restore(); s.Glow(P(280, 114), 210, C(0xff2a18, 0.42f));
        s.Shade(276, 726, 210, 16, 0.6f, 10); s.Photo("penalty-man", 1f, Stage.Grade(1.10f, 1.16f, 1.06f, 0.98f, 1.10f), SKBlendMode.SrcOver, 0, -1, R(0, 0, 560, 830)); s.Photo("penalty-bars", 0.55f, Stage.Between(C(0x000000), C(0x000000)), SKBlendMode.SrcOver, 7, 7, R(7, 9, 560, 830)); s.Photo("penalty-bars", 1f, Stage.Grade(1f, 1.25f, 1.2f, 1.15f, 1.1f), SKBlendMode.SrcOver, 0, -1, R(0, 0, 560, 830));
        c.Restore(); s.Specks(70, box, 0.4f, 1.5f, C(0xffecc0, 0.7f), 333); c.Restore(); Frame(c, box.Left, box.Top, box.Width, box.Height, 10, C(0x1a0c04), 12); Frame(c, box.Left, box.Top, box.Width, box.Height, 10, C(0xe8bc62), 6); Frame(c, box.Left - 1.6f, box.Top - 1.6f, box.Width, box.Height, 10, C(0xfff0c0, 0.8f), 1.4f);
        s.Bloom(8, 0.20f, 0.66f); s.Dark(0.5f, 0.6f);
        using (var p = Stage.Word("PLEASE SILENCE", "Federo", 590, 160, 590, 46, 0.12f)) { s.Drop(p, 0, 3, 5, C(0x000000, 0.8f)); s.Ink(p, C(0xe9e4ff)); } using (var p = Stage.Word("YOUR", "Federo", 590, 228, 590, 34, 0.16f)) { s.Drop(p, 0, 3, 5, C(0x000000, 0.8f)); s.Ink(p, C(0xe9e4ff)); }
        Golden(s, "GOAL", "Limelight", 590, 284, 590, 112, 0.05f); Golden(s, "HORNS", "Limelight", 590, 416, 590, 112, 0.05f); Line(c, 720, 566, 1050, 566, C(0xe8bc62, 0.8f), 2); s.Line("Chirping is a two minute minor.", "BarlowMedium", 612, 36, C(0xdcd8ff), 0f, 885, 6);
        Deco(c, 30, 26, SlideW - 60, SlideH - 52, C(0xe8bc62), 1.7f); s.Film(0.05f, 24);
    }
}

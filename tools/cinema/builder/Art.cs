using System.Numerics;
using System.Text.Json;
using SkiaSharp;

/// <summary>Everything printed, painted or bent out of neon: posters, boards, signs. Drawn once ("art"), then only looked up.</summary>
sealed partial class Art
{
    readonly Dictionary<string, float[]> prints, signs;
    public readonly List<(char letter, Vector4 uv, float lead, float drop, float width, float height, float advance)> Glyphs = new();
    Img letters;

    sealed class Index
    {
        public Dictionary<string, float[]> prints { get; set; }
        public Dictionary<string, float[]> signs { get; set; }
        public Dictionary<string, float[]> glyphs { get; set; }
    }

    Art(Index index)
    {
        prints = index.prints; signs = index.signs;
        foreach (var (k, g) in index.glyphs) Glyphs.Add((k[0], new Vector4(g[0], g[1], g[2], g[3]), g[4], g[5], g[6], g[7], g[8]));
    }

    public static Art Load(string folder)
    {
        var art = new Art(JsonSerializer.Deserialize<Index>(File.ReadAllText(Path.Combine(folder, "art.json"))));
        art.letters = Img.Load(Path.Combine(folder, "letters.png"), true);
        return art;
    }

    public Vector4 Print(string name) { var p = prints.TryGetValue(name, out var v) ? v : throw new KeyNotFoundException("no print " + name); return new Vector4(p[0], p[1], p[2], p[3]); }
    /// <summary>Which of the two sheets it is on.</summary>
    public Mat Sheet(string name) => prints[name][5] > 0.5f ? Mat.Label : Mat.Print;
    /// <summary>How wide it is for its height.</summary>
    public float PrintAspect(string name) => prints[name][4];
    public Vector4 Sign(string name) { var p = signs.TryGetValue(name, out var v) ? v : throw new KeyNotFoundException("no sign " + name); return new Vector4(p[0], p[1], p[2], p[3]); }
    public float SignAspect(string name) => signs[name][4];
    public float Letter(Vector2 uv) => letters.Uv(uv.X, 1f - uv.Y).X;

    public const string MarqueeLetters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.,!?'\"-:&+#/()$%*";

    /// <summary>
    /// One sheet for the posters and the big boards, one for all that is small. With only: the small ones again, the rest
    /// as it was. Their sides have to be powers of two, or Unity leaves them uncompressed without a word: 128 MB for one.
    /// </summary>
    public static void Make(string folder, bool only = false)
    {
        Directory.CreateDirectory(folder);
        var index = only ? JsonSerializer.Deserialize<Index>(File.ReadAllText(Path.Combine(folder, "art.json"))) : new Index { prints = new(), signs = new(), glyphs = new() };
        if (only) foreach (var old in index.prints.Where(p => p.Value[5] > 0.5f).Select(p => p.Key).ToList()) index.prints.Remove(old);
        void Sheet(string file, int number, int w, int h, Action<Action<string, int, int, Action<SKCanvas, float, float>>> fill)
        {
            var atlas = new Atlas(w, h); var all = new List<(string name, int w, int h, Action<SKCanvas, float, float> draw)>(); fill((name, wide, high, draw) => all.Add((name, wide, high, draw)));
            foreach (var p in all.OrderByDescending(p => p.h).ThenByDescending(p => p.w)) atlas.Add(p.name, p.w, p.h, p.draw);
            atlas.Save(Path.Combine(folder, file)); lock (index) foreach (var p in all) { var r = atlas[p.name]; index.prints.Add(p.name, [r.X, r.Y, r.Z, r.W, atlas.Aspect(p.name), number]); }
            Console.WriteLine($"{file}: {all.Count} prints fill {atlas.Used.filled:0%}, down to {atlas.Used.down:0%}");
        }
        Parallel.Invoke(
            () => Sheet("label.png", 1, 4096, 8192, add => { Labels(add); Some(Foosball, false, add); Some(PhotoBooth, false, add); Teller(add); }),
            () => { if (!only) Sheet("print.png", 0, 8192, 4096, add => { Posters(add); Boards(add); Street(add); TellerBoards(add); Some(Foosball, true, add); Some(PhotoBooth, true, add); }); },
            () =>
            {
                if (only) return;
                var sdf = new Letters(4096, Letters.High); var names = new List<string>();
                void Sign(string name, string text, string face, int h, float spacing = 0f) { sdf.Add(name, text, face, h, spacing); names.Add(name); }
                foreach (char c in MarqueeLetters) { var g = sdf.Glyph(c, "BebasNeue", 96f); index.glyphs[c.ToString()] = [g.uv.X, g.uv.Y, g.uv.Z, g.uv.W, g.lead, g.drop, g.width, g.height, g.advance]; }
                Sign("snacks", "Snack Bar", "Lobster", 210); Sign("popcorn", "Popcorn", "Pacifico", 200); Sign("tickets", "TICKETS", "Limelight", 130, 0.06f); Sign("arcade", "ARCADE", "Righteous", 130, 0.08f);
                Sign("diner", "Diner", "Lobster", 200); Sign("open", "OPEN 24 HRS", "Righteous", 110, 0.04f); Sign("skates", "SKATES SHARPENED", "Righteous", 110, 0.04f); Sign("while", "while you wait", "Pacifico", 120);
                Sign("enjoy", "Enjoy the show", "Pacifico", 210); Sign("hotel", "HOTEL", "Righteous", 130); Sign("premiere", "PREMIERE TONIGHT", "Limelight", 110, 0.05f);
                Sign("coming", "COMING SOON", "Limelight", 100, 0.06f); Sign("now", "NOW SHOWING", "Limelight", 100, 0.06f); Sign("auditorium", "THEATRE", "Limelight", 110, 0.1f); Sign("balcony", "BALCONY", "Limelight", 110, 0.12f); Sign("photos", "PHOTOS", "Righteous", 110, 0.06f);
                Sign("staff", "STAFF ONLY", "Federo", 80, 0.06f); Sign("left", "SEATS 1 - 20", "Federo", 80, 0.05f); Sign("right", "SEATS 20 - 40", "Federo", 80, 0.05f); Sign("office", "BOX OFFICE", "Limelight", 100, 0.06f);
                Sign("est", "EST. 1927", "Federo", 80, 0.1f); Sign("welcome", "WELCOME", "Limelight", 100, 0.12f); Sign("film", "Film-O-Matic", "Lobster", 180); Sign("bakery", "Bakery", "AbrilFatface", 140); Sign("pawn", "PAWN & PUCK", "Slab", 110, 0.04f);
                Sign("nut", "Nuts & Bolts", "Lobster", 140); Sign("loans", "SHOE REPAIR", "Graduate", 90, 0.05f);
                Sign("goodeats", "Good Eats", "Lobster", 150); Sign("blueline", "The Blue Line Diner", "Lobster", 90); Sign("sharp", "SKATES  STICKS  REPAIRS", "Graduate", 70, 0.04f); Sign("closed", "CLOSED", "Graduate", 70, 0.05f); Sign("toys", "TOYS", "Righteous", 90, 0.05f); Sign("flowers", "Flowers", "Pacifico", 100); Sign("records", "Records", "Lobster", 90); Sign("barber", "BARBER", "Limelight", 80, 0.06f);
                Sign("cakes", "Cakes", "Pacifico", 100); Sign("tailor", "TAILOR", "Federo", 80, 0.08f); Sign("tv", "RADIO & TV", "Righteous", 90, 0.04f); Sign("travel", "TRAVEL", "Righteous", 80, 0.06f); Sign("lobby", "HOTEL LOBBY", "Federo", 70, 0.08f); Sign("pull", "PULL", "BarlowBold", 60, 0.05f); Sign("ice", "ICE", "Righteous", 70, 0.06f); Sign("fizz", "Fizz", "Lobster", 110); Sign("slushy", "Slushy", "Pacifico", 110);
                sdf.Picture().Save(Path.Combine(folder, "letters.png"), true);
                foreach (var n in names) { var r = sdf[n]; index.signs[n] = [r.X, r.Y, r.Z, r.W, sdf.Aspect(n)]; }
            },
            () => { if (!only) Slides(Path.Combine(folder, "slides.png")); },
            () => { if (!only) Backdrops(Path.Combine(folder, "backdrops.png")); });
        File.WriteAllText(Path.Combine(folder, "art.json"), JsonSerializer.Serialize(index));
    }

    /// <summary>What is long and low, and nailed down, fits better below the posters.</summary>
    static readonly HashSet<string> Low = ["foos side", "booth title", "booth keys", "booth mirror", "caught"];
    static void Some(Action<Action<string, int, int, Action<SKCanvas, float, float>>> from, bool low, Action<string, int, int, Action<SKCanvas, float, float>> add) => from((name, w, h, draw) => { if (Low.Contains(name) == low) add(name, w, h, draw); });

    // ---- tools ----

    static SKColor C(uint rgb, float a = 1f) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, (byte)(a * 255f + 0.5f));
    static SKRect R(float x, float y, float w, float h) => SKRect.Create(x, y, w, h);
    static void Rect(SKCanvas c, float x, float y, float w, float h, SKColor color) { using var p = Atlas.Fill(color); c.DrawRect(x, y, w, h, p); }
    static void Round(SKCanvas c, float x, float y, float w, float h, float r, SKColor color) { using var p = Atlas.Fill(color); c.DrawRoundRect(R(x, y, w, h), r, r, p); }
    static void Frame(SKCanvas c, float x, float y, float w, float h, float r, SKColor color, float width) { using var p = Atlas.Line(color, width); c.DrawRoundRect(R(x, y, w, h), r, r, p); }
    static void Dot(SKCanvas c, float x, float y, float r, SKColor color) { using var p = Atlas.Fill(color); c.DrawCircle(x, y, r, p); }
    static void Oval(SKCanvas c, float x, float y, float rx, float ry, SKColor color) { using var p = Atlas.Fill(color); c.DrawOval(x, y, rx, ry, p); }
    static void Line(SKCanvas c, float x0, float y0, float x1, float y1, SKColor color, float width) { using var p = Atlas.Line(color, width); c.DrawLine(x0, y0, x1, y1, p); }
    static void Poly(SKCanvas c, SKColor color, params float[] xy) { using var path = new SKPath(); path.MoveTo(xy[0], xy[1]); for (int i = 2; i < xy.Length; i += 2) path.LineTo(xy[i], xy[i + 1]); path.Close(); using var p = Atlas.Fill(color); c.DrawPath(path, p); }
    static void Pen(SKCanvas c, SKColor color, float width, params float[] xy) { using var path = new SKPath(); path.MoveTo(xy[0], xy[1]); for (int i = 2; i < xy.Length; i += 2) path.LineTo(xy[i], xy[i + 1]); using var p = Atlas.Line(color, width); c.DrawPath(path, p); }
    static void Svg(SKCanvas c, string data, SKColor color, float x, float y, float scale, float stroke = 0f)
    {
        using var path = SKPath.ParseSvgPathData(data); c.Save(); c.Translate(x, y); c.Scale(scale);
        using var p = stroke > 0f ? Atlas.Line(color, stroke) : Atlas.Fill(color); c.DrawPath(path, p); c.Restore();
    }
    static void Down(SKCanvas c, float x, float y, float w, float h, params SKColor[] colors)
    {
        using var shader = SKShader.CreateLinearGradient(new SKPoint(x, y), new SKPoint(x, y + h), colors, SKShaderTileMode.Clamp); using var p = new SKPaint { Shader = shader, IsAntialias = true }; c.DrawRect(x, y, w, h, p);
    }
    static void Glow(SKCanvas c, float x, float y, float r, SKColor color, SKBlendMode mode = SKBlendMode.Screen)
    {
        using var shader = SKShader.CreateRadialGradient(new SKPoint(x, y), r, [color, color.WithAlpha((byte)(color.Alpha * 0.35f)), color.WithAlpha(0)], [0f, 0.4f, 1f], SKShaderTileMode.Clamp); using var p = new SKPaint { Shader = shader, BlendMode = mode, IsAntialias = true }; c.DrawCircle(x, y, r, p);
    }
    static void Rays(SKCanvas c, float x, float y, float r, int count, SKColor color, float turn = 0f, float from = 0f, float to = MathF.Tau)
    {
        float step = (to - from) / count; for (int i = 0; i < count; i++) { float a = from + i * step + turn, b = a + step * 0.5f; Poly(c, color, x, y, x + MathF.Cos(a) * r, y + MathF.Sin(a) * r, x + MathF.Cos(b) * r, y + MathF.Sin(b) * r); }
    }
    static void Text(SKCanvas c, string text, string face, float x, float y, float w, float h, SKColor color, float outline = 0f, SKColor edge = default) => Atlas.Text(c, text, face, R(x, y, w, h), color, 0f, SKTextAlign.Center, outline, edge);
    static void Write(SKCanvas c, string text, string face, float x, float y, float size, SKColor color, SKTextAlign align = SKTextAlign.Center) => Atlas.Write(c, text, face, x, y, size, color, align);
    static float Width(string text, string face, float size) { using var f = new SKFont(Atlas.Face(face), size); return f.MeasureText(text); }
    static void Grain(SKCanvas c, float w, float h, int seed, float k = 0.4f) { Atlas.Grain(c, w, h, seed, k * 0.32f, 0.006f); Atlas.Grain(c, w, h, seed + 9, k * 0.45f, 0.35f); }
    static void Puck(SKCanvas c, float x, float y, float r, SKColor side, SKColor top) { Oval(c, x, y + r * 0.34f, r, r * 0.42f, side); Rect(c, x - r, y, 2f * r, r * 0.34f, side); Oval(c, x, y, r, r * 0.42f, top); }

    /// <summary>A player's shape. x, y: between the feet. h: about how tall. Looking to the right, or to the left.</summary>
    static void Player(SKCanvas c, string pose, float x, float y, float h, SKColor color, bool left = false, SKColor stick = default)
    {
        if (stick == default) stick = color;
        c.Save(); c.Translate(x, y); c.Scale(left ? -h : h, h);
        void Limb(float w, params float[] xy) => Pen(c, color, w, xy);
        void Skate(float sx, float sy) { Limb(0.09f, sx - 0.05f, sy - 0.07f, sx + 0.08f, sy - 0.055f); Pen(c, color, 0.018f, sx - 0.1f, sy - 0.002f, sx + 0.13f, sy - 0.002f); }
        switch (pose)
        {
            case "faceoff":
                Limb(0.17f, -0.02f, -0.5f, -0.26f, -0.3f); Limb(0.12f, -0.26f, -0.3f, -0.4f, -0.07f); Skate(-0.4f, 0f);
                Limb(0.17f, -0.02f, -0.5f, 0.12f, -0.28f); Limb(0.12f, 0.12f, -0.28f, 0.02f, -0.07f); Skate(0.03f, 0f);
                Limb(0.3f, 0f, -0.56f, 0.22f, -0.78f); Limb(0.24f, 0.12f, -0.72f, 0.3f, -0.84f);
                Limb(0.11f, 0.28f, -0.78f, 0.44f, -0.52f, 0.56f, -0.44f); Limb(0.11f, 0.2f, -0.72f, 0.3f, -0.48f, 0.42f, -0.4f);
                Dot(c, 0.42f, -0.96f, 0.115f, color); Poly(c, color, 0.4f, -0.98f, 0.55f, -0.97f, 0.53f, -0.88f, 0.42f, -0.86f);
                Pen(c, stick, 0.028f, 0.28f, -0.62f, 0.74f, -0.02f, 0.92f, -0.015f); break;
            case "shot":
                Limb(0.17f, 0f, -0.48f, 0.16f, -0.28f); Limb(0.12f, 0.16f, -0.28f, 0.12f, -0.07f); Skate(0.13f, 0f);
                Limb(0.17f, -0.02f, -0.48f, -0.2f, -0.3f); Limb(0.12f, -0.2f, -0.3f, -0.42f, -0.14f); c.Save(); c.Translate(-0.44f, -0.1f); c.RotateDegrees(28f); Skate(0f, 0f); c.Restore();
                Limb(0.28f, 0f, -0.54f, 0.06f, -0.78f); Limb(0.24f, -0.06f, -0.8f, 0.14f, -0.8f); Dot(c, 0.17f, -1.0f, 0.11f, color); Poly(c, color, 0.15f, -1.02f, 0.3f, -1.0f, 0.28f, -0.92f, 0.17f, -0.9f);
                Limb(0.1f, 0.1f, -0.8f, -0.1f, -0.92f, -0.28f, -0.98f); Limb(0.1f, -0.06f, -0.8f, -0.26f, -0.84f, -0.4f, -1.02f);
                Pen(c, stick, 0.026f, -0.2f, -0.94f, -0.78f, -1.22f, -0.86f, -1.12f); break;
            case "stand":
                foreach (int s in new[] { -1, 1 }) { Limb(0.15f, s * 0.08f, -0.46f, s * 0.12f, -0.24f); Limb(0.12f, s * 0.12f, -0.24f, s * 0.13f, -0.06f); Limb(0.09f, s * 0.13f, -0.06f, s * 0.18f, -0.05f); Pen(c, color, 0.018f, s * 0.09f, -0.002f, s * 0.24f, -0.002f); }
                Poly(c, color, -0.17f, -0.42f, 0.17f, -0.42f, 0.27f, -0.74f, 0.2f, -0.84f, -0.2f, -0.84f, -0.27f, -0.74f); Dot(c, -0.2f, -0.76f, 0.09f, color); Dot(c, 0.2f, -0.76f, 0.09f, color);
                Dot(c, 0f, -0.93f, 0.095f, color); Limb(0.1f, -0.24f, -0.74f, -0.31f, -0.55f, -0.27f, -0.42f); Limb(0.1f, 0.24f, -0.74f, 0.33f, -0.58f, 0.34f, -0.44f);
                Pen(c, stick, 0.026f, 0.34f, -0.86f, 0.35f, -0.02f, 0.5f, -0.015f); break;
            case "goalie":
                foreach (int s in new[] { -1, 1 }) { c.Save(); c.Translate(s * 0.15f, 0f); c.RotateDegrees(s * -8f); Round(c, -0.095f, -0.42f, 0.19f, 0.42f, 0.05f, color); c.Restore(); }
                Poly(c, color, -0.24f, -0.36f, 0.24f, -0.36f, 0.32f, -0.72f, 0.2f, -0.84f, -0.2f, -0.84f, -0.32f, -0.72f); Dot(c, 0f, -0.94f, 0.105f, color); Poly(c, color, -0.09f, -0.94f, 0.09f, -0.94f, 0.05f, -0.8f, -0.05f, -0.8f);
                Limb(0.13f, -0.28f, -0.72f, -0.42f, -0.56f); Oval(c, -0.47f, -0.5f, 0.11f, 0.12f, color); Limb(0.13f, 0.28f, -0.72f, 0.42f, -0.54f); Round(c, 0.35f, -0.62f, 0.14f, 0.22f, 0.03f, color);
                Pen(c, stick, 0.03f, 0.42f, -0.6f, 0.3f, -0.05f, 0.04f, -0.03f); Pen(c, stick, 0.055f, 0.3f, -0.05f, 0.06f, -0.03f); break;
        }
        c.Restore();
    }

    static readonly string[] Cast = ["REX HARTWICK", "LENA OFFSIDE", "GUS ICING", "BARB TENDER", "LEE GOLEY", "PAT PUCKETT", "STICK VANCE", "DEE FENCEMAN", "IVY CREASE", "MACK SLAPPER", "PENNY SHOTT", "HANK HOOKING", "ROSA RINK", "BUD ZERWATER"];

    /// <summary>The small print along the bottom of a film poster.</summary>
    static void Credits(SKCanvas c, float w, float y, int seed, SKColor color, string studio = "PUCK PALACE PICTURES")
    {
        string A(int k) => Cast[(seed * 5 + k * 3) % Cast.Length];
        string[] lines = [$"{studio} PRESENTS  A FROZEN POND PRODUCTION  “{A(0)}”  {A(1)}  {A(2)}", $"MUSIC BY {A(3)}   ICE BY {A(4)}   COSTUMES {A(5)}   EDITED WITH SKATES BY {A(6)}", $"WRITTEN BY {A(7)}   PRODUCED BY {A(8)}   DIRECTED BY {A(9)}"];
        for (int i = 0; i < 3; i++) { float size = 15.5f; while (Width(lines[i], "BebasNeue", size) > w * 0.86f) size -= 0.5f; Write(c, lines[i], "BebasNeue", w / 2f, y + i * 17f, size, color); }
    }

    // ---- boards and signs ----

    /// <summary>A frame of the house: double lines with stepped corners.</summary>
    static void Deco(SKCanvas c, float x, float y, float w, float h, SKColor gold, float s = 1f)
    {
        foreach (float d in new[] { 0f, 9f * s })
        {
            float k = 22f * s - d * 0.4f, l = x + d, t = y + d, r = x + w - d, b = y + h - d;
            using var path = new SKPath(); path.MoveTo(l + k, t); path.LineTo(r - k, t); path.LineTo(r - k, t + k * 0.5f); path.LineTo(r - k * 0.5f, t + k * 0.5f); path.LineTo(r - k * 0.5f, t + k); path.LineTo(r, t + k); path.LineTo(r, b - k); path.LineTo(r - k * 0.5f, b - k); path.LineTo(r - k * 0.5f, b - k * 0.5f); path.LineTo(r - k, b - k * 0.5f); path.LineTo(r - k, b);
            path.LineTo(l + k, b); path.LineTo(l + k, b - k * 0.5f); path.LineTo(l + k * 0.5f, b - k * 0.5f); path.LineTo(l + k * 0.5f, b - k); path.LineTo(l, b - k); path.LineTo(l, t + k); path.LineTo(l + k * 0.5f, t + k); path.LineTo(l + k * 0.5f, t + k * 0.5f); path.LineTo(l + k, t + k * 0.5f); path.Close();
            using var pen = Atlas.Line(gold, d == 0f ? 4f * s : 1.8f * s); c.DrawPath(path, pen);
        }
    }

    static void Menu(SKCanvas c, float w, float h, string title, (string name, string more, string price)[] items)
    {
        Down(c, 0, 0, w, h, C(0x1c1013), C(0x120a0d)); Deco(c, 14, 14, w - 28, h - 28, C(0xe0b25a)); Text(c, title, "Limelight", w * 0.12f, 38, w * 0.76f, 62, C(0xffd98a)); Line(c, w * 0.2f, 122, w * 0.8f, 122, C(0xe0b25a, 0.7f), 2);
        float y = 176, step = (h - 210) / items.Length;
        foreach (var (name, more, price) in items)
        {
            Write(c, name, "Righteous", 64, y, 33, C(0xfff4da), SKTextAlign.Left); if (more != "") Write(c, more, "BarlowMedium", 66, y + 25, 19, C(0xd9b98a), SKTextAlign.Left); Write(c, price, "BebasNeue", w - 62, y + 3, 44, C(0xff8a5c), SKTextAlign.Right);
            float from = 64 + Width(name, "Righteous", 33) + 16, to = w - 76 - Width(price, "BebasNeue", 44); for (float x = from; x < to; x += 13) Dot(c, x, y - 5, 1.8f, C(0xe0b25a, 0.6f)); y += step;
        }
    }

    static void Boards(Action<string, int, int, Action<SKCanvas, float, float>> add)
    {
        add("rules", 512, 700, (c, w, h) =>
        {
            Down(c, 0, 0, w, h, C(0xf4e7c8), C(0xe4d0a4)); Deco(c, 16, 16, w - 32, h - 32, C(0x7a1a24)); Text(c, "HOUSE RULES", "Limelight", 70, 54, w - 140, 58, C(0x7a1a24)); Line(c, 110, 136, w - 110, 136, C(0x7a1a24), 2);
            string[] rules = ["No skates on the seats.", "No slap shots in the lobby.", "Chirping during the film: two minutes.", "Refs drink free. Nobody knows why.", "Popcorn on the ice will be", "swept up by the third period.", "If you catch a puck, you keep it."]; float y = 192; int n = 1;
            foreach (var r in rules) { if (r != rules[5]) { Dot(c, 68, y - 9, 17, C(0x7a1a24)); Write(c, n++.ToString(), "Righteous", 68, y - 1, 22, C(0xf4e7c8)); y += 0; } Write(c, r, "BarlowMedium", 100, y, 25, C(0x33201a), SKTextAlign.Left); y += r == rules[4] ? 32 : 62; }
            Write(c, "The Management", "Pacifico", w - 74, h - 60, 32, C(0x7a1a24), SKTextAlign.Right);
        });
        add("kiosk", 512, 700, (c, w, h) =>
        {
            Down(c, 0, 0, w, h, C(0x08303a), C(0x041419)); Rays(c, w / 2, h * 0.43f, 700, 28, C(0x0d4552)); Deco(c, 14, 14, w - 28, h - 28, C(0xf0c667)); Text(c, "Film-O-Matic", "Lobster", 70, 40, w - 140, 78, C(0xffd98a)); Write(c, "THE NEXT FILM IS UP TO YOU", "Righteous", w / 2, 154, 23, C(0xaeeaf2));
            float y = 208; Round(c, 62, y, 178, 104, 20, C(0xf6f0df)); Round(c, 62, y, 178, 92, 20, C(0xffffff)); Text(c, "CTRL", "BarlowBold", 92, y + 26, 118, 40, C(0x1b2a2e)); Text(c, "+", "BarlowBold", 243, y + 32, 26, 26, C(0xffd98a)); Round(c, 272, y, 178, 104, 20, C(0xf6f0df)); Round(c, 272, y, 178, 92, 20, C(0xffffff)); Text(c, "F2", "BarlowBold", 316, y + 24, 90, 44, C(0x1b2a2e));
            string[] lines = ["Open the browser.", "Find something to watch.", "Add it to the queue.", "Take a seat."]; y = 378; for (int i = 0; i < 4; i++) { Dot(c, 82, y - 9, 21, C(0xe2483c)); Write(c, (i + 1).ToString(), "Righteous", 82, y + 1, 28, C(0xffffff)); Write(c, lines[i], "BarlowMedium", 122, y, 32, C(0xf4fbfb), SKTextAlign.Left); y += 58; }
            Puck(c, w / 2 - 4, 628, 30, C(0x050607), C(0x2b3338)); Write(c, "one free film per customer, as often as you like", "BarlowMedium", w / 2, h - 34, 17, C(0x86bcc6));
        });
        var menus = new (string key, string title, (string, string, string)[] items)[]
        {
            ("menu 1", "POPCORN", [("Small Rink", "fits in one glove", "4"), ("Full Rink", "shared by a whole line", "6"), ("Overtime Bucket", "lasts until somebody scores", "9"), ("Extra Butter", "makes the ice faster", "1")]),
            ("menu 2", "DRINKS", [("Faceoff Fizz", "shaken, dropped, contested", "4"), ("Slushy Zone Entry", "cherry, lime or neutral", "5"), ("Hot Chocolate", "for goalies", "3"), ("Melted Ice", "it is water", "1")]),
            ("menu 3", "HOT & SALTY", [("Dog on a Stick", "left or right curve", "6"), ("Nachos Top Shelf", "where grandma keeps the cheese", "7"), ("Twisted Wrister", "pretzel, one timer", "5"), ("Five Hole", "a doughnut", "3")]),
            ("menu 4", "SWEETS", [("Gummy Pucks", "regulation size", "3"), ("Crossbar", "chocolate. Ping!", "4"), ("Power Play Fudge", "two for two minutes", "4"), ("Penalty Pops", "sit down and think about it", "2")]),
        };
        foreach (var (key, title, items) in menus) add(key, 900, 520, (c, w, h) => Menu(c, w, h, title, items));
    }

    // ---- machines ----

    // A Martian with a helmet, gloves and skates, and the player they are up against
    static readonly string[] Martian = [".....#.....", "...#####...", "..#######..", "..#..#..#..", "..#######..", "#...###...#", "##.#####.##", "...##.##...", ".####.####."];
    static readonly string[] Skater = ["..##......", "..##......", ".####.....", "#.##.#....", "..###.#...", "..#.#..#..", ".##.##..##"];
    static void Pixels(SKCanvas c, string[] rows, float x, float y, float size, SKColor color) { for (int j = 0; j < rows.Length; j++) for (int i = 0; i < rows[j].Length; i++) if (rows[j][i] == '#') Rect(c, x + i * size, y + j * size, size + 0.4f, size + 0.4f, color); }

    // ---- outside ----

    static void Street(Action<string, int, int, Action<SKCanvas, float, float>> add)
    {
        // Far houses: many small windows, most of them dark
static SKColor Lit(float q) => q < 0.14f ? C(0xcfe0ff) : q < 0.55f ? C(0xffd592) : q < 0.85f ? C(0xf0a458) : C(0xffeccb);
        // Towers, 8 dots a metre: stone piers with narrow windows; bands of offices; brick with flats behind it
        add("tower 1", 256, 512, (c, w, h) => { Down(c, 0, 0, w, h, C(0x0b0e18), C(0x1a1a22)); for (int i = 0; i < 8; i++) { float x = i * 32; Rect(c, x, 0, 9, h, C(0x232a3a)); Rect(c, x, 0, 2, h, C(0x3a4256)); for (int j = 0; j < 19; j++) { float y = 6 + j * 26.6f; Rect(c, x + 9, y + 18, 23, 4, C(0x1c2230)); for (int k = 0; k < 3; k++) { float r = Model.Random(i * 60 + j * 7 + k * 911, 93); Rect(c, x + 11 + k * 7.2f, y, 5.2f, 17, r < 0.27f ? Lit(Model.Random(i * 31 + j * 5 + k, 94)) : C(0x06080e)); if (r < 0.27f) Rect(c, x + 11 + k * 7.2f, y, 5.2f, 5, C(0x3a2410, 0.45f)); } } } });
        add("tower 2", 256, 512, (c, w, h) => { Down(c, 0, 0, w, h, C(0x0a1018), C(0x141a20)); for (int j = 0; j < 20; j++) { float y = 5 + j * 25.4f, all = Model.Random(j, 95); Rect(c, 0, y + 15, w, 3, C(0x2c3644)); bool full = all < 0.2f; var tone = all < 0.1f ? C(0xd6f0e4) : C(0xfff0c8); for (int i = 0; i < 20; i++) { float r = Model.Random(i + j * 57, 96); bool on = full ? r < 0.86f : r < 0.16f; Rect(c, i * 12.8f + 1.5f, y, 10, 14, on ? full ? tone : Lit(Model.Random(i + j * 17, 97)) : C(0x0c141e)); if (on) Rect(c, i * 12.8f + 1.5f, y + 9, 10, 5, C(0x2a2018, 0.35f)); else Rect(c, i * 12.8f + 1.5f, y, 10, 4, C(0x24344a, 0.6f)); } } });
        add("tower 3", 256, 512, (c, w, h) => { Down(c, 0, 0, w, h, C(0x1a1110), C(0x2a1a14)); for (int j = 0; j < 20; j++) for (int i = 0; i < 10; i++) { float x = i * 25.6f + (i % 2 == 0 ? 10 : 4), y = 7 + j * 25.4f, r = Model.Random(i + j * 41, 98); bool on = r < 0.38f; Rect(c, x - 1.5f, y + 15, 14, 2.4f, C(0x4a3c34)); var tone = Lit(Model.Random(i * 3 + j * 23, 99)); Rect(c, x, y, 11, 15, on ? tone : C(0x07070b)); if (on) { if (r < 0.2f) { Rect(c, x, y, 3, 15, C(0x7a3020, 0.7f)); Rect(c, x + 8, y, 3, 15, C(0x7a3020, 0.7f)); } else Rect(c, x, y, 11, 6, C(0xffffff, 0.25f)); } Rect(c, x, y + 7, 11, 1, C(0x100c0c)); } });
        // Houses across the next street, 16 dots a metre: shops below, flats above
        foreach (int n in new[] { 1, 2, 3 }) add("row " + n, 192, 256, (c, w, h) =>
        {
            uint wall = n == 1 ? 0x3a2018u : n == 2 ? 0x38322au : 0x2a2230u; Down(c, 0, 0, w, h, C(wall), C(n == 1 ? 0x5a3222u : n == 2 ? 0x564a3cu : 0x44364eu)); Grain(c, w, h, 70 + n, 0.2f); Rect(c, 0, 0, w, 7, C(0x6a5c4c)); Rect(c, 0, 7, w, 3, C(0x120c0a)); int across = n == 2 ? 6 : 5;
            for (int j = 0; j < 4; j++) for (int i = 0; i < across; i++) { float cell = w / across, x = i * cell + cell / 2 - 8, y = 18 + j * 43, r = Model.Random(i + j * 9 + n * 77, 101); bool on = r < 0.45f; Rect(c, x - 3, y + 27, 22, 3.5f, C(0x857664)); Rect(c, x - 2, y - 4, 20, 4, C(0x6c5e50)); if (on) { var tone = Lit(Model.Random(i + j * 5 + n, 102)); Rect(c, x, y, 16, 27, tone); Down(c, x, y, 16, 27, C(0x6a3414, 0.5f), C(0x6a3414, 0f)); Rect(c, x, y, 4, 27, C(0x8a3a28, 0.75f)); Rect(c, x + 12, y, 4, 27, C(0x8a3a28, 0.75f)); } else { Rect(c, x, y, 16, 27, C(0x0a0c14)); Down(c, x, y, 16, 27, C(0x3a4a66, 0.4f), C(0x3a4a66, 0f)); } Rect(c, x + 7.2f, y, 1.6f, 27, C(0x16110f)); Rect(c, x, y + 12.5f, 16, 1.6f, C(0x16110f)); }
            Rect(c, 0, 190, w, 10, C(n == 1 ? 0x1c5a4eu : n == 2 ? 0x7a2426u : 0x2a3a72u)); for (int i = 0; i < 3; i++) { float x = 6 + i * 62; Rect(c, x, 204, 54, 40, C(0xffcf8a)); Down(c, x, 204, 54, 40, C(0x3a1808, 0f), C(0x3a1808, 0.6f)); for (int k = 0; k < 6; k++) Rect(c, x + 5 + k * 8, 228 - 9 * Model.Random(k + i * 6 + n * 40, 103), 5, 16, C(0x40200e, 0.8f)); Rect(c, x + 26, 204, 2, 40, C(0x1a100c)); } Rect(c, 0, 244, w, 12, C(0x120e10)); Down(c, 0, 150, w, 106, C(0xffa040, 0f), C(0xffa040, 0.13f));
        });
        // The crown of the tallest: rows of three-cornered windows in arches, all lit
        add("crown", 256, 256, (c, w, h) => { Down(c, 0, 0, w, h, C(0x3a3428), C(0x4c4434)); for (int ring = 0; ring < 4; ring++) { float r = 118 - ring * 27; using (var p = Atlas.Line(C(0xcdb27a), 3)) c.DrawArc(R(128 - r, 236 - r * 1.75f, r * 2, r * 3.5f), 180, 180, false, p); for (int i = 0; i < 9 - ring; i++) { float a = MathF.PI * (i + 0.5f) / (9 - ring), x = 128 - MathF.Cos(a) * (r - 13), y = 236 - MathF.Sin(a) * (r - 13) * 1.75f, k = 10; using var tri = new SKPath(); tri.MoveTo(x - MathF.Cos(a) * k, y - MathF.Sin(a) * k * 1.6f); tri.LineTo(x + MathF.Sin(a) * k * 0.7f + MathF.Cos(a) * k * 0.7f, y - MathF.Cos(a) * k * 0.7f + MathF.Sin(a) * k); tri.LineTo(x - MathF.Sin(a) * k * 0.7f + MathF.Cos(a) * k * 0.7f, y + MathF.Cos(a) * k * 0.7f + MathF.Sin(a) * k); tri.Close(); using var q = Atlas.Fill(C(0xfff0c0)); c.DrawPath(tri, q); } } });
        add("barrier", 640, 256, (c, w, h) => { Rect(c, 0, 0, w, h, C(0x7a1020)); Deco(c, 10, 10, w - 20, h - 20, C(0xf0c667)); Text(c, "PREMIERE", "Limelight", 60, 48, w - 120, 86, C(0xffe3a0)); Text(c, "TONIGHT", "Limelight", 170, 152, w - 340, 52, C(0xffe3a0)); });
    }
}

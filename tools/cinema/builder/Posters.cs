using System.Numerics;
using SkiaSharp;

/// <summary>What the palace shows this season. The people on the posters are the game's own, photographed in the game (studio/).</summary>
sealed partial class Art
{
    public static readonly string[] Films = ["overtime", "resurfacer", "save me", "hat trick", "last faceoff", "deep freeze", "first check", "penalty box", "penguin", "blue line", "giant goalie", "line change", "breakaway", "five hole", "twister", "ghost"];
    /// <summary>Pixels for each unit of a poster: 1008 x 1494, the size of the photos.</summary>
    const float PosterScale = 1.8f;

    static SKPoint P(float x, float y) => new(x, y);
    static Action<SKCanvas, float, float> Film(Action<Stage, SKCanvas> paint) => (c, w, h) => { using var s = new Stage(1008, 1494); paint(s, s.C); s.Give(c, w, h); };

    static readonly Dictionary<string, Action<SKCanvas, float, float>> Paintings = new()
    {
        ["overtime"] = Film(Overtime), ["resurfacer"] = Film(Resurfacer), ["save me"] = Film(SaveMe), ["hat trick"] = Film(HatTrick), ["last faceoff"] = Film(LastFaceoff), ["deep freeze"] = Film(DeepFreeze), ["first check"] = Film(FirstCheck), ["penalty box"] = Film(PenaltyBox),
        ["penguin"] = Film(PenguinOnDefense), ["blue line"] = Film(BlueLine), ["giant goalie"] = Film(GiantGoalie), ["line change"] = Film(LineChange), ["breakaway"] = Film(Breakaway), ["five hole"] = Film(FiveHole), ["twister"] = Film(TwistedWrister), ["ghost"] = Film(Ghost),
    };

    static void Posters(Action<string, int, int, Action<SKCanvas, float, float>> add) { foreach (var film in Films) if (Paintings.TryGetValue(film, out var paint)) add(film, 1008, 1494, paint); }

    /// <summary>Posters on their own, to look at.</summary>
    public static void Look(string folder, string[] names)
    {
        var others = new Dictionary<string, (int w, int h, Action<SKCanvas, float, float> draw)>(); foreach (var some in new Action<Action<string, int, int, Action<SKCanvas, float, float>>>[] { Labels, Boards, Street, TellerBoards, Teller, Foosball, PhotoBooth }) some((name, w, h, draw) => others[name] = (w, h, draw));
        Directory.CreateDirectory(folder); Parallel.ForEach(names.Length > 0 ? names : [.. Paintings.Keys], name => { var (w, h, draw) = others.TryGetValue(name, out var other) ? other : (1008, 1494, Paintings[name]); using var s = SKSurface.Create(new SKImageInfo(w, h)); draw(s.Canvas, w, h); using var i = s.Snapshot(); using var data = i.Encode(SKEncodedImageFormat.Png, 100); using var f = File.Create(Path.Combine(folder, name.Replace(' ', '-') + ".png")); data.SaveTo(f); });
    }

    // ---- 1 ----

    static void Overtime(Stage s, SKCanvas c)
    {
        s.Camera("overtime-hero"); float hz = s.Horizon;
        // The rink of the game at night: cold, dark, only its shapes
        s.Photo("overtime-rink", 1f, Stage.Grade(0.25f, 0.30f, 0.47f, 0.62f, 1.25f, -0.13f)); s.Sky(0, hz + 30f, (0f, C(0x02060b, 0.93f)), (0.35f, C(0x06131f, 0.70f)), (0.80f, C(0x0f3047, 0.38f)), (1f, C(0x2a6c8c, 0.16f)));
        // The lamps behind him, and their light in the cold air
        SKPoint left = P(66, 168), rightLamp = P(506, 142);
        foreach (var (at, to, k) in new[] { (left, P(250, 640), 1f), (left, P(90, 660), 0.6f), (left, P(420, 620), 0.45f), (rightLamp, P(330, 650), 1f), (rightLamp, P(500, 650), 0.6f), (rightLamp, P(180, 610), 0.4f) }) s.Shaft(at, 10, to, 86, C(0xbfe6ff, 0.34f * k), 10);
        s.Mist(C(0x9fd2ea), 0.42f, 210, 90, 11, P(280, hz + 14), P(280, hz - 230)); s.Glow(P(275, hz - 150), 330, C(0x8fd0ee, 0.46f)); s.Glow(P(275, hz - 20), 300, C(0xc8efff, 0.42f), SKBlendMode.Screen, 0.30f);
        s.Photo("overtime-goal", 0.92f, Stage.Grade(0.75f, 0.62f, 0.72f, 0.80f)); s.Within("overtime-goal", () => s.Sky(hz - 90, hz + 10, (0f, C(0x9fd2ea, 0.30f)), (1f, C(0xbfe8f8, 0.42f))));
        // The ice
        c.Save(); c.ClipRect(R(0, hz, 560, 830 - hz)); s.Sky(hz, 830, (0f, C(0x8cbfd4)), (0.05f, C(0x5f9cb6)), (0.22f, C(0x3a7892)), (0.55f, C(0x1c4a62)), (1f, C(0x0b1f2d)));
        s.Paint(s.Ice, SKRect.Create(-30, -3.6f, 60, 40), () => { using (var red = Atlas.Line(C(0xc23a40, 0.75f), 0.30f)) { c.DrawLine(-30, 13.2f, 30, 13.2f, red); } using (var blue = Atlas.Line(C(0x2c5fae, 0.7f), 0.3f)) c.DrawLine(-30, 3.6f, 30, 3.6f, blue); s.Scratches(420, SKRect.Create(-6, -3.4f, 12, 12), C(0xe8f8ff, 0.42f), 3, 0.010f); });
        foreach (var (x, k) in new[] { (72f, 1f), (500f, 0.9f), (276f, 0.7f) }) { s.Shaft(P(x, hz + 2), 26, P(x, 830), 40, C(0xdff6ff, 0.55f * k), 9); s.Shaft(P(x, hz + 2), 7, P(x, 800), 12, C(0xffffff, 0.55f * k), 4); }
        s.Shade(262, 640, 84, 11, 0.55f, 8f, C(0x02101a)); foreach (int side in new[] { -1, 1 }) s.Shaft(P(262, 632), 40, P(262 + side * 170, 830), 92, C(0x02101a, 0.62f), 12, SKBlendMode.SrcOver); s.Fading(620, 850, () => s.Photo("overtime-mirror", 0.75f, Stage.Grade(0.9f, 0.55f, 0.7f, 0.85f), SKBlendMode.SrcOver, 4.5f, 1.2f), 0.2f); c.Restore();
        s.Photo("overtime-hero", 1f, Stage.Grade(1.05f, 1.02f, 1.08f, 1.12f, 1.08f)); s.Mist(C(0xbfe6f5), 0.34f, 150, 40, 21, P(280, 655), P(280, 560), 0.46f);
        s.Flare(left, 17, C(0xd6f1ff, 0.95f)); s.Flare(rightLamp, 19, C(0xfff3dc, 0.95f)); foreach (var (x, y) in new[] { (28f, 160f), (104f, 176f), (470f, 153f), (540f, 132f) }) s.Flare(P(x, y), 9, C(0xe4f6ff, 0.8f), 0.3f);
        // The clock
        c.Save(); c.Translate(280, 90); c.RotateDegrees(-0.8f); using (var wire = Atlas.Line(C(0x02050a), 2f)) { c.DrawLine(-70, -90, -62, -40, wire); c.DrawLine(70, -90, 62, -40, wire); } Round(c, -106, -42, 212, 86, 7, C(0x04080d)); Frame(c, -106, -42, 212, 86, 7, C(0x35586c), 1.6f); Down(c, -101, -37, 202, 76, C(0x0c161e), C(0x05090d));
        s.Line("HOME", "BarlowBold", -24, 9, C(0xbcd6e2), 0.12f, -74); s.Line("PERIOD", "BarlowBold", -24, 9, C(0xbcd6e2), 0.12f, 0); s.Line("GUEST", "BarlowBold", -24, 9, C(0xbcd6e2), 0.12f, 74); foreach (var (t, x) in new[] { ("3", -74f), ("3", 74f) }) Digits(s, t, x, 6, 27, C(0xffb43a)); Digits(s, "OT", 0, -3, 15, C(0xffb43a)); Digits(s, "0:00", 0, 30, 25, C(0xff2a1c)); c.Restore(); s.Glow(P(280, 108), 130, C(0xff2a1a, 0.30f));
        s.Specks(260, R(0, 120, 560, 620), 0.4f, 1.7f, C(0xe8f8ff, 0.8f), 5); s.Specks(26, R(-20, 250, 600, 520), 3f, 9f, C(0xd8f0ff, 0.24f), 9, 3f); s.Dark(0.75f, 0.5f, 0.5f, 0.52f, C(0x01050a)); s.Sky(690, 830, (0f, C(0x020a11, 0f)), (0.35f, C(0x020a11, 0.55f)), (1f, C(0x01060b, 0.92f))); s.Bloom(9, 0.32f, 0.62f);
        // The name
        using var word = Stage.Word("OVERTIME", "Graduate", 42, 688, 476, 66, 0.02f, true); s.Drop(word, 0, 3, 7, C(0x000000, 0.8f)); s.Ink(word, (0f, C(0xffffff)), (0.45f, C(0xd6eef8)), (0.52f, C(0x86bdd6)), (1f, C(0xe6f6fc))); s.Cut(word, 1.3f, C(0xffffff, 0.9f), C(0x2f6c8a, 0.8f)); c.Save(); c.ClipPath(word, SKClipOperation.Intersect, true); for (int i = 0; i < 46; i++) { float x = 42 + 476 * Model.Random(i, 71), y = 686 + 70 * Model.Random(i, 72), l = 10 + 46 * Model.Random(i, 73); Line(c, x, y, x + l, y - l * (0.15f + 0.5f * Model.Random(i, 74)), C(0x3c7a96, 0.45f), 0.7f); } c.Restore();
        s.Line("THE CLOCK STOPPED.  HE DIDN’T.", "BarlowMedium", 34, 15.5f, C(0xdff2fa), 0.16f, 280, 4);
        s.Billing(782, C(0x9fc2d2), ["{PUCK PALACE PICTURES} presents a {FROZEN POND} production   {REX HARTWICK}   {LENA OFFSIDE}   {GUS ICING}   “{OVERTIME}”", "music by {BARB TENDER}   ice by {BUD ZERWATER}   edited with skates by {MACK SLAPPER}   written by {PAT PUCKETT}   directed by {IVY CREASE}"], 9.6f, 0.86f); s.Marks(800, C(0x9fc2d2), "OT", "SUDDEN DEATH|MAY LAST LONGER|THAN EXPECTED", "ONLY ON ICE"); s.Film(0.16f, 1);
    }

    /// <summary>Numbers as lamps show them.</summary>
    static void Digits(Stage s, string text, float x, float y, float h, SKColor color)
    {
        // The seven lines of a digit: top, right up, right down, bottom, left down, left up, middle
        var lit = new Dictionary<char, string> { ['0'] = "abcdef", ['1'] = "bc", ['2'] = "abged", ['3'] = "abgcd", ['4'] = "fgbc", ['5'] = "afgcd", ['6'] = "afgedc", ['7'] = "abc", ['8'] = "abcdefg", ['9'] = "abcdfg", ['O'] = "abcdef", ['T'] = "ahi" }; float w = h * 0.52f, t = h * 0.13f, gap = h * 0.20f, all = 0f; foreach (char k in text) all += (k is ':' or '.' ? t * 1.2f : w) + gap; float at = x - (all - gap) / 2f;
        foreach (char k in text)
        {
            if (k is ':' or '.') { foreach (float v in k == ':' ? new[] { -0.70f, -0.28f } : [-0.05f]) { Dot(s.C, at + t * 0.6f, y + v * h, t * 0.62f, color); s.Glow(P(at + t * 0.6f, y + v * h), t * 4, color.WithAlpha(120)); } at += t * 1.2f + gap; continue; }
            void Bar(float x0, float y0, float x1, float y1, bool on) { using var p = Atlas.Line(on ? color : color.WithAlpha(22), t); p.StrokeCap = SKStrokeCap.Butt; var d = P(x1 - x0, y1 - y0); float l = MathF.Sqrt(d.X * d.X + d.Y * d.Y); d = P(d.X / l * t * 0.62f, d.Y / l * t * 0.62f); s.C.DrawLine(at + x0 + d.X, y + y0 + d.Y, at + x1 - d.X, y + y1 - d.Y, p); if (!on) return; using var g = Atlas.Line(color.WithAlpha(130), t * 1.6f); g.MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, t * 1.3f); g.BlendMode = SKBlendMode.Screen; s.C.DrawLine(at + x0, y + y0, at + x1, y + y1, g); }
            string on = lit[k]; if (k == 'T') { Bar(0, -h, w, -h, true); Bar(w / 2, -h, w / 2, -h / 2, true); Bar(w / 2, -h / 2, w / 2, 0, true); } else { Bar(0, -h, w, -h, on.Contains('a')); Bar(w, -h, w, -h / 2, on.Contains('b')); Bar(w, -h / 2, w, 0, on.Contains('c')); Bar(0, 0, w, 0, on.Contains('d')); Bar(0, -h / 2, 0, 0, on.Contains('e')); Bar(0, -h, 0, -h / 2, on.Contains('f')); Bar(0, -h / 2, w, -h / 2, on.Contains('g')); }
            at += w + gap;
        }
    }

    // ---- 2 ----

    static void Resurfacer(Stage s, SKCanvas c)
    {
        s.Camera("resurfacer-machine"); float hz = s.Horizon; SKPoint left = s.At(1.12f, 2.03f, 0.2f), right = s.At(-1.12f, 2.03f, 0.2f), beacon = s.At(-1.63f, 4.16f, -0.32f), eyes = s.At(0f, 5.02f, -2.2f);
        s.Sky((0f, C(0x010506)), (0.28f, C(0x06181c)), (0.55f, C(0x1c4a50)), (0.66f, C(0x2f6a6e)), (0.70f, C(0x0c2428)), (1f, C(0x010506)));
        // The end of the rink, lost in the fog
        s.Paint(s.On(new Vector3(0, 0, -14), Vector3.UnitX, Vector3.UnitY), SKRect.Create(-20, 0, 40, 9), () => { Rect(c, -20, 0, 40, 1.15f, C(0x7fb4b4, 0.20f)); Rect(c, -20, 0, 40, 0.25f, C(0xd8c040, 0.20f)); for (int i = -10; i <= 10; i++) Rect(c, i * 2f - 0.05f, 1.15f, 0.10f, 2.3f, C(0x9fd0d0, 0.10f)); Rect(c, -2.9f, 0, 5.8f, 4.4f, C(0x000506, 0.75f)); });
        s.Glow(P(280, 330), 420, C(0x6fc4c4, 0.50f)); s.Mist(C(0x8fd0ce), 0.55f, 170, 120, 31, P(280, hz), P(280, 90), 0.44f); s.Glow(beacon, 200, C(0xff7a18, 0.75f)); s.Shaft(beacon, 6, P(beacon.X - 420, beacon.Y - 120), 90, C(0xff8a28, 0.42f), 14); s.Shaft(beacon, 6, P(beacon.X + 260, beacon.Y + 70), 60, C(0xff8a28, 0.36f), 12);
        // The ice
        c.Save(); c.ClipRect(R(0, hz, 560, 830)); s.Sky(hz, 830, (0f, C(0x5f9a9a)), (0.12f, C(0x2f5e62)), (0.5f, C(0x123238)), (1f, C(0x030d10))); s.Paint(s.Ice, SKRect.Create(-12, -20, 24, 30.8f), () => { s.Scratches(300, SKRect.Create(-5, 2, 10, 8.5f), C(0xffeac0, 0.32f), 13, 0.010f); Rect(c, -1.84f, -20, 3.68f, 20.4f, C(0xdffcff, 0.16f)); }); s.Shade(280, hz + 46, 214, 12, 0.7f, 8f); s.Glow(P(280, 790), 420, C(0xffdc9a, 0.42f), SKBlendMode.Screen, 0.28f);
        s.Fading(hz + 40, 800, () => s.Photo("resurfacer-mirror", 0.60f, null, SKBlendMode.SrcOver, 6f, 1.6f)); foreach (var l in new[] { left, right }) { s.Shaft(P(l.X, hz + 44), 30, P(280 + (l.X - 280) * 1.9f, 830), 74, C(0xffe2a0, 0.62f), 14); s.Shaft(P(l.X, hz + 50), 8, P(280 + (l.X - 280) * 1.7f, 830), 22, C(0xfff6da, 0.55f), 7); } c.Restore();
        // The snow it throws, the thing itself
        s.Photo("resurfacer-machine", 1f, Stage.Grade(1.05f, 1.06f, 1.02f, 1.0f, 1.10f, -0.015f)); s.Within("resurfacer-machine", () => s.Sky(120, hz + 60, (0f, C(0x123a40, 0.12f)), (0.5f, C(0x2a6266, 0.10f)), (1f, C(0x8fd0ce, 0.22f))), SKBlendMode.Screen);
        s.Mist(C(0xd8f4f0), 0.75f, 90, 34, 41, P(280, hz + 52), P(280, hz - 34), 0.45f); foreach (float x in new[] { 1.8f, -1.8f }) { var at = s.At(x, 0.3f, 0.5f); s.Glow(at, 74, C(0xe8fffa, 0.42f), SKBlendMode.Screen, 0.8f); s.Specks(90, R(at.X - 60, at.Y - 62, 120, 80), 0.5f, 2.2f, C(0xf4fffc, 0.9f), 43 + (int)x); }
        // Its two eyes, and his
        foreach (var l in new[] { left, right }) { float out_ = l.X < 280 ? -1f : 1f; s.Shaft(l, 28, P(l.X + out_ * 210, 830), 150, C(0xffe6ac, 0.42f), 16); s.Shaft(l, 24, P(l.X + out_ * 20, 790), 84, C(0xfff0c8, 0.40f), 12); s.Shaft(l, 14, P(l.X + out_ * 330, 470), 90, C(0xffe6ac, 0.20f), 14); s.Flare(l, 34, C(0xffe7b0, 1f), 1.2f); }
        foreach (float dx in new[] { -7.6f, 7.6f }) { s.Glow(P(eyes.X + dx, eyes.Y), 34, C(0xff1808, 0.75f)); s.Glow(P(eyes.X + dx, eyes.Y), 11, C(0xff4a20, 1f)); s.Glow(P(eyes.X + dx, eyes.Y), 5, C(0xfff0d0, 1f)); } Dot(c, beacon.X, beacon.Y, 7, C(0xffd9a0)); s.Flare(beacon, 11, C(0xff8a28, 0.95f), 0.8f);
        // Somebody who fell
        s.Fading(660, 760, () => s.Photo("resurfacer-victim-mirror", 0.55f, null, SKBlendMode.SrcOver, 4f, 1.2f)); s.Photo("resurfacer-victim", 1f, Stage.Grade(1.05f, 1.05f, 1.0f, 0.95f, 1.15f)); s.Mist(C(0xbfe6e0), 0.40f, 130, 26, 51, P(280, 730), P(280, 640), 0.46f); 
        s.Specks(240, R(0, 60, 560, 700), 0.4f, 1.8f, C(0xfff2d0, 0.75f), 45); s.Specks(26, R(-20, 300, 600, 460), 3f, 9f, C(0xffeec8, 0.20f), 49, 3f); s.Dark(0.92f, 0.42f, 0.5f, 0.52f, C(0x000304)); s.Sky(690, 830, (0f, C(0x000405, 0f)), (0.30f, C(0x000405, 0.62f)), (1f, C(0x000304, 0.95f))); s.Bloom(10, 0.30f, 0.6f);
        using var word = Stage.Word("RESURFACER", "BebasNeue", 34, 700, 492, 72, 0.035f, true); s.Drop(word, 0, 0, 14, C(0xff2010, 0.55f)); s.Worn(0.415f, 13, 61, () => { s.Ink(word, (0f, C(0xff4a30)), (0.5f, C(0xd01408)), (1f, C(0x7c0805))); s.Cut(word, 1.4f, C(0xffb090, 0.8f), C(0x4a0402, 0.85f)); }); 
        // What it leaves of letters: long scrapes
        c.Save(); c.ClipPath(word, SKClipOperation.Intersect, true); for (int i = 0; i < 40; i++) { float y = 700 + 72 * Model.Random(i, 81), x = 20 + 520 * Model.Random(i, 82), l = 30 + 130 * Model.Random(i, 83); Line(c, x, y, x + l, y - 1.5f, C(0x1a0302, 0.75f), 0.5f + 1.1f * Model.Random(i, 84)); } c.Restore();
        s.Line("IT ALWAYS COMES BACK", "BarlowBold", 40, 19, C(0xe9f6f3), 0.20f, 280, 5); s.Line("FOR THE CORNERS.", "BarlowBold", 64, 19, C(0xff5038), 0.20f, 280, 5);
        s.Billing(788, C(0x8fb0ae), ["{PUCK PALACE PICTURES} and {LAST SHIFT FILMS} present   {GUS ICING}   {DEE FENCEMAN}   and {STICK VANCE} as the driver   “{RESURFACER}”", "sound by {LEE GOLEY}   fog by {PENNY SHOTT}   seventeen sharp blades by {MACK SLAPPER}   written in the dark and directed by {PAT PUCKETT}"], 9.6f, 0.86f); s.Marks(806, C(0x8fb0ae), "13+", "NOT FOR CORNERS|DOORS LOCK WHEN|THE ICE IS WET", "CLOSED CASKET, OPEN ICE"); s.Film(0.22f, 2);
    }

    // ---- 3 ----

    static void SaveMe(Stage s, SKCanvas c)
    {
        s.Camera("saveme-goalie"); s.Sky((0f, C(0x04070c)), (0.5f, C(0x0a1420)), (1f, C(0x030406))); s.Glow(P(70, 260), 430, C(0x1f5f80, 0.55f)); s.Glow(P(540, 420), 420, C(0x7a1008, 0.62f)); s.Mist(C(0x6fb4d0), 0.40f, 240, 200, 63, P(0, 380), P(330, 380), 0.45f); s.Mist(C(0xb02a18), 0.45f, 240, 200, 67, P(560, 420), P(250, 420), 0.45f);
        s.Photo("saveme-goalie", 1f, Stage.Grade(1.0f, 1.0f, 0.98f, 1.0f, 1.20f, -0.02f)); s.Sky(470, 830, (0f, C(0x020306, 0f)), (0.4f, C(0x020306, 0.66f)), (0.7f, C(0x010204, 0.96f)), (1f, C(0x010204, 0.98f))); s.Within("saveme-goalie", () => s.Sky(0, 230, (0f, C(0x010204, 0.55f)), (1f, C(0x010204, 0f))));
        // Two sparks where he looks out
        var eye = s.At(0f, 1.98f, 0.17f); foreach (var (x, y, color) in new[] { (331f, 279f, 0xffb090u), (203f, 291f, 0xbfeaffu) }) { s.Glow(P(x, y), 13, C(color, 0.75f)); Oval(c, x, y, 2.3f, 1.5f, C(0xffffff, 0.95f)); }
        // Breath through the cage
        s.Mist(C(0xe8f4fa), 0.42f, 70, 46, 71, P(250, 470), P(250, 330), 0.47f, SKBlendMode.Screen); s.Glow(P(250, 480), 150, C(0xdff0f8, 0.16f), SKBlendMode.Screen, 0.7f);
        // Frost creeps in from the edges
        foreach (int side in new[] { 0, 1 }) { s.Mist(C(0xcfeaf6), 0.55f, 60, 70, 73 + side, P(side * 560, 300), P(side == 0 ? 96 : 464, 300), 0.40f, SKBlendMode.Screen); s.Glow(P(side * 560, 0), 210, C(0xbfe4f4, 0.34f)); } s.C.SaveLayer(); for (int i = 0; i < 420; i++) { int side = i % 4; float t = Model.Random(i, 91); if (side == 3) side = i % 8 == 3 ? 0 : 1; if (side == 2) t = t < 0.5f ? t * 0.36f : 1f - (1f - t) * 0.36f; var at = side == 0 ? P(-4, 700 * t) : side == 1 ? P(564, 700 * t) : P(560 * t, -4); float a = side == 0 ? 0f : side == 1 ? MathF.PI : MathF.PI / 2, long_ = side == 2 ? 1f : 0.55f + 0.75f * MathF.Abs(t - 0.45f); Fern(c, at.X, at.Y, a + (Model.Random(i, 92) - 0.5f) * 1.9f, (18 + 62 * MathF.Pow(Model.Random(i, 93), 2f)) * long_, 3, i, C(0xd8f0fa, 0.20f)); } s.C.Restore();
        // The one that got through
        { var fly = R(6, -96, 560, 830); for (int i = 5; i >= 1; i--) s.Photo("saveme-puck", 0.10f, null, SKBlendMode.SrcOver, 4f + i, 4f + i, SKRect.Create(fly.Left - i * 5, fly.Top - i * 12, 560 - i * 9, 830 - i * 13)); s.Shade(352, 560, 120, 92, 0.55f, 26f); s.Photo("saveme-puck", 1f, Stage.Grade(1.05f, 1.08f, 1.08f, 1.08f, 1.12f), SKBlendMode.SrcOver, 0f, -1f, fly); } s.Specks(120, R(190, 380, 330, 270), 0.5f, 2.6f, C(0xeaf8ff, 0.9f), 95); s.Specks(150, R(0, 0, 560, 700), 0.4f, 1.4f, C(0xdff2ff, 0.55f), 96); s.Dark(0.8f, 0.5f, 0.5f, 0.42f); s.Bloom(8, 0.26f, 0.6f);
        s.Line("HE STOPPED EVERYTHING.", "BarlowMedium", 34, 14.5f, C(0xe4edf2), 0.24f, 280, 4); 
        using var word = Stage.Word("SAVE ME", "Federo", 62, 676, 436, 58, 0.20f); s.Drop(word, 0, 0, 9, C(0xff3018, 0.50f)); s.Ink(word, C(0xf6fafc)); s.Line("EXCEPT THIS.", "BarlowMedium", 757, 14.5f, C(0xff5a40), 0.40f, 280, 3);
        s.Billing(787, C(0x8c979e), ["{PUCK PALACE PICTURES} presents a {COLD CREASE} film   {LEE GOLEY}   {IVY CREASE}   “{SAVE ME}”   with {HANK HOOKING}   and {ROSA RINK}", "music by {BARB TENDER}   photographed through a cage by {BUD ZERWATER}   written by {LENA OFFSIDE}   directed by {DEE FENCEMAN}"], 9.4f, 0.84f); s.Marks(805, C(0x8c979e), "R", "RESTRICTED VIEW|UNDER 17 ONLY WITH|A HELMET", "A THRILLER IN THREE PERIODS"); s.Film(0.22f, 3);
    }

    /// <summary>Ice as it grows on a window.</summary>
    static void Fern(SKCanvas c, float x, float y, float a, float l, int deep, int seed, SKColor color)
    {
        int n = 7; float px = x, py = y; for (int i = 0; i < n; i++) { float b = a + (Model.Random(seed * 7 + i, deep) - 0.5f) * 0.35f, qx = px + MathF.Cos(b) * l / n, qy = py + MathF.Sin(b) * l / n; Line(c, px, py, qx, qy, color.WithAlpha((byte)(color.Alpha * (1f - 0.7f * i / n))), 0.35f + 0.9f * (1f - i / (float)n) * deep / 3f); if (deep > 1 && i > 0) foreach (int s in new[] { -1, 1 }) Fern(c, qx, qy, b + s * 1.0f, l * 0.30f * (1f - i / (float)n), deep - 1, seed * 3 + i * 2 + s, color); px = qx; py = qy; }
    }

    // ---- 4 ----

    static void HatTrick(Stage s, SKCanvas c)
    {
        s.Camera("hattrick-man"); var cream = C(0xf6e3b4); var gold = C(0xf2b53a); var deep = C(0x5a0d12); var night = C(0x1b0a12);
        // The stage: a sun of rays in two reds, a halo of gold
        Rect(c, 0, 0, 560, 830, C(0x7d1218)); Rays(c, 280, 372, 900, 24, C(0xa3201f), 0.065f); s.Glow(P(280, 352), 330, C(0xffb848, 0.90f)); foreach (var (r, w, a) in new[] { (246f, 5f, 1f), (236f, 1.5f, 1f), (258f, 1.5f, 0.8f) }) { using var ring = Atlas.Line(gold.WithAlpha((byte)(255 * a)), w); c.DrawCircle(280, 352, r, ring); }
        c.Save(); using (var disc = new SKPath()) { disc.AddCircle(280, 352, 234); c.ClipPath(disc, SKClipOperation.Intersect, true); s.Sky(118, 590, (0f, C(0x2b0d3a)), (0.55f, C(0x7a1c4a)), (1f, C(0xe0752e))); Rays(c, 280, 372, 500, 36, C(0xffc860, 0.16f)); for (int i = 0; i < 46; i++) Star(c, 60 + 440 * Model.Random(i, 101), 122 + 360 * Model.Random(i, 102), 1.5f + 4.5f * MathF.Pow(Model.Random(i, 103), 2f), C(0xffeec0, 0.9f)); s.Glow(P(280, 330), 230, C(0xffd070, 0.60f)); } c.Restore();
        // The boards he stands on, lamps along the edge
        s.Sky(586, 700, (0f, C(0x8a4a1c)), (0.2f, C(0x6a3212)), (1f, C(0x2c1108))); for (int i = -14; i <= 14; i++) { float x0 = 280 + i * 26, x1 = 280 + i * 46; Line(c, x0, 586, x1, 700, C(0x2a0f06, 0.75f), 1.1f); } Oval(c, 280, 628, 190, 20, C(0x1a0805, 0.55f)); s.Glow(P(280, 622), 260, C(0xffb040, 0.45f), SKBlendMode.Screen, 0.22f);
        // Curtains
        foreach (int side in new[] { -1, 1 }) for (int i = 0; i < 7; i++) { float w = 15.5f, x = side < 0 ? i * w : 560 - (i + 1) * w, swing = 24 * MathF.Sin(MathF.PI * MathF.Min(1f, i / 6f)); using var fold = new SKPath(); fold.MoveTo(x, 0); fold.LineTo(x + w + 0.5f, 0); fold.CubicTo(x + w - side * -swing * 0.2f, 250, x + w + side * swing * 0.9f, 430, x + w - side * -swing * 0.1f + side * i * 2.2f, 640); fold.LineTo(x + side * i * 2.2f, 640); fold.CubicTo(x + side * swing * 0.9f, 430, x, 250, x, 0); fold.Close(); using var g = SKShader.CreateLinearGradient(P(x, 0), P(x + w, 0), [C(0x3e060b), C(0xc4242a), C(0x6d0d14), C(0x3e060b)], [0f, 0.38f, 0.75f, 1f], SKShaderTileMode.Clamp); using var p = new SKPaint { Shader = g, IsAntialias = true }; c.DrawPath(fold, p); }
        // Him, and what he does
        s.Within("hattrick-man", () => { Rect(c, 0, 0, 560, 830, C(0x000000)); }, SKBlendMode.SrcOver); s.Photo("hattrick-man", 1f, Stage.Grade(1.08f, 1.06f, 1.0f, 0.92f, 1.08f)); s.Photo("hattrick-wand", 1f, Stage.Grade(1.05f, 1.05f, 1.0f, 0.9f)); 
        var flight = new[] { s.At(-0.56f, 2.02f, 0.45f), s.At(0f, 2.29f, 0.45f), s.At(0.60f, 2.02f, 0.45f) }; var tip = s.At(-0.74f, 1.92f, 0.52f);
        using (var arc = new SKPath()) { arc.MoveTo(tip); arc.LineTo(flight[0]); arc.CubicTo(P(flight[0].X - 40, flight[0].Y - 62), P(flight[1].X + 60, flight[1].Y - 10), flight[1]); arc.CubicTo(P(flight[1].X - 60, flight[1].Y - 10), P(flight[2].X + 40, flight[2].Y - 62), flight[2]); foreach (var (w, a, b) in new[] { (16f, 0.35f, 8f), (5f, 0.7f, 2f), (1.6f, 1f, 0f) }) s.Edge(arc, C(w < 2 ? 0xfffbe6u : 0xffd060u, a), w, SKBlendMode.Screen, b, true); using var m = new SKPathMeasure(arc); for (int i = 0; i < 90; i++) { m.GetPosition(m.Length * Model.Random(i, 107), out var q); float r = 9 * (Model.Random(i, 108) - 0.5f), u = 9 * (Model.Random(i, 109) - 0.5f) + 5 * Model.Random(i, 110); Star(c, q.X + r * 2, q.Y + u * 2, 0.8f + 3.4f * MathF.Pow(Model.Random(i, 111), 3f), C(0xfff2c4, 0.95f)); } }
        foreach (var f in flight) s.Glow(f, 74, C(0xffd060, 0.75f)); s.Photo("hattrick-pucks", 1f, Stage.Grade(1f, 1.08f, 1.02f, 0.95f, 1.1f)); s.Flare(tip, 9, C(0xffe49a, 0.95f), 0.7f); s.Bloom(7, 0.20f, 0.66f);
        for (int i = 0; i < 13; i++) { float x = 40 + i * 40, y = 640 + 3 * MathF.Abs(i - 6); s.Glow(P(x, y - 4), 44, C(0xffc860, 0.55f)); Oval(c, x, y, 11, 7, C(0x2a120a)); Oval(c, x, y - 4, 7, 6.5f, C(0xfff2c4)); }
        // The name, bent like the front of a circus wagon
        Rect(c, 0, 652, 560, 178, deep); Rect(c, 0, 652, 560, 3, gold); Arch(s, "HAT TRICK", "Limelight", 280, 1010, 312, 64, 62f, cream, gold, night); 
        using (var ribbon = new SKPath()) { ribbon.MoveTo(76, 742); ribbon.LineTo(484, 742); ribbon.LineTo(470, 756); ribbon.LineTo(484, 770); ribbon.LineTo(76, 770); ribbon.LineTo(90, 756); ribbon.Close(); s.Drop(ribbon, 0, 2, 3, C(0x000000, 0.5f)); s.Ink(ribbon, gold); } s.Line("THREE SHOTS.  ONE ILLUSION.", "Federo", 762.5f, 18, night, 0.10f);
        s.Line("THE GREAT FAKINI IN", "Limelight", 45, 21, cream, 0.12f, 280, 3); s.Line("YOU WON’T BELIEVE YOUR ICE", "Federo", 64, 11, gold, 0.24f, 280, 3); 
        s.Billing(792, C(0xe8c98a), ["{PUCK PALACE PICTURES} presents   {STICK VANCE} is {THE GREAT FAKINI}   with {PENNY SHOTT}   {ROSA RINK}   and a rabbit   hats by {BARB TENDER}   directed by {GUS ICING}"], 9.6f, 0.80f); s.Line("NO PUCKS WERE HARMED.  TWO ARE STILL MISSING.", "BarlowBold", 808, 6.4f, C(0xe8c98a), 0.14f);
        // A printed sheet: a frame, paper, ink that did not take everywhere
        foreach (var (d, w) in new[] { (9f, 5f), (17f, 1.2f) }) Frame(c, d, d, 560 - 2 * d, 830 - 2 * d, 3, gold, w); foreach (var (x, y) in new[] { (17f, 17f), (543f, 17f), (17f, 813f), (543f, 813f) }) { Dot(c, x, y, 7, deep); Star(c, x, y, 7, gold); } s.Mist(C(0xf6e3b4), 0.05f, 7, 7, 113, P(280, 0), P(280, 2400), 0.55f, SKBlendMode.SrcOver, 5f); s.Dark(0.4f, 0.55f, 0.5f, 0.5f, C(0x2a0606)); s.Film(0.14f, 4);
    }

    static void Star(SKCanvas c, float x, float y, float r, SKColor color) => Poly(c, color, x, y - r, x + r * 0.2f, y - r * 0.2f, x + r, y, x + r * 0.2f, y + r * 0.2f, x, y + r, x - r * 0.2f, y + r * 0.2f, x - r, y, x - r * 0.2f, y - r * 0.2f);

    /// <summary>Letters along a circle (its middle at x, y), with a rim and a shadow.</summary>
    static void Arch(Stage s, string text, string face, float x, float y, float r, float h, float degrees, SKColor fill, SKColor rim, SKColor shade)
    {
        using var font = new SKFont(Atlas.Face(face), 400f); using var tall = font.GetTextPath("H", P(0, 0)); float k = h / tall.TightBounds.Height, wide = text.Sum(ch => font.MeasureText(ch.ToString())) * k; float arc = degrees * MathF.PI / 180f * r, stretch = arc / wide, at = -degrees / 2f; var all = new SKPath();
        foreach (char ch in text) { float w = font.MeasureText(ch.ToString()) * k * stretch, half = w / r * 90f / MathF.PI; using var one = font.GetTextPath(ch.ToString(), P(0, 0)); one.Transform(SKMatrix.CreateTranslation(-font.MeasureText(ch.ToString()) / 2f, 0).PostConcat(SKMatrix.CreateScale(k * stretch, k)).PostConcat(SKMatrix.CreateTranslation(0, -r)).PostConcat(SKMatrix.CreateRotationDegrees(at + half)).PostConcat(SKMatrix.CreateTranslation(x, y))); all.AddPath(one); at += half * 2f; }
        for (int i = 7; i >= 1; i--) { s.C.Save(); s.C.Translate(i * 0.35f, i * 0.8f); s.Edge(all, shade, 5f, SKBlendMode.SrcOver, 0f, true); s.C.Restore(); } s.Edge(all, rim, 5f, SKBlendMode.SrcOver, 0f, true); s.Ink(all, fill); s.Edge(all, shade.WithAlpha(150), 0.8f); all.Dispose();
    }
}

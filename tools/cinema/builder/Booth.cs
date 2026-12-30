using System.Numerics;
using SkiaSharp;
using WebsiteMOTD;

/// <summary>The photo booth on the lobby's left, and on the wall beside it what came out of it. The curtain, the picture in the glass and the newest photos are the mod's.</summary>
sealed partial class Lobby
{
    /// <summary>Two stools under a lamp. Who sits there looks at a glass, and behind them hangs velvet in folds.</summary>
    void PhotoBooth()
    {
        const float z0 = CinemaPlan.BoothFrom, z1 = CinemaPlan.BoothTo, x1 = CinemaPlan.BoothFront, cx = CinemaPlan.BoothX, high = CinemaPlan.BoothHeight, mid = (z0 + z1) / 2f, half = (z1 - z0) / 2f, deep = x1 + H, in0 = CinemaPlan.BoothInFrom - mid, in1 = CinemaPlan.BoothInTo - mid, face = CinemaPlan.BoothGlassZ, wall = 0.06f, sill = 0.12f, roof = 2.1f;
        m.Split = 0.5f; var red = Rgb(198, 50, 48, 1.35f); var navy = Rgb(26, 42, 100, 1.35f); var cream = Rgb(236, 218, 184, 1.1f); const Model.Side all = Model.Side.All;
        // Seen from the lobby: to the right is towards the hall. The way in is on the left, the wall with the pictures on the right
        var s = new Spot(new(x1, D, mid), X);
        On(Mat.Paint, Ink); Box(s, -half + 0.02f, 0f, -deep, half - 0.02f, 0.05f, -0.02f); On(Mat.Paint, red); Box(s, -half, 0.05f, -deep, half, sill, 0f, 0.012f);
        Box(s, -half, sill, -deep, -half + wall, roof, 0f, 0.012f, all & ~Model.Side.Bottom); Box(s, half - wall, sill, -deep, half, roof, 0f, 0.012f, all & ~Model.Side.Bottom); Box(s, -half + wall, sill, -wall, in0, roof, 0f, 0.012f, all & ~Model.Side.Bottom); Box(s, in1, sill, -wall, half - wall + 0.01f, roof, 0f, 0.012f, all & ~Model.Side.Bottom); Box(s, -half, roof, -deep, half, high, 0f, 0.04f);
        // Rails of chrome round it, below and above, and on the edges of the way in
        On(Mat.Brass, Chrome); foreach (float y in new[] { sill - 0.012f, roof - 0.014f }) { Box(s, -half - 0.007f, y, -0.012f, half + 0.007f, y + 0.026f, 0.009f, 0.006f); foreach (int e in new[] { -1, 1 }) Box(s, e * (half - 0.0015f) - 0.0085f, y, -deep, e * (half - 0.0015f) + 0.0085f, y + 0.026f, -0.01f, 0.006f); } foreach (float x in new[] { in0, in1 }) Box(s, x - 0.012f, sill, -wall - 0.006f, x + 0.012f, roof - 0.01f, 0.006f, 0.005f);
        // Inside: cream walls, a floor of rubber, gold at the back
        float xa = -H + 0.062f, xb = x1 - wall - 0.001f, za = z0 + wall + 0.001f; On(Mat.Paint, cream); m.Panel("booth side", new(xa, D + sill, za), Z * (face - za), Y * (roof - sill), 26f); m.Panel("booth side 2", new(xb, D + sill, face), Z * (CinemaPlan.BoothInTo - face), Y * (roof - sill), 26f); m.Panel("booth ceiling", new(xa, D + roof - 0.001f, face), X * (xb - xa), Z * (za - face), 24f); On(Mat.Pile, Rgb(40, 38, 42)); m.Panel("booth floor", new(xa, D + sill + 0.002f, za), X * (xb - xa), Z * (face - za), 24f);
        { m.Split = 0f; On(Mat.Velvet, Rgb(214, 150, 54)); m.Sheet(150, 5, (u, v) => new Vector3(xa + 0.005f + (xb - xa - 0.01f) * u, D + sill + 0.01f + (roof - sill - 0.012f) * v, za + 0.03f + 0.017f * MathF.Sin(u * MathF.Tau * 21f) + 0.004f * MathF.Sin(u * 31f + v * 2f)), new(7f, 7f), false, Z); m.Split = 0.5f; }
        On(Mat.Paint, cream); m.Shining(White, 1.35f); m.Box(new(cx - 0.42f, D + roof - 0.022f, -12.62f), new(cx + 0.42f, D + roof - 0.002f, -11.82f), 0.006f); On(Mat.Brass, Chrome); foreach (var (a, b, c, d) in new[] { (-0.445f, -12.645f, 0.445f, -12.62f), (-0.445f, -11.82f, 0.445f, -11.795f), (-0.445f, -12.62f, -0.42f, -11.82f), (0.42f, -12.62f, 0.445f, -11.82f) }) m.Box(new(cx + a, D + roof - 0.028f, b), new(cx + c, D + roof, d), 0.004f); lamps.Add(Lamp.Panel(zone, new(cx, D + roof - 0.05f, -12.22f), X * 0.4f, Z * 0.38f, L(White, 4.2f)));
        foreach (int e in new[] { -1, 1 })
        {
            // A stool on a screw. Its seat is as high as those in the hall
            var st = new Spot(new(cx + e * CinemaPlan.BoothApart, D + sill, CinemaPlan.BoothSeatZ), Z); On(Mat.Brass, Chrome); Turned(st, 0f, 0f, 0f, 26, 0f, 0f, 0.15f, 0f, 0.15f, 0.012f, 0.05f, 0.03f, 0.028f, 0.05f, 0.028f, 0.25f, 0.06f, 0.262f, 0f, 0.263f); for (int i = 0; i < 8; i++) Torus(st.P(0f, 0.07f + i * 0.021f, 0f), Y, 0.0285f, 0.0045f, 16, 5); Turned(st, 0f, 0.262f, 0f, 30, 0.17f, -0.002f, 0.181f, 0.002f, 0.181f, 0.012f, 0.17f, 0.014f); On(Mat.Leather, Rgb(176, 24, 34, 1.3f)); Turned(st, 0f, 0.26f, 0f, 30, 0.15f, 0f, 0.172f, 0.008f, 0.178f, 0.03f, 0.168f, 0.056f, 0.12f, 0.066f, 0f, 0.069f);
        }
        BoothMachine(new Spot(new(cx, D, face), -Z), navy, cx - xa, xb - cx, sill, roof);
        // Outside, on the right: a slot where the strip comes out, a mirror over it, and what it is about
        float slot = (in1 + 0.71f) / 2f, up = CinemaPlan.BoothSlotUp; On(Mat.Brass, Chrome); Box(s, slot - 0.088f, up - 0.17f, 0f, slot + 0.088f, up + 0.17f, 0.018f, 0.006f); On(Mat.Paint, Rgb(10, 9, 12, 0.7f)); Box(s, slot - 0.062f, up - 0.14f, 0.0175f, slot + 0.062f, up + 0.14f, 0.019f); On(Mat.Brass, Chrome); Box(s.At(slot, up - 0.143f, 0.019f), -0.066f, 0f, 0f, 0.066f, 0.007f, 0.036f, 0.002f); Box(s.At(slot, up - 0.143f, 0.052f), -0.066f, 0f, 0f, 0.066f, 0.03f, 0.004f, 0.0015f); foreach (float x in new[] { -0.076f, 0.076f }) foreach (float y in new[] { -0.157f, 0.157f }) Faced(s, slot + x, up + y, 0.018f, 10, 0.0065f, 0f, 0.0055f, 0.0025f, 0f, 0.0032f); Print(s, "booth slot", slot, up + 0.235f, 0.002f, 0.085f, 0.75f);
        On(Mat.Brass, Chrome); Faced(s, slot, up + 0.485f, 0f, 40, 0.135f, 0f, 0.135f, 0.012f, 0.128f, 0.018f, 0.117f, 0.018f, 0.115f, 0.01f); On(Mat.Brass, Rgb(236, 240, 246, 2f)); Faced(s, slot, up + 0.485f, 0.0105f, 40, 0.1155f, 0f, 0f, 0.0008f);
        const float pw = 0.78f, ph = pw * 1086f / 760f, pc = 1.085f, py = 1.12f; Print(s, "photo booth", pc, py, 0.0015f, ph, 0.42f, pw); Edging(s, pc, py, pw, ph, 0.012f, 0.008f); lamps.Add(Lamp.Panel(zone, s.P(pc, py, 0.05f), s.X * (pw * 0.45f), Vector3.Cross(s.Z, s.X) * (ph * 0.45f), L(Rgb(255, 196, 160), 0.35f)));
        // The rod for the curtain
        On(Mat.Brass, Gold); Pipe(s, 0.0125f, 12, true, in0 - 0.01f, 2.035f, -0.035f, in1 + 0.01f, 2.035f, -0.035f); foreach (float x in new[] { in0 + 0.004f, in1 - 0.004f }) Lying(s, x - 0.005f, 2.035f, -0.035f, 18, 0f, 0f, 0.024f, 0f, 0.024f, 0.01f, 0f, 0.01f);
        // The name in neon, lamps that run along the roof
        Neon("photos", s.P(0f, 2.63f, 0.02f), s.X, Y, 0.34f, NeonTeal, 1.6f); On(Mat.Paint, Iron); foreach (float x in new[] { -0.55f, 0.55f }) Pipe(s, 0.011f, 7, true, x, high - 0.01f, -0.03f, x, 2.7f, -0.02f, x, 2.7f, 0.005f); Pipe(s, 0.008f, 6, true, -0.62f, 2.6f, -0.022f, 0.62f, 2.6f, -0.022f);
        Row(s.P(-half + 0.135f, 2.226f, 0.004f), s.P(half - 0.135f, 2.226f, 0.004f), s.Z, 0.13f, 0.019f, Shine.Chase, 4f, 2.4f, 0.09f);
        // The side towards the doors: what everybody sees who comes in. The one towards the hall has a mirror
        var e0 = new Spot(new(cx, D, z0), -Z); const float side = 1.66f, sx = 0.08f, sy = 1.105f; Print(e0, "booth side", sx, sy, 0.0015f, side * 1.08f, 0.5f, side); Edging(e0, sx, sy, side, side * 1.08f, 0.014f, 0.009f); lamps.Add(Lamp.Panel(zone, e0.P(sx, sy, 0.06f), e0.X * (side * 0.45f), Vector3.Cross(e0.Z, e0.X) * (side * 0.48f), L(Rgb(255, 196, 160), 0.4f))); Row(e0.P(-0.79f, 2.226f, 0.004f), e0.P(0.93f, 2.226f, 0.004f), e0.Z, 0.13f, 0.019f, Shine.Chase, 4f, 2.4f, 0.09f);
        var e1 = new Spot(new(cx, D, z1), Z); On(Mat.Brass, Rgb(236, 240, 246, 2f)); Box(e1, -0.34f, 0.98f, 0f, 0.34f, 1.94f, 0.004f); Edging(e1, 0f, 1.46f, 0.68f, 0.96f, 0.03f, 0.022f); Print(e1, "booth mirror", 0f, 0.88f, 0.002f, 0.075f, 0.5f); m.Split = 1.4f;
        PhotoWall();
    }

    /// <summary>A frame of metal around a print.</summary>
    void Edging(Spot s, float x, float y, float w, float h, float wide, float deep, Vector4? tint = null)
    {
        On(Mat.Brass, tint ?? Chrome); float a = w / 2f, b = h / 2f; foreach (int e in new[] { -1, 1 }) { Box(s, x - a - wide, y + e * (b + wide / 2f) - wide / 2f, 0f, x + a + wide, y + e * (b + wide / 2f) + wide / 2f, deep, 0.002f); Box(s, x + e * (a + wide / 2f) - wide / 2f, y - b, 0f, x + e * (a + wide / 2f) + wide / 2f, y + b, deep, 0.002f); }
    }

    /// <summary>What one looks at in there: the glass between two tubes of light, and a desk with keys. left, right: how far it goes to both sides.</summary>
    void BoothMachine(Spot s, Vector4 navy, float left, float right, float sill, float roof)
    {
        const float gy = CinemaPlan.BoothGlassUp, gw = CinemaPlan.BoothGlassWide / 2f, gh = CinemaPlan.BoothGlassHigh / 2f; On(Mat.Paint, navy); m.Panel("booth face", s.P(-left, sill, 0f), s.X * (left + right), Y * (roof - sill), 40f);
        On(Mat.Brass, Chrome); foreach (var (a, b) in new[] { (sill, 0.02f), (roof - 0.02f, 0.02f) }) Box(s, -left, a, 0f, right, a + b, 0.008f, 0.003f); foreach (int e in new[] { -1, 1 }) for (int i = 0; i < 7; i++) Faced(s, e * 0.885f, 0.3f + i * 0.285f, 0f, 10, 0.009f, 0f, 0.0075f, 0.004f, 0f, 0.0055f);
        // The glass, let into chrome
        On(Mat.Brass, Chrome); Box(s, -gw - 0.045f, gy - gh - 0.045f, 0f, gw + 0.045f, gy + gh + 0.045f, 0.022f, 0.009f); On(Mat.Paint, Rgb(6, 6, 9, 1.7f)); Box(s, -gw - 0.012f, gy - gh - 0.012f, 0.0215f, gw + 0.012f, gy + gh + 0.012f, 0.0235f);
        // Tubes of milk glass on both sides
        foreach (int e in new[] { -1, 1 }) { On(Mat.Brass, Chrome); Box(s, e * 0.735f - 0.07f, gy - 0.44f, 0f, e * 0.735f + 0.07f, gy + 0.44f, 0.012f, 0.005f); m.Split = 0f; m.Shining(White, 1.75f); m.Tube([s.P(e * 0.735f, gy - 0.4f, 0.034f), s.P(e * 0.735f, gy + 0.4f, 0.034f)], 0.034f, 14, false, true); m.Split = 0.5f; On(Mat.Brass, Chrome); foreach (int f in new[] { -1, 1 }) Turned(s, e * 0.735f, gy + f * 0.415f - 0.02f, 0.034f, 16, 0f, 0f, 0.038f, 0f, 0.038f, 0.04f, 0f, 0.04f); m.Halo(s.P(e * 0.735f, gy, 0.06f), 0.55f, White, 0.16f, Shine.Steady, 0f, s.Z); lamps.Add(Lamp.Panel(zone, s.P(e * 0.735f, gy, 0.075f), s.X * 0.05f, Vector3.Cross(s.Z, s.X) * 0.38f, L(White, 8f))); }
        // Over it what to do, under it a desk with keys: left and right to dress up, up and down for what is behind one, the big one to begin
        Print(s, "booth title", 0f, 1.915f, 0.002f, 0.13f, 1f); On(Mat.Brass, Chrome); foreach (float y in new[] { 1.842f, 1.98f }) Box(s, -0.6f, y, 0f, 0.6f, y + 0.007f, 0.005f, 0.0015f);
        var d = s.At(0f, 0.945f, 0.085f).Tip(-34f); On(Mat.Paint, Rgb(198, 50, 48, 1.35f)); Box(d, -0.66f, -0.12f, -0.1f, 0.66f, 0f, 0.1f, 0.014f); On(Mat.Brass, Chrome); Box(d, -0.664f, -0.016f, 0.096f, 0.664f, -0.004f, 0.104f, 0.003f); Print(art.Sheet("booth keys"), art.Print("booth keys"), d.P(0f, 0.0012f, 0f), d.X, -d.Z, 1.26f, 0.172f);
        foreach (int e in new[] { -1, 1 }) { Button(d, e * 0.075f - 0.41f, 0.005f, 0.026f, Rgb(255, 208, 70), 0.9f); Button(d, e * 0.075f + 0.41f, 0.005f, 0.026f, Rgb(64, 224, 208), 0.9f); } Button(d, 0f, 0.002f, 0.047f, Rgb(255, 54, 44), 1.25f);
        // Below: a grille, a card
        On(Mat.Paint, Ink); Box(s, -0.7f, 0.36f, 0f, -0.2f, 0.66f, 0.004f); On(Mat.Brass, Chrome); for (int i = 0; i < 9; i++) Box(s, -0.69f, 0.378f + i * 0.0315f, 0.003f, -0.21f, 0.392f + i * 0.0315f, 0.011f, 0.003f); Print(s, "booth how", 0.45f, 0.52f, 0.002f, 0.44f, 0.55f); Edging(s, 0.45f, 0.52f, 0.44f * art.PrintAspect("booth how"), 0.44f, 0.01f, 0.006f);
    }

    /// <summary>A key with a lamp in it, in a ring of chrome.</summary>
    void Button(Spot s, float x, float z, float r, Vector4 color, float strength)
    {
        float split = m.Split; On(Mat.Brass, Chrome); Turned(s, x, 0f, z, 26, r * 1.34f, 0f, r * 1.34f, 0.004f, r * 1.22f, 0.008f, r * 1.06f, 0.008f, r * 1.06f, 0.002f); m.Split = 0f; m.Shining(color, strength); Turned(s, x, 0f, z, 26, r, 0.001f, r, 0.011f, r * 0.9f, 0.0155f, r * 0.5f, 0.0175f, 0f, 0.018f); m.Split = split;
    }

    /// <summary>A board of cork beside the booth, where its last strips are pinned. These are the house's own; the mod hangs newer ones over them.</summary>
    void PhotoWall()
    {
        const int across = CinemaPlan.PhotosAcross, down = CinemaPlan.PhotosDown; const float step = CinemaPlan.PhotoStep, drop = CinemaPlan.PhotoDrop, w = CinemaPlan.PhotoWide, h = CinemaPlan.PhotoHigh; float z = CinemaPlan.PhotoZ + (across - 1) * step / 2f, y = CinemaPlan.PhotoUp - (down - 1) * drop / 2f, bw = across * step + 0.1f, bh = down * drop + 0.1f; m.Split = 0.6f;
        var s = new Spot(new(-H, D, z), X); On(Mat.Pile, Rgb(196, 146, 92)); m.Panel("photo board", s.P(-bw / 2f, y - bh / 2f, 0.018f), s.X * bw, Y * bh, 40f); On(Mat.Walnut, DarkWalnut); foreach (int e in new[] { -1, 1 }) { Box(s, -bw / 2f - 0.07f, y + e * (bh / 2f + 0.03f) - 0.04f, 0f, bw / 2f + 0.07f, y + e * (bh / 2f + 0.03f) + 0.04f, 0.042f, 0.01f); Box(s, e * (bw / 2f + 0.03f) - 0.04f, y - bh / 2f, 0f, e * (bw / 2f + 0.03f) + 0.04f, y + bh / 2f, 0.042f, 0.01f); }
        On(Mat.Brass, Gold); foreach (int e in new[] { -1, 1 }) { Box(s, -bw / 2f, y + e * (bh / 2f - 0.006f) - 0.006f, 0.017f, bw / 2f, y + e * (bh / 2f - 0.006f) + 0.006f, 0.046f, 0.002f); Box(s, e * (bw / 2f - 0.006f) - 0.006f, y - bh / 2f, 0.017f, e * (bw / 2f - 0.006f) + 0.006f, y + bh / 2f, 0.046f, 0.002f); }
        for (int i = 0; i < across * down; i++)
        {
            var p = s.At((i % across - (across - 1) / 2f) * step, CinemaPlan.PhotoUp - i / across * drop, 0.021f).Roll(CinemaPlan.PhotoTurn(i)); Print(p, "caught " + i, 0f, 0f, 0f, h, 0f, w); On(Mat.Paint, i % 3 == 0 ? Rgb(214, 36, 44, 1.6f) : i % 3 == 1 ? Rgb(30, 110, 200, 1.6f) : Rgb(244, 190, 50, 1.6f)); Faced(p, 0f, h / 2f - 0.014f, 0.0045f, 14, 0.0035f, 0f, 0.0035f, 0.006f, 0.0085f, 0.008f, 0.0085f, 0.013f, 0.006f, 0.0155f, 0f, 0.016f);
        }
        // Over it a plate with its name, and a lamp for pictures
        float py = y + bh / 2f + 0.21f; On(Mat.Brass, Gold); Box(s, -0.64f, py - 0.095f, 0f, 0.64f, py + 0.095f, 0.02f, 0.006f); Print(s, "caught", 0f, py, 0.0215f, 0.16f, 0f, 1.24f); foreach (int e in new[] { -1, 1 }) Bent(s, 0.009f, 8, true, 5, e * 0.45f, py + 0.09f, 0.01f, e * 0.45f, py + 0.2f, 0.05f, e * 0.45f, py + 0.22f, 0.17f, e * 0.45f, py + 0.17f, 0.24f);
        On(Mat.Brass, Gold); m.Split = 0f; m.BothSides(() => m.Sheet(1, 10, (u, v) => { float a = MathF.PI * (0.02f + 0.96f * v); return s.P(-0.7f + 1.4f * u, py + 0.165f + 0.042f * MathF.Sin(a), 0.25f + 0.045f * MathF.Cos(a)); }, new(2f, 0.3f), false, Y)); m.Shining(WarmGlow, 1.7f); m.Rod(s.P(-0.68f, py + 0.176f, 0.25f), s.P(0.68f, py + 0.176f, 0.25f), 0.016f, 8, true); m.Split = 1.4f; foreach (float x in new[] { -0.45f, 0f, 0.45f }) lamps.Add(Lamp.Spot(zone, s.P(x, py + 0.13f, 0.30f), new(-0.36f, -1f, 0f), 20f, 64f, L(WarmGlow, 2.3f)));
    }
}

sealed partial class Art
{
    /// <summary>One of the strips the house has pinned up: made in the booth itself (characters/strip-*.png), or as long as there is none something like it.</summary>
    static void Strip(SKCanvas c, int number, float x, float y, float w, float h)
    {
        if (File.Exists(Path.Combine(Stage.Photos, "strip-" + number + ".png"))) { using var p = new SKPaint { IsAntialias = true }; c.DrawImage(Photo("strip-" + number), R(x, y, w, h), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), p); return; }
        Rect(c, x, y, w, h, C(0xf7f3ea)); uint[] back = [0x9fd8e8, 0xf7cf6b, 0xbfe3a0, 0xe8a7c8, 0xf0a070, 0xa8b4f0]; float k = w / 768f; for (int i = 0; i < 4; i++) { var at = R(x + 48 * k, y + (48 + i * 528) * k, 672 * k, 504 * k); Down(c, at.Left, at.Top, at.Width, at.Height, C(back[(number + i) % 6]), C(back[(number + i) % 6])); Someone(c, "line-" + (1 + (number + i * 2) % 5), Bust, at, null, i % 2 == 1, 0, true); Vignette(c, at.Left, at.Top, at.Width, at.Height, 0.3f); }
    }

    /// <summary>What is printed on the photo booth and around it.</summary>
    static void PhotoBooth(Action<string, int, int, Action<SKCanvas, float, float>> add)
    {
        for (int i = 0; i < WebsiteMOTD.CinemaPlan.PhotosAcross * WebsiteMOTD.CinemaPlan.PhotosDown; i++) { int k = i; add("caught " + i, 256, 768, (c, w, h) => Strip(c, k, 0, 0, w, h)); }
        // Towards the doors, 1.66 x 1.79 m
        add("booth side", 1000, 1080, (c, w, h) =>
        {
            Down(c, 0, 0, w, h, C(0x15798a), C(0x07323e)); Rays(c, w / 2, h * 0.56f, 1300, 36, C(0x2494a4, 0.55f)); Glow(c, w / 2, h * 0.56f, 560, C(0x9af0f0, 0.34f)); Deco(c, 20, 20, w - 40, h - 40, C(0xf0c667), 1.7f);
            // Three strips, spread out like a hand of cards
            foreach (var (n, x, y, turn) in new[] { (4, w * 0.255f, 652f, -13f), (9, w * 0.745f, 652f, 13f), (6, w * 0.5f, 626f, 0f) }) Turned(c, x, y, turn, () => { const float sw = 218, sh = 654; using (var shade = new SKPaint { Color = SKColors.Black.WithAlpha(150), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 13) }) c.DrawRect(-sw / 2 + 7, -sh / 2 + 13, sw, sh, shade); Strip(c, n, -sw / 2, -sh / 2, sw, sh); });
            Thick(c, "Smile!", "Lobster", w * 0.21f, 58, w * 0.58f, 184, C(0xfff4d8), C(0x8a1622), 9, 10, 9, C(0x5a0c14));
            // A ribbon along the bottom
            Poly(c, C(0x7a1019), 40, 968, 118, 944, 118, 1040, 40, 1022, 66, 996); Poly(c, C(0x7a1019), w - 40, 968, w - 118, 944, w - 118, 1040, w - 40, 1022, w - 66, 996); using (var shade = new SKPaint { Color = SKColors.Black.WithAlpha(130), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 9) }) c.DrawRect(R(92, 930, w - 184, 92), shade); Down(c, 92, 922, w - 184, 92, C(0xe03442), C(0xb01c2a)); Frame(c, 101, 931, w - 202, 74, 2, C(0xffd98a), 3); Text(c, "FOUR POSES  \u2022  ON THE HOUSE", "Righteous", 138, 945, w - 276, 46, C(0xfff4d8));
            Grain(c, w, h, 641, 0.25f);
        });
        add("booth slot", 160, 80, (c, w, h) => { Rect(c, 0, 0, w, h, C(0xfff0cc)); Frame(c, 4, 4, w - 8, h - 8, 6, C(0xb01c2a), 3); Text(c, "YOUR STRIP", "Righteous", 14, 13, w - 28, 24, C(0xb01c2a)); foreach (float x in new[] { 52f, 80f, 108f }) Poly(c, C(0x15798a), x - 10, 48, x + 10, 48, x, 66); });
        add("booth mirror", 500, 60, (c, w, h) => { Down(c, 0, 0, w, h, C(0xf0cf86), C(0xb98a3c)); Frame(c, 5, 5, w - 10, h - 10, 6, C(0x4a2c10), 2.4f); Text(c, "HELMET STRAIGHT?", "Limelight", 40, 15, w - 80, h - 30, C(0x3a1c08)); foreach (float x in new[] { 20f, w - 20f }) { Dot(c, x, h / 2, 5, C(0x8a621f)); Line(c, x - 3, h / 2 - 2, x + 3, h / 2 + 2, C(0x3a2408), 1.6f); } });
        // Over the glass, in the colours of the keys below it
        add("booth title", 1100, 143, (c, w, h) =>
        {
            Down(c, 0, 0, w, h, C(0xfff4d8), C(0xffe2a8)); string[] what = ["DRESS UP", "PICK A PLACE", "LOOK TOUGH"]; uint[] tone = [0xd89a10, 0x0f8a88, 0xc8202e]; float[] from = [22, 344, 730];
            for (int i = 0; i < 3; i++) { Dot(c, from[i] + 44, h / 2, 38, C(tone[i])); Text(c, (i + 1).ToString(), "Righteous", from[i] + 22, h / 2 - 25, 44, 50, C(0xffffff)); Write(c, what[i], "Righteous", from[i] + 94, h / 2 + 16, 44, C(0x3a1420), SKTextAlign.Left); }
        });
        add("booth keys", 1172, 160, (c, w, h) =>
        {
            Down(c, 0, 0, w, h, C(0xd8dadc), C(0xb0b4b8)); for (int i = 0; i < 80; i++) Line(c, 0, i * 2, w, i * 2, C(0xffffff, 0.06f + 0.10f * Model.Random(i, 651)), 1); Frame(c, 6, 6, w - 12, h - 12, 12, C(0x8a1622), 4); const float a = 204.6f, b = 967.4f; var ink = C(0x2a1620);
            foreach (var (x, up, down, tone) in new[] { (a, "WHAT TO WEAR", "LEFT  /  RIGHT", 0xffd046u), (b, "WHERE TO BE", "UP  /  DOWN", 0x40e0d0u) }) { Round(c, x - 158, 45, 316, 74, 37, C(0x24161c)); Text(c, up, "Righteous", x - 120, 17, 240, 20, ink); Text(c, down, "BarlowBold", x - 120, 127, 240, 15, ink); foreach (int e in new[] { -1, 1 }) if (x == a) Poly(c, C(tone), x + e * 122, 68, x + e * 122, 98, x + e * 144, 83); else Poly(c, C(tone), x + e * 133 - 15, 83 - e * 11, x + e * 133 + 15, 83 - e * 11, x + e * 133, 83 + e * 11); }
            Dot(c, w / 2, h / 2 + 2, 73, C(0x24161c)); foreach (int e in new[] { -1, 1 }) Text(c, e < 0 ? "PRESS" : "TO START", "Righteous", w / 2 + (e < 0 ? -194 : 86), 60, 108, 26, C(0xb01c2a)); Text(c, "JUMP", "BarlowBold", w / 2 + 104, 94, 72, 15, ink); foreach (float x in new[] { 24f, w - 24f }) foreach (float y in new[] { 24f, h - 24f }) { Dot(c, x, y, 7, C(0x8a8e94)); Line(c, x - 4, y - 3, x + 4, y + 3, C(0x3a3e44), 2); }
        });
        add("caught", 1240, 160, (c, w, h) => { Down(c, 0, 0, w, h, C(0xf2d08a), C(0xc09040)); Frame(c, 9, 9, w - 18, h - 18, 8, C(0x5a3410), 4); Text(c, "CAUGHT ON FILM", "Limelight", 190, 32, w - 380, 68, C(0x3a1c08)); Write(c, "the last ones out of the booth", "Pacifico", w / 2, 136, 26, C(0x5a3410)); foreach (int e in new[] { -1, 1 }) { float x = w / 2 + e * 510; Round(c, x - 48, 52, 96, 62, 9, C(0x3a1c08)); Round(c, x - 20, 40, 40, 18, 5, C(0x3a1c08)); Dot(c, x, 83, 24, C(0xf2d08a)); Dot(c, x, 83, 18, C(0x3a1c08)); Dot(c, x - 6, 77, 5, C(0xfff0c8)); Dot(c, x + 36, 64, 4.4f, C(0xf2d08a)); } });
        // In the band of the tall hat
        add("hat ticket", 104, 108, (c, w, h) => { Rect(c, 0, 0, w, h, C(0xf6ecd0)); Frame(c, 5, 5, w - 10, h - 10, 4, C(0x8a1622), 2.4f); Text(c, "ADMITS", "Limelight", 16, 16, w - 32, 15, C(0x8a1622)); Text(c, "1", "Limelight", 34, 38, w - 68, 36, C(0x2a1410)); Text(c, "HAT", "Limelight", 26, 80, w - 52, 14, C(0x8a1622)); });
    }
}

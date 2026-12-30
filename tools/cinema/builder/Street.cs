using System.Numerics;
using WebsiteMOTD;

/// <summary>Outside, at night, the evening of a premiere: the front of the palace with its marquee, the shops beside it, the houses opposite.</summary>
sealed partial class Street : Builder
{
    const float R = CinemaPlan.Road, F = CinemaPlan.Facade, K = CinemaPlan.Kerb;
    const float PalaceHalf = 13.4f;             // the palace's own front; beyond it are the neighbours
    const float Under = CinemaPlan.MarqueeUnder, Head = Under + 2.35f;   // the marquee's underside and the top of its face
    const float FarKerb = -49.4f, Opposite = -52.4f;
    const float Night = 6f;                     // texels to a metre where nobody gets near

    public Street(Model model, List<Lamp> lamps, Art art) : base(model, lamps, art, Zone.Street) { }

    public void Build()
    {
        m.Zone = Zone.Street;
        Ground(); Carpet(); Front(); Marquee(); Tower(); Recess(); BoxOffice(); Neighbours(); Across(); Furniture(); Premiere(); Sky();
    }

    // ---- the ground ----

    void Ground()
    {
        On(Mat.Asphalt, Rgb(58, 58, 62)); m.Panel("road", new(-25f, R, FarKerb), new(50f, 0, 0), new(0, 0, K - 0.16f - FarKerb), 13f);
        foreach (int s in new[] { -1, 1 }) { float x0 = s < 0 ? -75f : 25f; On(Mat.Asphalt, Rgb(58, 58, 62)); m.Panel("road far", new(x0, R, FarKerb), new(50f, 0, 0), new(0, 0, K - 0.16f - FarKerb), 4f); On(Mat.Paving, Rgb(140, 134, 126)); m.Panel("pavement far", new(x0, D, K - 0.03f), new(50f, 0, 0), new(0, 0, F - K + 0.03f), 4f); }
        On(Mat.Paving, Rgb(150, 143, 134)); m.Panel("pavement", new(-25f, D, K - 0.03f), new(50f, 0, 0), new(0, 0, -36.2f - K + 0.03f), 14f);
        foreach (int s in new[] { -1, 1 }) m.Panel("pavement side", new(s < 0 ? -25f : 9f, D, -36.2f), new(16f, 0, 0), new(0, 0, F + 36.2f), 14f);
        On(Mat.Paving, Rgb(130, 126, 120)); m.Panel("pavement opposite", new(-75f, D, Opposite), new(150f, 0, 0), new(0, 0, FarKerb - Opposite + 0.03f), 4f);
        // Kerbs, stone by stone
        for (int i = -16; i < 16; i++)
        {
            On(Mat.Marble, Rgb(150, 148, 146, 0.5f)); m.Box(new(i * 1.55f + 0.006f, R - 0.1f, K - 0.16f), new(i * 1.55f + 1.544f, D + 0.004f, K), 0.02f, Model.Side.All & ~Model.Side.Bottom);
            m.Box(new(i * 1.55f + 0.006f, R - 0.1f, FarKerb), new(i * 1.55f + 1.544f, D + 0.004f, FarKerb + 0.16f), 0.02f, Model.Side.All & ~Model.Side.Bottom);
        }
        foreach (int s in new[] { -1, 1 }) { On(Mat.Marble, Rgb(150, 148, 146, 0.5f)); m.Split = 6f; m.Box(new(s * 24.8f, R - 0.1f, K - 0.16f), new(s * 75f, D + 0.004f, K)); m.Box(new(s * 24.8f, R - 0.1f, FarKerb), new(s * 75f, D + 0.004f, FarKerb + 0.16f)); m.Split = 1.4f; }
        // Painted lines
        for (int i = -24; i <= 24; i++) { if (MathF.Abs(i * 3f) < 3.2f) continue; On(Mat.Paint, Rgb(196, 188, 160, 0.3f)); m.Flat(new(i * 3f - 0.85f, R + 0.004f, -45.46f), new(i * 3f + 0.85f, R + 0.004f, -45.46f), new(i * 3f + 0.85f, R + 0.004f, -45.34f), new(i * 3f - 0.85f, R + 0.004f, -45.34f), Y); }
        // Manhole covers and gutters
        foreach (var at in new[] { new Vector3(6.4f, R, -44.1f), new Vector3(-9.6f, R, -46.2f) }) { On(Mat.Paint, Rgb(44, 44, 46, 1.1f)); m.Lathe(at, Y, [new(0.38f, 0f), new(0.38f, 0.006f), new(0.355f, 0.008f), new(0.35f, 0.002f), new(0.33f, 0.002f), new(0.325f, 0.008f), new(0.12f, 0.008f), new(0.115f, 0.003f), new(0f, 0.003f)], 28); for (int k = 0; k < 16; k++) { float a = k * MathF.Tau / 16f; var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); m.Oriented(at + d * 0.225f + Y * 0.008f, d, Y, Vector3.Cross(d, Y), new(0.085f, 0.004f, 0.016f)); } }
        foreach (float x in new[] { -17.4f, 10.2f }) { On(Mat.Paint, Rgb(6, 6, 7, 0.3f)); m.Flat(new(x, R + 0.003f, K - 0.6f), new(x + 0.9f, R + 0.003f, K - 0.6f), new(x + 0.9f, R + 0.003f, K - 0.18f), new(x, R + 0.003f, K - 0.18f), Y); On(Mat.Paint, Rgb(50, 50, 52, 1f)); for (int k = 0; k <= 9; k++) m.Box(new(x + k * 0.1f - 0.018f, R, K - 0.6f), new(x + k * 0.1f + 0.018f, R + 0.012f, K - 0.18f)); m.Box(new(x - 0.02f, R, K - 0.62f), new(x + 0.92f, R + 0.012f, K - 0.58f)); }
    }

    /// <summary>From the middle of the road over the kerb to the box office, where it parts.</summary>
    void Carpet()
    {
        const float h = CinemaPlan.CarpetHalf, up = 0.014f; On(Mat.Pile, Red);
        void Piece(string name, float z0, float z1, float y) { On(Mat.Pile, Red); m.Panel(name, new(-h, y + up, z0), new(2f * h, 0, 0), new(0, 0, z1 - z0), 16f); }
        Piece("carpet road", -47f, K - 0.17f, R); Piece("carpet pavement", K + 0.005f, -33.3f, D);
        On(Mat.Pile, Red); m.Split = 0.6f; m.Flat(new(-h, R + up, K - 0.17f), new(h, R + up, K - 0.17f), new(h, D + up, K - 0.165f + 0.01f), new(-h, D + up, K - 0.155f), -Z); m.Flat(new(-h, D + up, K - 0.165f), new(h, D + up, K - 0.165f), new(h, D + up, K + 0.006f), new(-h, D + up, K + 0.006f), Y); m.Split = 1.4f;
        foreach (int s in new[] { -1, 1 })
        {
            // Hems of gold
            On(Mat.Velvet, Rgb(214, 160, 70)); foreach (var (z0, z1, y) in new[] { (-47f, K - 0.17f, R), (K, -33.3f, D) }) m.Box(new(s * (h - 0.09f), y + up - 0.006f, z0), new(s * (h - 0.04f), y + up + 0.004f, z1), 0f, Model.Side.Top); m.Box(new(s * h - 0.004f, R, -47f), new(s * h + 0.004f, R + up - 0.001f, K - 0.17f)); m.Box(new(s * h - 0.004f, D, K), new(s * h + 0.004f, D + up - 0.001f, -33.3f));
            for (float z = CinemaPlan.RopeFrom; z < CinemaPlan.RopeTo + 0.1f; z += 1.3f) { RopePost(new(s * CinemaPlan.RopeX, D, z)); if (z < CinemaPlan.RopeTo - 0.6f) Rope(new(s * CinemaPlan.RopeX, D, z), new(s * CinemaPlan.RopeX, D, z + 1.3f), Rgb(140, 16, 30)); }
        }
    }

    // ---- the palace's front ----

    /// <summary>The steps its outline goes up in, from the side to the tower: from x, how high.</summary>
    static readonly (float x, float top)[] Steps = [(PalaceHalf, D + 12.2f), (10.6f, D + 13.6f), (7.4f, D + 15.2f), (4.4f, D + 17f)];

    void Front()
    {
        const float open = CinemaPlan.RecessHalf;
        foreach (int s in new[] { -1, 1 })
        {
            // Black stone at the foot, cream above. Between the way in and the edge, a case for a poster
            On(Mat.Noir); m.Panel("foot", new(s < 0 ? -PalaceHalf : open, D, F), new(PalaceHalf - open, 0, 0), Y * 0.95f, 14f); On(Mat.Stone, Cream); m.Panel("front low", new(s < 0 ? -PalaceHalf : open, D + 0.95f, F), new(PalaceHalf - open, 0, 0), Y * (Under - D - 0.95f), 14f);
            On(Mat.Brass, Gold); m.Box(new(s * open, D + 0.93f, F - 0.03f), new(s * PalaceHalf, D + 1.0f, F), 0.008f);
            Poster(s < 0 ? "deep freeze" : "last faceoff", new(s * 11.25f, D + 2.45f, F), X, 2.35f, s < 0 ? "now" : "coming", true);
            Planter(new(s * 9.75f, D, F - 0.62f), 0.6f, 0.42f); Planter(new(s * 12.75f, D, F - 0.62f), 0.6f, 0.42f);
        }
        // Above the marquee, in steps
        for (int i = 0; i < Steps.Length; i++) foreach (int s in new[] { -1, 1 })
        {
            float x0 = i + 1 < Steps.Length ? Steps[i + 1].x : 2.2f, x1 = Steps[i].x, top = Steps[i].top, z = F - 0.16f * i; float w = x1 - x0, left = s < 0 ? -x1 : x0;
            // A slit of a window in each step, frosted glass with a grid
            float half = 0.42f, low = Under + 3.3f, high = top - 1.7f; var hole = new Vector4(w / 2f - half, low - Under, w / 2f + half, high - Under);
            On(Mat.Stone, Cream); m.Panel("front " + i, new(left, Under, z), new(w, 0, 0), Y * (top - Under), 9f, hole);
            float cx = left + w / 2f; On(Mat.Stone, Rgb(190, 170, 136)); m.Flat(new(cx - half, low, z), new(cx - half, low, z + 0.3f), new(cx - half, high, z + 0.3f), new(cx - half, high, z), X); m.Flat(new(cx + half, low, z), new(cx + half, low, z + 0.3f), new(cx + half, high, z + 0.3f), new(cx + half, high, z), -X); m.Flat(new(cx - half, low, z), new(cx + half, low, z), new(cx + half, low, z + 0.3f), new(cx - half, low, z + 0.3f), Y); m.Flat(new(cx - half, high, z), new(cx + half, high, z), new(cx + half, high, z + 0.3f), new(cx - half, high, z + 0.3f), -Y);
            m.Split = 0f; int panes = 7; for (int k = 0; k < panes; k++) { float t = k / (panes - 1f); m.Shining(Vector4.Lerp(Rgb(255, 150, 60), Rgb(255, 214, 140), 1f - t), 0.95f - 0.55f * t); m.Picture(new(cx - half, low + (high - low) * k / panes, z + 0.28f), X * (2f * half), Y * ((high - low) / panes), Vector4.Zero); } m.Split = 1.4f;
            On(Mat.Paint, Rgb(22, 20, 20, 1.1f)); for (int k = 1; k < panes * 2; k++) m.Box(new(cx - half, low + (high - low) * k / (panes * 2f) - 0.012f, z + 0.24f), new(cx + half, low + (high - low) * k / (panes * 2f) + 0.012f, z + 0.275f)); foreach (float d in new[] { -0.14f, 0.14f }) m.Box(new(cx + d - 0.012f, low, z + 0.235f), new(cx + d + 0.012f, high, z + 0.275f));
            On(Mat.Stone, Cream); m.Box(new(cx - half - 0.16f, low - 0.2f, z - 0.12f), new(cx + half + 0.16f, low + 0.003f, z + 0.05f), 0.03f);
            // Ribs at the step's outer edge, bundled like organ pipes, each a bit higher
            On(Mat.Stone, Rgb(240, 222, 188)); for (int k = 0; k < 3; k++) { float rx = s * (x1 - 0.17f - 0.27f * k), h = top + 0.35f + 0.3f * k - Under; m.Lathe(new(rx, Under, z), Y, [new(0f, 0.003f), new(0.125f, 0.003f), new(0.125f, h - 0.16f), new(0.105f, h - 0.07f), new(0.05f, h), new(0f, h + 0.01f)], 12); }
            Tube([new(s * (x1 - 0.98f), Under + 3.1f, z - 0.05f), new(s * (x1 - 0.98f), top - 0.35f, z - 0.05f)], i % 2 == 0 ? NeonTeal : NeonPink, 2.0f, 0.024f, 9f, Shine.Steady, 0f, false, 0.32f, -Z);
            // The top: a band of fans, and a lip
            On(Mat.Paint, Rgb(20, 92, 88, 1.1f)); m.Box(new(left - 0.003f, top - 1.05f, z - 0.05f), new(left + w + 0.003f, top - 0.35f, z + 0.02f)); On(Mat.Brass, Gold); m.Box(new(left, top - 0.36f, z - 0.09f), new(left + w, top - 0.28f, z), 0.01f); m.Box(new(left, top - 1.12f, z - 0.09f), new(left + w, top - 1.04f, z), 0.01f);
            int fans = Math.Max(1, (int)(w / 0.7f)); for (int k = 0; k < fans; k++) { var c = new Vector3(left + (k + 0.5f) * w / fans, top - 1.03f, z - 0.055f); for (int j = 0; j <= 6; j++) { float a = MathF.PI * j / 6f; var d = new Vector3(MathF.Cos(a), MathF.Sin(a), 0f); m.Beam(c + d * 0.1f, c + d * 0.3f, 0.022f, 0.022f); } m.Tube(Enumerable.Range(0, 9).Select(j => { float a = MathF.PI * j / 8f; return c + new Vector3(MathF.Cos(a), MathF.Sin(a), 0f) * 0.31f; }).ToArray(), 0.014f, 5); }
            On(Mat.Stone, Rgb(214, 194, 158)); m.Box(new(left - 0.003f, top - 0.28f, z - 0.16f), new(left + w + 0.003f, top, z + 0.4f), 0.03f); m.Box(new(left - 0.003f, top, z - 0.08f), new(left + w + 0.003f, top + 0.18f, z + 0.4f), 0.03f);
            // Each stands a bit in front of the one beside it
            if (i > 0) { On(Mat.Stone, Cream); m.Flat(new(s * x1, Under, z), new(s * x1, Under, z + 0.16f), new(s * x1, Steps[i - 1].top, z + 0.16f), new(s * x1, Steps[i - 1].top, z), X * s); m.Flat(new(left, Under + 0.006f, z), new(left + w, Under + 0.006f, z), new(left + w, Under + 0.006f, F), new(left, Under + 0.006f, F), -Y); On(Mat.Stone, Rgb(200, 180, 146)); m.Flat(new(s * x1, Steps[i - 1].top, z), new(s * x1, Steps[i - 1].top, z + 6f), new(s * x1, top, z + 6f), new(s * x1, top, z), X * s); }
            // Washed with light from the marquee's roof
            lamps.Add(Lamp.Spot(zone, new(cx, Under + 2.6f, z - 1.5f), new Vector3(0f, 1f, 0.17f), 14f, 58f, L(WarmGlow, 26f), 0.1f));
        }
        // The sides, over the neighbours' roofs. Further down they would stand in the lobby, which is wider than the front
        const float roof = D + 5.6f; On(Mat.Stone, Rgb(170, 150, 120)); m.Split = 5f; foreach (int s in new[] { -1, 1 }) m.Flat(new(s * PalaceHalf, roof, F), new(s * PalaceHalf, roof, F + 12f), new(s * PalaceHalf, Steps[0].top, F + 12f), new(s * PalaceHalf, Steps[0].top, F), X * s); On(Mat.Stone, Cream); foreach (int s in new[] { -1, 1 }) m.Flat(new(s * PalaceHalf, D, F), new(s * PalaceHalf, D, F + 0.4f), new(s * PalaceHalf, roof, F + 0.4f), new(s * PalaceHalf, roof, F), X * s); m.Split = 1.4f;
    }

    void Tower()
    {
        // The blade in the middle, with the name running down it
        const float half = 1.55f, front = F - 2.0f, low = Head + 1.95f, top = D + 21.6f;
        On(Mat.Paint, Rgb(120, 14, 28, 1.05f)); m.Panel("tower", new(-half, Under + 1f, front), X * (2f * half), Y * (top - Under - 1f), 12f);
        foreach (int s in new[] { -1, 1 })
        {
            On(Mat.Stone, Cream); m.Panel("tower side", s < 0 ? new Vector3(-half, Under + 1f, F) : new Vector3(half, Under + 1f, front), Z * (s < 0 ? -(F - front) : F - front), Y * (top - Under - 1f), 9f);
            // Shoulders beside it
            for (int k = 0; k < 3; k++) { float x0 = half + 0.42f * k, h = top - 1.5f - 1.5f * k, z = front + 0.3f + 0.42f * k; On(Mat.Stone, k == 1 ? Rgb(196, 174, 138) : Cream); m.Box(new(s * x0, Under + 1f, z), new(s * (x0 + 0.42f), h, F), 0.03f, Model.Side.All & ~(Model.Side.Bottom | Model.Side.Front)); On(Mat.Brass, Gold); m.Box(new(s * (x0 - 0.01f), h, z - 0.04f), new(s * (x0 + 0.45f), h + 0.1f, z + 0.5f), 0.02f); }
            // Neon up its edges, meeting in an arch at the top
            for (int k = 0; k < 3; k++) { float x = half - 0.1f - 0.11f * k; Tube([new(s * x, low - 0.5f, front - 0.05f), new(s * x, top - 0.6f - 0.15f * k, front - 0.05f)], k == 1 ? NeonGold : NeonRed, 2.4f, 0.026f, k == 1 ? 14f : 7f, Shine.Steady, 0f, false, 0.36f, -Z); }
        }
        for (int k = 0; k < 3; k++) { float x = half - 0.1f - 0.11f * k, y = top - 0.6f - 0.15f * k; Tube(Enumerable.Range(0, 13).Select(i => { float a = MathF.PI * i / 12f; return new Vector3(-MathF.Cos(a) * x, y + MathF.Sin(a) * x * 0.62f, front - 0.05f); }).ToArray(), k == 1 ? NeonGold : NeonRed, 2.4f, 0.026f, 0f, Shine.Steady, 0f, false, 0.36f, -Z); }
        On(Mat.Paint, Rgb(120, 14, 28, 1.05f)); m.Split = 0f; m.Fill(Outline.Of(Enumerable.Range(0, 21).Select(i => { float a = MathF.PI * i / 20f; return new Vector2(MathF.Cos(a) * half, MathF.Sin(a) * half * 0.72f); }).ToArray()), p => new(p.X, top + p.Y, front), -Z); On(Mat.Brass, Gold); m.Split = 1.4f; m.Tube(Enumerable.Range(0, 21).Select(i => { float a = MathF.PI * i / 20f; return new Vector3(MathF.Cos(a) * half, top + MathF.Sin(a) * half * 0.72f, front + 0.02f); }).ToArray(), 0.07f, 8, false, true);
        const string name = "PALACE"; const float letter = 1.24f, step = 1.68f; float first = D + 10.5f + (name.Length - 1) * step;
        for (int i = 0; i < name.Length; i++) Raised(name[i].ToString(), "Limelight", new(0f, first + letter / 2f - i * step, front), X, Y, letter, 0.16f, Rgb(255, 226, 170), 0.95f, Gold, 0f, Shine.Steady, 0f, 0.17f, Bulbs);
        for (int i = 0; i < 4; i++) lamps.Add(Lamp.Panel(zone, new(0f, D + 11.6f + i * 2.5f, front - 0.3f), X * 0.5f, Y * -1.2f, L(Rgb(255, 170, 90), 1.5f)));
        // The crest: a puck in a sun, two sticks behind it
        var c = new Vector3(0f, top + 2.25f, front + 0.15f); On(Mat.Brass, Gold);
        for (int i = 0; i < 24; i++) { float a = MathF.Tau * i / 24f, r = i % 2 == 0 ? 1.95f : 1.55f; var d = new Vector3(MathF.Sin(a), MathF.Cos(a), 0f); m.Three(new(c + d * r, -Z, default), new(c + new Vector3(MathF.Sin(a + 0.09f), MathF.Cos(a + 0.09f), 0f) * 1.0f - Z * 0.05f, -Z, default), new(c + new Vector3(MathF.Sin(a - 0.09f), MathF.Cos(a - 0.09f), 0f) * 1.0f - Z * 0.05f, -Z, default), -Z); m.Bulb(c + d * (r - 0.1f) - Z * 0.03f, -Z, 0.045f, Bulbs, 2.6f, Shine.Chase, i / 6f % 1f, 0.24f); }
        m.Lathe(c, -Z, [new(1.12f, -0.1f), new(1.12f, 0.06f), new(1.04f, 0.10f), new(1.0f, 0.05f), new(0f, 0.05f)], 36); foreach (int s in new[] { -1, 1 }) { On(Mat.Walnut, Rgb(196, 142, 84)); var a = c + new Vector3(-s * 1.15f, 1.2f, -0.12f); var b = c + new Vector3(s * 0.95f, -1.15f, -0.12f); m.Beam(a, b, 0.05f, 0.11f, 0.01f); m.Beam(b, b + new Vector3(s * 0.5f, 0.06f, 0f), 0.05f, 0.14f, 0.01f); }
        On(Mat.Paint, Rgb(16, 16, 18, 1.4f)); m.Lathe(c - Z * 0.08f, -Z, [new(0.62f, 0f), new(0.64f, 0.03f), new(0.64f, 0.20f), new(0.61f, 0.23f), new(0f, 0.23f)], 32); Raised("PP", "Limelight", c - Z * 0.31f, X, Y, 0.4f, 0.03f, Gold, 0f, Gold); Tube(Enumerable.Range(0, 36).Select(i => { float a = MathF.Tau * i / 36f; return c + new Vector3(MathF.Cos(a) * 0.78f, MathF.Sin(a) * 0.78f, -0.12f); }).ToArray(), NeonTeal, 2.6f, 0.028f, 0f, Shine.Steady, 0f, true, 0.3f, -Z); lamps.Add(Lamp.Disc(zone, c - Z * 0.5f, Z, 0.7f, L(NeonTeal, 1.6f))); lamps.Add(Lamp.Disc(zone, c - Z * 0.6f, -Z, 0.5f, L(WarmGlow, 0.8f)));
        foreach (int s in new[] { -1, 1 }) lamps.Add(Lamp.Spot(zone, new(s * 1.6f, Head + 0.9f, front - 1.4f), new Vector3(-s * 0.05f, 1f, 0.12f), 10f, 36f, L(WarmGlow, 60f), 0.1f));
    }

    // ---- the marquee ----

    const float MF = CinemaPlan.MarqueeFront, FH = CinemaPlan.MarqueeFrontHalf, BH = CinemaPlan.MarqueeBackHalf;
    static readonly Vector2 BackLeft = new(-BH, F), FrontLeft = new(-FH, MF), FrontRight = new(FH, MF), BackRight = new(BH, F);

    void Marquee()
    {
        // Its underside: a field of bulbs between ribs of brass, brightest over the doors
        On(Mat.Paint, Rgb(238, 214, 170, 1.2f)); var chart = m.NewChart("under the marquee", new(-9.8f, Under, F), new(19.6f, 0, 0), new(0, 0, -4.7f), -Y, 12f); m.Chart = chart;
        m.Quad(new(new(BackLeft.X, Under, F), -Y, m.Project(new(BackLeft.X, 0, F), Y)), new(new(BackRight.X, Under, F), -Y, m.Project(new(BackRight.X, 0, F), Y)), new(new(FrontRight.X, Under, FrontRight.Y), -Y, m.Project(new(FrontRight.X, 0, FrontRight.Y), Y)), new(new(FrontLeft.X, Under, FrontLeft.Y), -Y, m.Project(new(FrontLeft.X, 0, FrontLeft.Y), Y)), -Y); m.Chart = null;
        bool In(float x, float z, float edge) => z > -38.6f + edge && z < F - edge * 0.2f && MathF.Abs(x) < 6.5f + (z + 38.6f) / 4.6f * 3.2f - edge * 1.2f;
        int n = 0; for (float z = -38.2f; z < F; z += 0.52f) for (float x = -9.1f; x <= 9.11f; x += 0.52f) if (In(x, z, 0.35f)) { float ring = MathF.Max(MathF.Abs(x) / 9.7f, MathF.Abs(z + 36.3f) / 2.3f); m.Bulb(new(x, Under - 0.01f, z), -Y, 0.036f, Bulbs, 2.5f, Shine.Chase, 1f - ring * 1.5f % 1f, 0.15f); n++; }
        On(Mat.Brass, Gold); for (float x = -8.32f; x <= 8.4f; x += 2.08f) { float z0 = MathF.Max(-38.55f, -38.6f + MathF.Max(0f, (MathF.Abs(x) - 6.5f) / 3.2f * 4.6f)); m.Box(new(x - 0.03f, Under - 0.07f, z0), new(x + 0.03f, Under, F), 0.01f, Model.Side.All & ~Model.Side.Top); }
        lamps.Add(Lamp.Panel(zone, new(0f, Under - 0.1f, -36.3f), new(6.6f, 0, 0), new(0, 0, 2.1f), L(Rgb(255, 208, 140), -1f) * -1.35f)); foreach (int s in new[] { -1, 1 }) lamps.Add(Lamp.Panel(zone, new(s * 7.6f, Under - 0.1f, -35.2f), new(0.9f, 0, 0), new(0, 0, 1.1f), L(Rgb(255, 208, 140), 1.35f)));
        // Its three faces
        Face(BackLeft, FrontLeft, "left"); Face(FrontLeft, FrontRight, "front"); Face(FrontRight, BackRight, "right");
        // Rounded corners with rings of neon
        foreach (int s in new[] { -1, 1 })
        {
            var at = new Vector3(s * 6.5f, 0, -38.6f); On(Mat.Brass, OldGold); m.Lathe(at + Y * (Under - 0.05f), Y, [new(0f, 0f), new(0.34f, 0f), new(0.40f, 0.06f), new(0.40f, Head - Under + 0.02f), new(0.34f, Head - Under + 0.12f), new(0f, Head - Under + 0.2f)], 20);
            for (int k = 0; k < 7; k++) Tube(Enumerable.Range(0, 20).Select(i => { float a = MathF.Tau * i / 20f; return at + new Vector3(MathF.Cos(a) * 0.44f, Under + 0.3f + k * 0.29f, MathF.Sin(a) * 0.44f); }).ToArray(), k % 2 == 0 ? NeonRed : NeonGold, 2.3f, 0.024f, 0f, Shine.Steady, 0f, true, 0f, default); for (int k = 0; k < 3; k++) m.Halo(at + new Vector3(s * 0.3f, Under + 0.5f + k * 0.7f, -0.45f), 0.8f, NeonRed, 0.25f); lamps.Add(Lamp.Bulb(zone, at + new Vector3(s * 0.4f, (Under + Head) / 2f, -0.6f), 0.35f, L(NeonRed, 1.6f)));
        }
        // On top: a stepped crown, and the name of the house in front of it
        On(Mat.Paint, Rgb(120, 14, 28, 1.05f)); for (int k = 0; k < 4; k++) { float w = 6.1f - 1.15f * k, h = 0.55f + 0.42f * k, z = -38.25f + 0.16f * k; m.Box(new(-w, Head, z), new(w, Head + h, z + 0.3f), 0.02f, Model.Side.All & ~Model.Side.Bottom); }
        On(Mat.Brass, Gold); for (int k = 0; k < 4; k++) { float w = 6.1f - 1.15f * k, h = 0.55f + 0.42f * k, z = -38.25f + 0.16f * k; m.Box(new(-w - 0.03f, Head + h, z - 0.05f), new(w + 0.03f, Head + h + 0.07f, z + 0.33f), 0.015f); }
        On(Mat.Paint, Rgb(40, 36, 36, 0.8f)); m.Split = 3f; m.Quad(new(new(BackLeft.X, Head, F), Y, default), new(new(BackRight.X, Head, F), Y, default), new(new(FrontRight.X, Head, -38.6f), Y, default), new(new(FrontLeft.X, Head, -38.6f), Y, default), Y); m.Split = 1.4f;
        Raised("PUCK PALACE", "Limelight", new(0f, Head + 0.98f, -38.62f), X, Y, 1.42f, 0.2f, Rgb(255, 60, 44), 1.05f, Gold, 0.02f, Shine.Steady, 0f, 0.165f, Bulbs, Iron); On(Mat.Paint, Iron); for (int k = -5; k <= 5; k++) m.Rod(new(k * 0.98f, Head, -38.45f), new(k * 0.98f, Head + 0.4f, -38.55f), 0.018f, 5);
        for (int k = 0; k < 6; k++) m.Halo(new((k - 2.5f) * 1.8f, Head + 1f, -38.95f), 1.7f, NeonRed, 0.15f, Shine.Steady, 0f, -Z); lamps.Add(Lamp.Panel(zone, new(0f, Head + 1f, -39f), X * 4.9f, Y * -0.6f, L(Rgb(255, 104, 60), 1.3f)));
    }

    /// <summary>One side of the marquee: a lit board for the film's name between two rows of running bulbs.</summary>
    void Face(Vector2 from, Vector2 to, string name)
    {
        Vector3 a = new(from.X, Under, from.Y), b = new(to.X, Under, to.Y); var right = Vector3.Normalize(b - a); var n = Vector3.Normalize(Vector3.Cross(Y, right)); float w = (b - a).Length(), h = Head - Under, band = 0.30f; Vector3 At(float x, float y, float d) => a + right * x + Y * y + n * d;
        m.Split = 0f; m.Shining(Rgb(255, 246, 226), 0.96f); float cell = w / MathF.Round(w / 1.35f);
        for (float x = 0f; x < w - 0.1f; x += cell) for (int row = 0; row < 3; row++) { float y0 = band + row * (h - 2f * band) / 3f, y1 = band + (row + 1) * (h - 2f * band) / 3f, k = 0.90f + 0.10f * Model.Random((int)(x * 10), row + 50); m.Shining(Rgb(255, 244, 222), k); m.Picture(At(x, y0, 0.02f), right * cell, Y * (y1 - y0), Vector4.Zero); } m.Split = 1.4f;
        On(Mat.Paint, Rgb(70, 66, 62, 0.9f)); for (float x = cell; x < w - 0.1f; x += cell) m.Oriented(At(x, h / 2f, 0.026f), right, Y, n, new(0.005f, h / 2f - band, 0.006f)); for (int row = 0; row <= 3; row++) foreach (float d in new[] { 0.055f, 0.0f }) { float y = band + row * (h - 2f * band) / 3f + (row == 3 ? -0.02f : 0.045f) + d * 0f; m.Oriented(At(w / 2f, y, 0.03f), right, Y, n, new(w / 2f, 0.010f, 0.012f)); break; }
        foreach (float y in new[] { band / 2f, h - band / 2f })
        {
            On(Mat.Paint, Rgb(120, 14, 28, 1.05f)); m.Oriented(At(w / 2f, y, 0.03f), right, Y, n, new(w / 2f, band / 2f + 0.003f, 0.05f)); On(Mat.Brass, Gold); foreach (float e in new[] { -1f, 1f }) m.Oriented(At(w / 2f, y + e * (band / 2f - 0.02f), 0.05f), right, Y, n, new(w / 2f, 0.028f, 0.06f), 0.01f);
            Row(At(0.42f, y, 0.08f), At(w - 0.42f, y, 0.08f), n, 0.235f, 0.046f, Shine.Chase, 4f, 2.7f, 0.2f);
        }
        m.Places.Add(("board " + name, At(w / 2f, h / 2f, 0.045f), n, new(w - 1.1f, h - 2f * band - 0.1f, 3f, 0f)));
        lamps.Add(Lamp.Panel(zone, At(w / 2f, h / 2f, 0.2f), right * (w * 0.46f), Vector3.Cross(n, right) * (h * 0.36f), L(Rgb(255, 238, 208), name == "front" ? 1.0f : 0.95f)));
    }

    // ---- under the marquee, back to the doors ----

    void Recess()
    {
        const float half = CinemaPlan.RecessHalf, back = CinemaPlan.Doors, inside = CinemaPlan.LobbyFrom; float height = Under - D;
        // The floor: a sun around the box office, in terrazzo with brass between
        var box = new Vector4(-half, -36.2f, half, inside); var centre = new Vector2(0f, CinemaPlan.BoxOfficeZ); var chart = m.NewChart("terrazzo", new(-half, D, -36.2f), new(2f * half, 0, 0), new(0, 0, inside + 36.2f), Y, 16f);
        var colors = new[] { Rgb(226, 206, 172), Rgb(122, 26, 34), Rgb(226, 206, 172), Rgb(38, 40, 44) }; const int rays = 32;
        for (int i = 0; i < rays; i++) { float a = MathF.Tau * i / rays, b = MathF.Tau * (i + 1) / rays; On(Mat.Terrazzo, colors[i % 4]); m.Chart = chart; Tile([Polar(centre, 2.1f, a), Polar(centre, 14f, a), Polar(centre, 14f, b), Polar(centre, 2.1f, b)], box, D, Y); On(Mat.Terrazzo, i % 2 == 0 ? Rgb(20, 74, 74) : Rgb(24, 84, 84)); m.Chart = chart; Tile([Polar(centre, 0f, a), Polar(centre, 2.1f, a), Polar(centre, 2.1f, b)], box, D, Y); }
        On(Mat.Brass, Gold); for (int i = 0; i < rays; i++) { float a = MathF.Tau * i / rays; Inlay(Polar(centre, 2.1f, a), Polar(centre, 14f, a), D, 0.014f, box); Inlay(Polar(centre, 2.1f, a), Polar(centre, 2.1f, a + MathF.Tau / rays), D, 0.03f, box); } foreach (float z in new[] { -36.2f }) Inlay(new(-half, z), new(half, z), D, 0.03f);
        // Ceiling, further in: coffers with a ring of light
        On(Mat.Paint, Rgb(238, 214, 170, 1.1f)); m.Panel("recess ceiling", new(-half, Under, back), X * (2f * half), Z * (F - back), 12f); int k = 0;
        for (float z = F + 0.6f; z < back - 0.2f; z += 0.72f) for (float x = -8.4f; x <= 8.41f; x += 0.7f) m.Bulb(new(x, Under - 0.01f, z), -Y, 0.036f, Bulbs, 2.3f, Shine.Chase, (k++ % 25) / 6f % 1f, 0.15f); lamps.Add(Lamp.Panel(zone, new(0f, Under - 0.1f, -32f), new(7.6f, 0, 0), new(0, 0, 1.6f), L(Rgb(255, 208, 140), 1.05f)));
        foreach (int s in new[] { -1, 1 })
        {
            // Side walls: black stone, walnut, two posters
            var foot = s < 0 ? new Vector3(-half, D, F) : new Vector3(half, D, back); var along = Z * (s < 0 ? back - F : F - back);
            On(Mat.Noir); m.Panel("recess foot", foot, along, Y * 0.95f, 14f); On(Mat.Walnut, Walnut); m.Panel("recess side", foot + Y * 0.95f, along, Y * (height - 0.95f), 14f); On(Mat.Brass, Gold); m.Box(new(s * half, D + 0.93f, F), new(s * (half - 0.03f), D + 1.0f, back), 0.008f);
            string[] films = s < 0 ? ["overtime", "penguin"] : ["save me", "first check"]; for (int i = 0; i < 2; i++) Poster(films[i], new(s * half, D + 2.32f, F + 1.05f + 1.9f * i), Z * -s, 1.95f, null, false, 0.92f);
            On(Mat.Stone, Cream); m.Box(new(s * half, D, F - 0.05f), new(s * (half - 0.16f), Under, F + 0.12f), 0.03f, Model.Side.All & ~Model.Side.Top);
        }
        Doors();
    }

    void Doors()
    {
        const float z = CinemaPlan.Doors, h = CinemaPlan.WayInHeight, leaf = 2.46f, half = CinemaPlan.RecessHalf; float tall = Under - D; var n = -Z;
        const float a = CinemaPlan.WayInFrom, b = CinemaPlan.WayInTo, p = CinemaPlan.WayInPost, ph = CinemaPlan.WayInPostHalf;
        On(Mat.Walnut, Walnut); m.Panel("doors wall", new(-half, D, z), X * (2f * half), Y * tall, 14f, new(half - b, 0f, half - a, h), new(half + a, 0f, half + b, h));
        int number = 0;
        foreach (int s in new[] { -1, 1 })
        {
            // The frame, its post, and the lights above the doors
            On(Mat.Brass, Gold); const float t = 0.07f; m.Box(new(s * (a - t), D, z - 0.09f), new(s * (a + 0.004f), D + h + t, z + 0.24f), 0.012f); m.Box(new(s * (b - 0.004f), D, z - 0.09f), new(s * (b + t), D + h + t, z + 0.24f), 0.012f); m.Box(new(s * a, D + h - 0.004f, z - 0.09f), new(s * b, D + h + t, z + 0.24f), 0.012f); m.Box(new(s * (p - ph), D, z - 0.1f), new(s * (p + ph), D + h, z + 0.2f), 0.02f); m.Box(new(s * a, D + leaf + 0.02f, z - 0.03f), new(s * b, D + leaf + 0.1f, z + 0.12f), 0.01f);
            On(Mat.Noir); m.Box(new(s * a, D - 0.02f, z - 0.09f), new(s * b, D + 0.006f, z + 0.2f));
            foreach (var (x0, x1) in new[] { (a, p - ph), (p + ph, b) })
            {
                float middle = (x0 + x1) / 2f, wide = (x1 - x0) / 2f; var c = new Vector3(s * middle, D + leaf + 0.1f, z + 0.05f); float up = h - leaf - 0.1f; On(Mat.Brass, Gold);
                for (int i = 1; i < 10; i++) { float r = MathF.PI * i / 10f; var d = new Vector3(MathF.Cos(r), MathF.Sin(r), 0f); float l = MathF.Min(wide / MathF.Max(0.001f, MathF.Abs(d.X)), up / MathF.Max(0.001f, d.Y)); m.Beam(c + d * 0.16f, c + d * l, 0.014f, 0.014f, 0f, false); } m.Tube(Enumerable.Range(0, 9).Select(i => { float r = MathF.PI * i / 8f; return c + new Vector3(MathF.Cos(r), MathF.Sin(r), 0f) * 0.16f; }).ToArray(), 0.012f, 6); On(Mat.Glass); m.Split = 0f; m.Picture(new(s * middle - wide, D + leaf + 0.1f, z + 0.05f), X * (2f * wide), Y * up, Vector4.Zero); m.Split = 1.4f;
                // Two leaves, hung at the sides
                foreach (int side in new[] { -1, 1 }) GlassLeaf("Entrance " + number++, new(s * middle + side * wide, D, z + 0.06f), X * (-side * wide), leaf, n);
            }
            // A fan of light above each way in
            var f = new Vector3(s * (a + b) / 2f, D + h + 0.16f, z - 0.02f); const float fr = 0.92f, fw = 2.72f;
            for (int i = 0; i < 9; i++) { float r0 = MathF.PI * i / 9f, r1 = MathF.PI * (i + 1) / 9f; Vector2 E(float r, float k) => new(MathF.Cos(r) * fw * k, MathF.Sin(r) * fr * k); m.Split = 0f; m.Shining(i % 2 == 0 ? Rgb(255, 178, 88) : Rgb(255, 92, 60), i % 2 == 0 ? 0.95f : 0.75f); m.Fill(Outline.Of([E(r0, 0.26f), E(r0, 0.95f), E((r0 + r1) / 2f, 0.985f), E(r1, 0.95f), E(r1, 0.26f)]), q => f + new Vector3(q.X, q.Y, -0.03f), n); m.Split = 1.4f; }
            On(Mat.Brass, Gold); for (int i = 0; i <= 9; i++) { float r = MathF.PI * i / 9f; m.Beam(f + new Vector3(MathF.Cos(r) * fw * 0.24f, MathF.Sin(r) * fr * 0.24f, -0.04f), f + new Vector3(MathF.Cos(r) * fw, MathF.Sin(r) * fr, -0.04f), 0.03f, 0.04f, 0f, false); } foreach (float q in new[] { 0.24f, 1f }) m.Tube(Enumerable.Range(0, 25).Select(i => { float r = MathF.PI * i / 24f; return f + new Vector3(MathF.Cos(r) * fw * q, MathF.Sin(r) * fr * q, -0.04f); }).ToArray(), 0.024f, 7); m.Box(f + new Vector3(-fw - 0.03f, -0.05f, -0.08f), f + new Vector3(fw + 0.03f, 0.01f, 0.02f), 0.01f);
            lamps.Add(Lamp.Panel(zone, f + new Vector3(0f, 0.45f, -0.25f), X * 2f, Y * -0.32f, L(Rgb(255, 160, 84), 0.85f)));
        }
        // What is behind the panes is the lobby: its light comes out here
        foreach (int s in new[] { -1, 1 }) lamps.Add(Lamp.Panel(zone, new(s * 5.1f, D + 1.4f, z - 0.02f), X * 2.7f, Y * -1.2f, L(Rgb(255, 196, 128), 0.55f)));
        Sconce(new(-1.75f, D + 2.2f, z), n, 0.6f, 5f); Sconce(new(1.75f, D + 2.2f, z), n, 0.6f, 5f);
        On(Mat.Proxy, Rgb(60, 40, 24)); m.Box(new(-half, D, z + 0.10f), new(half, Under, z + 0.18f));
    }

    void BoxOffice()
    {
        const float r = CinemaPlan.BoxOfficeRadius, z = CinemaPlan.BoxOfficeZ; var c = new Vector3(0f, D, z); const float corner = r / 0.9238795f; const int sides = 8;
        Vector3 P(int i, float k, float y) { float a = MathF.Tau * (i + 0.5f) / sides; return c + new Vector3(MathF.Sin(a) * corner * k, y, MathF.Cos(a) * corner * k); }
        void Ring(float k0, float y0, float k1, float y1) { for (int i = 0; i < sides; i++) { Vector3 a = P(i, k0, y0), b = P(i + 1, k0, y0), d = P(i + 1, k1, y1), e = P(i, k1, y1); var n = Vector3.Normalize(Vector3.Cross(e - a, b - a)); var mid = (a + b + d + e) / 4f - c; var outer = new Vector3(mid.X, 0, mid.Z); if (Vector3.Dot(n, outer) < 0f && MathF.Abs(n.Y) < 0.99f) n = -n; if (MathF.Abs(n.Y) >= 0.99f) n = new(0, y1 >= y0 ? 1 : -1, 0); m.Flat(a, b, d, e, n); } }
        On(Mat.Noir); Ring(0.97f, 0f, 0.97f, 1.0f); On(Mat.Walnut, DarkWalnut); m.BothSides(() => Ring(0.955f, 0f, 0.955f, 1.0f)); On(Mat.Brass, Gold); foreach (float y in new[] { 0f, 0.93f }) { Ring(1f, y, 1f, y + 0.08f); Ring(1f, y + 0.08f, 0.96f, y + 0.081f); Ring(1f, y, 0.96f, y - 0.001f); } for (int k = 0; k < 3; k++) { Ring(0.985f, 0.36f + 0.11f * k, 0.985f, 0.39f + 0.11f * k); Ring(0.985f, 0.39f + 0.11f * k, 0.965f, 0.391f + 0.11f * k); }
        On(Mat.Marble, Rgb(226, 214, 190)); Ring(1.07f, 1.0f, 1.07f, 1.05f); Ring(1.07f, 1.05f, 0.7f, 1.051f); Ring(1.07f, 1.0f, 0.7f, 0.999f); m.BothSides(() => Ring(0.7f, 0.999f, 0.7f, 1.051f));
        On(Mat.Brass, Gold); for (int i = 0; i < sides; i++) { m.Beam(P(i, 0.95f, 1.05f), P(i, 0.95f, 2.45f), 0.05f, 0.05f, 0.01f, false); m.Beam(P(i, 0.95f, 2.0f), P(i + 1, 0.95f, 2.0f), 0.025f, 0.025f, 0f, false); }
        On(Mat.Glass); m.Split = 0f; for (int i = 0; i < sides; i++) { Vector3 a = P(i, 0.95f, 1.06f), b = P(i + 1, 0.95f, 1.06f); var n = Vector3.Normalize((a + b) / 2f - c - Y * 1.06f); m.Quad(new(a, n, default), new(b, n, default), new(b + Y * 1.39f, n, default), new(a + Y * 1.39f, n, default), n); } m.Split = 1.4f;
        // Its roof: rings, a dome, a ball
        On(Mat.Paint, Rgb(120, 14, 28, 1.05f)); Ring(1.12f, 2.45f, 1.12f, 2.78f); On(Mat.Brass, Gold); Ring(1.15f, 2.43f, 1.15f, 2.49f); Ring(1.15f, 2.43f, 1.1f, 2.429f); Ring(1.15f, 2.49f, 1.1f, 2.491f); Ring(1.15f, 2.74f, 1.15f, 2.8f); Ring(1.15f, 2.74f, 1.1f, 2.739f); Ring(1.15f, 2.8f, 0.7f, 2.801f); On(Mat.Paint, Rgb(238, 214, 170)); Ring(1.12f, 2.4298f, 0f, 2.4296f);
        On(Mat.Brass, OldGold); m.Lathe(c + Y * 2.8f, Y, [new(1.12f, 0f), new(1.1f, 0.08f), new(0.98f, 0.2f), new(0.78f, 0.32f), new(0.52f, 0.41f), new(0.24f, 0.46f), new(0.1f, 0.48f), new(0.06f, 0.56f), new(0.1f, 0.62f), new(0.1f, 0.68f), new(0.05f, 0.74f), new(0f, 0.75f)], 24);
        int q = 0; for (int i = 0; i < sides; i++) { Vector3 a = P(i, 1.16f, 2.615f), b = P(i + 1, 1.16f, 2.615f); var n = Vector3.Normalize((a + b) / 2f - c - Y * 2.615f); if (i != 3) Row(a, b, n, 0.19f, 0.03f, Shine.Chase, 4f, 2.5f, 0.12f, null, false, q); q += 6; }
        Neon("tickets", c + new Vector3(0f, 2.62f, -r * 1.12f - 0.03f), X, Y, 0.2f, NeonGold, 0.9f);
        // Inside: a counter, the register, rolls of tickets, prices, a stool. And a lamp
        lamps.Add(Lamp.Disc(zone, c + Y * 2.4f, -Y, 0.5f, L(WarmGlow, 4.5f))); m.Shining(WarmGlow, 1.3f); m.Lathe(c + Y * 2.436f, -Y, [new(0.5f, 0f), new(0.46f, 0.03f), new(0f, 0.035f)], 20);
        On(Mat.Walnut, Walnut); m.Box(c + new Vector3(-0.8f, 0.96f, -1.05f), c + new Vector3(0.8f, 1.02f, -0.45f), 0.01f); Till(new Spot(c + new Vector3(-0.45f, 1.02f, -0.72f), Z).Turn(-9f)); Rolls(new Spot(c + new Vector3(0.1f, 1.02f, -0.76f), -Z)); Telephone(new Spot(c + new Vector3(0.52f, 1.02f, -0.66f), Z).Turn(24f)); Banker(new Spot(c + new Vector3(0.1f, 1.02f, -0.55f), Z)); Bell(new Spot(c + new Vector3(-0.13f, 1.051f, -1.02f), -Z));
        { var tray = new Spot(c + new Vector3(0.1f, 1.051f, -1.12f), -Z); On(Mat.Brass, Gold); m.Split = 0f; Turned(tray, 0f, 0f, 0f, 28, 0f, 0.0015f, 0.07f, 0.0015f, 0.088f, 0.008f, 0.092f, 0.009f, 0.089f, 0.0045f, 0.07f, 0f); for (int i = 0; i < 5; i++) { On(Mat.Brass, i % 2 == 0 ? Chrome : OldGold); Turned(tray, 0.045f * MathF.Cos(i * 2.4f) * MathF.Sqrt(i / 5f), 0.0018f + 0.0016f * (i / 3), 0.045f * MathF.Sin(i * 2.4f) * MathF.Sqrt(i / 5f), 14, 0.012f, 0f, 0.0122f, 0.0008f, 0.0118f, 0.0016f, 0f, 0.0016f); } m.Split = 1.4f; }
        { var side = Vector3.Normalize(new(1f, 0f, -1f)); Card("prices", c + side * (r * 0.95f - 0.045f) + Y * 1.56f, Vector3.Normalize(new(1f, 0f, 1f)), Y, 0.62f, 0.9f, Rgb(120, 104, 84)); }  On(Mat.Leather, Rgb(120, 22, 30)); m.Lathe(c + new Vector3(0.05f, 0.68f, 0.05f), Y, [new(0f, 0f), new(0.19f, 0f), new(0.2f, 0.04f), new(0.17f, 0.08f), new(0f, 0.09f)], 16); On(Mat.Brass, Gold); m.Rod(c + new Vector3(0.05f, 0f, 0.05f), c + new Vector3(0.05f, 0.68f, 0.05f), 0.025f, 8);
        m.Tube(Enumerable.Range(0, 16).Select(i => { float a = MathF.Tau * i / 16f; return c + new Vector3(MathF.Cos(a) * 0.09f, 1.5f + MathF.Sin(a) * 0.09f, -r * 0.965f); }).ToArray(), 0.01f, 6, true); m.Places.Add(("box office", c + Y * 1.5f, -Z, default));
    }

    /// <summary>Tickets on three rolls, their ends out towards who buys one. 0.5 wide.</summary>
    void Rolls(Spot s)
    {
        m.Split = 0f; On(Mat.Brass, OldGold); Box(s, -0.27f, 0f, -0.07f, 0.27f, 0.014f, 0.075f, 0.004f); foreach (int e in new[] { -1, 1 }) { Box(s, e * 0.255f - 0.006f, 0.012f, -0.018f, e * 0.255f + 0.006f, 0.118f, 0.018f, 0.003f); Lying(s, e > 0 ? 0.261f : -0.277f, 0.1f, 0f, 14, 0f, 0f, 0.011f, 0.003f, 0.013f, 0.008f, 0.011f, 0.013f, 0f, 0.016f); } Pipe(s, 0.0055f, 8, true, -0.262f, 0.1f, 0f, 0.262f, 0.1f, 0f);
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 0.165f, r = 0.076f - 0.012f * (i % 2); var tint = new[] { Rgb(242, 193, 78, 0.5f), Rgb(222, 104, 84, 0.5f), Rgb(112, 178, 186, 0.5f) }[i]; On(Mat.Paint, tint); Lying(s, x - 0.054f, 0.1f, 0f, 32, 0.02f, 0f, r - 0.002f, 0f, r, 0.002f, r, 0.106f, r - 0.002f, 0.108f, 0.02f, 0.108f);
            On(Mat.Paint, Model.Dim(tint, 0.62f)); foreach (int e in new[] { -1, 1 }) for (float q = 0.028f; q < r - 0.003f; q += 0.0085f) Torus(s.P(x + e * 0.0542f, 0.1f, 0f), s.X, q * s.S, 0.0006f * s.S, 28, 3); On(Mat.Paint, Kraft); foreach (int e in new[] { -1, 1 }) Lying(s, x + (e > 0 ? 0.054f : -0.056f), 0.1f, 0f, 18, 0.0205f, 0f, 0.0205f, 0.002f, 0.012f, 0.002f, 0.012f, 0f);
            Print(s, "ticket", x, 0.1f - 0.022f, r + 0.0012f, 0.05f); Print(s.At(x, 0.1f - 0.071f, r + 0.0085f).Tip(-17f), "ticket", 0f, 0f, 0f, 0.05f); Print(s.At(x, 0.0055f, r + 0.041f).Tip(86f), "ticket", 0f, 0f, 0f, 0.05f);
        }
        m.Split = 1.4f;
    }
    /// <summary>A telephone of black bakelite.</summary>
    void Telephone(Spot s)
    {
        var black = Rgb(17, 17, 19, 1.95f); m.Split = 0f; On(Mat.Paint, black); Box(s, -0.085f, 0f, -0.08f, 0.085f, 0.016f, 0.085f, 0.007f); Loft(s, 24, 3, Vector3.UnitX, 0f, 0.012f, 0f, 0.078f, 0.075f, 0f, 0.03f, -0.002f, 0.072f, 0.066f, 0f, 0.06f, -0.012f, 0.054f, 0.044f, 0f, 0.09f, -0.018f, 0.047f, 0.03f, 0f, 0.105f, -0.018f, 0.048f, 0.026f, 0f, 0.107f, -0.018f, 0.004f, 0.003f);
        foreach (int e in new[] { -1, 1 }) { foreach (float z in new[] { -0.037f, 0.001f }) Bent(s, 0.0058f, 8, true, 3, e * 0.044f, 0.1f, -0.018f, e * 0.05f, 0.112f, z, e * 0.05f, 0.134f, z); Turned(s, e * 0.096f, 0.112f, -0.018f, 20, 0f, 0f, 0.024f, 0f, 0.028f, 0.003f, 0.0285f, 0.016f, 0.022f, 0.026f, 0.012f, 0.033f, 0f, 0.034f); }
        Loft(s, 14, 4, Vector3.UnitZ, -0.1f, 0.132f, -0.018f, 0.004f, 0.004f, -0.092f, 0.137f, -0.018f, 0.014f, 0.012f, -0.06f, 0.146f, -0.018f, 0.0125f, 0.0105f, 0f, 0.151f, -0.018f, 0.0115f, 0.0098f, 0.06f, 0.146f, -0.018f, 0.0125f, 0.0105f, 0.092f, 0.137f, -0.018f, 0.014f, 0.012f, 0.1f, 0.132f, -0.018f, 0.004f, 0.004f);
        var dial = s.At(0f, 0.053f, 0.05f).Tip(38f); On(Mat.Brass, Chrome); Faced(dial, 0f, 0f, -0.012f, 30, 0.039f, 0f, 0.039f, 0.012f, 0.036f, 0.014f, 0f, 0.014f); On(Mat.Paint, Paper); Faced(dial, 0f, 0f, 0.0021f, 30, 0.035f, 0f, 0f, 0.0004f); On(Mat.Paint, black); Faced(dial, 0f, 0f, 0.0025f, 30, 0.0145f, 0f, 0.0145f, 0.003f, 0.012f, 0.004f, 0f, 0.0042f); Torus(dial.P(0f, 0f, 0.0045f), dial.Z, 0.0335f * s.S, 0.0022f * s.S, 30, 5); for (int i = 0; i < 10; i++) { float a = (i * 30f + 45f) * MathF.PI / 180f, b = a + 15f * MathF.PI / 180f; Pipe(dial, 0.0017f, 4, false, MathF.Sin(b) * 0.014f, MathF.Cos(b) * 0.014f, 0.0045f, MathF.Sin(b) * 0.033f, MathF.Cos(b) * 0.033f, 0.0045f); Faced(dial, MathF.Sin(a) * 0.0235f, MathF.Cos(a) * 0.0235f, 0.0026f, 8, 0.0032f, 0f, 0f, 0.0002f); }
        Bent(s, 0.0032f, 6, false, 4, -0.1f, 0.118f, -0.018f, -0.125f, 0.07f, -0.03f, -0.11f, 0.012f, -0.05f, -0.07f, 0.006f, -0.09f); m.Split = 1.4f;
    }
    /// <summary>A lamp with a green shade, as on every old desk.</summary>
    void Banker(Spot s)
    {
        m.Split = 0f; On(Mat.Brass, Gold); Turned(s, 0f, 0f, 0f, 26, 0f, 0f, 0.07f, 0f, 0.072f, 0.006f, 0.05f, 0.014f, 0.016f, 0.022f, 0.009f, 0.04f, 0.0075f, 0.1f, 0.012f, 0.112f, 0.0075f, 0.124f, 0.0075f, 0.25f, 0.012f, 0.262f, 0f, 0.268f); foreach (int e in new[] { -1, 1 }) Bent(s, 0.0045f, 7, false, 3, 0f, 0.255f, 0f, e * 0.09f, 0.268f, 0f, e * 0.128f, 0.262f, 0f, e * 0.128f, 0.25f, 0f); m.Tube([s.P(0.03f, 0.25f, 0f), s.P(0.03f, 0.2f, 0f)], 0.0012f, 4);
        Vector3 Shell(float u, float v, float k) { float a = (v - 0.5f) * 2.7f, e = u * 2f - 1f, taper = 1f - 0.16f * MathF.Pow(MathF.Abs(e), 3f); return s.P(e * 0.13f, 0.222f + MathF.Cos(a) * 0.05f * k * taper, MathF.Sin(a) * 0.062f * k * taper); }
        On(Mat.Paint, Rgb(14, 104, 62, 1.95f)); m.Sheet(16, 14, (u, v) => Shell(u, v, 1f), new(1f, 1f), false, default, true); m.Shining(Rgb(236, 255, 214), 1.5f); m.Sheet(10, 10, (u, v) => Shell(u, v, 0.94f), new(1f, 1f), false, -s.Y); On(Mat.Paint, Rgb(12, 84, 50, 1.9f)); foreach (int e in new[] { -1, 1 }) { var fan = new Model.Corner[11]; for (int i = 0; i <= 10; i++) fan[i] = new(Shell(e < 0 ? 0f : 1f, i / 10f, 1f), s.X * e, default); var mid = new Model.Corner(s.P(e * 0.13f, 0.226f, 0f), s.X * e, default); for (int i = 0; i < 10; i++) m.Three(mid, fan[i], fan[i + 1], s.X * e); }
        lamps.Add(Lamp.Panel(zone, s.P(0f, 0.215f, 0f), s.X * 0.1f, Vector3.Cross(-s.Y, s.X) * 0.045f, L(WarmGlow, 9f))); m.Split = 1.4f;
    }
    void Bell(Spot s) { m.Split = 0f; On(Mat.Paint, Ink); Turned(s, 0f, 0f, 0f, 26, 0f, 0f, 0.043f, 0f, 0.043f, 0.006f, 0.036f, 0.01f); On(Mat.Brass, Gold); Turned(s, 0f, 0.009f, 0f, 26, 0.038f, 0f, 0.0375f, 0.008f, 0.031f, 0.021f, 0.018f, 0.03f, 0.005f, 0.033f, 0.004f, 0.034f, 0.004f, 0.041f, 0.008f, 0.042f, 0.0085f, 0.045f, 0f, 0.047f); m.Split = 1.4f; }

    // ---- the neighbours ----

    /// <summary>A house front with rows of windows. facing: -1 towards the street from our side, 1 from the other.</summary>
    void House(float x0, float x1, float z, int facing, float ground, float top, int floors, int across, Vector4 brick, int seed, float density, float bright = 1f)
    {
        var n = Z * facing; var right = X * -facing; float w = x1 - x0; var origin = new Vector3(facing < 0 ? x0 : x1, D, z); Vector3 At(float x, float y, float d) => origin + right * x + Y * y + n * d;
        float floor = (top - ground - 0.7f) / floors, ww = MathF.Min(1.15f, w / across * 0.52f), wh = floor * 0.58f; var holes = new List<Vector4>();
        for (int f = 0; f < floors; f++) for (int i = 0; i < across; i++) { float cx = (i + 0.5f) * w / across, y = ground + 0.35f + f * floor + floor * 0.18f; holes.Add(new(cx - ww / 2f, y - ground, cx + ww / 2f, y - ground + wh)); }
        On(Mat.Brick, brick); m.Panel("house " + seed, At(0, ground, 0), right * w, Y * (top - ground), density, holes.ToArray());
        m.Split = 7f; On(Mat.Brick, Model.Dim(brick, 0.7f)); float side = MathF.Max(ground, 5.6f); foreach (float x in new[] { 0f, w }) m.Flat(At(x, side, 0f), At(x, side, -7f), At(x, top, -7f), At(x, top, 0f), x > 0f ? right : -right); m.Split = 1.4f;
        var stone = Rgb(150, 140, 124, 0.6f); int k = seed * 37;
        foreach (var o in holes)
        {
            k++; float cx = (o.X + o.Z) / 2f, y0 = ground + o.Y, y1 = ground + o.W; m.Split = 3f; const float deep = 0.2f;
            On(Mat.Brick, Model.Dim(brick, 0.8f)); m.Flat(At(o.X, y0, 0), At(o.X, y0, -deep), At(o.X, y1, -deep), At(o.X, y1, 0), right); m.Flat(At(o.Z, y0, 0), At(o.Z, y0, -deep), At(o.Z, y1, -deep), At(o.Z, y1, 0), -right); m.Flat(At(o.X, y1, 0), At(o.Z, y1, 0), At(o.Z, y1, -deep), At(o.X, y1, -deep), -Y); m.Flat(At(o.X, y0, 0), At(o.Z, y0, 0), At(o.Z, y0, -deep), At(o.X, y0, -deep), Y);
            On(Mat.Stone, stone); m.Oriented(At(cx, y0 - 0.056f, 0f), right, Y, n, new(ww / 2f + 0.1f, 0.06f, 0.1f), 0f); m.Oriented(At(cx, y1 + 0.096f, 0f), right, Y, n, new(ww / 2f + 0.12f, 0.1f, 0.045f), 0f);
            // A room behind it, or a curtain in the dark. Far off only its light
            bool on = Model.Random(k, 3) < 0.46f, there = MathF.Abs(At(cx, 0f, 0f).X) < 44f, near = MathF.Abs(At(cx, 0f, 0f).X) < 27f; var pane = new Spot(At(cx, y0, -deep), n); m.Split = 0f;
            if (on && there) { float lit = (0.6f + 0.6f * Model.Random(k, 6)) * bright; Upstairs(pane, ww, wh, MathF.Min(0.5f, (w / across - ww) / 2f - 0.06f), k, lit, near); lamps.Add(Lamp.Panel(zone, At(cx, (y0 + y1) / 2f, 0.03f), right * (ww / 2f), Vector3.Cross(n, right) * (wh / 2f), L(Rgb(255, 188, 110), lit * 0.3f))); }
            else if (there) Asleep(pane, ww, wh, k, near);
            else if (on) { float lit = (0.25f + 0.35f * Model.Random(k, 6)) * bright; m.Shining(Model.Random(k, 4) < 0.2f ? Rgb(170, 200, 255) : Rgb(255, 190, 110), lit); m.Picture(At(o.X, y0, -deep), right * ww, Y * (wh * 0.55f), Vector4.Zero); m.Shining(Rgb(230, 150, 80), lit * 0.6f); m.Picture(At(o.X, y0 + wh * 0.55f, -deep), right * ww, Y * (wh * 0.45f), Vector4.Zero); }
            else { On(Mat.Paint, Rgb(12, 14, 20, 1.7f)); m.Picture(At(o.X, y0, -deep), right * ww, Y * wh, new(0, 0, 1, 1)); }
            m.Split = 0f; if (there) { On(Mat.Glass); m.Picture(At(o.X, y0, -deep + 0.012f), right * ww, Y * wh, Vector4.Zero); }
            On(Mat.Paint, seed % 2 == 0 ? Rgb(206, 198, 180) : Rgb(52, 60, 54)); m.Oriented(At(cx, (y0 + y1) / 2f, -deep + 0.03f), right, Y, n, new(ww / 2f, 0.028f, 0.03f)); foreach (float e in new[] { -1f, 1f }) { m.Oriented(At(cx + e * (ww / 2f - 0.03f), (y0 + y1) / 2f, -deep + 0.03f), right, Y, n, new(0.03f, wh / 2f, 0.03f)); m.Oriented(At(cx, (y0 + y1) / 2f + e * (wh / 2f - 0.03f), -deep + 0.03f), right, Y, n, new(ww / 2f, 0.03f, 0.03f)); }
            m.Split = 1.4f;
        }
        // The top edge: brackets under a cornice
        m.Split = 4f; On(Mat.Paint, seed % 3 == 0 ? Rgb(44, 58, 52) : Rgb(120, 108, 92)); m.Oriented(At(w / 2f, top + 0.12f, 0.12f), right, Y, n, new(w / 2f, 0.1f, 0.22f), 0f); m.Oriented(At(w / 2f, top - 0.06f, 0.05f), right, Y, n, new(w / 2f, 0.08f, 0.1f), 0f); for (float x = 0.3f; x < w; x += 0.62f) m.Oriented(At(x, top - 0.16f, 0.09f), right, Y, n, new(0.06f, 0.16f, 0.12f)); m.Split = 1.4f;
    }

    void Neighbours()
    {
        // Right: a diner, all light. Left: a shop that sharpens skates
        House(PalaceHalf, 25f, F + 0.05f, -1, 3.9f, 12.4f, 3, 5, Rgb(134, 62, 44), 2, 9f); House(-25f, -PalaceHalf, F + 0.05f, -1, 3.9f, 10.8f, 2, 5, Rgb(112, 84, 66), 5, 9f);
        House(25f, 42f, F + 0.05f, -1, 3.9f, 14f, 4, 7, Rgb(96, 58, 48), 7, 4f, 0.8f); House(-42f, -25f, F + 0.05f, -1, 3.9f, 15f, 4, 7, Rgb(126, 100, 80), 9, 4f, 0.8f); House(42f, 75f, F + 0.05f, -1, 0f, 12f, 4, 12, Rgb(84, 60, 52), 11, 2f, 0.7f); House(-75f, -42f, F + 0.05f, -1, 0f, 13f, 4, 12, Rgb(90, 70, 60), 13, 2f, 0.7f);
        Shop(PalaceHalf + 0.15f, 24.6f, Rgb(24, 110, 104), true); DinerRoom(); Shop(-24.6f, -PalaceHalf - 0.15f, Rgb(36, 54, 84), false); SkateRoom();
        // What is left of the wall at both ends of a shop
        foreach (int s in new[] { -1, 1 }) { On(Mat.Brick, s > 0 ? Rgb(134, 62, 44) : Rgb(112, 84, 66)); m.Box(new(s * (PalaceHalf - 0.02f), D, F - 0.03f), new(s * (PalaceHalf + 0.17f), D + 3.95f, F + 0.42f)); m.Box(new(s * 24.572f, D, F - 0.03f), new(s * 25.03f, D + 3.95f, F + 0.42f)); }
        // Further along on both sides, where nobody gets to: three shops each
        void Along(float x0, float x1, Vector4 paint, string sign, bool neon, Vector4 tone, Goods left, Goods right, Vector4 cloth, int seed) => Coarse(0.55f, () => Front(new(new((x0 + x1) / 2f, D, F + 0.05f), -Z), x1 - x0, paint, sign, neon, tone, left, right, seed, cloth));
        Along(25.05f, 30.7f, Rgb(38, 84, 62), "flowers", true, NeonPink, FloristLeft, FloristRight, Rgb(120, 140, 116), 3); Along(30.7f, 36.3f, Rgb(120, 34, 40), "records", true, NeonGold, RecordsLeft, RecordsRight, Rgb(40, 36, 60), 2); Along(36.3f, 42f, Rgb(36, 56, 92), "barber", false, Rgb(240, 226, 190), BarberLeft, BarberRight, Rgb(150, 150, 146), 6);
        Along(-30.7f, -25.05f, Rgb(104, 60, 34), "tv", true, NeonBlue, SetsLeft, SetsRight, Rgb(56, 50, 48), 7); Along(-36.3f, -30.7f, Rgb(28, 44, 50), "tailor", false, Rgb(236, 190, 96), TailorLeft, TailorRight, Rgb(96, 30, 40), 4); Along(-42f, -36.3f, Rgb(170, 110, 40), "travel", true, NeonTeal, TravelLeft, TravelRight, Rgb(60, 110, 130), 5);
        Neon("diner", new(18.6f, D + 5.0f, F - 0.55f), X, Y, 1.25f, NeonRed, 1.3f); Neon("open", new(18.6f, D + 3.92f, F - 0.42f), X, Y, 0.26f, NeonTeal, 1.4f, Shine.Flicker, 0.3f); On(Mat.Paint, Iron); foreach (float x in new[] { 16.9f, 20.4f }) m.Rod(new(x, D + 5.0f, F), new(x, D + 5.0f, F - 0.52f), 0.02f, 5, true);
        // An arrow of bulbs that points at the door
        var tip = new Vector3(15.3f, D + 4.35f, F - 0.4f); Row(new(15.0f, D + 6.0f, F - 0.4f), new(14.6f, D + 4.9f, F - 0.4f), -Z, 0.17f, 0.035f, Shine.Chase, 4f, 2.6f, 0.16f); Row(new(14.6f, D + 4.9f, F - 0.4f), tip, -Z, 0.17f, 0.035f, Shine.Chase, 4f, 2.6f, 0.16f, null, false, 6);
        Neon("skates", new(-18.9f, D + 4.62f, F - 0.42f), X, Y, 0.42f, NeonBlue, 1.6f); Neon("while", new(-18.9f, D + 4.02f, F - 0.42f), X, Y, 0.30f, NeonPink, 1.2f); 
        // A skate's blade over it, in neon
        var o2 = new Vector3(-18.9f, D + 5.6f, F - 0.42f); Tube(new[] { new Vector2(-1.1f, -0.42f), new(1.0f, -0.42f), new(1.16f, -0.3f), new(1.16f, -0.18f), new(-1.1f, -0.18f), new(-1.22f, -0.3f), new(-1.1f, -0.42f) }.Select(p => o2 + new Vector3(p.X, p.Y, 0)).ToArray(), White, 2.2f, 0.022f, 0f, Shine.Steady, 0f, false, 0.2f, -Z); Tube(new[] { new Vector2(-0.95f, -0.16f), new(-0.95f, 0.75f), new(-0.25f, 0.75f), new(-0.18f, 0.32f), new(0.5f, 0.2f), new(0.98f, 0.06f), new(1.02f, -0.16f), new(-0.95f, -0.16f) }.Select(p => o2 + new Vector3(p.X, p.Y, 0)).ToArray(), NeonBlue, 2.2f, 0.022f, 10f, Shine.Steady, 0f, false, 0.22f, -Z);
    }

    /// <summary>A shop's front: panes, a door, an awning. What is behind them: Diner.cs.</summary>
    void Shop(float x0, float x1, Vector4 frame, bool diner)
    {
        float w = x1 - x0, h = 3.5f, z = F; On(Mat.Paint, frame); m.Box(new(x0, D, z - 0.10f), new(x1, D + 0.62f, z + 0.05f), 0.015f); m.Box(new(x0, D + h, z - 0.16f), new(x1, D + h + 0.42f, z + 0.05f), 0.02f); int panes = 4; float pane = w / panes;
        for (int i = 0; i <= panes; i++) { float x = x0 + i * pane; On(Mat.Paint, frame); m.Box(new(x - 0.07f, D, z - 0.12f), new(x + 0.07f, D + h, z + 0.05f), 0.015f); } m.Box(new(x0, D + 2.72f, z - 0.1f), new(x1, D + 2.8f, z + 0.03f), 0.01f);
        m.Split = 0f; On(Mat.Glass); m.Picture(new(x0, D + 0.62f, z - 0.02f), X * w, Y * (h - 0.62f), Vector4.Zero); m.Split = 1.4f; for (int i = 0; i < panes; i++) { float x = x0 + (i + 0.5f) * pane; if (i == (diner ? 0 : panes - 1)) continue; Painted(diner ? "blueline" : "sharp", new(x, D + 2.5f, z - 0.024f), X, Y, diner ? 0.15f : 0.108f, diner ? Rgb(236, 190, 96) : Rgb(232, 236, 240)); }
        float dx = diner ? x0 + pane * 0.5f : x1 - pane * 0.5f; On(Mat.Paint, Model.Dim(frame, 0.7f)); m.Box(new(dx - 0.55f, D + 0.02f, z - 0.16f), new(dx - 0.46f, D + 2.5f, z - 0.08f), 0.01f); m.Box(new(dx + 0.46f, D + 0.02f, z - 0.16f), new(dx + 0.55f, D + 2.5f, z - 0.08f), 0.01f); m.Box(new(dx - 0.55f, D + 2.4f, z - 0.16f), new(dx + 0.55f, D + 2.5f, z - 0.08f), 0.01f); m.Box(new(dx - 0.55f, D + 0.02f, z - 0.15f), new(dx + 0.55f, D + 0.7f, z - 0.09f), 0.01f); On(Mat.Brass, Gold); m.Rod(new(dx + 0.38f, D + 0.95f, z - 0.2f), new(dx + 0.38f, D + 1.35f, z - 0.2f), 0.014f, 6, true);
        // The awning, striped
        int stripes = (int)(w / 0.42f); float sw = w / stripes; m.BothSides(() => { for (int i = 0; i < stripes; i++) { On(Mat.Velvet, i % 2 == 0 ? Model.Dim(frame, 1.2f) : Rgb(226, 216, 196)); float a = x0 + i * sw; m.Quad(new(new(a, D + h + 0.02f, z - 0.16f), Vector3.Normalize(new(0, 1, -0.8f)), default), new(new(a + sw, D + h + 0.02f, z - 0.16f), Vector3.Normalize(new(0, 1, -0.8f)), new(1, 0)), new(new(a + sw, D + h - 0.62f, z - 1.15f), Vector3.Normalize(new(0, 1, -0.8f)), new(1, 2)), new(new(a, D + h - 0.62f, z - 1.15f), Vector3.Normalize(new(0, 1, -0.8f)), new(0, 2)), new(0, 1, -0.8f)); m.Flat(new(a, D + h - 0.62f, z - 1.15f), new(a + sw, D + h - 0.62f, z - 1.15f), new(a + sw * 0.8f, D + h - 0.84f, z - 1.16f), new(a + sw * 0.2f, D + h - 0.84f, z - 1.16f), -Z); } });
        On(Mat.Paint, Iron); foreach (float x in new[] { x0 + 0.05f, x1 - 0.05f }) m.Rod(new(x, D + h - 0.62f, z - 1.14f), new(x, D + h - 0.9f, z), 0.015f, 5); m.Rod(new(x0, D + h - 0.62f, z - 1.14f), new(x1, D + h - 0.62f, z - 1.14f), 0.015f, 5);
    }

    void Across()
    {
        const float z = Opposite; var houses = new (float x0, float x1, float top, int floors, int across, Vector4 brick, string sign, Vector4 color)[]
        {
            (-75f, -44f, 13f, 4, 11, Rgb(96, 74, 62), null, default), (-44f, -30f, 15.6f, 4, 5, Rgb(120, 58, 44), null, default), (-30f, -18.6f, 12.2f, 3, 4, Rgb(140, 118, 96), "pawn", NeonGold), (-18.6f, -7.4f, 16.4f, 4, 4, Rgb(118, 52, 40), "toys", NeonTeal), (-7.4f, 4.2f, 13.6f, 3, 4, Rgb(92, 70, 62), "bakery", NeonPink), (4.2f, 16.2f, 17.4f, 5, 4, Rgb(132, 74, 52), null, default), (16.2f, 29f, 12.8f, 3, 5, Rgb(104, 88, 80), "nut", NeonGold), (29f, 45f, 15f, 4, 6, Rgb(110, 56, 46), null, default), (45f, 75f, 12.6f, 4, 11, Rgb(92, 76, 66), null, default),
        };
        int seed = 20; foreach (var h in houses)
        {
            seed++; bool near = MathF.Abs((h.x0 + h.x1) / 2f) < 30f; House(h.x0, h.x1, z, 1, near ? 3.9f : 0f, h.top, h.floors, h.across, h.brick, seed, near ? Night : 2f, near ? 0.9f : 0.7f); if (!near) continue;
            // Ground floors: closed for the night, one lamp left on
            var shop = new Spot(new((h.x0 + h.x1) / 2f, D, z), Z); float w = h.x1 - h.x0;
            var (paint, left, right, cloth) = h.sign switch { "pawn" => (Rgb(96, 74, 30), PawnLeft, PawnRight, Rgb(90, 20, 30)), "toys" => (Rgb(170, 34, 36), ToysLeft, ToysRight, Rgb(60, 120, 90)), "bakery" => (Rgb(226, 190, 170), BakeryLeft, BakeryRight, Rgb(230, 220, 200)), "nut" => (Rgb(40, 70, 52), ToolsLeft, ToolsRight, Rgb(110, 96, 74)), _ => ((Vector4, Goods, Goods, Vector4))(Rgb(70, 26, 30), HotelLeft, HotelRight, Rgb(120, 84, 54)) };
            int own = seed; Coarse(0.6f, () => Front(shop, w, paint, h.sign ?? "hotel", true, h.sign == null ? NeonGold : h.color, left, right, own, cloth, h.sign == null ? 1.9f : 1.3f));
        }
        // Fire stairs on the tall one, and the hotel's sign
        On(Mat.Paint, Rgb(26, 26, 28)); for (int f = 0; f < 4; f++) { float y = D + 4.7f + f * 2.6f, x = 10.2f; m.Split = 0f; m.Box(new(x - 2.3f, y, z), new(x + 2.3f, y + 0.05f, z + 1.1f)); for (float a = x - 2.3f; a <= x + 2.31f; a += 0.23f) m.Box(new(a - 0.01f, y, z + 1.08f), new(a + 0.01f, y + 0.95f, z + 1.1f)); m.Box(new(x - 2.3f, y + 0.92f, z + 1.06f), new(x + 2.3f, y + 0.97f, z + 1.12f)); if (f < 3) { m.Beam(new(x + (f % 2 == 0 ? -1.8f : 1.8f), y, z + 0.6f), new(x + (f % 2 == 0 ? 1.5f : -1.5f), y + 2.6f, z + 0.6f), 0.5f, 0.05f); } m.Split = 1.4f; }
        const string hotel = "HOTEL"; On(Mat.Paint, Rgb(20, 26, 40)); m.Box(new(3.4f, D + 5f, z + 0.3f), new(3.9f, D + 11.4f, z + 1.7f), 0.03f); for (int i = 0; i < hotel.Length; i++) foreach (int s in new[] { -1, 1 }) Raised(hotel[i].ToString(), "Righteous", new(3.65f + s * 0.25f, D + 10.6f - i * 1.2f, z + 1f), Z * s, Y, 0.8f, 0.03f, NeonBlue, 1.6f, Steel, 0f, i == 3 ? Shine.Flicker : Shine.Steady, 0.2f); m.Halo(new(3.65f, D + 8.2f, z + 1.2f), 3f, NeonBlue, 0.18f); lamps.Add(Lamp.Panel(zone, new(3.1f, D + 8.2f, z + 1f), Z * 0.6f, Y * -2.9f, L(NeonBlue, 1.2f))); lamps.Add(Lamp.Panel(zone, new(4.2f, D + 8.2f, z + 1f), Z * -0.6f, Y * -2.9f, L(NeonBlue, 1.2f)));
    }

    // ---- what stands in the street ----

    void StreetLamp(Vector3 at)
    {
        On(Mat.Paint, Rgb(20, 34, 30, 1.1f)); m.Lathe(at, Y, [new(0f, 0f), new(0.24f, 0f), new(0.24f, 0.08f), new(0.19f, 0.12f), new(0.19f, 0.55f), new(0.21f, 0.6f), new(0.15f, 0.72f), new(0.10f, 0.95f), new(0.085f, 1.05f), new(0.055f, 1.05f)], 16); m.Fluted(at + Y * 1.05f, 0.075f, 2.55f, 10, 0.012f, 4, 2); m.Lathe(at + Y * 3.6f, Y, [new(0.055f, 0f), new(0.12f, 0.04f), new(0.12f, 0.09f), new(0.07f, 0.14f), new(0.06f, 0.42f), new(0.1f, 0.47f), new(0.03f, 0.6f), new(0f, 0.62f)], 14);
        foreach (int s in new[] { -1, 1 }) { m.Tube(Enumerable.Range(0, 9).Select(i => { float a = MathF.PI * i / 8f; return at + new Vector3(s * (0.31f - MathF.Cos(a) * 0.31f), 3.62f + MathF.Sin(a) * 0.26f - 0.0f, 0f); }).ToArray(), 0.026f, 7); m.Lathe(at + new Vector3(s * 0.62f, 3.52f, 0f), Y, [new(0f, -0.02f), new(0.1f, -0.02f), new(0.12f, 0.02f), new(0.1f, 0.1f), new(0.03f, 0.12f)], 12); }
        foreach (int s in new[] { -1, 1 }) Globe(at + new Vector3(s * 0.62f, 3.32f, 0f), 0.2f, Rgb(255, 224, 170), 1.7f, 11f, 1.15f); Globe(at + Y * 4.42f, 0.24f, Rgb(255, 224, 170), 1.7f, 11f, 1.3f);
    }

    void Hydrant(Spot s)
    {
        var red = Rgb(186, 30, 22, 1.35f); m.Split = 0f; On(Mat.Paint, red); Turned(s, 0f, 0f, 0f, 32, 0f, 0f, 0.17f, 0f, 0.17f, 0.032f, 0.13f, 0.04f, 0.121f, 0.062f, 0.114f, 0.36f, 0.122f, 0.375f, 0.152f, 0.384f, 0.152f, 0.418f, 0.128f, 0.424f, 0.126f, 0.46f, 0.132f, 0.468f, 0.128f, 0.505f, 0.112f, 0.55f, 0.084f, 0.588f, 0.05f, 0.608f, 0.034f, 0.612f, 0f, 0.613f);
        for (int i = 0; i < 8; i++) { float a = MathF.Tau * (i + 0.5f) / 8f; On(Mat.Paint, Model.Dim(red, 0.8f)); Turned(s, MathF.Sin(a) * 0.15f, 0.032f, MathF.Cos(a) * 0.15f, 6, 0.0125f, 0f, 0.0125f, 0.013f, 0f, 0.014f); Turned(s, MathF.Sin(a) * 0.138f, 0.418f, MathF.Cos(a) * 0.138f, 6, 0.0105f, 0f, 0.0105f, 0.011f, 0f, 0.012f); On(Mat.Paint, red); Bent(s, 0.0062f, 6, false, 2, MathF.Sin(a) * 0.129f, 0.5f, MathF.Cos(a) * 0.129f, MathF.Sin(a) * 0.112f, 0.552f, MathF.Cos(a) * 0.112f, MathF.Sin(a) * 0.084f, 0.59f, MathF.Cos(a) * 0.084f, MathF.Sin(a) * 0.045f, 0.612f, MathF.Cos(a) * 0.045f); }
        On(Mat.Brass, OldGold); Turned(s, 0f, 0.612f, 0f, 5, 0.026f, 0f, 0.024f, 0.045f, 0f, 0.047f);
        foreach (var (turn, y, k) in new[] { (0f, 0.255f, 1.25f), (90f, 0.3f, 1f), (-90f, 0.3f, 1f) })
        {
            var n = s.At(0f, y, 0f).Turn(turn); On(Mat.Paint, red); Faced(n, 0f, 0f, 0.09f, 24, 0.052f * k, 0f, 0.05f * k, 0.045f, 0.064f * k, 0.048f, 0.064f * k, 0.062f, 0.05f * k, 0.064f); On(Mat.Paint, Rgb(222, 218, 206, 1.3f)); Faced(n, 0f, 0f, 0.153f, 24, 0.055f * k, 0f, 0.057f * k, 0.004f, 0.057f * k, 0.026f, 0.046f * k, 0.036f, 0.02f * k, 0.041f, 0f, 0.041f); for (int i = 0; i < 12; i++) { float a = MathF.Tau * i / 12f; Pipe(n, 0.0035f, 4, true, MathF.Sin(a) * 0.057f * k, MathF.Cos(a) * 0.057f * k, 0.158f, MathF.Sin(a) * 0.057f * k, MathF.Cos(a) * 0.057f * k, 0.179f); }
            On(Mat.Brass, OldGold); Faced(n, 0f, 0f, 0.192f, 5, 0.018f, 0f, 0.0165f, 0.024f, 0f, 0.025f);
            // Its cap hangs on a chain
            if (k > 1f) continue; On(Mat.Brass, Steel); for (int i = 0; i < 9; i++) { float t = i / 8f; var at = n.P(0.012f * MathF.Sin(t * 5f), -0.052f - 0.05f * MathF.Sin(t * MathF.PI) - 0.02f * t, 0.165f - 0.07f * t); Torus(at, i % 2 == 0 ? n.X : n.Z, 0.0082f, 0.0021f, 9, 4); }
        }
        m.Split = 1.4f;
    }
    void Meter(Spot s)
    {
        m.Split = 0f; On(Mat.Brass, Rgb(150, 156, 164, 0.75f)); Turned(s, 0f, 0f, 0f, 22, 0f, 0f, 0.085f, 0f, 0.085f, 0.012f, 0.055f, 0.022f, 0.036f, 0.05f, 0.031f, 0.08f, 0.031f, 1.0f, 0.043f, 1.008f, 0.043f, 1.045f, 0.03f, 1.055f, 0.03f, 1.09f);
        var line = new List<Vector2> { new(-0.058f, 1.085f), new(0.058f, 1.085f), new(0.076f, 1.125f), new(0.079f, 1.26f) }; for (int i = 0; i <= 14; i++) { float a = MathF.PI * i / 14f; line.Add(new(MathF.Cos(a) * 0.079f, 1.275f + MathF.Sin(a) * 0.079f)); } line.Add(new(-0.079f, 1.26f)); line.Add(new(-0.076f, 1.125f)); var body = Rgb(74, 88, 102, 1.55f); On(Mat.Paint, body); Cut(s, line.ToArray(), 0f, 0f, -0.045f, 0.09f, 1f, true);
        // Dial behind glass, both ways; where the coins go; a handle
        foreach (var f in new[] { s, s.Turn(180f) }) { Print(f, "meter", 0f, 1.284f, 0.0458f, 0.082f, 0.55f); On(Mat.Brass, Chrome); var ring = new List<Vector3>(); for (int i = 0; i <= 16; i++) { float a = MathF.PI * i / 16f; ring.Add(f.P(MathF.Cos(a) * 0.062f, 1.27f + MathF.Sin(a) * 0.062f, 0.047f)); } ring.Add(f.P(-0.062f, 1.238f, 0.047f)); ring.Add(f.P(0.062f, 1.238f, 0.047f)); m.Tube(ring, 0.0042f, 6, true); }
        On(Mat.Brass, Chrome); Box(s, -0.042f, 1.135f, 0.044f, 0.012f, 1.215f, 0.052f, 0.003f); On(Mat.Paint, Ink); Box(s, -0.018f, 1.165f, 0.0515f, -0.0145f, 1.2f, 0.0525f); On(Mat.Brass, OldGold); Faced(s, 0.044f, 1.17f, 0.044f, 18, 0.02f, 0f, 0.02f, 0.012f, 0.014f, 0.017f, 0f, 0.018f); Box(s, 0.0395f, 1.145f, 0.06f, 0.0485f, 1.195f, 0.072f, 0.003f); On(Mat.Paint, Rgb(196, 30, 30, 1.4f)); Box(s, -0.05f, 1.098f, 0.044f, 0.05f, 1.122f, 0.0475f, 0.001f); m.Split = 1.4f;
    }
    void Bin(Spot s)
    {
        var green = Rgb(30, 78, 56, 1.35f); m.Split = 0f; On(Mat.Paint, Ink); Turned(s, 0f, 0.05f, 0f, 28, 0.205f, 0f, 0.226f, 0.76f, 0.232f, 0.765f, 0.222f, 0.76f, 0.2f, 0.3f, 0f, 0.3f); On(Mat.Paint, green); Turned(s, 0f, 0f, 0f, 32, 0f, 0f, 0.232f, 0f, 0.238f, 0.012f, 0.238f, 0.05f, 0.225f, 0.06f, 0f, 0.06f);
        for (int i = 0; i < 28; i++) { float a = MathF.Tau * i / 28f, sx = MathF.Sin(a), cz = MathF.Cos(a); Bent(s, 0.0088f, 6, false, 2, sx * 0.232f, 0.03f, cz * 0.232f, sx * 0.24f, 0.3f, cz * 0.24f, sx * 0.252f, 0.62f, cz * 0.252f, sx * 0.268f, 0.8f, cz * 0.268f, sx * 0.292f, 0.872f, cz * 0.292f); }
        foreach (var (y, r, k) in new[] { (0.3f, 0.243f, 0.0075f), (0.66f, 0.2565f, 0.0075f), (0.876f, 0.292f, 0.0145f) }) Torus(s.P(0f, y, 0f), s.Y, r, k, 36, 7); foreach (int e in new[] { 0, 1 }) { var f = s.Turn(180f * e); Wrap(f, "tidy", 0f, 0.395f, 0f, 0.2585f, 0.263f, 0.19f, -44f, 44f, 14); }
        // Not quite empty
        for (int i = 0; i < 7; i++) { float a = i * 2.4f, q = 0.05f + 0.1f * MathF.Sqrt(i / 7f); On(Mat.Paint, i % 3 == 0 ? Rgb(236, 230, 214, 0.4f) : i % 3 == 1 ? Rgb(206, 186, 150, 0.4f) : Rgb(180, 60, 56, 0.5f)); Lump(s.P(MathF.Cos(a) * q, 0.69f + 0.02f * (i % 3), MathF.Sin(a) * q), 0.055f, i + 3, true, s.P(0f, 0.4f, 0f)); } Print(s.At(0.05f, 0.76f, -0.06f).Turn(30f).Tip(62f), "daily", 0f, 0f, 0f, 0.26f, 0f, 0f); m.Split = 1.4f;
    }
    void PaperBox(Spot s)
    {
        var blue = Rgb(20, 84, 146, 1.45f); m.Split = 0.6f; On(Mat.Paint, Iron); foreach (int e in new[] { -1, 1 }) { Box(s, e * 0.17f - 0.018f, 0f, -0.15f, e * 0.17f + 0.018f, 0.13f, 0.15f, 0.004f); Box(s, e * 0.17f - 0.035f, 0f, -0.17f, e * 0.17f + 0.035f, 0.012f, 0.17f, 0.003f); }
        On(Mat.Paint, blue); Box(s, -0.225f, 0.12f, -0.2f, 0.225f, 0.56f, 0.2f, 0.014f); foreach (int e in new[] { -1, 1 }) Box(s, e * 0.21f - 0.015f, 0.55f, -0.2f, e * 0.21f + 0.015f, 1.06f, 0.2f, 0.008f); Box(s, -0.21f, 0.55f, -0.2f, 0.21f, 1.06f, -0.17f, 0.006f); Box(s, -0.225f, 1.05f, -0.2f, 0.225f, 1.09f, 0.2f, 0.012f);
        // The door: a frame around glass, behind it today's paper, and the pile it is taken from
        foreach (var (x0, y0, x1, y1) in new[] { (-0.19f, 0.57f, -0.15f, 1.04f), (0.15f, 0.57f, 0.19f, 1.04f), (-0.19f, 0.57f, 0.19f, 0.61f), (-0.19f, 1.0f, 0.19f, 1.04f) }) Box(s, x0, y0, 0.18f, x1, y1, 0.212f, 0.005f); m.Split = 0f; Print(s, "daily", 0f, 0.8f, 0.165f, 0.385f, 0.32f); On(Mat.Glass); m.Picture(s.P(-0.15f, 0.61f, 0.19f), s.X * 0.3f, s.Y * 0.39f, Vector4.Zero); On(Mat.Paint, Rgb(226, 220, 204, 0.4f)); for (int i = 0; i < 9; i++) Box(s, -0.15f, 0.56f + i * 0.0055f, -0.12f, 0.15f, 0.565f + i * 0.0055f, 0.12f + 0.004f * (i % 2));
        On(Mat.Brass, Chrome); Bent(s, 0.0075f, 8, false, 3, -0.07f, 1.022f, 0.21f, -0.07f, 1.02f, 0.245f, 0.07f, 1.02f, 0.245f, 0.07f, 1.022f, 0.21f); Print(s, "daily box", 0f, 0.35f, 0.2012f, 0.14f); foreach (int e in new[] { -1, 1 }) Print(s.At(e * 0.2262f, 0f, 0f).Turn(90f * e), "daily box", 0f, 0.82f, 0f, 0.12f); Print(s.Turn(180f), "bills", 0f, 0.78f, 0.2015f, 0.3f);
        // Where the coins go
        On(Mat.Paint, blue); Box(s, 0.04f, 1.085f, -0.1f, 0.2f, 1.235f, 0.12f, 0.012f); On(Mat.Brass, Chrome); Box(s, 0.065f, 1.115f, 0.118f, 0.175f, 1.21f, 0.125f, 0.003f); On(Mat.Paint, Ink); Box(s, 0.118f, 1.17f, 0.1245f, 0.122f, 1.2f, 0.126f); On(Mat.Brass, OldGold); Faced(s, 0.12f, 1.14f, 0.124f, 16, 0.0125f, 0f, 0.0125f, 0.008f, 0.008f, 0.012f, 0f, 0.0125f); m.Split = 1.4f;
    }

    void Furniture()
    {
        foreach (int s in new[] { -1, 1 }) StreetLamp(new(s * 13f, D, -40.6f));
        foreach (float x in new[] { -33f, 33f, -52f, 52f }) Coarse(0.5f, () => StreetLamp(new(x, D, -40.6f)));
        foreach (float x in new[] { -26f, -9f, 8f, 26f, 45f, -45f }) Coarse(MathF.Abs(x) < 30f ? 1f : 0.5f, () => StreetLamp(new(x, D, -50.6f)));
        // A hydrant, a meter, a bin, a box for papers
        Hydrant(new Spot(new(16.4f, D, -40.9f), -Z)); foreach (float x in new[] { -16.2f, 19.6f }) Meter(new Spot(new(x, D, -41.1f), Z)); Bin(new Spot(new(-10.6f, D, -40.7f), Z).Turn(-20f)); PaperBox(new Spot(new(-15.175f, D, -40.75f), Z));
        // The name of the street
        On(Mat.Paint, Rgb(20, 34, 30, 1.2f)); var sp = new Vector3(21f, D, -40.9f); m.Lathe(sp, Y, [new(0f, 0f), new(0.12f, 0f), new(0.12f, 0.03f), new(0.085f, 0.06f), new(0.07f, 0.3f), new(0.078f, 0.33f), new(0.05f, 0.38f), new(0.032f, 0.5f), new(0.03f, 2.6f), new(0.042f, 2.62f), new(0.042f, 2.65f), new(0.03f, 2.67f), new(0.03f, 2.95f), new(0.05f, 2.97f), new(0.03f, 3.0f), new(0.045f, 3.05f), new(0.03f, 3.1f), new(0f, 3.13f)], 20); { float w = 0.24f * art.PrintAspect("street sign"); On(Mat.Paint, Rgb(15, 90, 58)); m.Box(sp + new Vector3(-w / 2f - 0.01f, 2.67f, -0.0335f), sp + new Vector3(w / 2f + 0.01f, 2.93f, 0.0335f)); } Print("street sign", sp + new Vector3(0f, 2.8f, -0.035f), X, Y, 0.24f, 0.32f); Print("street sign", sp + new Vector3(0f, 2.8f, 0.035f), -X, Y, 0.24f, 0.32f);
    }

    /// <summary>What there is only tonight: barriers all around, and searchlights behind them.</summary>
    void Premiere()
    {
        void Barrier(Vector3 a, Vector3 b, Vector3 n, bool banner)
        {
            var r = Vector3.Normalize(b - a); float w = (b - a).Length(); Vector3 At(float x, float y) => a + r * x + Y * y; On(Mat.Paint, Steel); m.Split = 0f;
            m.Tube([At(0.06f, 0.02f), At(0.06f, 1.02f), At(0.14f, 1.1f), At(w - 0.14f, 1.1f), At(w - 0.06f, 1.02f), At(w - 0.06f, 0.02f)], 0.02f, 7); m.Rod(At(0.06f, 0.25f), At(w - 0.06f, 0.25f), 0.014f, 6); for (float x = 0.2f; x < w - 0.1f; x += 0.14f) m.Rod(At(x, 0.25f), At(x, 1.1f), 0.007f, 4); foreach (float x in new[] { 0.3f, w - 0.3f }) m.Box(At(x, 0f) - n * 0.24f - r * 0.02f, At(x, 0.03f) + n * 0.24f + r * 0.02f); m.Split = 1.4f;
            if (banner) { Print("barrier", (a + b) / 2f + Y * 0.66f + n * 0.03f, Right(n), Y, 0.74f, 0f, w - 0.3f); }
        }
        const float z = CinemaPlan.StreetBack - 0.16f; int i = 0; for (float x = -21.5f; x < 21.4f; x += 2.15f) Barrier(new(x + 0.02f, R, z), new(x + 2.13f, R, z), Z, i++ % 2 == 0);
        foreach (int s in new[] { -1, 1 })
        {
            float x = s * (CinemaPlan.StreetSide + 0.1f); int k = 0; for (float a = z; a < K - 0.6f; a += 1.85f) Barrier(new(x, R, a), new(x, R, a + 1.83f), X * -s, k++ % 2 == 0); for (float a = K + 0.1f; a < F - 1.4f; a += 2.05f) Barrier(new(x, D, a), new(x, D, a + 2.03f), X * -s, k++ % 2 == 0);
            // Lamps on them that blink
            foreach (float a in new[] { z + 1.85f, z + 5.55f }) { On(Mat.Paint, Rgb(30, 30, 30)); m.Box(new(x - 0.06f, R + 1.1f, a - 0.05f), new(x + 0.06f, R + 1.2f, a + 0.05f), 0.01f); m.Shining(Rgb(255, 130, 20), 2.4f, Shine.Blink, a); m.Split = 0f; m.Lathe(new(x, R + 1.3f, a), X * -s, [new(0.0f, -0.05f), new(0.09f, -0.03f), new(0.1f, 0f), new(0.09f, 0.03f), new(0f, 0.05f)], 14); m.Split = 1.4f; m.Halo(new(x - s * 0.05f, R + 1.3f, a), 0.7f, Rgb(255, 130, 20), 0.5f, Shine.Blink, a); lamps.Add(Lamp.Bulb(zone, new(x, R + 1.3f, a), 0.09f, L(Rgb(255, 130, 20), 2f))); }
            // A searchlight on its cart, across the road
            var c = new Vector3(s * 17f, D, -50.6f); On(Mat.Paint, Rgb(70, 78, 66)); m.Box(c + new Vector3(-0.8f, 0.3f, -0.55f), c + new Vector3(0.8f, 0.55f, 0.55f), 0.03f); On(Mat.Paint, Rgb(20, 20, 20, 0.6f)); foreach (float wx in new[] { -0.55f, 0.55f }) foreach (float wz in new[] { -0.6f, 0.6f }) m.Lathe(c + new Vector3(wx, 0.27f, wz - 0.06f), Z, [new(0f, 0f), new(0.27f, 0f), new(0.28f, 0.03f), new(0.28f, 0.1f), new(0.26f, 0.12f), new(0f, 0.12f)], 18);
            On(Mat.Paint, Iron); m.Rod(c + Y * 0.55f, c + Y * 0.85f, 0.2f, 12); foreach (int e in new[] { -1, 1 }) m.Beam(c + new Vector3(e * 0.62f, 0.8f, 0f), c + new Vector3(e * 0.62f, 1.5f, 0f), 0.09f, 0.14f, 0.01f); m.Box(c + new Vector3(-0.66f, 0.8f, -0.08f), c + new Vector3(0.66f, 0.88f, 0.08f), 0.01f);
            m.Own = "Searchlight " + (s < 0 ? 0 : 1); m.Pivots[m.Own] = c + Y * 1.45f; m.LetsLightBy = true; var o = c + Y * 1.45f; On(Mat.Paint, Rgb(96, 102, 96, 1.1f)); m.Lathe(o, Y, [new(0f, -0.42f), new(0.2f, -0.40f), new(0.42f, -0.28f), new(0.52f, -0.1f), new(0.54f, 0.34f), new(0.57f, 0.36f), new(0.57f, 0.42f), new(0.53f, 0.42f), new(0.5f, 0.3f)], 24); m.Shining(Rgb(226, 238, 255), 3.2f); m.Lathe(o + Y * 0.3f, Y, [new(0.5f, 0f), new(0.3f, 0.05f), new(0f, 0.07f)], 20); On(Mat.Paint, Iron); m.Rod(o - X * 0.62f, o + X * 0.62f, 0.05f, 8, true); m.Own = null; m.LetsLightBy = false; m.Halo(o + Y * 0.5f, 2f, Rgb(200, 222, 255), 0.35f);
            m.Places.Add(("searchlight " + (s < 0 ? 0 : 1), o + Y * 0.42f, Y, new(0.5f, 60f, 0, 0))); lamps.Add(Lamp.Disc(zone, o + Y * 0.6f, Y, 0.4f, L(Rgb(200, 222, 255), 1f)));
        }
    }

    void Sky()
    {
        // The city around: houses across the end of the street, behind them towers, no two alike. Only their lights show
        m.Split = 0f;
        void Side(string print, Vector3 foot, Vector3 right, float w, float h, float tw, float th, float k)
        {
            var uv = art.Print(print); On(Mat.Print, new(k * 0.94f, k * 0.97f, k * 1.08f, 0f)); for (float x = 0f; x < w - 0.05f; x += tw) for (float y = 0f; y < h - 0.05f; y += th) { float a = MathF.Min(tw, w - x), b = MathF.Min(th, h - y); m.Picture(foot + right * x + Y * y, right * a, Y * b, new(uv.X, uv.Y, uv.X + (uv.Z - uv.X) * a / tw, uv.Y + (uv.W - uv.Y) * b / th)); }
        }
        // What of a block one sees from the street: the side towards its middle and the two beside that
        void Block(string print, float x0, float x1, float z0, float z1, float y0, float y1, float k, float tw = 32f, float th = 64f)
        {
            float w = x1 - x0, d = z1 - z0, h = y1 - y0; if (x0 > 0f) Side(print, new(x0, D + y0, z1), -Z, d, h, tw, th, k); else if (x1 < 0f) Side(print, new(x1, D + y0, z0), Z, d, h, tw, th, k);
            Side(print, new(x0, D + y0, z0), X, w, h, tw, th, k * 0.72f); Side(print, new(x1, D + y0, z1), -X, w, h, tw, th, k * 0.72f);
        }
        void Beacon(Vector3 at, float phase) { m.Bulb(at, Y, 0.16f, Rgb(255, 40, 30), 3f, Shine.Blink, phase, 2.4f); }
        void Tank(Vector3 at) { On(Mat.Paint, Rgb(20, 17, 18, 0.2f)); for (int i = 0; i < 4; i++) { float a = MathF.PI * (i + 0.5f) / 2f; m.Rod(at + new Vector3(MathF.Cos(a) * 1.1f, 0f, MathF.Sin(a) * 1.1f), at + new Vector3(MathF.Cos(a) * 1.0f, 2.2f, MathF.Sin(a) * 1.0f), 0.09f, 4); } m.Lathe(at + Y * 2.2f, Y, [new(0f, 0f), new(1.35f, 0f), new(1.35f, 2.3f), new(1.45f, 2.35f), new(0f, 3.4f)], 12); }
        On(Mat.Paint, Rgb(7, 8, 14, 0.2f)); foreach (int s in new[] { -1, 1 }) m.Flat(new(s * 74.9f, R - 0.1f, -56f), new(s * 74.9f, R - 0.1f, -30f), new(s * 74.9f, D + 0.3f, -30f), new(s * 74.9f, D + 0.3f, -56f), X * -s);
        foreach (int s in new[] { -1, 1 })
        {
            void B(string print, float x, float deep, float z0, float z1, float y0, float y1, float k, float tw = 32f, float th = 64f) => Block(print, s > 0 ? x : -x - deep, s > 0 ? x + deep : -x, z0, z1, y0, y1, k, tw, th);
            // Across the next street
            B(s > 0 ? "row 1" : "row 3", 75.2f, 6f, -58f, -47.4f, 0f, 15.2f, 0.85f, 12f, 16f); B("row 2", 76.6f, 6f, -47.4f, -38.2f, 0f, 11.8f, 0.8f, 12f, 16f); B(s > 0 ? "row 3" : "row 1", 75.6f, 6f, -38.2f, -28f, 0f, 16f, 0.85f, 12f, 16f); Tank(new(s * 79f, D + 11.8f, -43.6f)); Tank(new(s * 78.6f, D + (s > 0 ? 16f : 16f), -33f));
            // Towers to both sides
            B(s > 0 ? "tower 2" : "tower 3", 93f, 16f, -74f, -56f, 0f, s > 0 ? 33f : 27f, 0.62f); B(s > 0 ? "tower 3" : "tower 2", 91f, 14f, -35f, -19f, 0f, s > 0 ? 26f : 37f, 0.62f); B(s > 0 ? "tower 1" : "tower 2", 118f, 18f, -98f, -78f, 0f, 52f, 0.42f); B("tower 3", 126f, 18f, -18f, 2f, 0f, 44f, 0.4f);
        }
        // At the end to the right the city's tallest: in steps up to a crown of light
        {
            const float x = 104f, z = -45f; float y = 0f; foreach (var (half, high, k) in new[] { (9.5f, 27f, 0.75f), (7.2f, 14f, 0.78f), (5.4f, 9f, 0.82f) }) { Block("tower 1", x - half, x + half, z - half, z + half, y, y + high, k); y += high; m.Shining(Rgb(255, 196, 110), 0.5f); m.Flat(new(x - half - 0.05f, D + y - 0.5f, z + half), new(x - half - 0.05f, D + y - 0.5f, z - half), new(x - half - 0.05f, D + y, z - half), new(x - half - 0.05f, D + y, z + half), -X); }
            var uv = art.Print("crown"); for (int step = 0; step < 3; step++) { float a = 4.4f - step * 1.25f, b = a - 0.7f, h = 3.4f - 0.5f * step; On(Mat.Print, new(1.25f, 1.2f, 1.05f, 0f)); foreach (var n in new[] { -X, Z, -Z }) { var right = Vector3.Cross(Y, n) * -1f; Vector3 P(float q, float up, float half) => new Vector3(x, D + y + up, z) + n * half + right * (q * half); var out2 = Vector3.Normalize(n + Y * 0.2f); m.Quad(new(P(-1f, 0f, a), out2, new(uv.X, uv.Y)), new(P(1f, 0f, a), out2, new(uv.Z, uv.Y)), new(P(1f, h, b), out2, new(uv.Z, uv.W)), new(P(-1f, h, b), out2, new(uv.X, uv.W)), n); } y += h; }
            On(Mat.Brass, Steel); m.Lathe(new(x, D + y, z), Y, [new(1.1f, 0f), new(0.5f, 2.4f), new(0.22f, 5f), new(0.1f, 9f), new(0f, 11f)], 10); m.Halo(new(x - 5f, D + y - 3f, z), 13f, Rgb(255, 206, 130), 0.2f, Shine.Steady, 0f, -X); Beacon(new(x, D + y + 11f, z), 0f);
        }
        // To the left a hotel with its name on the roof
        {
            const float x = -96f, z = -45f; Block("tower 3", x - 8f, x + 8f, z - 9f, z + 9f, 0f, 31f, 0.8f); Block("tower 1", x - 6f, x + 4f, z - 5.5f, z + 5.5f, 31f, 37f, 0.7f); On(Mat.Paint, Rgb(16, 14, 16, 0.2f)); for (int i = 0; i <= 10; i++) m.Rod(new(x + 7.6f, D + 31f, z - 8f + i * 1.6f), new(x + 7.6f, D + 36f, z - 8f + i * 1.6f), 0.07f, 4); foreach (float y in new[] { 32.4f, 35.6f }) m.Rod(new(x + 7.6f, D + y, z - 8f), new(x + 7.6f, D + y, z + 8f), 0.07f, 4);
            Neon("hotel", new(x + 8f, D + 34f, z), Z, Y, 3.3f, NeonRed, 1.7f); m.Split = 0f; m.Halo(new(x + 9f, D + 34f, z), 10f, Rgb(255, 60, 44), 0.24f, Shine.Steady, 0f, X); Beacon(new(x, D + 40f, z), 0.4f); On(Mat.Paint, Rgb(16, 14, 16, 0.2f)); m.Rod(new(x, D + 37f, z), new(x, D + 40f, z), 0.08f, 4);
        }
        // Above the roofs, on our side and on the other
        int n1 = 0; foreach (var (x, w, h, z) in new[] { (-46f, 18f, 34f, -6f), (-26f, 13f, 27f, -14f), (24f, 14f, 30f, -12f), (43f, 20f, 40f, -4f), (64f, 18f, 30f, -8f), (-68f, 20f, 28f, -8f) }) Side("tower " + (1 + n1++ % 3), new(x - w / 2f, D + 14f, z), X, w, h - 14f, 32f, 64f, 0.6f);      // only above the roofs: the lobby is in between
        foreach (var (x, w, h, z) in new[] { (-40f, 18f, 30f, -78f), (-16f, 14f, 38f, -86f), (4f, 16f, 28f, -76f), (24f, 14f, 42f, -90f), (46f, 20f, 32f, -80f) }) { Side("tower " + (1 + (n1++ + 1) % 3), new(x + w / 2f, D, z), -X, w, h, 32f, 64f, 0.6f); if (h > 35f) Beacon(new(x, D + h + 0.4f, z), 0.2f * n1); }
        m.Split = 1.4f;
    }
}

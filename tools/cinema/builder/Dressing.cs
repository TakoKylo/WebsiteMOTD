using System.Numerics;
using WebsiteMOTD;

/// <summary>
/// The box of things to put on in the photo booth, and the booth's curtain. The middle of each is where the game turns a
/// head, at the neck, with the face towards z: hung on there, it sits right. A head is 0.34 wide and ends at 0.43; eyes are
/// at 0.235. Who puts on one of these takes a helmet off.
/// </summary>
sealed partial class LooseThings
{
    void Dressing()
    {
        Thing("booth curtain", BoothCurtain); Thing("strip", PaperStrip);
        Thing("wear 1", Crown); Thing("wear 2", TopHat); Thing("wear 3", CowboyHat); Thing("wear 4", PartyHat); Thing("wear 5", s => Bucket(s.At(0f, 0.352f, -0.004f).Roll(5f), 0.2f, 0.32f, 150, 0.027f, 3, 60, 5)); Thing("wear 6", Horned); Thing("wear 7", BunnyEars);
        Thing("wear 8", ChefsHat); Thing("wear 9", GoalLight); Thing("wear 10", CardGlasses); Thing("wear 11", StarGlasses); Thing("wear 12", Disguise); Thing("wear 13", TrafficCone); Thing("wear 14", WizardHat);
        Thing("fortune card", FortuneCard); Thing("crystal puck", CrystalPuck); Thing("crystal sparks", CrystalSparks); Thing("seeing eye", SeeingEye);
        // Never shown itself: from these the mod knows where the cards' pictures are on the sheet
        for (int i = 0; i < CinemaPlan.Tarots; i++) { int k = i; Thing("tarot " + k, s => Print(s, "tarot " + k, 0f, 0f, 0f, 0.1f)); } Thing("fortune back", s => Print(s, "fortune back", 0f, 0f, 0f, 0.1f));
    }

    // ---- shapes ----

    /// <summary>What holds a small hat: a string under the chin.</summary>
    void Strap(Spot s, float r, float x, float y) => Bent(s, r, 7, false, 7, x, y, 0f, 0.176f, 0.27f, 0.02f, 0.158f, 0.11f, 0.06f, 0.07f, 0.004f, 0.115f, 0f, -0.014f, 0.125f, -0.07f, 0.004f, 0.115f, -0.158f, 0.11f, 0.06f, -0.176f, 0.27f, 0.02f, -x, y, 0f);

    // ---- the curtain ----

    /// <summary>Drawn shut. From its middle, which is at the rod, it runs along x and hangs down; the mod pushes it together.</summary>
    void BoothCurtain(Spot s)
    {
        const float wide = 1.7f, down = 1.56f, hem = 0.05f; float Fold(float u, float v) => (0.030f - 0.008f * v) * MathF.Sin(u * MathF.Tau * 13.5f + 0.5f * MathF.Sin(v * 2.2f + u * 5f)) + 0.007f * MathF.Sin(u * 41f + v * 3f) * (1f - v);
        Vector3 P(float u, float y) => s.O + new Vector3(wide * u, y, Fold(u, 1f + y / down)); On(Mat.Velvet, Rgb(30, 48, 116)); m.Sheet(190, 14, (u, v) => P(u, -down + hem + (down - hem) * v), new(9f, 8f), false, Vector3.UnitZ); On(Mat.Velvet, Rgb(214, 150, 54)); m.Sheet(190, 1, (u, v) => P(u, -down + hem * v), new(9f, 0.3f), false, Vector3.UnitZ);
        On(Mat.Velvet, Rgb(30, 48, 116)); m.Sheet(60, 8, (u, v) => { float a = v * MathF.Tau; return s.O + new Vector3(wide * u, MathF.Sin(a) * 0.019f, MathF.Cos(a) * 0.019f); }, new(9f, 0.6f), false, default, true);
    }

    /// <summary>What comes out of the booth, as large as on the wall beside it. Its picture is the mod's. It hangs from its upper end, and the lower one stands off.</summary>
    void PaperStrip(Spot s)
    {
        const float w = CinemaPlan.PhotoWide / 2f, h = CinemaPlan.PhotoHigh, thick = 0.0006f; const int rows = 12; Vector3 At(float x, float t) => s.P(x, h / 2f - h * t, 0.016f * t * t); Vector3 Out(float t) => Vector3.Normalize(s.Z + s.Y * (0.032f * t / h));
        for (int i = 0; i < rows; i++) { float a = i / (float)rows, b = (i + 1f) / rows; Vector3 na = Out(a), nb = Out(b); On(Mat.Label, Vector4.One); m.Quad(new(At(-w, b), nb, new(0f, 1f - b)), new(At(-w, a), na, new(0f, 1f - a)), new(At(w, a), na, new(1f, 1f - a)), new(At(w, b), nb, new(1f, 1f - b)), na); On(Mat.Paint, Rgb(246, 243, 234, 0.8f)); m.Quad(new(At(w, b) - nb * thick, -nb, new(0f, 0f)), new(At(w, a) - na * thick, -na, new(0f, 0.1f)), new(At(-w, a) - na * thick, -na, new(0.1f, 0.1f)), new(At(-w, b) - nb * thick, -nb, new(0.1f, 0f)), -na); }
    }

    // ---- hats ----

    void Crown(Spot s)
    {
        const float y0 = 0.292f, r = 0.189f; float Top(float u) => 0.060f + 0.078f * MathF.Pow(1f - MathF.Abs(2f * (u * 8f % 1f) - 1f), 1.15f); Vector3 P(float u, float y, float d) { float a = u * MathF.Tau, q = r + d + y * 0.17f; return s.P(MathF.Cos(a) * q, y0 + y, MathF.Sin(a) * q); }
        On(Mat.Velvet, Rgb(150, 14, 34, 0.5f)); Turned(s, 0f, y0 + 0.014f, 0f, 48, r * 0.985f, 0f, r * 1.005f, 0.04f, r * 0.97f, 0.092f, r * 0.79f, 0.134f, r * 0.45f, 0.162f, 0f, 0.170f);
        On(Mat.Brass, Gold); foreach (float d in new[] { 0f, 0.005f }) m.Sheet(160, 6, (u, v) => P(u, v * Top(u), d), new(4f, 0.4f), false, default, true); m.Sheet(160, 1, (u, v) => P(u, Top(u), 0.005f * v), new(4f, 0.02f), false, s.Y);
        foreach (float y in new[] { 0.006f, 0.053f }) Torus(s.P(0f, y0 + y, 0f), s.Y, r + 0.005f + y * 0.17f, 0.0062f, 72, 8);
        for (int k = 0; k < 8; k++) { var tip = P((k + 0.5f) / 8f, Top((k + 0.5f) / 8f) + 0.006f, 0.0025f); On(Mat.Brass, Gold); m.Ball(tip, 0.0125f, 14, 10); }
        var stones = new[] { Rgb(214, 12, 40, 2f), Rgb(20, 70, 214, 2f), Rgb(10, 150, 74, 2f) }; for (int k = 0; k < 16; k++) { float a = (k + 4f) / 16f * MathF.Tau; var t = new Spot(s.P(MathF.Cos(a) * (r + 0.010f), y0 + 0.0295f, MathF.Sin(a) * (r + 0.010f)), s.D(MathF.Cos(a), 0f, MathF.Sin(a))); bool big = k % 2 == 0; On(Mat.Brass, OldGold); Faced(t, 0f, 0f, -0.004f, 16, big ? 0.0155f : 0.0085f, 0f, big ? 0.0155f : 0.0085f, 0.004f, big ? 0.012f : 0.006f, 0.0055f); On(Mat.Paint, big ? k == 0 ? stones[0] : stones[k / 2 % 3] : Rgb(248, 240, 228, 1.9f)); Egg(t, 0f, 0f, 0.001f, big ? 0.0118f : 0.0064f, big ? 0.0138f : 0.0064f, big ? 0.0085f : 0.0064f, 14, 9); }
    }

    void TopHat(Spot s)
    {
        const float y0 = 0.310f; var silk = Rgb(15, 14, 19, 1.6f); Vector3 Brim(float u, float v) { float a = u * MathF.Tau, x = MathF.Cos(a), z = MathF.Sin(a), q = 0.176f + 0.112f * v; return s.P(x * q * 1.02f, y0 + 0.050f * x * x * MathF.Pow(v, 2.2f) - 0.014f * z * z * v * v, z * q * 1.06f); }
        On(Mat.Paint, silk); m.Sheet(96, 9, Brim, new(5f, 1f), false, s.Y); m.Sheet(96, 9, (u, v) => Brim(u, v) - s.Y * 0.005f, new(5f, 1f), false, -s.Y); m.Tube(Enumerable.Range(0, 96).Select(i => Brim(i / 96f, 1f) - s.Y * 0.0025f).ToArray(), 0.0058f, 8, true);
        Turned(s, 0f, y0, 0f, 72, 0.1845f, 0f, 0.181f, 0.03f, 0.1775f, 0.08f, 0.179f, 0.14f, 0.186f, 0.2f, 0.194f, 0.243f, 0.193f, 0.249f, 0.186f, 0.2515f, 0.16f, 0.2535f, 0f, 0.2545f); On(Mat.Velvet, Rgb(176, 18, 34, 0.6f)); Turned(s, 0f, y0 + 0.001f, 0f, 72, 0.1868f, 0f, 0.1866f, 0.004f, 0.1832f, 0.046f, 0.180f, 0.0475f);
        // In the band a ticket, somebody has to pay
        var t = s.At(0.108f, y0 + 0.038f, 0.153f).Turn(35f).Tip(8f).Roll(14f); On(Mat.Paint, Paper); Box(t, -0.028f, -0.02f, 0f, 0.028f, 0.038f, 0.0014f); Print(t, "hat ticket", 0f, 0.009f, 0.0018f, 0.055f, 0f, 0.053f);
    }

    void CowboyHat(Spot s)
    {
        const float y0 = 0.302f; Vector3 Brim(float u, float v) { float a = u * MathF.Tau, x = MathF.Cos(a), z = MathF.Sin(a), q = 0.174f + 0.150f * v; return s.P(x * q * (1f - 0.07f * v), y0 + 0.118f * MathF.Pow(MathF.Abs(x), 2.4f) * MathF.Pow(v, 1.7f) - 0.034f * z * z * v * v, z * q * 1.1f); }
        On(Mat.Leather, Rgb(164, 106, 58, 0.5f)); m.Sheet(108, 10, Brim, new(6f, 1.4f), false, s.Y); m.Sheet(108, 10, (u, v) => Brim(u, v) - s.Y * 0.005f, new(6f, 1.4f), false, -s.Y); m.Tube(Enumerable.Range(0, 108).Select(i => Brim(i / 108f, 1f) - s.Y * 0.0025f).ToArray(), 0.0045f, 7, true);
        // Its crown: dented along the top and pinched in front on both sides
        m.Sheet(96, 26, (u, v) =>
        {
            float a = u * MathF.Tau, x = MathF.Cos(a), z = MathF.Sin(a), side = MathF.Min(1f, v / 0.64f), top = MathF.Max(0f, (v - 0.64f) / 0.36f), q = (0.184f - 0.03f * side * side) * MathF.Pow(1f - top * top, 0.5f), y = 0.142f * side + 0.022f * MathF.Sin(top * MathF.PI / 2f);
            float pinch = MathF.Exp(-MathF.Pow((MathF.Abs(x) - 0.66f) / 0.26f, 2f)) * MathF.Max(0f, z) * MathF.Pow(side, 3f); q *= 1f - 0.2f * pinch * (1f - top); float px = x * q * 0.95f, pz = z * q * 1.1f; y -= 0.052f * MathF.Exp(-px * px / 0.0021f) * MathF.Pow(side, 6f) * (0.62f + 0.38f * Math.Clamp(pz / 0.16f + 0.4f, 0f, 1f)); return s.P(px, y0 + y, pz);
        }, new(5f, 2f), false, default, true);
        On(Mat.Leather, Rgb(58, 30, 16, 1.2f)); m.Sheet(96, 3, (u, v) => { float a = u * MathF.Tau; float q = 0.1885f - 0.0012f * v; return s.P(MathF.Cos(a) * q * 0.955f, y0 + 0.004f + 0.03f * v, MathF.Sin(a) * q * 1.1f); }, new(5f, 0.2f), false, default, true); On(Mat.Brass, Chrome); Cut(s, Outline.Star(5, 0.0265f, 0.0115f), 0f, y0 + 0.021f, 0.2055f, 0.0055f); for (int k = 0; k < 14; k++) { float a = (k + 0.5f) / 14f * MathF.Tau; if (MathF.Abs(MathF.Sin(a) - 1f) < 0.06f) continue; Egg(s, MathF.Cos(a) * 0.1885f * 0.955f, y0 + 0.019f, MathF.Sin(a) * 0.1885f * 1.1f, 0.006f, 0.006f, 0.006f, 10, 7); }
    }

    void PartyHat(Spot s)
    {
        var t = s.At(0f, 0.366f, -0.008f).Roll(8f).Tip(3f); const float r = 0.128f, h = 0.31f; var tones = new[] { Rgb(236, 32, 72, 1.5f), Rgb(255, 206, 48, 1.5f), Rgb(24, 178, 190, 1.5f), Rgb(248, 246, 240, 1.4f) }; const int parts = 8;
        for (int k = 0; k < parts; k++) { float turn = (k + 0.5f) / parts * MathF.Tau + 0.75f; On(Mat.Paint, tones[k % 4]); m.Sheet(8, 24, (u, v) => { float a = (k + u) / parts * MathF.Tau + v * 1.5f, q = r * (1f - v * 0.985f); return t.P(MathF.Cos(a) * q, h * v, MathF.Sin(a) * q); }, new(1f, 1f), false, t.D(MathF.Cos(turn), 0.3f, MathF.Sin(turn))); }
        On(Mat.Brass, Gold); Torus(t.P(0f, 0.002f, 0f), t.Y, r + 0.001f, 0.0055f, 48, 7); On(Mat.Pile, Rgb(255, 214, 70, 0.6f)); for (int i = 0; i < 90; i++) { float y = 1f - 2f * (i + 0.5f) / 90f, q = MathF.Sqrt(1f - y * y), a = i * 2.39996f; var d = t.D(MathF.Cos(a) * q, y, MathF.Sin(a) * q); Lump(t.P(0f, h + 0.018f, 0f) + d * 0.026f, 0.0105f, 700 + i, false, t.P(0f, h + 0.018f, 0f)); } On(Mat.Paint, Rgb(246, 246, 244, 0.8f)); Strap(s, 0.0021f, 0.118f, 0.376f);
    }

    /// <summary>What nobody up north ever wore.</summary>
    void Horned(Spot s)
    {
        const float y0 = 0.276f; var iron = Rgb(158, 162, 170, 0.8f); On(Mat.Brass, iron); Turned(s, 0f, y0, 0f, 64, 0.190f, 0f, 0.194f, 0.02f, 0.192f, 0.07f, 0.178f, 0.122f, 0.146f, 0.166f, 0.1f, 0.194f, 0.05f, 0.208f, 0f, 0.212f); On(Mat.Brass, Gold); Turned(s, 0f, y0 - 0.002f, 0f, 64, 0.191f, 0f, 0.1995f, 0.003f, 0.2005f, 0.036f, 0.1925f, 0.039f);
        // Two bands over the top, rivets, a guard for the nose
        foreach (int way in new[] { 0, 1 }) { Vector3 B(float q, float y) => way == 0 ? s.P(0f, y0 + y, q) : s.P(q, y0 + y, 0f); var profile = Smooth(new[] { new Vector3(0.1955f, 0.03f, 0f), new(0.1945f, 0.07f, 0f), new(0.1805f, 0.1235f, 0f), new(0.148f, 0.1685f, 0f), new(0.101f, 0.197f, 0f), new(0.05f, 0.211f, 0f), new(0f, 0.2155f, 0f) }, 3); foreach (int e in new[] { -1, 1 }) for (int i = 0; i + 1 < profile.Length; i++) { Vector3 a = B(e * profile[i].X, profile[i].Y), b = B(e * profile[i + 1].X, profile[i + 1].Y); var side = way == 0 ? s.X : s.Z; var o = Vector3.Normalize(Vector3.Cross(side, b - a)); if (Vector3.Dot(o, a - s.P(0f, y0, 0f)) < 0f) o = -o; foreach (float d in new[] { 0.004f }) m.Flat(a - side * 0.015f + o * d, a + side * 0.015f + o * d, b + side * 0.015f + o * d, b - side * 0.015f + o * d, o); foreach (int f in new[] { -1, 1 }) m.Flat(a + side * (f * 0.015f), b + side * (f * 0.015f), b + side * (f * 0.015f) + o * 0.004f, a + side * (f * 0.015f) + o * 0.004f, side * f); } }
        for (int k = 0; k < 20; k++) { float a = k / 20f * MathF.Tau; Egg(s, MathF.Cos(a) * 0.2005f, y0 + 0.018f, MathF.Sin(a) * 0.2005f, 0.0062f, 0.0062f, 0.0062f, 10, 7); } Egg(s, 0f, y0 + 0.215f, 0f, 0.017f, 0.012f, 0.017f, 14, 8); Cut(s, V2(-0.017f, 0.03f, 0.017f, 0.03f, 0.013f, -0.055f, 0.007f, -0.072f, -0.007f, -0.072f, -0.013f, -0.055f), 0f, y0 + 0.004f, 0.1965f, 0.006f, 1f, true);
        foreach (int e in new[] { -1, 1 })
        {
            Vector3 H(float x, float y, float z) => s.P(e * x, y, z); On(Mat.Paint, Rgb(238, 222, 186, 1.25f)); Tapered([H(0.168f, 0.368f, 0f), H(0.226f, 0.384f, 0.002f), H(0.280f, 0.424f, 0.008f), H(0.306f, 0.490f, 0.016f), H(0.298f, 0.566f, 0.026f), H(0.272f, 0.622f, 0.036f)], [0.041f, 0.038f, 0.032f, 0.0235f, 0.013f, 0.0025f], 26, s.Z);
            On(Mat.Paint, Rgb(84, 58, 34, 1.1f)); Tapered([H(0.2935f, 0.586f, 0.0295f), H(0.283f, 0.606f, 0.033f), H(0.2705f, 0.6245f, 0.0365f)], [0.0118f, 0.0075f, 0.0028f], 18, s.Z); On(Mat.Brass, Gold); var axis = Vector3.Normalize(H(0.226f, 0.384f, 0.002f) - H(0.176f, 0.368f, 0f)); Torus(H(0.187f, 0.3725f, 0f), axis, 0.0405f, 0.0072f, 30, 8); Torus(H(0.206f, 0.378f, 0.001f), axis, 0.0398f, 0.0042f, 30, 7);
        }
    }

    void BunnyEars(Spot s)
    {
        On(Mat.Velvet, Rgb(250, 246, 246, 0.6f)); m.Tube(Enumerable.Range(0, 33).Select(i => { float a = (-14f + 208f * i / 32f) * MathF.PI / 180f; return s.P(MathF.Cos(a) * 0.187f, 0.258f + MathF.Sin(a) * 0.188f, -0.012f); }).ToArray(), 0.009f, 10, false, true); var fur = Rgb(250, 247, 248, 0.5f); var pink = Rgb(250, 150, 178, 0.6f); var front = s.Z * 0.0125f;
        // One stands, the other has had enough
        Vector3[] up = [s.P(0.066f, 0.430f, -0.012f), s.P(0.078f, 0.500f, -0.014f), s.P(0.094f, 0.590f, -0.016f), s.P(0.108f, 0.680f, -0.010f), s.P(0.114f, 0.762f, 0.002f)], bent = [s.P(-0.066f, 0.430f, -0.012f), s.P(-0.082f, 0.505f, -0.012f), s.P(-0.102f, 0.590f, -0.004f), s.P(-0.130f, 0.640f, 0.026f), s.P(-0.158f, 0.622f, 0.066f), s.P(-0.176f, 0.566f, 0.090f)];
        On(Mat.Pile, fur); Tapered(up, [0.024f, 0.041f, 0.052f, 0.047f, 0.014f], 26, s.X, 0.36f); Tapered(bent, [0.024f, 0.041f, 0.050f, 0.050f, 0.044f, 0.014f], 26, s.X, 0.36f); On(Mat.Velvet, pink); Tapered(up.Select((p, i) => p + front * 0.62f + s.Y * (i == 0 ? 0.03f : i == 4 ? -0.02f : 0f)).ToArray(), [0.010f, 0.026f, 0.035f, 0.030f, 0.007f], 22, s.X, 0.34f);
        Vector3[] inner = [s.P(-0.072f, 0.462f, -0.004f), s.P(-0.083f, 0.508f, -0.004f), s.P(-0.103f, 0.588f, 0.004f), s.P(-0.128f, 0.6305f, 0.0305f), s.P(-0.153f, 0.612f, 0.0625f), s.P(-0.169f, 0.5675f, 0.083f)]; Tapered(inner, [0.010f, 0.026f, 0.034f, 0.034f, 0.028f, 0.007f], 22, s.X, 0.34f);
    }

    void ChefsHat(Spot s)
    {
        const float y0 = 0.292f; var linen = Rgb(250, 249, 246, 0.35f); On(Mat.Paint, linen); Turned(s, 0f, y0, 0f, 64, 0.187f, 0f, 0.1905f, 0.004f, 0.1925f, 0.112f, 0.188f, 0.117f); var line = Smooth([new(0.186f, 0f, 0f), new(0.214f, 0.02f, 0f), new(0.262f, 0.07f, 0f), new(0.276f, 0.125f, 0f), new(0.244f, 0.178f, 0f), new(0.150f, 0.210f, 0f), new(0f, 0.216f, 0f)], 5);
        m.Sheet(168, 26, (u, v) => { float a = u * MathF.Tau; var p = Along(line, v); float fold = MathF.Sin(a * 14f + 0.7f * MathF.Sin(a * 3f)), k = p.X * (1f + 0.040f * fold * MathF.Pow(1f - v, 0.6f) + 0.035f * MathF.Sin(a * 2f + 1f) * v); return s.P(MathF.Cos(a) * k + 0.03f * v * v, y0 + 0.110f + p.Y * (1f + 0.07f * MathF.Sin(a + 0.6f)), MathF.Sin(a) * k); }, new(6f, 2f), false, default, true);
    }

    /// <summary>The red lamp from behind a goal.</summary>
    void GoalLight(Spot s)
    {
        const float y0 = 0.398f; On(Mat.Brass, Chrome); Turned(s, 0f, y0, 0f, 56, 0f, 0f, 0.146f, 0f, 0.150f, 0.005f, 0.150f, 0.026f, 0.142f, 0.033f, 0.128f, 0.035f, 0.126f, 0.048f, 0.118f, 0.050f, 0f, 0.050f); for (int k = 0; k < 6; k++) { float a = (k + 0.5f) / 6f * MathF.Tau; Turned(s, MathF.Cos(a) * 0.137f, y0 + 0.032f, MathF.Sin(a) * 0.137f, 6, 0.0072f, 0f, 0.0072f, 0.006f, 0.005f, 0.008f, 0f, 0.008f); }
        On(Mat.Paint, Rgb(255, 226, 170, 2f)); Egg(s, 0f, y0 + 0.108f, 0f, 0.028f, 0.04f, 0.028f, 18, 12); On(Mat.Paint, Rgb(255, 38, 26, 1.6f)); Turned(s, 0f, y0 + 0.05f, 0f, 24, 0.062f, 0f, 0.058f, 0.012f, 0.034f, 0.03f, 0f, 0.032f); On(Mat.Glass, Tinted(255, 26, 18, 0.62f)); Turned(s, 0f, y0 + 0.049f, 0f, 48, 0.114f, 0f, 0.115f, 0.01f, 0.1145f, 0.07f, 0.106f, 0.112f, 0.084f, 0.142f, 0.046f, 0.160f, 0f, 0.165f);
        On(Mat.Brass, Chrome); for (int k = 0; k < 4; k++) { float a = (k + 0.5f) / 4f * MathF.Tau; m.Tube(Smooth([s.P(MathF.Cos(a) * 0.122f, y0 + 0.045f, MathF.Sin(a) * 0.122f), s.P(MathF.Cos(a) * 0.1235f, y0 + 0.12f, MathF.Sin(a) * 0.1235f), s.P(MathF.Cos(a) * 0.105f, y0 + 0.175f, MathF.Sin(a) * 0.105f), s.P(MathF.Cos(a) * 0.05f, y0 + 0.217f, MathF.Sin(a) * 0.05f), s.P(0f, y0 + 0.224f, 0f)], 5), 0.0042f, 8); } Torus(s.P(0f, y0 + 0.125f, 0f), s.Y, 0.1225f, 0.0038f, 48, 7); Egg(s, 0f, y0 + 0.226f, 0f, 0.012f, 0.009f, 0.012f, 12, 8);
        On(Mat.Leather, Rgb(24, 22, 26, 0.9f)); Strap(s, 0.0062f, 0.138f, y0 + 0.004f);
    }

    void TrafficCone(Spot s)
    {
        var t = s.At(0f, 0.338f, 0f).Roll(-4f); var orange = Rgb(250, 92, 18, 1.15f); var white = Rgb(244, 244, 240, 1.5f); On(Mat.Paint, orange); m.Split = 0f; Box(t, -0.205f, 0f, -0.205f, 0.205f, 0.024f, 0.205f, 0.011f); Turned(t, 0f, 0.022f, 0f, 56, 0.178f, 0f, 0.170f, 0.012f, 0.1585f, 0.03f, 0.1345f, 0.11f); On(Mat.Paint, white); Turned(t, 0f, 0.022f, 0f, 56, 0.1362f, 0.108f, 0.1080f, 0.202f); On(Mat.Paint, orange); Turned(t, 0f, 0.022f, 0f, 56, 0.1062f, 0.2f, 0.0850f, 0.27f); On(Mat.Paint, white); Turned(t, 0f, 0.022f, 0f, 56, 0.0868f, 0.268f, 0.0646f, 0.342f); On(Mat.Paint, orange); Turned(t, 0f, 0.022f, 0f, 48, 0.0628f, 0.34f, 0.0440f, 0.402f, 0.0440f, 0.412f, 0.0400f, 0.416f, 0.0340f, 0.412f, 0.0330f, 0.36f, 0f, 0.36f);
    }

    // ---- on the nose ----

    /// <summary>Of card, one eye red and one blue: from the evenings when films came out of the screen.</summary>
    void CardGlasses(Spot s)
    {
        const float y = 0.234f, z = 0.187f; var card = V2(-0.152f, 0.050f, 0.152f, 0.050f, 0.163f, 0.039f, 0.163f, -0.026f, 0.144f, -0.050f, 0.046f, -0.054f, 0.019f, -0.016f, -0.019f, -0.016f, -0.046f, -0.054f, -0.144f, -0.050f, -0.163f, -0.026f, -0.163f, 0.039f); Vector2[] Eye(int e) => Rounded(0.108f, 0.066f, 0.014f).Select(p => p + new Vector2(e * 0.083f, 0.0005f)).ToArray(); var all = Outline.Of(card, Eye(-1), Eye(1)); var paper = Rgb(248, 246, 240, 0.6f);
        m.Raise(all, s.P(0f, y, z), s.X, s.Y, 1f, 0.0035f, () => On(Mat.Paint, paper), () => On(Mat.Paint, paper)); On(Mat.Paint, paper); m.Fill(all, p => s.P(p.X, y + p.Y, z), -s.Z); foreach (int e in new[] { -1, 1 }) { On(Mat.Glass, e > 0 ? Tinted(255, 14, 26, 0.74f) : Tinted(0, 176, 236, 0.74f)); Box(s, e * 0.083f - 0.056f, y - 0.034f, z + 0.0008f, e * 0.083f + 0.056f, y + 0.035f, z + 0.0022f); On(Mat.Paint, paper); m.Beam(s.P(e * 0.1615f, y + 0.014f, z + 0.002f), s.P(e * 0.180f, y + 0.010f, -0.05f), 0.0032f, 0.034f); }
        foreach (var (x, h, tone) in new[] { (-0.1505f, 0.0375f, Rgb(0, 150, 220)), (0.1505f, 0.0375f, Rgb(230, 20, 40)), (0f, 0.024f, Rgb(20, 20, 26)) }) { On(Mat.Paint, tone); Cut(s, Outline.Star(5, 0.0075f, 0.0034f), x, y + h - 0.003f, z + 0.0034f, 0.0006f); }
    }

    void StarGlasses(Spot s)
    {
        const float y = 0.238f, z = 0.190f; On(Mat.Brass, Gold); foreach (int e in new[] { -1, 1 })
        {
            float turn = e * 0.06f; Vector2[] Star(float o, float i) => Outline.Star(5, o, i, turn); var frame = Outline.Of(Star(0.098f, 0.054f), Star(0.074f, 0.0405f)); var at = s.P(e * 0.092f, y - 0.004f, z); m.Raise(frame, at, s.X, s.Y, 1f, 0.009f, () => On(Mat.Brass, Gold), () => On(Mat.Brass, Gold)); On(Mat.Brass, Gold); m.Fill(frame, p => at + s.X * p.X + s.Y * p.Y, -s.Z); On(Mat.Glass, Tinted(255, 60, 150, 0.66f)); var pane = Outline.Of(Star(0.077f, 0.0425f)); m.Fill(pane, p => at + s.X * p.X + s.Y * p.Y + s.Z * 0.004f, s.Z); m.Fill(pane, p => at + s.X * p.X + s.Y * p.Y + s.Z * 0.0035f, -s.Z);
            On(Mat.Brass, Gold); Bent(s, 0.0042f, 8, true, 5, e * 0.168f, y + 0.016f, z + 0.003f, e * 0.184f, y + 0.014f, z - 0.03f, e * 0.186f, y + 0.012f, 0.05f, e * 0.182f, y + 0.004f, -0.06f);
        }
        Bent(s, 0.0045f, 8, true, 5, -0.034f, y + 0.012f, z + 0.005f, 0f, y + 0.024f, z + 0.008f, 0.034f, y + 0.012f, z + 0.005f);
    }

    /// <summary>Nobody will know.</summary>
    void Disguise(Spot s)
    {
        const float y = 0.236f, z = 0.190f; var black = Rgb(16, 14, 17, 1.7f); foreach (int e in new[] { -1, 1 })
        {
            On(Mat.Paint, black); Torus(s.P(e * 0.082f, y, z), s.Z, 0.0535f, 0.0078f, 48, 10); m.Tube(Smooth([s.P(e * 0.134f, y + 0.014f, z), s.P(e * 0.172f, y + 0.014f, z - 0.02f), s.P(e * 0.184f, y + 0.012f, 0.06f), s.P(e * 0.182f, y + 0.002f, -0.06f)], 5), 0.0058f, 8, false, true); On(Mat.Glass, Tinted(230, 240, 250, 0.06f)); Faced(s, e * 0.082f, y, z + 0.001f, 36, 0.052f, 0f, 0f, 0.0008f);
            On(Mat.Pile, Rgb(34, 24, 20, 0.7f)); Tapered([s.P(e * 0.028f, y + 0.066f, z + 0.004f), s.P(e * 0.060f, y + 0.083f, z + 0.006f), s.P(e * 0.100f, y + 0.086f, z), s.P(e * 0.142f, y + 0.066f, z - 0.018f)], [0.009f, 0.0165f, 0.0155f, 0.004f], 14, s.Y, 0.75f); Tapered([s.P(e * 0.002f, 0.118f, 0.214f), s.P(e * 0.040f, 0.127f, 0.216f), s.P(e * 0.082f, 0.110f, 0.204f), s.P(e * 0.116f, 0.106f, 0.186f), s.P(e * 0.146f, 0.130f, 0.166f)], [0.011f, 0.0225f, 0.0195f, 0.011f, 0.0015f], 18, s.Y, 0.8f);
        }
        On(Mat.Paint, black); Bent(s, 0.0062f, 8, true, 5, -0.031f, y + 0.01f, z + 0.002f, 0f, y + 0.021f, z + 0.006f, 0.031f, y + 0.01f, z + 0.002f); On(Mat.Paint, Rgb(244, 178, 138, 0.95f)); m.Sheet(30, 18, (u, v) => { float a = u * MathF.Tau, t = v * MathF.PI, big = 1f + 0.42f * MathF.Pow(MathF.Max(0f, -MathF.Cos(t) * 0.5f + 0.5f), 2f); _ = big; float k = MathF.Sin(t), h = MathF.Cos(t), wide = 0.030f * (1f + 0.35f * (1f - (h + 1f) / 2f)); return s.P(MathF.Cos(a) * k * wide, 0.186f + 0.052f * h, 0.196f + MathF.Sin(a) * k * (0.034f + 0.022f * (1f - (h + 1f) / 2f)) + 0.010f * (1f - (h + 1f) / 2f)); }, new(1f, 1f), false, default, true); foreach (int e in new[] { -1, 1 }) Egg(s, e * 0.026f, 0.153f, 0.214f, 0.0185f, 0.0155f, 0.021f, 18, 12);
    }
}

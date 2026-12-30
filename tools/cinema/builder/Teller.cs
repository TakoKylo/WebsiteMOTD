using System.Numerics;
using SkiaSharp;
using WebsiteMOTD;

/// <summary>
/// The All-Seeing Goalie: a cabinet in the corner beside the entrance, with somebody behind glass who looks into a ball and
/// then gives you a card. The goalie is one of the game's own players, so the mod puts them in, and with them what moves in
/// the ball, the eye on the roof and the card.
/// </summary>
sealed partial class Lobby
{
    static readonly Vector4 Midnight = Rgb(26, 24, 78, 1.35f), Violet = Rgb(92, 40, 150), Ice = Rgb(120, 214, 255);

    void Teller()
    {
        const float hw = CinemaPlan.TellerHalf, deep = CinemaPlan.TellerFront + H, ledge = CinemaPlan.TellerLedge, cloth = CinemaPlan.TellerCloth, glass = CinemaPlan.TellerGlass; const Model.Side all = Model.Side.All, noFloor = all & ~Model.Side.Bottom;
        m.Split = 0.5f; var s = new Spot(new(CinemaPlan.TellerFront, D, CinemaPlan.TellerZ), X); var wood = Rgb(104, 54, 34, 1.3f); var dark = Rgb(66, 32, 24, 1.3f);
        // The lower box on a foot of its own, its corners turned
        On(Mat.Paint, Ink); Box(s, -hw + 0.02f, 0f, -deep, hw - 0.02f, 0.05f, -0.03f); On(Mat.Walnut, dark); Box(s, -hw - 0.025f, 0.03f, -deep, hw + 0.025f, 0.13f, 0.025f, 0.012f); Box(s, -hw - 0.012f, 0.13f, -deep, hw + 0.012f, 0.165f, 0.012f, 0.01f, noFloor); On(Mat.Walnut, wood); Box(s, -hw, 0.16f, -deep, hw, ledge - 0.03f, 0f, 0.006f, noFloor);
        On(Mat.Brass, Gold); foreach (float y in new[] { 0.166f, ledge - 0.062f }) Box(s, -hw - 0.004f, y, -deep, hw + 0.004f, y + 0.012f, 0.004f, 0.003f);
        foreach (int e in new[] { -1, 1 }) { On(Mat.Walnut, dark); Turned(s, e * (hw - 0.012f), 0.178f, -0.012f, 20, 0.032f, 0f, 0.032f, 0.05f, 0.024f, 0.062f, 0.034f, 0.085f, 0.024f, 0.108f, 0.019f, 0.13f, 0.026f, 0.30f, 0.029f, 0.36f, 0.026f, 0.42f, 0.019f, 0.565f, 0.024f, 0.585f, 0.034f, 0.608f, 0.024f, 0.631f, 0.032f, 0.645f, 0.032f, 0.70f); On(Mat.Brass, Gold); foreach (float y in new[] { 0.108f, 0.585f }) Torus(s.P(e * (hw - 0.012f), 0.178f + y, -0.012f), Y, 0.0235f, 0.004f, 22, 7); }
        const float pw = 0.94f, ph = 0.6f, py = 0.545f; Print(s, "teller front", 0f, py, 0.0015f, ph, 0.36f, pw); Edging(s, 0f, py, pw, ph, 0.014f, 0.012f, Gold); lamps.Add(Lamp.Panel(zone, s.P(0f, py, 0.05f), s.X * (pw * 0.42f), Vector3.Cross(s.Z, s.X) * (ph * 0.42f), L(Rgb(190, 160, 255), 0.35f)));
        foreach (int e in new[] { -1, 1 })
        {
            var side = new Spot(s.P(e * hw, 0f, -deep / 2f), s.X * e); const float w = 0.82f; Print(side, "teller side", 0f, py, 0.0015f, ph, 0.3f, w); Edging(side, 0f, py, w, ph, 0.014f, 0.012f, Gold);
        }
        // A ledge: on the left a button to ask with, on the right a tray under the slot where the card comes out
        On(Mat.Walnut, dark); Box(s, -hw - 0.025f, ledge - 0.032f, -deep, hw + 0.025f, ledge, 0.118f, 0.012f); On(Mat.Brass, Gold); Box(s, -hw - 0.028f, ledge - 0.02f, 0.114f, hw + 0.028f, ledge - 0.012f, 0.121f, 0.003f); foreach (int e in new[] { -1, 1 }) { var bracket = new Spot(s.P(e * (hw - 0.14f), ledge - 0.032f, 0f), s.X); On(Mat.Walnut, dark); Cut(bracket, V2(0f, 0f, 0f, -0.13f, -0.02f, -0.13f, -0.04f, -0.09f, -0.09f, -0.05f, -0.105f, -0.02f, -0.105f, 0f), 0f, 0f, -0.016f, 0.032f, 1f, true); }
        var top = s.At(0f, ledge, 0f); Button(top, -0.365f, 0.058f, 0.033f, Rgb(176, 84, 255), 1.5f); Print(art.Sheet("teller ask"), art.Print("teller ask"), top.P(-0.19f, 0.0012f, 0.058f), s.X, -s.Z, 0.21f, 0.056f);
        const float slot = CinemaPlan.TellerSlot, up = CinemaPlan.TellerSlotUp; On(Mat.Brass, Gold); Box(s, slot - 0.1f, ledge - 0.002f, 0.008f, slot + 0.1f, ledge + 0.003f, 0.108f, 0.0015f); Pipe(s, 0.0035f, 8, true, slot - 0.1f, ledge + 0.004f, 0.01f, slot - 0.1f, ledge + 0.004f, 0.106f, slot + 0.1f, ledge + 0.004f, 0.106f, slot + 0.1f, ledge + 0.004f, 0.01f);
        // The frame of the glass: below it a rail, with a slot, in front two columns twisted like barley sugar, behind two plain posts, and above an arch
        On(Mat.Walnut, wood); Box(s, -hw, ledge - 0.002f, -0.06f, hw, cloth, 0f, 0.004f, noFloor); foreach (int e in new[] { -1, 1 }) { Box(s, e * (hw - 0.03f) - 0.03f, ledge - 0.002f, -deep, e * (hw - 0.03f) + 0.03f, cloth, -0.055f, 0.004f, noFloor); Box(s, e * (hw - 0.03f) - 0.03f, cloth - 0.002f, -deep, e * (hw - 0.03f) + 0.03f, glass, -deep + 0.055f, 0.004f, noFloor); }
        On(Mat.Brass, Gold); Box(s, slot - 0.093f, up - 0.0165f, -0.002f, slot + 0.093f, up + 0.0165f, 0.0035f, 0.0015f); On(Mat.Paint, Rgb(6, 5, 8, 0.4f)); Box(s, slot - 0.081f, up - 0.0065f, 0.003f, slot + 0.081f, up + 0.0065f, 0.0042f); foreach (int e in new[] { -1, 1 }) { On(Mat.Brass, OldGold); Faced(s, slot + e * 0.087f, up, 0.0035f, 10, 0.0035f, 0f, 0.0025f, 0.0015f, 0f, 0.002f); } Print(s, "teller fortune", -0.02f, up, 0.0008f, 0.026f, 0f, 0.36f);
        foreach (int e in new[] { -1, 1 })
        {
            const float at = hw - 0.042f, foot = cloth + 0.055f, head = glass - 0.075f, r = 0.029f; On(Mat.Walnut, dark); Box(s, e * at - 0.036f, cloth - 0.002f, -0.078f, e * at + 0.036f, foot - 0.02f, -0.006f, 0.005f); Box(s, e * at - 0.036f, head + 0.02f, -0.078f, e * at + 0.036f, glass, -0.006f, 0.005f);
            On(Mat.Brass, Gold); foreach (var (y, way) in new[] { (foot - 0.021f, 1f), (head + 0.021f, -1f) }) Turned(s.P(e * at, y, -0.042f), Y * way, 1f, 24, 0.036f, 0f, 0.037f, 0.005f, 0.031f, 0.009f, 0.029f, 0.014f, 0.033f, 0.019f, 0.030f, 0.024f, 0.022f, 0.026f);
            On(Mat.Walnut, Rgb(126, 66, 38, 1.5f)); float split = m.Split; m.Split = 0f; m.Sheet(22, 96, (u, v) => { float a = u * MathF.Tau, twist = e * v * MathF.Tau * 4.5f, q = r * (0.77f + 0.23f * MathF.Abs(MathF.Cos(a - twist))); return s.P(e * at + MathF.Cos(a) * q, foot + (head - foot) * v, -0.042f + MathF.Sin(a) * q); }, new(0.4f, 3f), false, default, true); m.Split = split;
        }
        {
            const float w = hw - 0.078f, high = 0.155f; var arch = new List<Vector2> { new(-w, high), new(-w, -0.02f) }; const int fine = 28; for (int i = 1; i < fine; i++) { float x = -1f + 2f * i / fine; arch.Add(new(x * w, -0.02f + 0.115f * MathF.Pow(1f - x * x, 0.62f))); } arch.Add(new(w, -0.02f)); arch.Add(new(w, high));
            On(Mat.Walnut, wood); Cut(s, arch.ToArray(), 0f, glass - high, -0.03f, 0.024f, 1f, true); On(Mat.Brass, Gold); m.Tube(arch.Skip(1).Take(fine + 1).Select(p => s.P(p.X, glass - high + p.Y - 0.003f, -0.012f)).ToArray(), 0.0055f, 8, false, true); foreach (int e in new[] { -1, 1 }) { Cut(s, Moon(0.027f, e), e * (w - 0.075f), glass - 0.055f, -0.0065f, 0.004f); Cut(s, Outline.Star(5, 0.02f, 0.009f), e * (w - 0.165f), glass - 0.036f, -0.0065f, 0.004f); }
        }
        Pane(s.P(-hw + 0.05f, cloth - 0.002f, -0.036f), s.X * (2f * hw - 0.1f), Y * (glass - cloth)); Pane(s.P(hw - 0.012f, cloth - 0.002f, -0.07f), -s.Z * (deep - 0.12f), Y * (glass - cloth)); Pane(s.P(-hw + 0.012f, cloth - 0.002f, -deep + 0.05f), s.Z * (deep - 0.12f), Y * (glass - cloth));
        Inside(s, hw, deep, cloth, glass);
        SeeingRoof(s, hw, deep, glass, wood, dark);
        m.Split = 1.4f;
    }

    /// <summary>A crescent of size r, open to the right (1) or to the left (-1).</summary>
    static Vector2[] Moon(float r, int open)
    {
        var made = new List<Vector2>(); void P(float x, float a, float q) { a *= MathF.PI / 180f; made.Add(new((x + MathF.Cos(a) * q) * r * open, MathF.Sin(a) * q * r)); }
        for (int i = 0; i <= 16; i++) P(0f, 50f + 260f * i / 16f, 1f); for (int i = 1; i < 14; i++) P(0.45f, 284.1f - 208.2f * i / 14f, 0.79f); if (open < 0) made.Reverse(); return made.ToArray();
    }

    /// <summary>Behind the glass: a night sky of velvet, drapes, a cloth, and on it the ball, cards and candles.</summary>
    void Inside(Spot s, float hw, float deep, float cloth, float glass)
    {
        On(Mat.Paint, Rgb(12, 10, 26, 0.5f)); Box(s, -hw + 0.02f, cloth, -deep + 0.005f, hw - 0.02f, glass, -deep + 0.02f); float w = hw - 0.055f; On(Mat.Velvet, Violet); m.Panel("teller cloth", s.P(-hw + 0.02f, cloth + 0.001f, -deep + 0.04f), s.Z * (deep - 0.08f), s.X * (2f * hw - 0.04f), 60f); On(Mat.Walnut, Rgb(60, 30, 22, 1.2f)); Box(s, -hw + 0.02f, glass - 0.006f, -deep + 0.02f, hw - 0.02f, glass, -0.05f, 0f, Model.Side.Bottom);
        float back = -deep + 0.075f; m.Split = 0f; On(Mat.Velvet, Rgb(30, 34, 132)); m.Sheet(170, 8, (u, v) => s.P(-w + 2f * w * u, cloth + 0.002f + (glass - cloth - 0.006f) * v, back + 0.021f * MathF.Sin(u * MathF.Tau * 14f + 0.6f * MathF.Sin(v * 3f)) + 0.006f * MathF.Sin(u * 37f + v * 4f)), new(4.5f, 4.5f), false, s.Z);
        // Stars and a moon, sewn on
        On(Mat.Paint, Rgb(255, 212, 116, 1.5f)); Cut(s, Moon(0.105f, 1), -0.335f, 1.83f, back + 0.031f, 0.004f); int made = 0; for (int i = 0; made < 40 && i < 90; i++) { float x = ((i * 0.7548777f + 0.21f) % 1f - 0.5f) * 2f * (w - 0.04f), y = cloth + 0.14f + (i * 0.5698403f % 1f) * (glass - cloth - 0.20f), r = 0.011f + 0.019f * MathF.Pow(Model.Random(i, 811), 2f); if (new Vector2(x + 0.31f, y - 1.83f).Length() < 0.15f) continue; Cut(s, Outline.Star(i % 4 == 0 ? 8 : 5, r, r * (i % 4 == 0 ? 0.34f : 0.44f), Model.Random(i, 812)), x, y, back + 0.0285f, 0.0035f); made++; }
        // Drapes at both sides, tied back
        foreach (int e in new[] { -1, 1 })
        {
            const float knot = 1.42f; float Wide(float y) => y > knot ? 0.052f + 0.225f * MathF.Pow((y - knot) / (glass - knot), 1.35f) : 0.052f + 0.045f * MathF.Pow((knot - y) / (knot - cloth), 0.7f); On(Mat.Velvet, Rgb(126, 24, 66));
            m.Sheet(74, 40, (u, v) => { float y = cloth + 0.001f + (glass - cloth - 0.004f) * v, wide = Wide(y), fold = 0.0125f * MathF.Min(1f, wide / 0.12f + 0.25f); return s.P(e * (hw - 0.03f - wide * u), y - 0.10f * u * u * MathF.Max(0f, (y - knot) / (glass - knot)) * (1f - v) * 2f, -0.105f + fold * MathF.Sin(u * MathF.Tau * 6f + 0.4f)); }, new(2.4f, 4.5f), false, s.Z);
            On(Mat.Brass, Gold); Bent(s, 0.0075f, 8, true, 5, e * (hw - 0.026f), knot + 0.035f, -0.125f, e * (hw - 0.03f), knot + 0.012f, -0.082f, e * (hw - 0.058f), knot - 0.004f, -0.078f, e * (hw - 0.09f), knot + 0.004f, -0.09f, e * (hw - 0.094f), knot + 0.012f, -0.115f); Turned(s, e * (hw - 0.062f), knot - 0.062f, -0.077f, 12, 0.0125f, 0f, 0.0105f, 0.036f, 0.0065f, 0.042f, 0.0085f, 0.049f, 0.005f, 0.056f);
        }
        m.Split = 0.5f;
        // The ball in a stand of gold. What is in it is the mod's
        const float by = CinemaPlan.TellerBallUp, bz = -CinemaPlan.TellerBallBack, r0 = CinemaPlan.TellerBall; float stand = by - r0 * 0.86f; On(Mat.Brass, Gold); Torus(s.P(0f, stand, bz), Y, r0 * 0.53f, 0.0065f, 36, 9); Turned(s, 0f, cloth, bz, 36, 0.088f, 0f, 0.09f, 0.006f, 0.082f, 0.011f, 0.066f, 0.013f, 0.05f, 0.022f, 0.044f, 0.036f, 0.052f, stand - cloth - 0.008f, 0.06f, stand - cloth, 0.056f, stand - cloth + 0.002f, 0.04f, stand - cloth - 0.006f, 0f, stand - cloth - 0.008f);
        for (int i = 0; i < 3; i++) { float a = (i * 120f + 90f) * MathF.PI / 180f, c = MathF.Cos(a), q = MathF.Sin(a); Bent(s, 0.0068f, 8, true, 6, c * 0.09f, cloth + 0.008f, bz + q * 0.09f, c * 0.106f, cloth + 0.028f, bz + q * 0.106f, c * 0.093f, cloth + 0.055f, bz + q * 0.093f, c * 0.094f, by - r0 * 0.62f, bz + q * 0.094f, c * 0.1125f, by - r0 * 0.3f, bz + q * 0.1125f); Ball(s, c * 0.1135f, by - r0 * 0.27f, bz + q * 0.1135f, 0.0095f, 12, 8); }
        On(Mat.Glass, Tinted(150, 196, 255, 0.07f)); Ball(s, 0f, by, bz, r0, 44, 28);
        // Two candles, each on a puck
        foreach (int e in new[] { -1, 1 })
        {
            float x = e * 0.375f, z = -0.215f - 0.02f * e, tall = e < 0 ? 0.125f : 0.085f; On(Mat.Paint, Rubber); Turned(s, x, cloth, z, 30, 0.05f, 0f, 0.0525f, 0.003f, 0.0525f, 0.031f, 0.05f, 0.034f, 0f, 0.034f); var c = s.At(x, cloth + 0.034f, z); On(Mat.Paint, Rgb(244, 226, 190, 1.5f)); Turned(c, 0f, 0f, 0f, 20, 0.031f, 0f, 0.029f, 0.004f, 0.021f, 0.008f, 0.0185f, 0.02f, 0.0185f, tall, 0.016f, tall + 0.002f, 0.011f, tall - 0.004f, 0f, tall - 0.005f);
            for (int i = 0; i < 7; i++) { float a = i * 2.4f + e, l = tall * (0.25f + 0.6f * Model.Random(i + 10 * e, 821)); Tapered([c.P(MathF.Cos(a) * 0.0185f, tall + 0.001f, MathF.Sin(a) * 0.0185f), c.P(MathF.Cos(a) * 0.0195f, tall - l * 0.6f, MathF.Sin(a) * 0.0195f), c.P(MathF.Cos(a) * 0.0195f, tall - l, MathF.Sin(a) * 0.0195f)], [0.0032f, 0.0030f, 0.0046f], 8, s.X, 1f, 3); }
            On(Mat.Paint, Rgb(20, 16, 14, 0.3f)); m.Rod(c.P(0f, tall - 0.005f, 0f), c.P(0.001f, tall + 0.009f, 0f), 0.0012f, 6, true); m.Split = 0f; m.Shining(Rgb(255, 190, 96), 2.7f, Shine.Flicker, 0.3f + 0.4f * e); Egg(c, 0f, tall + 0.021f, 0f, 0.0058f, 0.0165f, 0.0058f, 12, 9); m.Split = 0.5f; m.Halo(c.P(0f, tall + 0.021f, 0f), 0.13f, WarmGlow, 0.42f, Shine.Flicker, 0.3f + 0.4f * e); lamps.Add(Lamp.Bulb(zone, c.P(0f, tall + 0.024f, 0f), 0.012f, L(Rgb(255, 178, 92), 70f)));
        }
        // Cards: a heap of them, and three that were drawn last
        for (int i = 0; i < 6; i++) { var c = s.At(0.225f, cloth + 0.0006f + i * 0.0022f, -0.165f).Turn(-14f + (i * 5 % 7 - 3) * 1.1f); On(Mat.Paint, Paper); Box(c, -0.04f, 0f, -0.062f, 0.04f, 0.0019f, 0.062f); if (i == 5) Flat(c, "fortune back", 0f, 0.0022f, 0f, 0.0775f, 0.122f); }
        foreach (var (i, x, z, turn) in new[] { (0, -0.262f, -0.135f, 21f), (1, -0.192f, -0.118f, 8f), (2, -0.119f, -0.112f, -4f) }) { var c = s.At(x, cloth + 0.0005f + i * 0.0022f, z).Turn(turn); On(Mat.Paint, Paper); Box(c, -0.037f, 0f, -0.0555f, 0.037f, 0.0016f, 0.0555f); Flat(c, "tarot " + i, 0f, 0.0019f, 0f, 0.0715f, 0.1085f); }
        // Light from above, cold, and out of the ball
        lamps.Add(Lamp.Panel(zone, s.P(0f, glass - 0.015f, -0.36f), s.X * 0.4f, s.Z * 0.24f, L(Rgb(190, 156, 255), 9.5f))); if (lamps[^1].N.Y > 0f) lamps[^1].N = -lamps[^1].N; lamps.Add(Lamp.Bulb(zone, s.P(0f, by + 0.02f, bz), 0.05f, L(Ice, 7f)));
        // What the mod makes brighter when somebody asks
        m.Own = "Teller glow"; m.Pivots[m.Own] = s.P(0f, by, bz); m.Halo(s.P(0f, by, bz), 0.34f, Ice, 0.62f, Shine.Steady, 0f, s.Z); m.Halo(s.P(0f, by, bz), 0.95f, Rgb(120, 110, 255), 0.22f, Shine.Steady, 0f, s.Z); m.Own = null;
    }

    /// <summary>A print that lies there, its foot towards who looks.</summary>
    void Flat(Spot s, string name, float x, float y, float z, float w, float h) => Print(art.Sheet(name), art.Print(name), s.P(x, y, z), s.X, -s.Z, w, h);

    /// <summary>On top its name between bulbs, and an eye that sees everybody. A puck is in it, which the mod moves.</summary>
    void SeeingRoof(Spot s, float hw, float deep, float glass, Vector4 wood, Vector4 dark)
    {
        On(Mat.Walnut, dark); Box(s, -hw - 0.014f, glass - 0.004f, -deep, hw + 0.014f, glass + 0.038f, 0.014f, 0.01f); On(Mat.Paint, Midnight); Box(s, -hw, glass + 0.036f, -deep, hw, glass + 0.36f, 0f, 0.004f); On(Mat.Walnut, wood); Box(s, -hw - 0.022f, glass + 0.355f, -deep, hw + 0.022f, glass + 0.385f, 0.022f, 0.01f); On(Mat.Walnut, dark); Box(s, -hw - 0.055f, glass + 0.383f, -deep, hw + 0.055f, glass + 0.43f, 0.055f, 0.016f);
        On(Mat.Brass, Gold); foreach (float y in new[] { glass + 0.037f, glass + 0.345f }) Box(s, -hw - 0.003f, y, -deep, hw + 0.003f, y + 0.009f, 0.004f, 0.003f); float mid = glass + 0.196f;
        Print(s, "teller sign", 0f, mid, 0.002f, 0.226f, 1.12f, 2f * hw - 0.06f); lamps.Add(Lamp.Panel(zone, s.P(0f, mid, 0.05f), s.X * (hw * 0.85f), Vector3.Cross(s.Z, s.X) * 0.09f, L(Rgb(196, 160, 255), 1.6f)));
        foreach (float y in new[] { glass + 0.064f, glass + 0.328f }) Row(s.P(-hw + 0.045f, y, 0.006f), s.P(hw - 0.045f, y, 0.006f), s.Z, 0.075f, 0.0115f, Shine.Chase, 4f, 2.5f, 0.07f);
        foreach (int e in new[] { -1, 1 }) { var side = new Spot(s.P(e * hw, 0f, -deep / 2f), s.X * e); Print(side, "teller stars", 0f, mid, 0.002f, 0.226f, 0.8f, deep - 0.08f); Row(side.P(-deep / 2f + 0.06f, glass + 0.064f, 0.006f), side.P(deep / 2f - 0.05f, glass + 0.064f, 0.006f), side.Z, 0.075f, 0.0115f, Shine.Chase, 4f, 2.4f, 0.07f); }
        // The eye: rays of brass, a disc of midnight, the white of it with lids of gold
        const float ey = CinemaPlan.TellerEyeUp, ez = -CinemaPlan.TellerEyeBack; float roof = glass + 0.43f; On(Mat.Walnut, dark); Box(s, -0.2f, roof - 0.004f, ez - 0.045f, 0.2f, roof + 0.03f, ez + 0.045f, 0.01f);
        for (int i = 0; i < 19; i++) { float a = -96f + 192f * i / 18f, l = i % 2 == 0 ? 0.335f : 0.27f; On(Mat.Brass, i % 2 == 0 ? Gold : OldGold); Cut(s.At(0f, ey, ez - 0.02f).Roll(a), V2(-0.017f, 0.15f, 0.017f, 0.15f, 0.0135f, l - 0.02f, 0f, l, -0.0135f, l - 0.02f), 0f, 0f, 0f, 0.008f, 1f, true); }
        On(Mat.Paint, Midnight); Faced(s, 0f, ey, ez - 0.03f, 56, 0f, 0f, 0.168f, 0f, 0.168f, 0.026f, 0.16f, 0.03f, 0f, 0.03f); On(Mat.Brass, Gold); Torus(s.P(0f, ey, ez + 0.001f), s.Z, 0.165f, 0.0075f, 60, 9); for (int i = 0; i < 16; i++) { float a = i / 16f * MathF.Tau; Cut(s, Outline.Star(i % 2 == 0 ? 5 : 8, i % 2 == 0 ? 0.0115f : 0.006f, i % 2 == 0 ? 0.005f : 0.0045f), MathF.Cos(a) * 0.14f, ey + MathF.Sin(a) * 0.14f, ez - 0.0005f, 0.002f); }
        m.Split = 0f; m.Shining(Rgb(255, 246, 232), 0.86f); Egg(s, 0f, ey, ez, 0.112f, 0.062f, 0.03f, 48, 26); m.Split = 0.5f; Vector3 Lid(float t, int e) { float x = -0.122f + 0.244f * t, y = 0.072f * MathF.Pow(MathF.Max(0f, 1f - MathF.Pow(x / 0.122f, 2f)), 0.8f); return s.P(x, ey + e * y, ez + 0.012f + 0.008f * (1f - MathF.Pow(x / 0.122f, 2f))); }
        On(Mat.Brass, Gold); foreach (int e in new[] { -1, 1 }) m.Tube(Enumerable.Range(0, 33).Select(i => Lid(i / 32f, e)).ToArray(), e > 0 ? 0.0085f : 0.0062f, 10, false, true); for (int i = 1; i < 8; i++) { var a = Lid(i / 8f, 1); var o = Vector3.Normalize(a - s.P(0f, ey - 0.09f, ez + 0.02f)); m.Rod(a, a + o * 0.026f + s.Z * 0.008f, 0.0028f, 7, true); }
        m.Halo(s.P(0f, ey, ez + 0.03f), 0.3f, Rgb(255, 236, 200), 0.16f, Shine.Steady, 0f, s.Z);
    }
}

sealed partial class LooseThings
{
    /// <summary>Whoever wears it knows things. Midnight blue, tall, and its tip has seen better days.</summary>
    void WizardHat(Spot s)
    {
        const float y0 = 0.300f; var felt = Rgb(38, 34, 122, 0.45f); Vector3 Brim(float u, float v) { float a = u * MathF.Tau, x = MathF.Cos(a), z = MathF.Sin(a), q = 0.176f + 0.132f * v; return s.P(x * q, y0 + 0.006f + 0.016f * MathF.Sin(a * 3f + 0.8f) * v * v + 0.022f * x * x * v * v - 0.026f * v * v * MathF.Max(0f, z), z * q * 1.04f); }
        On(Mat.Velvet, felt); m.Sheet(96, 9, Brim, new(6f, 1.4f), false, s.Y); m.Sheet(96, 9, (u, v) => Brim(u, v) - s.Y * 0.006f, new(6f, 1.4f), false, -s.Y); m.Tube(Enumerable.Range(0, 96).Select(i => Brim(i / 96f, 1f) - s.Y * 0.003f).ToArray(), 0.0062f, 8, true);
        // The cone: creased twice, and bent over to one side
        var spine = Smooth([new(0f, 0f, 0f), new(0.004f, 0.10f, -0.004f), new(0.010f, 0.20f, -0.010f), new(0.030f, 0.29f, -0.020f), new(0.066f, 0.36f, -0.034f), new(0.112f, 0.405f, -0.046f), new(0.160f, 0.412f, -0.050f)], 6); float[] thick = [0.188f, 0.151f, 0.118f, 0.086f, 0.058f, 0.033f, 0.0045f];
        (Vector3 at, Vector3 x, Vector3 y, float r) Ring(float v) { var c = Along(spine, v); var along = Vector3.Normalize(Along(spine, v + 0.02f) - Along(spine, v - 0.02f)); var x = Vector3.Normalize(Vector3.UnitX - along * along.X); float r = Along(thick, v); r *= 1f - 0.055f * MathF.Exp(-MathF.Pow((v - 0.36f) / 0.028f, 2f)) - 0.07f * MathF.Exp(-MathF.Pow((v - 0.58f) / 0.024f, 2f)) - 0.08f * MathF.Exp(-MathF.Pow((v - 0.76f) / 0.02f, 2f)); return (c, x, Vector3.Cross(along, x), r); }
        Vector3 Skin(float u, float v, float off = 0f) { float a = -u * MathF.Tau; var (c, x, y, r) = Ring(v); r = r * (1f + 0.018f * MathF.Sin(a * 2f + v * 9f)) + off; var p = c + x * (MathF.Cos(a) * r) + y * (MathF.Sin(a) * r); return s.P(p.X, y0 + p.Y, p.Z); }
        m.Sheet(72, 64, (u, v) => Skin(u, v), new(5f, 3.4f), false, default, true); Egg(s, 0.160f, y0 + 0.412f, -0.050f, 0.0075f, 0.0075f, 0.0075f, 12, 8);
        // A band of violet, and for a buckle a puck in gold
        On(Mat.Velvet, Rgb(120, 40, 160, 0.6f)); m.Sheet(96, 4, (u, v) => Skin(u, 0.012f + 0.085f * v, 0.0032f), new(6f, 0.5f), false, default, true); On(Mat.Brass, Gold); foreach (float v in new[] { 0.012f, 0.097f }) m.Tube(Enumerable.Range(0, 80).Select(i => Skin(i / 80f, v, 0.004f)).ToArray(), 0.0032f, 7, true); { var b = s.At(0f, y0 + 0.0285f, 0.183f).Tip(20f); On(Mat.Brass, Gold); Faced(b, 0f, 0f, 0f, 34, 0.0305f, 0f, 0.0315f, 0.004f, 0.028f, 0.0075f, 0.0245f, 0.0075f, 0.0235f, 0.005f); On(Mat.Paint, Rubber); Faced(b, 0f, 0f, 0.002f, 30, 0.0238f, 0f, 0.0238f, 0.0065f, 0.022f, 0.0085f, 0f, 0.0085f); On(Mat.Brass, Gold); Cut(b, Outline.Star(5, 0.0135f, 0.0058f), 0f, 0f, 0.0105f, 0.0016f); }
        // Stars and moons, sewn on all around
        On(Mat.Brass, Gold); int n = 0; for (int i = 0; i < 34; i++)
        {
            float u = i * 0.6180340f % 1f, v = 0.15f + 0.74f * MathF.Pow((i + 0.5f) / 34f, 1.25f); var (_, _, _, thickness) = Ring(v); float size = Math.Clamp(thickness * 0.19f, 0.006f, 0.0225f) * (0.75f + 0.5f * Model.Random(i, 831)); var p = Skin(u, v, 0.0012f); var o = Vector3.Normalize(Vector3.Cross(Skin(u + 0.01f, v) - p, Skin(u, v + 0.01f) - p)); if (Vector3.Dot(o, p - s.P(Ring(v).at.X, y0 + Ring(v).at.Y, Ring(v).at.Z)) < 0f) o = -o; var t = new Spot(p, o).Roll(360f * Model.Random(i, 832));
            Cut(t, i % 5 == 2 ? Crescent(size * 1.1f) : Outline.Star(5, size, size * 0.44f), 0f, 0f, 0f, 0.0018f); n++;
        }
    }

    static Vector2[] Crescent(float r)
    {
        var made = new List<Vector2>(); void P(float x, float a, float q) { a *= MathF.PI / 180f; made.Add(new((x + MathF.Cos(a) * q) * r, MathF.Sin(a) * q * r)); } for (int i = 0; i <= 12; i++) P(0f, 50f + 260f * i / 12f, 1f); for (int i = 1; i < 10; i++) P(0.45f, 284.1f - 208.2f * i / 10f, 0.79f); return made.ToArray();
    }

    /// <summary>What the teller gives you: the mod writes on it. Its picture has the front on its left half and the back on its right.</summary>
    void FortuneCard(Spot s)
    {
        const float w = CinemaPlan.FortuneWide, h = CinemaPlan.FortuneHigh, thick = 0.0011f; On(Mat.Paint, Rgb(240, 230, 204, 0.6f)); Box(s, -w / 2f, -h / 2f, -thick, w / 2f, h / 2f, 0f); On(Mat.Label, Vector4.One);
        foreach (int e in new[] { 1, -1 }) { var n = s.Z * e; Vector3 P(float x, float y) => s.P(x * e * w / 2f, y * h / 2f, e > 0 ? 0.00025f : -thick - 0.00025f); float u0 = e > 0 ? 0f : 0.5f, u1 = u0 + 0.5f; m.Quad(new(P(-1f, -1f), n, new(u0, 0f)), new(P(-1f, 1f), n, new(u0, 1f)), new(P(1f, 1f), n, new(u1, 1f)), new(P(1f, -1f), n, new(u1, 0f)), n); }
    }

    /// <summary>In the ball: a puck of ice. It turns around its middle.</summary>
    void CrystalPuck(Spot s)
    {
        const float r = 0.052f, h = 0.034f; On(Mat.Paint, Rgb(176, 226, 255, 2f)); Turned(s, 0f, -h / 2f, 0f, 48, 0f, 0f, r - 0.004f, 0f, r - 0.001f, 0.0012f, r, 0.004f, r, h - 0.004f, r - 0.001f, h - 0.0012f, r - 0.004f, h, 0.034f, h, 0.032f, h - 0.0016f, 0f, h - 0.0016f); for (int i = 0; i < 44; i++) { float a = i / 44f * MathF.Tau; m.Rod(s.P(MathF.Cos(a) * r, -h / 2f + 0.006f, MathF.Sin(a) * r), s.P(MathF.Cos(a + 0.1f) * r, h / 2f - 0.006f, MathF.Sin(a + 0.1f) * r), 0.0011f, 5, true); }
        On(Mat.Paint, Rgb(250, 252, 255, 2f)); foreach (int e in new[] { -1, 1 }) Cut(s.At(0f, e * (h / 2f - 0.0014f), 0f).Tip(e * 90f), Outline.Star(5, 0.0215f, 0.0092f), 0f, 0f, 0f, 0.0016f);
    }

    /// <summary>In the ball: sparks around the puck.</summary>
    void CrystalSparks(Spot s)
    {
        On(Mat.Paint, Rgb(226, 244, 255, 2f)); for (int i = 0; i < 46; i++) { float y = 1f - 2f * (i + 0.5f) / 46f, q = MathF.Sqrt(1f - y * y), a = i * 2.39996f, far = 0.062f + 0.043f * Model.Random(i, 841), r = 0.0008f + 0.0020f * MathF.Pow(Model.Random(i, 842), 3f); Egg(s, MathF.Cos(a) * q * far, y * far * 0.92f, MathF.Sin(a) * q * far, r, r, r, 7, 5); }
    }

    /// <summary>On the roof: a puck for an iris, with a pupil in it and a light on it. Its middle is that of the eye, which is flat: the mod slides it over the white.</summary>
    void SeeingEye(Spot s)
    {
        On(Mat.Paint, Rgb(18, 18, 21, 1.1f)); Faced(s, 0f, 0f, 0f, 44, 0.0425f, 0f, 0.0435f, 0.0012f, 0.0435f, 0.0085f, 0.0420f, 0.0105f, 0.0375f, 0.0108f); On(Mat.Paint, Rgb(40, 150, 226, 1.7f)); Faced(s, 0f, 0f, 0.0088f, 44, 0.0378f, 0f, 0.0378f, 0.0010f, 0.0200f, 0.0014f); On(Mat.Paint, Rgb(150, 226, 255, 1.7f)); for (int i = 0; i < 26; i++) { float a = i / 26f * MathF.Tau; Cut(s.Roll(a * 180f / MathF.PI), V2(-0.0011f, 0.0205f, 0.0011f, 0.0205f, 0.0004f, 0.0345f, -0.0004f, 0.0345f), 0f, 0f, 0.0098f, 0.0007f); }
        On(Mat.Paint, Rgb(4, 4, 6, 2f)); Faced(s, 0f, 0f, 0.0095f, 34, 0.0200f, 0f, 0.0200f, 0.0012f, 0.0180f, 0.0022f, 0f, 0.0028f); On(Mat.Paint, Rgb(255, 255, 255, 2f)); Egg(s, -0.0115f, 0.0125f, 0.0118f, 0.0056f, 0.0056f, 0.0014f, 14, 8); Egg(s, 0.0095f, -0.0105f, 0.0116f, 0.0026f, 0.0026f, 0.0010f, 10, 6);
    }
}

sealed partial class Art
{
    /// <summary>An almond with a puck for an iris. r: half its width.</summary>
    static void Eye(SKCanvas c, float x, float y, float r, SKColor gold, bool rays = true)
    {
        if (rays) for (int i = 0; i < 17; i++) { float a = MathF.PI * (1.07f - 1.14f * i / 16f), q = r * (i % 2 == 0 ? 1.62f : 1.42f); Line(c, x + MathF.Cos(a) * r * 1.16f, y - MathF.Sin(a) * r * 0.86f, x + MathF.Cos(a) * q, y - MathF.Sin(a) * q * 0.86f, gold, r * 0.055f); }
        using var almond = new SKPath(); almond.MoveTo(x - r, y); almond.CubicTo(x - r * 0.5f, y - r * 0.78f, x + r * 0.5f, y - r * 0.78f, x + r, y); almond.CubicTo(x + r * 0.5f, y + r * 0.7f, x - r * 0.5f, y + r * 0.7f, x - r, y); almond.Close();
        c.Save(); c.ClipPath(almond, SKClipOperation.Intersect, true); Down(c, x - r, y - r, 2f * r, 2f * r, C(0xd8d2c4), C(0xfffdf4), C(0xf2ecdc)); float i0 = r * 0.47f; Dot(c, x, y - r * 0.02f, i0, C(0x101014)); Dot(c, x, y - r * 0.02f, i0 * 0.88f, C(0x2a2a32)); Dot(c, x, y - r * 0.02f, i0 * 0.80f, C(0x1f8ed8)); for (int i = 0; i < 28; i++) { float a = i / 28f * MathF.Tau; Line(c, x + MathF.Cos(a) * i0 * 0.44f, y - r * 0.02f + MathF.Sin(a) * i0 * 0.44f, x + MathF.Cos(a) * i0 * 0.76f, y - r * 0.02f + MathF.Sin(a) * i0 * 0.76f, C(0x9fe4ff, 0.75f), i0 * 0.035f); } Dot(c, x, y - r * 0.02f, i0 * 0.43f, C(0x08080a)); Dot(c, x - i0 * 0.24f, y - i0 * 0.32f, i0 * 0.14f, C(0xffffff)); Dot(c, x + i0 * 0.2f, y + i0 * 0.2f, i0 * 0.07f, C(0xffffff, 0.8f)); c.Restore();
        using var pen = Atlas.Line(gold, r * 0.09f); c.DrawPath(almond, pen);
    }

    static void Night(SKCanvas c, float w, float h, int stars, int seed, uint top = 0x2c2478, uint bottom = 0x100c34)
    {
        Down(c, 0, 0, w, h, C(top), C(bottom)); for (int i = 0; i < stars; i++) { float x = w * Model.Random(i, seed), y = h * Model.Random(i, seed + 1), r = 0.7f + 2.6f * MathF.Pow(Model.Random(i, seed + 2), 4f); Dot(c, x, y, r, C(0xfff2d0, 0.35f + 0.6f * Model.Random(i, seed + 3))); }
    }

    static void Crescent(SKCanvas c, float x, float y, float r, SKColor color, bool left = false) { using var p = new SKPath(); p.AddCircle(x, y, r); using var q = new SKPath(); q.AddCircle(x + r * (left ? -0.46f : 0.46f), y - r * 0.08f, r * 0.82f); using var moon = p.Op(q, SKPathOp.Difference); using var paint = Atlas.Fill(color); c.DrawPath(moon, paint); }

    /// <summary>What the cards show: who comes up in the fortunes of CinemaTeller.cs, in that order.</summary>
    static void Tarot(SKCanvas c, int number, float w, float h)
    {
        var (name, photo, part, top, bottom, glow) = number switch
        {
            0 => ("THE HAT TRICK", "hattrick-man", SKRect.Create(120, 280, 770, 770), 0x7a1430u, 0x2a0618u, 0xffb060u), 1 => ("THE FIVE-HOLE", "fivehole-goalie", SKRect.Create(0, 190, 1008, 1008), 0xffc070u, 0xd8542cu, 0xfff0c0u),
            2 => ("THE HERO", "overtime-hero", SKRect.Create(230, 345, 720, 720), 0xc42030u, 0x4a0a1cu, 0xff7a4au), 3 => ("THE WALL", "saveme-goalie", SKRect.Create(20, 0, 968, 968), 0x3a5a8au, 0x101c38u, 0x9fd4ffu),
            4 => ("THE PENGUIN", "penguin-hero", SKRect.Create(40, 285, 968, 968), 0x1f9fb8u, 0x0c3f66u, 0xc8f8ffu), 5 => ("THE BOX", "penalty-man", SKRect.Create(150, 275, 720, 720), 0xe0a83cu, 0x7a3c10u, 0xffe8a0u),
            6 => ("THE GHOST", "ghost-goalie", SKRect.Create(180, 270, 828, 828), 0x1c4a44u, 0x06161cu, 0x8affd0u), _ => ("THE BREAKAWAY", "break-man", SKRect.Create(40, 265, 900, 900), 0x5a34b8u, 0x1a0f4cu, 0x8ad0ffu),
        };
        const float band = 60f; float mid = w / 2f, ground = h - band; Down(c, 0, 0, w, h, C(top), C(bottom)); Rays(c, mid, h * 0.42f, 520, 22, C(glow, 0.17f), 0.06f); Glow(c, mid, h * 0.42f, 250, C(glow, 0.55f));
        // What is behind them
        if (number == 6) { Dot(c, w * 0.76f, h * 0.22f, 46, C(0xd8fff0, 0.9f)); Glow(c, w * 0.76f, h * 0.22f, 130, C(0x8affd0, 0.6f)); } if (number == 2) { float x = w * 0.79f; Glow(c, x, 66, 150, C(0xff4a30, 0.95f)); Rect(c, x - 7, 0, 14, 40, C(0x2a1014)); Round(c, x - 25, 44, 50, 42, 19, C(0xff5a40)); Round(c, x - 15, 50, 14, 22, 7, C(0xffd0b8, 0.8f)); Rect(c, x - 33, 36, 66, 11, C(0x2a1014)); } if (number == 7) for (int i = 0; i < 16; i++) { float y = 26 + i * 20f, l = 60 + 150 * Model.Random(i, 851); Line(c, w - l, y + 14 * Model.Random(i, 852), w, y - 10 + 14 * Model.Random(i, 852), C(0xc8f0ff, 0.45f), 3); }
        if (number is 1 or 4 or 7 or 2) { Down(c, 0, ground - 74, w, 74, C(0xeafaff, number == 1 ? 0.9f : 0.5f), C(0xa8dcf4, number == 1 ? 0.9f : 0.75f)); }
        Someone(c, photo, part, R(12, number == 3 ? 6 : 22, w - 24, ground - (number == 3 ? 6 : 22)), number is 1 ? null : Bright, false, number is 3 or 1 ? 0f : 8f);
        // And before them
        if (number == 0) foreach (var (x, y) in new[] { (0.17f, 0.36f), (0.5f, 0.10f), (0.83f, 0.36f) }) { Glow(c, w * x, h * y, 52, C(0xffcf6a, 0.7f)); Puck(c, w * x, h * y - 5, 25, C(0x0c0c10), C(0x34343c)); }
        if (number == 1) { Glow(c, mid, ground - 52, 88, C(0xffffff, 0.8f)); Puck(c, mid, ground - 56, 27, C(0x0c0c10), C(0x3a3a44)); foreach (float x in new[] { -14f, 0f, 14f }) Line(c, mid + x * 1.7f, ground - 26, mid + x * 2.6f, ground + 6, C(0x6a2a18, 0.6f), 3.4f); }
        if (number == 5) { foreach (float x in new[] { 0.10f, 0.36f, 0.64f, 0.90f }) { Rect(c, w * x - 8, 0, 16, ground, C(0x2a2c34)); Rect(c, w * x - 5, 0, 4.5f, ground, C(0x9aa0b0)); } Rect(c, 0, h * 0.62f, w, 14, C(0x2a2c34)); Rect(c, 0, h * 0.62f + 2, w, 4, C(0x9aa0b0)); }
        if (number == 4) for (int i = 0; i < 40; i++) Dot(c, w * Model.Random(i, 861), ground * Model.Random(i, 862), 1.6f + 3f * Model.Random(i, 863), C(0xffffff, 0.8f)); if (number == 6) for (int i = 0; i < 5; i++) { using var fog = new SKPaint { Color = C(0xbafce4, 0.20f), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 16), IsAntialias = true }; c.DrawOval(w * (0.1f + 0.2f * i), ground - 14 - 16 * (i % 2), 92, 22, fog); }
        Vignette(c, 0, 0, w, h, 0.42f); Down(c, 0, ground, w, band, C(0xfff0cc), C(0xe8cb92)); Rect(c, 0, ground - 3, w, 5, C(0x8a5a1c)); Text(c, name, "Limelight", 30, ground + 14, w - 60, band - 29, C(0x3a1030)); foreach (float x in new[] { 19f, w - 19f }) Star(c, x, ground + band / 2f, 8.5f, C(0xb01c2a)); Frame(c, 4, 4, w - 8, h - 8, 6, C(0xd8a84a), 6); Frame(c, 9.5f, 9.5f, w - 19, h - 19, 4, C(0x3a1030, 0.75f), 2.2f); Grain(c, w, h, 870 + number, 0.2f);
    }

    /// <summary>The cabinet's own paint, on the large sheet.</summary>
    static void TellerBoards(Action<string, int, int, Action<SKCanvas, float, float>> add)
    {
        // Over the glass, 1.10 x 0.226 m
        add("teller sign", 1168, 240, (c, w, h) =>
        {
            Night(c, w, h, 150, 881, 0x3a2c98, 0x15103f); Rays(c, w / 2, h * 0.62f, 760, 40, C(0x8a6aff, 0.16f)); Glow(c, w / 2, h * 0.6f, 420, C(0xa884ff, 0.42f)); Deco(c, 12, 12, w - 24, h - 24, C(0xf0c667), 1.15f);
            foreach (int e in new[] { -1, 1 }) { float x = w / 2 + e * 478; Glow(c, x, h / 2, 108, C(0xffdf90, 0.5f)); if (e < 0) { Crescent(c, x, h / 2, 50, C(0xffd98a)); Star(c, x + 20, h / 2 - 6, 20, C(0xfff4d0)); } else { Rays(c, x, h / 2, 70, 14, C(0xffd98a)); Dot(c, x, h / 2, 42, C(0x241a60)); Dot(c, x, h / 2, 37, C(0xffd98a)); Puck(c, x, h / 2 - 5, 25, C(0x0c0c10), C(0x34343c)); } }
            Text(c, "THE ALL-SEEING", "Limelight", w / 2 - 285, 37, 570, 47, C(0xfff0cc), 4, C(0x120c38)); Thick(c, "GOALIE", "Limelight", w / 2 - 330, 100, 660, 96, C(0xffd676), C(0x7a2a10), 0, 8, 7, C(0x1a0c30));
        });
        // Below the glass, 0.94 x 0.60 m
        add("teller front", 1128, 720, (c, w, h) =>
        {
            Night(c, w, h, 300, 891, 0x4a2a9a, 0x140c3c); float bx = w / 2, by = 330; Rays(c, bx, by, 1000, 44, C(0x9a70ff, 0.15f)); Glow(c, bx, by, 520, C(0x9ad8ff, 0.5f)); Glow(c, bx, 200, 330, C(0xe0ccff, 0.6f)); Deco(c, 18, 18, w - 36, h - 36, C(0xf0c667), 1.7f);
            // In the middle the goalie, before them the ball
            Someone(c, "teller-goalie", SKRect.Create(114, 44, 780, 700), R(bx - 262, 40, 524, 470), null, false, 0f, true);
            const float at = 463f, r = 63f; Oval(c, bx, 522, 78, 17, C(0x7a4a12)); Oval(c, bx, 517, 78, 17, C(0xf0c667)); Glow(c, bx, at, 200, C(0x7ad8ff, 0.9f)); using (var g = SKShader.CreateRadialGradient(new SKPoint(bx - r * 0.3f, at - r * 0.32f), r * 1.41f, [C(0xf4feff, 0.94f), C(0x8ad4ff, 0.8f), C(0x2a5ac8, 0.9f), C(0x1a2a80, 0.96f)], [0f, 0.35f, 0.8f, 1f], SKShaderTileMode.Clamp)) { using var p = new SKPaint { Shader = g, IsAntialias = true }; c.DrawCircle(bx, at, r, p); }
            Glow(c, bx, at + 4, r * 0.7f, C(0xffffff, 0.8f)); Puck(c, bx, at - 3, r * 0.44f, C(0x0e1a30), C(0x24385c)); Star(c, bx, at - 3, r * 0.15f, C(0xd8f4ff)); Oval(c, bx - r * 0.42f, at - r * 0.48f, r * 0.2f, r * 0.11f, C(0xffffff, 0.75f)); Frame(c, bx - r, at - r, 2f * r, 2f * r, r, C(0xffffff, 0.35f), 2.5f);
            // To both sides what they can do, below it what they can't
            foreach (int e in new[] { -1, 1 }) { float x = bx + e * 372; Thick(c, e < 0 ? "SEES" : "KNOWS", "Limelight", x - 140, 204, 280, 66, C(0xffe6a8), C(0x7a2a10), 0, 6, 6, C(0x1a0c30)); Thick(c, "ALL", "Limelight", x - 92, 296, 184, 92, C(0xffe6a8), C(0x7a2a10), 0, 6, 6, C(0x1a0c30)); Line(c, x - 110, 412, x + 110, 412, C(0xf0c667), 3); Star(c, x, 412, 14, C(0xf0c667)); if (e < 0) Crescent(c, x, 122, 34, C(0xffe6a8)); else { Rays(c, x, 122, 46, 12, C(0xffe6a8)); Dot(c, x, 122, 27, C(0x3a2488)); Dot(c, x, 122, 22, C(0xffe6a8)); } }
            Poly(c, C(0x6a0f22), 96, 566, 206, 548, 206, 652, 96, 634, 130, 600); Poly(c, C(0x6a0f22), w - 96, 566, w - 206, 548, w - 206, 652, w - 96, 634, w - 130, 600); using (var shade = new SKPaint { Color = SKColors.Black.WithAlpha(140), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 9) }) c.DrawRect(R(172, 536, w - 344, 96), shade); Down(c, 172, 526, w - 344, 98, C(0xe03a50), C(0xa81a34)); Frame(c, 180, 534, w - 360, 82, 0, C(0xffd98a), 3); Text(c, "STOPS SOME", "Limelight", 240, 548, w - 480, 52, C(0xfff4d8), 4, C(0x5a0c1c)); foreach (float x in new[] { 212f, w - 212f }) Star(c, x, 575, 15, C(0xffd98a));
            Grain(c, w, h, 892, 0.25f);
        });
        // On both sides, 0.82 x 0.60 m: what may turn up
        add("teller side", 984, 720, (c, w, h) =>
        {
            Night(c, w, h, 260, 901, 0x3a2488, 0x120a34); Deco(c, 16, 16, w - 32, h - 32, C(0xf0c667), 1.6f); float x = w / 2, y = h / 2; const float R1 = 306, R0 = 186; Glow(c, x, y, 430, C(0x9a78ff, 0.5f)); Dot(c, x, y, R1 + 7, C(0xf0c667)); Dot(c, x, y, R1, C(0x1c1450));
            for (int i = 0; i < 10; i++) { float a = -MathF.PI / 2 + (i - 0.5f) * MathF.Tau / 10f, b = a + MathF.Tau / 10f; if (i % 2 == 0) { using var sector = new SKPath(); sector.MoveTo(x + MathF.Cos(a) * R0, y + MathF.Sin(a) * R0); sector.ArcTo(SKRect.Create(x - R1, y - R1, 2 * R1, 2 * R1), a * 180f / MathF.PI, 36f, false); sector.LineTo(x + MathF.Cos(b) * R0, y + MathF.Sin(b) * R0); sector.Close(); using var fill = Atlas.Fill(C(0x4a2c98)); c.DrawPath(sector, fill); } Line(c, x + MathF.Cos(a) * R0, y + MathF.Sin(a) * R0, x + MathF.Cos(a) * R1, y + MathF.Sin(a) * R1, C(0xf0c667), 3); }
            for (int i = 0; i < 10; i++) { float a = -90f + i * 36f, q = (R0 + R1) / 2f; int k = i; Turned(c, x + MathF.Cos(a * MathF.PI / 180f) * q, y + MathF.Sin(a * MathF.PI / 180f) * q, a + 90f, () => Symbol(c, k, 44f)); }
            Dot(c, x, y, R0, C(0xf0c667)); Dot(c, x, y, R0 - 6, C(0x120c38)); Glow(c, x, y, R0, C(0x9a78ff, 0.7f)); Eye(c, x, y + 12, 98, C(0xffd98a)); foreach (var (sx, sy, e) in new[] { (0.085f, 0.13f, 0), (0.915f, 0.13f, 1), (0.085f, 0.87f, 1), (0.915f, 0.87f, 0) }) if (e == 0) Crescent(c, w * sx, h * sy, 32, C(0xffe0a0), sx > 0.5f); else Star(c, w * sx, h * sy, 32, C(0xffe0a0));
            Grain(c, w, h, 902, 0.25f);
        });
        // On the roof's sides, 0.94 x 0.226 m: the phases of the puck
        add("teller stars", 600, 144, (c, w, h) =>
        {
            Night(c, w, h, 90, 911, 0x3a2c98, 0x15103f); Frame(c, 9, 9, w - 18, h - 18, 7, C(0xf0c667), 3.4f); for (int i = 0; i < 7; i++) { float x = w / 2 + (i - 3) * 76f, y = h / 2; Glow(c, x, y, 50, C(0xffe6a8, 0.4f)); Dot(c, x, y, 27, C(0xffdf9a)); c.Save(); using var full = new SKPath(); full.AddCircle(x, y, 27.6f); c.ClipPath(full, SKClipOperation.Intersect, true); float shift = (i - 3) * 18.5f; if (i != 3) Dot(c, x - shift, y, 27.8f, C(0x100c30)); c.Restore(); if (i == 3) { Puck(c, x, y - 5, 18, C(0x0c0c10), C(0x34343c)); } }
        });
    }

    /// <summary>Signs of the rink instead of those of the sky, about r large.</summary>
    static void Symbol(SKCanvas c, int number, float r)
    {
        var g = C(0xffe0a0); var d = C(0x1c1450); void P(float width, params float[] xy) => Pen(c, g, r * width, xy.Select(v => v * r).ToArray());
        switch (number)
        {
            case 0: Puck(c, 0, -r * 0.18f, r * 0.72f, C(0xc89a50), g); break;
            case 1: P(0.13f, -0.62f, -0.8f, 0.36f, 0.62f, 0.86f, 0.62f); P(0.13f, 0.62f, -0.8f, -0.36f, 0.62f, -0.86f, 0.62f); break;
            case 2: Poly(c, g, -r * 0.42f, -r * 0.8f, r * 0.12f, -r * 0.8f, r * 0.16f, -r * 0.1f, r * 0.74f, r * 0.12f, r * 0.78f, r * 0.42f, -r * 0.5f, r * 0.42f); P(0.10f, -0.72f, 0.72f, 0.72f, 0.72f, 0.92f, 0.56f); P(0.08f, -0.3f, 0.42f, -0.3f, 0.72f); P(0.08f, 0.46f, 0.42f, 0.46f, 0.72f); break;
            case 3: Dot(c, -r * 0.2f, r * 0.12f, r * 0.5f, g); Rect(c, -r * 0.2f, -r * 0.38f, r * 1.02f, r * 0.36f, g); Dot(c, -r * 0.2f, r * 0.12f, r * 0.2f, d); Frame(c, -r * 0.86f, -r * 0.62f, r * 0.36f, r * 0.36f, r * 0.18f, g, r * 0.09f); break;
            case 4: Oval(c, 0, 0, r * 0.62f, r * 0.84f, g); foreach (int e in new[] { -1, 1 }) Oval(c, e * r * 0.25f, -r * 0.14f, r * 0.17f, r * 0.13f, d); foreach (float x in new[] { -0.3f, -0.1f, 0.1f, 0.3f }) Line(c, x * r, r * 0.2f, x * r * 0.9f, r * 0.66f, d, r * 0.06f); foreach (float y in new[] { 0.3f, 0.5f }) Line(c, -r * 0.4f, y * r, r * 0.4f, y * r, d, r * 0.06f); break;
            case 5: Poly(c, g, -r * 0.52f, -r * 0.82f, r * 0.52f, -r * 0.82f, r * 0.34f, -r * 0.06f, r * 0.1f, r * 0.1f, r * 0.1f, r * 0.42f, r * 0.46f, r * 0.78f, -r * 0.46f, r * 0.78f, -r * 0.1f, r * 0.42f, -r * 0.1f, r * 0.1f, -r * 0.34f, -r * 0.06f); foreach (int e in new[] { -1, 1 }) Frame(c, e > 0 ? r * 0.36f : -r * 0.8f, -r * 0.7f, r * 0.44f, r * 0.46f, r * 0.2f, g, r * 0.09f); break;
            case 6: using (var dome = new SKPath()) { dome.AddArc(SKRect.Create(-r * 0.46f, -r * 0.42f, r * 0.92f, r * 0.92f), 180, 180); dome.LineTo(r * 0.46f, r * 0.42f); dome.LineTo(-r * 0.46f, r * 0.42f); dome.Close(); using var fill = Atlas.Fill(g); c.DrawPath(dome, fill); } Rect(c, -r * 0.66f, r * 0.48f, r * 1.32f, r * 0.22f, g); foreach (float a in new[] { -150f, -120f, -90f, -60f, -30f }) { float s = MathF.Sin(a * MathF.PI / 180f), k = MathF.Cos(a * MathF.PI / 180f); Line(c, k * r * 0.62f, s * r * 0.62f, k * r * 0.94f, s * r * 0.94f, g, r * 0.09f); } break;
            case 7: P(0.11f, -0.78f, 0.62f, -0.78f, -0.62f, 0.78f, -0.62f, 0.78f, 0.62f); for (int i = -2; i <= 2; i++) P(0.045f, i * 0.26f, -0.58f, i * 0.26f, 0.5f); for (int i = 0; i < 4; i++) P(0.045f, -0.74f, -0.34f + i * 0.27f, 0.74f, -0.34f + i * 0.27f); break;
            case 8: P(0.12f, 0f, -0.86f, 0f, 0.86f); P(0.12f, -0.75f, -0.43f, 0.75f, 0.43f); P(0.12f, -0.75f, 0.43f, 0.75f, -0.43f); foreach (float a in new[] { 0f, 60f, 120f, 180f, 240f, 300f }) { float s = MathF.Sin(a * MathF.PI / 180f), k = MathF.Cos(a * MathF.PI / 180f); Dot(c, s * r * 0.86f, k * r * 0.86f, r * 0.1f, g); } break;
            default: Poly(c, g, -r * 0.8f, -r * 0.5f, r * 0.8f, -r * 0.5f, r * 0.62f, r * 0.72f, -r * 0.62f, r * 0.72f); foreach (float x in new[] { -0.42f, 0f, 0.42f }) Poly(c, C(0xc03040), x * r - r * 0.12f, -r * 0.5f, x * r + r * 0.12f, -r * 0.5f, x * r * 0.8f + r * 0.1f, r * 0.72f, x * r * 0.8f - r * 0.1f, r * 0.72f); foreach (float x in new[] { -0.55f, -0.18f, 0.18f, 0.55f }) Dot(c, x * r, -r * 0.62f, r * 0.24f, g); break;
        }
    }

    /// <summary>The cards, and what is small on the cabinet.</summary>
    static void Teller(Action<string, int, int, Action<SKCanvas, float, float>> add)
    {
        for (int i = 0; i < WebsiteMOTD.CinemaPlan.Tarots; i++) { int k = i; add("tarot " + i, 400, 412, (c, w, h) => Tarot(c, k, w, h)); }
        add("fortune back", 320, 512, (c, w, h) =>
        {
            Rect(c, 0, 0, w, h, C(0xf6ecd0)); c.Save(); c.ClipRect(R(16, 16, w - 32, h - 32)); Down(c, 0, 0, w, h, C(0x3a2c98), C(0x1c1458)); for (int i = -9; i < 22; i++) { Line(c, i * 32, 0, i * 32 + h * 0.62f, h, C(0x8a74e8, 0.5f), 1.6f); Line(c, i * 32 + 8, 0, i * 32 + 8 - h * 0.62f, h, C(0x8a74e8, 0.5f), 1.6f); } for (int y = 0; y < 20; y++) for (int x = 0; x < 11; x++) if ((x + y) % 2 == 0) Star(c, x * 32 + 4, y * 25.8f + 12.9f, 5.2f, C(0xf0c667, 0.8f));
            c.Restore(); Frame(c, 16, 16, w - 32, h - 32, 4, C(0xd8a84a), 4); Oval(c, w / 2, h / 2, 112, 136, C(0xd8a84a)); Oval(c, w / 2, h / 2, 106, 130, C(0x120c38)); Glow(c, w / 2, h / 2, 120, C(0x9a78ff, 0.8f)); Eye(c, w / 2, h / 2 + 8, 62, C(0xffd98a)); Crescent(c, w / 2, h / 2 - 98, 14, C(0xffd98a)); Star(c, w / 2, h / 2 + 98, 15, C(0xffd98a)); Grain(c, w, h, 921, 0.2f);
        });
        add("teller ask", 300, 80, (c, w, h) => { Down(c, 0, 0, w, h, C(0xf2d08a), C(0xb98a3c)); Frame(c, 6, 6, w - 12, h - 12, 7, C(0x4a2c10), 3); Text(c, "ASK THE GOALIE", "Limelight", 26, 25, w - 52, 31, C(0x3a1230)); });
        add("teller fortune", 554, 40, (c, w, h) => { Down(c, 0, 0, w, h, C(0xf2d08a), C(0xb98a3c)); Frame(c, 3, 3, w - 6, h - 6, 3, C(0x4a2c10), 1.8f); Text(c, "YOUR FATE COMES OUT HERE", "Righteous", 26, 9.5f, w - 110, 21, C(0x3a1230)); foreach (float x in new[] { 0f, 20f, 40f }) Poly(c, C(0xb01c2a), w - 72 + x, 10, w - 72 + x + 14, h / 2, w - 72 + x, h - 10); });
    }
}

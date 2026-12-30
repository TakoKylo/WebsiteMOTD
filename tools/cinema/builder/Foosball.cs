using System.Numerics;
using SkiaSharp;
using WebsiteMOTD;

/// <summary>The foosball table on the lobby's left. Its men are the game's own players, which the mod puts on the rods.</summary>
sealed partial class Lobby
{
    /// <summary>The table without rods, ball and beads. Its long side runs along z; blue has the goal at +z.</summary>
    void Foosball(Vector3 at)
    {
        const float ix = CinemaPlan.FoosHalfWide, iz = CinemaPlan.FoosHalfLong, rim = CinemaPlan.FoosRim, hx = ix + rim, end = CinemaPlan.FoosEnd, hz = iz + end, pitch = CinemaPlan.FoosTop - D, top = pitch + CinemaPlan.FoosWall, goal = CinemaPlan.FoosGoal, high = 0.078f, foot = 0.48f, rod = pitch + CinemaPlan.FoosRodUp;
        m.Split = 0.3f; Vector3 A(float x, float y, float z) => at + new Vector3(x, y, z); var green = Rgb(22, 74, 40, 1.2f); var wood = Rgb(112, 62, 34, 1.25f); const Model.Side all = Model.Side.All;
        // The pitch: a print under varnish, with the light and shade of the walls around it
        { var uv = art.Print("foos pitch"); On(art.Sheet("foos pitch"), new(1f, 1f, 1f, 1.35f)); m.Chart = m.NewChart("foos pitch", A(-ix, pitch, -iz), X * (2f * ix), Z * (2f * iz), Y, 55f); m.Picture(A(-ix, pitch, -iz), X * (2f * ix), Z * (2f * iz), uv); m.Chart = null; }
        // The long walls: walnut, inside a board of green, on top a line of brass. Where the rods go through there are brass bushings
        foreach (int e in new[] { -1, 1 })
        {
            On(Mat.Walnut, wood); m.Extrude(A(e * ix, 0f, -hz), A(e * ix, 0f, hz), X * e, Y, V2(0f, foot, 0f, top - 0.006f, 0.002f, top - 0.001f, 0.007f, top, rim - 0.012f, top, rim - 0.003f, top - 0.004f, rim, top - 0.013f, rim, foot));
            On(Mat.Paint, green); m.Box(A(e * (ix - 0.004f), pitch - 0.004f, -iz), A(e * (ix + 0.002f), top - 0.018f, iz), 0.0015f); On(Mat.Brass, Gold); m.Box(A(e * (ix + rim - 0.0125f) - 0.002f, top - 0.001f, -hz + 0.01f), A(e * (ix + rim - 0.0125f) + 0.002f, top + 0.0012f, hz - 0.01f), 0.0005f, all & ~Model.Side.Bottom);
            for (int i = 0; i < 8; i++) { float z = -(i - 3.5f) * iz / 4f; On(Mat.Brass, Gold); m.Lathe(A(e * hx, rod, z), X * e, V2(0.0265f, 0f, 0.0265f, 0.003f, 0.0245f, 0.0055f, 0.017f, 0.0065f, 0.0155f, 0.014f, 0.0135f, 0.0155f, 0.0085f, 0.0155f, 0.0085f, 0.004f, 0f, 0.004f), 22); m.Lathe(A(e * (ix - 0.0035f), rod, z), X * -e, V2(0.019f, 0f, 0.019f, 0.003f, 0.0165f, 0.0045f, 0.0085f, 0.0045f, 0.0085f, 0.001f, 0f, 0.001f), 18); foreach (float a in new[] { 45f, 135f, 225f, 315f }) { float r = a * MathF.PI / 180f; On(Mat.Brass, OldGold); m.Lathe(A(e * (hx + 0.0045f), rod + 0.0215f * MathF.Sin(r), z + 0.0215f * MathF.Cos(r)), X * e, V2(0.0028f, 0f, 0.0022f, 0.0014f, 0f, 0.0018f), 7); } }
            // The bar with the beads, on three little posts, and in the middle of the wall below it the hole the ball comes out of
            On(Mat.Brass, Gold); float bx = e * (ix + rim / 2f), by = pitch + CinemaPlan.FoosBarUp; const float bar = CinemaPlan.FoosBar; m.Rod(A(bx, by, -bar), A(bx, by, bar), 0.0028f, 8); foreach (float z in new[] { -bar - 0.006f, bar + 0.006f }) Turned(A(bx, top - 0.001f, z), Y, 1f, 16, 0.013f, 0f, 0.013f, 0.002f, 0.0065f, 0.005f, 0.005f, 0.012f, 0.005f, 0.021f, 0.0085f, 0.0225f, 0.0085f, 0.0275f, 0.006f, 0.0315f, 0f, 0.0335f); m.Box(A(bx - 0.007f, top - 0.001f, -0.0055f), A(bx + 0.007f, by + 0.009f, 0.0055f), 0.002f);
            Turned(A(e * (ix - 0.0035f), pitch + 0.045f, 0f), X * -e, 1f, 24, 0.0345f, 0f, 0.0345f, 0.002f, 0.031f, 0.0035f, 0.0275f, 0.002f, 0.0275f, 0f); On(Mat.Paint, Rgb(5, 5, 6, 0.4f)); Turned(A(e * (ix - 0.0045f), pitch + 0.045f, 0f), X * -e, 1f, 24, 0.028f, 0f, 0f, 0.0003f);
            Turned(A(e * (ix + rim / 2f), top - 0.001f, 0.31f * -e), Y, 1f, 22, 0f, 0.0009f, 0.0185f, 0.0009f);
            On(Mat.Brass, Gold); Turned(A(e * (ix + rim / 2f), top - 0.001f, 0.31f * -e), Y, 1f, 24, 0.0245f, 0f, 0.0245f, 0.002f, 0.022f, 0.0035f, 0.0185f, 0.002f, 0.0185f, 0.0005f);
            // Outside: its name in a sunk panel between brass lines
            var side = new Spot(A(e * hx, 0f, 0f), X * e); Print(side, "foos side", 0f, 0.665f, 0.0014f, 0.262f, 0f, 1.31f); On(Mat.Brass, Gold); foreach (var (a, b, c, d) in new[] { (-0.665f, 0.528f, 0.665f, 0.534f), (-0.665f, 0.796f, 0.665f, 0.802f), (-0.665f, 0.528f, -0.659f, 0.802f), (0.659f, 0.528f, 0.665f, 0.802f) }) Box(side, a, b, -0.002f, c, d, 0.004f, 0.0014f);
        }
        // The ends: a wall with a goal in it, posts and bar in red, behind them the dark, and a net
        foreach (int f in new[] { -1, 1 })
        {
            var g = new Spot(A(0f, pitch, f * iz), Z * -f); float up = top - pitch; On(Mat.Walnut, wood); foreach (int e in new[] { -1, 1 }) Box(g, MathF.Min(e * goal, e * ix), -0.02f, -end, MathF.Max(e * goal, e * ix), up, 0f, 0f, all & ~Model.Side.Back); Box(g, -goal, high, -end, goal, up, 0f, 0f, all & ~Model.Side.Back);
            On(Mat.Paint, green); foreach (int e in new[] { -1, 1 }) Box(g, MathF.Min(e * (goal + 0.008f), e * (ix - 0.004f)), -0.004f, -0.002f, MathF.Max(e * (goal + 0.008f), e * (ix - 0.004f)), up - 0.018f, 0.004f, 0.0015f); Box(g, -goal - 0.008f, high + 0.008f, -0.002f, goal + 0.008f, up - 0.018f, 0.004f, 0.0015f);
            On(Mat.Paint, Rgb(7, 7, 8, 0.4f)); m.Split = 0f; m.Flat(g.P(-goal, 0f, 0f), g.P(goal, 0f, 0f), g.P(goal, -0.03f, -end + 0.012f), g.P(-goal, -0.03f, -end + 0.012f), g.Y); m.Flat(g.P(-goal, -0.03f, -end + 0.012f), g.P(goal, -0.03f, -end + 0.012f), g.P(goal, high, -end + 0.012f), g.P(-goal, high, -end + 0.012f), g.Z); m.Flat(g.P(-goal, high, -end + 0.012f), g.P(goal, high, -end + 0.012f), g.P(goal, high, 0f), g.P(-goal, high, 0f), -g.Y); foreach (int e in new[] { -1, 1 }) m.Flat(g.P(e * (goal - 0.001f), -0.03f, -end), g.P(e * (goal - 0.001f), -0.03f, 0f), g.P(e * (goal - 0.001f), high, 0f), g.P(e * (goal - 0.001f), high, -end), g.X * -e);
            On(Mat.Paint, Rgb(206, 200, 188, 0.6f)); void Cord(float x0, float y0, float z0, float x1, float y1, float z1) => m.BothSides(() => m.Beam(g.P(x0, y0, z0), g.P(x1, y1, z1), 0.0016f, 0.0008f, 0f, false)); for (int i = 0; i <= 12; i++) { float x = -goal + 2f * goal * i / 12f; Cord(x, high, -0.012f, x, 0.024f, -0.062f); } for (int i = 1; i < 4; i++) { float t = i / 4f, y = high + (0.024f - high) * t, z = -0.012f - 0.05f * t; Cord(-goal, y, z, goal, y, z); }
            m.Split = 0.3f; On(Mat.Paint, Rgb(204, 24, 30, 1.6f)); m.Tube([g.P(-goal - 0.004f, 0f, 0.003f), g.P(-goal - 0.004f, high + 0.004f, 0.003f), g.P(goal + 0.004f, high + 0.004f, 0.003f), g.P(goal + 0.004f, 0f, 0.003f)], 0.0055f, 10);
            On(Mat.Brass, Gold); Box(g, -ix, up - 0.001f, -end + 0.0105f, ix, up + 0.0012f, -end + 0.0145f, 0.0005f, all & ~Model.Side.Bottom);
            // Outside: walnut with a raised field, in whose middle the balls come back
            var o = new Spot(A(0f, 0f, f * hz), Z * f); On(Mat.Walnut, wood); m.Panel("foos end", o.P(-hx, foot, 0f), o.X * (2f * hx), Y * (top - foot), 22f); On(Mat.Walnut, Rgb(134, 78, 44, 1.2f)); Box(o, -0.4f, 0.535f, 0f, -0.115f, 0.85f, 0.008f, 0.005f, all & ~Model.Side.Back); Box(o, 0.115f, 0.535f, 0f, 0.4f, 0.85f, 0.008f, 0.005f, all & ~Model.Side.Back);
            On(Mat.Brass, Gold); Box(o, -0.095f, 0.555f, 0f, 0.095f, 0.755f, 0.006f, 0.003f, all & ~Model.Side.Back); On(Mat.Paint, Rgb(6, 6, 7, 0.4f)); Box(o, -0.075f, 0.625f, 0.004f, 0.075f, 0.735f, 0.0068f); On(Mat.Brass, Gold); m.Split = 0f; m.BothSides(() => m.Sheet(16, 6, (u, v) => { float a = MathF.PI * u; return o.P(MathF.Cos(a) * 0.08f, 0.63f - 0.035f * MathF.Sin(v * MathF.PI / 2f) * MathF.Sin(a) + 0.022f * (1f - v), 0.006f + MathF.Sin(a) * 0.07f * MathF.Cos(v * MathF.PI / 2f * 0.85f)); }, new(1f, 0.5f), false, default, true)); m.Tube(Enumerable.Range(0, 17).Select(i => { float a = MathF.PI * i / 16f; return o.P(MathF.Cos(a) * 0.08f, 0.652f, 0.006f + MathF.Sin(a) * 0.07f); }).ToArray(), 0.0032f, 7, false, true); m.Split = 0.3f;
            if (f < 0) { On(Mat.Paint, Rgb(244, 240, 228, 1.5f)); foreach (var (x, y, z) in new[] { (-0.036f, 0.633f, 0.036f), (0.011f, 0.634f, 0.037f), (0.043f, 0.643f, 0.028f) }) Ball(o, x, y, z, CinemaPlan.FoosBall, 18, 12); }
            Print(o, "foos plate", 0f, 0.8f, 0.0012f, 0.046f);
            for (int k = 0; k < 4; k++) { On(Mat.Brass, OldGold); Faced(o, k % 2 == 0 ? -0.0875f : 0.0875f, k < 2 ? 0.5625f : 0.7475f, 0.006f, 7, 0.0035f, 0f, 0.0028f, 0.0016f, 0f, 0.002f); }
        }
        // Corners of brass, the floor of the case, and legs with a turned foot
        foreach (int e in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 })
        {
            On(Mat.Brass, Gold); m.Box(A(MathF.Min(e * (hx + 0.003f), e * (hx - 0.052f)), top - 0.05f, MathF.Min(f * (hz + 0.003f), f * (hz - 0.052f))), A(MathF.Max(e * (hx + 0.003f), e * (hx - 0.052f)), top + 0.0025f, MathF.Max(f * (hz + 0.003f), f * (hz - 0.052f))), 0.004f); m.Box(A(MathF.Min(e * (hx + 0.003f), e * (hx - 0.052f)), foot - 0.002f, MathF.Min(f * (hz + 0.003f), f * (hz - 0.052f))), A(MathF.Max(e * (hx + 0.003f), e * (hx - 0.052f)), foot + 0.04f, MathF.Max(f * (hz + 0.003f), f * (hz - 0.052f))), 0.004f);
            var from = A(e * (hx - 0.075f), foot + 0.01f, f * (hz - 0.085f)); var to = A(e * (hx - 0.045f), 0.085f, f * (hz - 0.05f)); On(Mat.Walnut, wood); var down = Vector3.Normalize(to - from); float l = (to - from).Length(); Turned(from, down, 1f, 22, 0.062f, 0f, 0.062f, 0.035f, 0.044f, 0.05f, 0.05f, 0.075f, 0.058f, 0.12f, 0.05f, 0.18f, 0.03f, l - 0.03f, 0.03f, l); On(Mat.Brass, Gold); foreach (float y in new[] { 0.05f, l - 0.035f }) { float r = y < 0.1f ? 0.046f : 0.0305f; Turned(from + down * (y - 0.006f), down, 1f, 22, r, 0f, r + 0.006f, 0.003f, r + 0.006f, 0.011f, r, 0.014f); } Turned(A(e * (hx - 0.045f), 0f, f * (hz - 0.05f)), Y, 1f, 24, 0f, 0f, 0.046f, 0f, 0.046f, 0.009f, 0.038f, 0.018f, 0.018f, 0.026f, 0.018f, 0.05f, 0.032f, 0.056f, 0.034f, 0.088f, 0.028f, 0.094f);
        }
        On(Mat.Paint, Rgb(40, 24, 16, 0.5f)); m.Box(A(-hx + 0.004f, foot, -hz + 0.004f), A(hx - 0.004f, foot + 0.01f, hz - 0.004f), 0f, Model.Side.Bottom);
        // Somebody has left their drink on the end of it, in the ring that is there for that
        foreach (int f in new[] { -1, 1 }) { On(Mat.Brass, Gold); Torus(A(f * 0.31f, top + 0.0015f, f * (iz + end / 2f + 0.002f)), Y, 0.0405f, 0.0028f, 26, 7); On(Mat.Paint, Rgb(20, 12, 8, 0.6f)); Turned(A(f * 0.31f, top - 0.001f, f * (iz + end / 2f + 0.002f)), Y, 1f, 24, 0.039f, 0.0016f, 0f, 0.0017f); } Drink(new Spot(A(0.31f, top + 0.001f, iz + end / 2f + 0.002f), new Vector3(0.6f, 0f, 1f)), 0.041f, 0.15f, true, 30); m.Split = 1.4f;
        TableLamp(at + Y * 2.62f, 0.44f);
        // A carpet under it all
        const float cx = 2.05f, cz = 1.75f; m.Split = 1.4f; On(Mat.Carpet, Vector4.One); m.Chart = m.NewChart("foos carpet", A(-cx, 0.012f, -cz), X * (2f * cx), Z * (2f * cz), Y, 18f); m.Flat(A(-cx, 0.012f, -cz), A(cx, 0.012f, -cz), A(cx, 0.012f, cz), A(-cx, 0.012f, cz), Y); m.Chart = null; On(Mat.Velvet, Rgb(196, 146, 62)); foreach (var (x0, z0, x1, z1) in new[] { (-cx - 0.03f, -cz - 0.03f, cx + 0.03f, -cz), (-cx - 0.03f, cz, cx + 0.03f, cz + 0.03f), (-cx - 0.03f, -cz, -cx, cz), (cx, -cz, cx + 0.03f, cz) }) m.Box(A(x0, 0f, z0), A(x1, 0.014f, z1), 0.004f, all & ~Model.Side.Bottom);
    }

    /// <summary>As over a billiard table: two shades of green enamel on a brass rail that hangs from the ceiling. at: the middle of the rail.</summary>
    void TableLamp(Vector3 at, float half)
    {
        m.Split = 0.5f; On(Mat.Brass, Gold); m.Rod(at - Z * (half + 0.16f), at + Z * (half + 0.16f), 0.013f, 12, true); foreach (int e in new[] { -1, 1 }) { m.Ball(at + Z * (e * (half + 0.17f)), 0.024f, 14, 10); var hang = at + Z * (e * half * 0.6f); m.Rod(hang, new(hang.X, Side, hang.Z), 0.0065f, 8); Torus(hang, Z, 0.02f, 0.006f, 16, 7); Turned(new Vector3(hang.X, Side, hang.Z), -Y, 1f, 24, 0.075f, 0f, 0.075f, 0.008f, 0.05f, 0.028f, 0.014f, 0.036f, 0.0065f, 0.05f); }
        foreach (int e in new[] { -1, 1 })
        {
            var c = at + Z * (e * half) - Y * 0.05f; On(Mat.Brass, Gold); Turned(c + Y * 0.05f, -Y, 1f, 20, 0.02f, -0.015f, 0.024f, 0.01f, 0.03f, 0.03f, 0.05f, 0.042f, 0.054f, 0.055f, 0.05f, 0.06f); float[] shade = [0.048f, 0.0f, 0.07f, 0.012f, 0.13f, 0.055f, 0.185f, 0.112f, 0.215f, 0.17f, 0.222f, 0.2f]; On(Mat.Paint, Rgb(12, 84, 44, 1.75f)); Turned(c, -Y, 1f, 40, shade); m.Split = 0f; m.Shining(Rgb(255, 232, 190), 0.95f); var inner = V2(shade).Select(p => new Vector2(p.X - 0.0035f, p.Y + 0.004f)).Reverse().ToArray(); m.Lathe(c, -Y, inner, 40); m.Split = 0.5f; On(Mat.Brass, Gold); Torus(c - Y * 0.2f, Y, 0.221f, 0.004f, 44, 7);
            m.Shining(Rgb(255, 226, 176), 2.4f); m.Ball(c - Y * 0.1f, 0.052f, 18, 12); m.Halo(c - Y * 0.16f, 0.55f, WarmGlow, 0.24f); lamps.Add(Lamp.Disc(zone, c - Y * 0.2f, -Y, 0.19f, L(Rgb(255, 226, 180), 24f)));
        }
        m.Split = 1.4f;
    }
}

sealed partial class LooseThings
{
    /// <summary>What moves on the foosball table. A rod lies along x with its handle at +x, its men look to z; their feet are here, and the rest of them comes from the game.</summary>
    void Foosball()
    {
        const float hx = CinemaPlan.FoosHalfWide + CinemaPlan.FoosRim; Vector4 blue = Rgb(26, 108, 176, 1.7f), red = Rgb(206, 28, 34, 1.7f);
        for (int i = 0; i < 8; i++)
        {
            int k = i; Thing("foos rod " + i, s =>
            {
                var o = s.O; int men = WebsiteMOTD.Arcade.FoosTable.MenOn(k); var team = WebsiteMOTD.Arcade.FoosTable.SideOf(k) == 0 ? blue : red; float range = WebsiteMOTD.Arcade.FoosTable.Range(k), grip = hx + range + 0.024f, last = 0f;
                On(Mat.Brass, Chrome); m.Rod(o - X * (hx + range + 0.018f), o + X * (grip + 0.02f), 0.0062f, 14); On(Mat.Paint, Rubber); Turned(o - X * (hx + range + 0.012f), -X, 1f, 14, 0.0064f, 0f, 0.0095f, 0.001f, 0.0095f, 0.013f, 0.006f, 0.017f, 0f, 0.018f);
                // The handle: a collar, turned walnut, and an end in the colour of the team
                On(Mat.Brass, Gold); Turned(o + X * grip, X, 1f, 18, 0.0065f, -0.008f, 0.0125f, -0.006f, 0.0135f, 0.004f, 0.012f, 0.006f); On(Mat.Walnut, Rgb(74, 40, 24, 1.3f)); Turned(o + X * grip, X, 1f, 20, 0.0125f, 0.004f, 0.0155f, 0.012f, 0.0172f, 0.034f, 0.0168f, 0.062f, 0.0152f, 0.088f, 0.0158f, 0.104f, 0.0165f, 0.112f); On(Mat.Paint, team); Turned(o + X * grip, X, 1f, 20, 0.0166f, 0.112f, 0.0172f, 0.114f, 0.0172f, 0.122f, 0.0135f, 0.1275f, 0f, 0.1285f);
                for (int man = 0; man < men; man++)
                {
                    float x = WebsiteMOTD.Arcade.FoosTable.ManY(k, man), w = WebsiteMOTD.Arcade.FoosTable.FootWide(k) + 0.0085f, t = 0.0095f; last = MathF.Max(last, MathF.Abs(x)); const float leg = CinemaPlan.FoosLeg; On(Mat.Paint, team);
                    // From the rod down a peg that gets wider to the foot, whose front and back are a little hollow
                    m.Sheet(20, 9, (u, v) => { float a = u * MathF.Tau, q = v < 0.5f ? 0f : (v - 0.5f) * 2f, y = -leg + (leg + 0.006f) * v, up = -y, wide = up > 0.058f ? w : float.Lerp(0.0115f, w, Math.Clamp((up - 0.03f) / 0.028f, 0f, 1f)), thick = up > 0.058f ? t * (0.82f + 0.18f * MathF.Pow((up - 0.058f) / 0.042f, 2f)) : 0.0078f; float c = MathF.Cos(a), d = MathF.Sin(a), p = 0.42f; return o + new Vector3(x + MathF.Sign(c) * MathF.Pow(MathF.Abs(c), p) * wide, y, MathF.Sign(d) * MathF.Pow(MathF.Abs(d), p) * thick); }, new(0.2f, 0.1f), false, default, true);
                    m.Sheet(20, 2, (u, v) => { float a = u * MathF.Tau, c = MathF.Cos(a), d = MathF.Sin(a), p = 0.42f; return o + new Vector3(x + MathF.Sign(c) * MathF.Pow(MathF.Abs(c), p) * w * v, -leg, MathF.Sign(d) * MathF.Pow(MathF.Abs(d), p) * t * v); }, new(0.1f, 0.1f), false, -Y);
                    On(Mat.Brass, Chrome); m.Lathe(o + new Vector3(x, 0f, 0.0078f), Z, V2(0.0034f, 0f, 0.003f, 0.0012f, 0f, 0.0015f), 8);
                }
                // Rubber between the men and the wall
                On(Mat.Paint, Rubber); foreach (int e in new[] { -1, 1 }) Turned(o + X * (e * (last + 0.0385f)), X * -e, 1f, 16, 0.0064f, 0f, 0.0125f, 0f, 0.0135f, 0.003f, 0.012f, 0.012f, 0.0064f, 0.0135f);
            });
        }
        // Three bands, so that one sees it roll
        Thing("foos ball", s => { const float r = CinemaPlan.FoosBall; void Band(float a0, float a1, Vector4 tint) { On(Mat.Paint, tint); var line = new float[14]; for (int i = 0; i < 7; i++) { float a = (a0 + (a1 - a0) * i / 6f) * MathF.PI / 180f; line[2 * i] = r * MathF.Cos(a); line[2 * i + 1] = r * MathF.Sin(a); } Turned(s, 0f, 0f, 0f, 30, line); } Band(-90f, -14f, Rgb(246, 242, 232, 1.55f)); Band(-14f, 14f, Rgb(236, 122, 28, 1.55f)); Band(14f, 90f, Rgb(246, 242, 232, 1.55f)); });
        for (int i = 0; i < 2; i++) { var tint = i == 0 ? blue : red; Thing("foos bead " + i, s => { const float r = CinemaPlan.FoosBead; On(Mat.Paint, tint); m.Lathe(s.O - Z * r, Z, V2(0.0034f, 0f, r * 0.62f, 0.0006f, r * 0.92f, r * 0.42f, r, r, r * 0.92f, r * 1.58f, r * 0.62f, 2f * r - 0.0006f, 0.0034f, 2f * r), 20); }); }
    }
}

sealed partial class Art
{
    /// <summary>What is printed on the foosball table.</summary>
    static void Foosball(Action<string, int, int, Action<SKCanvas, float, float>> add)
    {
        // The whole pitch, 0.86 by 1.5 m, its ends at top and bottom
        add("foos pitch", 860, 1500, (c, w, h) =>
        {
            const int bands = 12; for (int i = 0; i < bands; i++) Rect(c, 0, h * i / bands, w, h / bands + 1, i % 2 == 0 ? C(0x2c7a34) : C(0x24692c)); var white = C(0xf2f4ea, 0.93f); const float pen = 7f, edge = 26f;
            Frame(c, edge, edge, w - 2 * edge, h - 2 * edge, 2, white, pen); Line(c, edge, h / 2, w - edge, h / 2, white, pen); using (var p = Atlas.Line(white, pen)) { c.DrawCircle(w / 2, h / 2, 128, p); foreach (int e in new[] { 0, 1 }) { float y = e == 0 ? edge : h - edge, d = e == 0 ? 1f : -1f; c.DrawRect(R(w / 2 - 255, MathF.Min(y, y + d * 212), 510, 212), p); c.DrawRect(R(w / 2 - 165, MathF.Min(y, y + d * 82), 330, 82), p); c.Save(); c.ClipRect(R(0, e == 0 ? y + 212 : 0, w, e == 0 ? h : y - 212)); c.DrawCircle(w / 2, y + d * 150, 118, p); c.Restore(); foreach (int s in new[] { -1, 1 }) { c.Save(); c.ClipRect(R(edge, edge, w - 2 * edge, h - 2 * edge)); c.DrawCircle(w / 2 + s * (w / 2 - edge), y, 30, p); c.Restore(); } Dot(c, w / 2, y + d * 150, 8, white); } }
            // In its middle the puck of the house, with a crown
            Dot(c, w / 2, h / 2, 96, C(0x1d5a26)); c.Save(); c.RotateDegrees(90, w / 2, h / 2); Puck(c, w / 2, h / 2 + 18, 62, C(0x0c0d0f), C(0x23272b)); Poly(c, C(0xe8b848), w / 2 - 40, h / 2 - 10, w / 2 - 50, h / 2 - 58, w / 2 - 24, h / 2 - 34, w / 2, h / 2 - 68, w / 2 + 24, h / 2 - 34, w / 2 + 50, h / 2 - 58, w / 2 + 40, h / 2 - 10); foreach (float x in new[] { -50f, 0f, 50f }) Dot(c, w / 2 + x, h / 2 - (x == 0f ? 70 : 60), 6, C(0xffe08a)); c.Restore();
            // Where the men's feet go to and fro the varnish has gone dull
            for (int i = 0; i < 8; i++) { float y = h / 2 + (i - 3.5f) * h / 8f; for (int k = 0; k < 90; k++) { float x = 40 + (w - 80) * Model.Random(k + i * 90, 401), l = 14 + 40 * Model.Random(k + i * 90, 402), o = (Model.Random(k + i * 90, 403) - 0.5f) * 62; Line(c, x, y + o, x + (Model.Random(k + i * 90, 404) - 0.5f) * 10, y + o + l * (Model.Random(k + i * 90, 405) - 0.5f), C(0xe6ecd8, 0.05f + 0.07f * Model.Random(k + i * 90, 406)), 1.4f); } }
            Atlas.Grain(c, w, h, 411, 0.05f, 0.35f);
        });
        add("foos side", 1310, 262, (c, w, h) =>
        {
            Down(c, 0, 0, w, h, C(0x0d4a2c), C(0x07301d)); Rays(c, w / 2, h * 0.52f, 900, 40, C(0x12593a, 0.75f)); Deco(c, 12, 12, w - 24, h - 24, C(0xe8b858), 0.9f); Thick(c, "THE PEG LEAGUE", "Limelight", w * 0.2f, h * 0.2f, w * 0.6f, h * 0.4f, C(0xffe2a0), C(0x7a1a1c), 6, 7, 5, C(0x1c0c08)); Text(c, "TABLE FOOTBALL  \u2022  FIRST TO FIVE", "Righteous", w * 0.29f, h * 0.7f, w * 0.42f, h * 0.13f, C(0xf6ecd0));
            foreach (int s in new[] { -1, 1 }) Football(c, w / 2 + s * w * 0.4f, h * 0.5f, 64);
            Grain(c, w, h, 421, 0.2f);
        });
        // A ball: a black patch in the middle, seams from its corners to five more that go round the edge
        void Football(SKCanvas c, float x, float y, float r)
        {
            var ink = C(0x1a1a1e); Oval(c, x + r * 0.08f, y + r * 0.12f, r * 1.02f, r * 1.02f, C(0x02140a, 0.6f)); Dot(c, x, y, r, C(0xf4f0e4)); c.Save(); using var round = new SKPath(); round.AddCircle(x, y, r); c.ClipPath(round, antialias: true);
            for (int i = 0; i < 5; i++) { float a = MathF.Tau * i / 5f - MathF.PI / 2f, b = a + MathF.PI / 5f; Line(c, x + r * 0.33f * MathF.Cos(a), y + r * 0.33f * MathF.Sin(a), x + r * 0.66f * MathF.Cos(a), y + r * 0.66f * MathF.Sin(a), ink, r * 0.05f); Poly(c, ink, [.. Enumerable.Range(0, 5).SelectMany(k => { float g = a + MathF.PI + MathF.Tau * k / 5f, px = r * 0.93f + r * 0.27f * MathF.Cos(g - a), py = r * 0.33f * MathF.Sin(g - a); return new[] { x + px * MathF.Cos(a) - py * MathF.Sin(a), y + px * MathF.Sin(a) + py * MathF.Cos(a) }; })]);
                Line(c, x + r * 0.84f * MathF.Cos(a) - r * 0.31f * MathF.Sin(a), y + r * 0.84f * MathF.Sin(a) + r * 0.31f * MathF.Cos(a), x + r * 0.84f * MathF.Cos(a + MathF.Tau / 5f) + r * 0.31f * MathF.Sin(a + MathF.Tau / 5f), y + r * 0.84f * MathF.Sin(a + MathF.Tau / 5f) - r * 0.31f * MathF.Cos(a + MathF.Tau / 5f), ink, r * 0.05f); _ = b; }
            Poly(c, ink, [.. Enumerable.Range(0, 5).SelectMany(k => { float g = MathF.Tau * k / 5f - MathF.PI / 2f; return new[] { x + r * 0.35f * MathF.Cos(g), y + r * 0.35f * MathF.Sin(g) }; })]); Glow(c, x - r * 0.35f, y - r * 0.4f, r * 0.7f, C(0xffffff, 0.5f)); c.Restore(); Frame(c, x - r, y - r, 2 * r, 2 * r, r, ink, r * 0.045f);
        }
        add("foos plate", 420, 97, (c, w, h) => { Down(c, 0, 0, w, h, C(0xe2b866), C(0xb98638)); Frame(c, 6, 6, w - 12, h - 12, 8, C(0x5a3a10), 3); Text(c, "NO SPINNING", "Graduate", 44, 27, w - 88, h - 54, C(0x3a2408)); foreach (float x in new[] { 22f, w - 22f }) { Dot(c, x, h / 2, 7, C(0x8a621f)); Line(c, x - 5, h / 2 - 3, x + 5, h / 2 + 3, C(0x3a2408), 2); } });
    }
}

using System.Numerics;
using WebsiteMOTD;

/// <summary>The way up, behind the lobby's back wall on the left: two flights of stairs, and the lounge over the way into the hall, from where one gets onto the balcony.</summary>
sealed partial class Lobby
{
    const float StairL = CinemaPlan.StairLeft, StairR = CinemaPlan.StairRight, StairM = CinemaPlan.StairMiddle, DoorH = CinemaPlan.StairDoorHeight;
    const float WellL = CinemaPlan.WellLeft, WellR = CinemaPlan.WellRight, WellF = CinemaPlan.WellFrom, WellB = CinemaPlan.WellTo, Up = CinemaPlan.Upstairs, Roof = CinemaPlan.WellTop, Land = CinemaPlan.LandingY;
    const float Climb = CinemaPlan.StepUp / CinemaPlan.StepIn, Grip = 0.92f;
    static readonly Vector4 StairSilk = Rgb(146, 30, 42), LoungeSilk = Rgb(18, 82, 118), StairStone = Rgb(232, 214, 184);

    /// <summary>The line over the edges of the steps: of the first flight along z, of the second one along x.</summary>
    static float First(float z) => Math.Clamp(D + CinemaPlan.StepUp + (z - CinemaPlan.StairFrom) * Climb, D, Land);
    static float Second(float x) => Math.Clamp(Land + CinemaPlan.StepUp + (x - CinemaPlan.SecondFrom) * Climb, Land, Up);

    void Upstairs()
    {
        StairDoor(); FirstSteps();
        // The two flights and the landing between them: a carpet that turns with them, stone beside it
        const float carpet = 1.13f, side = 0.22f; float left = StairM - carpet, right = StairM + carpet; var red = Vector4.One;
        Flight("first flight", new(WellL, D, CinemaPlan.StairFrom), Z, X, StairR - WellL, CinemaPlan.FirstSteps, left - WellL, right - WellL);
        Flight("second flight", new(CinemaPlan.SecondFrom, Land, WellB), X, -Z, WellB - CinemaPlan.LandingFrom, CinemaPlan.SecondSteps, side, WellB - CinemaPlan.LandingFrom - side);
        {
            float z0 = CinemaPlan.LandingFrom, z1 = WellB, x1 = CinemaPlan.SecondFrom; var chart = m.NewChart("landing", new(WellL, Land, z0), X * (x1 - WellL), Z * (z1 - z0), Y, 16f);
            void Rect(Mat mat, Vector4 tint, float a, float b, float c, float d) { On(mat, tint); m.Chart = chart; m.Flat(new(a, Land, b), new(c, Land, b), new(c, Land, d), new(a, Land, d), Y); m.Chart = null; }
            Rect(Mat.Marble, StairStone, WellL, z0, left, z1); Rect(Mat.Marble, StairStone, left, z1 - side, x1, z1); Rect(Mat.Marble, StairStone, right, z0, x1, z0 + side); Rect(Mat.Carpet, red, left, z0, right, z0 + side); Rect(Mat.Carpet, red, left, z0 + side, x1, z1 - side);
            On(Mat.Brass, Gold); Inlay(new(left, z0), new(left, z1 - side), Land, 0.02f); Inlay(new(left, z1 - side), new(x1, z1 - side), Land, 0.02f); Inlay(new(right, z0), new(right, z0 + side), Land, 0.02f); Inlay(new(right, z0 + side), new(x1, z0 + side), Land, 0.02f);
        }
        StairWalls(); Handrails();
        Balustrade(new(StairR + 0.07f, Up, WellF), new(StairR + 0.07f, Up, CinemaPlan.LandingFrom - 0.07f), 4); Balustrade(new(StairR + 0.07f, Up, CinemaPlan.LandingFrom - 0.07f), new(CinemaPlan.SecondTo, Up, CinemaPlan.LandingFrom - 0.07f), 4);
        Newel(new(StairR + 0.07f, Up - 0.17f, CinemaPlan.LandingFrom - 0.07f), 0.2f, 1.25f, 0.12f); Newel(new(CinemaPlan.SecondTo - 0.09f, Up - 0.17f, CinemaPlan.LandingFrom - 0.07f), 0.2f, 1.25f, 0.12f);
        Cascade(new(StairM, Roof + 0.3f, -4.35f)); Lounge(); BalconyWindow(-1); BalconyWindow(1); UpperCeiling(); Closed();
    }

    // ---- stairs ----

    /// <summary>A flight of stairs in one piece of the light map that goes up over all of it. foot: the corner its first step begins at; ahead, across: its ways; from, to: where on it the carpet lies.</summary>
    void Flight(string name, Vector3 foot, Vector3 ahead, Vector3 across, float width, int count, float from, float to)
    {
        const float deep = CinemaPlan.StepIn, up = CinemaPlan.StepUp;
        // One step from the side, by how far ahead and how far up, with the ways it faces at both ends of each piece. The edge stands out a little and is round
        (Vector2 a, Vector2 b, Vector2 na, Vector2 nb)[] step = [(new(0f, 0f), new(-0.022f, up - 0.034f), new(-1f, -0.12f), new(-1f, -0.12f)), (new(-0.022f, up - 0.034f), new(-0.018f, up - 0.01f), new(-1f, 0f), new(-0.75f, 0.66f)), (new(-0.018f, up - 0.01f), new(-0.001f, up), new(-0.75f, 0.66f), new(0f, 1f)), (new(-0.001f, up), new(deep, up), new(0f, 1f), new(0f, 1f))];
        var gone = new float[step.Length + 1]; for (int k = 0; k < step.Length; k++) gone[k + 1] = gone[k] + (step[k].b - step[k].a).Length(); float one = gone[^1], all = one * count;
        Vector3 P(float x, int i, Vector2 p) => foot + across * x + ahead * (i * deep + p.X) + Y * (i * up + p.Y); Vector3 N(Vector2 n) => Vector3.Normalize(ahead * n.X + Y * n.Y);
        var chart = m.NewBent(name, width, all, 24f, (u, v) => { float at = Math.Clamp(v * all, 0f, all - 1e-3f); int i = (int)(at / one), k = 0; at -= i * one; while (k < step.Length - 1 && at > gone[k + 1]) k++; var s = step[k]; float t = Math.Clamp((at - gone[k]) / (gone[k + 1] - gone[k]), 0f, 1f); return (P(u * width, i, Vector2.Lerp(s.a, s.b, t)), N(Vector2.Lerp(s.na, s.nb, t))); });
        foreach (var (a, b, mat, tint) in new[] { (0f, from, Mat.Marble, StairStone), (from, to, Mat.Carpet, Vector4.One), (to, width, Mat.Marble, StairStone) })
        {
            On(mat, tint); m.Chart = chart; float tile = 1f / Model.Tile[mat];
            for (int i = 0; i < count; i++) for (int k = 0; k < step.Length; k++) { var s = step[k]; float g0 = i * one + gone[k], g1 = i * one + gone[k + 1]; Model.Corner C(float x, Vector2 p, Vector2 n, float g) => new(P(x, i, p), N(n), new(x * tile, g * tile), new(x / width, g / all)); m.Quad(C(a, s.a, s.na, g0), C(b, s.a, s.na, g0), C(b, s.b, s.nb, g1), C(a, s.b, s.nb, g1), N(s.na + s.nb)); }
            m.Chart = null;
        }
        // Rods hold the carpet at the back of every step
        On(Mat.Brass, Gold); for (int i = 0; i < count; i++) { var o = new Vector2(-0.011f, 0.01f); m.Rod(P(from - 0.05f, i, o), P(to + 0.05f, i, o), 0.0085f, 6); foreach (float x in new[] { from - 0.055f, to + 0.055f }) m.Ball(P(x, i, o), 0.017f, 8, 5); }
        On(Mat.Brass, OldGold); foreach (float x in new[] { from, to }) for (int i = 0; i < count; i++) m.Oriented(P(x, i, new(deep / 2f, up + 0.0015f)), ahead, Y, across, new(deep / 2f - 0.002f, 0.0015f, 0.006f), 0f, Model.Side.Top);
    }

    /// <summary>A board on a wall: its lower edge from a to b, upright at both ends, so high and so thick.</summary>
    void Board(Vector3 a, Vector3 b, float h, float d, Vector3 n)
    {
        var o = n * d; var u = Y * h; var along = Vector3.Normalize(b - a); var up = Vector3.Normalize(Vector3.Cross(n, along)); if (up.Y < 0f) up = -up;
        m.Flat(a + o, b + o, b + o + u, a + o + u, n); m.Flat(a + u, b + u, b + u + o, a + u + o, up); m.Flat(a, b, b + o, a + o, -up); m.Flat(a, a + o, a + o + u, a + u, -along); m.Flat(b, b + o, b + o + u, b + u, along);
    }

    /// <summary>A wall along stairs: walnut that goes up with the steps, silk from there to the top. From left to right as you look at it. steps: how high they are so far along it; bends: where that line changes; lines: with a crown at the top.</summary>
    void Climbing(string name, Vector3 from, Vector3 to, Func<float, float> steps, float[] bends, float top, Vector4 silk, bool crown)
    {
        var r = Vector3.Normalize(to - from); var n = Vector3.Normalize(Vector3.Cross(Y, r)); float w = (to - from).Length(), low = bends.Min(steps) - 0.35f; const float dado = 1.08f; from.Y = 0f; Vector3 At(float x, float y, float d = 0f) => from + r * x + Y * y + n * d;
        var cuts = new List<float> { bends[0] }; for (int i = 0; i + 1 < bends.Length; i++) { float a = bends[i], b = bends[i + 1], ya = steps(a) + dado, yb = steps(b) + dado; if (ya > top != yb > top) cuts.Add(a + (b - a) * (top - ya) / (yb - ya)); cuts.Add(b); }
        var chart = m.NewChart(name, At(0f, low), r * w, Y * (top - low), n, 13f);
        for (int i = 0; i + 1 < cuts.Count; i++)
        {
            float a = cuts[i], b = cuts[i + 1], ya = steps(a), yb = steps(b), da = MathF.Min(ya + dado, top), db = MathF.Min(yb + dado, top); if (b - a < 0.01f) continue; bool under = da >= top - 0.001f && db >= top - 0.001f;
            On(Mat.Walnut, Walnut); m.Chart = chart; m.Flat(At(a, ya - 0.3f), At(b, yb - 0.3f), At(b, db), At(a, da), n); if (!under) { On(Mat.Damask, silk); m.Chart = chart; m.Flat(At(a, da), At(b, db), At(b, top), At(a, top), n); } m.Chart = null;
            On(Mat.Noir); Board(At(a, ya - 0.2f), At(b, yb - 0.2f), 0.31f, 0.035f, n); On(Mat.Brass, OldGold); Board(At(a, ya + 0.11f), At(b, yb + 0.11f), 0.018f, 0.04f, n);
            if (!under) { On(Mat.Walnut, DarkWalnut); Board(At(a, da - 0.07f), At(b, db - 0.07f), 0.085f, 0.05f, n); On(Mat.Brass, Gold); Board(At(a, da + 0.015f), At(b, db + 0.015f), 0.026f, 0.032f, n); }
            // Raised fields, cut to the slope
            int fields = Math.Max(1, (int)MathF.Round((b - a) / 0.74f)); float fw = (b - a) / fields; for (int k = 0; k < fields; k++)
            {
                float x0 = a + k * fw + 0.075f, x1 = a + (k + 1) * fw - 0.075f; if (x1 - x0 < 0.2f) continue; float S(float x) => ya + (yb - ya) * (x - a) / (b - a); float h = MathF.Min(dado - 0.4f, top - MathF.Max(S(x0), S(x1)) - 0.42f); if (h < 0.12f) continue; const float g = 0.24f;
                On(Mat.Walnut, Rgb(112, 64, 36)); Board(At(x0 + 0.035f, S(x0 + 0.035f) + g + 0.035f), At(x1 - 0.035f, S(x1 - 0.035f) + g + 0.035f), h - 0.07f, 0.018f, n);
                On(Mat.Brass, OldGold); foreach (float y in new[] { g, g + h - 0.011f }) Board(At(x0, S(x0) + y), At(x1, S(x1) + y), 0.011f, 0.011f, n); foreach (float x in new[] { x0, x1 - 0.011f }) Board(At(x, S(x) + g), At(x + 0.011f, S(x + 0.011f) + g), h, 0.0112f, n);
            }
        }
        if (crown) { On(Mat.Brass, Gold); m.Moulding([At(0f, top), At(w, top)], false, Y, _ => n, CrownLine); }
    }

    void StairWalls()
    {
        float z0 = WellF, z1 = WellB, bend = CinemaPlan.LandingFrom - CinemaPlan.StepIn, x2 = CinemaPlan.SecondTo, x1 = CinemaPlan.SecondFrom - CinemaPlan.StepIn, flat = x2 - CinemaPlan.StepIn, under = Up - 0.02f;
        // Left of the first flight; on its right up to the lounge's floor; along the hall, first the landing, then the second flight; and what stands between that flight and the lounge
        Climbing("stairs left", new(WellL, 0f, z0), new(WellL, 0f, z1), s => First(z0 + s), [0f, bend - z0, z1 - z0], Roof, StairSilk, true);
        Climbing("stairs right", new(StairR, 0f, CinemaPlan.LandingFrom), new(StairR, 0f, z0), s => First(CinemaPlan.LandingFrom - s), [0f, CinemaPlan.LandingFrom - bend, CinemaPlan.LandingFrom - z0], under, StairSilk, false);
        Climbing("stairs back", new(WellL, 0f, z1), new(x2, 0f, z1), s => Second(WellL + s), [0f, x1 - WellL, flat - WellL, x2 - WellL], Roof, StairSilk, true);
        Climbing("stairs inside", new(x2, 0f, CinemaPlan.LandingFrom), new(StairR, 0f, CinemaPlan.LandingFrom), s => Second(x2 - s), [0f, x2 - flat, x2 - StairR], under, StairSilk, false);
        // Over the way in, seen by who comes down
        On(Mat.Damask, StairSilk); m.Panel("stairs front", new(StairR + 0.14f, D + DoorH, z0), X * (WellL - StairR - 0.14f), Y * (Roof - D - DoorH), 12f); On(Mat.Brass, Gold); m.Moulding([new(StairR + 0.14f, Roof, z0), new(WellL, Roof, z0)], false, Y, _ => Z, CrownLine);
        Poster("breakaway", new(StairM, D + DoorH + 1.75f, z0), -X, 1.9f, "coming"); foreach (int e in new[] { -1, 1 }) Sconce(new(StairM + e * 1.15f, D + DoorH + 1.75f, z0), Z, 0.6f, 4f);
        // What shines at the end of the first flight, so that one sees from the lobby that it goes on
        Poster("five hole", new(StairM - 0.06f, Land + 2.07f, z1), X, 1.9f, "coming", true); foreach (float x in new[] { StairM - 1.24f, StairM + 1.12f }) Sconce(new(x, Land + 2.1f, z1), -Z, 0.62f, 5f);
        foreach (float z in new[] { -5.5f, -3.05f }) Sconce(new(WellL, First(z) + 2.15f, z), X, 0.62f, 5f); Poster("resurfacer", new(WellL, First(-4.3f) + 2.35f, -4.3f), Z, 1.55f);
        Sconce(new(-11.1f, Second(-11.1f) + 2.1f, z1), -Z, 0.62f, 5f);
    }

    /// <summary>Two rails of brass, one on each side of the stairs, that go on around the corner.</summary>
    void Handrails()
    {
        void Rail(Vector3 off, float r, params Vector3[] at)
        {
            On(Mat.Brass, Gold); m.Split = 0.7f; m.Tube(at, r, 10, false, true); foreach (int e in new[] { 0, at.Length - 1 }) m.Ball(at[e], r * 1.45f, 12, 8); m.Split = 1.4f;
            for (int i = 0; i + 1 < at.Length; i++) { var d = at[i + 1] - at[i]; float l = d.Length(); if (l < 0.5f) continue; var n = MathF.Abs(d.X) < 0.01f ? off * new Vector3(1f, 0f, 0f) : off * new Vector3(0f, 0f, 1f); int count = Math.Max(1, (int)MathF.Round(l / 1.15f)); for (int k = 0; k < count; k++) { var p = at[i] + d * ((k + 0.5f) / count); m.Tube([p - Y * 0.012f, p - Y * 0.06f, p - Y * 0.075f + n * 0.5f, p - Y * 0.075f + n], 0.009f, 6); m.Lathe(p - Y * 0.075f + n, -Vector3.Normalize(n), [new(0.03f, 0f), new(0.03f, 0.006f), new(0.012f, 0.014f)], 12); } }
        }
        const float o = 0.085f, r = 0.024f; float bend = CinemaPlan.LandingFrom - CinemaPlan.StepIn, xl = WellL + o, xr = StairR - o, zb = WellB - o, zf = CinemaPlan.LandingFrom + o, x1 = CinemaPlan.SecondFrom - CinemaPlan.StepIn, flat = CinemaPlan.SecondTo - CinemaPlan.StepIn, start = WellF + 0.16f;
        Rail(new(-o, 0f, o), r, new(xl, First(start) + Grip, start), new(xl, Land + Grip, bend), new(xl, Land + Grip, zb), new(x1, Land + Grip, zb), new(flat, Up + Grip, zb), new(CinemaPlan.SecondTo - 0.05f, Up + Grip, zb));
        Rail(new(o, 0f, -o), r, new(xr, First(start) + Grip, start), new(xr, Land + Grip, bend), new(xr, Land + Grip, zf), new(xr + 0.12f, Second(xr + 0.12f) + Grip, zf), new(-11.35f, Second(-11.35f) + Grip, zf));
    }

    /// <summary>A post with a ball of light on it.</summary>
    void Newel(Vector3 foot, float w, float h, float ball)
    {
        float a = w / 2f; On(Mat.Noir); m.Box(foot + new Vector3(-a, 0f, -a), foot + new Vector3(a, h - 0.06f, a), 0.014f); On(Mat.Brass, Gold); foreach (var (y0, y1, o) in new[] { (0.0f, 0.12f, 0.014f), (0.14f, 0.16f, 0.008f), (h - 0.2f, h - 0.18f, 0.008f), (h - 0.07f, h, 0.022f) }) m.Box(foot + new Vector3(-a - o, y0, -a - o), foot + new Vector3(a + o, y1, a + o), 0.007f);
        foreach (int e in new[] { -1, 1 }) { m.Box(foot + new Vector3(e * a - 0.004f, 0.24f, -0.012f), foot + new Vector3(e * a + 0.004f, h - 0.28f, 0.012f)); m.Box(foot + new Vector3(-0.012f, 0.24f, e * a - 0.004f), foot + new Vector3(0.012f, h - 0.28f, e * a + 0.004f)); }
        m.Lathe(foot + Y * h, Y, [new(ball * 0.8f, 0f), new(ball * 0.62f, 0.025f), new(ball * 0.34f, 0.045f), new(ball * 0.34f, 0.075f), new(ball * 0.72f, 0.1f), new(ball * 0.74f, 0.115f), new(ball * 0.5f, 0.12f)], 20); var c = foot + Y * (h + 0.09f + ball); Globe(c, ball, WarmGlow, 1.35f, 14f, ball * 4f); On(Mat.Brass, Gold); m.Lathe(c + Y * (ball * 0.96f), Y, [new(0.03f, 0f), new(0.014f, 0.02f), new(0.018f, 0.034f), new(0f, 0.052f)], 10);
    }

    /// <summary>Fans of brass between posts, under a rail of walnut. Stands on the edge of the lounge's floor.</summary>
    void Balustrade(Vector3 a, Vector3 b, int bays)
    {
        var d = (b - a) / bays; float wide = d.Length(); var r = d / wide; var n = Vector3.Cross(Y, r); const float low = 0.17f, high = 0.93f; On(Mat.Noir); void Bar(float y0, float y1, float w, float bevel) => m.Oriented((a + b) / 2f + Y * ((y0 + y1) / 2f), r, Y, n, new((b - a).Length() / 2f, (y1 - y0) / 2f, w / 2f), bevel, Model.Side.All & ~(Model.Side.Left | Model.Side.Right));
        Bar(-0.14f, 0.09f, 0.175f, 0.012f); On(Mat.Brass, Gold); Bar(-0.155f, -0.135f, 0.2f, 0.004f); Bar(0.085f, 0.105f, 0.19f, 0.005f); Bar(low - 0.02f, low, 0.03f, 0.004f); Bar(high, high + 0.022f, 0.045f, 0.004f); On(Mat.Walnut, Rgb(120, 66, 36, 1.25f)); m.Extrude(a + Y * (high + 0.055f), b + Y * (high + 0.055f), n, Y, Rounded(0.1f, 0.066f, 0.028f, 3)); On(Mat.Brass, Gold); m.Split = 0f;
        for (int i = 0; i <= bays; i++) m.Oriented(a + d * i + Y * ((0.1f + high) / 2f), r, Y, n, new(0.021f, (high - 0.1f) / 2f, 0.021f), 0.004f, Model.Side.All & ~(Model.Side.Top | Model.Side.Bottom));
        for (int i = 0; i < bays; i++)
        {
            var c = a + d * (i + 0.5f) + Y * low; float half = wide / 2f - 0.02f, tall = high - low; Vector3 P(float t, float l) => c + r * (MathF.Cos(t) * l) + Y * (MathF.Sin(t) * l); float Far(float t) => MathF.Min(half / MathF.Max(1e-3f, MathF.Abs(MathF.Cos(t))), tall / MathF.Max(1e-3f, MathF.Sin(t)));
            for (int k = 1; k < 10; k++) { float t = MathF.PI * k / 10f; m.Beam(P(t, 0.11f), P(t, Far(t)), 0.013f, 0.013f, 0f, false); } m.Lathe(c - n * 0.014f, n, [new(0f, 0f), new(0.075f, 0f), new(0.075f, 0.028f), new(0f, 0.028f)], 16);
            foreach (float k in new[] { 0.28f, 0.42f }) m.Tube(Enumerable.Range(0, 13).Select(j => P(MathF.PI * j / 12f, k)).ToArray(), 0.0075f, 5);
        }
        m.Split = 1.4f;
    }

    /// <summary>The first steps stand out into the lobby, between two walls of black stone.</summary>
    void FirstSteps()
    {
        const float side = CinemaPlan.StairSide, post = 0.28f; float z0 = CinemaPlan.StairFrom - 0.1f + post, z1 = Z1; foreach (int e in new[] { -1, 1 })
        {
            float x0 = e < 0 ? StairL - side : StairR, x1 = x0 + side, xm = (x0 + x1) / 2f; const float over = 0.17f; float ya = First(z0) + over, yb = First(z1) + over; var up = Vector3.Normalize(new Vector3(0f, z1 - z0, -(yb - ya)));
            On(Mat.Noir); foreach (var (x, n) in new[] { (x0, -X), (x1, X) }) m.Flat(new(x, D, z0), new(x, D, z1), new(x, yb, z1), new(x, ya, z0), n);
            On(Mat.Marble, StairStone); m.Extrude(new(xm, ya + 0.02f, z0 - 0.02f), new(xm, yb + 0.02f + (yb - ya) / (z1 - z0) * 0.02f, z1 + 0.02f), X, up, Rounded(side + 0.06f, 0.05f, 0.016f, 2));
            // On the outside three steps of brass one in the other
            var o = X * e; float xo = e < 0 ? x0 : x1; On(Mat.Brass, Gold); for (int k = 0; k < 3; k++) { float a = z0 + 0.14f + k * 0.13f, b = z1 - 0.12f, y = D + 0.16f + k * 0.075f; if (b - a < 0.2f) break; Vector3 Q(float yy, float z) => new(xo, yy, z); float T(float z) => ya + (yb - ya) * (z - z0) / (z1 - z0) - 0.12f - k * 0.075f; if (T(a) - y > 0.04f) { Board(Q(y, a), Q(y, b), 0.012f, 0.008f, o); Board(Q(T(a), a), Q(T(b), b), 0.012f, 0.008f, o); foreach (float z in new[] { a, b - 0.012f }) Board(Q(y, z), Q(y, z + 0.012f), T(z) - y, 0.0082f, o); } }
            // Bars and a rail of brass, from the post up to the wall
            On(Mat.Brass, Gold); m.Split = 0.6f; float Hand(float z) => First(z) + Grip; m.Tube([new(xm, Hand(z0 + 0.02f), z0 - 0.02f), new(xm, Hand(z0 + 0.02f), z0 + 0.02f), new(xm, Hand(z1), z1)], 0.03f, 12); for (float z = z0 + 0.13f; z < z1 - 0.05f; z += 0.168f) { m.Rod(new(xm, First(z) + over + 0.03f, z), new(xm, Hand(z) - 0.02f, z), 0.0095f, 6); m.Ball(new(xm, (First(z) + over + Hand(z)) / 2f, z), 0.021f, 8, 6); } m.Split = 1.4f;
            Newel(new(xm, D, z0 - post / 2f), post, 1.3f, 0.15f);
        }
    }

    /// <summary>The way through the lobby's back wall, framed like those into the hall, with its name in light.</summary>
    void StairDoor()
    {
        const float half = (CinemaPlan.StairRight - CinemaPlan.StairLeft) / 2f, h = DoorH; float cx = StairM; var n = -Z;
        foreach (int e in new[] { -1, 1 }) { On(Mat.Brass, Gold); m.Box(new(cx + e * (half - 0.004f), D, Z1 - 0.12f), new(cx + e * (half + 0.13f), D + h + 0.13f, Z1 + 0.02f), 0.02f); On(Mat.Noir); m.Box(new(cx + e * (half + 0.13f), D, Z1 - 0.07f), new(cx + e * (half + 0.34f), D + h + 0.34f, Z1), 0.015f); }
        On(Mat.Brass, Gold); m.Box(new(cx - half, D + h - 0.004f, Z1 - 0.12f), new(cx + half, D + h + 0.13f, Z1 + 0.02f), 0.02f); On(Mat.Noir); m.Box(new(cx - half - 0.13f, D + h + 0.13f, Z1 - 0.07f), new(cx + half + 0.13f, D + h + 0.34f, Z1), 0.015f);
        // The wall is thick: what one sees of it on the way through, and a frame on its other side
        On(Mat.Walnut, DarkWalnut); m.Panel("stairs jamb", new(StairL, D, Z1), Z * (WellF - Z1), Y * h, 9f); m.Panel("stairs jamb", new(StairR, D, WellF), Z * (Z1 - WellF), Y * h, 9f); m.Panel("stairs lintel", new(StairL, D + h, WellF), X * (2f * half), Z * (Z1 - WellF), 9f);
        On(Mat.Brass, Gold); float foot = First(WellF) - 0.2f; foreach (int e in new[] { -1, 1 }) m.Box(new(cx + e * (half - 0.03f), foot, WellF - 0.02f), new(cx + e * (half + 0.07f), D + h + 0.09f, WellF + 0.05f), 0.012f); m.Box(new(cx - half, D + h - 0.03f, WellF - 0.02f), new(cx + half, D + h + 0.09f, WellF + 0.05f), 0.012f);
        // The sign, an arrow on each side of its name
        var c = new Vector3(cx, D + h + 0.33f, Z1 - 0.02f); On(Mat.Paint, Rgb(16, 14, 16, 1.2f)); m.Box(c + new Vector3(-1.42f, -0.3f, -0.24f), c + new Vector3(1.42f, 0.3f, 0f), 0.02f); On(Mat.Brass, Gold); foreach (float y in new[] { -0.32f, 0.28f }) m.Box(c + new Vector3(-1.46f, y, -0.28f), c + new Vector3(1.46f, y + 0.045f, 0f), 0.01f); foreach (int e in new[] { -1, 1 }) m.Box(c + new Vector3(e * 1.42f, -0.3f, -0.27f), c + new Vector3(e * 1.455f, 0.3f, 0f), 0.008f);
        Neon("balcony", c - Z * 0.255f, X, Y, 0.27f, NeonGold, 1.6f); foreach (int e in new[] { -1, 1 }) { var a = c + new Vector3(e * 1.17f, 0f, -0.262f); Tube([a - Y * 0.13f, a + Y * 0.13f], NeonRed, 2.3f, 0.013f, 0f, Shine.Steady, 0f, false, 0.12f, n); Tube([a + new Vector3(-0.085f, 0.035f, 0f), a + Y * 0.13f, a + new Vector3(0.085f, 0.035f, 0f)], NeonRed, 2.3f, 0.013f, 0f, Shine.Steady, 0f, false, 0.12f, n); }
        foreach (float y in new[] { -0.235f, 0.235f }) Row(c + new Vector3(-1.34f, y, -0.24f), c + new Vector3(1.34f, y, -0.24f), n, 0.14f, 0.019f, Shine.Chase, 4f, 2.4f, 0.09f);
        m.Places.Add(("stairs", new(cx, D + 1.2f, Z1), n, default));
    }

    /// <summary>A long lamp of glass over the stairs, ring under ring. at: where it hangs from the ceiling.</summary>
    void Cascade(Vector3 at)
    {
        var tiers = new (float r, float y, float length, int count)[] { (0.56f, 0f, 0.36f, 26), (0.45f, -0.26f, 0.36f, 21), (0.34f, -0.52f, 0.36f, 16), (0.23f, -0.78f, 0.34f, 11), (0.12f, -1.02f, 0.32f, 6) }; float y = at.Y - 1.5f; int number = 0;
        On(Mat.Brass, Gold); m.Lathe(at, -Y, [new(0.24f, 0f), new(0.24f, 0.03f), new(0.13f, 0.07f), new(0.04f, 0.1f)], 24); m.Rod(new(at.X, y - 1.02f, at.Z), at - Y * 0.05f, 0.018f, 8);
        foreach (var t in tiers)
        {
            var c = new Vector3(at.X, y + t.y, at.Z); On(Mat.Brass, Gold); foreach (float d in new[] { 0f, -0.05f }) m.Tube(Enumerable.Range(0, 28).Select(i => { float a = MathF.Tau * i / 28f; return c + new Vector3(MathF.Cos(a) * t.r, d, MathF.Sin(a) * t.r); }).ToArray(), 0.009f, 6, true); for (int i = 0; i < 4; i++) { float a = MathF.Tau * i / 4f + t.y; m.Beam(c, c + new Vector3(MathF.Cos(a) * t.r, 0f, MathF.Sin(a) * t.r), 0.01f, 0.014f, 0f, false); }
            m.Split = 0f; for (int i = 0; i < t.count; i++) { float a = MathF.Tau * i / t.count; var d = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a)); var side = Vector3.Cross(d, Y); var p = c + d * t.r - Y * 0.02f; m.Shining(i % 2 == 0 ? Rgb(255, 214, 150) : Rgb(255, 232, 190), i % 2 == 0 ? 1.45f : 1.15f, Shine.Twinkle, Model.Random(number++, 19)); m.Oriented(p - Y * t.length / 2f, d, Y, side, new(0.011f, t.length / 2f, 0.018f)); m.BothSides(() => m.Three(new(p - Y * (t.length + 0.055f), d, default), new(p - Y * t.length + side * 0.018f, d, default), new(p - Y * t.length - side * 0.018f, d, default), d)); } m.Split = 1.4f;
        }
        On(Mat.Brass, Gold); m.Ball(new(at.X, y - 1.42f, at.Z), 0.05f, 12, 8); m.Halo(new(at.X, y - 0.5f, at.Z), 1.7f, WarmGlow, 0.3f); m.Halo(new(at.X, y - 0.5f, at.Z), 0.9f, WarmGlow, 0.3f); lamps.Add(Lamp.Bulb(zone, new(at.X, y - 0.25f, at.Z), 0.4f, L(Rgb(255, 206, 136), 13f))); lamps.Add(Lamp.Bulb(zone, new(at.X, y - 1.0f, at.Z), 0.24f, L(Rgb(255, 206, 136), 15f)));
    }

    // ---- the lounge ----

    void Lounge()
    {
        float x0 = CinemaPlan.SecondFrom, x1 = CinemaPlan.SecondTo, x2 = WellR, z0 = WellF, z1 = CinemaPlan.LandingFrom, z2 = WellB, top = D + Roof - Up; const float w0 = CinemaPlan.WindowFrom, w1 = CinemaPlan.WindowTo, sill = CinemaPlan.WindowSill - Up, head = CinemaPlan.WindowTop - Up;
        // The floor: the same carpet, a border of brass in it
        var chart = m.NewChart("lounge floor", new(x0, Up, z0), X * (x2 - x0), Z * (z2 - z0), Y, 12f); On(Mat.Carpet); m.Chart = chart; m.Flat(new(x0, Up, z0), new(x1, Up, z0), new(x1, Up, z1), new(x0, Up, z1), Y); m.Flat(new(x1, Up, z0), new(x2, Up, z0), new(x2, Up, z2), new(x1, Up, z2), Y); m.Chart = null;
        On(Mat.Brass, Gold); const float b = 0.3f; Vector2[] line = [new(x0 + 0.12f, z0 + b), new(x2 - b, z0 + b), new(x2 - b, z2 - b), new(x1 + 0.02f, z2 - b), new(x1 + 0.02f, z1 + 0.02f)]; for (int i = 0; i + 1 < line.Length; i++) Inlay(line[i], line[i + 1], Up, 0.022f);
        // Its walls. Under and over the window the panelling is of another height
        Panelling("lounge front", new(x2, Up, z0), new(w1, Up, z0), top, LoungeSilk); Panelling("lounge front", new(w0, Up, z0), new(x0, Up, z0), top, LoungeSilk);
        On(Mat.Walnut, Walnut); m.Panel("under the window", new(w1, Up, z0), X * (w0 - w1), Y * sill, 14f); On(Mat.Damask, LoungeSilk); m.Panel("over the window", new(w1, Up + head, z0), X * (w0 - w1), Y * (Roof - Up - head), 14f); On(Mat.Brass, Gold); m.Moulding([new(w1, Roof, z0), new(w0, Roof, z0)], false, Y, _ => Z, CrownLine); On(Mat.Noir); Board(new(w0, Up, z0), new(w1, Up, z0), 0.16f, 0.035f, Z);
        for (int i = 0; i < 3; i++) { float fw = (w1 - w0) / 3f, c = w0 + (i + 0.5f) * fw; On(Mat.Walnut, Rgb(112, 64, 36)); Board(new(c - fw / 2f + 0.1f, Up + 0.27f, z0), new(c + fw / 2f - 0.1f, Up + 0.27f, z0), 0.44f, 0.018f, Z); On(Mat.Brass, OldGold); foreach (float y in new[] { 0.235f, 0.735f }) Board(new(c - fw / 2f + 0.065f, Up + y, z0), new(c + fw / 2f - 0.065f, Up + y, z0), 0.011f, 0.011f, Z); foreach (float x in new[] { c - fw / 2f + 0.065f, c + fw / 2f - 0.076f }) Board(new(x, Up + 0.235f, z0), new(x + 0.011f, Up + 0.235f, z0), 0.51f, 0.0112f, Z); }
        Panelling("lounge side", new(x2, Up, z2), new(x2, Up, z0), top, LoungeSilk);
        const float dx = CinemaPlan.BalconyDoorX, dh = CinemaPlan.BalconyDoorHalf, tall = CinemaPlan.BalconyDoorHeight; Panelling("lounge back", new(x1, Up, z2), new(x2, Up, z2), top, LoungeSilk, new Vector4(0f, 0f, 0.17f, 0f), new Vector4(dx - dh - x1, 0f, dx + dh - x1, tall));
        // Where the red silk of the stairs ends and that of the lounge begins
        Upright(new(StairR + 0.07f, Up - 0.2f, z0), Z, 0.24f); Upright(new(x1 + 0.08f, Up, z2), -Z, 0.2f);
        // The way onto the balcony, its name over it
        foreach (int e in new[] { -1, 1 }) { On(Mat.Brass, Gold); m.Box(new(dx + e * (dh - 0.004f), Up, z2 - 0.1f), new(dx + e * (dh + 0.1f), Up + tall + 0.1f, z2 + 0.02f), 0.016f); On(Mat.Noir); m.Box(new(dx + e * (dh + 0.1f), Up, z2 - 0.06f), new(dx + e * (dh + 0.25f), Up + tall + 0.25f, z2), 0.012f); }
        On(Mat.Brass, Gold); m.Box(new(dx - dh, Up + tall - 0.004f, z2 - 0.1f), new(dx + dh, Up + tall + 0.1f, z2 + 0.02f), 0.016f); On(Mat.Noir); m.Box(new(dx - dh - 0.1f, Up + tall + 0.1f, z2 - 0.06f), new(dx + dh + 0.1f, Up + tall + 0.25f, z2), 0.012f); Painted("balcony", new(dx, Up + tall + 0.175f, z2 - 0.063f), X, Y, 0.085f, Gold);
        On(Mat.Walnut, DarkWalnut); m.Panel("balcony jamb", new(dx - dh, Up, z2), Z * -z2, Y * tall, 9f); m.Panel("balcony jamb", new(dx + dh, Up, 0f), Z * z2, Y * tall, 9f); m.Panel("balcony lintel", new(dx - dh, Up + tall, 0f), X * (2f * dh), Z * z2, 9f); On(Mat.Carpet); m.Panel("balcony sill", new(dx - dh, Up, z2), X * (2f * dh), Z * -z2, 12f); On(Mat.Brass, Gold); m.Box(new(dx - dh, Up, -0.03f), new(dx + dh, Up + 0.006f, 0f), 0.002f, Model.Side.Top | Model.Side.Back);
        Mouth(new(dx, Up, -0.24f), -Z, dh, tall, Rgb(140, 14, 26));
        foreach (int e in new[] { -1, 1 }) Sconce(new(dx + e * 1.62f + (e > 0 ? -0.05f : 0f), Up + 1.95f, z2), -Z, 0.5f, 4.2f);
        // A place to sit until the film starts, posters over it
        Bench(new(-11.2f, Up, z0 + 0.45f), 2.7f, true); Poster("overtime", new(-12.05f, Up + 1.98f, z0), -X, 1.3f); Poster("first check", new(-10.35f, Up + 1.98f, z0), -X, 1.3f); foreach (float x in new[] { -12.78f, -11.2f, -9.55f }) Sconce(new(x, Up + 2.0f, z0), Z, 0.46f, 4f);
        Palm(new(x2 - 0.5f, Up, z2 - 0.5f), 0.82f); OldProjector(new Spot(new(x2 - 0.62f, Up, -3.55f), Vector3.Normalize(new(-1f, 0f, -0.42f)))); foreach (float z in new[] { -4.75f, -2.15f }) Sconce(new(x2, Up + 2.0f, z), -X, 0.5f, 4.2f); Painted("est", new(x2 - 0.012f, Up + 2.42f, -3.45f), -Z, Y, 0.13f, Gold);
        m.Places.Add(("lounge", new(-7f, Up + 1.2f, -3.5f), -Z, default));
    }

    /// <summary>A flat post of walnut and brass on a wall, up to the crown.</summary>
    void Upright(Vector3 at, Vector3 n, float w)
    {
        var r = Right(n); float h = Roof - at.Y; void Part(float o, float half, float y0, float y1, float d) => m.Oriented(at + r * o + n * (d / 2f) + Y * ((y0 + y1) / 2f), r, Y, n, new(half, (y1 - y0) / 2f, d / 2f), 0.004f, Model.Side.All & ~Model.Side.Back);
        On(Mat.Walnut, DarkWalnut); Part(0f, w / 2f, 0f, h, 0.075f); On(Mat.Brass, Gold); foreach (int e in new[] { -1, 1 }) Part(e * (w / 2f - 0.035f), 0.006f, 0.42f, h - 0.4f, 0.083f); Part(0f, 0.02f, 0.5f, h - 0.48f, 0.088f);
        foreach (var (y0, y1) in new[] { (0.34f, 0.38f), (h - 0.38f, h - 0.32f) }) Part(0f, w / 2f + 0.012f, y0, y1, 0.09f);
    }

    /// <summary>The window from the lounge onto the middle of the lobby, with a sill like a balcony. On the right side of the lobby its twin, with nothing behind the velvet.</summary>
    void BalconyWindow(int s)
    {
        const float w = (CinemaPlan.WindowTo - CinemaPlan.WindowFrom) / 2f, y0 = CinemaPlan.WindowSill, y1 = CinemaPlan.WindowTop; float cx = s * CinemaPlan.AisleX, h = y1 - y0; var red = Rgb(140, 14, 26); bool open = s < 0;
        // The frame on the lobby's side
        foreach (int e in new[] { -1, 1 }) { On(Mat.Brass, Gold); m.Box(new(cx + e * (w - 0.004f), y0, Z1 - 0.13f), new(cx + e * (w + 0.09f), y1 + 0.09f, Z1 + 0.02f), 0.015f); On(Mat.Noir); m.Box(new(cx + e * (w + 0.09f), y0, Z1 - 0.08f), new(cx + e * (w + 0.24f), y1 + 0.24f, Z1), 0.012f); } On(Mat.Brass, Gold); m.Box(new(cx - w, y1 - 0.004f, Z1 - 0.13f), new(cx + w, y1 + 0.09f, Z1 + 0.02f), 0.015f); On(Mat.Noir); m.Box(new(cx - w - 0.09f, y1 + 0.09f, Z1 - 0.08f), new(cx + w + 0.09f, y1 + 0.24f, Z1), 0.012f);
        // The sill: a moulding that comes forward, held by three brackets, a row of lamps along it
        const float o = 0.34f; float a = cx - w - o, b = cx + w + o; Vector3[] path = [new(a + 0.12f, y0, Z1), new(a + 0.12f, y0, Z1 - 0.12f), new(b - 0.12f, y0, Z1 - 0.12f), new(b - 0.12f, y0, Z1)]; Vector3[] outs = [-X, -Z, X]; On(Mat.Marble, StairStone); m.Moulding(path, false, Y, i => outs[i], [new(-0.1f, -0.34f), new(-0.06f, -0.335f), new(-0.03f, -0.29f), new(0.02f, -0.2f), new(0.06f, -0.1f), new(0.07f, -0.05f)]); On(Mat.Brass, Gold); m.Moulding(path, false, Y, i => outs[i], [new(0.07f, -0.05f), new(0.11f, -0.045f), new(0.12f, -0.025f), new(0.11f, 0f), new(-0.14f, 0f)]); m.Flat(new(a + 0.22f, y0 - 0.34f, Z1), new(b - 0.22f, y0 - 0.34f, Z1), new(b - 0.22f, y0 - 0.34f, Z1 - 0.02f), new(a + 0.22f, y0 - 0.34f, Z1 - 0.02f), -Y);
        Row(new(a + 0.3f, y0 - 0.09f, Z1 - 0.187f), new(b - 0.3f, y0 - 0.09f, Z1 - 0.187f), -Z, 0.24f, 0.02f, Shine.Steady, 4f, 2.1f, 0.09f); lamps.Add(Lamp.Panel(zone, new(cx, y0 - 0.09f, Z1 - 0.24f), X * w, Y * -0.03f, L(WarmGlow, 2.6f)));
        if (open)
        {
            // Through the wall
            On(Mat.Noir); m.Box(new(cx - w, y0 - 0.02f, Z1 - 0.1f), new(cx + w, y0 + 0.012f, WellF + 0.05f), 0.006f); On(Mat.Walnut, DarkWalnut); foreach (int e in new[] { -1, 1 }) m.Flat(new(cx + e * w, y0, Z1), new(cx + e * w, y0, WellF), new(cx + e * w, y1, WellF), new(cx + e * w, y1, Z1), X * -e); m.Flat(new(cx - w, y1, Z1), new(cx + w, y1, Z1), new(cx + w, y1, WellF), new(cx - w, y1, WellF), -Y);
            On(Mat.Brass, Gold); foreach (int e in new[] { -1, 1 }) m.Box(new(cx + e * (w - 0.005f), y0, WellF - 0.02f), new(cx + e * (w + 0.09f), y1 + 0.09f, WellF + 0.045f), 0.012f); m.Box(new(cx - w, y1 - 0.005f, WellF - 0.02f), new(cx + w, y1 + 0.09f, WellF + 0.045f), 0.012f); m.Box(new(cx - w - 0.09f, y0 - 0.045f, WellF - 0.02f), new(cx + w + 0.09f, y0 + 0.018f, WellF + 0.07f), 0.012f);
            Mouth(new(cx, y0, (Z1 + WellF) / 2f), -Z, w, h, red);
        }
        else { On(Mat.Velvet, red); m.Split = 0f; m.Sheet(150, 3, (u, v) => new(cx + (u * 2f - 1f) * w, y0 + h * v, Z1 - 0.045f + (0.034f - 0.012f * v) * MathF.Sin(u * MathF.Tau * 22f) + 0.006f * MathF.Sin(u * 90f + v * 3f)), new(9f, 4.5f), false, -Z); On(Mat.Brass, Gold); m.Sheet(150, 1, (u, v) => new(cx + (u * 2f - 1f) * w, y0 + 0.05f + 0.09f * v, Z1 - 0.05f + 0.034f * MathF.Sin(u * MathF.Tau * 22f) + 0.006f * MathF.Sin(u * 90f)), new(20f, 0.3f), false, -Z); m.Split = 1.4f; }
    }

    /// <summary>Over stairs and lounge: two fields let into the ceiling, light hidden behind their edges.</summary>
    void UpperCeiling()
    {
        var plaster = Rgb(240, 216, 176); (float x0, float x1, float z0, float z1)[] fields = [(WellL + 0.5f, StairR - 0.4f, WellF + 0.5f, WellB - 0.5f), (CinemaPlan.SecondTo - 0.2f, WellR - 0.55f, WellF + 0.6f, WellB - 0.6f)]; const float rise = 0.3f; float w = WellR - WellL;
        On(Mat.Plaster, plaster); m.Panel("upper ceiling", new(WellL, Roof, WellB), X * w, Z * (WellF - WellB), 9f, fields.Select(f => new Vector4(f.x0 - WellL, WellB - f.z1, f.x1 - WellL, WellB - f.z0)).ToArray());
        foreach (var (x0, x1, z0, z1) in fields)
        {
            float y1 = Roof + rise; On(Mat.Plaster, plaster); m.Panel("upper riser", new(x0, Roof, z0), Z * (z1 - z0), Y * rise, 10f); m.Panel("upper riser", new(x1, Roof, z1), Z * (z0 - z1), Y * rise, 10f); m.Panel("upper riser", new(x1, Roof, z0), X * (x0 - x1), Y * rise, 10f); m.Panel("upper riser", new(x0, Roof, z1), X * (x1 - x0), Y * rise, 10f); On(Mat.Plaster, Rgb(226, 188, 138)); m.Panel("upper top", new(x0, y1, z1), X * (x1 - x0), Z * (z0 - z1), 9f);
            On(Mat.Brass, Gold); Vector3[] path = [new(x0, Roof, z0), new(x1, Roof, z0), new(x1, Roof, z1), new(x0, Roof, z1)], outs = [Z, -X, -Z, X]; m.Moulding(path, true, Y, i => outs[i], [new(-0.12f, 0f), new(-0.02f, -0.02f), new(0.05f, 0.01f), new(0.06f, 0.08f), new(0.02f, 0.1f), new(-0.02f, 0.1f)]);
            for (int i = 0; i < 4; i++) { var a = path[i]; var b = path[(i + 1) % 4]; var along = Vector3.Normalize(b - a); var mid = (a + b) / 2f + Y * (rise - 0.12f) + outs[i] * 0.12f; lamps.Add(Lamp.Panel(zone, mid, (b - a) / 2f, Vector3.Cross(along, Vector3.Normalize(Y * 0.8f + outs[i])) * -0.05f, L(Rgb(255, 190, 112), 8f))); if (lamps[^1].N.Y < 0f) lamps[^1].N = -lamps[^1].N; }
        }
        // In the lounge's field a bowl of milk glass with rays around it
        var c = new Vector3((fields[1].x0 + fields[1].x1) / 2f, Roof + rise, (fields[1].z0 + fields[1].z1) / 2f); On(Mat.Brass, Gold); m.Lathe(c, -Y, [new(0.6f, 0f), new(0.6f, 0.04f), new(0.54f, 0.07f), new(0.46f, 0.04f), new(0.46f, 0.02f)], 32); for (int i = 0; i < 16; i++) { float a = MathF.Tau * i / 16f; var d = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a)); m.Beam(c + d * 0.64f - Y * 0.01f, c + d * (i % 4 == 0 ? 1.5f : i % 2 == 0 ? 1.15f : 0.9f) - Y * 0.01f, 0.03f, 0.02f); }
        m.Split = 0f; m.Shining(WarmGlow, 1.45f); m.Lathe(c, -Y, [new(0.45f, 0.03f), new(0.41f, 0.1f), new(0.3f, 0.16f), new(0.15f, 0.2f), new(0f, 0.21f)], 24); m.Split = 1.4f; m.Halo(c - Y * 0.24f, 1.1f, WarmGlow, 0.25f); lamps.Add(Lamp.Bulb(zone, c - Y * 0.3f, 0.26f, L(WarmGlow, 17f)));
    }

    /// <summary>What the house showed its first films with. It stands on a step of black stone and has retired.</summary>
    void OldProjector(Spot s)
    {
        On(Mat.Noir); Box(s, -0.42f, 0f, -0.46f, 0.42f, 0.16f, 0.46f, 0.012f); On(Mat.Brass, Gold); Box(s, -0.428f, 0.135f, -0.468f, 0.428f, 0.15f, 0.468f, 0.004f); m.Split = 0.4f; var b = s.At(0f, 0.16f, 0f); var enamel = Rgb(22, 40, 38, 1.6f);
        // The stand: a foot with three toes, a column, a table that tilts
        On(Mat.Paint, enamel); foreach (float a in new[] { 0f, 120f, 240f }) { var t = b.Turn(a + 180f); Bent(t, 0.032f, 8, true, 5, 0f, 0.17f, 0.02f, 0f, 0.13f, 0.14f, 0f, 0.05f, 0.24f, 0f, 0.022f, 0.33f); On(Mat.Brass, Gold); Turned(t, 0f, 0f, 0.33f, 14, 0f, 0f, 0.04f, 0f, 0.04f, 0.008f, 0.016f, 0.02f, 0f, 0.022f); On(Mat.Paint, enamel); } Turned(b, 0f, 0.05f, 0f, 20, 0.055f, 0f, 0.075f, 0.03f, 0.06f, 0.1f, 0.045f, 0.16f, 0.04f, 0.52f, 0.05f, 0.56f, 0.075f, 0.59f, 0.075f, 0.62f, 0f, 0.62f); On(Mat.Brass, Gold); foreach (float y in new[] { 0.2f, 0.58f }) Turned(b, 0f, y, 0f, 20, 0.046f, 0f, 0.054f, 0.006f, 0.054f, 0.016f, 0.044f, 0.022f);
        // It looks to the left for who stands before it: along -x
        var p = b.At(0f, 0.67f, 0f).Roll(4f); On(Mat.Paint, enamel); Box(p, -0.3f, 0f, -0.13f, 0.4f, 0.035f, 0.13f, 0.01f); Box(p, -0.17f, 0.035f, -0.1f, 0.06f, 0.36f, 0.1f, 0.014f); On(Mat.Brass, Gold); Box(p, -0.172f, 0.03f, -0.102f, 0.062f, 0.044f, 0.102f, 0.003f); Box(p, -0.172f, 0.35f, -0.102f, 0.062f, 0.364f, 0.102f, 0.003f);
        // Its door, a round window in it, hinges, a knob
        On(Mat.Paint, Rgb(32, 58, 54, 1.7f)); Box(p, -0.15f, 0.065f, 0.099f, 0.04f, 0.33f, 0.108f, 0.006f); On(Mat.Brass, Gold); Faced(p, -0.055f, 0.22f, 0.107f, 24, 0.058f, 0f, 0.058f, 0.008f, 0.048f, 0.011f, 0.044f, 0.004f); On(Mat.Paint, Rgb(10, 12, 14, 2f)); Faced(p, -0.055f, 0.22f, 0.107f, 20, 0.045f, 0.002f, 0f, 0.006f); On(Mat.Brass, Gold); foreach (float y in new[] { 0.1f, 0.3f }) Turned(p, 0.043f, y - 0.02f, 0.109f, 8, 0.006f, 0f, 0.006f, 0.04f, 0f, 0.041f); Faced(p, -0.135f, 0.12f, 0.108f, 12, 0.006f, 0f, 0.006f, 0.012f, 0.012f, 0.016f, 0.01f, 0.024f, 0f, 0.026f);
        // The lens, in steps
        var l = new Spot(p.P(-0.17f, 0.19f, 0f), -p.X); On(Mat.Brass, Gold); Faced(l, 0f, 0f, 0f, 28, 0.05f, 0f, 0.05f, 0.05f, 0.062f, 0.055f, 0.062f, 0.075f, 0.045f, 0.08f, 0.045f, 0.15f, 0.058f, 0.155f, 0.058f, 0.2f, 0.05f, 0.205f, 0.044f, 0.19f); for (int i = 0; i < 24; i++) { float a = MathF.Tau * i / 24f; m.Oriented(l.P(MathF.Cos(a) * 0.0625f, MathF.Sin(a) * 0.0625f, 0.065f), l.D(MathF.Cos(a), MathF.Sin(a), 0f), l.Z, l.D(-MathF.Sin(a), MathF.Cos(a), 0f), new(0.003f, 0.009f, 0.003f)); } On(Mat.Brass, Rgb(110, 90, 190, 2f)); Faced(l, 0f, 0f, 0f, 20, 0.044f, 0.188f, 0.03f, 0.196f, 0f, 0.2f);
        // The house for its lamp, with slits and a chimney
        On(Mat.Paint, Rgb(20, 20, 22, 1.3f)); Lying(p, 0.09f, 0.2f, 0f, 24, 0f, 0f, 0.115f, 0f, 0.13f, 0.012f, 0.13f, 0.27f, 0.115f, 0.285f, 0f, 0.29f); Lying(p, 0.055f, 0.2f, 0f, 16, 0.05f, 0f, 0.05f, 0.04f); On(Mat.Brass, Gold); foreach (float x in new[] { 0.1f, 0.36f }) Torus(p.P(x, 0.2f, 0f), p.X, 0.131f, 0.006f, 28, 6); m.Shining(Rgb(255, 170, 80), 1.5f, Shine.Flicker); for (int i = 0; i < 5; i++) Box(p, 0.16f + i * 0.03f, 0.17f, 0.1262f, 0.172f + i * 0.03f, 0.23f, 0.1312f); On(Mat.Paint, Rgb(20, 20, 22, 1.3f)); Turned(p, 0.23f, 0.31f, 0f, 18, 0.045f, 0f, 0.045f, 0.14f, 0.066f, 0.15f, 0.066f, 0.17f, 0.03f, 0.19f, 0f, 0.192f); On(Mat.Brass, Gold); Turned(p, 0.23f, 0.33f, 0f, 18, 0.046f, 0f, 0.05f, 0.004f, 0.05f, 0.012f, 0.046f, 0.016f);
        // Two reels on arms, the film between them
        foreach (var (x, y, r, full) in new[] { (-0.09f, 0.66f, 0.2f, 0.13f), (0.14f, -0.24f, 0.2f, 0.175f) }) { var o = p.At(x, y, y > 0f ? 0.02f : 0.1f); On(Mat.Paint, enamel); m.Beam(p.P(-0.05f, y > 0f ? 0.36f : 0.0f, 0f), o.P(0f, 0f, -0.045f), 0.034f, 0.02f, 0.004f); On(Mat.Paint, Rgb(16, 13, 14, 1.8f)); Faced(o, 0f, 0f, -0.02f, 28, 0f, 0f, full, 0f, full, 0.04f, 0f, 0.04f); On(Mat.Brass, Chrome); foreach (float z in new[] { -0.024f, 0.02f }) { Torus(o.P(0f, 0f, z), o.Z, r, 0.005f, 36, 6); Faced(o, 0f, 0f, z - 0.002f, 18, 0f, 0f, 0.05f, 0f, 0.05f, 0.005f, 0f, 0.005f); for (int i = 0; i < 6; i++) { float a = MathF.Tau * (i + 0.3f) / 6f; m.Beam(o.P(MathF.Cos(a) * 0.045f, MathF.Sin(a) * 0.045f, z), o.P(MathF.Cos(a) * r, MathF.Sin(a) * r, z), 0.014f, 0.005f); } } Faced(o, 0f, 0f, 0.022f, 12, 0.018f, 0f, 0.018f, 0.014f, 0.008f, 0.02f, 0f, 0.021f); }
        On(Mat.Paint, Rgb(16, 13, 14, 1.8f)); m.BothSides(() => m.Flat(p.P(-0.215f, 0.62f, 0f), p.P(-0.215f, 0.62f, 0.035f), p.P(-0.12f, 0.365f, 0.035f), p.P(-0.12f, 0.365f, 0f), -p.X));
        // A crank for the days before the motor, and a card
        On(Mat.Brass, Gold); Faced(p, 0.03f, 0.1f, 0.1f, 12, 0.014f, 0f, 0.014f, 0.03f); m.Beam(p.P(0.03f, 0.1f, 0.128f), p.P(0.1f, 0.03f, 0.128f), 0.016f, 0.008f); On(Mat.Walnut, Rgb(140, 78, 42, 1.4f)); Faced(p, 0.1f, 0.03f, 0.13f, 12, 0.008f, 0f, 0.013f, 0.01f, 0.013f, 0.05f, 0.008f, 0.06f, 0f, 0.061f); Print(s.At(0f, 0.09f, 0.461f), "projector", 0f, -0.012f, 0f, 0.1f, 0.35f); m.Split = 1.4f;
        lamps.Add(Lamp.Spot(zone, s.P(-0.3f, 2.9f, 0.9f), s.D(0.25f, -1.9f, -0.75f), 14f, 34f, L(WarmGlow, 7f)));
        foreach (int e in new[] { -1, 1 }) RopePost(s.P(e * 0.62f, 0f, 0.66f)); Rope(s.P(-0.62f, 0f, 0.66f), s.P(0.62f, 0f, 0.66f), Rgb(120, 14, 28));
    }

    /// <summary>On a server with an older version of this mod the wall behind the stairs is still there: a rope before them says so. The game hides it on all others.</summary>
    void Closed()
    {
        m.Own = "Closed"; m.Pivots[m.Own] = new(StairM, D, CinemaPlan.StairFrom - 0.45f); m.LetsLightBy = true; float z = CinemaPlan.StairFrom - 0.45f; foreach (int e in new[] { -1, 1 }) RopePost(new(StairM + e * 1.35f, D, z)); Rope(new(StairM - 1.35f, D, z), new(StairM + 1.35f, D, z), Burgundy);
        var c = new Vector3(StairM, D + 0.42f, z - 0.04f); On(Mat.Brass, Gold); m.Box(c + new Vector3(-0.36f, -0.17f, -0.008f), c + new Vector3(0.36f, 0.17f, 0.008f), 0.004f); On(Mat.Paint, Rgb(20, 14, 16, 1.4f)); m.Box(c + new Vector3(-0.34f, -0.15f, -0.012f), c + new Vector3(0.34f, 0.15f, 0.012f)); Painted("balcony", c + new Vector3(0f, 0.055f, -0.0145f), X, Y, 0.075f, Gold); Painted("closed", c + new Vector3(0f, -0.06f, -0.0145f), X, Y, 0.075f, NeonRed); m.LetsLightBy = false; m.Own = null;
    }
}

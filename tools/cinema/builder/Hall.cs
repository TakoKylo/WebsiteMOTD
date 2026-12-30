using System.Numerics;
using WebsiteMOTD;

/// <summary>The way an arch goes: from its right foot over the top to the left one, by length.</summary>
sealed class Profile
{
    readonly Vector2[] points, normals; readonly float[] gone;
    public float Length => gone[^1];

    public Profile(float half, float top, float spring, float square)
    {
        const int fine = 1600; float rise = top - spring; points = new Vector2[fine + 1]; normals = new Vector2[fine + 1]; gone = new float[fine + 1];
        for (int i = 0; i <= fine; i++)
        {
            float a = MathF.PI * i / fine, c = MathF.Cos(a), s = MathF.Max(0f, MathF.Sin(a)), r = MathF.Pow(MathF.Pow(MathF.Abs(c) / half, square) + MathF.Pow(s / rise, square), -1f / square);
            float x = c * r, y = s * r; points[i] = new(x, spring + y); normals[i] = -Vector2.Normalize(new(MathF.Sign(x) * MathF.Pow(MathF.Abs(x) / half, square - 1f) / half, MathF.Pow(y / rise, square - 1f) / rise));
            if (i > 0) gone[i] = gone[i - 1] + (points[i] - points[i - 1]).Length();
        }
    }

    /// <summary>The place and the way in, 0 to 1 of the length.</summary>
    public (Vector2 P, Vector2 N) At(float t)
    {
        float want = Math.Clamp(t, 0f, 1f) * Length; int i = Array.BinarySearch(gone, want); if (i < 0) i = ~i; i = Math.Clamp(i, 1, gone.Length - 1);
        float k = (want - gone[i - 1]) / MathF.Max(1e-6f, gone[i] - gone[i - 1]); return (Vector2.Lerp(points[i - 1], points[i], k), Vector2.Normalize(Vector2.Lerp(normals[i - 1], normals[i], k)));
    }
}

/// <summary>
/// The screening room, with the two passages that lead to it. Seven arches one inside the other, in the colours of a
/// sky before sunrise: night over the last rows, gold at the screen. In every step between them hides a line of light.
/// </summary>
sealed class Hall : Builder
{
    const float Spring = CinemaPlan.ArchSpring, AX = CinemaPlan.AisleX, AH = CinemaPlan.AisleHalf, Under = CinemaPlan.BalconyUnder, Edge = CinemaPlan.BalconyEdge;
    static readonly CinemaPlan.Arch[] A = CinemaPlan.Arches;
    static readonly Vector4[] Sky = [Rgb(82, 94, 148), Rgb(126, 110, 168), Rgb(184, 128, 162), Rgb(224, 152, 146), Rgb(238, 176, 134), Rgb(242, 200, 144), Rgb(240, 200, 130)];
    static readonly Vector4[] Dawn = [Rgb(120, 134, 255), Rgb(178, 124, 255), Rgb(255, 118, 186), Rgb(255, 126, 104), Rgb(255, 152, 76), Rgb(255, 184, 96)];
    static readonly Vector4 Silk = Rgb(24, 74, 86), Seats = Rgb(168, 18, 30), Ground = Rgb(74, 18, 28);
    readonly Profile[] shape = A.Select(a => new Profile(a.Half, a.Top, Spring, a.Square)).ToArray();

    public Hall(Model model, List<Lamp> lamps, Art art) : base(model, lamps, art, Zone.Hall) { }

    public void Build()
    {
        m.Zone = Zone.Hall;
        for (int i = 0; i < A.Length; i++) Arch(i);
        for (int i = 0; i + 1 < A.Length; i++) Step(i);
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < A.Length; i++) Wall(i, s);
        Stars(); Floors(); foreach (int s in new[] { -1, 1 }) { Aisle(s); Passage(s); }
        AllSeats(); BackWall(); Balcony(); StageAndScreen(); Curtain(); Valance();
    }

    /// <summary>The slope the rows and the aisles go down by.</summary>
    static float Slope(float z) => Math.Clamp(D - (z - CinemaPlan.Terraces) * CinemaPlan.RowDrop / CinemaPlan.RowPitch, 0f, D);
    static float Rail(float z) => Slope(z) + 1.45f;

    /// <summary>A narrow lamp from a to b that shines one way.</summary>
    void Strip(Vector3 a, Vector3 b, Vector3 facing, float half, Vector4 color, float power, Lamp.Group group = Lamp.Group.House)
    {
        var u = (b - a) / 2f; var v = Vector3.Normalize(Vector3.Cross(facing, u)) * half; lamps.Add(Lamp.Panel(zone, (a + b) / 2f, u, v, L(color, power)).As(group));
    }

    // ---- arches ----

    void Arch(int i)
    {
        var a = A[i]; var p = shape[i]; float z0 = a.From, z1 = a.To, length = p.Length, deep = z1 - z0; const int around = 56; float tile;
        On(i == 6 ? Mat.Brass : Mat.Plaster, i == 6 ? OldGold : Sky[i]); tile = 1f / Model.Tile[m.Mat];
        m.Chart = m.NewBent("arch " + i, length, deep, i == 0 ? 4f : 6f, (u, v) => { var (q, n) = p.At(u); return (new(q.X, q.Y, z0 + deep * v), new(n.X, n.Y, 0f)); });
        void Band(float s0, float s1, float za, float zb, float off, bool chart)
        {
            Model.Corner C(float s, float z) { var (q, n) = p.At(s); return new(new(q.X + n.X * off, q.Y + n.Y * off, z), new(n.X, n.Y, 0f), new(s * length * tile, z * tile), new(s, (z - z0) / deep)); }
            var way = p.At((s0 + s1) / 2f).N; m.Quad(C(s0, za), C(s1, za), C(s1, zb), C(s0, zb), new(way.X, way.Y, 0f)); _ = chart;
        }
        for (int k = 0; k < around; k++) Band(k / (float)around, (k + 1f) / around, z0, z1, 0f, true);
        // Lines of gold along the edges: three close together at the back, one towards the light
        var map = m.Chart; On(Mat.Brass, i == 6 ? Gold : OldGold); m.Chart = map; tile = 1f / Model.Tile[Mat.Brass];
        var lines = i == 6 ? new[] { 0.12f, 0.36f, 0.6f, 0.84f, 1.08f, 1.32f } : deep > 8f ? [6.9f, 7.15f, 7.4f, 8.6f] : deep > 5.5f ? [0.45f, 0.7f, 0.95f, 3.1f] : [0.4f, 0.62f, 0.84f];
        m.LetsLightBy = true; foreach (float d in lines) for (int k = 0; k < around; k++) Band(k / (float)around, (k + 1f) / around, z0 + d, z0 + d + (i == 6 ? 0.12f : 0.07f), 0.012f, true);
        m.Chart = null; m.LetsLightBy = false;
        // Where the wall ends and the arch begins
        On(Mat.Brass, Gold); foreach (int s in new[] { -1, 1 }) { var n = X * -s; var from = new Vector3(s * a.Half, Spring, s < 0 ? z0 : z1); var to = new Vector3(s * a.Half, Spring, s < 0 ? z1 : z0); Vector2[] shape = [new(0f, -0.26f), new(0.03f, -0.24f), new(0.04f, -0.16f), new(0.10f, -0.11f), new(0.13f, -0.02f), new(0.13f, 0.04f), new(0.05f, 0.09f), new(0f, 0.1f)]; m.Moulding([from, to], false, Y, _ => n, shape); if (i > 0) m.Fill(Outline.Of(shape), p => new(s * (a.Half - p.X), Spring + p.Y, z0), -Z); }
    }

    /// <summary>From one arch to the next, smaller one: a trough with a line of light, behind a lip of gold.</summary>
    void Step(int i)
    {
        Profile outer = shape[i], inner = shape[i + 1]; float z = A[i].To; const int around = 56; const float lip = 0.42f; float wide = 0.75f, length = inner.Length;
        On(Mat.Plaster, Sky[i]); float tile = 1f / Model.Tile[Mat.Plaster];
        m.Chart = m.NewBent("step " + i, length, wide, 6f, (u, v) => { var p = Vector2.Lerp(outer.At(u).P, inner.At(u).P, v); return (new(p.X, p.Y, z), -Z); });
        for (int k = 0; k < around; k++) { Model.Corner C(float s, float v) { var p = Vector2.Lerp(outer.At(s).P, inner.At(s).P, v); return new(new(p.X, p.Y, z), -Z, new(s * length * tile, v * wide * tile), new(s, v)); } float a = k / (float)around, b = (k + 1f) / around; m.Quad(C(a, 0f), C(b, 0f), C(b, 1f), C(a, 1f), -Z); }
        m.Chart = null;
        // The lip: a band around the smaller opening, with a round edge
        On(Mat.Brass, OldGold); m.Split = 0f; var edge = new List<Vector3>(); var ways = new List<Vector3>(); void Point(float x, float y, Vector3 n) { edge.Add(new(x, y, z - lip)); ways.Add(n); } float low = Rail(z) + 0.02f; Point(A[i + 1].Half, low, -X); Point(A[i + 1].Half, (low + Spring) / 2f, -X); for (int k = 0; k <= around; k++) { var (p, n) = inner.At(k / (float)around); Point(p.X, p.Y, new(n.X, n.Y, 0f)); } Point(-A[i + 1].Half, (low + Spring) / 2f, X); Point(-A[i + 1].Half, low, X);
        m.Tube(edge, 0.055f, 8, false, true); float gone = 0f; m.BothSides(() => { for (int k = 0; k + 1 < edge.Count; k++) { Vector3 a = edge[k], b = edge[k + 1], d = Z * lip; float ta = gone * 2f; gone += (b - a).Length(); float tb = gone * 2f; Model.Corner C(Vector3 p, Vector3 n, float t) => new(p, n, new(t, p.Z * 2f)); m.Quad(C(a, ways[k], ta), C(b, ways[k + 1], tb), C(b + d, ways[k + 1], tb), C(a + d, ways[k], ta), ways[k] + ways[k + 1]); } }); m.Split = 1.4f;
        // The light in it. At the sides it goes down to the panelling
        var tone = Dawn[i]; const int pieces = 18; Vector3 On1(float s) { var (p, n) = inner.At(s); return new(p.X - n.X * 0.17f, p.Y - n.Y * 0.17f, z - 0.13f); }
        for (int k = 0; k < pieces; k++) { var n = inner.At((k + 0.5f) / pieces).N; Strip(On1(k / (float)pieces), On1((k + 1f) / pieces), Vector3.Normalize(new(-n.X * 0.6f, -n.Y * 0.6f, -0.8f)), 0.05f, tone, i == 0 ? 44f : 34f); }
        foreach (int s in new[] { -1, 1 }) { float x = s * (A[i + 1].Half + 0.17f); Strip(new(x, low + 0.1f, z - 0.13f), new(x, Spring, z - 0.13f), Vector3.Normalize(new(s * 0.6f, 0f, -0.8f)), 0.05f, tone, 26f); }
        // Beside the opening, below the arch: the wall between the wider part and the narrower one
        foreach (int s in new[] { -1, 1 }) { float x0 = A[i + 1].Half, x1 = A[i].Half, foot = Slope(z) - 0.05f, rail = Rail(z); var from = new Vector3(s > 0 ? x0 : -x1, 0f, z); On(Mat.Plaster, Model.Dim(Sky[i], 0.8f)); m.Panel("step side", from + Y * rail, X * (x1 - x0), Y * (Spring - rail), 12f); On(Mat.Walnut, DarkWalnut); m.Panel("step foot", from + Y * foot, X * (x1 - x0), Y * (rail - foot), 10f); On(Mat.Brass, Gold); m.Box(new(from.X, rail - 0.03f, z - lip - 0.05f), new(from.X + x1 - x0, rail + 0.02f, z), 0.008f); }
        // Lamps set into the arch, down on the seats
        if (i < 5) foreach (float at in new[] { 0.27f, 0.4f, 0.6f, 0.73f })
        {
            float zc = i == 0 ? 8.1f : A[i].From + 2.0f; var (p, n2) = outer.At(at); var n = new Vector3(n2.X, n2.Y, 0f); var c = new Vector3(p.X, p.Y, zc); On(Mat.Brass, Gold); m.Lathe(c, n, [new(0.24f, 0f), new(0.24f, 0.03f), new(0.17f, 0.05f), new(0.15f, 0.02f)], 20); m.Split = 0f; m.Shining(WarmGlow, 1.8f, Shine.House); m.Lathe(c, n, [new(0.16f, 0.02f), new(0f, 0.03f)], 16); m.Split = 1.4f; m.Halo(c + n * 0.08f, 0.5f, WarmGlow, 0.3f, Shine.House); lamps.Add(Lamp.Spot(zone, c + n * 0.08f, Vector3.Normalize(new Vector3(p.X * 0.62f, Slope(zc), zc + 0.6f) - c), 18f, 46f, L(Rgb(255, 214, 160), 62f), 0.12f));
        }
    }

    // ---- walls ----

    void Wall(int i, int s)
    {
        var a = A[i]; float x = s * a.Half, z0 = a.From, z1 = a.To; var n = X * -s; var right = Right(n); var origin = new Vector3(x, 0f, right.Z > 0f ? z0 : z1);
        float foot = Slope(z1) - 0.05f; var chart = m.NewChart("wall " + i, origin + Y * foot, right * (z1 - z0), Y * (Spring - foot), n, i == 0 ? 7f : 9f);
        var cuts = new List<float> { z0 }; foreach (float k in new[] { CinemaPlan.Terraces, CinemaPlan.FrontRowEnd }) if (k > z0 && k < z1) cuts.Add(k); cuts.Add(z1);
        // Between two lines that go along the wall
        void Band(Mat mat, Vector4 tint, Func<float, float> low, Func<float, float> high, float off, float from, float to)
        {
            On(mat, tint); m.Chart = chart; foreach (var (p, q) in cuts.Zip(cuts.Skip(1))) { float c = MathF.Max(p, from), d = MathF.Min(q, to); if (d - c < 0.01f) continue; Vector3 V(float y, float z) => new(x - s * off, y, z); m.Flat(V(low(c), c), V(low(d), d), V(high(d), d), V(high(c), c), n); } m.Chart = null;
        }
        void Line(Mat mat, Vector4 tint, Func<float, float> y, float w, float h, float from, float to) { On(mat, tint); foreach (var (p, q) in cuts.Zip(cuts.Skip(1))) { float c = MathF.Max(p, from), d = MathF.Min(q, to); if (d - c > 0.01f) m.Beam(new(x - s * w / 2f, y(c), c), new(x - s * w / 2f, y(d), d), w, h); } }
        void Upright(float z, float y0, float y1, float w, float d) => m.Box(new(MathF.Min(x, x - s * d), y0, z - w / 2f), new(MathF.Max(x, x - s * d), y1, z + w / 2f), 0f, Model.Side.All & ~(Model.Side.Top | Model.Side.Bottom));
        bool door = i == 4, organ = i == 5; float dz = 35.4f, dh = 2.35f, dw = 0.95f;
        if (i < 6) Band(Mat.Walnut, Walnut, _ => foot, Rail, 0f, z0, z1);
        Band(i == 6 ? Mat.Brass : Mat.Plaster, i == 6 ? OldGold : Model.Dim(Sky[i], 0.62f), z => i == 6 ? foot : Rail(z), _ => Spring, 0f, z0, z1); if (i == 6) return;
        foreach (var (from, to) in door ? new[] { (z0, dz - dw - 0.1f), (dz + dw + 0.1f, z1) } : [(z0, z1)]) { Line(Mat.Walnut, DarkWalnut, z => Rail(z) - 0.03f, 0.07f, 0.09f, from, to); Line(Mat.Brass, Gold, z => Rail(z) + 0.03f, 0.05f, 0.03f, from, to); Line(Mat.Brass, OldGold, z => Rail(z) - 1.1f, 0.02f, 0.02f, from, to); }
        On(Mat.Brass, OldGold); int strips = Math.Max(1, (int)MathF.Round((z1 - z0) / 1.2f)); for (int k = 1; k < strips; k++) { float z = z0 + (z1 - z0) * k / strips; if (door && MathF.Abs(z - dz) < dw + 0.2f) continue; Upright(z, Rail(z) - 1.1f, Rail(z) - 0.08f, 0.03f, 0.018f); }
        if (organ) { Organ(x, n, right); return; }
        // Silk in frames of gold, and a big fan of light in the middle of each
        var fields = i == 0 ? new[] { (0.45f, 5.7f), (6.75f, 10.6f) } : [(z0 + 0.5f, z1 - 0.62f)];
        foreach (var (f, t) in fields)
        {
            float High(float z) => Spring - 0.62f; float Low(float z) => MathF.Max(Rail(z) + 0.32f, door ? 3.35f : 0f); Band(Mat.Damask, Silk, Low, High, 0.012f, f, t);
            foreach (float o in new[] { 0f, 0.12f }) { Line(Mat.Brass, o > 0f ? OldGold : Gold, z => Low(z) + o, o > 0f ? 0.022f : 0.045f, o > 0f ? 0.02f : 0.05f, f + o, t - o); Line(Mat.Brass, o > 0f ? OldGold : Gold, z => High(z) - o, o > 0f ? 0.022f : 0.045f, o > 0f ? 0.02f : 0.05f, f + o, t - o); On(Mat.Brass, o > 0f ? OldGold : Gold); foreach (float z in new[] { f + o, t - o }) Upright(z, Low(z) + o, High(z) - o, o > 0f ? 0.02f : 0.05f, o > 0f ? 0.022f : 0.045f); }
            float zc = (f + t) / 2f, h = i == 0 && f < 1f ? 1.0f : 1.7f; Fan(new(x - s * 0.02f, (Low(zc) + High(zc)) / 2f - h * 0.08f, zc), n, h, i == 0 && f < 1f ? 6f : 8f);
        }
        if (door) ExitDoor(new(x, 0f, dz), n, dw, dh);
        // A loudspeaker near the front of each arch
        if (i < 5) { var c = new Vector3(x - s * 0.2f, Spring + 0.62f, z1 - 1.5f); On(Mat.Paint, Rgb(14, 14, 16, 0.7f)); var tilt = Vector3.Normalize(new(-s, -0.32f, 0f)); var up = Vector3.Normalize(new(-s * 0.32f, 1f, 0f)); m.Oriented(c, Z, up, tilt, new(0.24f, 0.36f, 0.17f), 0.015f); On(Mat.Paint, Rgb(34, 34, 38, 0.5f)); m.Oriented(c + tilt * 0.172f, Z, up, tilt, new(0.21f, 0.33f, 0.004f), 0f, Model.Side.All & ~Model.Side.Back); }
    }

    /// <summary>The wall lamps of the hall: like the others, but tall, and they go out with the house lights.</summary>
    void Fan(Vector3 at, Vector3 n, float h, float power)
    {
        Sconce(at, n, h, power, null, Shine.House); var right = Right(n); On(Mat.Brass, Gold);
        for (int k = -3; k <= 3; k++) { float a = k * 0.36f; var d = right * MathF.Sin(a) + Y * MathF.Cos(a); var c = at + Y * h * 0.3f + n * 0.012f; m.Beam(c + d * h * 0.46f, c + d * h * (0.74f - 0.035f * MathF.Abs(k)), 0.03f, 0.024f); }
    }

    void Organ(float x, Vector3 n, Vector3 right)
    {
        // Fins of gold that grow towards the middle, light behind them
        const float zc = 40.45f; const int half = 7; const float step = 0.28f; float foot = 1.55f; float Top(int k) => Spring - 0.35f - 0.052f * k * k;
        m.Split = 0f; for (int k = -half; k < half; k++) { m.Shining(Dawn[5], 0.62f, Shine.House); var at = new Vector3(x, 0f, zc) + n * 0.03f; float a = k * step + 0.05f, b = (k + 1) * step - 0.05f; Vector3 V(float r, float y) => at + right * r + Y * y; m.OwnUv = null; const int rows = 4; for (int j = 0; j < rows; j++) { Model.Corner C(float r, float top, float t) => new(V(r, foot + (top - foot) * t), n, new(0f, 0.95f - 0.72f * MathF.Pow(t, 0.8f))); float t0 = j / (float)rows, t1 = (j + 1f) / rows, ha = Top(k) - 0.12f, hb = Top(k + 1) - 0.12f; m.Quad(C(a, ha, t0), C(b, hb, t0), C(b, hb, t1), C(a, ha, t1), n); } } m.Split = 1.4f;
        m.Split = 0.4f; On(Mat.Brass, Gold); for (int k = -half; k <= half; k++) { var c = new Vector3(x, 0f, zc) + right * (k * step) + n * 0.1f; float top = Top(k); m.Oriented(c + Y * ((foot + top) / 2f), right, Y, n, new(0.05f, (top - foot) / 2f, 0.1f), 0.015f); m.Ball(c + Y * (top + 0.04f) + n * 0.05f, 0.055f, 10, 6); } m.Split = 1.4f;
        m.Oriented(new Vector3(x, foot - 0.06f, zc) + n * 0.12f, right, Y, n, new(half * step + 0.14f, 0.07f, 0.13f), 0.02f); foreach (float y in new[] { 2.6f, 4.2f }) m.Oriented(new Vector3(x, y, zc) + n * 0.222f, right, Y, n, new(half * step + 0.04f, 0.03f, 0.02f), 0.008f);
        lamps.Add(Lamp.Panel(zone, new Vector3(x, 3.9f, zc) + n * 0.3f, right * (half * step * 0.8f), Vector3.Cross(n, right) * 2f, L(Dawn[5], 1.1f)));
    }

    void ExitDoor(Vector3 foot, Vector3 n, float half, float h, float sign = 0f, float before = 0.1f)
    {
        var right = Right(n); Vector3 At(float x, float y, float d) => foot + right * x + Y * y + n * d; On(Mat.Noir); foreach (int e in new[] { -1, 1 }) m.Oriented(At(e * (half + 0.088f), (h + 0.18f) / 2f, 0.04f), right, Y, n, new(0.092f, (h + 0.18f) / 2f, 0.05f), 0.012f); m.Oriented(At(0f, h + 0.088f, 0.04f), right, Y, n, new(half, 0.092f, 0.05f), 0.012f);
        foreach (int e in new[] { -1, 1 }) { On(Mat.Walnut, DarkWalnut); m.Oriented(At(e * half / 2f, h / 2f, 0.02f), right, Y, n, new(half / 2f - 0.006f, h / 2f, 0.03f), 0.008f); On(Mat.Brass, Gold); m.Oriented(At(e * half / 2f, 1.05f, 0.09f), right, Y, n, new(half / 2f - 0.1f, 0.03f, 0.02f), 0.01f); foreach (float o in new[] { -1f, 1f }) m.Oriented(At(e * half / 2f + o * (half / 2f - 0.13f), 1.05f, 0.06f), right, Y, n, new(0.02f, 0.05f, 0.03f)); m.Oriented(At(e * half / 2f, 0.14f, 0.052f), right, Y, n, new(half / 2f - 0.05f, 0.11f, 0.004f)); }
        ExitSign(At(0f, sign > 0f ? sign : h + 0.46f, before), n);
    }

    void ExitSign(Vector3 at, Vector3 n)
    {
        var right = Right(n); On(Mat.Paint, Rgb(16, 16, 18, 1.2f)); m.Oriented(at - n * 0.03f, right, Y, n, new(0.33f, 0.18f, 0.05f), 0.012f); Print("exit", at + n * 0.023f, right, Y, 0.28f, 0.95f); m.Halo(at + n * 0.04f, 0.6f, Rgb(255, 40, 30), 0.12f, Shine.Steady, 0f, n); lamps.Add(Lamp.Panel(zone, at + n * 0.08f, right * 0.26f, Vector3.Cross(n, right) * 0.12f, L(NeonRed, 1.6f)).As(Lamp.Group.Always));
    }

    void Stars()
    {
        for (int i = 0; i < 190; i++) { int arch = i % 3 == 0 ? 1 : 0; float s = 0.12f + 0.76f * Model.Random(i, 61), z = arch == 0 ? 6.6f + 4.2f * Model.Random(i, 62) : A[1].From + 1.2f + 5.2f * Model.Random(i, 62); var (p, n) = shape[arch].At(s); float size = 0.035f + 0.075f * MathF.Pow(Model.Random(i, 63), 3f); m.Halo(new(p.X + n.X * 0.05f, p.Y + n.Y * 0.05f, z), size, i % 5 == 0 ? Rgb(255, 214, 170) : Rgb(214, 226, 255), 0.9f, Shine.Twinkle, Model.Random(i, 64)); }
    }

    // ---- floors ----

    void Panelled(string name, Mat mat, Vector4 tint, float x0, float x1, float z0, float z1, float y, float density) { On(mat, tint); m.Panel(name, new(x0, y, z0), X * (x1 - x0), Z * (z1 - z0), density); }

    void Floors()
    {
        const float mid = CinemaPlan.MiddleHalf, side = CinemaPlan.SideFrom, T = CinemaPlan.Terraces, F = CinemaPlan.FrontRowEnd; float h0 = A[0].Half;
        Panelled("back", Mat.Carpet, Vector4.One, -h0, h0, 0f, T, D, 9f);
        for (int row = 0; row < CinemaPlan.Rows; row++)
        {
            float z = CinemaPlan.RowZ(row), y = CinemaPlan.RowY(row), wall = CinemaPlan.ArchAt(z + 0.1f).Half + 0.05f; Panelled("row", Mat.Pile, Ground, -mid, mid, z, z + CinemaPlan.RowPitch, y, 8f); Panelled("row", Mat.Pile, Ground, side, wall, z, z + CinemaPlan.RowPitch, y, 8f); Panelled("row", Mat.Pile, Ground, -wall, -side, z, z + CinemaPlan.RowPitch, y, 8f);
            float next = row + 1 < CinemaPlan.Rows ? CinemaPlan.RowY(row + 1) : 0f, e = z + CinemaPlan.RowPitch; foreach (var (a, b) in new[] { (-mid, mid), (side, wall), (-wall, -side) }) { On(Mat.Pile, Ground); m.Flat(new(b, next, e), new(a, next, e), new(a, y, e), new(b, y, e), Z); On(Mat.Brass, OldGold); m.Box(new(a - 0.002f, y - 0.035f, e - 0.03f), new(b + 0.002f, y + 0.004f, e + 0.006f), 0f, Model.Side.Top | Model.Side.Front | Model.Side.Left | Model.Side.Right); }
        }
        // Down at the front: carpet again, and a border along the stage
        float w = A[4].Half; On(Mat.Carpet); m.Panel("front", new(-w, 0f, F), X * (2f * w), Z * (CinemaPlan.StageFront - F), 10f);
        On(Mat.Brass, Gold); Inlay(new(-w, F + 0.35f), new(w, F + 0.35f), 0f, 0.05f); Inlay(new(-w, 41.1f), new(w, 41.1f), 0f, 0.05f); Inlay(new(-w, 41.25f), new(w, 41.25f), 0f, 0.02f);
        // The wall behind the last row, to lean on
        foreach (var (a, b) in new[] { (-mid, mid), (side, h0), (-h0, -side) }) { float z0 = T - 0.12f, z1 = T + 0.06f, h = D + 1.35f; On(Mat.Walnut, Walnut); m.Box(new(a, D, z0), new(b, h - 0.04f, z1), 0.012f); On(Mat.Noir); m.Box(new(a, D, z0 - 0.012f), new(b, D + 0.14f, z0), 0f, Model.Side.All & ~(Model.Side.Front | Model.Side.Bottom)); On(Mat.Leather, Rgb(120, 20, 30)); m.Tube([new(a - 0.003f, h - 0.02f, (z0 + z1) / 2f), new(b + 0.003f, h - 0.02f, (z0 + z1) / 2f)], 0.095f, 10, false, true); On(Mat.Brass, Gold); m.Box(new(a, D + 1.12f, z0 - 0.015f), new(b, D + 1.15f, z0), 0f, Model.Side.All & ~Model.Side.Front); int n = (int)((b - a) / 1.3f); for (int k = 0; k <= n; k++) m.Box(new(a + (b - a) * k / n - 0.02f, D + 0.14f, z0 - 0.015f), new(a + (b - a) * k / n + 0.02f, D + 1.12f, z0), 0f); }
    }

    void Aisle(int s)
    {
        float x = s * AX, from = CinemaPlan.RampFrom, to = CinemaPlan.RampTo; Panelled("aisle", Mat.Carpet, Vector4.One, x - AH, x + AH, CinemaPlan.Terraces, from, D, 10f);
        On(Mat.Carpet); m.Chart = m.NewChart("ramp", new(x - AH, D, from), X * (2f * AH), new(0f, -D, to - from), Vector3.Normalize(new(0f, to - from, D)), 11f); m.Flat(new(x - AH, D, from), new(x + AH, D, from), new(x + AH, 0f, to), new(x - AH, 0f, to), Vector3.Normalize(new(0f, to - from, D))); m.Chart = null;
        foreach (int e in new[] { -1, 1 })
        {
            float ex = x + e * AH; On(Mat.Brass, Gold); m.Beam(new(ex - e * 0.04f, D + 0.006f, CinemaPlan.Terraces), new(ex - e * 0.04f, D + 0.006f, from), 0.06f, 0.014f, 0f, false); m.Beam(new(ex - e * 0.04f, D + 0.006f, from), new(ex - e * 0.04f, 0.006f, to), 0.06f, 0.014f, 0f, false);
            // The ramp is a slope, the rows are steps: what stands out between them, on one side or the other
            for (int row = 0; row <= CinemaPlan.Rows; row++)
            {
                float start = CinemaPlan.Terraces + row * CinemaPlan.RowPitch, za = MathF.Max(start, from), zb = MathF.Min(start + CinemaPlan.RowPitch, to), y = row < CinemaPlan.Rows ? CinemaPlan.RowY(row) : 0f; if (zb <= za) continue;
                float zero = from + (D - y) * CinemaPlan.RowPitch / CinemaPlan.RowDrop, cut = Math.Clamp(zero, za, zb); On(Mat.Walnut, DarkWalnut); m.Split = 0f; Vector3 V(float yy, float z) => new(ex, yy, z);
                if (cut - za > 0.01f) m.Flat(V(y, za), V(y, cut), V(CinemaPlan.RampY(cut), cut), V(CinemaPlan.RampY(za), za), X * e);        // the ramp is higher: seen from the row
                if (zb - cut > 0.01f && row < CinemaPlan.Rows) m.Flat(V(CinemaPlan.RampY(cut), cut), V(CinemaPlan.RampY(zb), zb), V(y, zb), V(y, cut), X * -e);  // the row is higher: seen from the aisle
                m.Split = 1.4f;
            }
        }
    }

    // ---- seats ----

    void AllSeats()
    {
        for (int row = 0; row < CinemaPlan.Rows + CinemaPlan.BalconyRows; row++) Row(CinemaPlan.RowZ(row), CinemaPlan.RowY(row), CinemaPlan.SeatsAside(row));
        void Row(float z, float y, int aside)
        {
            float p = CinemaPlan.SeatPitch, left = -CinemaPlan.SeatsMiddle * p / 2f, side = CinemaPlan.SideFrom + 0.1f;
            foreach (var (from, count, ends) in new[] { (left, CinemaPlan.SeatsMiddle, 3), (side, aside, 1), (-side - aside * p, aside, 2) })
            {
                for (int i = 0; i < count; i++) Seat(new(from + (i + 0.5f) * p, y, z));
                for (int i = 0; i <= count; i++) { bool end = i == 0 && (ends & 1) != 0 || i == count && (ends & 2) != 0; Arm(new(from + i * p, y, z), end ? (i == 0 ? -1 : 1) : 0); }
            }
        }
        // What people leave behind
        for (int i = 0; i < 26; i++) { var seat = CinemaPlan.Seats[(int)(Model.Random(i, 71) * (CinemaPlan.Seats.Length - 1))]; var at = new Vector3(seat.X + 0.52f, seat.Y + 0.672f, seat.Z - 0.02f); if (MathF.Abs(MathF.Abs(at.X) - AX) < AH + 0.35f) continue; var s = new Spot(at, -Z).Turn(i * 77f); if (i % 3 == 0) Bucket(s, 0.075f, 0.15f, i % 2 == 0 ? 34 : 0, 0.0175f, i * 50, 20); else Drink(s, 0.042f, 0.15f, true, 18); }
    }

    // Across the back of a seat: its columns, from the left. The rim has a corner at each, so that nothing gapes between velvet and wood.
    static readonly float[] Columns = [-1f, -0.975f, -0.93f, -0.845f, -0.59f, -0.196f, 0.196f, 0.59f, 0.845f, 0.93f, 0.975f, 1f];
    const float BackHalf = 0.47f, BackFoot = 0.36f, ShellFoot = 0.30f;
    /// <summary>How high the back goes at a place across it: like a shell.</summary>
    static float RimTop(float x) => 0.93f + 0.338f * MathF.Pow(MathF.Max(0f, 1f - MathF.Pow(MathF.Abs(x), 2.6f)), 1f / 2.6f);
    /// <summary>The velvet from its foot to the top: how far up, and how far forward.</summary>
    static readonly Vector2[] BackLine = [new(0f, 0.45f), new(0.244f, 0.405f), new(0.51f, 0.36f), new(0.732f, 0.315f), new(0.865f, 0.28f), new(0.948f, 0.25f), new(1f, 0.19f)];

    /// <summary>The wooden shell leans back.</summary>
    static float Behind(float y) => 0.315f - 0.17f * (y - 0.3f);

    void Seat(Vector3 o)
    {
        m.Split = 0f; On(Mat.Velvet, Seats); const float hw = 0.455f;
        // The cushion: lower at its edges, round at the front, closed below and behind
        Vector2[] sit = [new(0.40f, 0.405f), new(0.62f, 0.425f), new(0.88f, 0.45f), new(1.0f, 0.44f), new(1.055f, 0.385f), new(1.045f, 0.30f), new(0.99f, 0.27f)]; float[] cols = [-1f, -0.86f, 0f, 0.86f, 1f];
        Vector3 S(int c, int r) => o + new Vector3(cols[c] * hw, sit[r].Y - (MathF.Abs(cols[c]) > 0.95f ? 0.045f : c == 2 ? -0.012f : 0f), sit[r].X); Grid(cols.Length, sit.Length, S, 2.6f);
        On(Mat.Paint, Rgb(26, 24, 26, 1.2f)); Vector3 Low(int c) => o + new Vector3(cols[c] * hw, 0.225f, 0.40f); for (int c = 0; c + 1 < cols.Length; c++) { m.Flat(Low(c), Low(c + 1), S(c + 1, sit.Length - 1), S(c, sit.Length - 1), -Y); m.Flat(Low(c), Low(c + 1), S(c + 1, 0), S(c, 0), -Z); }
        On(Mat.Velvet, Seats); foreach (int c in new[] { 0, cols.Length - 1 }) for (int r = 0; r + 1 < sit.Length; r++) { var n = X * MathF.Sign(cols[c]); Model.Corner C(Vector3 p) => new(p, n, new(p.Z * 2.6f, p.Y * 2.6f)); m.Three(C(Low(c)), C(S(c, r)), C(S(c, r + 1)), n); }
        // The back: five channels that open like a shell
        Vector3 B(int c, int k)
        {
            // Never closer to the shell behind it than the brass between the two is wide
            float x = Columns[c], f = k / (BackLine.Length - 1f), y = BackFoot + (RimTop(x) - BackFoot) * BackLine[k].X; return o + new Vector3(x * BackHalf, y, MathF.Max(BackLine[k].Y - MathF.Pow(MathF.Abs(x), 4f) * 0.05f * (1f - f), Behind(y) + (f < 1f ? 0.055f : 0.04f)));
        }
        for (int c = 0; c + 1 < Columns.Length; c++) for (int r = 0; r + 1 < BackLine.Length; r++)
        {
            Vector3 p = B(c, r), q = B(c + 1, r), d = B(c, r + 1), e = B(c + 1, r + 1), n = Vector3.Normalize(Vector3.Cross(d - p, q - p)); if (n.Z < 0f) n = -n; Vector3 low = Slant(r), high = Slant(r + 1);
            // Seams where one channel meets the next: there the cloth dips in
            Vector3 N(int at, bool left, Vector3 k) => at switch { 0 => Vector3.Normalize(k - X * 0.8f), 11 => Vector3.Normalize(k + X * 0.8f), 1 => Vector3.Normalize(k - X * 0.5f), 10 => Vector3.Normalize(k + X * 0.5f), 2 => Vector3.Normalize(k - X * 0.15f), 9 => Vector3.Normalize(k + X * 0.15f), _ => Vector3.Normalize(k + X * (left ? -0.6f : 0.6f)) };
            const float t = 2.6f; float u0 = (Columns[c] + 1f) / 2f, u1 = (Columns[c + 1] + 1f) / 2f; m.Quad(new(p, N(c, true, low), new(u0 * t, r * 0.4f)), new(q, N(c + 1, false, low), new(u1 * t, r * 0.4f)), new(e, N(c + 1, false, high), new(u1 * t, r * 0.4f + 0.4f)), new(d, N(c, true, high), new(u0 * t, r * 0.4f + 0.4f)), n);
        }
        // Its shell of walnut, seen from behind
        Vector3 K(float x, float y) => o + new Vector3(x * BackHalf, y, Behind(y)); var bn = Vector3.Normalize(new(0f, -0.17f, -1f)); int last = Columns.Length - 1;
        On(Mat.Walnut, Rgb(112, 62, 34, 1.15f)); for (int k = -1; k < last / 2; k++) { float x0 = k < 0 ? 1f : -Columns[k], x1 = -Columns[k + 1], y0 = k < 0 ? ShellFoot : RimTop(x0), y1 = RimTop(x1); Model.Corner C(float x, float y) => new(K(x, y), Vector3.Normalize(bn + X * (x * BackHalf * 0.5f)), new(x * BackHalf * 0.62f, y * 0.62f)); m.Quad(C(-x0, y0), C(-x1, y1), C(x1, y1), C(x0, y0), bn); }
        // And the edge between the two, of brass: from corner to corner of both
        On(Mat.Brass, OldGold); foreach (int s in new[] { -1, 1 }) { int c = s < 0 ? 0 : last; m.Flat(K(s, ShellFoot), K(s, BackFoot), B(c, 0), B(c, 0) - Y * (BackFoot - ShellFoot), X * s); for (int r = 0; r + 1 < BackLine.Length; r++) m.Flat(K(s, B(c, r).Y - o.Y), K(s, B(c, r + 1).Y - o.Y), B(c, r + 1), B(c, r), X * s); }
        var low0 = Y * (BackFoot - ShellFoot); m.Flat(K(-1f, ShellFoot), K(1f, ShellFoot), B(last, 0) - low0, B(0, 0) - low0, -Y); foreach (int c in new[] { 0, 1, last - 2, last - 1 }) m.Flat(B(c, 0) - low0, B(c + 1, 0) - low0, B(c + 1, 0), B(c, 0), Z);
        Vector3 Out(int c) { Vector2 P(int i) => new(Columns[i] * BackHalf, RimTop(Columns[i])); var e = c == 0 ? new Vector2(0f, 1f) : Vector2.Normalize(P(c) - P(c - 1)); e += c == last ? new Vector2(0f, -1f) : Vector2.Normalize(P(c + 1) - P(c)); return Vector3.Normalize(new(-e.Y, e.X, 0f)); }
        for (int c = 0; c < last; c++) { float x0 = Columns[c], x1 = Columns[c + 1]; Vector3 n0 = Out(c), n1 = Out(c + 1); m.Quad(new(K(x0, RimTop(x0)), n0, default), new(K(x1, RimTop(x1)), n1, new(0.5f, 0f)), new(B(c + 1, BackLine.Length - 1), n1, new(0.5f, 0.2f)), new(B(c, BackLine.Length - 1), n0, new(0f, 0.2f)), n0 + n1); }
        m.Split = 1.4f;
    }

    static Vector3 Slant(int k) { Vector2 P(int i) => new(BackLine[i].Y, BackFoot + (1.262f - BackFoot) * BackLine[i].X); var e = P(Math.Min(BackLine.Length - 1, k + 1)) - P(Math.Max(0, k - 1)); return Vector3.Normalize(new(0f, -e.X, e.Y)); }

    /// <summary>A small bent sheet with smooth normals, points given by number.</summary>
    void Grid(int nx, int ny, Func<int, int, Vector3> at, float repeat)
    {
        Vector3 N(int i, int j) { var du = at(Math.Min(nx - 1, i + 1), j) - at(Math.Max(0, i - 1), j); var dv = at(i, Math.Min(ny - 1, j + 1)) - at(i, Math.Max(0, j - 1)); var n = Vector3.Normalize(Vector3.Cross(dv, du)); return n; }
        for (int i = 0; i + 1 < nx; i++) for (int j = 0; j + 1 < ny; j++) { Model.Corner C(int a, int b) => new(at(a, b), N(a, b), new(a / (nx - 1f) * repeat, b / (ny - 1f) * repeat)); m.Quad(C(i, j), C(i + 1, j), C(i + 1, j + 1), C(i, j + 1), N(i, j) + N(i + 1, j + 1)); }
    }

    void Arm(Vector3 o, int end)
    {
        m.Split = 0f; const float w = 0.05f; On(Mat.Paint, Rgb(26, 24, 26, 1.2f)); m.Box(o + new Vector3(-0.022f, 0f, 0.36f), o + new Vector3(0.022f, 0.6f, 0.84f), 0f, Model.Side.Left | Model.Side.Right | Model.Side.Back | Model.Side.Front);
        On(Mat.Walnut, Rgb(134, 78, 44, 1.3f)); Vector2[] cap = [new(0.26f, 0.60f), new(0.26f, 0.655f), new(0.93f, 0.672f), new(0.97f, 0.655f), new(0.975f, 0.62f), new(0.95f, 0.60f)]; for (int k = 0; k < cap.Length; k++) { Vector2 a = cap[k], b = cap[(k + 1) % cap.Length], e = b - a; var n = Vector3.Normalize(new(0f, e.X, -e.Y)); m.Quad(new(o + new Vector3(-w, a.Y, a.X), n, new(0f, a.X)), new(o + new Vector3(w, a.Y, a.X), n, new(0.1f, a.X)), new(o + new Vector3(w, b.Y, b.X), n, new(0.1f, b.X)), new(o + new Vector3(-w, b.Y, b.X), n, new(0f, b.X)), n); } foreach (int s in new[] { -1, 1 }) for (int k = 1; k + 1 < cap.Length; k++) { Model.Corner C(Vector2 p) => new(o + new Vector3(s * w, p.Y, p.X), X * s, new(p.X, p.Y)); m.Three(C(cap[0]), C(cap[k]), C(cap[k + 1]), X * s); }
        if (end != 0)
        {
            // The end of a row: a board with a fan, the row's lamp at its foot
            float x = end * 0.05f; Vector3 E(float y, float z) => o + new Vector3(x + end * 0.03f, y, z); On(Mat.Walnut, Rgb(108, 58, 32, 1.2f)); m.Oriented(o + new Vector3(x, 0.47f, 0.60f), Z, Y, Vector3.Cross(Z, Y), new(0.42f, 0.47f, 0.03f), 0.012f); On(Mat.Brass, Gold); m.Oriented(o + new Vector3(x, 0.95f, 0.60f), Z, Y, Vector3.Cross(Z, Y), new(0.43f, 0.014f, 0.036f), 0.006f);
            for (int k = 0; k <= 6; k++) { float a = MathF.PI * k / 6f; m.Beam(E(0.42f, 0.6f) + new Vector3(end * 0.004f, MathF.Sin(a) * 0.1f, MathF.Cos(a) * 0.1f), E(0.42f, 0.6f) + new Vector3(end * 0.004f, MathF.Sin(a) * 0.42f, MathF.Cos(a) * 0.32f), 0.018f, 0.014f); }
            m.Oriented(E(0.24f, 0.6f), Z, Y, X * end, new(0.1f, 0.05f, 0.012f), 0.006f); m.Shining(WarmGlow, 1.5f, Shine.Aisle); m.Oriented(E(0.235f, 0.6f) + X * (end * 0.0125f), Z, Y, X * end, new(0.075f, 0.022f, 0.002f), 0f, Model.Side.Front); m.Halo(E(0.22f, 0.6f) + X * (end * 0.03f), 0.22f, WarmGlow, 0.3f, Shine.Aisle, 0f, X * end); lamps.Add(Lamp.Disc(zone, E(0.23f, 0.6f) + X * (end * 0.04f), new(end * 0.6f, -0.8f, 0f), 0.05f, L(WarmGlow, 16f)).As(Lamp.Group.Always));
        }
        m.Split = 1.4f;
    }

    // ---- the back ----

    void BackWall()
    {
        float h0 = A[0].Half; const float d = CinemaPlan.PassDoorHalf, h = CinemaPlan.PassDoorHeight; Vector4 Hole(float x, float top) => new(h0 - x - d, 0f, h0 - x + d, top);
        On(Mat.Walnut, Walnut); m.Panel("back foot", new(h0, D, 0f), X * (-2f * h0), Y * 1.25f, 9f, Hole(AX, 1.25f), Hole(-AX, 1.25f)); On(Mat.Damask, Silk); m.Panel("back silk", new(h0, D + 1.25f, 0f), X * (-2f * h0), Y * (Under - D - 1.25f), 9f, Hole(AX, h - 1.25f), Hole(-AX, h - 1.25f));
        On(Mat.Brass, Gold); foreach (var (a, b) in new[] { (-h0, -AX - d - 0.2f), (-AX + d + 0.2f, AX - d - 0.2f), (AX + d + 0.2f, h0) }) { m.Box(new(a, D + 1.23f, 0f), new(b, D + 1.28f, 0.04f), 0.008f, Model.Side.All & ~Model.Side.Back); int n = (int)((b - a) / 1.3f); for (int k = 1; k < n; k++) m.Box(new(a + (b - a) * k / n - 0.015f, D + 0.12f, 0f), new(a + (b - a) * k / n + 0.015f, D + 1.2f, 0.018f), 0f, Model.Side.All & ~Model.Side.Back); }
        // Over the balcony: the wall with the projectionist's windows. Their room stands out from it, and the crown goes around its foot
        const float room = 3.4f, outOf = 0.4f, foot = BackTop - 0.3f, high = 16.1f - foot; On(Mat.Plaster, Model.Dim(Sky[0], 0.75f)); m.Panel("back top", new(h0, BackTop, 0f), X * (-2f * h0), Y * (A[0].Top - BackTop), 5f); m.Panel("booth", new(room, foot, outOf), X * (-2f * room), Y * high, 8f); m.Panel("booth right", new(room, foot, 0f), Z * outOf, Y * high, 8f); m.Panel("booth left", new(-room, foot, outOf), Z * -outOf, Y * high, 8f); m.Panel("booth under", new(-room, foot, 0f), Z * outOf, X * (2f * room), 8f); m.Flat(new(-room, 16.1f, 0f), new(room, 16.1f, 0f), new(room, 16.1f, outOf), new(-room, 16.1f, outOf), Y);
        Vector3[] around = [X, Z, -X]; On(Mat.Brass, Gold); m.Moulding([new(room, BackTop, 0f), new(room, BackTop, outOf), new(-room, BackTop, outOf), new(-room, BackTop, 0f)], false, Y, i => around[i], CrownLine);
        // The crown's top, for spectators
        const float o = 0.14f; foreach (var (xa, xb, za, zb) in new[] { (-h0, -room, 0f, o), (room, h0, 0f, o), (-room - o, -room, o, outOf), (room, room + o, o, outOf), (-room - o, room + o, outOf, outOf + o) }) m.Flat(new(xa, BackTop - 0.001f, za), new(xb, BackTop - 0.001f, za), new(xb, BackTop - 0.001f, zb), new(xa, BackTop - 0.001f, zb), Y);
        foreach (var (x, w, hh) in new[] { (0f, 0.55f, 0.42f), (-2.1f, 0.34f, 0.3f), (2.1f, 0.34f, 0.3f) }) { var c = new Vector3(x, CinemaPlan.ProjectorY, 0.4f); On(Mat.Brass, Gold); m.Tube([c + new Vector3(-w, -hh, 0.02f), c + new Vector3(w, -hh, 0.02f), c + new Vector3(w, hh, 0.02f), c + new Vector3(-w, hh, 0.02f)], 0.035f, 7, true); On(Mat.Paint, Rgb(8, 8, 10)); m.Picture(c + new Vector3(w, -hh, 0.008f), X * (-2f * w), Y * (2f * hh), Vector4.Zero); if (x == 0f) { On(Mat.Paint, Iron); m.Rod(c, c + Z * 0.16f, 0.17f, 16, true); m.Shining(White, 2.4f, Shine.Flicker); m.Lathe(c + Z * 0.162f, Z, [new(0.15f, 0f), new(0f, 0.02f)], 16); } else { m.Shining(Rgb(255, 170, 90), 0.3f); m.Picture(c + new Vector3(w * 0.96f, -hh * 0.96f, 0.012f), X * (-1.92f * w), Y * (1.92f * hh), Vector4.Zero); } On(Mat.Glass); }
        m.Places.Add(("projector", new(0f, CinemaPlan.ProjectorY, CinemaPlan.ProjectorZ), Z, default));
        // The passages' mouths: a pelmet, velvet to both sides, and the way out in red
        foreach (int s in new[] { -1, 1 })
        {
            float cx = s * AX; On(Mat.Brass, Gold); foreach (int e in new[] { -1, 1 }) m.Box(new(MathF.Min(cx + e * d, cx + e * (d + 0.16f)), D, -0.02f), new(MathF.Max(cx + e * d, cx + e * (d + 0.16f)), D + h + 0.16f, 0.09f), 0.02f); m.Box(new(cx - d, D + h, -0.02f), new(cx + d, D + h + 0.16f, 0.09f), 0.02f); Mouth(new(cx, D, -0.2f), Z, d, h, Rgb(140, 14, 26)); ExitSign(new(cx, D + h + 0.52f, 0.12f), Z);
        }
        BalconyWall();
        // Between them, the house's crest and a lamp to each side of it
        var crest = new Vector3(0f, D + 2.55f, 0f); On(Mat.Brass, Gold); m.Lathe(crest, Z, [new(0.98f, 0f), new(0.98f, 0.06f), new(0.9f, 0.1f), new(0.84f, 0.07f), new(0.84f, 0.03f)], 40); On(Mat.Print); m.Split = 0f; var uv = art.Print("crest"); m.Fill(Outline.Of(Outline.Circle(36, 0.85f)), p => crest + new Vector3(-p.X, p.Y, 0.03f), Z); Remap(uv, 0.85f); m.Split = 1.4f; foreach (float x in new[] { -2.6f, 2.6f }) Sconce(new(x, D + 2.5f, 0f), Z, 0.8f, 3f, null, Shine.House); foreach (float x in new[] { -16.9f, -11.6f, 11.6f, 16.9f }) Sconce(new(x, D + 2.4f, 0f), Z, 0.8f, 3f, null, Shine.House);
        Poster("overtime", new(-14.2f, D + 2.45f, 0f), -X, 1.8f, null, false, 0.3f); Poster("penguin", new(14.2f, D + 2.45f, 0f), -X, 1.8f, null, false, 0.3f);
    }

    const float BackTop = CinemaPlan.Upstairs + 3.13f;

    /// <summary>Behind the balcony's last row: the same walls as downstairs, on the left the way to the lounge, on the right a door that stays shut. Its lamps are low and stay on.</summary>
    void BalconyWall()
    {
        float h0 = A[0].Half; const float up = CinemaPlan.Upstairs, x = CinemaPlan.BalconyDoorX, d = CinemaPlan.BalconyDoorHalf, h = CinemaPlan.BalconyDoorHeight, shut = 0.95f, high = 2.35f; Panelling("balcony back", new(h0, up, 0f), new(-h0, up, 0f), D + BackTop - up, Silk, new Vector4(h0 - x - d, 0f, h0 - x + d, h), new Vector4(h0 + x - shut, 0f, h0 + x + shut, high));
        On(Mat.Brass, Gold); foreach (int e in new[] { -1, 1 }) m.Box(new(x + e * (d - 0.004f), up, -0.02f), new(x + e * (d + 0.13f), up + h + 0.13f, 0.1f), 0.018f); m.Box(new(x - d, up + h - 0.004f, -0.02f), new(x + d, up + h + 0.13f, 0.1f), 0.018f); ExitSign(new(x, up + h + 0.4f, 0.12f), Z); ExitDoor(new(-x, up, 0f), Z, shut, high, h + 0.4f, 0.12f);
        foreach (float at in new[] { -16.6f, -11.9f, -3.9f, 3.9f, 11.9f, 16.6f }) Dim(new(at, up + 2.05f, 0f), Z, 0.6f); foreach (var (film, at) in new[] { ("blue line", -14.25f), ("save me", 14.25f), ("ghost", -1.6f), ("twister", 1.6f) }) Poster(film, new(at, up + 2.0f, 0f), -X, 1.35f, null, false, 0.3f);
        Painted("est", new(0f, up + 2.05f, 0.012f), -X, Y, 0.12f, Gold);
        // Until the film starts, a line of light under the crown shows the way behind the seats
        foreach (var (a, b) in new[] { (0.4f - h0, -3.75f), (-3.3f, 3.3f), (3.75f, h0 - 0.4f) })
        {
            const float y = BackTop - 0.36f; var c = new Vector3((a + b) / 2f, y, 0.17f); On(Mat.Brass, Gold); m.Oriented(c, X, Y, Z, new((b - a) / 2f, 0.035f, 0.05f), 0.01f); int arms = (int)MathF.Ceiling((b - a - 0.6f) / 1.9f); for (int k = 0; k <= arms; k++) { float at = a + 0.3f + (b - a - 0.6f) * k / arms; m.Beam(new(at, y, 0f), new(at, y, 0.13f), 0.03f, 0.03f); }
            m.Shining(WarmGlow, 1.5f, Shine.House); m.Oriented(c - Y * 0.036f, X, Y, Z, new((b - a) / 2f - 0.02f, 0.004f, 0.036f), 0f, Model.Side.Bottom); lamps.Add(Lamp.Panel(zone, c - Y * 0.05f, X * ((b - a) / 2f), Z * 0.036f, L(Rgb(255, 200, 134), 17f)));
        }
    }

    /// <summary>A flat round piece just made: its coordinates onto a print.</summary>
    void Remap(Vector4 uv, float radius)
    {
        var part = m.Parts[(zone, Mat.Print, m.Own)]; for (int i = part.Vertices.Count - 1; i >= 0; i--) { var v = part.Vertices[i]; if (MathF.Abs(v.P.Z - 0.03f) > 0.001f) break; float a = (v.Uv.X * Model.Tile[Mat.Print] / radius + 1f) / 2f, b = (v.Uv.Y * Model.Tile[Mat.Print] / radius + 1f) / 2f; v.Uv = new(uv.X + (uv.Z - uv.X) * a, uv.Y + (uv.W - uv.Y) * b); part.Vertices[i] = v; }
    }

    /// <summary>A rounded moulding along a straight line, with its own piece of the light map. The outline: how far out, how far up.</summary>
    void Bulge(string name, Vector3 from, Vector3 along, float length, Vector3 outwards, Vector2[] outline, float density)
    {
        var gone = new float[outline.Length]; for (int i = 1; i < outline.Length; i++) gone[i] = gone[i - 1] + (outline[i] - outline[i - 1]).Length(); float around = gone[^1];
        Vector3 N(int i) { var e = Vector2.Zero; if (i > 0) e += Vector2.Normalize(outline[i] - outline[i - 1]); if (i + 1 < outline.Length) e += Vector2.Normalize(outline[i + 1] - outline[i]); e = Vector2.Normalize(e); return outwards * e.Y - Y * e.X; }
        (Vector3, Vector3) At(float u, float v) { float want = v * around; int i = 1; while (i < outline.Length - 1 && gone[i] < want) i++; float k = Math.Clamp((want - gone[i - 1]) / (gone[i] - gone[i - 1]), 0f, 1f); var p = Vector2.Lerp(outline[i - 1], outline[i], k); return (from + along * (u * length) + outwards * p.X + Y * p.Y, Vector3.Normalize(Vector3.Lerp(N(i - 1), N(i), k))); }
        m.Chart = m.NewBent(name, length, around, density, At); float tile = 1f / Model.Tile[m.Mat]; const int pieces = 12;
        for (int i = 0; i + 1 < outline.Length; i++) for (int k = 0; k < pieces; k++) { Model.Corner C(float u, int j) => new(from + along * (u * length) + outwards * outline[j].X + Y * outline[j].Y, N(j), new(u * length * tile, gone[j] * tile), new(u, gone[j] / around)); float a = k / (float)pieces, b = (k + 1f) / pieces; m.Quad(C(a, i), C(b, i), C(b, i + 1), C(a, i + 1), N(i) + N(i + 1)); }
        m.Chart = null;
    }

    void Balcony()
    {
        float h0 = A[0].Half; On(Mat.Plaster, Rgb(196, 158, 112)); m.Panel("soffit", new(-h0, Under, Edge), X * (2f * h0), Z * -Edge, 8f);
        On(Mat.Plaster, Rgb(224, 190, 140)); Bulge("balcony foot", new(h0, Under, Edge), -X, 2f * h0, Z, [new(-0.7f, 0f), new(-0.66f, -0.06f), new(-0.58f, -0.12f), new(-0.35f, -0.17f), new(-0.1f, -0.2f), new(0.02f, -0.185f), new(0.07f, -0.14f), new(0.09f, -0.08f)], 12f); On(Mat.Brass, Gold); m.Moulding([new(h0, Under, Edge), new(-h0, Under, Edge)], false, Y, _ => Z, [new(0.09f, -0.08f), new(0.13f, -0.06f), new(0.13f, 0.02f), new(0.06f, 0.05f)]); On(Mat.Plaster, Rgb(224, 190, 140)); Bulge("balcony", new(h0, Under, Edge), -X, 2f * h0, Z, [new(0.06f, 0.05f), new(0.10f, 0.18f), new(0.14f, 0.33f), new(0.18f, 0.48f), new(0.2f, 0.62f), new(0.215f, 0.77f), new(0.21f, 0.92f), new(0.18f, 1.06f), new(0.13f, 1.2f), new(0.05f, 1.36f)], 16f); On(Mat.Brass, Gold); m.Moulding([new(h0, Under, Edge), new(-h0, Under, Edge)], false, Y, _ => Z, [new(0.05f, 1.36f), new(0.12f, 1.4f), new(0.12f, 1.46f), new(0.04f, 1.5f)]); On(Mat.Velvet, Rgb(140, 14, 26)); m.Moulding([new(h0, Under, Edge), new(-h0, Under, Edge)], false, Y, _ => Z, [new(0.04f, 1.5f), new(0.09f, 1.58f), new(0.07f, 1.67f), new(-0.02f, 1.71f), new(-0.14f, 1.68f), new(-0.16f, 1.5f), new(-0.16f, 1.3f)]);
        // Fans in gold along its front, a lamp under each
        const int fans = 24; float step = 2f * (h0 - 0.5f) / fans; for (int i = 0; i < fans; i++)
        {
            float x = -h0 + 0.5f + (i + 0.5f) * step; var c = new Vector3(x, Under + 0.34f, Edge); float Out(float y) => 0.215f - 0.12f * MathF.Pow(MathF.Abs(y - 0.8f) / 0.5f, 2f); On(Mat.Brass, Gold); m.Split = 0f; for (int k = -3; k <= 3; k++) { float a = k * 0.4f, l = 0.76f - 0.026f * k * k; Vector3 P(float r) { float y = 0.34f + MathF.Cos(a) * r; return new(x + MathF.Sin(a) * r, Under + y, Edge + Out(y) + 0.008f); } m.Beam(P(0.16f), P(0.45f), 0.03f, 0.03f); m.Beam(P(0.45f), P(l), 0.045f, 0.03f); } m.Split = 1.4f;
            m.Shining(WarmGlow, 1.5f, Shine.House); m.Ball(new(x, Under + 0.34f, Edge + 0.2f), 0.055f, 10, 6); m.Halo(new(x, Under + 0.36f, Edge + 0.28f), 0.4f, WarmGlow, 0.4f, Shine.House, 0f, Z); lamps.Add(Lamp.Bulb(zone, new(x, Under + 0.36f, Edge + 0.36f), 0.05f, L(WarmGlow, 26f)));
        }
        // Bowls of milk glass under it
        foreach (float x in new[] { -15.6f, -10.4f, -5.2f, 0f, 5.2f, 10.4f, 15.6f }) { var c = new Vector3(x, Under, 2.3f); On(Mat.Brass, Gold); m.Lathe(c, -Y, [new(0.62f, 0f), new(0.62f, 0.05f), new(0.55f, 0.08f), new(0.48f, 0.04f)], 28); m.Split = 0f; m.Shining(WarmGlow, 1.3f, Shine.House); m.Lathe(c, -Y, [new(0.48f, 0.03f), new(0.42f, 0.1f), new(0.26f, 0.16f), new(0f, 0.19f)], 20); m.Split = 1.4f; m.Halo(c - Y * 0.2f, 1.1f, WarmGlow, 0.22f, Shine.House); lamps.Add(Lamp.Bulb(zone, c - Y * 0.32f, 0.22f, L(WarmGlow, 26f))); On(Mat.Brass, OldGold); for (int k = 0; k < 10; k++) { float a = MathF.Tau * k / 10f; var e = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a)); m.Beam(c + e * 0.66f - Y * 0.01f, c + e * (k % 5 == 0 ? 1.5f : 1.0f) - Y * 0.01f, 0.035f, 0.02f); } }
        // Up on it: the last row and the way behind it, and lower the front row. In the aisles three steps lead down
        const float back = CinemaPlan.Upstairs, low = CinemaPlan.BalconyFront, zf = CinemaPlan.BalconyFrontZ, zs = CinemaPlan.BalconyStepsFrom, run = CinemaPlan.BalconyStepIn, down = (back - low) / 3f, inside = Edge - 0.16f, mid = CinemaPlan.MiddleHalf, aside = CinemaPlan.SideFrom;
        Panelled("gallery back", Mat.Carpet, Vector4.One, -h0, h0, 0f, zs, back, 9f); Panelled("gallery front", Mat.Carpet, Vector4.One, -h0, h0, zf, inside + 0.02f, low, 9f);
        foreach (var (a, b) in new[] { (-h0, -aside), (-mid, mid), (aside, h0) }) { Panelled("gallery edge", Mat.Carpet, Vector4.One, a, b, zs, zf, back, 9f); On(Mat.Pile, Ground); m.Flat(new(b, low, zf), new(a, low, zf), new(a, back, zf), new(b, back, zf), Z); On(Mat.Brass, OldGold); m.Box(new(a, back - 0.035f, zf - 0.03f), new(b, back + 0.004f, zf + 0.006f), 0f, Model.Side.Top | Model.Side.Front | Model.Side.Left | Model.Side.Right); }
        foreach (int s in new[] { -1, 1 })
        {
            float x0 = s * AX - AH, x1 = s * AX + AH; for (int k = 0; k < 3; k++)
            {
                float z = zs + k * run, y = back - k * down; On(Mat.Pile, Ground); m.Flat(new(x1, y - down, z), new(x0, y - down, z), new(x0, y, z), new(x1, y, z), Z); if (k < 2) Panelled("gallery step", Mat.Carpet, Vector4.One, x0, x1, z, z + run, y - down, 12f);
                On(Mat.Brass, Gold); m.Box(new(x0, y - 0.03f, z - 0.045f), new(x1, y + 0.004f, z + 0.006f), 0.003f, Model.Side.Top | Model.Side.Front); m.Shining(WarmGlow, 1.1f, Shine.Aisle); m.Split = 0f; m.Box(new(x0 + 0.12f, y - 0.052f, z), new(x1 - 0.12f, y - 0.036f, z + 0.004f), 0f, Model.Side.Front | Model.Side.Bottom); m.Split = 1.4f; Strip(new(x0 + 0.12f, y - 0.05f, z + 0.03f), new(x1 - 0.12f, y - 0.05f, z + 0.03f), Vector3.Normalize(new(0f, -0.8f, 0.6f)), 0.012f, WarmGlow, 9f, Lamp.Group.Always);
                if (k < 2) foreach (int e in new[] { -1, 1 }) { float x = e < 0 ? x0 : x1; On(Mat.Walnut, DarkWalnut); m.Flat(new(x, y - down, z), new(x, y - down, z + run), new(x, back, z + run), new(x, back, z), X * -e); }
            }
            foreach (int e in new[] { -1, 1 }) { float x = s * AX + e * AH; On(Mat.Brass, OldGold); m.Box(new(x - 0.02f, back - 0.03f, zs), new(x + 0.02f, back + 0.004f, zf), 0f, Model.Side.All & ~Model.Side.Bottom); }
        }
        // The parapet from inside: walnut below the velvet, a rail for the feet
        On(Mat.Walnut, Walnut); m.Panel("gallery parapet", new(-h0, low, inside), X * (2f * h0), Y * 0.86f, 9f); On(Mat.Noir); m.Box(new(-h0, low, inside - 0.03f), new(h0, low + 0.13f, inside), 0.006f, Model.Side.Back | Model.Side.Top); On(Mat.Walnut, DarkWalnut); m.Box(new(-h0, low + 0.83f, inside - 0.045f), new(h0, low + 0.9f, inside), 0.008f, Model.Side.Back | Model.Side.Top | Model.Side.Bottom); On(Mat.Brass, Gold); m.Box(new(-h0, low + 0.9f, inside - 0.03f), new(h0, low + 0.92f, inside), 0f, Model.Side.Back | Model.Side.Top);
        int bays = 30; for (int k = 0; k < bays; k++) { float w = 2f * h0 / bays, c = -h0 + (k + 0.5f) * w; On(Mat.Walnut, Rgb(112, 64, 36)); m.Oriented(new(c, low + 0.47f, inside - 0.008f), X, Y, Z, new(w / 2f - 0.12f, 0.24f, 0.008f), 0.006f, Model.Side.All & ~Model.Side.Front); On(Mat.Brass, OldGold); foreach (var (dx, dy, hx, hy) in new[] { (0f, 0.275f, w / 2f - 0.085f, 0.006f), (0f, -0.275f, w / 2f - 0.085f, 0.006f), (w / 2f - 0.085f, 0f, 0.006f, 0.275f), (-w / 2f + 0.085f, 0f, 0.006f, 0.275f) }) m.Oriented(new(c + dx, low + 0.47f + dy, inside - 0.005f), X, Y, Z, new(hx, hy, 0.005f), 0f, Model.Side.All & ~Model.Side.Front); if (k % 3 == 0) { m.Oriented(new(c - w / 2f, low + 0.16f, inside - 0.06f), X, Y, Z, new(0.012f, 0.012f, 0.05f), 0f); } }
        On(Mat.Brass, Gold); m.Rod(new(-h0, low + 0.16f, inside - 0.11f), new(h0, low + 0.16f, inside - 0.11f), 0.018f, 8);
    }

    // ---- passages ----

    void Passage(int s)
    {
        float cx = s * AX, x0 = cx - CinemaPlan.PassHalf, x1 = cx + CinemaPlan.PassHalf, z0 = CinemaPlan.LobbyTo, h = CinemaPlan.PassHeight; const float d = CinemaPlan.PassDoorHalf, dh = CinemaPlan.PassDoorHeight; var silk = Rgb(118, 24, 38);
        Panelled("passage", Mat.Carpet, Vector4.One, x0, x1, z0, 0f, D, 11f); On(Mat.Plaster, Rgb(70, 50, 74)); m.Panel("passage ceiling", new(x0, D + h, 0f), X * (x1 - x0), Z * z0, 8f);
        foreach (int e in new[] { -1, 1 })
        {
            float x = e < 0 ? x0 : x1; var n = X * -e; var right = Right(n); var from = new Vector3(x, D, right.Z > 0f ? z0 : 0f); On(Mat.Walnut, Walnut); m.Panel("passage foot", from, right * -z0, Y * 1.25f, 10f); On(Mat.Damask, silk); m.Panel("passage silk", from + Y * 1.25f, right * -z0, Y * (h - 1.25f), 10f);
            On(Mat.Brass, Gold); m.Beam(from + Y * 1.26f + n * 0.02f, from + right * -z0 + Y * 1.26f + n * 0.02f, 0.04f, 0.05f, 0f, false); m.Beam(from + Y * (h - 0.06f) + n * 0.03f, from + right * -z0 + Y * (h - 0.06f) + n * 0.03f, 0.06f, 0.1f, 0f, false); On(Mat.Noir); m.Beam(from + Y * 0.08f + n * 0.012f, from + right * -z0 + Y * 0.08f + n * 0.012f, 0.024f, 0.16f, 0f, false);
            foreach (float z in new[] { -5.7f, -1.3f }) Dim(new(x, D + 2.15f, z), n, 0.55f); Poster((s, e) switch { (-1, -1) => "deep freeze", (-1, 1) => "hat trick", (1, -1) => "first check", _ => "save me" }, new(x, D + 2.2f, -3.5f), right, 1.55f, null, false, 0.55f);
        }
        // Both ends: what is left of the wall beside the way through
        foreach (var (z, n) in new[] { (z0 + 0.4f, Z), (-0.4f, -Z) }) { var right = Right(n); On(Mat.Damask, silk); m.Panel("passage end", new Vector3(cx, D, z) - right * CinemaPlan.PassHalf, right * (2f * CinemaPlan.PassHalf), Y * h, 9f, new Vector4(CinemaPlan.PassHalf - d, 0f, CinemaPlan.PassHalf + d, dh)); On(Mat.Brass, Gold); foreach (int e in new[] { -1, 1 }) m.Oriented(new Vector3(cx + e * (d + 0.048f), D + dh / 2f, z) + n * 0.015f, right, Y, n, new(0.052f, dh / 2f, 0.03f), 0.008f); m.Oriented(new Vector3(cx, D + dh + 0.048f, z) + n * 0.015f, right, Y, n, new(d + 0.1f, 0.052f, 0.03f), 0.008f); }
        foreach (float z in new[] { z0, -0.4f }) { On(Mat.Walnut, DarkWalnut); foreach (int e in new[] { -1, 1 }) { var n = X * -e; m.Flat(new(cx + e * d, D, z), new(cx + e * d, D, z + 0.4f), new(cx + e * d, D + dh, z + 0.4f), new(cx + e * d, D + dh, z), n); } m.Flat(new(cx - d, D + dh, z), new(cx + d, D + dh, z), new(cx + d, D + dh, z + 0.4f), new(cx - d, D + dh, z + 0.4f), -Y); }
        // Three small stars in the ceiling
        foreach (float z in new[] { -5.6f, -3.5f, -1.4f }) { var c = new Vector3(cx, D + h, z); On(Mat.Brass, Gold); m.Lathe(c, -Y, [new(0.2f, 0f), new(0.2f, 0.03f), new(0.12f, 0.05f), new(0.115f, 0.028f)], 16); m.Shining(WarmGlow, 1.6f, Shine.Aisle); m.Split = 0f; m.Lathe(c, -Y, [new(0.12f, 0.03f), new(0f, 0.05f)], 14); m.Split = 1.4f; m.Halo(c - Y * 0.08f, 0.4f, WarmGlow, 0.25f, Shine.Aisle, 0f, -Y); lamps.Add(Lamp.Disc(zone, c - Y * 0.07f, -Y, 0.11f, L(WarmGlow, 46f)).As(Lamp.Group.Always)); }
    }

    /// <summary>A small wall lamp that stays on, low, while the film runs.</summary>
    void Dim(Vector3 at, Vector3 n, float h)
    {
        int first = lamps.Count; Sconce(at, n, h, 4.4f, null, Shine.Aisle); for (int i = first; i < lamps.Count; i++) lamps[i].As(Lamp.Group.Always);
    }

    // ---- the front ----

    void StageAndScreen()
    {
        const float F = CinemaPlan.StageFront, S = CinemaPlan.Stage, back = 46.4f; float w = A[5].Half + 0.05f; On(Mat.Walnut, Rgb(118, 66, 38, 1.5f)); m.Panel("stage", new(-w, S, F - 0.06f), X * (2f * w), Z * (back - F + 0.06f), 12f); On(Mat.Walnut, Walnut); m.Panel("stage front", new(-w, 0f, F), X * (2f * w), Y * S, 12f);
        On(Mat.Brass, Gold); m.Box(new(-w, S - 0.07f, F - 0.09f), new(w, S + 0.004f, F - 0.02f), 0.02f, Model.Side.All & ~(Model.Side.Left | Model.Side.Right)); m.Box(new(-w, 0.1f, F - 0.02f), new(w, 0.14f, F), 0f, Model.Side.Back | Model.Side.Top | Model.Side.Bottom); m.Split = 0f; for (int k = 0; k < 58; k++) { float x = -w + 2f * w * (k + 0.5f) / 58f; if (MathF.Abs(MathF.Abs(x) - CinemaPlan.StageStairX) < CinemaPlan.StageStairHalf + 0.1f) continue; m.Box(new(x - 0.02f, 0.14f, F - 0.02f), new(x + 0.02f, S - 0.07f, F), 0f, Model.Side.Back | Model.Side.Left | Model.Side.Right); } m.Split = 1.4f;
        // Steps at both sides
        foreach (int s in new[] { -1, 1 })
        {
            float cx = s * CinemaPlan.StageStairX, hw = CinemaPlan.StageStairHalf, run = CinemaPlan.StageStairRun / 4f; for (int k = 0; k < 4; k++) { float z = F - CinemaPlan.StageStairRun + k * run, y = 0.1f + 0.2f * k, y0 = k == 0 ? 0f : y - 0.2f; On(Mat.Walnut, DarkWalnut); m.Box(new(cx - hw, 0f, z), new(cx + hw, y, z + run), 0f, Model.Side.Left | Model.Side.Right); m.Flat(new(cx - hw, y0, z), new(cx + hw, y0, z), new(cx + hw, y, z), new(cx - hw, y, z), -Z); On(Mat.Walnut, DarkWalnut); m.Flat(new(cx - hw, y, z), new(cx + hw, y, z), new(cx + hw, y, z + run), new(cx - hw, y, z + run), Y); On(Mat.Pile, Rgb(120, 18, 30)); m.Box(new(cx - hw + 0.2f, y, z), new(cx + hw - 0.2f, y + 0.008f, z + run), 0f, Model.Side.Top); On(Mat.Brass, Gold); m.Box(new(cx - hw, y - 0.03f, z - 0.012f), new(cx + hw, y + 0.012f, z + 0.03f), 0f, Model.Side.Top | Model.Side.Back); }
        }
        // Footlights: shells of brass with their backs to you
        for (int k = 0; k < 39; k++) { float x = (k - 19) * 0.54f; var c = new Vector3(x, S, F + 0.16f); On(Mat.Brass, Gold); m.Split = 0f; m.BothSides(() => m.Sheet(8, 4, (u, v) => { float a = MathF.PI * (u - 0.5f) * 1.1f, b = v * MathF.PI * 0.5f; return c + new Vector3(MathF.Sin(a) * 0.2f * MathF.Cos(b), 0.2f * MathF.Sin(b) + 0.003f, -MathF.Cos(a) * 0.14f * MathF.Cos(b)); }, new(1f, 1f))); m.Split = 1.4f; m.Shining(Dawn[5], 2f, Shine.House); m.Ball(c + new Vector3(0f, 0.07f, 0.02f), 0.035f, 8, 5); m.Halo(c + new Vector3(0f, 0.12f, 0.06f), 0.32f, Dawn[5], 0.3f, Shine.House, k * 0.07f); }
        for (int k = 0; k < 10; k++) Strip(new(-10.4f + k * 2.08f, S + 0.13f, F + 0.24f), new(-10.4f + (k + 1) * 2.08f, S + 0.13f, F + 0.24f), Vector3.Normalize(new(0f, 0.55f, 1f)), 0.05f, Rgb(255, 170, 100), 22f);
        // Lamps in the arch before the curtain, down on it
        for (float x = -12f; x < 12.1f; x += 3f) lamps.Add(Lamp.Spot(zone, new(x, 17.2f, 41f), Vector3.Normalize(new Vector3(x * 1.05f, 7f, 45.4f) - new Vector3(x, 17.2f, 41f)), 8f, 30f, L(Rgb(255, 150, 110), 95f)));
        // Behind the opening everything is black, but for the screen
        On(Mat.Paint, Rgb(9, 9, 10, 0.2f)); m.Split = 0f; float o = A[6].Half + 1.3f, top = 19.2f; m.Flat(new(-o, 0f, back), new(o, 0f, back), new(o, top, back), new(-o, top, back), -Z); foreach (int s in new[] { -1, 1 }) m.Flat(new(s * o, 0f, A[6].To), new(s * o, 0f, back), new(s * o, top, back), new(s * o, top, A[6].To), X * -s); m.Flat(new(-o, top, A[6].To), new(o, top, A[6].To), new(o, top, back), new(-o, top, back), -Y);
        // The back of the last arch's edge, so that no light gets around it
        m.Flat(new(-24f, -1f, A[6].To + 0.02f), new(-A[6].Half, -1f, A[6].To + 0.02f), new(-A[6].Half, 24f, A[6].To + 0.02f), new(-24f, 24f, A[6].To + 0.02f), Z); m.Flat(new(24f, -1f, A[6].To + 0.02f), new(A[6].Half, -1f, A[6].To + 0.02f), new(A[6].Half, 24f, A[6].To + 0.02f), new(24f, 24f, A[6].To + 0.02f), Z); m.Flat(new(-A[6].Half, A[6].Top, A[6].To + 0.02f), new(A[6].Half, A[6].Top, A[6].To + 0.02f), new(A[6].Half, 24f, A[6].To + 0.02f), new(-A[6].Half, 24f, A[6].To + 0.02f), Z); m.Split = 1.4f;
        On(Mat.Brass, Gold); m.Split = 0f; var rim = new List<Vector3> { new(A[6].Half, S, A[6].To - 0.02f) }; for (int k = 0; k <= 64; k++) { var p = shape[6].At(k / 64f).P; rim.Add(new(p.X, p.Y, A[6].To - 0.02f)); } rim.Add(new(-A[6].Half, S, A[6].To - 0.02f)); m.Tube(rim, 0.1f, 10); m.Split = 1.4f;
        // The film's light: by thirds, each in pieces
        const float sw = CinemaPlan.ScreenWidth, sh = CinemaPlan.ScreenHeight; var groups = new[] { Lamp.Group.Left, Lamp.Group.Middle, Lamp.Group.Right }; for (int g = 0; g < 3; g++) for (int i = 0; i < 2; i++) for (int j = 0; j < 3; j++) { float uw = sw / 6f, uh = sh / 3f; lamps.Add(Lamp.Panel(zone, new(-sw / 2f + (g * 2 + i + 0.5f) * uw, CinemaPlan.ScreenBottom + (j + 0.5f) * uh, CinemaPlan.ScreenZ - 0.05f), X * (uw / 2f), Y * (-uh / 2f), Vector3.One).As(groups[g])); }
        m.Places.Add(("screen", new(0f, CinemaPlan.ScreenMiddle, CinemaPlan.ScreenZ), -Z, new(sw, sh, 0f, 0f)));
        m.Own = "Preview"; m.Shining(Rgb(150, 170, 200), 0.75f); m.Split = 0f; m.Picture(new(-sw / 2f, CinemaPlan.ScreenBottom, CinemaPlan.ScreenZ), X * sw, Y * sh, Vector4.Zero); m.Split = 1.4f; m.Own = null;
    }

    public const float CurtainZ = 45.4f, CurtainHalf = 15.2f; public const int Folds = 22;

    /// <summary>Two halves, drawn shut. The game bunches them up at the sides (Curtain.shader), by the same folds.</summary>
    void Curtain()
    {
        const float low = CinemaPlan.Stage + 0.03f, high = 18.1f; float[] rows = [0f, 0.16f, 0.5f, 0.78f, 0.9f, 3f, 6f, 9f, 12f, 15f, high - low];
        foreach (int s in new[] { -1, 1 })
        {
            m.Own = s < 0 ? "Curtain left" : "Curtain right"; m.Pivots[m.Own] = Vector3.Zero; m.LetsLightBy = true; m.Split = 0f; const int across = Folds * 8;
            Vector3 P(float u, float y) => new(s * u * CurtainHalf, low + y, CurtainZ + 0.17f * MathF.Sin(u * Folds * MathF.Tau)); Vector3 N(float u) { float k = 0.17f * MathF.Cos(u * Folds * MathF.Tau) * Folds * MathF.Tau / CurtainHalf * s; return Vector3.Normalize(new(k, 0f, -1f)); }
            for (int r = 0; r + 1 < rows.Length; r++) { bool gold = r is 0 or 2; On(gold ? Mat.Brass : Mat.Velvet, r == 0 ? OldGold : gold ? Gold : Rgb(176, 16, 30)); if (gold) On(Mat.Velvet, r == 0 ? Rgb(196, 140, 60) : Rgb(226, 172, 84)); for (int i = 0; i < across; i++) { float a = i / (float)across, b = (i + 1f) / across; Model.Corner C(float u, float y) => new(P(u, y), N(u), new(y / 0.35f, u * 44f)); m.Quad(C(a, rows[r]), C(b, rows[r]), C(b, rows[r + 1]), C(a, rows[r + 1]), -Z); } }
            m.Own = null; m.LetsLightBy = false; m.Split = 1.4f;
        }
    }

    void Valance() => m.BothSides(Swags);
    void Swags()
    {
        // Swags across the top of the opening, short falls between them
        const int swags = 7; float half = A[6].Half + 0.1f, w = 2f * half / swags, z = 44.95f; m.Split = 0f; for (int k = 0; k < swags; k++)
        {
            float x0 = -half + k * w; Vector3 P(float u, float v) { float sag = 4f * u * (1f - u), y = 18f - v * (0.72f + 0.55f * sag) - 0.14f * sag, f = v * 5f; return new(x0 + u * w, y, z - 0.05f - 0.1f * sag * MathF.Sin(v * MathF.PI) - 0.055f * sag * MathF.Sin(f * MathF.Tau * 0.9f)); }
            On(Mat.Velvet, Rgb(168, 15, 28)); m.Sheet(18, 26, (u, v) => P(1f - u, v), new(5f, 3f)); On(Mat.Velvet, Rgb(226, 172, 84)); m.Sheet(18, 1, (u, v) => { var p = P(1f - u, 1f); return p + new Vector3(0f, -0.13f * v, 0.002f - 0.014f * v); }, new(12f, 0.4f));
        }
        for (int k = 0; k <= swags; k++) { float cx = -half + k * w; On(Mat.Velvet, Rgb(150, 12, 24)); m.Sheet(20, 5, (u, v) => new(cx + (u - 0.5f) * (0.36f + 0.34f * v), 18f - 1.15f * v + 0.22f * MathF.Abs(u - 0.5f) * v, z - 0.13f + 0.045f * MathF.Sin(u * MathF.Tau * 4f)), new(2f, 3f), false, -Z); On(Mat.Velvet, Rgb(226, 172, 84)); m.Sheet(20, 1, (u, v) => new(cx + (u - 0.5f) * 0.7f, 18f - 1.15f + 0.22f * MathF.Abs(u - 0.5f) - 0.12f * v, z - 0.14f + 0.045f * MathF.Sin(u * MathF.Tau * 4f)), new(4f, 0.4f), false, -Z); } m.Split = 1.4f;
    }
}

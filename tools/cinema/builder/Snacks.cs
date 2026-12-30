using System.Numerics;
using WebsiteMOTD;

/// <summary>What the bar sells and the claw catches: modelled so that it can be held in front of an eye.</summary>
abstract partial class Builder
{
    // ---- popcorn ----

    static readonly Lazy<(Vector3[] at, int[] faces)> Rough = new(() => (Ico, IcoFaces)), Fine = new(() => Finer(Ico, IcoFaces));
    static (Vector3[], int[]) Finer(Vector3[] p, int[] f)
    {
        var at = p.ToList(); var faces = new List<int>(); var seen = new Dictionary<(int, int), int>();
        int Mid(int a, int b) { var key = (Math.Min(a, b), Math.Max(a, b)); if (!seen.TryGetValue(key, out int i)) { i = seen[key] = at.Count; at.Add(Vector3.Normalize(p[a] + p[b])); } return i; }
        for (int i = 0; i < f.Length; i += 3) { int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a); faces.AddRange([a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca]); } return (at.ToArray(), faces.ToArray());
    }

    /// <summary>A ball pushed about. heart: the middle of what it is a part of, so that all of it is shaded as one.</summary>
    protected void Lump(Vector3 at, float r, int seed, bool fine, Vector3 heart, float rough = 0.4f)
    {
        var (p, f) = (fine ? Fine : Rough).Value; var q = new Vector3[p.Length]; float split = m.Split; m.Split = 0f; for (int i = 0; i < p.Length; i++) q[i] = p[i] * (r * (1f - rough * 0.5f + rough * Model.Random(seed * 13 + i, 51)));
        Model.Corner C(int i) { var o = at + q[i] - heart; return new(at + q[i], Vector3.Normalize(p[i] + (o.LengthSquared() > 1e-10f ? Vector3.Normalize(o) * 0.7f : default)), new(q[i].X * 9f, q[i].Y * 9f + q[i].Z * 5f)); }
        for (int i = 0; i < f.Length; i += 3) m.Three(C(f[i]), C(f[i + 1]), C(f[i + 2]), q[f[i]] + q[f[i + 1]] + q[f[i + 2]]); m.Split = split;
    }

    static readonly Vector3[] Lobes = [new(0.92f, 0.24f, 0.1f), new(-0.52f, 0.3f, 0.8f), new(-0.46f, 0.2f, -0.86f), new(0.06f, 0.98f, 0.05f), new(0.3f, -0.5f, 0.72f), new(0.35f, -0.4f, -0.8f)];

    /// <summary>One piece of popcorn: white lobes that have burst out of a brown hull.</summary>
    protected void Kernel(Vector3 at, float r, int seed, int lobes = 3, bool fine = false)
    {
        float butter = Model.Random(seed, 50); butter *= butter; var turn = Quaternion.CreateFromYawPitchRoll(MathF.Tau * Model.Random(seed, 52), MathF.Tau * Model.Random(seed, 53), MathF.Tau * Model.Random(seed, 54));
        for (int i = 0; i < lobes; i++) { float own = Math.Clamp(butter * 0.75f + 0.35f * Model.Random(seed * 5 + i, 56) - 0.08f, 0f, 1f); On(Mat.Paint, Vector4.Lerp(Rgb(255, 248, 226, 0.45f), Rgb(250, 208, 112, 0.8f), own)); Lump(at + Vector3.Transform(Lobes[i], turn) * (r * 0.47f), r * (0.52f + 0.17f * Model.Random(seed * 5 + i, 55)), seed * 11 + i, fine, at, 0.5f); }
        if (lobes > 2) { On(Mat.Paint, Rgb(168, 98, 36, 1.2f)); Lump(at + Vector3.Transform(new(0.02f, -0.86f, 0f), turn) * (r * 0.36f), r * 0.33f, seed, fine, at, 0.3f); }
    }

    /// <summary>Popcorn that fills something round: a dome of so many pieces.</summary>
    protected void Heap(Spot s, float r, float dome, float piece, int count, int seed, int lobes = 3, bool fine = false)
    {
        float split = m.Split; On(Mat.Paint, Rgb(214, 164, 84, 0.3f)); m.Split = 0f; m.Sheet(18, 5, (u, v) => { float a = u * MathF.Tau, k = 1f - v; return s.P(MathF.Cos(a) * r * k, dome * (1f - k * k) - piece * 0.55f, MathF.Sin(a) * r * k); }, new(1f, 1f), false, s.Y); m.Split = split;
        for (int i = 0; i < count; i++) { float k = MathF.Sqrt((i + 0.5f) / count), a = i * 2.39996f + 0.5f * Model.Random(seed + i, 57); Kernel(s.P(MathF.Cos(a) * r * 0.955f * k, dome * (1f - k * k) + piece * (0.62f * Model.Random(seed + i, 58) - 0.28f), MathF.Sin(a) * r * 0.955f * k), piece * (0.8f + 0.42f * Model.Random(seed + i, 59)) * s.S, seed + i, lobes, fine); }
    }

    /// <summary>A tub of card with red stripes. r: at its rim.</summary>
    protected void Bucket(Spot s, float r, float h, int pieces = 60, float piece = 0.017f, int seed = 1, int sides = 28, int lobes = 3)
    {
        float foot = r * 0.74f; Wrap(s, "tub", 0f, 0f, 0f, foot, r, h, -90f, 270f, sides); On(Mat.Paint, Rgb(250, 243, 228, 0.5f)); Turned(s, 0f, 0f, 0f, sides, r, h - 0.001f, r + 0.0035f, h, r + 0.0045f, h + 0.0025f, r + 0.003f, h + 0.005f, r * 0.985f, h + 0.0035f, foot * 0.975f, 0.005f, 0f, 0.005f); Turned(s, 0f, 0f, 0f, sides, 0f, 0.003f, foot * 0.94f, 0.003f, foot * 0.95f, 0f, foot, 0f);
        if (pieces > 0) Heap(s.At(0f, h * 0.95f, 0f), r * 0.965f, r * 0.46f, piece, pieces, seed, lobes);
    }

    // ---- drinks ----

    /// <summary>A cup of Faceoff Fizz with lid and straw.</summary>
    protected void Drink(Spot s, float r = 0.046f, float h = 0.165f, bool lid = true, int sides = 26)
    {
        float foot = r * 0.7f; Wrap(s, "cup wrap", 0f, 0f, 0f, foot, r, h, -90f, 270f, sides); On(Mat.Paint, Rgb(250, 250, 248, 0.8f)); Turned(s, 0f, 0f, 0f, sides, 0f, 0.004f, foot * 0.92f, 0.004f, foot * 0.94f, 0f, foot, 0f);
        if (lid)
        {
            On(Mat.Paint, Rgb(242, 246, 250, 1.55f)); Turned(s, 0f, h, 0f, sides, r * 0.99f, -0.012f, r * 1.065f, -0.0115f, r * 1.075f, -0.003f, r * 1.055f, 0.0035f, r * 1.01f, 0.0045f, r * 0.975f, 0f, r * 0.9f, 0f, r * 0.865f, 0.0085f, r * 0.8f, 0.0098f, 0f, 0.0098f); foreach (float a in new[] { 0.5f, 1.55f, 2.6f }) Egg(s, MathF.Cos(a) * r * 0.55f, h + 0.0098f, MathF.Sin(a) * r * 0.55f, 0.0058f, 0.0032f, 0.0058f, 10, 5);
            Turned(s, 0f, h + 0.0095f, 0f, 14, 0.0078f, 0f, 0.0072f, 0.0018f, 0.0045f, 0.0012f, 0.004f, 0f); Straw(s, -0.002f, h + 0.004f, 0f, 0.013f, h + 0.112f, 0.004f, Rgb(216, 30, 42, 1.3f));
        }
        else { On(Mat.Paint, Rgb(250, 250, 248, 0.8f)); Turned(s, 0f, 0f, 0f, sides, r, h - 0.001f, r + 0.002f, h, r + 0.0025f, h + 0.002f, r + 0.001f, h + 0.0035f, r * 0.98f, h + 0.002f, r * 0.95f, h * 0.86f); On(Mat.Paint, Rgb(66, 26, 12, 1.9f)); Turned(s, 0f, h * 0.87f, 0f, sides, r * 0.955f, 0f, 0f, 0.0005f); On(Mat.Glass, Tinted(222, 238, 250, 0.4f)); for (int i = 0; i < 6; i++) { float a = i * 2.4f, k = 0.55f * r * MathF.Sqrt(i / 5f); Box(s.At(MathF.Cos(a) * k, h * 0.875f, MathF.Sin(a) * k).Turn(i * 47f).Tip(12f + 7f * (i % 3)), -0.0095f, -0.008f, -0.0095f, 0.0095f, 0.009f, 0.0095f, 0.002f); } }
    }

    protected static Vector4 Slushy(bool red) => red ? Rgb(236, 34, 62, 1.35f) : Rgb(26, 122, 236, 1.35f);

    /// <summary>Frozen, under a dome.</summary>
    protected void SlushCup(Spot s, bool red, float r = 0.045f, float h = 0.15f, int sides = 26)
    {
        float foot = r * 0.7f, split = m.Split; Wrap(s, "slush wrap", 0f, 0f, 0f, foot, r, h, -90f, 270f, sides); On(Mat.Paint, Rgb(250, 250, 248, 0.8f)); Turned(s, 0f, 0f, 0f, sides, 0f, 0.004f, foot * 0.92f, 0.004f, foot * 0.94f, 0f, foot, 0f);
        On(Mat.Paint, Slushy(red)); m.Split = 0f; m.Sheet(sides * 2, 14, (u, v) => { float a = u * MathF.Tau, b = v * MathF.PI / 2f, grown = MathF.Min(1f, v * 7f), swirl = 1f + grown * (0.075f * MathF.Sin(a * 2f + v * 13f) * MathF.Cos(b) + 0.03f * MathF.Sin(a * 7f - v * 21f)); return s.P(MathF.Cos(a) * MathF.Cos(b) * r * 0.94f * swirl, h - 0.004f + MathF.Sin(b) * r * 0.98f * (0.94f + 0.06f * swirl), MathF.Sin(a) * MathF.Cos(b) * r * 0.94f * swirl); }, new(5f, 3f), false, default, true); m.Split = split;
        for (int i = 0; i < 34; i++) { float a = i * 2.4f, b = 0.12f + 1.25f * Model.Random(i, 61); On(Mat.Paint, i % 3 == 0 ? Rgb(255, 255, 255, 1.7f) : Vector4.Lerp(Slushy(red), Vector4.One, 0.45f)); Lump(s.P(MathF.Cos(a) * MathF.Cos(b) * r * 0.945f, h - 0.004f + MathF.Sin(b) * r * 0.955f, MathF.Sin(a) * MathF.Cos(b) * r * 0.945f), 0.0021f * s.S, i, false, s.P(0f, h, 0f)); }
        On(Mat.Glass, Tinted(236, 246, 255, 0.05f)); Turned(s, 0f, h, 0f, sides, r * 1.0f, -0.01f, r * 1.07f, -0.009f, r * 1.075f, 0f, r * 1.03f, 0.004f, r * 1.02f, 0.012f, r * 0.96f, 0.026f, r * 0.76f, 0.043f, r * 0.45f, 0.0535f, r * 0.24f, 0.056f, r * 0.23f, 0.0535f); On(Mat.Paint, red ? Rgb(250, 226, 60, 1.4f) : Rgb(240, 60, 80, 1.4f)); Pipe(s, 0.0042f, 9, true, -0.001f, h + 0.03f, 0f, 0.012f, h + 0.128f, 0.004f);
    }

    // ---- from the oven and the grill ----

    /// <summary>Lies along x. In a boat of card, or without.</summary>
    protected void HotDog(Spot s, bool tray, int fine = 1)
    {
        if (tray)
        {
            On(Mat.Paint, Paper); Box(s, -0.084f, 0f, -0.0275f, 0.084f, 0.0016f, 0.0275f); var uv = art.Print("boat"); foreach (int e in new[] { -1, 1 }) { Vector3 up = s.D(0f, 0.94f, e * 0.34f), at = s.P(0f, 0.0165f, e * 0.0334f); Print(art.Sheet("boat"), uv, at, s.X * e, up, 0.176f * s.S, 0.034f * s.S); On(Mat.Paint, Paper); m.Split = 0f; m.Picture(at + s.X * (e * 0.088f * s.S) - up * (0.017f * s.S), s.X * (-e * 0.176f * s.S), up * (0.034f * s.S), Vector4.Zero); m.Split = 1.4f; }
            foreach (int e in new[] { -1, 1 }) m.BothSides(() => m.Quad(new(s.P(e * 0.084f, 0f, -0.0275f), s.D(e, 0.3f, 0f), default), new(s.P(e * 0.084f, 0f, 0.0275f), s.D(e, 0.3f, 0f), new(0.1f, 0f)), new(s.P(e * 0.09f, 0.024f, 0.0366f), s.D(e, 0.3f, 0f), new(0.1f, 0.1f)), new(s.P(e * 0.09f, 0.024f, -0.0366f), s.D(e, 0.3f, 0f), new(0f, 0.1f)), s.D(e, 0.3f, 0f)));
            s = s.At(0f, 0.002f, 0f);
        }
        int around = 10 + 4 * fine, along = 2 + 2 * fine; var z = Vector3.UnitZ;
        foreach (int e in new[] { -1, 1 })
        {
            On(Mat.Leather, Rgb(228, 160, 80, 0.75f)); Outwards(() => Loft(s, around, along, z, -0.0795f, 0.020f, e * 0.0135f, 0.002f, 0.003f, -0.076f, 0.0205f, e * 0.0145f, 0.0095f, 0.0125f, -0.064f, 0.0225f, e * 0.016f, 0.0142f, 0.0195f, -0.03f, 0.0235f, e * 0.0172f, 0.0158f, 0.0222f, 0.03f, 0.0235f, e * 0.0172f, 0.0158f, 0.0222f, 0.064f, 0.0225f, e * 0.016f, 0.0142f, 0.0195f, 0.076f, 0.0205f, e * 0.0145f, 0.0095f, 0.0125f, 0.0795f, 0.020f, e * 0.0135f, 0.002f, 0.003f));
            On(Mat.Pile, Rgb(252, 232, 188, 0.4f)); Outwards(() => Loft(s, around, along, z, -0.076f, 0.0225f, e * 0.0105f, 0.002f, 0.004f, -0.066f, 0.0245f, e * 0.0115f, 0.0105f, 0.0185f, 0f, 0.0255f, e * 0.012f, 0.0118f, 0.021f, 0.066f, 0.0245f, e * 0.0115f, 0.0105f, 0.0185f, 0.076f, 0.0225f, e * 0.0105f, 0.002f, 0.004f));
        }
        On(Mat.Leather, Rgb(222, 152, 74, 0.7f)); Box(s, -0.07f, 0.003f, -0.013f, 0.07f, 0.015f, 0.013f, 0.004f); Sausage(s.At(0f, 0.0365f, 0f), 0.094f, 0.0125f, fine);
        On(Mat.Paint, Rgb(250, 188, 20, 1.6f)); m.Split = 0f; m.Tube(Smooth(Enumerable.Range(0, 15).Select(i => s.P(-0.077f + i * 0.011f, 0.0498f + 0.0035f * MathF.Pow((i - 7) / 7f, 2f), (i % 2 * 2 - 1) * 0.0058f)).ToArray(), 2 + fine), 0.0027f * s.S, 6, false, true); m.Split = 1.4f;
    }

    /// <summary>Along x, its middle in the spot, half as long as l, bent up at its ends.</summary>
    protected void Sausage(Spot s, float l, float r, int fine = 1, bool marks = true)
    {
        On(Mat.Leather, Rgb(178, 66, 36, 1.6f)); float b = l * 0.045f; Outwards(() => Loft(s, 10 + 4 * fine, 2 + fine, Vector3.UnitZ, -l, b, 0f, r * 0.1f, r * 0.1f, -l * 0.985f, b * 0.95f, 0f, r * 0.55f, r * 0.55f, -l * 0.94f, b * 0.86f, 0f, r * 0.9f, r * 0.9f, -l * 0.6f, b * 0.32f, 0f, r, r, 0f, 0f, 0f, r * 1.02f, r * 1.02f, l * 0.6f, b * 0.32f, 0f, r, r, l * 0.94f, b * 0.86f, 0f, r * 0.9f, r * 0.9f, l * 0.985f, b * 0.95f, 0f, r * 0.55f, r * 0.55f, l, b, 0f, r * 0.1f, r * 0.1f));
        if (!marks) return; On(Mat.Paint, Rgb(66, 22, 12, 0.7f)); m.Split = 0f; for (int i = -3; i <= 3; i++) { float x = i * l * 0.235f, up = b * MathF.Pow(i * 0.235f, 2f); m.Tube(Enumerable.Range(0, 7).Select(k => { float a = (k - 3) / 3f * 1.25f; return s.P(x + a * r * 0.55f, up + MathF.Cos(a) * r * 1.0f, MathF.Sin(a) * r * 1.0f); }).ToArray(), r * 0.075f * s.S, 5); } m.Split = 1.4f;
    }

    /// <summary>In the spot's x and y, its middle there; size: half its width.</summary>
    protected void Pretzel(Spot s, float size, int fine = 1, int seed = 0)
    {
        var o = s.At(0f, 0f, 0f, size); float[] way = [0.46f, -0.63f, 0.13f, 0.07f, 0.06f, 0.36f, -0.4f, 0.15f, 0.085f, 0.08f, 0.14f, -0.13f, 0.1f, 0.095f, 0.09f, -0.12f, 0.13f, 0.06f, 0.1f, 0.095f, -0.4f, 0.45f, 0f, 0.115f, 0.105f, -0.74f, 0.5f, 0f, 0.125f, 0.115f, -0.97f, 0.17f, 0f, 0.13f, 0.125f, -0.86f, -0.3f, 0f, 0.14f, 0.135f, -0.49f, -0.63f, 0f, 0.155f, 0.15f, 0f, -0.74f, 0f, 0.165f, 0.16f, 0.49f, -0.63f, 0f, 0.155f, 0.15f, 0.86f, -0.3f, 0f, 0.14f, 0.135f, 0.97f, 0.17f, 0f, 0.13f, 0.125f, 0.74f, 0.5f, 0f, 0.125f, 0.115f, 0.4f, 0.45f, 0f, 0.115f, 0.105f, 0.12f, 0.13f, -0.05f, 0.1f, 0.095f, -0.14f, -0.13f, 0f, 0.095f, 0.09f, -0.36f, -0.4f, 0.13f, 0.085f, 0.08f, -0.46f, -0.63f, 0.13f, 0.07f, 0.06f];
        On(Mat.Leather, Rgb(158, 80, 28, 1.35f)); Outwards(() => Loft(o, 8 + 2 * fine, 2 + fine, Vector3.UnitZ, way)); foreach (int e in new[] { -1, 1 }) Egg(o, e * 0.47f, -0.65f, 0.13f, 0.075f, 0.08f, 0.07f, 10, 7);
        On(Mat.Pile, Rgb(246, 210, 144, 0.5f)); Egg(o, 0f, -0.76f, 0.09f, 0.24f, 0.05f, 0.095f, 12, 6);
        On(Mat.Paint, Rgb(255, 255, 252, 1.2f)); int n = way.Length / 5; for (int i = 0; i < m.Sides(34, 12); i++) { float f = 1.2f + (n - 2.4f) * Model.Random(seed + i, 62), side = 2.4f * Model.Random(seed + i, 63) - 1.2f; int k = Math.Clamp((int)f, 0, n - 2); var q = Vector3.Lerp(new(way[5 * k], way[5 * k + 1], way[5 * k + 2]), new(way[5 * k + 5], way[5 * k + 6], way[5 * k + 7]), f - k); var d = Vector3.Normalize(new Vector3(way[5 * k + 5], way[5 * k + 6], 0f) - new Vector3(way[5 * k], way[5 * k + 1], 0f)); q += new Vector3(-d.Y, d.X, 0f) * (MathF.Sin(side) * 0.115f) + Vector3.UnitZ * (MathF.Cos(side) * 0.125f); Box(o.At(q.X, q.Y, q.Z).Turn(i * 40f).Roll(i * 71f), -0.017f, -0.017f, -0.017f, 0.017f, 0.017f, 0.017f, fine > 1 ? 0.004f : 0f); }
    }

    // ---- sweets ----

    /// <summary>A bag with a print on its front, puffed up. Its lower edge in the spot.</summary>
    protected void Pouch(Spot s, string name, float w, float h, float puff, Vector4 back, int n = 10)
    {
        var uv = art.Print(name); float Out(float u, float v) { float a = 2f * u - 1f, b = 2f * v - 1f; return puff * 0.5f * MathF.Sqrt(MathF.Max(0f, (1f - a * a * a * a) * (1f - MathF.Pow(MathF.Abs(b), 5f)))) + 0.0012f + 0.0011f * MathF.Sin(u * 17f + v * 9f) * MathF.Sin(v * 14f); }
        Vector3 P(float u, float v, int side) => s.P((u - 0.5f) * w, v * h, side * Out(u, v)); float split = m.Split; m.Split = 0f;
        foreach (int side in new[] { 1, -1 })
        {
            if (side > 0) On(art.Sheet(name)); else On(Mat.Paint, back); Model.Corner C(int i, int j) { float u = i / (float)n, v = j / (float)n, e = 0.02f, u0 = MathF.Max(0f, u - e), u1 = MathF.Min(1f, u + e), v0 = MathF.Max(0f, v - e), v1 = MathF.Min(1f, v + e); var normal = Vector3.Normalize(Vector3.Cross(P(u0, v, side) - P(u1, v, side), P(u, v1, side) - P(u, v0, side))); if (Vector3.Dot(normal, s.Z) * side < 0f) normal = -normal; return new(P(u, v, side), normal, side > 0 ? new(uv.X + (uv.Z - uv.X) * u, uv.Y + (uv.W - uv.Y) * v) : new(u, v)); }
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) m.Quad(C(i, j), C(i + 1, j), C(i + 1, j + 1), C(i, j + 1), s.Z * side);
        }
        m.Split = split;
    }

    /// <summary>A puck of wine gum, as wide as a thumb.</summary>
    protected void Gummy(Spot s, int kind, float r = 0.0115f) { On(Mat.Paint, new[] { Rgb(22, 18, 24, 1.9f), Rgb(196, 20, 40, 1.9f), Rgb(24, 70, 190, 1.9f), Rgb(30, 140, 60, 1.9f) }[kind & 3]); float h = r * 0.72f; Turned(s, 0f, 0f, 0f, 16, 0f, 0f, r * 0.9f, 0f, r, h * 0.12f, r, h * 0.88f, r * 0.92f, h, r * 0.66f, h * 0.985f, r * 0.62f, h * 0.9f, 0f, h * 0.9f); }

    /// <summary>A bar of CROSSBAR lies along x, its print upwards. open: a third of it bare.</summary>
    protected void Chocolate(Spot s, bool open)
    {
        const float w = 0.158f, d = 0.0455f, h = 0.0115f; float cut = open ? 0.022f : w / 2f; var uv = art.Print("wrapper"); float part = (cut + w / 2f) / w; On(Mat.Paint, Rgb(92, 42, 22, 1.3f)); Box(s, -w / 2f, 0f, -d / 2f, cut, h, d / 2f, 0.0018f); Print(art.Sheet("wrapper"), uv with { Z = uv.X + (uv.Z - uv.X) * part }, s.P((cut - w / 2f) / 2f, h + 0.0003f, 0f), s.X, -s.Z, (cut + w / 2f) * 0.985f * s.S, d * 0.95f * s.S);
        if (!open) return; On(Mat.Brass, Rgb(226, 228, 232, 1.2f)); m.Split = 0f; m.BothSides(() => m.Sheet(28, 2, (u, v) => { float a = u * MathF.Tau, x = MathF.Cos(a), z = MathF.Sin(a), q = MathF.Pow(MathF.Pow(MathF.Abs(x), 6f) + MathF.Pow(MathF.Abs(z), 6f), -1f / 6f), wide = 1f + 0.09f * v; return s.P(cut - 0.002f + 0.012f * v + 0.0035f * v * MathF.Sin(a * 9f), h / 2f + z * q * (h / 2f) * wide, x * q * (d / 2f) * wide); }, new(1f, 0.2f), false, default, true)); m.Split = 1.4f;
        On(Mat.Paint, Rgb(82, 38, 18, 1.45f)); Box(s, cut - 0.004f, 0.0015f, -d / 2f + 0.002f, w / 2f, h * 0.62f, d / 2f - 0.002f, 0.0012f); for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) { float x = cut + 0.004f + (i + 0.5f) * (w / 2f - cut - 0.004f) / 2f, z = (j - 0.5f) * 0.0205f; Box(s, x - 0.0125f, h * 0.5f, z - 0.0092f, x + 0.0125f, h * 0.98f, z + 0.0092f, 0.0024f); }
    }

    /// <summary>A box of sweets with its print in front.</summary>
    protected void Sweets(Spot s, int kind, float w = 0.19f, float h = 0.166f, float d = 0.05f)
    {
        kind = (kind % 9 + 9) % 9; uint c = Art.BoxColor(kind); On(Mat.Paint, Rgb((int)(c >> 16 & 255), (int)(c >> 8 & 255), (int)(c & 255), 1.2f)); Box(s, -w / 2f, 0f, -d / 2f, w / 2f, h, d / 2f, 0.0025f); Print(s, "candy " + kind, 0f, h / 2f, d / 2f + 0.0006f, h * 0.965f, 0f, w * 0.965f);
    }

    // ---- friends out of the claw machine ----

    void Eyes(Spot s, float x, float y, float z, float r, bool white)
    {
        foreach (int e in new[] { -1, 1 }) { if (white) { On(Mat.Paint, Rgb(252, 252, 250, 1.5f)); Egg(s, e * x, y, z, r, r * 1.12f, r * 0.55f, 12, 8); } float k = white ? 0.52f : 1f; On(Mat.Paint, Rgb(14, 12, 16, 1.9f)); Egg(s, e * x * (white ? 0.9f : 1f), y, z + (white ? r * 0.4f : 0f), r * k, r * k * 1.1f, r * k * 0.6f, 10, 7); On(Mat.Paint, Rgb(255, 255, 255, 1.5f)); Ball(s, e * x * (white ? 0.9f : 1f) + r * k * 0.3f, y + r * k * 0.4f, z + (white ? r * 0.4f : 0f) + r * k * 0.48f, r * k * 0.24f, 6, 4); }
    }
    void Limb(Spot s, float r, params float[] xyz) { int n = xyz.Length / 3; var p = new List<float>(); for (int i = 0; i < n; i++) p.AddRange([xyz[3 * i], xyz[3 * i + 1], xyz[3 * i + 2], i == n - 1 ? r * 0.3f : r, i == n - 1 ? r * 0.3f : r]); Outwards(() => Loft(s, 9, 3, Vector3.UnitZ, p.ToArray())); }

    /// <summary>A soft toy, about 0.2 high, sits on its spot and looks at you. 0 penguin, 1 puck, 2 polar bear, 3 octopus, 4 goalie bear.</summary>
    protected void Toy(Spot s, int kind)
    {
        switch (kind)
        {
            case 0:
                On(Mat.Pile, Rgb(30, 36, 52)); Egg(s, 0f, 0.084f, 0f, 0.062f, 0.084f, 0.055f, 18, 12); Egg(s, 0f, 0.171f, 0.003f, 0.045f, 0.041f, 0.042f, 16, 10); foreach (int e in new[] { -1, 1 }) Egg(s.At(e * 0.062f, 0.098f, 0.002f).Roll(e * 20f), 0f, 0f, 0f, 0.011f, 0.047f, 0.025f, 12, 8); On(Mat.Pile, Rgb(246, 246, 242)); Egg(s, 0f, 0.075f, 0.0125f, 0.049f, 0.068f, 0.0475f, 16, 10); foreach (int e in new[] { -1, 1 }) Egg(s, e * 0.0145f, 0.169f, 0.0145f, 0.0185f, 0.0215f, 0.0315f, 12, 8);
                On(Mat.Pile, Rgb(250, 150, 30)); Faced(s, 0f, 0.1625f, 0.041f, 12, 0.0125f, 0f, 0.0105f, 0.008f, 0.005f, 0.019f, 0f, 0.022f); foreach (int e in new[] { -1, 1 }) Egg(s, e * 0.027f, 0.0085f, 0.034f, 0.02f, 0.0085f, 0.027f, 12, 7); Eyes(s, 0.0155f, 0.178f, 0.0435f, 0.0062f, false); On(Mat.Pile, Rgb(206, 26, 40)); Torus(s.P(0f, 0.1385f, 0.001f), s.Y, 0.0375f * s.S, 0.0098f * s.S, 22, 8); Box(s.At(0.021f, 0.115f, 0.05f).Roll(-8f), -0.0095f, -0.026f, -0.0035f, 0.0095f, 0.022f, 0.0035f, 0.0028f); break;
            case 1:
                On(Mat.Pile, Rgb(34, 34, 40)); Faced(s, 0f, 0.096f, -0.034f, 32, 0f, 0f, 0.058f, 0f, 0.073f, 0.007f, 0.078f, 0.018f, 0.078f, 0.05f, 0.073f, 0.061f, 0.058f, 0.068f, 0f, 0.07f); On(Mat.Pile, Rgb(70, 70, 80)); foreach (float z in new[] { -0.012f, 0.012f }) Torus(s.P(0f, 0.096f, z), s.Z, 0.0785f * s.S, 0.002f * s.S, 36, 5); Eyes(s, 0.027f, 0.112f, 0.037f, 0.0175f, true); On(Mat.Paint, Rgb(240, 80, 100, 0.8f)); m.Split = 0f; m.Tube(Enumerable.Range(0, 11).Select(i => { float a = MathF.PI * (1.15f + 0.7f * i / 10f); return s.P(MathF.Cos(a) * 0.031f, 0.094f + MathF.Sin(a) * 0.028f, 0.0375f); }).ToArray(), 0.0026f * s.S, 6, false, true); m.Split = 1.4f;
                On(Mat.Pile, Rgb(214, 34, 46)); foreach (int e in new[] { -1, 1 }) { Limb(s, 0.0105f, e * 0.074f, 0.088f, 0f, e * 0.094f, 0.075f, 0.012f, e * 0.101f, 0.056f, 0.024f); Egg(s, e * 0.101f, 0.052f, 0.026f, 0.0175f, 0.0165f, 0.0175f, 12, 8); Egg(s, e * 0.032f, 0.0125f, 0.022f, 0.021f, 0.0135f, 0.03f, 12, 8); } break;
            case 2:
                On(Mat.Pile, Rgb(40, 100, 206)); Egg(s, 0f, 0.07f, 0f, 0.058f, 0.068f, 0.05f, 18, 12); On(Mat.Pile, Rgb(250, 250, 250)); Torus(s.P(0f, 0.046f, 0f), s.Y, 0.052f * s.S, 0.0062f * s.S, 26, 6); Print(s, "crest b", 0f, 0.086f, 0.0515f, 0.034f);
                On(Mat.Pile, Rgb(248, 248, 244)); Egg(s, 0f, 0.158f, 0.002f, 0.049f, 0.044f, 0.043f, 18, 12); foreach (int e in new[] { -1, 1 }) { Egg(s, e * 0.036f, 0.193f, 0f, 0.0155f, 0.0155f, 0.009f, 12, 8); Limb(s, 0.0165f, e * 0.045f, 0.106f, 0.004f, e * 0.072f, 0.085f, 0.02f, e * 0.076f, 0.06f, 0.036f); Egg(s, e * 0.034f, 0.0215f, 0.05f, 0.0225f, 0.0235f, 0.024f, 14, 9); } Egg(s, 0f, 0.1475f, 0.039f, 0.0215f, 0.0165f, 0.0165f, 14, 9); On(Mat.Pile, Rgb(238, 176, 186)); foreach (int e in new[] { -1, 1 }) { Egg(s, e * 0.036f, 0.1925f, 0.0052f, 0.009f, 0.009f, 0.0055f, 10, 6); Egg(s, e * 0.034f, 0.0215f, 0.0715f, 0.0105f, 0.011f, 0.0038f, 10, 6); } On(Mat.Paint, Rgb(20, 18, 22, 1.6f)); Egg(s, 0f, 0.1545f, 0.0545f, 0.0078f, 0.0056f, 0.0042f, 10, 6); Eyes(s, 0.0195f, 0.167f, 0.0405f, 0.0058f, false); break;
            case 3:
                On(Mat.Pile, Rgb(176, 84, 214)); Egg(s, 0f, 0.122f, 0f, 0.061f, 0.066f, 0.056f, 20, 14); for (int i = 0; i < 8; i++) { float a = MathF.Tau * (i + 0.5f) / 8f, x = MathF.Cos(a), z = MathF.Sin(a), up = 0.016f + 0.02f * (i % 2); Limb(s, 0.0145f, x * 0.03f, 0.076f, z * 0.03f, x * 0.055f, 0.042f, z * 0.055f, x * 0.083f, 0.0155f, z * 0.083f, x * 0.108f, up + 0.008f, z * 0.108f); } On(Mat.Pile, Rgb(236, 160, 240)); for (int i = 0; i < 5; i++) { float a = 0.9f + i * 0.33f; Egg(s, MathF.Cos(a * 1.4f) * 0.032f, 0.158f + 0.008f * (i % 3), 0.026f + 0.004f * (i % 2), 0.0058f, 0.0062f, 0.0052f, 8, 6); }
                Eyes(s, 0.0235f, 0.117f, 0.0505f, 0.0165f, true); On(Mat.Paint, Rgb(80, 24, 100, 0.9f)); m.Split = 0f; m.Tube(Enumerable.Range(0, 9).Select(i => { float a = MathF.PI * (1.2f + 0.6f * i / 8f); return s.P(MathF.Cos(a) * 0.017f, 0.0965f + MathF.Sin(a) * 0.0155f, 0.0525f); }).ToArray(), 0.0019f * s.S, 6, false, true); m.Split = 1.4f; break;
            default:
                On(Mat.Pile, Rgb(150, 90, 44)); Egg(s, 0f, 0.07f, 0f, 0.056f, 0.066f, 0.048f, 18, 12); Egg(s, 0f, 0.156f, 0.001f, 0.047f, 0.043f, 0.042f, 18, 12); foreach (int e in new[] { -1, 1 }) { Egg(s, e * 0.038f, 0.191f, 0f, 0.0165f, 0.0165f, 0.0095f, 12, 8); Limb(s, 0.0155f, e * 0.045f, 0.104f, 0.004f, e * 0.075f, 0.09f, 0.02f, e * 0.082f, 0.07f, 0.034f); } On(Mat.Pile, Rgb(224, 178, 116)); Egg(s, 0f, 0.144f, 0.033f, 0.0225f, 0.0175f, 0.0175f, 14, 9);
                On(Mat.Paint, Rgb(248, 248, 246, 1.3f)); foreach (int e in new[] { -1, 1 }) { Box(s.At(e * 0.034f, 0.036f, 0.05f).Tip(12f), -0.0235f, -0.034f, -0.0075f, 0.0235f, 0.034f, 0.0075f, 0.0055f); } On(Mat.Paint, Rgb(204, 28, 40, 1.2f)); foreach (int e in new[] { -1, 1 }) foreach (float y in new[] { -0.014f, 0.012f }) Box(s.At(e * 0.034f, 0.036f, 0.05f).Tip(12f), -0.0238f, y - 0.003f, -0.007f, 0.0238f, y + 0.003f, 0.0082f, 0.001f); Box(s.At(0.088f, 0.072f, 0.04f), -0.017f, -0.017f, -0.005f, 0.017f, 0.024f, 0.006f, 0.004f); On(Mat.Leather, Rgb(120, 66, 30, 1.1f)); Egg(s, -0.088f, 0.07f, 0.04f, 0.0205f, 0.0225f, 0.0115f, 14, 9);
                Eyes(s, 0.0185f, 0.165f, 0.0395f, 0.0056f, false); On(Mat.Paint, Rgb(20, 18, 22, 1.6f)); Egg(s, 0f, 0.1515f, 0.0495f, 0.0074f, 0.0052f, 0.004f, 10, 6); On(Mat.Brass, Chrome); m.Split = 0f; for (int i = -2; i <= 2; i++) m.Tube(Enumerable.Range(0, 9).Select(k => { float a = (k / 8f - 0.5f) * 2.3f; return s.P(i * 0.0155f, 0.156f + MathF.Sin(a) * 0.045f, 0.0045f + MathF.Cos(a) * MathF.Sqrt(MathF.Max(0.0004f, 0.0545f * 0.0545f - i * i * 0.0155f * 0.0155f))); }).ToArray(), 0.0013f * s.S, 5); for (int j = -2; j <= 2; j++) m.Tube(Enumerable.Range(0, 11).Select(k => { float a = (k / 10f - 0.5f) * 2.4f, q = MathF.Sqrt(0.0545f * 0.0545f - j * j * 0.0135f * 0.0135f); return s.P(MathF.Sin(a) * q * 0.95f, 0.156f + j * 0.0135f, 0.0045f + MathF.Cos(a) * q); }).ToArray(), 0.0013f * s.S, 5); m.Split = 1.4f; break;
        }
    }

    // ---- what the games are played with ----

    protected void Mallet(Spot s, Vector4 tint, float r = CinemaPlan.MalletRadius) { On(Mat.Pile, Rgb(230, 230, 226)); Turned(s, 0f, 0f, 0f, 30, 0f, 0f, r * 0.94f, 0f, r * 0.95f, 0.002f); On(Mat.Paint, tint); Turned(s, 0f, 0.0015f, 0f, 30, r * 0.9f, 0f, r * 0.99f, 0f, r, 0.003f, r, 0.0165f, r * 0.965f, 0.0205f, r * 0.9f, 0.0215f, r * 0.8f, 0.0155f, r * 0.45f, 0.0145f, r * 0.36f, 0.022f, r * 0.31f, 0.044f, r * 0.385f, 0.057f, r * 0.385f, 0.066f, r * 0.3f, 0.0735f, 0f, 0.0755f); }
    protected void Flat(Spot s, Vector4 tint, float r = CinemaPlan.PuckRadius) { On(Mat.Paint, tint); Turned(s, 0f, 0f, 0f, 30, 0f, 0.0008f, r * 0.9f, 0f, r * 0.985f, 0.0008f, r, 0.002f, r, 0.0056f, r * 0.985f, 0.0068f, r * 0.93f, 0.0074f, r * 0.7f, 0.0072f, r * 0.67f, 0.0062f, 0f, 0.0062f); }
    protected void Joystick(Spot s, Vector4 tint) { On(Mat.Brass, Chrome); Turned(s, 0f, 0f, 0f, 10, 0.0048f, -0.004f, 0.0046f, 0.052f); On(Mat.Paint, tint); Ball(s, 0f, 0.0635f, 0f, 0.0172f, 18, 12); }
}

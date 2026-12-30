using System.Numerics;
using WebsiteMOTD;

/// <summary>A place with directions of its own: x to the right for who looks at it, y up, z towards them. Small things are given in these, in metres.</summary>
readonly struct Spot
{
    public readonly Vector3 O, X, Y, Z; public readonly float S;
    Spot(Vector3 o, Vector3 x, Vector3 y, Vector3 z, float s) { O = o; X = x; Y = y; Z = z; S = s; }
    public Spot(Vector3 o, Vector3 front, float s = 1f) { O = o; Z = Vector3.Normalize(front); Y = Vector3.UnitY; X = Vector3.Normalize(Vector3.Cross(Z, Y)); Y = Vector3.Normalize(Vector3.Cross(X, Z)); S = s; }
    public Vector3 P(float x, float y, float z) => O + (X * x + Y * y + Z * z) * S;
    public Vector3 P(Vector3 p) => P(p.X, p.Y, p.Z);
    public Vector3 D(float x, float y, float z) => Vector3.Normalize(X * x + Y * y + Z * z);
    public Spot At(float x, float y, float z, float s = 1f) => new(P(x, y, z), X, Y, Z, S * s);
    static (float c, float s) R(float degrees) => (MathF.Cos(degrees * MathF.PI / 180f), MathF.Sin(degrees * MathF.PI / 180f));
    /// <summary>Turned around its own height: its front goes to the right.</summary>
    public Spot Turn(float degrees) { var (c, s) = R(degrees); return new(O, X * c - Z * s, Y, Z * c + X * s, S); }
    /// <summary>Its top goes away from who looks at it.</summary>
    public Spot Tip(float degrees) { var (c, s) = R(degrees); return new(O, X, Y * c - Z * s, Z * c + Y * s, S); }
    /// <summary>Its top goes to the right.</summary>
    public Spot Roll(float degrees) { var (c, s) = R(degrees); return new(O, X * c - Y * s, Y * c + X * s, Z, S); }
}

/// <summary>Small things, to be seen from close by: what stands on tables, bars and in shop windows.</summary>
abstract partial class Builder
{
    protected static readonly Vector4 Chrome = Rgb(226, 231, 238, 1.3f), Cast = Rgb(132, 136, 142, 0.9f), Rubber = Rgb(22, 22, 24, 0.5f), China = Rgb(240, 238, 230, 1.7f), Vinyl = Rgb(176, 18, 30, 1.35f), Kraft = Rgb(180, 140, 92, 0.3f), Mint = Rgb(120, 200, 176, 1.5f), Paper = Rgb(246, 242, 232, 0.4f), Leaf = Rgb(58, 116, 50, 0.7f), Ink = Rgb(16, 16, 18, 1.3f);

    /// <summary>What is built here is only seen from afar: round things get fewer sides, small edges are left sharp.</summary>
    protected void Coarse(float k, Action build) { float was = m.Fineness; m.Fineness = was * k; build(); m.Fineness = was; }

    // ---- shapes in a spot ----

    protected void Box(Spot s, float x0, float y0, float z0, float x1, float y1, float z1, float bevel = 0f, Model.Side sides = Model.Side.All) =>
        m.Oriented(s.P((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f), s.X, s.Y, s.Z, new Vector3(MathF.Abs(x1 - x0), MathF.Abs(y1 - y0), MathF.Abs(z1 - z0)) * (s.S / 2f), bevel * s.S, sides);

    /// <summary>Turned on a lathe: radius, height, radius, height... Corners sharper than about 45 degrees stay sharp.</summary>
    protected void Turned(Vector3 foot, Vector3 axis, float scale, int sides, params float[] rh)
    {
        int n = rh.Length / 2; var p = new List<Vector2>(); Vector2 At(int i) => new(rh[2 * i] * scale, rh[2 * i + 1] * scale);
        for (int i = 0; i < n; i++) { p.Add(At(i)); if (i > 0 && i < n - 1 && Vector2.Dot(Vector2.Normalize(At(i) - At(i - 1)), Vector2.Normalize(At(i + 1) - At(i))) < 0.74f) p.Add(At(i)); }
        float split = m.Split; m.Split = MathF.Min(split, 0.5f); m.Lathe(foot, axis, p.ToArray(), sides); m.Split = split;
    }
    /// <summary>Standing upright in its spot.</summary>
    protected void Turned(Spot s, float x, float y, float z, int sides, params float[] rh) => Turned(s.P(x, y, z), s.Y, s.S, sides, rh);
    /// <summary>Its axis towards who looks at it.</summary>
    protected void Faced(Spot s, float x, float y, float z, int sides, params float[] rh) => Turned(s.P(x, y, z), s.Z, s.S, sides, rh);
    /// <summary>Its axis to the right.</summary>
    protected void Lying(Spot s, float x, float y, float z, int sides, params float[] rh) => Turned(s.P(x, y, z), s.X, s.S, sides, rh);

    protected static Vector3[] Points(Spot s, params float[] xyz) => Enumerable.Range(0, xyz.Length / 3).Select(i => s.P(xyz[3 * i], xyz[3 * i + 1], xyz[3 * i + 2])).ToArray();
    protected void Pipe(Spot s, float r, int sides, bool caps, params float[] xyz) => m.Tube(Points(s, xyz), r * s.S, sides, false, caps);
    /// <summary>A pipe bent smoothly through its points.</summary>
    protected void Bent(Spot s, float r, int sides, bool caps, int fine, params float[] xyz) => m.Tube(Smooth(Points(s, xyz), fine), r * s.S, sides, false, caps);
    protected static Vector3[] Smooth(Vector3[] p, int fine, bool closed = false)
    {
        var made = new List<Vector3>(); int n = p.Length; Vector3 G(int i) => closed ? p[(i % n + n) % n] : p[Math.Clamp(i, 0, n - 1)];
        for (int i = 0; i < (closed ? n : n - 1); i++) for (int k = 0; k < fine; k++) { float t = k / (float)fine, t2 = t * t, t3 = t2 * t; made.Add(0.5f * (2f * G(i) + (G(i + 1) - G(i - 1)) * t + (2f * G(i - 1) - 5f * G(i) + 4f * G(i + 1) - G(i + 2)) * t2 + (3f * G(i) - G(i - 1) - 3f * G(i + 1) + G(i + 2)) * t3)); }
        if (!closed) made.Add(p[^1]); return made.ToArray();
    }
    /// <summary>A round bar bent to a ring, around an axis.</summary>
    protected void Torus(Vector3 centre, Vector3 axis, float ring, float r, int around = 24, int sides = 8) { var (_, u, v) = Model.Axes(axis); m.Tube(Enumerable.Range(0, around).Select(i => { float a = MathF.Tau * i / around; return centre + (u * MathF.Cos(a) + v * MathF.Sin(a)) * ring; }).ToArray(), r, sides, true); }

    protected static Vector2[] Rounded(float w, float h, float r, int steps = 4)
    {
        var made = new List<Vector2>(); foreach (var (x, y, a) in new[] { (1f, 1f, 0f), (-1f, 1f, 90f), (-1f, -1f, 180f), (1f, -1f, 270f) }) for (int i = 0; i <= steps; i++) { float t = (a + 90f * i / steps) * MathF.PI / 180f; made.Add(new(x * (w / 2f - r) + MathF.Cos(t) * r, y * (h / 2f - r) + MathF.Sin(t) * r)); } return made.ToArray();
    }
    protected static Vector2[] V2(params float[] xy) => Enumerable.Range(0, xy.Length / 2).Select(i => new Vector2(xy[2 * i], xy[2 * i + 1])).ToArray();
    /// <summary>A closed outline, bent smoothly through its points.</summary>
    protected static Vector2[] Curvy(int fine, params float[] xy) => Smooth(V2(xy).Select(p => new Vector3(p, 0f)).ToArray(), fine, true).Select(p => new Vector2(p.X, p.Y)).ToArray();
    /// <summary>Cut out of a board: an outline in the spot's x and y, from z on so deep towards who looks. Edges broken by "round".</summary>
    protected void Cut(Spot s, Vector2[] outline, float x, float y, float z, float depth, float k = 1f, bool back = false, Vector4? sides = null)
    {
        var (mat, tint, split) = (m.Mat, m.Tint, m.Split); m.Split = 0f; var o = Outline.Of(outline); m.Raise(o, s.P(x, y, z), s.X, s.Y, k * s.S, depth * s.S, () => On(mat, tint), () => On(mat, sides ?? tint)); On(mat, tint); if (back) m.Fill(o, p => s.P(x + p.X * k, y + p.Y * k, z), -s.Z, k * s.S); m.Split = split;
    }

    /// <summary>A print bent around something upright and round. Angles in degrees: 0 is towards who looks, then to the right.</summary>
    protected void Wrap(Spot s, string name, float x, float y, float z, float r0, float r1, float h, float from = -180f, float to = 180f, int sides = 16, float lit = 0f, int times = 1)
    {
        sides = m.Sides(sides, 6); while (times > 1 && sides % times != 0) sides++;
        var (mat, tint, split) = (m.Mat, m.Tint, m.Split); var uv = art.Print(name); On(art.Sheet(name), lit > 0f ? new(lit, lit, lit, 0f) : Vector4.One); m.Split = 0f; float slope = (r0 - r1) / h;
        for (int i = 0; i < sides; i++)
        {
            float a = (from + (to - from) * i / sides) * MathF.PI / 180f, b = (from + (to - from) * (i + 1) / sides) * MathF.PI / 180f, u0 = uv.X + (uv.Z - uv.X) * (i * times % sides / (float)sides), u1 = u0 + (uv.Z - uv.X) * times / sides;
            Vector3 P(float t, float r, float up) => s.P(x + MathF.Sin(t) * r, y + up, z + MathF.Cos(t) * r); Vector3 N(float t) => s.D(MathF.Sin(t), slope, MathF.Cos(t));
            m.Quad(new(P(a, r0, 0f), N(a), new(u0, uv.Y)), new(P(b, r0, 0f), N(b), new(u1, uv.Y)), new(P(b, r1, h), N(b), new(u1, uv.W)), new(P(a, r1, h), N(a), new(u0, uv.W)), N(a) + N(b));
        }
        (m.Mat, m.Tint, m.Split, m.Chart, m.OwnUv) = (mat, tint, split, null, null);
    }

    /// <summary>A print, flat, its middle at x, y, z.</summary>
    protected void Print(Spot s, string name, float x, float y, float z, float h, float lit = 0f, float w = 0f) { float split = m.Split; m.Split = MathF.Min(split, 0.7f); Print(name, s.P(x, y, z), s.X, s.Y, h * s.S, lit, w * s.S); m.Split = split; }

    /// <summary>A cushion between two corners, its top bulging. Lies in x and z.</summary>
    protected void Cushion(Spot s, float x0, float z0, float x1, float z1, float y, float h, float puff, int nx = 8, int nz = 8, float sharp = 6f)
    {
        nx = m.Sides(nx, 3); nz = m.Sides(nz, 3); float split = m.Split; m.Split = 0f; m.Sheet(nx * 2, nz * 2, (u, v) =>
        {
            // The outermost fifth of the sheet are the sides
            float a = u * 2f - 1f, b = v * 2f - 1f, x = MathF.Sin(a * MathF.PI / 2f), q = MathF.Sin(b * MathF.PI / 2f), e = MathF.Min(1f, MathF.Pow(MathF.Abs(x), sharp) + MathF.Pow(MathF.Abs(q), sharp)), up = MathF.Sqrt(MathF.Max(0f, 1f - e)), crown = (1f - x * x) * (1f - q * q);
            return s.P((x0 + x1) / 2f + x * (x1 - x0) / 2f, y + h * up + puff * crown, (z0 + z1) / 2f + q * (z1 - z0) / 2f);
        }, new((x1 - x0) * 2.4f, (z1 - z0) * 2.4f), false, s.Y); m.Split = split;
    }
    protected void Ball(Spot s, float x, float y, float z, float r, int sides = 10, int rings = 7) => Egg(s, x, y, z, r, r, r, sides, rings);
    /// <summary>A ball drawn out differently each way.</summary>
    protected void Egg(Spot s, float x, float y, float z, float rx, float ry, float rz, int sides = 12, int rings = 8)
    {
        // The carpet's pile, much finer, is a plush toy's fur
        float fine = m.Mat == Mat.Pile ? 14f : 4f; sides = m.Sides(sides, 5); rings = m.Sides(rings, 3); float split = m.Split; m.Split = 0f; m.Sheet(sides, rings, (u, v) => { float a = u * MathF.Tau, b = (v - 0.5f) * MathF.PI; return s.P(x + MathF.Cos(a) * MathF.Cos(b) * rx, y + MathF.Sin(b) * ry, z + MathF.Sin(a) * MathF.Cos(b) * rz); }, new((rx + rz) * fine, ry * fine), false, default, true); m.Split = split;
    }
    /// <summary>Something like a sausage, a shoe or an arm: ovals along a line. Each: x, y, z of its middle, half its width (across), half its height.</summary>
    protected void Loft(Spot s, int around, int fine, Vector3 across, params float[] xyzwh)
    {
        around = m.Sides(around, 6); fine = m.Sides(fine, 1); int n = xyzwh.Length / 5; var at = Smooth(Enumerable.Range(0, n).Select(i => new Vector3(xyzwh[5 * i], xyzwh[5 * i + 1], xyzwh[5 * i + 2])).ToArray(), fine); var size = Smooth(Enumerable.Range(0, n).Select(i => new Vector3(xyzwh[5 * i + 3], xyzwh[5 * i + 4], 0f)).ToArray(), fine); float split = m.Split; m.Split = 0f; int rows = at.Length - 1;
        m.Sheet(around, rows, (u, v) =>
        {
            float f = v * rows; int i = Math.Clamp((int)f, 0, rows - 1); float t = f - i; var c = Vector3.Lerp(at[i], at[i + 1], t); var q = Vector3.Lerp(size[i], size[i + 1], t); Vector3 T(int k) => at[Math.Min(rows, k + 1)] - at[Math.Max(0, k - 1)]; var along = Vector3.Normalize(Vector3.Lerp(T(i), T(i + 1), t)); var up = Vector3.Normalize(Vector3.Cross(along, across)); float a = u * MathF.Tau; return s.P(c + across * (MathF.Cos(a) * q.X) + up * (MathF.Sin(a) * q.Y));
        }, new(1f, 1f), false, default, true); m.Split = split;
    }
    protected static Vector3 Along(Vector3[] path, float t) { float f = Math.Clamp(t, 0f, 1f) * (path.Length - 1); int i = Math.Min(path.Length - 2, (int)f); return Vector3.Lerp(path[i], path[i + 1], f - i); }
    protected static float Along(float[] values, float t) { float f = Math.Clamp(t, 0f, 1f) * (values.Length - 1); int i = Math.Min(values.Length - 2, (int)f); return values[i] + (values[i + 1] - values[i]) * (f - i); }

    /// <summary>Round, along a path, as thick at each of its points as it says there. wide, flat: the direction it is broad in, and how thin it is the other way.</summary>
    protected void Tapered(Vector3[] path, float[] radius, int sides, Vector3 wide, float flat = 1f, int fine = 5)
    {
        var p = Smooth(path, fine); m.Sheet(sides, p.Length - 1, (u, v) =>
        {
            float a = u * MathF.Tau, r = Along(radius, v); var along = Vector3.Normalize(Along(p, v + 0.02f) - Along(p, v - 0.02f)); var x = Vector3.Normalize(wide - along * Vector3.Dot(wide, along)); var y = Vector3.Cross(along, x);
            // Its ends are round
            float end = MathF.Min(v, 1f - v) * (p.Length - 1); r *= end < 1f ? MathF.Sqrt(MathF.Max(0f, 1f - (1f - end) * (1f - end))) : 1f; return Along(p, v) + (x * MathF.Cos(a) + y * (MathF.Sin(a) * flat)) * r;
        }, new(1.5f, 2f), false, default, true);
    }
    /// <summary>Sheets made without a hint may face inwards: builds and turns them outwards, away from a middle line (all points' average).</summary>
    protected void Outwards(Action build)
    {
        var before = m.Parts.ToDictionary(p => p.Key, p => (p.Value.Vertices.Count, p.Value.Indices.Count)); build();
        foreach (var (key, part) in m.Parts)
        {
            var (vertex, index) = before.GetValueOrDefault(key); if (part.Indices.Count == index) continue; var inside = Vector3.Zero; float volume = 0f; for (int i = vertex; i < part.Vertices.Count; i++) inside += part.Vertices[i].P; inside /= part.Vertices.Count - vertex;
            for (int i = index; i < part.Indices.Count; i += 3) { Vector3 a = part.Vertices[part.Indices[i]].P - inside, b = part.Vertices[part.Indices[i + 1]].P - inside, c = part.Vertices[part.Indices[i + 2]].P - inside; volume += Vector3.Dot(a, Vector3.Cross(b, c)); }
            if (volume >= 0f) continue; for (int i = vertex; i < part.Vertices.Count; i++) { var v = part.Vertices[i]; v.Probe -= v.N * 0.024f; v.N = -v.N; v.T.W = -v.T.W; part.Vertices[i] = v; } for (int i = index; i < part.Indices.Count; i += 3) (part.Indices[i + 1], part.Indices[i + 2]) = (part.Indices[i + 2], part.Indices[i + 1]);
        }
    }

    /// <summary>Glass with a colour in it. body: how much of what is behind it is covered.</summary>
    protected static Vector4 Tinted(int r, int g, int b, float body) { var c = Rgb(r, g, b); return new(c.X, c.Y, c.Z, 1f + body); }

    // ---- lamps ----

    /// <summary>Hangs from the ceiling: a cord, a shade of enamel, a bulb.</summary>
    protected void Pendant(Vector3 ceiling, float drop, Vector4 shade, float r, float power, Vector4? tone = null, bool halo = true)
    {
        var s = new Spot(ceiling - Y * drop, -Z); var color = tone ?? WarmGlow; On(Mat.Paint, Ink); Turned(s, 0f, drop - 0.03f, 0f, 14, 0.05f, 0.03f, 0.05f, 0.015f, 0.03f, 0f, 0f, 0f); m.Rod(s.P(0f, 0.2f, 0f), ceiling, 0.006f, 5); On(Mat.Brass, Gold); Turned(s, 0f, 0.13f, 0f, 12, 0f, 0f, 0.026f, 0f, 0.026f, 0.05f, 0.016f, 0.075f, 0f, 0.08f);
        m.LetsLightBy = false; On(Mat.Paint, shade); Turned(s, 0f, 0f, 0f, 26, r, 0f, r * 1.01f, 0.006f, r * 0.93f, 0.035f, r * 0.62f, 0.085f, r * 0.3f, 0.12f, 0.03f, 0.145f); On(Mat.Paint, Rgb(250, 246, 236)); m.BothSides(() => { }); Turned(s, 0f, 0f, 0f, 26, 0.03f, 0.138f, r * 0.29f, 0.114f, r * 0.6f, 0.079f, r * 0.91f, 0.031f, r * 0.985f, 0.002f, r, 0f);
        m.Split = 0f; m.Shining(color, 2.2f); m.Ball(s.P(0f, 0.055f, 0f), 0.036f, 10, 7); m.Split = 1.4f; if (halo) m.Halo(s.P(0f, 0.03f, 0f), r * 1.7f, color, 0.3f); if (power > 0f) lamps.Add(Lamp.Bulb(zone, s.P(0f, 0.03f, 0f), 0.05f, L(color, power)));
    }

    // ---- tableware and food ----

    protected void Dish(Spot s, float r, Vector4? tint = null) { On(Mat.Paint, tint ?? China); Turned(s, 0f, 0f, 0f, 22, 0f, 0.004f, r * 0.55f, 0.004f, r * 0.58f, 0f, r * 0.62f, 0f, r * 0.64f, 0.006f, r, 0.017f, r * 0.995f, 0.021f, r * 0.68f, 0.0095f, 0f, 0.008f); }
    protected void Mug(Spot s, Vector4 tint, bool full = true)
    {
        On(Mat.Paint, tint); Turned(s, 0f, 0f, 0f, 16, 0f, 0.002f, 0.028f, 0f, 0.034f, 0.006f, 0.041f, 0.03f, 0.042f, 0.09f, 0.040f, 0.093f, 0.0375f, 0.09f, 0.037f, full ? 0.076f : 0.02f, full ? 0f : 0.03f, full ? 0.076f : 0.008f); Bent(s, 0.0055f, 6, false, 3, 0.038f, 0.075f, 0f, 0.062f, 0.074f, 0f, 0.068f, 0.05f, 0f, 0.058f, 0.028f, 0f, 0.038f, 0.026f, 0f); if (full) { On(Mat.Paint, Rgb(40, 20, 10, 1.9f)); Turned(s, 0f, 0.0765f, 0f, 16, 0.0372f, 0f, 0f, 0.0005f); }
    }
    protected void Shake(Spot s, Vector4 tint, bool cherry = true)
    {
        On(Mat.Paint, tint); Turned(s, 0f, 0f, 0f, 16, 0.012f, 0.03f, 0.024f, 0.05f, 0.03f, 0.1f, 0.036f, 0.168f, 0f, 0.169f); On(Mat.Glass, Tinted(236, 246, 250, 0.10f)); Turned(s, 0f, 0f, 0f, 16, 0f, 0.0f, 0.036f, 0f, 0.036f, 0.008f, 0.01f, 0.018f, 0.014f, 0.028f, 0.026f, 0.048f, 0.032f, 0.1f, 0.0385f, 0.18f, 0.0415f, 0.184f);
        On(Mat.Paint, Rgb(255, 250, 238, 0.9f)); for (int i = 0; i < 16; i++) { float a = i * 1.9f, k = 1f - i / 17f; Ball(s, MathF.Cos(a) * 0.022f * k, 0.172f + i * 0.0026f, MathF.Sin(a) * 0.022f * k, 0.0125f * (0.6f + 0.4f * k), 8, 5); } if (cherry) { On(Mat.Paint, Rgb(200, 14, 30, 1.9f)); Ball(s, 0f, 0.222f, 0f, 0.0095f, 10, 7); On(Mat.Paint, Rgb(60, 90, 30)); Bent(s, 0.0011f, 4, false, 3, 0f, 0.23f, 0f, 0.004f, 0.245f, 0f, 0.013f, 0.255f, 0f); } Straw(s, 0.012f, 0.12f, 0.004f, 0.036f, 0.285f, 0.006f);
    }
    protected void Straw(Spot s, float x0, float y0, float z0, float x1, float y1, float z1, Vector4? stripe = null) { for (int i = 0; i < 8; i++) { On(Mat.Paint, i % 2 == 0 ? stripe ?? Rgb(216, 30, 42, 1.2f) : Rgb(250, 248, 242, 1.2f)); m.Rod(s.P(Vector3.Lerp(new(x0, y0, z0), new(x1, y1, z1), i / 8f)), s.P(Vector3.Lerp(new(x0, y0, z0), new(x1, y1, z1), (i + 1) / 8f)), 0.0034f * s.S, 7, i == 7); } }

    protected void Burger(Spot s, float r = 0.052f)
    {
        On(Mat.Leather, Rgb(214, 152, 78, 0.9f)); Turned(s, 0f, 0f, 0f, 20, 0f, 0f, r * 0.9f, 0f, r, 0.006f, r, 0.014f, 0f, 0.015f); On(Mat.Pile, Rgb(84, 44, 24, 1.2f)); Turned(s, 0f, 0.015f, 0f, 20, 0f, 0f, r * 0.99f, 0f, r * 1.05f, 0.006f, r * 1.0f, 0.014f, 0f, 0.015f);
        On(Mat.Paint, Rgb(250, 176, 40, 1.4f)); m.Split = 0f; m.BothSides(() => m.Sheet(6, 6, (u, v) => { float x = (u - 0.5f) * r * 1.95f, z = (v - 0.5f) * r * 1.95f, q = MathF.Max(0f, MathF.Sqrt(x * x + z * z) - r); return s.P(x * 0.94f + z * 0.34f, 0.0315f - q * 0.9f, z * 0.94f - x * 0.34f); }, new(1, 1), false, s.Y)); On(Mat.Paint, Rgb(96, 158, 48, 1f)); m.BothSides(() => m.Sheet(44, 1, (u, v) => { float a = u * MathF.Tau; return s.P(MathF.Cos(a) * r * (0.8f + 0.33f * v), 0.034f + v * (0.0035f * MathF.Sin(a * 11f) - 0.001f), MathF.Sin(a) * r * (0.8f + 0.33f * v)); }, new(1, 1), false, s.Y)); m.Split = 1.4f;
        On(Mat.Paint, Rgb(206, 44, 34, 1.6f)); Turned(s, 0.004f, 0.034f, 0f, 18, r * 0.95f, 0f, r * 0.97f, 0.003f, r * 0.94f, 0.006f, 0f, 0.006f); On(Mat.Leather, Rgb(206, 138, 64, 1.2f)); Turned(s, 0f, 0.041f, 0f, 22, r * 0.9f, 0f, r * 1.0f, 0.004f, r * 1.0f, 0.012f, r * 0.86f, 0.026f, r * 0.55f, 0.036f, 0f, 0.040f);
        On(Mat.Paint, Rgb(250, 232, 190)); for (int i = 0; i < 22; i++) { float k = MathF.Sqrt(Model.Random(i, 7)) * 0.8f, a = i * 2.4f, up = 0.0405f * MathF.Sqrt(MathF.Max(0f, 1f - k * k * 0.86f)); Egg(s.At(MathF.Cos(a) * r * k, 0.0405f + up, MathF.Sin(a) * r * k).Turn(i * 57f), 0f, 0f, 0f, 0.0028f, 0.0012f, 0.0016f, 6, 4); }
    }
    protected void Fries(Spot s)
    {
        On(Mat.Paint, Rgb(212, 30, 38, 0.8f)); m.BothSides(() => { m.Split = 0f; m.Sheet(10, 3, (u, v) => { float a = MathF.PI * u; return s.P(MathF.Cos(a) * (0.03f + 0.012f * v), v * (0.075f - 0.02f * MathF.Sin(a)), MathF.Sin(a) * (0.013f + 0.007f * v)); }, new(1, 1), false, s.Z); m.Sheet(6, 2, (u, v) => s.P((u - 0.5f) * (0.06f + 0.024f * v), v * (0.08f + 0.014f * MathF.Sin(MathF.PI * u)), -0.001f), new(1, 1), false, s.Z); m.Split = 1.4f; });
        for (int i = 0; i < 24; i++) { On(Mat.Paint, i % 3 == 0 ? Rgb(236, 180, 74, 0.9f) : Rgb(248, 204, 104, 0.9f)); float x = (Model.Random(i, 11) - 0.5f) * 0.062f, z = 0.003f + Model.Random(i, 12) * 0.012f, lean = x * 0.5f + (Model.Random(i, 13) - 0.5f) * 0.02f, up = 0.082f + 0.04f * Model.Random(i, 14); m.Split = 0f; m.Beam(s.P(x * 0.7f, 0.02f, z), s.P(x + lean, up, z + 0.006f * (Model.Random(i, 15) - 0.3f)), 0.0068f, 0.0068f); m.Split = 1.4f; }
    }
    /// <summary>A pie or a cake cut open: from one angle to another. filling shows at the cut and between the strips on top.</summary>
    protected void Pie(Spot s, float r, Vector4 filling, float from = 0f, float to = 360f, bool lattice = true)
    {
        float A(float u) => (from + (to - from) * u) * MathF.PI / 180f; int n = Math.Max(6, (int)((to - from) / 9f)); m.Split = 0f; On(Mat.Leather, Rgb(222, 162, 84, 0.9f)); Vector3 P(float a, float k, float y) => s.P(MathF.Cos(a) * k, y, MathF.Sin(a) * k);
        m.Sheet(n, 1, (u, v) => P(A(u), r * (0.8f + 0.14f * v), 0.006f + 0.03f * v), new(3f, 1f), false, default, true); m.Sheet(n * 2, 4, (u, v) => { float a = A(u), b = v * MathF.PI; return P(a, r * (0.985f - 0.075f * MathF.Cos(b)), 0.036f + 0.008f * MathF.Sin(b) + 0.0025f * MathF.Sin(a * 34f)); }, new(3f, 1f), false, s.Y); On(Mat.Paint, filling); m.Sheet(n, 3, (u, v) => P(A(u), r * 0.92f * v, 0.041f + 0.006f * (1f - v * v)), new(2f, 1f), false, s.Y);
        if (lattice) { On(Mat.Leather, Rgb(232, 176, 98, 1f)); for (int way = 0; way < 2; way++) for (int i = -3; i <= 3; i++) { float o = i * r * 0.25f, half = MathF.Sqrt(MathF.Max(0f, r * r * 0.8f - o * o)); var pieces = new List<Vector3>(); for (int k = 0; k <= 10; k++) { float t = -half + 2f * half * k / 10f, x = way == 0 ? o : t, z = way == 0 ? t : o, a = MathF.Atan2(z, x); if (a < 0f) a += MathF.Tau; if (a < A(0f) || a > A(1f)) { Flush(); continue; } float q = MathF.Sqrt(x * x + z * z) / r; pieces.Add(s.P(x, 0.047f - 0.006f * q * q + 0.0015f * way, z)); } Flush(); void Flush() { if (pieces.Count > 1) for (int k = 0; k + 1 < pieces.Count; k++) { var d = pieces[k + 1] - pieces[k]; var side = Vector3.Normalize(Vector3.Cross(d, s.Y)); m.Oriented((pieces[k] + pieces[k + 1]) / 2f, side, s.Y, Vector3.Normalize(d), new Vector3(0.0085f, 0.002f, d.Length() / 2f / s.S + 0.001f) * s.S, 0.0012f * s.S, Model.Side.All & ~(Model.Side.Back | Model.Side.Front | Model.Side.Bottom)); } pieces.Clear(); } } }
        if (to - from < 359f) foreach (var (a, side) in new[] { (A(0f), 1f), (A(1f), -1f) }) { var n1 = s.D(MathF.Sin(a) * side, 0f, -MathF.Cos(a) * side); On(Mat.Paint, Model.Dim(filling, 1.15f)); m.Quad(new(P(a, 0f, 0.006f), n1, default), new(P(a, r * 0.86f, 0.006f), n1, new(1, 0)), new(P(a, r * 0.93f, 0.041f), n1, new(1, 1)), new(P(a, 0f, 0.047f), n1, new(0, 1)), n1); On(Mat.Leather, Rgb(226, 170, 94)); m.Quad(new(P(a, 0f, 0f), n1, default), new(P(a, r * 0.8f, 0f), n1, new(1, 0)), new(P(a, r * 0.82f, 0.008f), n1, new(1, 1)), new(P(a, 0f, 0.008f), n1, new(0, 1)), n1); }
        m.Split = 1.4f;
    }
    /// <summary>A foot, a plate, and a dome of glass over it.</summary>
    protected void Stand(Spot s, float r, float h, bool dome = true) { On(Mat.Paint, China); Turned(s, 0f, 0f, 0f, 24, 0f, 0f, r * 0.55f, 0f, r * 0.55f, 0.006f, r * 0.2f, 0.022f, r * 0.12f, 0.05f, r * 0.14f, h - 0.03f, r * 0.4f, h - 0.012f, r, h - 0.008f, r * 1.02f, h - 0.002f, r, h, 0f, h); if (!dome) return; On(Mat.Glass, Tinted(230, 244, 248, 0.05f)); Turned(s, 0f, h, 0f, 24, r * 0.93f, 0f, r * 0.93f, r * 0.5f, r * 0.82f, r * 0.74f, r * 0.5f, r * 0.94f, 0f, r * 1.0f); On(Mat.Glass, Tinted(230, 244, 248, 0.3f)); Ball(s, 0f, h + r * 1.0f + 0.014f, 0f, 0.014f, 10, 7); }
    /// <summary>Its hole upwards. icing: the colour on top, sprinkles over it.</summary>
    protected void Doughnut(Spot s, float r, Vector4 icing, int seed = 0, int fine = 1, bool sprinkles = true, float from = 0f, float to = 360f)
    {
        float t = r * 0.42f, ring = r - t; int n = m.Sides(18 * fine, 9), around = m.Sides(6 * fine, 4); float A(float u) => (from + (to - from) * u) * MathF.PI / 180f; m.Split = 0f; Vector3 P(float a, float b, float k) => s.P(MathF.Cos(a) * (ring + MathF.Cos(b) * t * k), t * 0.82f + MathF.Sin(b) * t * 0.82f * k, MathF.Sin(a) * (ring + MathF.Cos(b) * t * k));
        On(Mat.Leather, Rgb(222, 156, 76, 0.8f)); m.Sheet(n, around, (u, v) => P(A(u), v * MathF.Tau, 1f), new(3f, 2f), false, default, true); On(Mat.Paint, icing);
        float Edge(float a, int side) => 0.12f + 0.16f * MathF.Sin(a * 5f + seed) + 0.1f * MathF.Sin(a * 9f + seed * 2f + side); m.Sheet(n * 2, around, (u, v) => { float a = A(u), low = Edge(a, 0), high = MathF.PI - Edge(a, 1), b = low + (high - low) * v, k = 1.0f + 0.055f * MathF.Pow(MathF.Max(0f, MathF.Sin(v * MathF.PI)), 0.3f); return P(a, b, k); }, new(3f, 1f), false, s.Y);
        if (sprinkles && m.Fineness >= 0.6f) for (int i = 0; i < 26 * fine; i++) { float a = A(Model.Random(seed + i, 21)), b = 0.5f + 2.1f * Model.Random(seed + i, 22), w = MathF.Tau * Model.Random(seed + i, 23); On(Mat.Paint, new[] { Rgb(255, 90, 150), Rgb(255, 220, 60), Rgb(90, 200, 250), Rgb(250, 250, 250), Rgb(120, 220, 110) }[i % 5]); Vector3 c = P(a, b, 1.075f), out1 = Vector3.Normalize(c - P(a, b, 0.5f)), e = Vector3.Normalize(Vector3.Cross(out1, s.D(MathF.Cos(w), 0.3f, MathF.Sin(w)))); m.Rod(c - e * r * 0.055f, c + e * r * 0.055f, r * 0.018f, fine > 1 ? 5 : 4, fine > 1); }
        if (to - from < 359f) { foreach (float a in new[] { A(0f), A(1f) }) { var side = s.D(MathF.Sin(a), 0f, -MathF.Cos(a)) * (a == A(0f) ? 1f : -1f); On(Mat.Pile, Rgb(246, 214, 150)); var c = P(a, 0f, 0f); for (int i = 0; i < 12; i++) { Vector3 p = P(a, MathF.Tau * i / 12f, 1f), q = P(a, MathF.Tau * (i + 1) / 12f, 1f); m.Three(new(c, side, default), new(p, side, new(1, 0)), new(q, side, new(1, 1)), side); } } } m.Split = 1.4f;
    }

    protected void Squeeze(Spot s, Vector4 tint) { On(Mat.Paint, tint); Turned(s, 0f, 0f, 0f, 14, 0f, 0f, 0.029f, 0f, 0.031f, 0.004f, 0.031f, 0.05f, 0.029f, 0.058f, 0.031f, 0.066f, 0.031f, 0.122f, 0.026f, 0.132f, 0.026f, 0.138f, 0.029f, 0.139f, 0.029f, 0.15f, 0.012f, 0.158f, 0.0035f, 0.195f, 0f, 0.196f); }
    protected void Napkins(Spot s) { On(Mat.Brass, Chrome); Box(s, -0.055f, 0f, -0.04f, 0.055f, 0.135f, 0.04f, 0.008f); On(Mat.Paint, Ink); foreach (int e in new[] { -1, 1 }) Box(s, -0.036f, 0.03f, e * 0.0405f - 0.0005f, 0.036f, 0.112f, e * 0.0405f + 0.0005f); On(Mat.Paint, Paper); foreach (int e in new[] { -1, 1 }) Box(s, -0.032f, 0.036f, e * 0.04f - 0.002f, 0.032f, 0.106f, e * 0.04f + 0.003f, 0.001f); }
    protected void Shaker(Spot s, bool pepper) { On(Mat.Paint, pepper ? Rgb(52, 46, 42) : Rgb(250, 250, 250)); Turned(s, 0f, 0f, 0f, 10, 0f, 0.003f, 0.014f, 0.003f, 0.0145f, 0.045f, 0f, 0.046f); On(Mat.Glass, Tinted(230, 240, 246, 0.12f)); Turned(s, 0f, 0f, 0f, 10, 0f, 0f, 0.019f, 0f, 0.02f, 0.006f, 0.017f, 0.06f); On(Mat.Brass, Chrome); Turned(s, 0f, 0.058f, 0f, 12, 0.018f, 0f, 0.0195f, 0.002f, 0.0185f, 0.016f, 0.012f, 0.025f, 0f, 0.028f); }
    protected void Sugar(Spot s) { On(Mat.Paint, Rgb(250, 250, 248, 0.5f)); Turned(s, 0f, 0f, 0f, 14, 0f, 0.005f, 0.028f, 0.005f, 0.028f, 0.07f, 0f, 0.074f); On(Mat.Glass, Tinted(230, 240, 246, 0.10f)); Turned(s, 0f, 0f, 0f, 14, 0f, 0f, 0.033f, 0f, 0.034f, 0.008f, 0.032f, 0.115f); On(Mat.Brass, Chrome); Turned(s, 0f, 0.113f, 0f, 14, 0.033f, 0f, 0.035f, 0.003f, 0.034f, 0.014f, 0.016f, 0.03f, 0f, 0.032f); Pipe(s, 0.0055f, 7, true, 0.008f, 0.135f, 0f, 0.026f, 0.165f, 0f); }
    protected void Condiments(Spot s) { Napkins(s); Squeeze(s.At(0.095f, 0f, 0.012f), Rgb(190, 20, 24, 1.3f)); Squeeze(s.At(0.165f, 0f, -0.01f), Rgb(244, 186, 30, 1.3f)); Shaker(s.At(-0.09f, 0f, 0.022f), false); Shaker(s.At(-0.128f, 0f, 0.008f), true); Sugar(s.At(-0.12f, 0f, -0.055f)); }

    /// <summary>A glass bottle with a label and a cap. drink: what is in it.</summary>
    protected void Bottle(Spot s, Vector4 glass, Vector4 drink, string label, Vector4 cap, float h = 0.24f, int sides = 14)
    {
        float k = h / 0.24f; On(Mat.Paint, drink); Turned(s, 0f, 0.004f, 0f, sides, 0f, 0f, 0.027f * k, 0f, 0.027f * k, 0.12f * k, 0.02f * k, 0.155f * k, 0.011f * k, 0.19f * k, 0f, 0.191f * k); On(Mat.Glass, glass); Turned(s, 0f, 0f, 0f, sides, 0f, 0.003f, 0.026f * k, 0f, 0.030f * k, 0.004f, 0.0305f * k, 0.03f * k, 0.029f * k, 0.05f * k, 0.0305f * k, 0.12f * k, 0.023f * k, 0.155f * k, 0.0135f * k, 0.19f * k, 0.0125f * k, 0.228f * k);
        if (label != null) Wrap(s, label, 0f, 0.055f * k, 0f, 0.0302f * k, 0.0312f * k, 0.055f * k, -100f, 100f, Math.Max(6, sides / 2)); On(Mat.Brass, cap); Turned(s, 0f, 0.226f * k, 0f, sides, 0.0165f * k, 0f, 0.0158f * k, 0.008f * k, 0.012f * k, 0.0125f * k, 0f, 0.0135f * k);
    }

    // ---- things of the game ----

    /// <summary>A skate on its blade, its toe to the right. x: along the foot, 0.29 long, 0.27 high.</summary>
    protected void Skate(Spot s, Vector4 boot, Vector4 trim, Vector4 lace, int fine = 1, bool laces = true)
    {
        int around = 10 + 4 * fine, along = 2 + fine; var side = new Vector3(0f, 0f, 1f);
        // The boot: down the ankle, round the heel, to the toe
        On(Mat.Leather, boot); Outwards(() => Loft(s, around, along, side, -0.052f, 0.262f, 0f, 0.036f, 0.052f, -0.05f, 0.225f, 0f, 0.0375f, 0.054f, -0.046f, 0.18f, 0f, 0.035f, 0.052f, -0.034f, 0.135f, 0f, 0.0355f, 0.055f, -0.002f, 0.105f, 0f, 0.037f, 0.048f, 0.05f, 0.094f, 0f, 0.041f, 0.036f, 0.1f, 0.088f, 0f, 0.042f, 0.029f));
        On(Mat.Leather, boot); Outwards(() => Loft(s, around, along, side, -0.092f, 0.085f, 0f, 0.012f, 0.018f, -0.085f, 0.088f, 0f, 0.027f, 0.030f, -0.055f, 0.09f, 0f, 0.0335f, 0.034f, -0.01f, 0.086f, 0f, 0.035f, 0.029f, 0.05f, 0.082f, 0f, 0.038f, 0.024f));
        // Toe cap, sole, a band around the ankle, the tongue
        On(Mat.Paint, trim); Outwards(() => Loft(s, around, along, side, 0.088f, 0.0875f, 0f, 0.0435f, 0.0305f, 0.12f, 0.085f, 0f, 0.0425f, 0.0275f, 0.148f, 0.0795f, 0f, 0.034f, 0.021f, 0.164f, 0.074f, 0f, 0.017f, 0.0115f, 0.168f, 0.0725f, 0f, 0.003f, 0.003f)); On(Mat.Paint, trim); Outwards(() => Loft(s, around, 2, side, -0.0525f, 0.268f, 0f, 0.0345f, 0.05f, -0.052f, 0.262f, 0f, 0.0385f, 0.0545f, -0.0505f, 0.24f, 0f, 0.0388f, 0.0555f, -0.05f, 0.235f, 0f, 0.037f, 0.0535f));
        On(Mat.Paint, Ink); Outwards(() => Loft(s, around, 1, side, -0.095f, 0.058f, 0f, 0.02f, 0.005f, -0.07f, 0.058f, 0f, 0.034f, 0.0055f, 0.04f, 0.058f, 0f, 0.038f, 0.0055f, 0.11f, 0.059f, 0f, 0.041f, 0.0055f, 0.155f, 0.062f, 0f, 0.028f, 0.005f)); On(Mat.Leather, Model.Dim(boot, 0.55f)); m.Split = 0f; m.BothSides(() => m.Sheet(5, 5, (u, v) => { float z = (u - 0.5f) * 2f, y = 0.175f + 0.125f * v; return s.P(-0.002f - 0.02f * (1f - v) * (1f - v) + 0.016f * v - 0.012f * z * z, y, z * (0.026f + 0.006f * v)); }, new(0.2f, 0.4f), false, s.X)); m.Split = 1.4f;
        // Holder with its two posts, and the blade
        On(Mat.Paint, Rgb(238, 240, 242, 1.2f)); var holder = V2(-0.09f, 0.055f, 0.142f, 0.055f, 0.136f, 0.043f, 0.112f, 0.036f, 0.138f, 0.024f, 0.146f, 0.016f, -0.1f, 0.016f, -0.094f, 0.026f, -0.072f, 0.036f, -0.086f, 0.044f); var gap = V2(-0.04f, 0.026f, -0.03f, 0.044f, 0.066f, 0.044f, 0.078f, 0.026f); var o = Outline.Of(holder, gap); foreach (int e in new[] { -1, 1 }) { var face = s.Z * e; m.Fill(o, p => s.P(p.X, p.Y, e * 0.0085f), face, s.S); } m.Raise(o, s.P(0f, 0f, -0.0085f), s.X, s.Y, s.S, 0.017f * s.S, null, () => On(Mat.Paint, Rgb(238, 240, 242, 1.2f)));
        On(Mat.Brass, Chrome); var blade = V2(-0.108f, 0.0175f, 0.15f, 0.0175f, 0.158f, 0.02f, 0.161f, 0.014f, 0.15f, 0.005f, 0.128f, 0.0005f, -0.088f, 0f, -0.105f, 0.004f, -0.112f, 0.011f); Cut(s, blade, 0f, 0f, -0.0018f, 0.0036f, 1f, true);
        if (!laces) return; On(Mat.Pile, lace); for (int i = 0; i < 6; i++) { float t = i / 5f, x = 0.068f - 0.066f * t, y = 0.128f + 0.105f * MathF.Pow(t, 1.35f), nx = t < 0.5f ? 0.3f : 0.75f; for (int e = -1; e <= 1; e += 2) { float x2 = 0.068f - 0.066f * MathF.Min(1f, t + 0.14f), y2 = 0.128f + 0.105f * MathF.Pow(MathF.Min(1f, t + 0.14f), 1.35f); m.Rod(s.P(x + 0.006f * nx, y + 0.004f, e * 0.022f), s.P(x2 + 0.009f, y2 + 0.005f, -e * 0.021f), 0.0021f * s.S, 5); } }
        Bent(s, 0.0021f, 5, false, 3, 0.012f, 0.24f, 0f, 0.03f, 0.252f, 0.016f, 0.034f, 0.24f, 0.028f, 0.018f, 0.232f, 0.014f, 0.012f, 0.238f, 0f, 0.028f, 0.25f, -0.018f, 0.032f, 0.236f, -0.028f, 0.014f, 0.232f, -0.012f);
    }

    /// <summary>A stick from its butt to its heel; blade: the way its toe points, across: the way its face looks.</summary>
    protected void HockeyStick(Vector3 butt, Vector3 heel, Vector3 toe, Vector4 shaft, Vector4 band, Vector4 tape, float k = 1f)
    {
        var along = Vector3.Normalize(heel - butt); var b = Vector3.Normalize(toe); var face = Vector3.Normalize(Vector3.Cross(along, b)); var edge = Vector3.Normalize(Vector3.Cross(face, along)); float l = (heel - butt).Length(); m.Split = 0f; void Piece(float t0, float t1, Vector4 tint, float w, Mat mat = Mat.Paint) { On(mat, tint); m.Oriented(butt + along * (l * (t0 + t1) / 2f), edge, along, face, new Vector3(0.0155f * w, l * (t1 - t0) / 2f, 0.0105f * w) * k, 0.003f * k); }
        Piece(0f, 0.018f, tape, 1.35f, Mat.Pile); Piece(0.018f, 0.12f, tape, 1.09f, Mat.Pile); Piece(0.12f, 0.99f, shaft, 1f); Piece(0.3f, 0.52f, band, 1.02f); Piece(0.56f, 0.575f, band, 1.02f); Piece(0.265f, 0.28f, band, 1.02f);
        // The blade: curved, rounded at its toe, taped
        var up = -along; Vector3 B(float u, float v) { float h = 0.072f * MathF.Pow(MathF.Max(0f, 1f - MathF.Pow(MathF.Max(0f, (u - 0.72f) / 0.28f), 2.4f)), 0.5f); return heel + b * ((0.31f * u - 0.012f) * k) + up * ((v * h - 0.004f + 0.03f * MathF.Max(0f, 0.25f - u) * v) * k) + face * (0.034f * u * u * k); }
        foreach (int e in new[] { 1, -1 }) { On(Mat.Pile, tape); m.Sheet(12, 2, (u, v) => B(0.16f + 0.84f * u, v) + face * (e * 0.0034f * k), new(1f, 0.3f), false, face * e); On(Mat.Paint, shaft); m.Sheet(2, 2, (u, v) => B(0.16f * u, v) + face * (e * 0.0036f * k), new(1f, 0.3f), false, face * e); } On(Mat.Pile, tape); m.Sheet(14, 1, (u, v) => B(u, 1f) + face * ((v - 0.5f) * 0.007f * k), new(1f, 0.1f), false, up); m.Sheet(14, 1, (u, v) => B(u, 0f) + face * ((v - 0.5f) * 0.007f * k), new(1f, 0.1f), false, -up); m.Split = 1.4f;
    }

    /// <summary>A helmet as on a peg, its front to who looks. visor: a pane, or a cage.</summary>
    protected void Helmet(Spot s, Vector4 tint, bool cage = false)
    {
        m.Split = 0f; On(Mat.Paint, tint); Vector3 H(float a, float b, float k) { float x = MathF.Sin(a) * MathF.Cos(b), z = MathF.Cos(a) * MathF.Cos(b), y = MathF.Sin(b); return s.P(x * 0.092f * k, 0.085f + y * 0.098f * k, z * 0.118f * k); } float Low(float a) => -0.55f + 0.62f * MathF.Pow(MathF.Max(0f, MathF.Cos(a)), 1.2f) - 0.25f * MathF.Pow(MathF.Abs(MathF.Sin(a)), 3f);
        m.Sheet(28, 9, (u, v) => { float a = u * MathF.Tau, b = Low(a) + (MathF.PI / 2f - Low(a)) * v, ridge = 0.03f * MathF.Pow(MathF.Max(0f, MathF.Cos(a * 1f) * MathF.Cos(a)), 0.5f) * MathF.Exp(-MathF.Pow(MathF.Sin(a) * 6f, 2f)) + (MathF.Abs(MathF.Sin(a * 4f)) > 0.86f && v is > 0.25f and < 0.75f ? -0.015f : 0f); return H(a, b, 1f + ridge); }, new(2f, 1f), false, default, true); On(Mat.Paint, Rgb(26, 26, 30, 0.5f)); m.Sheet(24, 6, (u, v) => { float a = u * MathF.Tau, b = Low(a) + (MathF.PI / 2f - Low(a)) * v; return H(a, b, 0.93f); }, new(2f, 1f), false, default, true); for (int i = 0; i < 28; i++) { float a = i * MathF.Tau / 28f, c = (i + 1) * MathF.Tau / 28f; On(Mat.Paint, Rgb(30, 30, 34)); m.Quad(new(H(a, Low(a), 0.93f), -s.Y, default), new(H(c, Low(c), 0.93f), -s.Y, default), new(H(c, Low(c), 1f), -s.Y, default), new(H(a, Low(a), 1f), -s.Y, default), -s.Y); }
        if (cage) { On(Mat.Brass, Chrome); for (int i = 0; i < 5; i++) { float y = 0.075f - i * 0.026f; m.Tube(Enumerable.Range(0, 11).Select(k => { float a = (k / 10f - 0.5f) * 2.6f; return s.P(MathF.Sin(a) * 0.096f, y, MathF.Cos(a) * 0.128f + 0.012f); }).ToArray(), 0.0022f, 5); } for (int i = -3; i <= 3; i++) { float a = i * 0.36f; m.Tube([s.P(MathF.Sin(a) * 0.096f, 0.08f, MathF.Cos(a) * 0.128f + 0.012f), s.P(MathF.Sin(a) * 0.097f, 0.02f, MathF.Cos(a) * 0.13f + 0.012f), s.P(MathF.Sin(a) * 0.09f, -0.034f, MathF.Cos(a) * 0.122f + 0.012f)], 0.0022f, 5); } }
        else { On(Mat.Glass, Tinted(180, 200, 214, 0.22f)); m.Sheet(14, 3, (u, v) => { float a = (u - 0.5f) * 2.5f; return s.P(MathF.Sin(a) * 0.099f, 0.085f - 0.075f * v * (1f - 0.25f * MathF.Abs(u - 0.5f) * 2f), MathF.Cos(a) * 0.127f + 0.004f + 0.008f * v); }, new(1, 1), false, s.Z); }
        On(Mat.Leather, Rgb(24, 24, 26)); foreach (int e in new[] { -1, 1 }) { m.Beam(s.P(e * 0.088f, 0.045f, 0.03f), s.P(e * 0.052f, -0.05f, 0.05f), 0.01f, 0.003f); m.Beam(s.P(e * 0.088f, 0.045f, -0.02f), s.P(e * 0.07f, -0.005f, 0.042f), 0.01f, 0.003f); } m.Beam(s.P(-0.052f, -0.05f, 0.05f), s.P(0.052f, -0.05f, 0.05f), 0.012f, 0.003f); m.Split = 1.4f;
    }

    /// <summary>A glove lying or hanging, its fingers down.</summary>
    protected void Glove(Spot s, Vector4 tint, Vector4 trim, bool left)
    {
        // Padded rolls over the back of the hand and the cuff, two pads to a finger, the palm in tan
        float fine = m.Fineness, e = left ? -1f : 1f; m.Fineness = MathF.Max(fine, 0.8f); m.Split = 0f;
        void Pad(Spot p, float w, float h, float d, Vector4 c) { On(Mat.Leather, c); Box(p, -w / 2f, -h / 2f, -d / 2f, w / 2f, h / 2f, d / 2f, MathF.Min(w, MathF.Min(h, d)) * 0.36f); }
        On(Mat.Leather, Rgb(206, 170, 116, 0.6f)); Loft(s, 14, 2, Vector3.UnitX, 0f, 0.155f, -0.004f, 0.05f, 0.026f, 0f, 0.1f, -0.004f, 0.043f, 0.02f, 0f, 0.05f, -0.006f, 0.047f, 0.02f, 0f, 0f, -0.006f, 0.047f, 0.016f, 0f, -0.024f, -0.006f, 0.044f, 0.006f);
        for (int i = 0; i < 4; i++) { float x = (i - 1.5f) * 0.0245f, l = i is 1 or 2 ? 0.004f : i == (left ? 0 : 3) ? -0.006f : 0f; Pad(s.At(x, -0.034f - l * 0.4f, 0.006f), 0.0232f, 0.04f + l, 0.03f, tint); Pad(s.At(x, -0.072f - l * 1.2f, 0.002f).Tip(-9f), 0.0226f, 0.036f + l * 0.5f, 0.028f, i % 2 == 0 ? tint : tint); Pad(s.At(x, -0.098f - l * 1.6f, -0.004f).Tip(-18f), 0.021f, 0.02f, 0.023f, Rgb(206, 170, 116, 0.6f)); }
        for (int k = 0; k < 3; k++) foreach (int q in new[] { -1, 1 }) Pad(s.At(q * 0.0252f, 0.002f + k * 0.0292f, 0.014f - 0.002f * k), 0.049f, 0.0278f, 0.03f, k == 1 ? trim : tint);
        Pad(s.At(0f, 0.0965f, 0.003f), 0.108f, 0.034f, 0.05f, tint); Pad(s.At(0f, 0.13f, 0.002f), 0.122f, 0.032f, 0.058f, trim); Pad(s.At(0f, 0.158f, 0.001f), 0.13f, 0.024f, 0.064f, tint);
        var thumb = s.At(e * 0.052f, 0.022f, 0f).Roll(-e * 32f); Pad(thumb.At(0f, -0.012f, 0.004f), 0.027f, 0.042f, 0.032f, tint); Pad(thumb.At(0f, -0.049f, 0.001f), 0.025f, 0.034f, 0.029f, trim); Pad(thumb.At(0f, -0.071f, -0.003f), 0.022f, 0.018f, 0.023f, Rgb(206, 170, 116, 0.6f));
        On(Mat.Paint, Ink); Egg(s, 0f, 0.168f, 0f, 0.052f, 0.0035f, 0.022f, 16, 6); m.Fineness = fine; m.Split = 1.4f;
    }

    /// <summary>A jersey on its hanger. Its middle at the shoulders.</summary>
    protected void Jersey(Spot s, Vector4 tint, Vector4 band, string crest, float open = 1f)
    {
        var front = V2(-0.09f, 0.03f, -0.045f, -0.02f, 0f, -0.035f, 0.045f, -0.02f, 0.09f, 0.03f, 0.2f, 0f, 0.29f, -0.1f, 0.35f, -0.38f, 0.27f, -0.4f, 0.235f, -0.2f, 0.225f, -0.62f, 0f, -0.645f, -0.225f, -0.62f, -0.235f, -0.2f, -0.27f, -0.4f, -0.35f, -0.38f, -0.29f, -0.1f, -0.2f, 0f); m.Split = 0f;
        float Fold(float x, float y) => 0.035f * open * MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow(x / 0.36f, 2f))) + 0.007f * MathF.Sin(x * 42f + y * 3f) * MathF.Min(1f, MathF.Max(0f, -y) * 3f); var o = Outline.Of(front);
        // In bands of colour from top to bottom, cut to the outline by rows
        // Each row ends where the outline bends or a stripe begins: so its edges are straight between
        int across = m.Sides(14, 5); float step = 0.675f / m.Sides(24, 9); var marks = front.Select(p => p.Y).Concat([-0.6f, -0.545f, -0.52f, -0.495f, -0.36f, -0.3f]).Distinct().OrderBy(y => y).ToArray(); var lines = new List<float>(); for (int i = 0; i + 1 < marks.Length; i++) { int n = Math.Max(1, (int)MathF.Round((marks[i + 1] - marks[i]) / step)); for (int k = 0; k < n; k++) lines.Add(marks[i] + (marks[i + 1] - marks[i]) * k / n); } lines.Add(marks[^1]);
        foreach (int e in new[] { 1, -1 }) for (int j = 0; j + 1 < lines.Count; j++)
        {
            float y0 = lines[j], y1 = lines[j + 1], mid = (y0 + y1) / 2f; bool stripe = mid is > -0.6f and < -0.545f or > -0.52f and < -0.495f; var low = Spans(front, y0 + 1e-4f); var up = Spans(front, y1 - 1e-4f); if (low.Count != up.Count) continue;
            for (int k = 0; k < low.Count; k++)
            {
                var (a0, b0) = low[k]; var (a1, b1) = up[k]; bool sleeve = MathF.Abs((a0 + b0) / 2f) > 0.2f; On(Mat.Velvet, stripe || sleeve && mid is > -0.36f and < -0.3f ? band : tint); int n = Math.Max(1, (int)(across * MathF.Max(b0 - a0, b1 - a1) / 0.5f));
                Model.Corner C(float x, float y) { float z = Fold(x, y), dx = (Fold(x + 0.01f, y) - Fold(x - 0.01f, y)) / 0.02f; return new(s.P(x, y, e * z), s.D(-dx, 0.12f, 1f * e), new(x * 3f, y * 3f)); }
                for (int i = 0; i < n; i++) { float t = i / (float)n, u = (i + 1) / (float)n; m.Quad(C(a0 + (b0 - a0) * t, y0), C(a0 + (b0 - a0) * u, y0), C(a1 + (b1 - a1) * u, y1), C(a1 + (b1 - a1) * t, y1), s.Z * e); }
            }
        }
        On(Mat.Brass, Chrome); Bent(s, 0.0025f, 5, false, 4, 0f, 0.03f, 0f, 0f, 0.075f, 0f, 0.022f, 0.1f, 0f, 0f, 0.125f, 0f, -0.018f, 0.105f, 0f); On(Mat.Walnut, Walnut); Bent(s, 0.007f, 6, true, 3, -0.19f, -0.01f, 0f, -0.08f, 0.025f, 0f, 0f, 0.032f, 0f, 0.08f, 0.025f, 0f, 0.19f, -0.01f, 0f);
        if (crest != null)
        {
            var uv = art.Print(crest); On(art.Sheet(crest)); var mid = new Vector2(uv.X + uv.Z, uv.Y + uv.W) / 2f; var wide = new Vector2(uv.Z - uv.X, uv.W - uv.Y) * 0.475f; const float r = 0.112f; int round = m.Sides(28, 14);
            Model.Corner C(float a, float k) { float x = MathF.Sin(a) * r * k, y = -0.235f + MathF.Cos(a) * r * k; return new(s.P(x, y, Fold(x, y) + 0.0035f), s.D(0f, 0.12f, 1f), mid + new Vector2(MathF.Sin(a) * wide.X, MathF.Cos(a) * wide.Y) * k); }
            for (int ring = 0; ring < 3; ring++) for (int i = 0; i < round; i++) { float a = MathF.Tau * i / round, b = MathF.Tau * (i + 1) / round, k0 = ring / 3f, k1 = (ring + 1) / 3f; if (ring == 0) m.Three(C(a, 0f), C(a, k1), C(b, k1), s.Z); else m.Quad(C(a, k0), C(b, k0), C(b, k1), C(a, k1), s.Z); }
        } m.Split = 1.4f;
    }
    static List<(float, float)> Spans(Vector2[] line, float y)
    {
        var cuts = new List<float>(); for (int i = 0, j = line.Length - 1; i < line.Length; j = i++) { Vector2 a = line[j], b = line[i]; if (a.Y > y == b.Y > y) continue; cuts.Add(a.X + (b.X - a.X) * (y - a.Y) / (b.Y - a.Y)); } cuts.Sort(); var made = new List<(float, float)>(); for (int i = 0; i + 1 < cuts.Count; i += 2) made.Add((cuts[i], cuts[i + 1])); return made;
    }

    protected void Puck(Spot s, float r = 0.038f, int sides = 22) { float h = r * 0.66f; On(Mat.Paint, Rgb(20, 20, 22, 0.75f)); Turned(s, 0f, 0f, 0f, sides, 0f, 0f, r * 0.96f, 0f, r, h * 0.06f, r, h * 0.94f, r * 0.96f, h, 0f, h); }
    /// <summary>A box with a label on its end, its lid a little wider.</summary>
    protected void Carton(Spot s, float w, float h, float d, Vector4 tint, Vector4 lid, string label, float lit = 0f) { On(Mat.Paint, tint); Box(s, -w / 2f, 0f, -d / 2f, w / 2f, h * 0.97f, d / 2f, 0.002f); On(Mat.Paint, lid); Box(s, -w / 2f - 0.003f, h * 0.72f, -d / 2f - 0.003f, w / 2f + 0.003f, h, d / 2f + 0.003f, 0.002f); if (label != null) Print(s, label, 0f, h * 0.36f, d / 2f + 0.0012f, MathF.Min(h * 0.62f, w * 0.8f / art.PrintAspect(label)), lit); }

    // ---- on walls ----

    /// <summary>A print behind glass in a frame.</summary>
    protected void Framed(Spot s, string name, float h, Vector4 frame, float mat = 0.03f, float lit = 0f)
    {
        float w = h * art.PrintAspect(name), f = 0.022f, W = w / 2f + mat, H = h / 2f + mat; On(Mat.Paint, Paper); Box(s, -W, -H, 0.002f, W, H, 0.008f); Print(s, name, 0f, 0f, 0.0095f, h, lit); On(Mat.Walnut, frame); foreach (int e in new[] { -1, 1 }) { Box(s, e * W, -H - f, 0f, e * (W + f), H + f, 0.024f, 0.004f); Box(s, -W, e * H, 0f, W, e * (H + f), 0.024f, 0.004f); } On(Mat.Glass); m.Split = 0f; m.Picture(s.P(-W, -H, 0.014f), s.X * (2f * W * s.S), s.Y * (2f * H * s.S), Vector4.Zero); m.Split = 1.4f;
    }
    protected void Clock(Spot s, float r, Vector4 rim, Vector4? neon = null, float hour = 8.12f)
    {
        On(Mat.Brass, rim); Faced(s, 0f, 0f, 0f, 32, r * 1.06f, 0f, r * 1.08f, 0.012f, r * 1.05f, 0.045f, r * 0.98f, 0.05f, r * 0.965f, 0.03f); var uv = art.Print("clock"); On(art.Sheet("clock"), new(0.85f, 0.85f, 0.85f, 0f)); m.Split = 0f; for (int i = 0; i < 24; i++) { float a = MathF.Tau * i / 24f, b = MathF.Tau * (i + 1) / 24f; Model.Corner C(float t, float k) => new(s.P(MathF.Sin(t) * r * k, MathF.Cos(t) * r * k, 0.029f), s.Z, new((uv.X + uv.Z) / 2f + MathF.Sin(t) * k * (uv.Z - uv.X) / 2f, (uv.Y + uv.W) / 2f + MathF.Cos(t) * k * (uv.W - uv.Y) / 2f)); m.Three(C(a, 0f), C(a, 0.98f), C(b, 0.98f), s.Z); }
        On(Mat.Paint, Ink); void Hand(float a, float l, float w, float z) { var d = s.D(MathF.Sin(a), MathF.Cos(a), 0f); m.Beam(s.P(0f, 0f, z) - d * r * 0.12f * s.S, s.P(0f, 0f, z) + d * r * l * s.S, w * r * s.S, 0.003f * s.S); } Hand(hour / 12f * MathF.Tau, 0.5f, 0.06f, 0.034f); Hand(hour % 1f * MathF.Tau, 0.78f, 0.045f, 0.038f); On(Mat.Paint, Rgb(200, 24, 30)); Hand(2.2f, 0.8f, 0.015f, 0.041f); Faced(s, 0f, 0f, 0.03f, 10, r * 0.05f, 0f, r * 0.05f, 0.014f, 0f, 0.015f); On(Mat.Glass); Faced(s, 0f, 0f, 0.044f, 24, r, 0f, 0f, 0.004f); m.Split = 1.4f;
        if (neon is { } tone) Tube(Enumerable.Range(0, 28).Select(i => { float a = MathF.Tau * i / 28f; return s.P(MathF.Cos(a) * r * 1.2f, MathF.Sin(a) * r * 1.2f, 0.04f); }).ToArray(), tone, 2.2f, 0.012f, 6f, Shine.Steady, 0f, true, 0.14f, s.Z);
    }

    // ---- plants ----

    protected void Pot(Spot s, float r, float h, Vector4 tint) { On(Mat.Pile, tint); Turned(s, 0f, 0f, 0f, 18, 0f, 0f, r * 0.7f, 0f, r * 0.72f, 0.004f, r * 0.92f, h * 0.78f, r, h * 0.79f, r * 1.02f, h, r * 0.92f, h, r * 0.9f, h * 0.88f, 0f, h * 0.88f); }
    /// <summary>One leaf, bent, both sides.</summary>
    protected void Blade(Vector3 from, Vector3 to, Vector3 up, float wide, Vector4 tint, float hang = 0.2f, int rows = 5)
    {
        var d = to - from; float l = d.Length(); var side = Vector3.Normalize(Vector3.Cross(d, up)); On(Mat.Paint, tint); float split = m.Split; m.Split = 0f; int wideways = m.Fineness < 0.75f ? 1 : 2; rows = m.Sides(rows, 2); m.BothSides(() => m.Sheet(wideways, rows, (u, v) => { float w = MathF.Sin(MathF.PI * MathF.Pow(v, 0.75f)) * wide / 2f + 0.0006f, a = (u - 0.5f) * 2f; return from + d * v + up * (l * hang * 4f * v * (1f - v) + MathF.Abs(a) * w * 0.45f) + side * (a * w); }, new(1, 1), false, up)); m.Split = split;
    }
    /// <summary>A plant with broad leaves in a pot: about h high.</summary>
    protected void Leafy(Spot s, float h, int leaves, int seed, Vector4? tint = null, Vector4? pot = null)
    {
        float r = h * 0.2f; Pot(s, r, h * 0.3f, pot ?? Rgb(186, 96, 60, 0.4f)); for (int i = 0; i < leaves; i++) { float a = i * 2.4f + seed, k = 0.35f + 0.65f * Model.Random(seed + i, 61), up = h * (0.45f + 0.5f * Model.Random(seed + i, 62)); var stem = s.P(MathF.Cos(a) * r * 0.25f, h * 0.27f, MathF.Sin(a) * r * 0.25f); var foot = s.P(MathF.Cos(a) * h * 0.18f * k, up * 0.75f, MathF.Sin(a) * h * 0.18f * k); var tip = s.P(MathF.Cos(a) * h * (0.18f * k + 0.26f), up, MathF.Sin(a) * h * (0.18f * k + 0.26f)); var tone = tint ?? Leaf; On(Mat.Paint, Model.Dim(tone, 0.8f)); m.Rod(stem, foot, h * 0.008f * s.S, 4); Blade(foot, tip, s.Y, h * 0.13f * s.S, Model.Dim(tone, 0.8f + 0.5f * Model.Random(seed + i, 63)), 0.16f); }
    }
    /// <summary>A flower: a stem and a head of petals.</summary>
    protected void Flower(Vector3 foot, Vector3 head, float r, Vector4 petals, Vector4 heart, int count = 9, float cup = 0.35f)
    {
        var d = Vector3.Normalize(head - foot + Vector3.UnitY * 0.05f); On(Mat.Paint, Leaf); m.Rod(foot, head, r * 0.07f, 4); var (_, u, v) = Model.Axes(d); float split = m.Split; m.Split = 0f;
        if (m.Fineness < 0.75f)
        {
            // From afar: every petal one piece, seen from both sides
            for (int ring = 0; ring < 2; ring++) m.BothSides(() => { for (int i = 0; i < count; i++) { float a = MathF.Tau * (i + ring * 0.5f) / count, half = MathF.PI / count * 0.8f; Vector3 O(float t) => u * MathF.Cos(t) + v * MathF.Sin(t); float far = r * (1f - 0.3f * ring), up = r * (cup + 0.35f * ring); Vector3 tip = head + O(a) * far + d * up, left = head + O(a - half) * (far * 0.62f) + d * (up * 0.45f), right = head + O(a + half) * (far * 0.62f) + d * (up * 0.45f); var n = Vector3.Normalize(d - O(a) * cup); On(Mat.Paint, Model.Dim(petals, ring == 0 ? 0.9f : 1.05f)); m.Three(new(head, d, default), new(left, n, default), new(tip, n, default), n); m.Three(new(head, d, default), new(tip, n, default), new(right, n, default), n); } });
            On(Mat.Pile, heart); m.Lathe(head, d, [new(r * 0.24f, 0f), new(r * 0.2f, r * 0.16f), new(0f, r * 0.22f)], 8); m.Split = split; return;
        }
        for (int ring = 0; ring < 2; ring++) for (int i = 0; i < count; i++) { float a = MathF.Tau * (i + ring * 0.5f) / count; var o = u * MathF.Cos(a) + v * MathF.Sin(a); var tip = head + o * (r * (1f - 0.3f * ring)) + d * (r * (cup + 0.35f * ring)); Blade(head + o * r * 0.1f, tip, Vector3.Normalize(d - o * cup), r * 3.4f / count * 1.5f, Model.Dim(petals, ring == 0 ? 0.9f : 1.05f), 0.1f, 3); } On(Mat.Pile, heart); m.Lathe(head, d, [new(r * 0.24f, 0f), new(r * 0.2f, r * 0.16f), new(0f, r * 0.22f)], 8); m.Split = split;
    }
}

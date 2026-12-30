using System.Numerics;
using WebsiteMOTD;

/// <summary>What the three zones share: colours, signs, lamps, doors, things that stand around.</summary>
abstract partial class Builder
{
    protected readonly Model m;
    protected readonly List<Lamp> lamps;
    protected readonly Art art;
    protected readonly Zone zone;

    protected const float D = CinemaPlan.Deck;
    protected static readonly Vector3 X = Vector3.UnitX, Y = Vector3.UnitY, Z = Vector3.UnitZ;

    protected Builder(Model model, List<Lamp> lamps, Art art, Zone zone) { m = model; this.lamps = lamps; this.art = art; this.zone = zone; }

    // ---- colours ----

    protected static Vector4 Rgb(int r, int g, int b, float gloss = 1f) => Model.Rgb(r, g, b, gloss);
    protected static readonly Vector4 Gold = Rgb(238, 190, 100), OldGold = Rgb(205, 156, 82, 0.8f), Steel = Rgb(190, 194, 200), Iron = Rgb(34, 36, 38, 0.9f);
    protected static readonly Vector4 Cream = Rgb(232, 212, 176), Burgundy = Rgb(96, 14, 26), Wine = Rgb(58, 8, 18), Teal = Rgb(16, 84, 86), Walnut = Rgb(98, 56, 32), DarkWalnut = Rgb(62, 34, 20), Red = Rgb(150, 18, 30);
    protected static readonly Vector4 WarmGlow = Rgb(255, 198, 118), Bulbs = Rgb(255, 206, 130), White = Rgb(255, 244, 224), NeonRed = Rgb(255, 44, 38), NeonPink = Rgb(255, 70, 150), NeonTeal = Rgb(40, 236, 220), NeonBlue = Rgb(60, 130, 255), NeonGold = Rgb(255, 176, 60), NeonGreen = Rgb(70, 255, 120);
    /// <summary>A colour as light, so strong.</summary>
    protected static Vector3 L(Vector4 c, float strength) => new Vector3(c.X, c.Y, c.Z) * strength;

    /// <summary>To the right for somebody who looks at a wall that faces n.</summary>
    protected static Vector3 Right(Vector3 n) => Vector3.Normalize(Vector3.Cross(n, Y));

    protected void On(Mat mat, Vector4 tint) { m.Mat = mat; m.Tint = tint; m.Chart = null; m.OwnUv = null; }
    protected void On(Mat mat) => On(mat, Vector4.One);

    // ---- pictures and signs ----

    /// <summary>A print, h high, in the middle of its place. lit: with a lamp behind it, so bright.</summary>
    protected void Print(string name, Vector3 centre, Vector3 right, Vector3 up, float h, float lit = 0f, float w = 0f)
    {
        if (w <= 0f) w = h * art.PrintAspect(name);
        Print(art.Sheet(name), art.Print(name), centre, right, up, w, h, lit);
    }

    protected void Print(Mat sheet, Vector4 uv, Vector3 centre, Vector3 right, Vector3 up, float w, float h, float lit = 0f)
    {
        var (mat, tint, chart, own) = (m.Mat, m.Tint, m.Chart, m.OwnUv);
        On(sheet, lit > 0f ? new Vector4(lit, lit, lit, 0f) : new Vector4(1f, 1f, 1f, 1f));
        m.Picture(centre - right * (w / 2f) - up * (h / 2f), right * w, up * h, uv);
        (m.Mat, m.Tint, m.Chart, m.OwnUv) = (mat, tint, chart, own);
    }

    /// <summary>A print on card, with a plain back.</summary>
    protected void Card(string name, Vector3 centre, Vector3 right, Vector3 up, float h, float lit, Vector4 back)
    {
        float w = h * art.PrintAspect(name), split = m.Split; Print(name, centre, right, up, h, lit); var n = Vector3.Normalize(Vector3.Cross(up, right)); var a = centre - right * (w / 2f) - up * (h / 2f);
        On(Mat.Paint, back); m.Split = 0f; m.Flat(a, a + right * w, a + right * w + up * h, a + up * h, -n); m.Split = split;
    }

    static float Outer(Vector4 uv) { float px = (uv.W - uv.Y) * Letters.High; return px / (px - 2f * Letters.Reach); }

    protected float SignWidth(string name, float h) => h * Outer(art.Sign(name)) * art.SignAspect(name);

    void Sign(string name, Vector3 centre, Vector3 right, Vector3 up, float h)
    {
        var uv = art.Sign(name); h *= Outer(uv); float w = h * art.SignAspect(name), split = m.Split; m.Split = 0f;
        m.Picture(centre - right * (w / 2f) - up * (h / 2f), right * w, up * h, uv); m.Split = split;
    }

    /// <summary>Painted or cut out letters, h high.</summary>
    protected void Painted(string name, Vector3 centre, Vector3 right, Vector3 up, float h, Vector4 color, float fat = 0.5f)
    {
        var (mat, tint, chart, own) = (m.Mat, m.Tint, m.Chart, m.OwnUv);
        On(Mat.Letters, new Vector4(color.X, color.Y, color.Z, fat)); Sign(name, centre, right, up, h);
        (m.Mat, m.Tint, m.Chart, m.OwnUv) = (mat, tint, chart, own);
    }

    /// <summary>Letters of neon. They light what is around them if "power" says how much.</summary>
    protected void Neon(string name, Vector3 centre, Vector3 right, Vector3 up, float h, Vector4 color, float power = 0f, Shine shine = Shine.Steady, float phase = 0f)
    {
        var (mat, tint, chart, own) = (m.Mat, m.Tint, m.Chart, m.OwnUv);
        On(Mat.Neon, Model.Kind(color, shine)); Sign(name, centre, right, up, h);
        (m.Mat, m.Tint, m.Chart, m.OwnUv) = (mat, tint, chart, own);
        float w = SignWidth(name, h); var n = Vector3.Normalize(Vector3.Cross(up, right)); int count = Math.Max(1, (int)MathF.Round(w / (h * 1.5f)));
        for (int i = 0; i < count; i++) m.Halo(centre + right * ((i + 0.5f) / count - 0.5f) * w * 0.9f + n * 0.03f, h * 1.6f, color, 0.22f, shine, phase, n);
        if (power > 0f) lamps.Add(Lamp.Panel(zone, centre + n * 0.12f, right * (w * 0.46f), Vector3.Cross(n, right) * (h * 0.3f), L(color, power)));
    }

    /// <summary>A glass tube that shines.</summary>
    protected void Tube(IReadOnlyList<Vector3> path, Vector4 color, float strength = 2.2f, float radius = 0.022f, float power = 0f, Shine shine = Shine.Steady, float phase = 0f, bool closed = false, float halo = 0.2f, Vector3 facing = default)
    {
        var (mat, tint, chart, own, split) = (m.Mat, m.Tint, m.Chart, m.OwnUv, m.Split);
        m.Shining(color, strength, shine, phase); m.Split = 0f; m.Tube(path, radius, 6, closed, !closed);
        (m.Mat, m.Tint, m.Chart, m.OwnUv, m.Split) = (mat, tint, chart, own, split);
        for (int i = 0; i + 1 < path.Count + (closed ? 1 : 0); i++)
        {
            Vector3 a = path[i], b = path[(i + 1) % path.Count]; float length = (b - a).Length();
            if (halo > 0f) { int n = Math.Max(1, (int)MathF.Round(length / (halo * 1.3f))); if (length > halo * 0.5f || i % 3 == 0) for (int k = 0; k < n; k++) m.Halo(Vector3.Lerp(a, b, (k + 0.5f) / n) + facing * radius, halo, color, 0.2f, shine, phase, facing); }
            if (power > 0f && length > 0.15f) { int n = Math.Max(1, (int)MathF.Ceiling(length / 2f)); for (int k = 0; k < n; k++) lamps.Add(Lamp.Tube(zone, Vector3.Lerp(a, b, k / (float)n) + facing * 0.06f, Vector3.Lerp(a, b, (k + 1f) / n) + facing * 0.06f, radius, L(color, power))); }
        }
    }

    /// <summary>A row of bulbs that run after each other.</summary>
    protected void Row(Vector3 from, Vector3 to, Vector3 facing, float spacing, float radius, Shine shine = Shine.Chase, float every = 4f, float strength = 2.6f, float halo = 0.16f, Vector4? color = null, bool ends = true, int first = 0)
    {
        int n = Math.Max(1, (int)MathF.Round((to - from).Length() / spacing));
        for (int i = ends ? 0 : 1; i <= (ends ? n : n - 1); i++) m.Bulb(Vector3.Lerp(from, to, i / (float)n), facing, radius, color ?? Bulbs, strength, shine, (i + first) / every % 1f, halo);
    }

    /// <summary>Upright letters in a box: the front shines, the sides are metal.</summary>
    protected void Raised(string text, string face, Vector3 centre, Vector3 right, Vector3 up, float h, float depth, Vector4 front, float strength, Vector4 sides, float spacing = 0f, Shine shine = Shine.Steady, float phase = 0f, float bulbs = 0f, Vector4 bulbColor = default, Vector4? back = null)
    {
        var outline = Outline.Text(text, face, spacing); var size = outline.Size;
        var origin = centre - right * ((outline.Min.X + size.X / 2f) * h) - up * ((outline.Min.Y + size.Y / 2f) * h); var n = Vector3.Normalize(Vector3.Cross(up, right));
        var (mat, tint, chart, own, split) = (m.Mat, m.Tint, m.Chart, m.OwnUv, m.Split); m.Split = 0f;
        m.Raise(outline, origin, right, up, h, depth, () => { if (strength > 0f) m.Shining(front, strength, shine, phase); else On(Mat.Paint, front); }, () => On(Mat.Brass, sides)); if (back is { } dark) { On(Mat.Paint, dark); m.Fill(outline, p => origin + right * (p.X * h) + up * (p.Y * h), -n, h); }
        (m.Mat, m.Tint, m.Chart, m.OwnUv, m.Split) = (mat, tint, chart, own, split);
        if (bulbs > 0f) { int i = 0; foreach (var p in outline.Bulbs(bulbs * 0.52f / h, bulbs / h)) m.Bulb(origin + right * (p.X * h) + up * (p.Y * h) + n * depth, n, bulbs * 0.2f, bulbColor, 2.8f, Shine.Twinkle, Model.Random(i++, 5), bulbs * 0.75f); }
    }

    // ---- lamps ----

    /// <summary>A ball of milk glass.</summary>
    protected void Globe(Vector3 at, float radius, Vector4 color, float seen, float power, float halo = 0f)
    {
        var (mat, tint, chart, own, split) = (m.Mat, m.Tint, m.Chart, m.OwnUv, m.Split);
        m.Shining(color, seen); m.Split = 0f; if (radius < 0.1f) m.Ball(at, radius, 16, 10); else m.Ball(at, radius, 36, 22);
        (m.Mat, m.Tint, m.Chart, m.OwnUv, m.Split) = (mat, tint, chart, own, split);
        m.Halo(at, halo > 0f ? halo : radius * 4.5f, color, 0.4f);
        if (power > 0f) lamps.Add(Lamp.Bulb(zone, at, radius, L(color, power)));
    }

    /// <summary>A wall lamp: fans of milk glass one before the other in a brass holder. Shines up along the wall, and a bit down.</summary>
    protected void Sconce(Vector3 at, Vector3 n, float h, float power, Vector4? tone = null, Shine shine = Shine.Steady)
    {
        var right = Right(n); var color = tone ?? WarmGlow; float w = h * 0.5f;
        On(Mat.Brass, Gold); m.Oriented(at + n * 0.02f, right, Y, n, new(w * 0.32f, h * 0.5f, 0.02f), 0.008f); m.Oriented(at + n * 0.06f - Y * h * 0.38f, right, Y, n, new(w * 0.24f, h * 0.05f, 0.06f), 0.01f); m.Ball(at + n * 0.07f - Y * h * 0.5f, 0.032f, 10, 6);
        m.Split = 0f;
        for (int k = 0; k < 3; k++)
        {
            float d = 0.055f + 0.035f * k, top = h * (0.62f - 0.13f * k), half = w * (0.62f - 0.12f * k), foot = h * -0.36f; m.Shining(color, 1.15f + 0.22f * k, shine);
            var points = new List<Vector2> { new(-half * 0.34f, foot) }; for (int i = 0; i <= 8; i++) { float a = MathF.PI * (1f - i / 8f); points.Add(new(MathF.Cos(a) * half, top - half * 0.75f + MathF.Sin(a) * half * 0.75f)); } points.Add(new(half * 0.34f, foot));
            m.Fill(Outline.Of(points.ToArray()), p => at + n * d + right * p.X + Y * p.Y, n);
            On(Mat.Brass, Gold); for (int i = 0; i + 1 < points.Count; i++) m.Beam(at + n * d + right * points[i].X + Y * points[i].Y, at + n * d + right * points[i + 1].X + Y * points[i + 1].Y, 0.008f, 0.012f);
        }
        m.Split = 1.4f; m.Halo(at + n * 0.16f + Y * h * 0.1f, h * 1.1f, color, 0.3f, shine, 0f, n);
        if (power > 0f) { lamps.Add(Lamp.Panel(zone, at + n * 0.17f + Y * h * 0.12f, right * (w * 0.4f), Vector3.Cross(n, right) * (h * 0.32f), L(color, power))); lamps.Add(Lamp.Disc(zone, at + n * 0.1f + Y * h * 0.64f, Y, 0.09f, L(color, power * 4f))); lamps.Add(Lamp.Disc(zone, at + n * 0.1f - Y * h * 0.44f, -Y, 0.07f, L(color, power * 2.2f))); }
    }

    // ---- posters ----

    /// <summary>A lit case for a film poster. h: of the poster. "over": what stands above it.</summary>
    protected void Poster(string film, Vector3 centre, Vector3 right, float h, string over = null, bool bulbs = false, float lit = 0.86f, Shine shine = Shine.Chase)
    {
        var n = Vector3.Normalize(Vector3.Cross(Y, right)); float w = h * art.PrintAspect(film), f = 0.085f, head = over != null ? h * 0.14f : 0f;
        Vector3 At(float x, float y, float d) => centre + right * x + Y * y + n * d;
        On(Mat.Paint, Rgb(12, 11, 12, 0.8f)); m.Oriented(At(0, head / 2f, 0.02f), right, Y, n, new(w / 2f + f - 0.003f, (h + head) / 2f + f - 0.003f, 0.02f));
        Print(film, At(0, 0, 0.05f), right, Y, h, lit);
        On(Mat.Brass, Gold); float b = 0.012f, hw = w / 2f + f / 2f, top = h / 2f + head + f / 2f, low = -h / 2f - f / 2f;
        m.Oriented(At(-hw, (top + low) / 2f, 0.06f), right, Y, n, new(f / 2f, (top - low) / 2f + f / 2f, 0.06f), b); m.Oriented(At(hw, (top + low) / 2f, 0.06f), right, Y, n, new(f / 2f, (top - low) / 2f + f / 2f, 0.06f), b);
        m.Oriented(At(0, top, 0.06f), right, Y, n, new(w / 2f, f / 2f, 0.06f), b); m.Oriented(At(0, low, 0.06f), right, Y, n, new(w / 2f, f / 2f, 0.06f), b);
        if (over != null) { m.Oriented(At(0, h / 2f + f * 0.25f, 0.06f), right, Y, n, new(w / 2f, f * 0.22f, 0.055f), 0.006f); m.Shining(White, 0.9f); m.Picture(At(-w / 2f, h / 2f + f * 0.45f, 0.055f), right * w, Y * (head - f * 0.45f), Vector4.Zero); float lh = MathF.Min(head * 0.42f, w * 0.80f / (SignWidth(over, 1f))); Painted(over, At(0, h / 2f + head / 2f + f * 0.2f, 0.06f), right, Y, lh, Rgb(120, 12, 20)); }
        On(Mat.Glass); m.Split = 0f; m.Picture(At(-w / 2f, -h / 2f, 0.085f), right * w, Y * h, Vector4.Zero); m.Split = 1.4f;
        if (bulbs)
        {
            float bw = w / 2f + f / 2f; Row(At(-bw, low, 0.12f), At(-bw, top, 0.12f), n, 0.17f, 0.024f, shine, 4f, 2.4f, 0.1f); Row(At(-bw, top, 0.12f), At(bw, top, 0.12f), n, 0.17f, 0.024f, shine, 4f, 2.4f, 0.1f, null, false); Row(At(bw, top, 0.12f), At(bw, low, 0.12f), n, 0.17f, 0.024f, shine, 4f, 2.4f, 0.1f); Row(At(bw, low, 0.12f), At(-bw, low, 0.12f), n, 0.17f, 0.024f, shine, 4f, 2.4f, 0.1f, null, false);
        }
        lamps.Add(Lamp.Panel(zone, At(0, 0, 0.14f), right * (w * 0.45f), Vector3.Cross(n, right) * (h * 0.45f), new Vector3(1f, 0.86f, 0.68f) * (bulbs ? 1.0f : 0.55f)));
    }

    // ---- walls and curtains ----

    /// <summary>Walnut below, silk above, a rail between them. From left to right as you look at it.</summary>
    protected void Panelling(string name, Vector3 from, Vector3 to, float top, Vector4 silk, params Vector4[] holes)
    {
        var r = Vector3.Normalize(to - from); var n = Vector3.Normalize(Vector3.Cross(Y, r)); float w = (to - from).Length(); const float rail = 1.25f; Vector3 At(float x, float y, float d) => from + r * x + Y * y + n * d;
        On(Mat.Walnut, Walnut); m.Panel(name + " foot", from, r * w, Y * rail, 14f, holes.Where(h => h.W > h.Y).Select(h => h with { W = MathF.Min(h.W, rail) }).ToArray()); On(Mat.Damask, silk); m.Panel(name + " silk", from + Y * rail, r * w, Y * (top - D - rail), 14f, holes.Where(h => h.W > rail).Select(h => new Vector4(h.X, MathF.Max(0f, h.Y - rail), h.Z, h.W - rail)).ToArray());
        // Pieces between the holes get skirting, rail and raised fields, and the fields stay clear of the frames around the holes. A hole without height is where a post stands
        const float frame = 0.25f;
        var cuts = new List<(float, float)>(); float x = 0f; foreach (var h in holes.Where(h => h.Y < 0.2f).OrderBy(h => h.X)) { cuts.Add((x, h.X)); x = h.Z; } cuts.Add((x, w));
        foreach (var (a, b) in cuts)
        {
            if (b - a < 0.12f) continue; void Bar(Mat mat, Vector4 tint, float y0, float y1, float d) { On(mat, tint); m.Oriented(At((a + b) / 2f, (y0 + y1) / 2f, d / 2f), r, Y, n, new((b - a) / 2f, (y1 - y0) / 2f, d / 2f), MathF.Min(0.01f, d * 0.3f), Model.Side.All & ~Model.Side.Back); }
            Bar(Mat.Noir, Vector4.One, 0f, 0.16f, 0.035f); Bar(Mat.Walnut, DarkWalnut, rail - 0.06f, rail + 0.03f, 0.05f); Bar(Mat.Brass, Gold, rail + 0.03f, rail + 0.055f, 0.03f); float a1 = holes.Any(h => h.Z == a && h.W > h.Y) ? a + frame : a, b1 = holes.Any(h => h.X == b && h.W > h.Y) ? b - frame : b; int fields = Math.Max(1, (int)MathF.Round((b1 - a1) / 1.15f)); float fw = (b1 - a1) / fields;
            for (int i = 0; i < fields; i++) { float c = a1 + (i + 0.5f) * fw; if (fw < 0.35f) continue; On(Mat.Walnut, Rgb(112, 64, 36)); m.Oriented(At(c, 0.68f, 0.012f), r, Y, n, new(fw / 2f - 0.13f, 0.38f, 0.012f), 0.012f, Model.Side.All & ~Model.Side.Back); On(Mat.Brass, OldGold); foreach (var (dx, dy, hx, hy) in new[] { (0f, 0.42f, fw / 2f - 0.09f, 0.006f), (0f, -0.42f, fw / 2f - 0.09f, 0.006f), (fw / 2f - 0.09f, 0f, 0.006f, 0.42f), (-fw / 2f + 0.09f, 0f, 0.006f, 0.42f) }) m.Oriented(At(c + dx, 0.68f + dy, 0.006f), r, Y, n, new(hx, hy, 0.006f), 0f, Model.Side.All & ~Model.Side.Back); }
        }
        On(Mat.Brass, Gold); m.Moulding([from + Y * (top - D), to + Y * (top - D)], false, Y, _ => n, CrownLine);
    }

    /// <summary>The gilded crown under a ceiling: how far out, how far below its top.</summary>
    protected static readonly Vector2[] CrownLine = [new(0f, -0.30f), new(0.03f, -0.29f), new(0.035f, -0.24f), new(0.06f, -0.23f), new(0.07f, -0.14f), new(0.13f, -0.08f), new(0.14f, 0f)];

    /// <summary>Velvet tied back to both sides of a way through, d to each side and h high, under a pelmet. n: the side it is seen from.</summary>
    protected void Mouth(Vector3 foot, Vector3 n, float d, float h, Vector4 color)
    {
        float drop = h * 0.14f, wide = d / 1.7f; foreach (int e in new[] { -1, 1 })
        {
            // Falls from the top, is caught at the side, opens again below
            Vector3 P(float u, float v)
            {
                float y = h * v, open = v > 0.42f ? 0.12f + 0.62f * MathF.Pow((v - 0.42f) / 0.58f, 0.8f) : 0.12f + 0.16f * MathF.Pow((0.42f - v) / 0.42f, 0.7f); float x = d - (d * open) * u, fold = MathF.Sin(u * MathF.Tau * 5f + v * 1.4f) * (0.05f + 0.05f * (1f - open)); return foot + new Vector3(e * x, y, fold);
            }
            On(Mat.Velvet, color); m.Split = 0f; m.BothSides(() => m.Sheet(40, 12, P, new(3f, 7f), false, n)); On(Mat.Brass, Gold); m.Tube(Enumerable.Range(0, 9).Select(i => { float a = MathF.PI * i / 8f; return foot + new Vector3(e * (d - 0.24f * wide * MathF.Sin(a)), h * 0.42f + 0.05f * MathF.Cos(a * 2f), 0.13f * MathF.Cos(a)); }).ToArray(), 0.022f, 7); m.Split = 1.4f;
        }
        On(Mat.Velvet, color); m.Split = 0f; foreach (int e in new[] { -1, 1 }) m.BothSides(() => m.Sheet(60, 3, (u, v) => foot + new Vector3((u * 2f - 1f) * d, h - drop + drop * v - drop * 0.214f * (1f - v) * MathF.Abs(MathF.Sin(u * MathF.PI * 5f)), e * (0.12f + 0.025f * MathF.Sin(u * MathF.Tau * 20f))), new(9f, 1.2f), false, Z * e)); On(Mat.Brass, Gold); foreach (int e in new[] { -1, 1 }) m.BothSides(() => m.Sheet(60, 1, (u, v) => foot + new Vector3((u * 2f - 1f) * d, h - drop * 1.12f + drop * 0.143f * v - drop * 0.214f * MathF.Abs(MathF.Sin(u * MathF.PI * 5f)), e * (0.122f + 0.025f * MathF.Sin(u * MathF.Tau * 20f))), new(20f, 0.3f), false, Z * e)); m.Split = 1.4f;
    }

    // ---- things that stand around ----

    protected void RopePost(Vector3 at)
    {
        On(Mat.Brass, Gold); m.Lathe(at, Y, [new(0f, 0f), new(0.17f, 0f), new(0.17f, 0.02f), new(0.15f, 0.045f), new(0.05f, 0.075f), new(0.026f, 0.10f), new(0.024f, 0.86f), new(0.036f, 0.88f), new(0.036f, 0.95f), new(0.022f, 0.965f), new(0.022f, 0.98f), new(0.045f, 1.0f), new(0.05f, 1.035f), new(0.035f, 1.07f), new(0f, 1.08f)], 14);
    }

    protected void Rope(Vector3 from, Vector3 to, Vector4 color)
    {
        var path = new List<Vector3>(); for (int i = 0; i <= 10; i++) { float t = i / 10f; path.Add(Vector3.Lerp(from, to, t) - Y * (0.30f * 4f * t * (1f - t) - 0.92f)); }
        On(Mat.Velvet, color); m.Tube(path, 0.026f, 8); On(Mat.Brass, Gold); m.Rod(path[0], Vector3.Lerp(path[0], path[1], 0.55f), 0.03f, 8, true); m.Rod(path[^1], Vector3.Lerp(path[^1], path[^2], 0.55f), 0.03f, 8, true);
    }

    /// <summary>A trough of black stone with a clipped bush in it.</summary>
    protected void Planter(Vector3 at, float size, float ball)
    {
        On(Mat.Noir); m.Box(at - new Vector3(size / 2f, 0f, size / 2f), at + new Vector3(size / 2f, size * 1.02f, size / 2f), 0.02f);
        On(Mat.Brass, Gold); foreach (float y in new[] { 0.06f, size * 0.94f }) m.Box(at + new Vector3(-size / 2f - 0.012f, y, -size / 2f - 0.012f), at + new Vector3(size / 2f + 0.012f, y + 0.05f, size / 2f + 0.012f), 0.008f);
        On(Mat.Walnut, DarkWalnut); m.Rod(at + Y * size, at + Y * (size + 0.4f), 0.03f, 7);
        Bush(at + Y * (size + 0.28f + ball), ball, Rgb(38, 74, 34)); Bush(at + Y * (size + 0.28f + ball * 2.35f), ball * 0.62f, Rgb(40, 78, 36));
    }

    protected void Bush(Vector3 at, float r, Vector4 color)
    {
        // Clipped to a ball: leaves all over a dark inside
        float split = m.Split; m.Split = 0f; int seed = (int)(at.X * 13f + at.Y * 7f + at.Z * 3f), count = (int)(6600f * r * r); On(Mat.Pile, Model.Dim(color, 0.4f)); m.Ball(at, r * 0.94f, 18, 12);
        for (int i = 0; i < count; i++)
        {
            float R(int k) => Model.Random(i * 7 + seed, 300 + k); float y = 1f - 2f * (i + 0.5f) / count, q = MathF.Sqrt(MathF.Max(0f, 1f - y * y)), a = i * 2.39996f, turn = R(0) * MathF.Tau, size = 0.056f * (0.75f + 0.5f * R(1)), lift = 0.15f + 0.75f * R(2);
            var d = new Vector3(MathF.Cos(a) * q, y, MathF.Sin(a) * q); var side = Vector3.Normalize(Vector3.Cross(d, MathF.Abs(d.Y) < 0.9f ? Y : X)); var along = side * MathF.Cos(turn) + Vector3.Cross(side, d) * MathF.Sin(turn); var wide = Vector3.Cross(d, along) * (size * 0.4f);
            var foot = at + d * (r * (0.93f + 0.05f * R(3))); var tip = foot + along * size + d * (size * lift); var mid = foot + along * (size * 0.45f) + d * (size * lift * 0.62f); var n = Vector3.Normalize(d * 1.4f - along * (lift * 0.7f)); var tint = Model.Dim(color, 0.7f + 1.1f * R(4)); tint.W = 0.95f; On(Mat.Leather, tint);
            m.Quad(new(foot, n, default), new(mid + wide, n, new(0.05f, 0.03f)), new(tip, n, new(0f, 0.07f)), new(mid - wide, n, new(-0.05f, 0.03f)), d);
        }
        m.Split = split;
    }

    /// <summary>One leaf of a glass door in a brass frame. From its hinge, "to" says where its other side is when shut.</summary>
    protected void GlassLeaf(string name, Vector3 hinge, Vector3 to, float h, Vector3 n)
    {
        m.Own = name; m.Pivots[name] = hinge; m.LetsLightBy = true; float w = to.Length() - 0.012f, s = 0.085f, t = 0.026f; var r = Vector3.Normalize(to); Vector3 At(float x, float y, float d) => hinge + r * x + Y * y + n * d;
        On(Mat.Brass, Gold); void Bar(float x0, float x1, float y0, float y1) => m.Oriented(At((x0 + x1) / 2f, (y0 + y1) / 2f, 0f), r, Y, Vector3.Cross(r, Y), new((x1 - x0) / 2f, (y1 - y0) / 2f, t), 0.008f);
        Bar(0.006f, s, 0.012f, h); Bar(w - s, w, 0.012f, h); Bar(s, w - s, h - 0.1f, h); Bar(s, w - s, 0.012f, 0.30f); Bar(s, w - s, h * 0.80f, h * 0.80f + 0.05f);
        // Rays in the pane at the top, and round pulls that make a puck when both leaves are shut
        for (int i = 0; i <= 6; i++) { float x = w - s, y = h * 0.80f + 0.05f, a = MathF.PI / 2f + MathF.PI / 2f * i / 6f, l = MathF.Min((w - 2f * s) / MathF.Max(0.01f, -MathF.Cos(a)), (h - 0.1f - y) / MathF.Max(0.01f, MathF.Sin(a))); if (i is 0 or 6) continue; m.Beam(At(x, y, 0f), At(x + MathF.Cos(a) * l, y + MathF.Sin(a) * l, 0f), 0.014f, 0.014f, 0f, false); }
        foreach (int side in new[] { 1, -1 })
        {
            float d = side * (t + 0.05f), pr = 0.21f; var half = new List<Vector2>(); for (int i = 0; i <= 12; i++) { float a = MathF.PI / 2f + MathF.PI * i / 12f; half.Add(new(MathF.Cos(a) * pr, MathF.Sin(a) * pr)); }
            On(Mat.Paint, Rgb(14, 14, 16, 1.3f)); m.BothSides(() => m.Fill(Outline.Of(half.ToArray()), p => At(w - 0.012f + p.X, 1.18f + p.Y, d), n * side)); On(Mat.Brass, Gold); m.Tube(half.Select(p => At(w - 0.012f + p.X, 1.18f + p.Y, d)).ToArray(), 0.015f, 7, false, true);
            m.Rod(At(w - 0.012f - pr * 0.5f, 1.18f + pr * 0.6f, 0f), At(w - 0.012f - pr * 0.5f, 1.18f + pr * 0.6f, d), 0.012f, 6); m.Rod(At(w - 0.012f - pr * 0.5f, 1.18f - pr * 0.6f, 0f), At(w - 0.012f - pr * 0.5f, 1.18f - pr * 0.6f, d), 0.012f, 6);
        }
        On(Mat.Glass); m.Split = 0f; m.Picture(At(s, 0.30f, 0f), r * (w - 2f * s), Y * (h - 0.4f), Vector4.Zero); m.Split = 1.4f; m.Own = null; m.LetsLightBy = false;
    }

    /// <summary>Convex, flat: cut to a rectangle (along x and z) and laid down.</summary>
    protected void Tile(IEnumerable<Vector2> corners, Vector4 box, float y, Vector3 normal)
    {
        var p = corners.ToList();
        List<Vector2> Cut(List<Vector2> from, Func<Vector2, float> side)
        {
            var made = new List<Vector2>(); for (int i = 0; i < from.Count; i++) { Vector2 a = from[i], b = from[(i + 1) % from.Count]; float da = side(a), db = side(b); if (da >= 0f) made.Add(a); if (da >= 0f != db >= 0f) made.Add(Vector2.Lerp(a, b, da / (da - db))); } return made;
        }
        p = Cut(p, v => v.X - box.X); p = Cut(p, v => box.Z - v.X); p = Cut(p, v => v.Y - box.Y); p = Cut(p, v => box.W - v.Y); if (p.Count < 3) return;
        Model.Corner C(Vector2 v) { var at = new Vector3(v.X, y, v.Y); return new(at, normal, m.Project(at, normal)); }
        for (int i = 1; i + 1 < p.Count; i++) m.Three(C(p[0]), C(p[i]), C(p[i + 1]), normal);
    }

    /// <summary>A strip of brass let into a floor.</summary>
    protected void Inlay(Vector2 from, Vector2 to, float y, float w = 0.012f, Vector4? box = null)
    {
        var d = to - from; if (d.Length() < 1e-4f) return; var side = Vector2.Normalize(new Vector2(-d.Y, d.X)) * (w / 2f); var limits = box ?? new Vector4(-1e4f, -1e4f, 1e4f, 1e4f);
        Tile([from - side, to - side, to + side, from + side], limits, y + 0.0015f, Y);
    }

    protected static Vector2 Polar(Vector2 c, float r, float a) => c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;

    static readonly Vector3[] Ico = MakeIco();
    static readonly int[] IcoFaces = [0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1];
    static Vector3[] MakeIco() { float t = (1f + MathF.Sqrt(5f)) / 2f; Vector3[] p = [new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1)]; return p.Select(Vector3.Normalize).ToArray(); }
}

using System.Numerics;
using WebsiteMOTD;

/// <summary>
/// What is not nailed down: the game shows copies of these where somebody carries, throws or plays with them. Each is
/// made at a place of its own. Its light comes in the game from where it is just then; what is kept in its corners is
/// only how open they lie.
/// </summary>
sealed partial class LooseThings : Builder
{
    int count;

    public LooseThings(Model model, Art art) : base(model, new(), art, Zone.Lobby) { m.Zone = Zone.Lobby; m.Split = 0f; }

    void Thing(string name, Action<Spot> build)
    {
        var at = new Vector3(4f * count++, 0f, 0f); m.Own = name; m.Pivots[name] = at; m.Split = 0f; build(new Spot(at, Vector3.UnitZ)); m.Own = null;
    }

    public void Build()
    {
        // ---- to eat and to drink. In the hand: its foot in the middle ----
        Thing("tub", s => Bucket(s, 0.098f, 0.178f, 0, 0.017f, 1, 40));
        // The corn in it by itself: it sinks while one eats
        Thing("corn", s => Heap(s, 0.092f, 0.046f, 0.0168f, 92, 5000, 4)); Thing("corn fine", s => Heap(s, 0.090f, 0.046f, 0.0172f, 96, 5000, 5, true));     // the second one for the own hand
        Thing("fizz", s => Drink(s, 0.045f, 0.165f, true, 34));
        Thing("slush red", s => SlushCup(s, true, 0.045f, 0.15f, 34)); Thing("slush blue", s => SlushCup(s, false, 0.045f, 0.15f, 34));
        Thing("dog", s => HotDog(s, false, 2)); Thing("boat", s => { var uv = art.Print("boat"); On(Mat.Paint, Paper); Box(s, -0.084f, 0f, -0.0275f, 0.084f, 0.0016f, 0.0275f); foreach (int e in new[] { -1, 1 }) { Vector3 up = s.D(0f, 0.94f, e * 0.34f), at = s.P(0f, 0.0165f, e * 0.0334f); Print(art.Sheet("boat"), uv, at, s.X * e, up, 0.176f, 0.034f); On(Mat.Paint, Paper); m.Picture(at + s.X * (e * 0.088f) - up * 0.017f - s.D(0f, -0.34f, e * 0.94f) * 0.0009f, s.X * (-e * 0.176f), up * 0.034f, Vector4.Zero); m.BothSides(() => m.Quad(new(s.P(e * 0.084f, 0f, -0.0275f), s.D(e, 0.3f, 0f), default), new(s.P(e * 0.084f, 0f, 0.0275f), s.D(e, 0.3f, 0f), new(0.1f, 0f)), new(s.P(e * 0.09f, 0.024f, 0.0366f), s.D(e, 0.3f, 0f), new(0.1f, 0.1f)), new(s.P(e * 0.09f, 0.024f, -0.0366f), s.D(e, 0.3f, 0f), new(0f, 0.1f)), s.D(e, 0.3f, 0f))); } });
        for (int i = 0; i < 3; i++) { int k = i; Thing("doughnut " + k, s => Doughnut(s.At(0f, -0.02f, 0f), 0.052f, new[] { Rgb(246, 130, 176, 1.6f), Rgb(74, 34, 18, 1.7f), Rgb(250, 246, 236, 1.6f) }[k], 3 + k * 7, 2)); }
        Thing("pretzel", s => Pretzel(s.At(0f, 0f, -0.013f).Tip(90f), 0.074f, 2)); Thing("pouch", s => Pouch(s, "pouch", 0.125f, 0.167f, 0.036f, Rgb(26, 120, 60, 1.2f), 14)); Thing("chocolate", s => Chocolate(s, true));

        // ---- crumbs ----
        for (int i = 0; i < 4; i++) { int k = i; Thing("kernel " + k, s => Kernel(s.O, 1f, 7000 + k * 17, 5, true)); }
        Thing("gummy", s => { On(Mat.Paint, new(1f, 1f, 1f, 1.9f)); const float r = 1f, h = 0.72f; Turned(s, 0f, -h / 2f, 0f, 18, 0f, 0f, r * 0.9f, 0f, r, h * 0.12f, r, h * 0.88f, r * 0.92f, h, r * 0.66f, h * 0.985f, r * 0.62f, h * 0.9f, 0f, h * 0.9f); });
        Thing("chunk", s => { On(Mat.Paint, new(1f, 1f, 1f, 1.4f)); Box(s, -1f, -0.45f, -0.8f, 1f, 0.45f, 0.8f, 0.2f); }); Thing("crumb", s => { On(Mat.Paint, new(1f, 1f, 1f, 0.7f)); Lump(s.O, 1f, 90, false, s.O, 0.7f); }); Thing("drop", s => { On(Mat.Paint, new(1f, 1f, 1f, 2f)); Egg(s, 0f, 0f, 0f, 1f, 1f, 1f, 12, 8); }); Thing("ice", s => { On(Mat.Paint, new(1f, 1f, 1f, 2f)); Box(s, -1f, -0.9f, -1f, 1f, 0.9f, 1f, 0.24f); });

        // ---- friends ----
        for (int i = 0; i < 5; i++) { int k = i; Thing("toy " + k, s => Toy(s, k)); }

        // ---- what those who work here wear: how low it sits on the head, or the knot of it, is in the middle ----
        Thing("cap", PaperCap); Thing("pillbox", Pillbox); Thing("bow tie", BowTie);

        // ---- games ----
        Thing("puck", s => Flat(s, Rgb(224, 24, 36, 1.7f))); Thing("mallet 0", s => Mallet(s, Rgb(236, 110, 24, 1.6f))); Thing("mallet 1", s => Mallet(s, Rgb(36, 176, 90, 1.6f)));
        Thing("stick 0", s => Joystick(s, Rgb(222, 28, 36, 1.8f))); Thing("stick 1", s => Joystick(s, Rgb(30, 96, 226, 1.8f))); Thing("stick 2", s => { On(Mat.Brass, Chrome); Turned(s, 0f, 0f, 0f, 12, 0.0075f, -0.005f, 0.007f, 0.085f); On(Mat.Paint, Rgb(20, 20, 24, 1.5f)); Turned(s, 0f, 0.07f, 0f, 18, 0f, 0f, 0.012f, 0.002f, 0.0165f, 0.02f, 0.018f, 0.055f, 0.0165f, 0.078f, 0.009f, 0.088f, 0f, 0.09f); });
        Foosball();
        Dressing();
        // The claw: a beam along z, a carriage on it, a hub, one finger (three are hung on it); the pivots are where they turn or run
        const float reach = CinemaPlan.ClawTo - CinemaPlan.ClawFrom; Thing("claw beam", s => { On(Mat.Brass, Chrome); foreach (int e in new[] { -1, 1 }) Box(s, e * 0.03f - 0.006f, -0.012f, -reach / 2f + 0.06f, e * 0.03f + 0.006f, 0.012f, reach / 2f - 0.06f, 0.003f); foreach (int e in new[] { -1, 1 }) { On(Mat.Paint, Rgb(30, 30, 36, 1.2f)); Box(s, -0.045f, -0.016f, e * (reach / 2f - 0.05f) - 0.014f, 0.045f, 0.02f, e * (reach / 2f - 0.05f) + 0.014f, 0.005f); } });
        Thing("claw carriage", s => { On(Mat.Paint, Rgb(236, 180, 40, 1.4f)); Box(s, -0.055f, -0.03f, -0.055f, 0.055f, 0.022f, 0.055f, 0.01f); On(Mat.Paint, Rgb(24, 24, 28, 1.2f)); Turned(s, 0f, -0.05f, 0f, 20, 0f, 0f, 0.026f, 0f, 0.03f, 0.006f, 0.03f, 0.024f); On(Mat.Brass, Chrome); foreach (int e in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) Lying(s, e * 0.03f - 0.007f, 0.014f, f * 0.038f, 12, 0f, 0f, 0.011f, 0f, 0.011f, 0.014f, 0f, 0.014f); });
        Thing("claw cable", s => { On(Mat.Paint, Rgb(24, 24, 28, 0.9f)); Turned(s, 0f, -1f, 0f, 8, 0.0042f, 0f, 0.0042f, 1f); });
        Thing("claw hub", s => { On(Mat.Brass, Chrome); Turned(s, 0f, 0f, 0f, 26, 0f, -0.052f, 0.02f, -0.05f, 0.034f, -0.04f, 0.05f, -0.03f, 0.052f, -0.014f, 0.046f, -0.004f, 0.03f, 0.012f, 0.03f, 0.05f, 0.024f, 0.06f, 0.012f, 0.066f, 0f, 0.067f); On(Mat.Paint, Rgb(224, 36, 46, 1.5f)); Turned(s, 0f, 0.016f, 0f, 24, 0.0305f, 0f, 0.0325f, 0.003f, 0.0325f, 0.019f, 0.0305f, 0.022f); for (int k = 0; k < 3; k++) { var t = s.Turn(k * 120f); On(Mat.Brass, Chrome); foreach (int e in new[] { -1, 1 }) Box(t, e * 0.0095f - 0.002f, -0.036f, 0.04f, e * 0.0095f + 0.002f, -0.012f, 0.066f, 0.001f); } });
        Thing("claw finger", s => { On(Mat.Brass, Chrome); Lying(s, -0.012f, 0f, 0f, 12, 0f, 0f, 0.0062f, 0f, 0.0062f, 0.024f, 0f, 0.024f); var bow = Smooth(Points(s, 0f, 0f, 0f, 0f, -0.012f, 0.03f, 0f, -0.05f, 0.058f, 0f, -0.098f, 0.052f, 0f, -0.136f, 0.024f, 0f, -0.15f, -0.006f), 4); for (int i = 0; i + 1 < bow.Length; i++) { float a = i / (float)(bow.Length - 1), b = (i + 1f) / (bow.Length - 1); m.Beam(bow[i], bow[i + 1], 0.0145f + 0.004f * a, 0.0062f, 0.0012f, i == 0 || i == bow.Length - 2); } On(Mat.Paint, Rgb(224, 36, 46, 1.2f)); Egg(s, 0f, -0.15f, -0.004f, 0.0115f, 0.0062f, 0.0125f, 12, 8); });
    }

    /// <summary>A cap of folded paper, as they wear it behind a snack bar.</summary>
    void PaperCap(Spot s)
    {
        const float r = 0.186f, h = 0.080f; Wrap(s, "cap", 0f, 0f, 0f, r, r * 1.03f, h, -90f, 270f, 52); On(Mat.Paint, new Vector4(0.95f, 0.93f, 0.88f, 0.5f)); Turned(s, 0f, 0f, 0f, 52, r * 1.03f, h - 0.0005f, r * 1.034f, h + 0.0008f, r * 1.022f, h + 0.0018f, r * 1.008f, h - 0.002f, r * 1.002f, h - 0.012f);
        m.Sheet(132, 8, (u, v) => { float a = u * MathF.Tau, q = 1f - v, fold = 0.0042f * MathF.Sin(a * 22f) * q * MathF.Min(1f, v * 5f); return s.P(MathF.Cos(a) * r * 1.004f * q, h - 0.014f + 0.034f * MathF.Sqrt(MathF.Max(0f, 1f - q * q)) + fold, MathF.Sin(a) * r * 1.004f * q); }, new(6f, 1f), false, default, true);
    }

    /// <summary>What whoever sells tickets in a palace has on the head.</summary>
    void Pillbox(Spot s)
    {
        const float r = 0.178f, h = 0.092f; On(Mat.Velvet, Rgb(140, 18, 34, 0.5f)); Turned(s, 0f, 0f, 0f, 56, r * 0.985f, 0f, r, 0.004f, r * 1.025f, h * 0.90f, r * 1.018f, h * 0.97f, r * 0.97f, h, r * 0.6f, h + 0.005f, 0f, h + 0.008f);
        On(Mat.Brass, Gold); foreach (float y in new[] { 0.006f, h * 0.90f - 0.016f }) { float at = r * (1f + 0.025f * y / (h * 0.90f)); Turned(s, 0f, y, 0f, 56, at, 0f, at + 0.0032f, 0.002f, at + 0.0038f, 0.007f, at + 0.0036f, 0.011f, at, 0.014f); }
        Turned(s, 0f, h + 0.006f, 0f, 20, 0.019f, 0f, 0.018f, 0.005f, 0.012f, 0.010f, 0f, 0.012f); for (int i = 0; i < 9; i++) { float a = (90f + (i - 4) * 11f) * MathF.PI / 180f, x = MathF.Cos(a) * (r * 1.014f), z = MathF.Sin(a) * (r * 1.014f); Egg(s, x, h * 0.45f, z, 0.0062f, 0.0062f, 0.0062f, 10, 6); }
    }

    void BowTie(Spot s)
    {
        On(Mat.Leather, Rgb(18, 15, 20, 1.3f)); foreach (int e in new[] { -1, 1 })
        {
            m.Sheet(26, 12, (u, v) => { float w = u * MathF.Tau, o = (0.018f + 0.044f * MathF.Pow(v, 0.8f)) * (1f + 0.035f * MathF.Cos(w * 7f) * MathF.Min(1f, 2f * v)); return s.P(e * v * 0.122f, MathF.Cos(w) * o, MathF.Sin(w) * 0.023f * (1.1f - 0.5f * v)); }, new(2f, 1f), false, default, true); Egg(s, e * 0.121f, 0f, 0f, 0.007f, 0.061f, 0.0142f, 16, 8);
        }
        Box(s, -0.023f, -0.026f, -0.022f, 0.023f, 0.026f, 0.030f, 0.012f);
    }

    /// <summary>How open each corner lies, by rays about a hand long.</summary>
    public static void Shade(Model model)
    {
        var a = new List<Vector3>(); var b = new List<Vector3>(); var c = new List<Vector3>(); foreach (var part in model.Parts.Values) { if (part.Mat == Mat.Glass) continue; for (int i = 0; i < part.Indices.Count; i += 3) { a.Add(part.Vertices[part.Indices[i]].P); b.Add(part.Vertices[part.Indices[i + 1]].P); c.Add(part.Vertices[part.Indices[i + 2]].P); } }
        var rays = new Rays(a.ToArray(), b.ToArray(), c.ToArray()); const int count = 160;
        // How big each thing is says how far its shadows reach
        var size = model.Parts.Values.GroupBy(p => p.Own).ToDictionary(g => g.Key, g => { var all = g.SelectMany(p => p.Vertices).Select(v => v.P).ToArray(); return (all.Aggregate(Vector3.Max) - all.Aggregate(Vector3.Min)).Length(); });
        foreach (var part in model.Parts.Values)
        {
            float far = size[part.Own] * 0.55f, off = size[part.Own] * 0.0022f; Parallel.For(0, part.Vertices.Count, i =>
            {
                var v = part.Vertices[i]; var n = Vector3.Normalize(v.N); var up = MathF.Abs(n.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX; var t = Vector3.Normalize(Vector3.Cross(up, n)); var u = Vector3.Cross(n, t); float open = 0f, turn = Model.Random(i, 7);
                for (int k = 0; k < count; k++) { float r = MathF.Sqrt((k + 0.5f) / count), w = k * 2.39996f + turn * MathF.Tau; var d = t * (MathF.Cos(w) * r) + u * (MathF.Sin(w) * r) + n * MathF.Sqrt(MathF.Max(0f, 1f - r * r)); float distance = far; open += rays.Hit(v.P + n * off, d, ref distance, out _, out _) < 0 ? 1f : 0.75f * MathF.Pow(distance / far, 0.6f); }
                v.Light = new Vector3(0.12f + 0.88f * open / count); v.Extra = default; lock (part) part.Vertices[i] = v;
            });
        }
    }
}

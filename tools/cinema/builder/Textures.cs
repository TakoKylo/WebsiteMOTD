using System.Numerics;
using SkiaSharp;

/// <summary>
/// The materials' pictures. Colours are stored around an average of <see cref="Even"/>, so that a tint is the colour
/// a surface ends up with; a few keep their own. Alpha of the colour is how smooth it is. Normal maps keep x and y, and
/// in blue how open the spot is.
/// </summary>
static class Textures
{
    public const float Even = 0.6f;         // the average of a tinted picture, linear

    /// <summary>Which picture a material shows, and if a tint only shades it.</summary>
    public static readonly Dictionary<Mat, (string file, bool own)> Of = new()
    {
        [Mat.Stone] = ("stone", false), [Mat.Brick] = ("brick", false), [Mat.Asphalt] = ("asphalt", false), [Mat.Paving] = ("paving", false), [Mat.Terrazzo] = ("terrazzo", false),
        [Mat.Marble] = ("marble", false), [Mat.Noir] = ("noir", true), [Mat.Plaster] = ("plaster", false), [Mat.Carpet] = ("carpet", true), [Mat.Pile] = ("pile", false),
        [Mat.Damask] = ("damask", false), [Mat.Velvet] = ("velvet", false), [Mat.Leather] = ("leather", false), [Mat.Walnut] = ("walnut", false), [Mat.Paint] = ("paint", false), [Mat.Brass] = ("brass", false),
        [Mat.Print] = ("print", true), [Mat.Label] = ("label", true),
    };

    static Img Read(string sources, string id, string what, bool data = true) =>
        Img.Load(Directory.EnumerateFiles(Path.Combine(sources, id), $"*_{what}.jpg").First(), data);

    static float Clamp(float v) => Math.Clamp(v, 0f, 1f);
    static float Luma(Vector4 c) => Img.Luma(c);
    static float Hash(int x, int y) => Model.Random(x, y);

    /// <summary>From a height map in metres (wraps around).</summary>
    static Img Normals(int w, int h, float[] height, float metresPerPixel, Func<int, float> open)
    {
        var made = new Img(w, h);
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                float H(int xx, int yy) => height[(yy + h) % h * w + (xx + w) % w];
                float dx = (H(x + 1, y) - H(x - 1, y)) / (2f * metresPerPixel), dy = (H(x, y - 1) - H(x, y + 1)) / (2f * metresPerPixel);    // v goes up
                var n = Vector3.Normalize(new Vector3(-dx, -dy, 1f));
                made.P[y * w + x] = new Vector4(n.X * 0.5f + 0.5f, n.Y * 0.5f + 0.5f, open(y * w + x), 1f);
            }
        });
        return made;
    }

    public static void Make(string sources, string to)
    {
        Directory.CreateDirectory(to);
        Parallel.Invoke(new ParallelOptions { MaxDegreeOfParallelism = 5 },
            () => Plain(sources, to, "Travertine009", "stone", 1024, 0.5f, 0.45f, 0.55f),
            () => Brick(sources, to),
            () => Asphalt(sources, to), () => Paving(sources, to), () => Terrazzo(sources, to),
            () => Plain(sources, to, "Marble014", "marble", 1024, 0.86f, 0.25f, 0f),
            () => Noir(sources, to), () => Plaster(sources, to), () => Carpets(sources, to), () => Damask(sources, to), () => Velvet(sources, to), () => Leather(sources, to),
            () => Plain(sources, to, "Wood066", "walnut", 1024, 0.66f, 0.35f, 0.35f), () => Paint(sources, to), () => Brass(sources, to), () => Marks(sources, to));
    }

    /// <summary>A scanned material as it is, evened out so that its tint is its colour.</summary>
    static void Plain(string sources, string to, string id, string name, int size, float smooth, float roughness, float relief)
    {
        Img color = Read(sources, id, "Color", false).Resize(size, size), rough = Read(sources, id, "Roughness").Resize(size, size);
        var average = color.Average(); float roughAverage = rough.Average().X;
        bool shaded = Directory.EnumerateFiles(Path.Combine(sources, id), "*_AmbientOcclusion.jpg").Any();
        var shade = shaded ? Read(sources, id, "AmbientOcclusion").Resize(size, size) : null;
        var made = color.Each((x, y, c) =>
        {
            float s = shade != null ? 0.6f + 0.4f * shade[x, y].X : 1f;
            return new Vector4(c.X / average.X * Even * s, c.Y / average.Y * Even * s, c.Z / average.Z * Even * s, Clamp(smooth - (rough[x, y].X - roughAverage) * roughness));
        });
        Balance(made); made.Save(Path.Combine(to, name + ".png"));
        var normal = relief > 0f ? Read(sources, id, "NormalGL").Resize(size, size) : null;
        if (normal != null) normal.Each((x, y, n) => new Vector4(Clamp((n.X - 0.5f) * relief + 0.5f), Clamp((n.Y - 0.5f) * relief + 0.5f), shade != null ? 0.35f + 0.65f * shade[x, y].X : 1f, 1f)).Save(Path.Combine(to, name + "_n.png"), true);
    }

    static void Brick(string sources, string to)
    {
        const string id = "Bricks092"; const int size = 1024;
        Img color = Read(sources, id, "Color", false).Resize(size, size), normal = Read(sources, id, "NormalGL").Resize(size, size), shade = Read(sources, id, "AmbientOcclusion").Resize(size, size), soot = Read(sources, "Concrete046", "Roughness").Resize(size, size).Blur(5);
        float sootAverage = soot.Average().X;
        // Joints are the pale parts with the most blue in them. Dark ones make a wall look old, and take any tint
        float Joint(Vector4 c) => Clamp((c.Z / MathF.Max(0.01f, c.X) - 0.3f) / 0.2f);
        var bricks = Vector4.Zero; float count = 0f; foreach (var c in color.P) { float k = 1f - Joint(c); bricks += c * k; count += k; } bricks /= count;
        var made = color.Each((x, y, c) =>
        {
            float joint = Joint(c), k = (0.55f + 0.45f * shade[x, y].X) * (1f + 0.8f * (soot[x, y].X / sootAverage - 1f)), l = Luma(c) / Luma(bricks);
            var own = new Vector4(MathF.Pow(c.X / bricks.X, 0.8f), MathF.Pow(c.Y / bricks.Y, 0.75f), MathF.Pow(c.Z / bricks.Z, 0.6f), 0f) * Even; var mortar = new Vector4(0.30f, 0.32f, 0.34f, 0f) * MathF.Min(1.3f, l);
            var v = Vector4.Lerp(own, mortar, joint) * k; v.W = Clamp(0.34f - 0.16f * joint); return v;
        });
        Balance(made); made.Save(Path.Combine(to, "brick.png"));
        normal.Each((x, y, n) => new Vector4(n.X, n.Y, 0.35f + 0.65f * shade[x, y].X, 1f)).Save(Path.Combine(to, "brick_n.png"), true);
    }

    static void Asphalt(string sources, string to)
    {
        const string id = "Asphalt031";
        Img color = Read(sources, id, "Color", false), normal = Read(sources, id, "NormalGL"), shade = Read(sources, id, "AmbientOcclusion"), rough = Read(sources, id, "Roughness"), height = Read(sources, id, "Displacement");
        float average = Luma(color.Average()), roughAverage = rough.Average().X, heightAverage = height.Average().X;
        // Patches where it was dug up, and a few cracks
        var made = color.Each((x, y, c) =>
        {
            float v = Even * MathF.Pow(Luma(c) / average, 1.25f) * (0.7f + 0.3f * shade[x, y].X);
            return new Vector4(v * 1.01f, v, v * 0.98f, Clamp(0.36f - (rough[x, y].X - roughAverage) * 0.5f + (heightAverage - height[x, y].X) * 0.4f));
        });
        Balance(made); made.Save(Path.Combine(to, "asphalt.png"));
        normal.Each((x, y, n) => new Vector4(Clamp((n.X - 0.5f) * 0.8f + 0.5f), Clamp((n.Y - 0.5f) * 0.8f + 0.5f), 0.5f + 0.5f * shade[x, y].X, 1f)).Save(Path.Combine(to, "asphalt_n.png"), true);
    }

    static void Paving(string sources, string to)
    {
        // Slabs of 0.8 m, three to a side, each cut from another corner of the granite
        const int size = 1024, slabs = 3; const float tile = 2.4f;
        Img color = Read(sources, "Granite002A", "Color", false), rough = Read(sources, "Granite002A", "Roughness"), stains = Read(sources, "Concrete046", "Roughness").Resize(size, size).Blur(5), spots = Read(sources, "SurfaceImperfections013", "Color").Resize(size, size);
        var average = color.Average(); float stainsAverage = stains.Average().X;
        var height = new float[size * size]; var open = new float[size * size];
        var made = new Img(size, size);
        Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * slabs, v = (y + 0.5f) / size * slabs; int i = (int)u, j = (int)v;
                // Every other row starts half a slab later
                float shift = j == 1 ? 0.5f : 0f; u = (u + shift) % slabs; i = (int)u;
                float fu = u - i, fv = v - j, edge = MathF.Min(MathF.Min(fu, 1f - fu), MathF.Min(fv, 1f - fv)) * (tile / slabs);
                int id = j * 7 + i;
                float wear = Hash(id, 11), cut = (Hash(id, 12) * color.W);
                var c = color.At((fu * color.W * 0.8f + cut) , (fv * color.H * 0.8f + cut * 1.7f));
                float joint = Clamp(1f - (edge - 0.0035f) / 0.003f), round = MathF.Exp(-MathF.Max(0f, edge - 0.004f) / 0.006f);
                float stain = stains[x, y].X / stainsAverage - 1f;
                float k = (0.86f + 0.24f * wear) * (1f + 0.9f * stain) * (1f - 0.75f * joint) * (1f - 0.18f * round);
                // Trodden gum
                for (int g = 0; g < 9; g++) { float gx = Hash(g, 21) * size, gy = Hash(g, 22) * size, r = 5f + 5f * Hash(g, 23), d = MathF.Sqrt((x - gx) * (x - gx) + (y - gy) * (y - gy) * 1.4f); if (d < r) k *= 0.62f; }
                made.P[y * size + x] = new Vector4(c.X / average.X * Even * k, c.Y / average.Y * Even * k, c.Z / average.Z * Even * k, Clamp(0.42f + 0.14f * wear - 0.3f * joint + 0.3f * stain));
                height[y * size + x] = -0.004f * joint - 0.0012f * round + (Luma(c) - Luma(average)) * 0.0004f;
                open[y * size + x] = 1f - 0.6f * joint - 0.15f * round;
            }
        });
        Balance(made); made.Save(Path.Combine(to, "paving.png"));
        Normals(size, size, height, tile / size, i => open[i]).Save(Path.Combine(to, "paving_n.png"), true);
        _ = rough; _ = spots;
    }

    static void Terrazzo(string sources, string to)
    {
        Img color = Read(sources, "Terrazzo018", "Color", false).Resize(1024, 1024);
        var average = color.Average();
        // Its colours a bit calmer, and its dark chips not black: they make a tint look dirty
        var made = color.Each((x, y, c) =>
        {
            float l = Luma(c); var grey = new Vector4(l, l, l, 0f); c = Vector4.Lerp(grey, c, 0.8f);
            return new Vector4(0.12f + c.X / average.X * Even * 0.82f, 0.12f + c.Y / average.Y * Even * 0.82f, 0.12f + c.Z / average.Z * Even * 0.82f, 0.88f);
        });
        Balance(made); made.Save(Path.Combine(to, "terrazzo.png"));
    }

    static void Noir(string sources, string to)
    {
        Img color = Read(sources, "Marble016", "Color", false).Resize(1024, 1024);
        // Black with golden veins
        float low = 0.03f;
        color.Each((x, y, c) =>
        {
            float l = Luma(c), vein = Clamp((l - 0.045f) / 0.22f); vein = vein * vein * (3f - 2f * vein);
            var ground = new Vector4(0.0085f, 0.0085f, 0.011f, 0f) * (0.6f + 14f * MathF.Min(l, 0.06f)); var gold = new Vector4(0.55f, 0.43f, 0.25f, 0f);
            var made = Vector4.Lerp(ground, gold, vein); made.W = 0.9f; return made;
        }).Save(Path.Combine(to, "noir.png"));
        _ = low;
    }

    static void Plaster(string sources, string to)
    {
        Img color = Read(sources, "Plaster001", "Color", false).Resize(512, 512), normal = Read(sources, "Plaster001", "NormalGL").Resize(512, 512);
        var average = color.Average();
        var made = color.Each((x, y, c) => { float v = Even * (1f + 0.7f * (Luma(c) / Luma(average) - 1f)); return new Vector4(v, v, v, 0.34f); });
        Balance(made); made.Save(Path.Combine(to, "plaster.png"));
        normal.Each((x, y, n) => new Vector4(Clamp((n.X - 0.5f) * 0.6f + 0.5f), Clamp((n.Y - 0.5f) * 0.6f + 0.5f), 1f, 1f)).Save(Path.Combine(to, "plaster_n.png"), true);
    }

    static SKColor Hex(uint rgb, byte a = 255) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, a);

    /// <summary>The plain carpet of the aisles, and the patterned one of the lobby on the same pile.</summary>
    static void Carpets(string sources, string to)
    {
        const string id = "Carpet012";
        Img color = Read(sources, id, "Color", false), normal = Read(sources, id, "NormalGL"), shade = Read(sources, id, "AmbientOcclusion");
        float average = Luma(color.Average()), shadeAverage = shade.Average().X;
        var pile = color.Resize(512, 512); var pileShade = shade.Resize(512, 512); var low = pile.Blur(40);
        var plain = pile.Each((x, y, c) => { float v = Even * (0.55f + 0.45f * MathF.Min(2.2f, Luma(c) / Luma(low[x, y]))) * (0.6f + 0.4f * pileShade[x, y].X / shadeAverage); return new Vector4(v, v, v, 0.12f); });
        Balance(plain); plain.Save(Path.Combine(to, "pile.png"));
        normal.Resize(512, 512).Each((x, y, n) => new Vector4(n.X, n.Y, 0.4f + 0.6f * pileShade[x, y].X, 1f)).Save(Path.Combine(to, "pile_n.png"), true);

        // The pattern: fans standing in rows, each row half a fan further. 2.4 m, four fans across.
        const int size = 1536; const float fan = size / 4f;
        using var bitmap = new SKBitmap(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var c = new SKCanvas(bitmap))
        {
            c.Clear(Hex(0x4a0d18));
            float r = fan / 2f, step = fan / 2f;
            // From the top row down, so that each lies over the one behind
            for (int row = -2; row <= 9; row++)
            for (int column = -1; column <= 5; column++)
            {
                float x = column * fan + ((row & 1) != 0 ? r : 0f), y = row * step + r;
                int kind = ((row % 8 + 8) % 8 * 3 + (column % 4 + 4) % 4) % 4;
                void Ring(float k, uint col) { using var p = Atlas.Fill(Hex(col)); c.DrawCircle(x, y, r * k, p); }
                Ring(1f, 0xb98a3e); Ring(0.965f, 0x5e101d); Ring(0.8f, 0xb98a3e); Ring(0.775f, 0x2a0710); Ring(0.6f, 0xb98a3e); Ring(0.575f, kind % 2 == 0 ? 0x0f4a4c : 0x7d1626u); 
                // Rays
                using (var ray = Atlas.Line(Hex(0xb98a3e), 3.2f))
                    for (int i = 0; i <= 10; i++) { float a = MathF.PI * (i / 10f) + MathF.PI; c.DrawLine(x + MathF.Cos(a) * r * 0.8f, y + MathF.Sin(a) * r * 0.8f, x + MathF.Cos(a) * r * 0.965f, y + MathF.Sin(a) * r * 0.965f, ray); }
                using (var ray = Atlas.Line(Hex(0xb98a3e, 200), 2.4f))
                    for (int i = 0; i <= 14; i++) { float a = MathF.PI * (i / 14f) + MathF.PI; c.DrawLine(x + MathF.Cos(a) * r * 0.22f, y + MathF.Sin(a) * r * 0.22f, x + MathF.Cos(a) * r * 0.57f, y + MathF.Sin(a) * r * 0.57f, ray); }
                // Dots between the rings
                using (var dot = Atlas.Fill(Hex(0xd8b56a))) for (int i = 0; i < 9; i++) { float a = MathF.PI * ((i + 0.5f) / 9f) + MathF.PI; c.DrawCircle(x + MathF.Cos(a) * r * 0.69f, y + MathF.Sin(a) * r * 0.69f, r * 0.026f, dot); }
                // A puck in the middle: what this house is about
                using var puck = Atlas.Fill(Hex(0x160609)); using var rim = Atlas.Fill(Hex(0xb98a3e)); using var top = Atlas.Fill(Hex(0x3a1016));
                c.DrawOval(x, y - r * 0.06f, r * 0.21f, r * 0.13f, rim); c.DrawOval(x, y - r * 0.07f, r * 0.185f, r * 0.105f, puck); c.DrawOval(x, y - r * 0.1f, r * 0.185f, r * 0.1f, top);
            }
        }
        var pattern = Img.From(bitmap).Resize(1024, 1024);
        int tiles = 3, pileSize = color.W; var wide = color.Blur(60);
        pattern.Each((x, y, c) =>
        {
            float px = x / 1024f * tiles * pileSize, py = y / 1024f * tiles * pileSize;
            float v = (0.45f + 0.55f * MathF.Min(2.2f, Luma(color.At(px, py)) / Luma(wide.At(px, py)))) * (0.55f + 0.45f * shade.At(px, py).X / shadeAverage);
            return new Vector4(Clamp(c.X * v), Clamp(c.Y * v), Clamp(c.Z * v), 0.1f + 0.12f * Clamp(c.Y * 3f));
        }).Save(Path.Combine(to, "carpet.png"));
        _ = average;
    }

    /// <summary>Wall silk: fans in a lattice, the pattern shinier than its ground.</summary>
    static void Damask(string sources, string to)
    {
        const int size = 1024;
        using var bitmap = new SKBitmap(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var c = new SKCanvas(bitmap))
        {
            c.Clear(SKColors.Black);
            void Motif(float x, float y, float s)
            {
                using var white = Atlas.Fill(SKColors.White); using var black = Atlas.Fill(SKColors.Black); using var line = Atlas.Line(SKColors.White, s * 0.022f);
                // A fan of feathers
                for (int i = -4; i <= 4; i++)
                {
                    float a = i * 0.27f; c.Save(); c.Translate(x, y + s * 0.18f); c.RotateRadians(a);
                    float length = s * (0.62f - 0.035f * i * i * 0.6f);
                    using var feather = new SKPath(); feather.MoveTo(0f, -s * 0.1f); feather.CubicTo(-s * 0.03f, -length * 0.5f, -s * 0.085f, -length * 0.8f, 0f, -length); feather.CubicTo(s * 0.085f, -length * 0.8f, s * 0.03f, -length * 0.5f, 0f, -s * 0.1f);
                    c.DrawPath(feather, white);
                    using var quill = Atlas.Line(SKColors.Black, s * 0.012f); c.DrawLine(0f, -s * 0.16f, 0f, -length * 0.86f, quill);
                    c.DrawCircle(0f, -length - s * 0.045f, s * 0.018f, white);
                    c.Restore();
                }
                // Two curls below, and a drop
                foreach (int side in new[] { -1, 1 })
                {
                    using var curl = new SKPath(); curl.MoveTo(x, y + s * 0.2f); curl.CubicTo(x + side * s * 0.2f, y + s * 0.18f, x + side * s * 0.4f, y + s * 0.3f, x + side * s * 0.3f, y + s * 0.42f); curl.CubicTo(x + side * s * 0.24f, y + s * 0.48f, x + side * s * 0.16f, y + s * 0.42f, x + side * s * 0.2f, y + s * 0.36f);
                    using var pen = Atlas.Line(SKColors.White, s * 0.04f); c.DrawPath(curl, pen);
                }
                c.DrawOval(x, y + s * 0.2f, s * 0.075f, s * 0.05f, white); c.DrawOval(x, y + s * 0.19f, s * 0.045f, s * 0.024f, black);
                using var drop = new SKPath(); drop.MoveTo(x, y + s * 0.28f); drop.CubicTo(x - s * 0.06f, y + s * 0.42f, x - s * 0.04f, y + s * 0.5f, x, y + s * 0.52f); drop.CubicTo(x + s * 0.04f, y + s * 0.5f, x + s * 0.06f, y + s * 0.42f, x, y + s * 0.28f);
                c.DrawPath(drop, white);
            }
            float step = size / 2f;
            for (int i = -1; i <= 2; i++) for (int j = -1; j <= 2; j++)
            {
                Motif(i * step + step / 2f, j * step + step * 0.38f, step * 0.8f);
                Motif(i * step, j * step + step * 0.88f, step * 0.5f);
            }
            using var lattice = Atlas.Line(SKColors.White, 5f);
            for (int i = -1; i <= 2; i++) for (int j = -1; j <= 2; j++) foreach (int side in new[] { -1, 1 })
            {
                float x = i * step + step / 2f, y = j * step;
                using var arc = new SKPath(); arc.MoveTo(x, y - step * 0.12f); arc.CubicTo(x + side * step * 0.12f, y + step * 0.16f, x + side * step * 0.62f, y + step * 0.28f, x + side * step * 0.5f, y + step * 0.6f); 
                c.DrawPath(arc, lattice);
            }
        }
        var mask = Img.From(bitmap).Blur(1); var weave = Read(sources, "Fabric030", "NormalGL").Resize(512, 512);
        var made = mask.Each((x, y, c) => { float k = Clamp(c.X); float v = Even * (0.82f + 0.5f * k); return new Vector4(v, v, v, 0.3f + 0.28f * k); });
        Balance(made); made.Save(Path.Combine(to, "damask.png"));
        var height = new float[size * size]; for (int i = 0; i < height.Length; i++) height[i] = Clamp(mask.P[i].X) * 0.0007f;
        var relief = Normals(size, size, height, 1.2f / size, _ => 1f);
        relief.Each((x, y, n) => { var w = weave[x * 2, y * 2]; return new Vector4(Clamp(n.X + (w.X - 0.5f) * 0.3f), Clamp(n.Y + (w.Y - 0.5f) * 0.3f), 1f, 1f); }).Resize(512, 512).Save(Path.Combine(to, "damask_n.png"), true);
    }

    static void Velvet(string sources, string to)
    {
        Img normal = Read(sources, "Fabric030", "NormalGL").Resize(512, 512), shade = Read(sources, "Fabric030", "AmbientOcclusion").Resize(512, 512), crush = Read(sources, "Concrete046", "Roughness").Resize(512, 512).Blur(5);
        float crushAverage = crush.Average().X;
        var made = shade.Each((x, y, s) => { float v = Even * (0.75f + 0.25f * s.X) * (1f + 0.9f * (crush[x, y].X / crushAverage - 1f)); return new Vector4(v, v, v, 0.16f); });
        Balance(made); made.Resize(256, 256).Save(Path.Combine(to, "velvet.png"));
        normal.Each((x, y, n) => new Vector4(Clamp((n.X - 0.5f) * 0.5f + 0.5f), Clamp((n.Y - 0.5f) * 0.5f + 0.5f), 0.7f + 0.3f * shade[x, y].X, 1f)).Resize(256, 256).Save(Path.Combine(to, "velvet_n.png"), true);
    }

    static void Leather(string sources, string to)
    {
        Img normal = Read(sources, "Leather037", "NormalGL").Resize(512, 512), height = Read(sources, "Leather037", "Displacement").Resize(512, 512), smear = Read(sources, "Fingerprints002", "Color").Resize(512, 512);
        var low = height.Blur(6); float smearAverage = smear.Average().X;
        var made = height.Each((x, y, h) =>
        {
            float v = Even * (1f + 0.35f * Math.Clamp((h.X - low[x, y].X) * 4f, -0.5f, 0.5f));
            return new Vector4(v, v, v, Clamp(0.58f + (h.X - low[x, y].X) * 0.6f - (smear[x, y].X - smearAverage) * 0.3f));
        });
        Balance(made); made.Save(Path.Combine(to, "leather.png"));
        normal.Each((x, y, n) => new Vector4(Clamp((n.X - 0.5f) * 0.6f + 0.5f), Clamp((n.Y - 0.5f) * 0.6f + 0.5f), 0.8f + 0.2f * Clamp(0.5f + (height[x, y].X - low[x, y].X) * 5f), 1f)).Save(Path.Combine(to, "leather_n.png"), true);
    }

    static void Paint(string sources, string to)
    {
        // Paint on steel and wood: nearly even, with the finest orange peel, some dust, a few scratches
        Img normal = Read(sources, "PaintedMetal004", "NormalGL"), scratch = Read(sources, "PaintedMetal004", "Opacity"), smear = Read(sources, "SurfaceImperfections003", "Color").Resize(1024, 1024);
        float smearAverage = smear.Average().X;
        var made = normal.Each((x, y, _) =>
        {
            float dust = smear[x, y].X / smearAverage - 1f, bare = 1f - scratch[x, y].X;
            float v = Even * (1f + 0.05f * Math.Clamp(dust, -1f, 1f) - 0.06f * bare);
            return new Vector4(v, v, v * (1f - 0.01f * dust), Clamp(0.6f - 0.1f * dust - 0.1f * bare));
        });
        Balance(made); made.Resize(512, 512).Save(Path.Combine(to, "paint.png"));
        normal.Each((x, y, n) => new Vector4(Clamp((n.X - 0.5f) * 0.3f + 0.5f), Clamp((n.Y - 0.5f) * 0.3f + 0.5f), 1f, 1f)).Resize(512, 512).Save(Path.Combine(to, "paint_n.png"), true);
    }

    static void Brass(string sources, string to)
    {
        // Brushed along u, polished by hands, a little tarnish
        const int size = 512; Img smear = Read(sources, "Fingerprints002", "Color").Resize(size, size), spots = Read(sources, "Concrete046", "Roughness").Resize(size, size).Blur(4);
        float smearAverage = smear.Average().X, spotsAverage = spots.Average().X;
        var streak = new float[size]; for (int y = 0; y < size; y++) streak[y] = Hash(y, 71) + 0.5f * Hash(y / 3, 72);
        var height = new float[size * size];
        var made = new Img(size, size);
        Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++)
            {
                float s = streak[y] / 1.5f - 0.5f, wobble = 0.5f + 0.5f * MathF.Sin(x * MathF.Tau / size + y * 0.9f), tarnish = Math.Clamp(spots[x, y].X / spotsAverage - 1f, -0.5f, 0.5f), hand = smear[x, y].X - smearAverage;
                float v = Even * (1f + 0.05f * s * wobble - 0.25f * tarnish);
                made.P[y * size + x] = new Vector4(v, v * (1f + 0.02f * tarnish), v * (1f + 0.06f * tarnish), Clamp(0.8f - 0.12f * s * wobble - 0.35f * hand - 0.5f * MathF.Max(0f, tarnish)));
                height[y * size + x] = s * wobble * 0.000012f;
            }
        });
        Balance(made); made.Save(Path.Combine(to, "brass.png"));
        Normals(size, size, height, 0.5f / size, _ => 1f).Save(Path.Combine(to, "brass_n.png"), true);
    }

    /// <summary>Scuffs (red), smears (green), soft spots (blue): laid over everything at sizes that don't fit each other, against repeats.</summary>
    static void Marks(string sources, string to)
    {
        Img scuffs = Read(sources, "SurfaceImperfections013", "Color").Resize(1024, 1024), smears = Read(sources, "SurfaceImperfections003", "Color").Resize(1024, 1024), spots = Read(sources, "Concrete046", "Roughness").Resize(1024, 1024).Blur(5);
        float Low(Img i, float share) { var v = new float[i.P.Length / 16]; for (int k = 0; k < v.Length; k++) v[k] = i.P[k * 16].X; Array.Sort(v); return v[(int)(share * (v.Length - 1))]; }
        var range = new[] { scuffs, smears, spots }.Select(i => (Low(i, 0.02f), Low(i, 0.98f))).ToArray();
        float Stretch(float v, int k) => Clamp((v - range[k].Item1) / MathF.Max(1e-4f, range[k].Item2 - range[k].Item1));
        scuffs.Each((x, y, s) => new Vector4(Stretch(s.X, 0), Stretch(smears[x, y].X, 1), Stretch(spots[x, y].X, 2), 1f)).Save(Path.Combine(to, "marks.png"), true);
    }

    /// <summary>Scales a picture so that its average is <see cref="Even"/>.</summary>
    static void Balance(Img img)
    {
        for (int pass = 0; pass < 3; pass++)
        {
            var a = img.Average(); var k = new Vector4(Even / a.X, Even / a.Y, Even / a.Z, 1f);
            for (int i = 0; i < img.P.Length; i++) { var p = img.P[i]; img.P[i] = new Vector4(MathF.Min(1f, p.X * k.X), MathF.Min(1f, p.Y * k.Y), MathF.Min(1f, p.Z * k.Z), p.W); }
        }
    }
}

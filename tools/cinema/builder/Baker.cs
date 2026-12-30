using System.Diagnostics;
using System.Numerics;

/// <summary>Something that gives light, for the bake. What is seen of it is modelled apart from this.</summary>
sealed class Lamp
{
    public enum Form { Disc, Panel, Bulb, Tube, Spot }
    /// <summary>The house lights, the thirds of the film screen, and what never goes out.</summary>
    public enum Group { House, Left, Middle, Right, Always }

    public Form Shape;
    public Group On;
    public int Zones;                   // bits: which zones it reaches
    public Vector3 At, U, V, N;         // U and V: half its size each way (a tube: U is half its length)
    public float Radius, Area, Inner, Outer;
    public Vector3 Color;               // what it shines with, per area
    public float Strength;

    public static int Bit(Zone zone) => 1 << (int)zone;

    Lamp Done(Zone zone, float area)
    {
        if (Zones == 0) Zones = Bit(zone);
        Area = area; Strength = Vector3.Dot(Color, new(0.2126f, 0.7152f, 0.0722f)) * area;
        return this;
    }

    public static Lamp Disc(Zone zone, Vector3 at, Vector3 facing, float radius, Vector3 color) { var (n, u, v) = Model.Axes(facing); return new Lamp { Shape = Form.Disc, At = at, N = n, U = u * radius, V = v * radius, Radius = radius, Color = color }.Done(zone, MathF.PI * radius * radius); }
    /// <summary>Half a side each way; it shines to where cross(u, v) points.</summary>
    public static Lamp Panel(Zone zone, Vector3 at, Vector3 u, Vector3 v, Vector3 color) => new Lamp { Shape = Form.Panel, At = at, U = u, V = v, N = Vector3.Normalize(Vector3.Cross(u, v)), Radius = MathF.Max(u.Length(), v.Length()), Color = color }.Done(zone, 4f * u.Length() * v.Length());
    public static Lamp Bulb(Zone zone, Vector3 at, float radius, Vector3 color) => new Lamp { Shape = Form.Bulb, At = at, Radius = radius, Color = color }.Done(zone, MathF.PI * radius * radius);
    public static Lamp Tube(Zone zone, Vector3 from, Vector3 to, float radius, Vector3 color) => new Lamp { Shape = Form.Tube, At = (from + to) / 2f, U = (to - from) / 2f, N = Vector3.Normalize(to - from), Radius = (to - from).Length() / 2f, Color = color }.Done(zone, 2f * radius * (to - from).Length());
    /// <summary>From a point, into a cone: full inside the inner angle, gone at the outer one (degrees from the middle). Color is per steradian.</summary>
    public static Lamp Spot(Zone zone, Vector3 at, Vector3 towards, float inner, float outer, Vector3 color, float radius = 0.06f) => new Lamp { Shape = Form.Spot, At = at, N = Vector3.Normalize(towards), Radius = radius, Inner = MathF.Cos(inner * MathF.PI / 180f), Outer = MathF.Cos(outer * MathF.PI / 180f), Color = color }.Done(zone, 1f);

    /// <summary>One of so many equal parts of it.</summary>
    public Lamp Piece(Vector3 at, Vector3 u, Vector3 v, int count)
    {
        var one = (Lamp)MemberwiseClone(); one.At = at; one.U = u; one.V = v; one.Area = Area / count; one.Strength = Strength / count;
        one.Radius = Shape == Form.Tube ? u.Length() : MathF.Max(u.Length(), v.Length()); return one;
    }

    public Lamp In(params Zone[] zones) { Zones = 0; foreach (var z in zones) Zones |= Bit(z); return this; }
    public Lamp As(Group group) { On = group; return this; }
}

/// <summary>
/// Works out the light: what comes straight from the lamps, and what every surface passes on. In units where a white
/// surface with light 1 is white on screen. The house lights in colour; the film and the lights that never go out each
/// as a plain number, for the game to multiply with their colour of the moment.
/// </summary>
sealed class Baker
{
    public List<Lamp> Lamps = new();
    /// <summary>More than surfaces really pass on: big rooms would be gloomy under their ceilings.</summary>
    public float Generous = 1.2f;
    public Vector3 Outside = new(0.010f, 0.014f, 0.030f);   // the night sky
    public int DirectRays = 96, BounceRays = 144, Bounces = 3;
    public Func<Mat, Vector3, Vector2, Vector4> Albedo;     // material, place, texture coordinate: colour to multiply the tint by
    public Func<Vector2, float> Letter;                     // how far inside a letter (0.5: its edge) a texture coordinate is

    readonly Model model;
    readonly Part[] parts;
    readonly int[] partOf, indexOf;     // of each triangle
    readonly Rays rays;
    readonly Vector3[] normals;
    readonly int[] shinePart, shineIndex;
    readonly Rays shines;               // what shines by itself: for pictures, not for the light
    readonly ParallelOptions options = new() { MaxDegreeOfParallelism = Math.Max(4, Environment.ProcessorCount - 4) };
    Lamp[][] house, film, always;       // by zone

    public Baker(Model model)
    {
        this.model = model;
        parts = model.Parts.Values.ToArray();
        (rays, partOf, indexOf, normals) = Tree(mat => mat is not (Mat.Glass or Mat.Glow or Mat.Letters or Mat.Neon or Mat.Halo));
        (shines, shinePart, shineIndex, _) = Tree(mat => mat is Mat.Glow or Mat.Neon);
        Console.WriteLine($"{partOf.Length} triangles stop light, {shinePart.Length} shine");
    }

    (Rays, int[], int[], Vector3[]) Tree(Func<Mat, bool> which)
    {
        var a = new List<Vector3>(); var b = new List<Vector3>(); var c = new List<Vector3>(); var n = new List<Vector3>();
        var p = new List<int>(); var x = new List<int>();
        for (int k = 0; k < parts.Length; k++)
        {
            var part = parts[k];
            if (!which(part.Mat)) continue;
            for (int i = 0; i < part.Indices.Count; i += 3)
            {
                if (part.Hidden[i / 3] && part.Mat is not (Mat.Glow or Mat.Neon)) continue;
                Vertex va = part.Vertices[part.Indices[i]], vb = part.Vertices[part.Indices[i + 1]], vc = part.Vertices[part.Indices[i + 2]];
                a.Add(va.P); b.Add(vb.P); c.Add(vc.P); n.Add(Vector3.Normalize(Vector3.Cross(vb.P - va.P, vc.P - va.P)));
                p.Add(k); x.Add(i);
            }
        }
        if (a.Count == 0) { a.Add(new(0, -999, 0)); b.Add(new(1, -999, 0)); c.Add(new(0, -999, 1)); n.Add(Vector3.UnitY); p.Add(0); x.Add(0); }
        return (new Rays(a.ToArray(), b.ToArray(), c.ToArray()), p.ToArray(), x.ToArray(), n.ToArray());
    }

    static float Halton(int i, int b) { float f = 1f, r = 0f; while (i > 0) { f /= b; r += f * (i % b); i /= b; } return r; }
    static readonly float[] Halton2 = Enumerable.Range(1, 1024).Select(i => Halton(i, 2)).ToArray(), Halton3 = Enumerable.Range(1, 1024).Select(i => Halton(i, 3)).ToArray();

    static (Vector3 t, Vector3 b) Frame(Vector3 n)
    {
        float s = n.Z >= 0f ? 1f : -1f, a = -1f / (s + n.Z), b = n.X * n.Y * a;
        return (new Vector3(1f + s * n.X * n.X * a, s * b, -s * n.X), new Vector3(b, s + n.Y * n.Y * a, -n.Y));
    }

    public static float Luma(Vector3 c) => 0.2126f * c.X + 0.7152f * c.Y + 0.0722f * c.Z;

    /// <summary>About how much a lamp gives here, without looking at what is in between.</summary>
    static float Share(Lamp lamp, Vector3 p, Vector3 n)
    {
        var d = lamp.At - p;
        float squared = d.LengthSquared(), distance = MathF.Sqrt(squared) + 1e-4f, r = lamp.Radius;
        float facing = Vector3.Dot(d, n) / distance;
        if (facing < -r / distance) return 0f;
        float way = lamp.Shape switch
        {
            Lamp.Form.Bulb => 1f,
            Lamp.Form.Tube => 0.35f + 0.65f * MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow(Vector3.Dot(d, lamp.N) / distance, 2f))),
            Lamp.Form.Spot => Cone(lamp, d / distance),
            _ => MathF.Max(-Vector3.Dot(d, lamp.N) / distance, Vector3.Dot(d, lamp.N) < r * 0.98f ? 0.12f * r / distance : 0f),
        };
        if (way <= 0f) return 0f;
        return MathF.Max(facing, 0.12f * r / distance) * way * lamp.Strength / (squared + r * r);
    }

    static float Cone(Lamp lamp, Vector3 d)
    {
        float k = Math.Clamp((-Vector3.Dot(d, lamp.N) - lamp.Outer) / MathF.Max(1e-4f, lamp.Inner - lamp.Outer), 0f, 1f);
        return k * k * (3f - 2f * k);
    }

    /// <summary>Straight from the lamps, with soft shadows. The light, where it comes from, and the same by the third of the screen.</summary>
    (Vector3 light, Vector3 toward, Vector3 thirds) Direct(Lamp[] lamps, Vector3 p, Vector3 n, int seed, int count)
    {
        if (lamps.Length == 0) return default;
        Span<float> share = lamps.Length <= 1024 ? stackalloc float[lamps.Length] : new float[lamps.Length];
        float all = 0f;
        for (int i = 0; i < lamps.Length; i++) all += share[i] = Share(lamps[i], p, n);
        if (all <= 1e-6f) return default;
        var sum = Vector3.Zero; var toward = Vector3.Zero; var thirds = Vector3.Zero;
        float turnA = Model.Random(seed, 1), turnB = Model.Random(seed, 2), turnC = Model.Random(seed, 3);
        // Each ray to a lamp picked by how much it gives.
        int at = 0; float passed = share[0];
        for (int s = 0; s < count; s++)
        {
            float pick = (s + turnC) / count * all;
            while (passed < pick && at + 1 < lamps.Length) passed += share[++at];
            var lamp = lamps[at];
            if (share[at] <= 0f) continue;
            float u = (Halton2[s & 1023] + turnA) % 1f, v = (Halton3[s & 1023] + turnB) % 1f;
            Vector3 to;
            switch (lamp.Shape)
            {
                case Lamp.Form.Disc: { float r = MathF.Sqrt(u), a = v * MathF.Tau; to = lamp.At + lamp.U * (MathF.Cos(a) * r) + lamp.V * (MathF.Sin(a) * r); break; }
                case Lamp.Form.Panel: to = lamp.At + lamp.U * (2f * u - 1f) + lamp.V * (2f * v - 1f); break;
                case Lamp.Form.Tube: to = lamp.At + lamp.U * (2f * u - 1f); break;
                default: { float z = 2f * u - 1f, a = v * MathF.Tau, r = MathF.Sqrt(1f - z * z) * lamp.Radius; to = lamp.At + new Vector3(MathF.Cos(a) * r, z * lamp.Radius, MathF.Sin(a) * r); break; }
            }
            var d = to - p;
            float squared = d.LengthSquared(), distance = MathF.Sqrt(squared);
            if (distance < 1e-3f) continue;
            float cos = Vector3.Dot(d, n) / distance;
            if (cos <= 0f) continue;
            float way = lamp.Shape switch
            {
                Lamp.Form.Bulb => 1f,
                Lamp.Form.Tube => MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow(Vector3.Dot(d, lamp.N) / distance, 2f))),
                Lamp.Form.Spot => Cone(lamp, d / distance),
                _ => -Vector3.Dot(d, lamp.N) / distance,
            };
            if (way <= 0f || rays.Blocked(p, to)) continue;
            // Very close to a lamp a single ray would count for too much
            float value = lamp.Area * cos * way / (MathF.PI * MathF.Max(squared, 0.02f)) * (all / share[at]) / count;
            var light = lamp.Color * value;
            sum += light; toward += d / distance * Luma(light);
            if (lamp.On == Lamp.Group.Left) thirds.X += value; else if (lamp.On == Lamp.Group.Middle) thirds.Y += value; else if (lamp.On == Lamp.Group.Right) thirds.Z += value;
        }
        return (sum, toward, thirds);
    }

    (Vector3, Vector3, Vector4) Straight(Vector3 p, Vector3 n, Zone zone, int seed)
    {
        var (light, toward, _) = Direct(house[(int)zone], p, n, seed, DirectRays);
        Vector4 extra = default;
        if (film[(int)zone].Length > 0) extra = new Vector4(Direct(film[(int)zone], p, n, seed + 7919, DirectRays / 2 + 8).thirds, 0f);
        if (always[(int)zone].Length > 0) extra.W = Luma(Direct(always[(int)zone], p, n, seed + 104729, DirectRays / 3 + 8).light);
        return (light, toward, extra);
    }

    /// <summary>What the light is like where a ray ends.</summary>
    Vector3 Radiance(Vector3 p, Vector3 d, out bool behind, out Vector4 extra)
    {
        float distance = 400f;
        behind = false; extra = default;
        int hit = rays.Hit(p, d, ref distance, out float u, out float v);
        if (hit < 0) return Outside;
        if (Vector3.Dot(normals[hit], d) > 0f) { behind = true; return default; }
        return Surface(hit, p + d * distance, u, v, out extra);
    }

    Vector3 Surface(int hit, Vector3 at, float u, float v, out Vector4 extra)
    {
        var part = parts[partOf[hit]];
        int i = indexOf[hit];
        int ia = part.Indices[i], ib = part.Indices[i + 1], ic = part.Indices[i + 2];
        Vertex a = part.Vertices[ia], b = part.Vertices[ib], c = part.Vertices[ic];
        float w = 1f - u - v;
        var tint = a.Tint * w + b.Tint * u + c.Tint * v;
        var own = Albedo(part.Mat, at, a.Uv * w + b.Uv * u + c.Uv * v);
        var color = new Vector3(tint.X * own.X, tint.Y * own.Y, tint.Z * own.Z);
        // A picture with a lamp behind it
        if (part.Mat is Mat.Print or Mat.Label && tint.W < 0.02f) { extra = default; return color * 1.1f; }
        int chart = part.ChartOf[ia];
        Vector3 light;
        if (chart < 0) { light = a.Light * w + b.Light * u + c.Light * v; extra = a.Extra * w + b.Extra * u + c.Extra * v; }
        else
        {
            var map = model.Charts[chart];
            var uv = a.Uv1 * w + b.Uv1 * u + c.Uv1 * v;
            int k = Math.Clamp((int)(uv.Y * map.H), 0, map.H - 1) * map.W + Math.Clamp((int)(uv.X * map.W), 0, map.W - 1);
            light = map.Light[k]; extra = map.Extra != null ? map.Extra[k] : default;
        }
        extra *= Luma(color);
        return color * light;
    }

    (Vector3 light, Vector3 toward, Vector4 extra, float behind) Gather(Vector3 p, Vector3 n, int seed, int count)
    {
        var (t, b) = Frame(n);
        var sum = Vector3.Zero; var toward = Vector3.Zero; var more = Vector4.Zero; int behind = 0;
        float turnA = Model.Random(seed, 4), turnB = Model.Random(seed, 5);
        for (int s = 0; s < count; s++)
        {
            float r2 = (Halton2[s & 1023] + turnA) % 1f, r = MathF.Sqrt(r2), angle = ((Halton3[s & 1023] + turnB) % 1f) * MathF.Tau;
            var d = t * (r * MathF.Cos(angle)) + b * (r * MathF.Sin(angle)) + n * MathF.Sqrt(MathF.Max(0f, 1f - r2));
            var light = Radiance(p, d, out bool back, out var extra);
            if (back) behind++;
            sum += light; toward += d * Luma(light); more += extra;
        }
        return (sum * Generous / count, toward * Generous / count, more * Generous / count, behind / (float)count);
    }

    /// <summary>A long lamp is several: from close by, its middle says little about how much it gives.</summary>
    static IEnumerable<Lamp> Pieces(Lamp lamp)
    {
        if (lamp.Shape is not (Lamp.Form.Panel or Lamp.Form.Tube)) { yield return lamp; yield break; }
        float u = lamp.U.Length(), v = lamp.Shape == Lamp.Form.Panel ? lamp.V.Length() : 0f; bool alongU = u >= v; float length = 2f * MathF.Max(u, v), wide = 2f * MathF.Min(u, v);
        int count = length > 0.9f && length > wide * 3f ? (int)MathF.Ceiling(length / MathF.Max(0.7f, wide * 1.5f)) : 1;
        if (count == 1) { yield return lamp; yield break; }
        var step = (alongU ? lamp.U : lamp.V) / count;
        for (int i = 0; i < count; i++) yield return lamp.Piece(lamp.At + step * (2f * i + 1f - count), alongU ? step : lamp.U, alongU ? lamp.V : step, count);
    }

    void Sort()
    {
        Lamps = Lamps.SelectMany(Pieces).ToList();
        Lamp[][] By(Func<Lamp, bool> which) => Enum.GetValues<Zone>().Select(z => Lamps.Where(l => which(l) && (l.Zones & Lamp.Bit(z)) != 0).ToArray()).ToArray();
        house = By(l => l.On == Lamp.Group.House); film = By(l => l.On is Lamp.Group.Left or Lamp.Group.Middle or Lamp.Group.Right); always = By(l => l.On == Lamp.Group.Always);
    }

    public void Run()
    {
        var watch = Stopwatch.StartNew();
        Sort();
        foreach (var chart in model.Charts)
        {
            chart.W = Math.Max(2, (int)MathF.Round(chart.LengthU * chart.Density));
            chart.H = Math.Max(2, (int)MathF.Round(chart.LengthV * chart.Density));
            chart.Light = new Vector3[chart.W * chart.H];
            chart.Toward = new Vector3[chart.W * chart.H];
            chart.Extra = new Vector4[chart.W * chart.H];
        }
        // Everything light is worked out for: texels first, corners after.
        int texels = model.Charts.Sum(c => c.Light.Length);
        var chartOf = new int[texels]; var texelOf = new int[texels];
        for (int c = 0, i = 0; c < model.Charts.Count; c++) for (int k = 0; k < model.Charts[c].Light.Length; k++, i++) { chartOf[i] = c; texelOf[i] = k; }
        var spots = new List<(int part, int index)>();
        for (int k = 0; k < parts.Length; k++)
        {
            var part = parts[k];
            if (part.Mat is Mat.Proxy or Mat.Glow or Mat.Neon or Mat.Halo) continue;
            for (int i = 0; i < part.Vertices.Count; i++) if (part.ChartOf[i] < 0) spots.Add((k, i));
        }
        int count = texels + spots.Count;
        var where = new Vector3[count]; var facing = new Vector3[count]; var zone = new Zone[count];
        for (int i = 0; i < texels; i++)
        {
            var chart = model.Charts[chartOf[i]];
            (where[i], facing[i]) = chart.Point((texelOf[i] % chart.W + 0.5f) / chart.W, (texelOf[i] / chart.W + 0.5f) / chart.H); zone[i] = chart.Zone;
        }
        for (int i = 0; i < spots.Count; i++) { var part = parts[spots[i].part]; var v = part.Vertices[spots[i].index]; where[texels + i] = v.Probe; facing[texels + i] = v.N; zone[texels + i] = part.Zone; }

        var direct = new Vector3[count]; var directToward = new Vector3[count]; var directExtra = new Vector4[count];
        var bounced = new Vector3[count]; var bouncedToward = new Vector3[count]; var bouncedExtra = new Vector4[count]; var inside = new float[count];
        void Each(Action<int> act)
        {
            const int block = 256;
            Parallel.For(0, (count + block - 1) / block, options, b => { for (int i = b * block; i < Math.Min(count, (b + 1) * block); i++) act(i); });
        }
        Each(i => (direct[i], directToward[i], directExtra[i]) = Straight(where[i], facing[i], zone[i], i));
        Console.WriteLine($"{texels} texels and {spots.Count} corners, {Lamps.Count} lamps; from the lamps after {watch.Elapsed.TotalSeconds:0.0} s");

        void Store()
        {
            Parallel.For(0, texels, options, i => { var chart = model.Charts[chartOf[i]]; int k = texelOf[i]; chart.Light[k] = direct[i] + bounced[i]; chart.Toward[k] = directToward[i] + bouncedToward[i]; chart.Extra[k] = directExtra[i] + bouncedExtra[i]; });
            for (int i = 0; i < spots.Count; i++)
            {
                var vertices = parts[spots[i].part].Vertices;
                var v = vertices[spots[i].index]; v.Light = direct[texels + i] + bounced[texels + i]; v.Extra = directExtra[texels + i] + bouncedExtra[texels + i]; vertices[spots[i].index] = v;
            }
        }
        Store();
        for (int pass = 1; pass <= Bounces; pass++)
        {
            int n = pass == Bounces ? BounceRays : BounceRays / 2;
            Each(i => (bounced[i], bouncedToward[i], bouncedExtra[i], inside[i]) = Gather(where[i], facing[i], i, n));
            Mend(inside, direct, directToward, directExtra, bounced, bouncedToward, bouncedExtra);
            Store();
        }
        Console.WriteLine($"all light after {watch.Elapsed.TotalSeconds:0.0} s");
    }

    /// <summary>Texels that lie inside something get the light of those beside them, and the bounced light is smoothed.</summary>
    void Mend(float[] inside, Vector3[] direct, Vector3[] directToward, Vector4[] directExtra, Vector3[] bounced, Vector3[] bouncedToward, Vector4[] bouncedExtra)
    {
        var starts = new int[model.Charts.Count];
        for (int c = 1; c < starts.Length; c++) starts[c] = starts[c - 1] + model.Charts[c - 1].W * model.Charts[c - 1].H;
        Parallel.For(0, starts.Length, options, number =>
        {
            var chart = model.Charts[number];
            int w = chart.W, h = chart.H, from = starts[number];
            var good = new bool[w * h];
            for (int i = 0; i < w * h; i++) good[i] = inside[from + i] < 0.3f;
            // Smoothing: only between texels that lie open.
            var smooth = new Vector3[w * h]; var smoothToward = new Vector3[w * h]; var smoothExtra = new Vector4[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (!good[i]) continue;
                var sum = Vector3.Zero; var toward = Vector3.Zero; var extra = Vector4.Zero; float weight = 0f;
                for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int xx = x + dx, yy = y + dy;
                    if (xx < 0 || yy < 0 || xx >= w || yy >= h || !good[yy * w + xx]) continue;
                    float k = Weights[(dy + 2) * 5 + dx + 2]; int at = from + yy * w + xx;
                    sum += bounced[at] * k; toward += bouncedToward[at] * k; extra += bouncedExtra[at] * k; weight += k;
                }
                smooth[i] = sum / weight; smoothToward[i] = toward / weight; smoothExtra[i] = extra / weight;
            }
            for (int i = 0; i < w * h; i++) if (good[i]) { bounced[from + i] = smooth[i]; bouncedToward[from + i] = smoothToward[i]; bouncedExtra[from + i] = smoothExtra[i]; }
            for (int round = 0; round < 48; round++)
            {
                var fill = new List<int>();
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (good[i]) continue;
                    Vector3 a = default, b = default, c = default, d = default; Vector4 e = default, f = default; int n = 0;
                    void Take(int xx, int yy)
                    {
                        if (xx < 0 || yy < 0 || xx >= w || yy >= h || !good[yy * w + xx]) return;
                        int k = from + yy * w + xx; a += direct[k]; b += directToward[k]; c += bounced[k]; d += bouncedToward[k]; e += directExtra[k]; f += bouncedExtra[k]; n++;
                    }
                    Take(x - 1, y); Take(x + 1, y); Take(x, y - 1); Take(x, y + 1);
                    if (n == 0) continue;
                    int to = from + i;
                    direct[to] = a / n; directToward[to] = b / n; bounced[to] = c / n; bouncedToward[to] = d / n; directExtra[to] = e / n; bouncedExtra[to] = f / n;
                    fill.Add(i);
                }
                if (fill.Count == 0) break;
                foreach (int i in fill) good[i] = true;
            }
        });
    }

    static readonly float[] Weights = Enumerable.Range(0, 25).Select(i => MathF.Exp(-((i % 5 - 2) * (i % 5 - 2) + (i / 5 - 2) * (i / 5 - 2)) / 2.6f)).ToArray();

    /// <summary>A picture of the place as it will look, roughly: for checking, and for what floors mirror.</summary>
    public Vector3 Look(Vector3 from, Vector3 direction, float film = 0f)
    {
        var light = Vector3.Zero;
        for (int step = 0; step < 6; step++)
        {
            float near = 400f, far = 400f;
            int shine = shines.Hit(from, direction, ref near, out float su, out float sv);
            int hit = rays.Hit(from, direction, ref far, out float u, out float v);
            if (shine >= 0 && near < far + 0.002f)
            {
                var part = parts[shinePart[shine]]; int i = shineIndex[shine];
                Vertex a = part.Vertices[part.Indices[i]], b = part.Vertices[part.Indices[i + 1]], c = part.Vertices[part.Indices[i + 2]];
                float w = 1f - su - sv; var tint = a.Tint * w + b.Tint * su + c.Tint * sv; var uv = a.Uv * w + b.Uv * su + c.Uv * sv;
                if (part.Mat == Mat.Neon && Letter != null && Letter(uv) < 0.5f) { from += direction * (near + 0.003f); continue; }
                float strength = part.Mat == Mat.Glow ? MathF.Max(0.02f, uv.Y) : 1.6f; int kind = (int)MathF.Round(tint.W * 255f / 2f); if (film > 0f && kind == (int)Shine.House) strength *= 0.02f; if (film > 0f && kind == (int)Shine.Aisle) strength *= 0.4f;
                return new Vector3(tint.X, tint.Y, tint.Z) * strength;
            }
            if (hit < 0) return light + Outside;
            if (Vector3.Dot(normals[hit], direction) > 0f) return light;
            var seen = Surface(hit, from + direction * far, u, v, out var extra);
            return light + seen * (film > 0f ? 0.03f : 1f) + new Vector3((extra.X + extra.Y + extra.Z) * film) + new Vector3(1f, 0.74f, 0.46f) * (extra.W * (film > 0f ? 0.5f : 1f));
        }
        return light;
    }

    /// <summary>The light that reaches a place in the air, by kind (see <see cref="Air"/>), and how much of what is around it is seen from inside.</summary>
    public Vector4[] InTheAir(Vector3 p, Zone zone, int seed, out float inside)
    {
        const int kinds = 7; var sum = new Vector4[kinds]; inside = 0f;
        for (int side = 0; side < 6; side++)
        {
            var n = Vector3.Zero; n[side / 2] = side % 2 == 0 ? 1f : -1f;
            var (light, _, extra) = Straight(p, n, zone, seed + side * 131);
            var (more, _, moreExtra, behind) = Gather(p, n, seed + side * 37, Math.Max(BounceRays, 256));
            light += more; extra += moreExtra; inside += behind / 6f;
            for (int k = 0; k < kinds; k++)
            {
                float value = k < 3 ? light[k] : extra[k - 3];
                sum[k] += new Vector4(n * (value / 2f), value / 6f);
            }
        }
        return sum;
    }

    /// <summary>For finding out where a light or a shadow comes from: what is hit from an eye, which lamps reach that place, and what is in the way of the others.</summary>
    public void Ask(Vector3 eye, Vector3 direction, Zone zone)
    {
        if (house == null) Sort();
        float far = 400f; int hit = rays.Hit(eye, direction, ref far, out _, out _);
        if (hit < 0) { Console.WriteLine("nothing there"); return; }
        var p = eye + direction * far; var n = normals[hit]; if (Vector3.Dot(n, direction) > 0f) n = -n; p += n * 0.004f;
        Console.WriteLine($"{parts[partOf[hit]].Name} at {p.X:0.00},{p.Y:0.00},{p.Z:0.00} facing {n.X:0.0},{n.Y:0.0},{n.Z:0.0}, chart {parts[partOf[hit]].ChartOf[parts[partOf[hit]].Indices[indexOf[hit]]]}");
        foreach (var (lamp, share) in house[(int)zone].Select(l => (l, Share(l, p, n))).OrderByDescending(x => x.Item2).Take(16))
        {
            float distance = Vector3.Distance(p, lamp.At); float to = distance - 0.02f; int block = rays.Hit(p, Vector3.Normalize(lamp.At - p), ref to, out _, out _);
            int open = 0; for (int s = 0; s < 64; s++) { float a = Halton2[s] * MathF.Tau, r = MathF.Sqrt(Halton3[s]); var q = lamp.Shape is Lamp.Form.Bulb or Lamp.Form.Spot ? lamp.At + new Vector3(MathF.Cos(a), 0f, MathF.Sin(a)) * (r * lamp.Radius) : lamp.At + lamp.U * (r * MathF.Cos(a)) + lamp.V * (r * MathF.Sin(a)); if (!rays.Blocked(p, q)) open++; }
            Console.WriteLine($"  {share:0.0000} {lamp.Shape} at {lamp.At.X:0.0},{lamp.At.Y:0.0},{lamp.At.Z:0.0} r {lamp.Radius:0.00}, {distance:0.0} m, open {open}/64{(block >= 0 && to < distance - 0.05f ? ", first in the way: " + parts[partOf[block]].Name + $" {to:0.00} m off" : "")}");
        }
    }

    /// <summary>The light on something small, from the house lights.</summary>
    public Vector3 Lit(Vector3 p, Vector3 n, Zone zone) => Direct(house[(int)zone], p, n, 7, 256).light + Gather(p, n, 7, 256).light;
}

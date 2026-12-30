using System.Diagnostics;
using System.Numerics;

/// <summary>The three parts of the cinema that are drawn, lit and hidden each for itself.</summary>
enum Zone { Street, Lobby, Hall }

/// <summary>What a surface is made of. Each is one material, and so one draw call for each zone.</summary>
enum Mat
{
    Stone, Brick, Asphalt, Paving, Terrazzo, Marble, Noir, Plaster, Carpet, Pile, Damask, Velvet, Leather, Walnut, Paint, Brass, Print,
    /// <summary>Prints too, but the small ones: labels, boxes, what stands in the shops.</summary>
    Label,
    /// <summary>Lamps, screens, stars: shines by itself. The tint's alpha says how (see <see cref="Shine"/>).</summary>
    Glow,
    /// <summary>Letters from distances to their edge: painted ones, and neon that shines.</summary>
    Letters, Neon,
    /// <summary>A soft glow laid over what is behind it.</summary>
    Halo,
    Glass, Proxy,
}

/// <summary>What something that shines does.</summary>
enum Shine { Steady, Chase, Flicker, Twinkle, House, Aisle, Blink, Arcade }

struct Vertex
{
    public Vector3 P, N;
    public Vector4 T;           // along the texture's u; w is the way v goes
    public Vector2 Uv, Uv1;     // texture, light map
    public Vector4 Tint;        // linear; w scales the gloss
    public Vector3 Light;       // for what is not in the light map
    public Vector4 Extra;       // the same, from the film: left, middle and right of the screen, and lights that never go out
    public Vector3 Probe;       // where that light is measured
    public int Number;          // set for what the game can take away one by one (see Model.Number)
}

/// <summary>A piece of the light map: a corner, two edges, and how many texels to a metre. Or bent, around <see cref="Bend"/>.</summary>
sealed class Chart
{
    public string Name;
    public Zone Zone;
    /// <summary>For what is not flat: the place and the way it faces, by how far along and across (0 to 1).</summary>
    public Func<float, float, (Vector3 P, Vector3 N)> Bend;
    public Vector3 O, U, V, N;          // U and V are unit vectors
    public float LengthU, LengthV, Density;
    public float Lift = 0.02f;          // light is measured this far in front of it
    public bool Turned;                 // lies on its side in the map
    public int W, H, X, Y;              // in the map, without the border
    public Vector3[] Light, Toward;     // light, and where it comes from (length: how much from there)
    public Vector4[] Extra;             // from the film, and from lights that never go out

    public Vector2 Local(Vector3 p) => new((Vector3.Dot(p - O, U)) / LengthU, (Vector3.Dot(p - O, V)) / LengthV);
    public (Vector3 P, Vector3 N) Point(float u, float v)
    {
        if (Bend == null) return (O + U * (u * LengthU) + V * (v * LengthV) + N * Lift, N);
        var (p, n) = Bend(u, v);
        return (p + n * Lift, n);
    }
}

sealed class Part
{
    public readonly Mat Mat;
    public readonly Zone Zone;
    /// <summary>Set for what is a thing of its own in the game, because it moves.</summary>
    public readonly string Own;
    public readonly List<Vertex> Vertices = new();
    public readonly List<int> Indices = new();
    public readonly List<bool> Hidden = new();      // per triangle: does not stop light
    public readonly List<int> ChartOf = new();      // per corner; -1: light in the corner
    public readonly List<int> Made = new();         // per triangle, while checking: by which line (Model.Lines)
    public Part(Zone zone, Mat mat, string own) { Zone = zone; Mat = mat; Own = own; }
    public string Name => (Own ?? Zone.ToString()) + "-" + Mat;
}

/// <summary>Modelling. Metres, Unity's axes: x to the right, y up, z away.</summary>
sealed class Model
{
    public readonly Dictionary<(Zone, Mat, string), Part> Parts = new();
    public readonly List<Chart> Charts = new();
    /// <summary>What a thing of its own turns or moves around.</summary>
    public readonly Dictionary<string, Vector3> Pivots = new();
    /// <summary>Points the game needs: where a sound comes from, where letters go.</summary>
    public readonly List<(string name, Vector3 at, Vector3 towards, Vector4 size)> Places = new();
    /// <summary>The letters the game puts up itself, on the marquee: where in the picture, and their size where a capital is 1 high.</summary>
    public readonly List<(char letter, Vector4 uv, float lead, float drop, float width, float height, float advance)> Glyphs = new();

    /// <summary>How many metres one repeat of each texture covers.</summary>
    public static readonly Dictionary<Mat, float> Tile = new()
    {
        [Mat.Stone] = 2.4f, [Mat.Brick] = 2.4f, [Mat.Asphalt] = 3f, [Mat.Paving] = 2.4f, [Mat.Terrazzo] = 0.6f, [Mat.Marble] = 2f, [Mat.Noir] = 1.8f, [Mat.Plaster] = 1.5f,
        [Mat.Carpet] = 2.4f, [Mat.Pile] = 0.8f, [Mat.Damask] = 1.2f, [Mat.Velvet] = 0.35f, [Mat.Leather] = 0.8f, [Mat.Walnut] = 1.6f, [Mat.Paint] = 1f, [Mat.Brass] = 0.5f, [Mat.Print] = 1f, [Mat.Label] = 1f,
        [Mat.Glow] = 1f, [Mat.Letters] = 1f, [Mat.Neon] = 1f, [Mat.Halo] = 1f, [Mat.Glass] = 1f, [Mat.Proxy] = 1f,
    };

    public Zone Zone;
    public string Own;
    /// <summary>While set, what is made can be left out in the game by this number, though it is part of a larger mesh.</summary>
    public int Number;
    public Mat Mat = Mat.Paint;
    public Vector4 Tint = Vector4.One;
    public Chart Chart;                 // set: goes to the light map, else its light is kept in the vertices
    public bool LetsLightBy;            // set: casts no shadow in the bake
    public float Split = 1.4f;          // longest edge of something with its light in the vertices
    public float Fineness = 1f;         // how finely round things are made: 1 to be seen from close by, less for what is only seen from afar
    public Vector2? OwnUv;              // set: every corner gets this instead of a place on the texture. What shines: its phase, and how bright

    /// <summary>From here on things shine.</summary>
    public void Shining(Vector4 color, float strength, Shine shine = Shine.Steady, float phase = 0f)
    {
        Mat = Mat.Glow; Chart = null; Tint = Kind(color, shine); OwnUv = new Vector2(phase, strength);
    }

    public static Vector4 Kind(Vector4 color, Shine shine) => new(color.X, color.Y, color.Z, 2f * (int)shine / 255f);

    /// <summary>A soft glow that always looks at you, or only from the front of what it belongs to.</summary>
    public void Halo(Vector3 at, float radius, Vector4 color, float strength, Shine shine = Shine.Steady, float phase = 0f, Vector3 facing = default)
    {
        var (mat, own) = (Mat, Own); Mat = Mat.Halo;
        var part = Part; int first = part.Vertices.Count;
        for (int i = 0; i < 4; i++)
        {
            part.Vertices.Add(new Vertex { P = at, N = facing, T = new Vector4(1f, 0f, 0f, 1f), Uv = new Vector2(i is 1 or 2 ? 1f : -1f, i >= 2 ? 1f : -1f), Tint = Kind(color, shine), Light = new Vector3(radius, phase, strength), Uv1 = new Vector2(-1f, -1f), Probe = at });
            part.ChartOf.Add(-1);
        }
        foreach (int i in new[] { 0, 2, 1, 0, 3, 2 }) part.Indices.Add(first + i);
        part.Hidden.Add(true); part.Hidden.Add(true);
        Mat = mat; Own = own;
    }

    /// <summary>While checking: remember which line of the builders each triangle comes from.</summary>
    public bool Traced;
    public readonly List<string> Lines = new();
    readonly Dictionary<(IntPtr, int, IntPtr, int), int> known = new(); int line;

    /// <summary>While counting: how many triangles each of the builders' methods is behind.</summary>
    public Dictionary<(Zone, string), int> Counts; string[] behind = []; readonly Dictionary<string, string[]> stacks = new();

    void Trace()
    {
        if (Counts != null)
        {
            var names = new List<string>(); var key = new System.Text.StringBuilder(); foreach (var f in new StackTrace(2, false).GetFrames()) { var method = f.GetMethod(); var t = method?.DeclaringType; while (t?.DeclaringType != null) t = t.DeclaringType; if (t == null || !typeof(Builder).IsAssignableFrom(t)) continue; string name = method.Name; if (name.StartsWith('<')) { int g = name.IndexOf("g__"), bar = name.IndexOf('|'); name = name[1..name.IndexOf('>')] + (g > 0 ? "." + name[(g + 3)..bar] : ""); } if (!names.Contains(name)) names.Add(name); }
            behind = names.ToArray(); return;
        }
        if (!Traced) return;
        static Type Outer(StackFrame f) { var t = f.GetMethod()?.DeclaringType; while (t?.DeclaringType != null) t = t.DeclaringType; return t; }
        static bool Ours(StackFrame f) { var t = Outer(f); return t != null && typeof(Builder).IsAssignableFrom(t); }
        var frames = new StackTrace(2, false).GetFrames(); int one = Array.FindIndex(frames, Ours), two = Array.FindIndex(frames, f => Ours(f) && Outer(f) != typeof(Builder)); if (one < 0) { line = -1; return; }
        (IntPtr, int) Key(int i) => i < 0 ? default : (frames[i].GetMethod().MethodHandle.Value, frames[i].GetNativeOffset()); var (a, b) = Key(one); var (c, d) = two == one ? default : Key(two);
        if (known.TryGetValue((a, b, c, d), out line)) return;
        var full = new StackTrace(2, true).GetFrames(); string Say(int i) => Path.GetFileName(full[i].GetFileName()) + ":" + full[i].GetFileLineNumber() + ":" + full[i].GetFileColumnNumber();
        Lines.Add(Say(one) + (two >= 0 && two != one ? " by " + Say(two) : "")); known[(a, b, c, d)] = line = Lines.Count - 1;
    }

    Part Part => Parts.TryGetValue((Zone, Mat, Own), out var part) ? part : Parts[(Zone, Mat, Own)] = new Part(Zone, Mat, Own);

    public Chart NewChart(string name, Vector3 origin, Vector3 u, Vector3 v, Vector3 normal, float density)
    {
        var chart = new Chart
        {
            Name = name, Zone = Zone, O = origin, U = Vector3.Normalize(u), V = Vector3.Normalize(v), N = Vector3.Normalize(normal),
            LengthU = u.Length(), LengthV = v.Length(), Density = density,
        };
        Charts.Add(chart);
        return chart;
    }

    /// <summary>For something bent: how long it is both ways, and where its points are.</summary>
    public Chart NewBent(string name, float lengthU, float lengthV, float density, Func<float, float, (Vector3 P, Vector3 N)> bend)
    {
        var chart = new Chart { Name = name, Zone = Zone, LengthU = lengthU, LengthV = lengthV, Density = density, Bend = bend, N = bend(0.5f, 0.5f).N };
        Charts.Add(chart);
        return chart;
    }

    // ---- polygons ----

    /// <summary>A corner with its own normal and texture coordinate, and on a bent piece of the light map its place there.</summary>
    public readonly record struct Corner(Vector3 P, Vector3 N, Vector2 Uv, Vector2 Map = default);

    static Vector4 Tangent(Vector3 a, Vector3 b, Vector3 c, Vector2 ta, Vector2 tb, Vector2 tc, Vector3 n)
    {
        Vector3 e1 = b - a, e2 = c - a;
        Vector2 d1 = tb - ta, d2 = tc - ta;
        float det = d1.X * d2.Y - d2.X * d1.Y;
        if (MathF.Abs(det) < 1e-12f) { var any = MathF.Abs(n.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX; return new Vector4(Vector3.Normalize(Vector3.Cross(any, n)), 1f); }
        Vector3 t = (e1 * d2.Y - e2 * d1.Y) / det, bt = (e2 * d1.X - e1 * d2.X) / det;
        t = Vector3.Normalize(t - n * Vector3.Dot(n, t));
        // Unity: bitangent = cross(normal, tangent) * w
        return new Vector4(t, Vector3.Dot(Vector3.Cross(n, t), bt) < 0f ? -1f : 1f);
    }

    int Put(Corner c, Vector4 tangent, Vector3 middle)
    {
        var part = Part;
        if (!float.IsFinite(c.P.X + c.P.Y + c.P.Z) || !float.IsFinite(c.N.X + c.N.Y + c.N.Z)) throw new InvalidOperationException($"{part.Name}: a corner at {c.P} facing {c.N}");
        var v = new Vertex { P = c.P, N = c.N, T = tangent, Uv = OwnUv ?? c.Uv, Tint = Tint, Light = Vector3.One, Uv1 = new Vector2(-1f, -1f), Number = Number };
        if (Chart != null) v.Uv1 = Chart.Bend != null ? c.Map : Chart.Local(c.P);
        v.Probe = Vector3.Lerp(c.P, middle, 0.06f) + c.N * 0.012f;
        part.Vertices.Add(v);
        return part.Vertices.Count - 1;
    }

    Chart lastChart; int lastNumber;

    void Mark(int count)
    {
        if (Chart != null && Chart != lastChart) { lastChart = Chart; lastNumber = Charts.IndexOf(Chart); }
        int chart = Chart == null ? -1 : lastNumber;
        var list = Part.ChartOf;
        for (int i = 0; i < count; i++) list.Add(chart);
    }

    /// <summary>Four corners in order around the edge, seen from the side <paramref name="out"/> points to.</summary>
    public void Quad(Corner a, Corner b, Corner c, Corner d, Vector3 @out)
    {
        Trace(); if (Vector3.Dot(Vector3.Cross(b.P - a.P, c.P - a.P) + Vector3.Cross(c.P - a.P, d.P - a.P), @out) < 0f) (b, d) = (d, b);
        var middle = (a.P + b.P + c.P + d.P) / 4f;
        int nu = 1, nv = 1;
        if (Chart == null && Split > 0f)
        {
            nu = Math.Max(1, (int)MathF.Ceiling(MathF.Max((b.P - a.P).Length(), (c.P - d.P).Length()) / Split - 0.001f));
            nv = Math.Max(1, (int)MathF.Ceiling(MathF.Max((d.P - a.P).Length(), (c.P - b.P).Length()) / Split - 0.001f));
        }
        var tangent = Tangent(a.P, b.P, c.P, a.Uv, b.Uv, c.Uv, Vector3.Normalize(a.N + b.N + c.N + d.N));
        var part = Part;
        int first = part.Vertices.Count;
        for (int j = 0; j <= nv; j++)
        for (int i = 0; i <= nu; i++)
        {
            float s = i / (float)nu, t = j / (float)nv;
            Corner Mix(Corner p, Corner q, float k) => new(Vector3.Lerp(p.P, q.P, k), Vector3.Lerp(p.N, q.N, k), Vector2.Lerp(p.Uv, q.Uv, k), Vector2.Lerp(p.Map, q.Map, k));
            var corner = Mix(Mix(a, b, s), Mix(d, c, s), t);
            corner = corner with { N = Vector3.Normalize(corner.N) };
            Put(corner, tangent, middle);
        }
        Mark((nu + 1) * (nv + 1));
        for (int j = 0; j < nv; j++)
        for (int i = 0; i < nu; i++)
        {
            int k = first + j * (nu + 1) + i, up = k + nu + 1;
            Triangle(k, k + 1, up + 1);
            Triangle(k, up + 1, up);
        }
    }

    void Triangle(int a, int b, int c)
    {
        var part = Part;
        var va = part.Vertices[a].P; var vb = part.Vertices[b].P; var vc = part.Vertices[c].P;
        if (Vector3.Cross(vb - va, vc - va).LengthSquared() < 1e-14f) return;
        part.Indices.Add(a); part.Indices.Add(b); part.Indices.Add(c);
        part.Hidden.Add(LetsLightBy); if (Traced) part.Made.Add(line);
        if (Counts != null) foreach (var name in behind) { Counts.TryGetValue((Zone, name), out int was); Counts[(Zone, name)] = was + 1; }
    }

    /// <summary>For thin things seen from both sides, since only fronts are drawn: builds them, and then the same once more facing the other way.</summary>
    public void BothSides(Action build)
    {
        var before = Parts.ToDictionary(p => p.Key, p => (p.Value.Vertices.Count, p.Value.Indices.Count)); build();
        foreach (var (key, part) in Parts)
        {
            if (part.Mat is Mat.Halo or Mat.Letters or Mat.Neon or Mat.Glass) continue;
            var (vertex, index) = before.GetValueOrDefault(key); int vertices = part.Vertices.Count, indices = part.Indices.Count, further = vertices - vertex;
            if (indices == index) continue;
            for (int i = vertex; i < vertices; i++) { var v = part.Vertices[i]; v.Probe -= v.N * 0.024f; v.N = -v.N; v.T.W = -v.T.W; v.Uv1 = new Vector2(-1f, -1f); part.Vertices.Add(v); part.ChartOf.Add(-1); }
            for (int i = index; i < indices; i += 3) { part.Indices.Add(part.Indices[i] + further); part.Indices.Add(part.Indices[i + 2] + further); part.Indices.Add(part.Indices[i + 1] + further); part.Hidden.Add(part.Hidden[i / 3]); if (Traced) part.Made.Add(part.Made[i / 3]); }
        }
    }

    /// <summary>Texture coordinates in metres, looking straight at the side a surface faces.</summary>
    public Vector2 Project(Vector3 p, Vector3 n)
    {
        float k = 1f / Tile[Mat];
        float x = MathF.Abs(n.X), y = MathF.Abs(n.Y), z = MathF.Abs(n.Z);
        if (y >= x && y >= z) return new Vector2(p.X, p.Z) * k;
        if (x >= z) return new Vector2(n.X > 0f ? p.Z : -p.Z, p.Y) * k;
        return new Vector2(n.Z > 0f ? -p.X : p.X, p.Y) * k;
    }

    /// <summary>A flat four-cornered surface.</summary>
    public void Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
    {
        var n = Vector3.Normalize(normal);
        Quad(new(a, n, Project(a, n)), new(b, n, Project(b, n)), new(c, n, Project(c, n)), new(d, n, Project(d, n)), n);
    }

    /// <summary>A flat rectangle with a picture on it: from its lower left corner, seen from the front.</summary>
    public void Picture(Vector3 lowerLeft, Vector3 right, Vector3 up, Vector4 uv)
    {
        var n = Vector3.Normalize(Vector3.Cross(up, right));
        Vector3 a = lowerLeft, b = a + up, c = b + right, d = a + right;
        Quad(new(a, n, new(uv.X, uv.Y)), new(b, n, new(uv.X, uv.W)), new(c, n, new(uv.Z, uv.W)), new(d, n, new(uv.Z, uv.Y)), n);
    }

    // ---- solids ----

    [Flags] public enum Side { None = 0, Left = 1, Right = 2, Bottom = 4, Top = 8, Back = 16, Front = 32, All = 63 }

    /// <summary>A box, with its edges cut off by <paramref name="bevel"/>: real ones catch the light there.</summary>
    public void Box(Vector3 p, Vector3 q, float bevel = 0f, Side sides = Side.All)
    {
        Vector3 min = Vector3.Min(p, q), max = Vector3.Max(p, q);
        Oriented((min + max) / 2f, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, (max - min) / 2f, bevel, sides, true);
    }

    /// <summary>A box along any three axes at right angles. <paramref name="h"/>: half its size along each.</summary>
    public void Oriented(Vector3 centre, Vector3 ax, Vector3 ay, Vector3 az, Vector3 h, float bevel = 0f, Side sides = Side.All, bool world = false)
    {
        bevel = Fineness < 0.75f && bevel < 0.02f ? 0f : MathF.Min(bevel, 0.45f * MathF.Min(h.X, MathF.Min(h.Y, h.Z)) * 2f);
        Vector3 At(float x, float y, float z) => centre + ax * x + ay * y + az * z;
        Span<(Side side, int axis, int sign)> faces = [(Side.Left, 0, -1), (Side.Right, 0, 1), (Side.Bottom, 1, -1), (Side.Top, 1, 1), (Side.Back, 2, -1), (Side.Front, 2, 1)];
        float[] half = [h.X, h.Y, h.Z];
        Vector3[] axes = [ax, ay, az];
        float tile = 1f / Tile[Mat];
        // The texture runs along the longest side.
        int longest = h.X >= h.Y && h.X >= h.Z ? 0 : h.Y >= h.Z ? 1 : 2;
        foreach (var (side, axis, sign) in faces)
        {
            if ((sides & side) == 0) continue;
            int u = (axis + 1) % 3, v = (axis + 2) % 3;
            if (v == longest) (u, v) = (v, u);
            var n = axes[axis] * sign;
            float hu = half[u] - bevel, hv = half[v] - bevel;
            Corner Make(float s, float t)
            {
                float[] c = new float[3]; c[axis] = sign * half[axis]; c[u] = s * hu; c[v] = t * hv;
                var at = At(c[0], c[1], c[2]);
                return new Corner(at, n, world ? Project(at, n) : new Vector2((c[u] + half[u]) * tile + centre.X * 0.37f + centre.Z * 0.21f, (c[v] + half[v]) * tile + axis * 0.31f + centre.Y * 0.43f));
            }
            Quad(Make(-1, -1), Make(1, -1), Make(1, 1), Make(-1, 1), n);
        }
        if (bevel <= 0f) return;
        // Twelve edges. Their normals are the faces' own, so the edge looks round.
        float split = Split; 
        for (int axis = 0; axis < 3; axis++)
        {
            int u = (axis + 1) % 3, v = (axis + 2) % 3;
            foreach (int su in new[] { -1, 1 })
            foreach (int sv in new[] { -1, 1 })
            {
                Side One(int a, int s) => a switch { 0 => s < 0 ? Side.Left : Side.Right, 1 => s < 0 ? Side.Bottom : Side.Top, _ => s < 0 ? Side.Back : Side.Front };
                if ((sides & One(u, su)) == 0 || (sides & One(v, sv)) == 0) continue;
                Vector3 nu = axes[u] * su, nv = axes[v] * sv;
                Corner Make(int end, bool onU)
                {
                    float[] c = new float[3];
                    c[axis] = end * (half[axis] - bevel);
                    c[u] = su * (onU ? half[u] : half[u] - bevel);
                    c[v] = sv * (onU ? half[v] - bevel : half[v]);
                    var at = At(c[0], c[1], c[2]);
                    var n = onU ? nu : nv;
                    return new Corner(at, n, world ? Project(at, nu) : new Vector2((c[axis] + half[axis]) * tile, (onU ? 0f : bevel) * tile));
                }
                Quad(Make(-1, true), Make(1, true), Make(1, false), Make(-1, false), nu + nv);
            }
        }
        foreach (int sx in new[] { -1, 1 })
        foreach (int sy in new[] { -1, 1 })
        foreach (int sz in new[] { -1, 1 })
        {
            if ((sides & (sx < 0 ? Side.Left : Side.Right)) == 0 || (sides & (sy < 0 ? Side.Bottom : Side.Top)) == 0 || (sides & (sz < 0 ? Side.Back : Side.Front)) == 0) continue;
            Vector3 X = At(sx * h.X, sy * (h.Y - bevel), sz * (h.Z - bevel)), Y = At(sx * (h.X - bevel), sy * h.Y, sz * (h.Z - bevel)), Z = At(sx * (h.X - bevel), sy * (h.Y - bevel), sz * h.Z);
            Three(new(X, ax * sx, default), new(Y, ay * sy, default), new(Z, az * sz, default), ax * sx + ay * sy + az * sz);
        }
    }

    public void Three(Corner a, Corner b, Corner c, Vector3 @out)
    {
        Trace(); if (Vector3.Dot(Vector3.Cross(b.P - a.P, c.P - a.P), @out) < 0f) (b, c) = (c, b);
        var middle = (a.P + b.P + c.P) / 3f;
        var tangent = Tangent(a.P, b.P, c.P, a.Uv, b.Uv, c.Uv, Vector3.Normalize(@out));
        int first = Put(a, tangent, middle);
        Put(b, tangent, middle);
        Put(c, tangent, middle);
        Mark(3);
        Triangle(first, first + 1, first + 2);
    }

    /// <summary>A straight bar from one point to another, w wide and h high.</summary>
    public void Beam(Vector3 from, Vector3 to, float w, float h, float bevel = 0f, bool ends = true)
    {
        var (along, side, up) = Axes(to - from);
        Oriented((from + to) / 2f, side, up, along, new Vector3(w / 2f, h / 2f, (to - from).Length() / 2f), bevel, ends ? Side.All : Side.All & ~(Side.Back | Side.Front));
    }

    public static (Vector3 along, Vector3 side, Vector3 up) Axes(Vector3 direction)
    {
        var along = Vector3.Normalize(direction);
        var help = MathF.Abs(along.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;
        var side = Vector3.Normalize(Vector3.Cross(help, along));
        return (along, side, Vector3.Cross(along, side));
    }

    /// <summary>A flat outline (around the edge, in side/up coordinates) pulled out from one point to another: rolled steel, mouldings.</summary>
    public void Extrude(Vector3 from, Vector3 to, Vector3 side, Vector3 up, Vector2[] outline, bool closed = true)
    {
        float area = 0f;
        for (int i = 0; i < outline.Length; i++) { var p = outline[i]; var q = outline[(i + 1) % outline.Length]; area += p.X * q.Y - q.X * p.Y; }
        float tile = 1f / Tile[Mat], length = (to - from).Length(), around = 0f;
        for (int i = 0; i < outline.Length; i++)
        {
            if (!closed && i == outline.Length - 1) break;
            var p = outline[i]; var q = outline[(i + 1) % outline.Length];
            var edge = q - p;
            var n2 = Vector2.Normalize(new Vector2(edge.Y, -edge.X)) * (area >= 0f ? 1f : -1f);
            var n = side * n2.X + up * n2.Y;
            Vector3 a = from + side * p.X + up * p.Y, b = from + side * q.X + up * q.Y, c = to + side * q.X + up * q.Y, d = to + side * p.X + up * p.Y;
            float v0 = around * tile, v1 = (around + edge.Length()) * tile;
            around += edge.Length();
            Quad(new(a, n, new(0f, v0)), new(b, n, new(0f, v1)), new(c, n, new(length * tile, v1)), new(d, n, new(length * tile, v0)), n);
        }
    }

    /// <summary>So many sides, or as many fewer as is good enough here.</summary>
    public int Sides(int n, int least) => Fineness >= 1f || n <= least ? n : Math.Max(least, (int)MathF.Round(n * Fineness));

    /// <summary>The points of a line without those that make no difference of more than so much. A point given twice stays twice.</summary>
    public static List<Vector3> Needed(IReadOnlyList<Vector3> p, float within)
    {
        var kept = new bool[p.Count]; kept[0] = kept[^1] = true;
        void Between(int a, int b)
        {
            if (b - a < 2) return; float worst = within; int at = -1; var d = p[b] - p[a]; float l = d.LengthSquared();
            for (int i = a + 1; i < b; i++) { var o = p[i] - p[a]; float t = l < 1e-14f ? 0f : Math.Clamp(Vector3.Dot(o, d) / l, 0f, 1f), off = (o - d * t).Length(); if (off > worst) { worst = off; at = i; } }
            if (at < 0) return; kept[at] = true; Between(a, at); Between(at, b);
        }
        Between(0, p.Count - 1);
        for (int i = 1; i < p.Count; i++) if ((p[i] - p[i - 1]).LengthSquared() < 1e-14f && kept[i] != kept[i - 1]) kept[i] = kept[i - 1] = true;
        return Enumerable.Range(0, p.Count).Where(i => kept[i]).Select(i => p[i]).ToList();
    }

    /// <summary>A round bar or pipe along a path. Closed: back to where it began.</summary>
    public void Tube(IReadOnlyList<Vector3> path, float radius, int sides = 8, bool closed = false, bool caps = false)
    {
        if (Fineness < 1f)
        {
            sides = Sides(sides, sides > 6 ? 5 : 4); float within = radius * (1f - Fineness) * 0.8f;
            if (closed) { int half = path.Count / 2; var there = Needed(path.Take(half + 1).ToList(), within); var back = Needed(path.Skip(half).Append(path[0]).ToList(), within); path = there.Concat(back.Skip(1).SkipLast(1)).ToList(); }
            else if (path.Count > 2) path = Needed(path, within);
        }
        int count = path.Count, rings = closed ? count + 1 : count;
        var corners = new Corner[rings, sides + 1];
        float tile = 1f / Tile[Mat], gone = 0f;
        Vector3 up = default, was = default;
        for (int i = 0; i < rings; i++)
        {
            var here = path[i % count];
            Vector3 comes = closed || i > 0 ? Vector3.Normalize(here - path[(i - 1 + count) % count]) : default, goes = closed || i < count - 1 ? Vector3.Normalize(path[(i + 1) % count] - here) : comes;
            if (comes == default) comes = goes;
            var along = comes + goes; along = along.LengthSquared() < 1e-6f ? goes : Vector3.Normalize(along);
            // The way up is turned with the path, never just flattened: at a corner it can point along it
            if (i == 0) up = Axes(along).up;
            else { var axis = Vector3.Cross(was, along); float sin = axis.Length(), cos = Vector3.Dot(was, along); if (sin > 1e-6f) { axis /= sin; up = up * cos + Vector3.Cross(axis, up) * sin + axis * (Vector3.Dot(axis, up) * (1f - cos)); } up = Vector3.Normalize(up - along * Vector3.Dot(up, along)); }
            was = along;
            var side = Vector3.Normalize(Vector3.Cross(up, along));
            // Cut slantwise at a corner it is wider towards the inside and the outside
            var bend = goes - comes; bend -= along * Vector3.Dot(bend, along); float wider = 0f; if (bend.LengthSquared() > 1e-8f) { bend = Vector3.Normalize(bend); wider = 1f / MathF.Max(0.45f, Vector3.Dot(along, goes)) - 1f; }
            if (i > 0) gone += (here - path[(i - 1) % count]).Length();
            for (int k = 0; k <= sides; k++)
            {
                float a = MathF.Tau * k / sides;
                var n = side * MathF.Cos(a) + up * MathF.Sin(a);
                corners[i, k] = new Corner(here + (n + bend * (Vector3.Dot(n, bend) * wider)) * radius, n, new Vector2(gone * tile, k / (float)sides * MathF.Tau * radius * tile));
            }
        }
        for (int i = 0; i + 1 < rings; i++)
        for (int k = 0; k < sides; k++)
            Quad(corners[i, k], corners[i, k + 1], corners[i + 1, k + 1], corners[i + 1, k], corners[i, k].N + corners[i, k + 1].N);
        if (!caps || closed) return;
        foreach (int end in new[] { 0, rings - 1 })
        {
            var n = Vector3.Normalize(end == 0 ? path[0] - path[1] : path[^1] - path[^2]);
            for (int k = 1; k + 1 < sides; k++) Three(corners[end, 0] with { N = n }, corners[end, k] with { N = n }, corners[end, k + 1] with { N = n }, n);
        }
    }

    public void Rod(Vector3 from, Vector3 to, float radius, int sides = 8, bool caps = false) => Tube([from, to], radius, sides, false, caps);

    /// <summary>An outline (distance from the axis, height) turned around an axis. Smooth, unless a step of it is marked sharp by being given twice.</summary>
    public void Lathe(Vector3 foot, Vector3 axis, Vector2[] profile, int sides = 16)
    {
        if (Fineness < 1f)
        {
            sides = Sides(sides, 6); float wide = profile.Max(p => MathF.Abs(p.X)), high = profile.Max(p => p.Y) - profile.Min(p => p.Y);
            profile = Needed(profile.Select(p => new Vector3(p, 0f)).ToList(), MathF.Max(wide, high) * (1f - Fineness) * 0.03f).Select(p => new Vector2(p.X, p.Y)).ToArray();
        }
        var (along, side, up) = Axes(axis);
        float tile = 1f / Tile[Mat];
        var normals = new Vector2[profile.Length];
        for (int i = 0; i < profile.Length; i++)
        {
            Vector2 before = i > 0 ? profile[i] - profile[i - 1] : default, after = i + 1 < profile.Length ? profile[i + 1] - profile[i] : default;
            Vector2 Out(Vector2 e) => e.LengthSquared() < 1e-12f ? default : Vector2.Normalize(new Vector2(e.Y, -e.X));
            var sum = Out(before) + Out(after);
            normals[i] = sum.LengthSquared() < 1e-12f ? new Vector2(1f, 0f) : Vector2.Normalize(sum);
        }
        Corner At(int i, int k)
        {
            float a = MathF.Tau * k / sides;
            var outwards = side * MathF.Cos(a) + up * MathF.Sin(a);
            return new Corner(foot + along * profile[i].Y + outwards * profile[i].X, Vector3.Normalize(outwards * normals[i].X + along * normals[i].Y),
                new Vector2(k / (float)sides * MathF.Tau * MathF.Max(0.05f, profile[i].X) * tile, profile[i].Y * tile));
        }
        for (int i = 0; i + 1 < profile.Length; i++)
        {
            if ((profile[i + 1] - profile[i]).LengthSquared() < 1e-12f) continue;
            for (int k = 0; k < sides; k++)
            {
                Corner a = At(i, k), b = At(i, k + 1), c = At(i + 1, k + 1), d = At(i + 1, k);
                Quad(a, b, c, d, a.N + b.N + c.N + d.N);
            }
        }
    }

    public void Ball(Vector3 centre, float radius, int sides = 16, int rings = 10)
    {
        var profile = new Vector2[rings + 1];
        for (int i = 0; i <= rings; i++) { float a = MathF.PI * i / rings; profile[i] = new Vector2(MathF.Sin(a) * radius, -MathF.Cos(a) * radius); }
        Lathe(centre, Vector3.UnitY, profile, sides);
    }

    // ---- colour ----

    /// <summary>A colour as you would pick it on screen. gloss scales the material's own.</summary>
    public static Vector4 Rgb(int r, int g, int b, float gloss = 1f) => new(Img.FromSrgb[r], Img.FromSrgb[g], Img.FromSrgb[b], gloss);
    public static Vector4 Dim(Vector4 c, float k) => new(c.X * k, c.Y * k, c.Z * k, c.W);

    public static float Random(int x, int y)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
        }
    }
}

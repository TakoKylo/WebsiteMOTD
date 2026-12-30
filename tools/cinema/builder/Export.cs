using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

/// <summary>What a zone's shiny things mirror: seen from where, in a box of what size.</summary>
readonly record struct Room(Vector3 From, Vector3 Min, Vector3 Max, int Pixels);

/// <summary>Packs the light maps and writes everything for Unity to pick up (unity\Assets\Editor\Palace.cs).</summary>
static class Export
{
    const int Border = 2;

    sealed class Map { public int Width, Height; public bool Extra; }

    public static void Write(Model model, Baker baker, string to, IReadOnlyDictionary<Zone, Room> rooms, int size, Model loose)
    {
        if (Directory.Exists(to)) foreach (var old in Directory.EnumerateFiles(to)) File.Delete(old);
        Directory.CreateDirectory(to);
        var maps = new Dictionary<Zone, Map>(); var zones = new List<object>();
        foreach (var zone in model.Parts.Keys.Select(k => k.Item1).Distinct().OrderBy(z => z))
        {
            var charts = model.Charts.Where(c => c.Zone == zone).ToList();
            var map = new Map { Width = size }; map.Height = Pack(charts, size);
            map.Extra = model.Parts.Values.Any(p => p.Zone == zone && p.Vertices.Any(v => v.Extra.Length() > 0.002f)) || charts.Any(c => c.Extra.Any(e => e.Length() > 0.002f));
            maps[zone] = map;
            Light(charts, to, zone, map);
            var room = rooms[zone];
            Cube(baker, to, zone, room);
            zones.Add(new { name = zone.ToString(), width = map.Width, height = map.Height, extra = map.Extra, mirror = room.Pixels, from = V(room.From), min = V(room.Min), max = V(room.Max) });
        }
        Air.Write(baker, maps.Keys, Path.Combine(to, "air.bytes"));
        var parts = new List<object>(); long bytes = 0; var corners = new int[2];
        foreach (var part in model.Parts.Values) if (part.Mat != Mat.Proxy && part.Own != "Preview") Save(model, part, part.Zone.ToString(), maps[part.Zone].Width, maps[part.Zone].Height);
        int bound = parts.Count; long before = bytes;
        foreach (var part in loose.Parts.Values) Save(loose, part, "Loose", size, size);
        void Save(Model model, Part part, string zone, int width, int height)
        {
            var (vertices, indices) = Weld(model, part, width, height);
            // In pieces, so that only what is in view has to be drawn. What moves stays whole
            var pieces = part.Own != null ? [indices] : Cells(vertices, indices);
            for (int i = 0; i < pieces.Count; i++) { var (some, order) = pieces.Count == 1 ? (vertices, indices) : Only(vertices, pieces[i]); Put(model, part, zone, some, order, pieces.Count == 1 ? part.Name : part.Name + " " + (i + 1)); }
        }
        void Put(Model model, Part part, string zone, List<Vertex> vertices, List<int> indices, string name)
        {
            var pivot = part.Own != null && model.Pivots.TryGetValue(part.Own, out var p) ? p : Vector3.Zero;
            using var stream = new MemoryStream(); using var file = new BinaryWriter(stream);
            file.Write(vertices.Count); file.Write(indices.Count);
            foreach (var v in vertices)
            {
                file.Write(v.P.X - pivot.X); file.Write(v.P.Y - pivot.Y); file.Write(v.P.Z - pivot.Z);
                Signed(file, new Vector4(v.N, 0f)); Signed(file, v.T);
                // Tints as square roots: eight bits go further that way in the dark
                file.Write(Byte(MathF.Sqrt(v.Tint.X))); file.Write(Byte(MathF.Sqrt(v.Tint.Y))); file.Write(Byte(MathF.Sqrt(v.Tint.Z))); file.Write(Byte(v.Tint.W / 2f));
                file.Write(v.Uv.X); file.Write(v.Uv.Y);
                file.Write((ushort)Math.Clamp(v.Uv1.X * 65535f + 0.5f, 0f, 65535f)); file.Write((ushort)Math.Clamp(v.Uv1.Y * 65535f + 0.5f, 0f, 65535f));
                file.Write((Half)v.Light.X); file.Write((Half)v.Light.Y); file.Write((Half)v.Light.Z); file.Write((Half)(1f + v.Number));
                for (int i = 0; i < 4; i++) file.Write(Byte(MathF.Sqrt(MathF.Max(0f, v.Extra[i]))));
            }
            foreach (int i in indices) file.Write(i);
            file.Flush(); File.WriteAllBytes(Path.Combine(to, name + ".mesh"), stream.ToArray()); bytes += stream.Length; corners[model == loose ? 1 : 0] += vertices.Count;
            parts.Add(new { name, zone, mat = part.Mat.ToString(), own = part.Own ?? "", corners = vertices.Count, triangles = indices.Count / 3, pivot = V(pivot) });
        }
        var places = model.Places.Select(p => new { p.name, at = V(p.at), towards = V(p.towards), size = new { x = p.size.X, y = p.size.Y, z = p.size.Z, w = p.size.W } }).ToArray();
        File.WriteAllText(Path.Combine(to, "palace.json"), JsonSerializer.Serialize(new { zones, parts, places, glyphs = model.Glyphs.Select(g => new { letter = g.letter.ToString(), left = g.uv.X, bottom = g.uv.Y, right = g.uv.Z, top = g.uv.W, g.lead, g.drop, g.width, g.height, g.advance }) }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{bound} meshes, {model.Parts.Values.Where(p => p.Mat != Mat.Proxy && p.Own != "Preview").Sum(p => p.Indices.Count / 3)} triangles, {corners[0]} corners, {before / 1e6:0.0} MB; loose: {parts.Count - bound} meshes, {loose.Parts.Values.Sum(p => p.Indices.Count / 3)} triangles, {(bytes - before) / 1e6:0.0} MB");
        foreach (var thing in loose.Parts.Values.GroupBy(p => p.Own)) Console.Write($"{thing.Key} {thing.Sum(p => p.Indices.Count / 3)}, "); Console.WriteLine();
        foreach (var (zone, map) in maps) Console.WriteLine($"  {zone}: light {map.Width} x {map.Height}{(map.Extra ? " and extra" : "")}, {model.Parts.Values.Where(p => p.Mat != Mat.Proxy && p.Own != "Preview" && p.Zone == zone).Sum(p => p.Indices.Count / 3)} triangles");
    }

    static object V(Vector3 v) => new { x = v.X, y = v.Y, z = v.Z };
    static byte Byte(float v) => (byte)Math.Clamp(v * 255f + 0.5f, 0f, 255f);
    static void Signed(BinaryWriter file, Vector4 v) { for (int i = 0; i < 4; i++) file.Write((sbyte)Math.Clamp(MathF.Round(v[i] * 127f), -127f, 127f)); }

    /// <summary>Halved along their longest side until none has more triangles than is worth it.</summary>
    static List<List<int>> Cells(List<Vertex> vertices, List<int> indices, int most = 16000)
    {
        var made = new List<List<int>>(); void Halve(int[] triangles)
        {
            if (triangles.Length <= most) { made.Add(triangles.SelectMany(t => new[] { indices[3 * t], indices[3 * t + 1], indices[3 * t + 2] }).ToList()); return; }
            Vector3 Middle(int t) => (vertices[indices[3 * t]].P + vertices[indices[3 * t + 1]].P + vertices[indices[3 * t + 2]].P) / 3f; Vector3 min = new(float.MaxValue), max = new(float.MinValue); foreach (int t in triangles) { var c = Middle(t); min = Vector3.Min(min, c); max = Vector3.Max(max, c); }
            var size = max - min; Func<int, float> along = size.X >= size.Y && size.X >= size.Z ? t => Middle(t).X : size.Y >= size.Z ? t => Middle(t).Y : t => Middle(t).Z; var sorted = triangles.OrderBy(along).ToArray();
            // Not just in the middle: there where the gap is widest, near it
            int half = sorted.Length / 2, best = half; float widest = -1f; for (int i = (int)(sorted.Length * 0.35f); i < sorted.Length * 0.65f; i++) { float gap = along(sorted[i]) - along(sorted[i - 1]); if (gap > widest) { widest = gap; best = i; } }
            Halve(sorted[..best]); Halve(sorted[best..]);
        }
        Halve(Enumerable.Range(0, indices.Count / 3).ToArray()); return made;
    }

    static (List<Vertex>, List<int>) Only(List<Vertex> vertices, List<int> indices)
    {
        var place = new Dictionary<int, int>(); var some = new List<Vertex>(); var order = new List<int>(indices.Count);
        foreach (int i in indices) { if (!place.TryGetValue(i, out int at)) { at = place[i] = some.Count; some.Add(vertices[i]); } order.Add(at); }
        return (some, order);
    }

    /// <summary>Corners that are the same become one, with the average of their light.</summary>
    static (List<Vertex>, List<int>) Weld(Model model, Part part, int width, int height)
    {
        var charts = part.ChartOf;
        var seen = new Dictionary<(int, int, int, int, int, int, int, int, int, int), int>(); var next = new List<int>();
        var made = new List<Vertex>(); var count = new List<int>(); var where = new int[part.Vertices.Count];
        for (int i = 0; i < part.Vertices.Count; i++)
        {
            var v = part.Vertices[i];
            int R(float f, float k) => (int)MathF.Round(f * k);
            var key = (R(v.P.X, 4000f), R(v.P.Y, 4000f), R(v.P.Z, 4000f), R(v.N.X, 60f) * 1000 + R(v.N.Y, 60f), R(v.N.Z, 60f), R(v.Uv.X, 2000f), R(v.Uv.Y, 2000f),
                v.T.W > 0f ? 1 : 0, HashCode.Combine(v.Tint, v.Number), charts[i]);
            // On a round thing the way the texture runs turns from face to face: about the same is the same, and the average is right
            int at = seen.TryGetValue(key, out int first) ? first : -1; while (at >= 0) { var o = made[at].T; if (o.X * v.T.X + o.Y * v.T.Y + o.Z * v.T.Z > 0.7f * new Vector3(o.X, o.Y, o.Z).Length()) break; at = next[at]; }
            if (at >= 0) { var old = made[at]; old.Light += v.Light; old.Extra += v.Extra; old.T += new Vector4(v.T.X, v.T.Y, v.T.Z, 0f); made[at] = old; count[at]++; }
            else
            {
                at = made.Count; next.Add(seen.TryGetValue(key, out first) ? first : -1); seen[key] = at;
                if (charts[i] < 0) v.Uv1 = new Vector2(2f / width, 2f / height);     // the white spot
                else
                {
                    var chart = model.Charts[charts[i]];
                    float x = v.Uv1.X * chart.W, y = v.Uv1.Y * chart.H;
                    x = Math.Clamp(x, -1f, chart.W + 1f); y = Math.Clamp(y, -1f, chart.H + 1f);
                    v.Uv1 = chart.Turned ? new Vector2((chart.X + y) / width, (chart.Y + x) / height) : new Vector2((chart.X + x) / width, (chart.Y + y) / height);
                    v.Light = Vector3.One; v.Extra = Vector4.One;
                }
                made.Add(v); count.Add(1);
            }
            where[i] = at;
        }
        for (int i = 0; i < made.Count; i++) { var v = made[i]; v.Light /= count[i]; v.Extra /= count[i]; var t = new Vector3(v.T.X, v.T.Y, v.T.Z); if (t.LengthSquared() > 1e-8f) v.T = new(Vector3.Normalize(t), v.T.W); made[i] = v; }
        var kept = new List<int>(part.Indices.Count);
        for (int i = 0; i < part.Indices.Count; i += 3)
        {
            int a = where[part.Indices[i]], b = where[part.Indices[i + 1]], c = where[part.Indices[i + 2]];
            if (a != b && a != c && b != c || part.Mat == Mat.Halo) { kept.Add(a); kept.Add(b); kept.Add(c); }
        }
        return (made, kept);
    }

    /// <summary>Longest first, each into the lowest gap along a skyline. Returns the height used.</summary>
    static int Pack(List<Chart> charts, int size)
    {
        var line = new int[size]; for (int i = 0; i < 6; i++) line[i] = 6;     // the white spot, in the corner
        foreach (var chart in charts.OrderByDescending(c => Math.Max(c.W, c.H)))
        {
            int Try(int w, int h, out int bx)
            {
                w += 2 * Border; int best = int.MaxValue; bx = -1;
                if (w > size) return best;
                for (int x = 0; x + w <= size; x += 2) { int top = 0; for (int k = x; k < x + w; k++) if (line[k] > top) { top = line[k]; if (top >= best) break; } if (top < best) { best = top; bx = x; } }
                return best;
            }
            int a = Try(chart.W, chart.H, out int ax), b = Try(chart.H, chart.W, out int bx2);
            long costA = a == int.MaxValue ? long.MaxValue : a + chart.H, costB = b == int.MaxValue ? long.MaxValue : b + chart.W;
            chart.Turned = costB < costA;
            int x0 = chart.Turned ? bx2 : ax, y0 = chart.Turned ? b : a, w2 = chart.Turned ? chart.H : chart.W, h2 = chart.Turned ? chart.W : chart.H;
            if (x0 < 0) throw new InvalidOperationException($"{chart.Name} ({chart.W} x {chart.H}) does not fit the light map");
            chart.X = x0 + Border; chart.Y = y0 + Border;
            for (int k = x0; k < x0 + w2 + 2 * Border; k++) line[k] = y0 + h2 + 2 * Border;
        }
        return Math.Max(16, (line.Max() + 3) / 4 * 4);
    }

    static void Light(List<Chart> charts, string to, Zone zone, Map map)
    {
        int width = map.Width, height = map.Height;
        var light = new Half[width * height * 4]; var toward = new byte[width * height * 4]; var extra = map.Extra ? new byte[width * height * 4] : null;
        for (int i = 0; i < width * height; i++) { light[i * 4 + 3] = (Half)1f; toward[i * 4] = toward[i * 4 + 1] = toward[i * 4 + 2] = 128; toward[i * 4 + 3] = 255; }
        for (int y = 0; y < 6; y++) for (int x = 0; x < 6; x++) for (int k = 0; k < 4; k++) { light[(y * width + x) * 4 + k] = (Half)1f; if (extra != null) extra[(y * width + x) * 4 + k] = 255; }
        Parallel.ForEach(charts, chart =>
        {
            int w = chart.Turned ? chart.H : chart.W, h = chart.Turned ? chart.W : chart.H;
            for (int y = -Border; y < h + Border; y++)
            for (int x = -Border; x < w + Border; x++)
            {
                int cx = Math.Clamp(chart.Turned ? y : x, 0, chart.W - 1), cy = Math.Clamp(chart.Turned ? x : y, 0, chart.H - 1), from = cy * chart.W + cx;
                int px = chart.X + x, py = chart.Y + y;
                if (px < 0 || py < 0 || px >= width || py >= height) continue;
                int i = (py * width + px) * 4;
                var l = chart.Light[from]; var d = chart.Toward[from] / MathF.Max(1e-5f, Baker.Luma(l));
                if (d.Length() > 1f) d = Vector3.Normalize(d);
                light[i] = (Half)l.X; light[i + 1] = (Half)l.Y; light[i + 2] = (Half)l.Z;
                toward[i] = Byte(d.X * 0.5f + 0.5f); toward[i + 1] = Byte(d.Y * 0.5f + 0.5f); toward[i + 2] = Byte(d.Z * 0.5f + 0.5f);
                if (extra != null) for (int k = 0; k < 4; k++) extra[i + k] = Byte(MathF.Sqrt(MathF.Max(0f, chart.Extra[from][k])));
            }
        });
        File.WriteAllBytes(Path.Combine(to, $"light-{zone}.bin"), MemoryMarshal.AsBytes(light.AsSpan()).ToArray());
        File.WriteAllBytes(Path.Combine(to, $"toward-{zone}.bin"), toward);
        if (extra != null) File.WriteAllBytes(Path.Combine(to, $"extra-{zone}.bin"), extra);
        var img = new Img(width, height); for (int i = 0; i < width * height; i++) img.P[(height - 1 - i / width) * width + i % width] = new Vector4((float)light[i * 4], (float)light[i * 4 + 1], (float)light[i * 4 + 2], 1f);
        img.Save(Path.Combine(to, $"light-{zone}.png"));
    }

    static void Cube(Baker baker, string to, Zone zone, Room room)
    {
        int n = room.Pixels;
        var data = new Half[6 * n * n * 4];
        Parallel.For(0, 6 * n, line =>
        {
            int face = line / n, y = line % n;
            for (int x = 0; x < n; x++)
            {
                var sum = Vector3.Zero;
                for (int s = 0; s < 4; s++)
                {
                    float u = (x + 0.25f + 0.5f * (s & 1)) / n * 2f - 1f, v = (y + 0.25f + 0.5f * (s >> 1)) / n * 2f - 1f;
                    var d = face switch { 0 => new Vector3(1f, -v, -u), 1 => new Vector3(-1f, -v, u), 2 => new Vector3(u, 1f, v), 3 => new Vector3(u, -1f, -v), 4 => new Vector3(u, -v, 1f), _ => new Vector3(-u, -v, -1f) };
                    sum += Vector3.Min(baker.Look(room.From, Vector3.Normalize(d)), new Vector3(12f));
                }
                int i = (line * n + x) * 4; sum /= 4f;
                data[i] = (Half)sum.X; data[i + 1] = (Half)sum.Y; data[i + 2] = (Half)sum.Z; data[i + 3] = (Half)1f;
            }
        });
        File.WriteAllBytes(Path.Combine(to, $"mirror-{zone}.bin"), MemoryMarshal.AsBytes(data.AsSpan()).ToArray());
    }
}

using System.Collections.Concurrent;
using System.Numerics;
using WebsiteMOTD;

/// <summary>
/// Looks around from everywhere a player or a spectator can be, and says what is wrong: something of one room that
/// stands in another, surfaces seen from behind (the game doesn't draw those, so one would see through them), holes, and
/// two surfaces in one plane (of those the game shows now the one and now the other).
/// </summary>
static class Check
{
    /// <summary>Pictures from set places, with what one would see through in magenta and holes in green. Says how much of each is wrong.</summary>
    public static void Views(Model model, string[] lines, string to)
    {
        var parts = model.Parts.Values.Where(p => p.Mat is not (Mat.Glass or Mat.Letters or Mat.Neon or Mat.Halo or Mat.Proxy)).ToArray();
        var a = new List<Vector3>(); var b = new List<Vector3>(); var c = new List<Vector3>(); var of = new List<int>(); var made = new List<int>();
        for (int k = 0; k < parts.Length; k++) for (int i = 0; i < parts[k].Indices.Count; i += 3) { a.Add(parts[k].Vertices[parts[k].Indices[i]].P); b.Add(parts[k].Vertices[parts[k].Indices[i + 1]].P); c.Add(parts[k].Vertices[parts[k].Indices[i + 2]].P); of.Add(k); made.Add(parts[k].Made[i / 3]); }
        string Line(int hit) => (made[hit] < 0 ? "?" : model.Lines[made[hit]]) + " " + parts[of[hit]].Name;
        var rays = new Rays(a.ToArray(), b.ToArray(), c.ToArray()); var total = new Dictionary<string, (int sum, int views, int most, string where)>(); var places = new ConcurrentDictionary<string, Vector3>(); Directory.CreateDirectory(to); foreach (var old in Directory.GetFiles(to, "*.png")) File.Delete(old);
        foreach (var line in lines)
        {
            var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries); if (p.Length < 4 || p[0].StartsWith('#')) continue;
            Vector3 V(string s) { var n = s.Split(',').Select(float.Parse).ToArray(); return new Vector3(n[0], n[1], n[2]); }
            const int w = 960, h = 540; var img = new Img(w, h); var eye = V(p[1]); var (along, side, up) = Model.Axes(V(p[2]) - eye); float tan = MathF.Tan(float.Parse(p[3]) * MathF.PI / 360f); int behind = 0, holes = 0; var names = new ConcurrentDictionary<string, int>();
            Parallel.For(0, h, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(4, Environment.ProcessorCount - 4) }, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    var d = Vector3.Normalize(along + side * (((x + 0.5f) / w * 2f - 1f) * tan * w / h) + up * ((1f - (y + 0.5f) / h * 2f) * tan)); int hit = Look(rays, eye, d, out float far, out bool back, a, b, c); Vector4 color;
                    if (hit < 0) { bool sky = eye.Z < CinemaPlan.Doors + 6f && d.Y > -0.02f; color = sky ? new(0.02f, 0.03f, 0.08f, 1f) : new(0f, 1f, 0f, 1f); if (!sky) Interlocked.Increment(ref holes); }
                    else
                    {
                        var n = Vector3.Normalize(Vector3.Cross(b[hit] - a[hit], c[hit] - a[hit])); var t = parts[of[hit]].Vertices[parts[of[hit]].Indices[0]].Tint;
                        if (back) { color = new(1f, 0f, 1f, 1f); Interlocked.Increment(ref behind); names.AddOrUpdate(Line(hit), 1, (_, was) => was + 1); places.TryAdd(Line(hit) + p[0], eye + d * far); }
                        else { float light = 0.15f + 0.55f * MathF.Max(0f, -Vector3.Dot(n, d)) + 0.15f * n.Y; color = new(new Vector3(light) * (parts[of[hit]].Zone switch { Zone.Street => new Vector3(0.6f, 0.7f, 1f), Zone.Lobby => new Vector3(1f, 0.8f, 0.6f), _ => new Vector3(1f, 0.65f, 0.7f) }), 1f); }
                    }
                    img.P[y * w + x] = color;
                }
            });
            img.Save(Path.Combine(to, p[0] + ".png")); float all = w * h / 100f;
            if (behind + holes > 0) Console.WriteLine($"{behind / all,7:0.000}% {holes / all,7:0.000}%  {p[0],-10} {string.Join(", ", names.OrderByDescending(x => x.Value).Take(4).Select(x => x.Key + " " + x.Value))}"); foreach (var n in names) { total.TryGetValue(n.Key, out var was); total[n.Key] = (was.sum + n.Value, was.views + 1, n.Value > was.most ? n.Value : was.most, n.Value > was.most ? p[0] : was.where); }
        }
        Console.WriteLine("by line: points in all, in how many views, the most in one"); foreach (var n in total.OrderByDescending(n => n.Value.sum)) Console.WriteLine($"{n.Value.sum,8} {n.Value.views,4} {n.Value.most,7} {n.Value.where,-10} {n.Key}  at {places[n.Key + n.Value.where].X:0.00},{places[n.Key + n.Value.where].Y:0.00},{places[n.Key + n.Value.where].Z:0.00}");
    }

    /// <summary>What a ray meets, and if from behind. Of two sheets back to back in one place the game draws the one that faces you.</summary>
    static int Look(Rays rays, Vector3 eye, Vector3 d, out float far, out bool behind, List<Vector3> a, List<Vector3> b, List<Vector3> c)
    {
        far = 400f; behind = false; int hit = rays.Hit(eye, d, ref far, out _, out _); if (hit < 0 || Vector3.Dot(Vector3.Cross(b[hit] - a[hit], c[hit] - a[hit]), d) <= 0f) return hit;
        float to = far + 0.002f; int front = rays.Hit(eye, d, ref to, out _, out _, false, true); if (front >= 0) { far = to; return front; }
        behind = true; return hit;
    }

    /// <summary>Another surface in the very same place that faces the same way, or -1: whoever comes back from just behind meets it first.</summary>
    static int Twin(Rays rays, int hit, Vector3 at, Vector3 d, Vector3 normal, List<Vector3> a, List<Vector3> b, List<Vector3> c)
    {
        float behind = 0.0004f / MathF.Max(0.1f, -Vector3.Dot(normal, d)), to = 2f * behind; int other = rays.Hit(at + d * behind, -d, ref to, out _, out _); if (other < 0 || other == hit) return -1;
        return Vector3.Dot(Vector3.Normalize(Vector3.Cross(b[other] - a[other], c[other] - a[other])), normal) > 0.9995f && MathF.Abs(Vector3.Dot(a[other] - a[hit], normal)) < 0.0002f ? other : -1;
    }

    public static int Run(Model model, bool open, int eyes)
    {
        var parts = model.Parts.Values.Where(p => p.Mat is not (Mat.Glass or Mat.Letters or Mat.Neon or Mat.Halo or Mat.Proxy) && !(open && p.Own != null)).ToArray();
        var a = new List<Vector3>(); var b = new List<Vector3>(); var c = new List<Vector3>(); var of = new List<int>(); var made = new List<int>();
        for (int k = 0; k < parts.Length; k++) for (int i = 0; i < parts[k].Indices.Count; i += 3) { a.Add(parts[k].Vertices[parts[k].Indices[i]].P); b.Add(parts[k].Vertices[parts[k].Indices[i + 1]].P); c.Add(parts[k].Vertices[parts[k].Indices[i + 2]].P); of.Add(k); made.Add(parts[k].Made[i / 3]); }
        string Line(int hit) => (made[hit] < 0 ? "?" : model.Lines[made[hit]]) + " " + parts[of[hit]].Name;
        var first = new int[parts.Length]; for (int k = 1; k < parts.Length; k++) first[k] = first[k - 1] + parts[k - 1].Indices.Count / 3;
        var rays = new Rays(a.ToArray(), b.ToArray(), c.ToArray()); var solids = CinemaPlan.Solids().Where(s => s.Kind is CinemaPlan.Kind.Wall or CinemaPlan.Kind.Furniture && s.Yaw == 0f).ToArray();
        // Of two that look the same nobody sees which one it is
        bool Alike(int one, int two) { var p = parts[of[one]]; var q = parts[of[two]]; return p.Mat == q.Mat && p.Mat is not (Mat.Print or Mat.Label) && Vector4.Distance(p.Vertices[p.Indices[3 * (one - first[of[one]])]].Tint, q.Vertices[q.Indices[3 * (two - first[of[two]])]].Tint) < 0.05f; }
        bool Solid(Vector3 p) => solids.Any(s => MathF.Abs(p.X - s.X) < s.SizeX / 2f + 0.25f && MathF.Abs(p.Y - s.Y) < s.SizeY / 2f + 0.05f && MathF.Abs(p.Z - s.Z) < s.SizeZ / 2f + 0.25f);
        var found = new ConcurrentDictionary<(string what, string part, int x, int y, int z, int facing), (int times, Vector3 from, Vector3 at)>(); int looks = 0;
        Parallel.For(0, eyes, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(4, Environment.ProcessorCount - 4) }, n =>
        {
            float R(int k) => Model.Random(n * 7 + 1, k);
            // Every sixth looks around upstairs: on the stairs, in the lounge and on the balcony
            bool above = n % 6 == 5; float z = above ? CinemaPlan.LobbyTo + R(1) * (CinemaPlan.BalconyEdge + 0.4f - CinemaPlan.LobbyTo) : -47.1f + R(1) * (44.8f + 47.1f), half = z < CinemaPlan.Facade ? CinemaPlan.StreetSide - 0.1f : z < CinemaPlan.Doors ? CinemaPlan.RecessHalf - 0.1f : z < CinemaPlan.LobbyTo ? CinemaPlan.LobbyHalf - 0.2f : z < 0f ? CinemaPlan.AisleX + CinemaPlan.PassHalf - 0.1f : CinemaPlan.ArchAt(z).Half - 0.3f;
            float x = (2f * R(2) - 1f) * half; if (above && z < 0f) x = CinemaPlan.WellLeft + R(2) * (CinemaPlan.WellRight - CinemaPlan.WellLeft); float floor = CinemaPlan.Floor(x, above ? CinemaPlan.Upstairs : CinemaPlan.Deck, z);
            // Mostly at the height of eyes, now and then as high as a spectator gets
            float room = z < CinemaPlan.Facade ? 10f : z < CinemaPlan.Doors ? 4f : z < CinemaPlan.LobbyTo ? 8f : z < 0f ? above ? 8f : 3f : above ? 6f : 20f;
            float y = floor + (n % 2 == 0 ? 0.3f + R(3) * (room - 0.3f) : 1f + R(3) * 1.4f); var eye = new Vector3(x, y, z);
            if (Solid(eye) || !CinemaPlan.IsRoom(x, y, z)) return;
            // Not where it touches something, and not inside of things
            int behind = 0; float nearest = 9f;
            for (int k = 0; k < 64; k++)
            {
                float up = 2f * Model.Random(n * 7 + 3, 10 + 2 * k) - 1f, turn = Model.Random(n * 7 + 3, 11 + 2 * k) * MathF.Tau, r = MathF.Sqrt(1f - up * up); var d = new Vector3(r * MathF.Cos(turn), up, r * MathF.Sin(turn));
                int hit = Look(rays, eye, d, out float far, out bool back, a, b, c); if (hit < 0) continue; nearest = MathF.Min(nearest, far); if (back) behind++;
            }
            if (nearest < 0.25f || behind > 32) return;
            for (int k = 0; k < 256; k++)
            {
                float up = 2f * Model.Random(n * 7 + 1, 10 + 2 * k) - 1f, turn = Model.Random(n * 7 + 1, 11 + 2 * k) * MathF.Tau, r = MathF.Sqrt(1f - up * up); var d = new Vector3(r * MathF.Cos(turn), up, r * MathF.Sin(turn));
                int hit = Look(rays, eye, d, out float far, out bool back, a, b, c); Interlocked.Increment(ref looks);
                string what = null, name = ""; Vector3 at = eye + d * far, normal = default;
                if (hit < 0)
                {
                    // The sky, the screen and the end of the road are not made here
                    if (z < CinemaPlan.Doors + 6f && (d.Y > -0.02f || MathF.Abs(d.X) > 0.9f)) continue;
                    if (d.Z > 0.05f && z > -7f) { float t = (CinemaPlan.ScreenZ - z) / d.Z; if (t > 0f && MathF.Abs(x + d.X * t) < 14.5f && open) continue; }
                    at = eye + d * 3f; what = "hole"; name = "nothing";
                }
                else
                {
                    var part = parts[of[hit]]; name = Line(hit); normal = Vector3.Normalize(Vector3.Cross(b[hit] - a[hit], c[hit] - a[hit]));
                    var near = at - d * 0.02f;     // on this side of a wall, not in the middle of it
                    var here = CinemaPlan.RoomAt(near.X, near.Y, near.Z + 0.4f); var there = CinemaPlan.RoomAt(near.X, near.Y, near.Z - 0.4f); string room1 = part.Zone.ToString();
                    if (back) what = "from behind"; else if (here.ToString() != room1 && there.ToString() != room1) what = "in another room"; else if (Twin(rays, hit, at, d, normal, a, b, c) is int twin && twin >= 0 && !Alike(hit, twin)) { what = "two in one plane"; var both = new[] { name, Line(twin) }; Array.Sort(both, StringComparer.Ordinal); name = both[0] + " and " + both[1]; } else continue;
                }
                var key = (what, name, (int)MathF.Round(at.X / 1.5f), (int)MathF.Round(at.Y / 1.5f), (int)MathF.Round(at.Z / 1.5f), (int)MathF.Round(normal.X * 2f) * 25 + (int)MathF.Round(normal.Y * 2f) * 5 + (int)MathF.Round(normal.Z * 2f));
                found.AddOrUpdate(key, (1, eye, at), (_, was) => (was.times + 1, Vector3.Distance(was.from, was.at) < Vector3.Distance(eye, at) ? was.from : eye, Vector3.Distance(was.from, was.at) < Vector3.Distance(eye, at) ? was.at : at));
            }
        });
        Console.WriteLine($"{looks} looks at {a.Count} triangles, {(open ? "with everything that moves taken away" : "all closed")}: {found.Values.Sum(f => f.times)} wrong, in {found.Count} places");
        foreach (var group in found.GroupBy(f => (f.Key.what, f.Key.part)).OrderByDescending(g => g.Sum(f => f.Value.times)))
        {
            Console.WriteLine($"{group.Key.what}: {group.Key.part}, {group.Sum(f => f.Value.times)} times");
            foreach (var f in group.OrderByDescending(f => f.Value.times).Take(8)) Console.WriteLine($"    {f.Value.times,6}  at {f.Value.at.X:0.00},{f.Value.at.Y:0.00},{f.Value.at.Z:0.00} seen from {f.Value.from.X:0.00},{f.Value.from.Y:0.00},{f.Value.from.Z:0.00}");
        }
        return found.Count;
    }
}

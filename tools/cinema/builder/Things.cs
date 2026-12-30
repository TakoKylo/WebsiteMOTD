using System.Numerics;

/// <summary>Quick pictures of what is loose, without the game: from the front and from the side, what is worn on a head. The light is made up.</summary>
static class Things
{
    public static void Look(Art art, Skins skins, string[] names, string file)
    {
        var model = new Model(); var all = new LooseThings(model, art); all.Build(); LooseThings.Shade(model); if (names.Length == 0) names = model.Pivots.Keys.ToArray();
        const int size = 360; int across = Math.Min(names.Length * 2, 10), down = (names.Length * 2 + across - 1) / across; var sheet = new Img(size * across, size * down);
        for (int n = 0; n < names.Length; n++)
        {
            string name = names[n]; bool worn = name.StartsWith("wear"); var at = model.Pivots[name]; var parts = model.Parts.Values.Where(p => p.Own == name).ToList(); var head = new Model(); if (worn) { head.Own = name; Head(head, at); parts.AddRange(head.Parts.Values); }
            var tris = new List<(Part part, int i)>(); foreach (var p in parts) for (int i = 0; i < p.Indices.Count; i += 3) tris.Add((p, i)); Vector3 V(int t, int k) => tris[t].part.Vertices[tris[t].part.Indices[tris[t].i + k]].P; var rays = new Rays(Enumerable.Range(0, tris.Count).Select(t => V(t, 0)).ToArray(), Enumerable.Range(0, tris.Count).Select(t => V(t, 1)).ToArray(), Enumerable.Range(0, tris.Count).Select(t => V(t, 2)).ToArray());
            var points = parts.SelectMany(p => p.Vertices).Select(v => v.P).ToArray(); var lo = points.Aggregate(Vector3.Min); var hi = points.Aggregate(Vector3.Max); var mid = (lo + hi) / 2f; float r = (hi - lo).Length() / 2f;
            for (int side = 0; side < 2; side++)
            {
                var towards = Vector3.Normalize(side == 0 ? new Vector3(-0.22f, -0.10f, -1f) : new Vector3(-0.94f, -0.30f, -0.42f)); var eye = mid - towards * r * 4.2f; var (along, right, up) = Model.Axes(towards); float tan = 0.247f; int ox = (n * 2 + side) % across * size, oy = (n * 2 + side) / across * size; var key = Vector3.Normalize(new Vector3(0.35f, 0.55f, 0.9f)); var rim = Vector3.Normalize(new Vector3(-0.8f, 0.4f, -0.3f));
                Parallel.For(0, size, y =>
                {
                    for (int x = 0; x < size; x++)
                    {
                        var sum = Vector3.Zero; for (int s = 0; s < 4; s++)
                        {
                            float a = (x + 0.25f + 0.5f * (s & 1)) / size * 2f - 1f, b = 1f - (y + 0.25f + 0.5f * (s >> 1)) / size * 2f; var d = Vector3.Normalize(along + right * (a * tan) + up * (b * tan)); var from = eye; var through = Vector3.One; var color = Vector3.Zero;
                            for (int step = 0; step < 14; step++)
                            {
                                float far = 100f; int hit = rays.Hit(from, d, ref far, out float u, out float v); if (hit < 0) { color += through * new Vector3(0.10f, 0.12f, 0.15f); break; }
                                var (part, i) = tris[hit]; Vertex A = part.Vertices[part.Indices[i]], B = part.Vertices[part.Indices[i + 1]], C = part.Vertices[part.Indices[i + 2]]; float w = 1f - u - v; var n3 = Vector3.Normalize(A.N * w + B.N * u + C.N * v); var face = Vector3.Cross(B.P - A.P, C.P - A.P); if (Vector3.Dot(face, A.N) < 0f) face = -face; from += d * (far + 0.0004f); if (Vector3.Dot(face, d) > 0f) { if (part.Mat != Mat.Glass) { continue; } continue; }
                                var tint = A.Tint * w + B.Tint * u + C.Tint * v; var skin = skins.At(part.Mat, from, A.Uv * w + B.Uv * u + C.Uv * v); var c = new Vector3(skin.X * tint.X, skin.Y * tint.Y, skin.Z * tint.Z); float open = (A.Light * w + B.Light * u + C.Light * v).X; var h = Vector3.Normalize(key - d); float k = MathF.Max(0f, Vector3.Dot(n3, key)), gloss = tint.W; bool metal = part.Mat == Mat.Brass;
                                if (part.Mat == Mat.Glass) { float cover = Math.Clamp(tint.W, 0f, 1f); color += through * cover * new Vector3(tint.X, tint.Y, tint.Z) * (0.5f + 0.5f * k) + through * 0.5f * MathF.Pow(MathF.Max(0f, Vector3.Dot(n3, h)), 60f); through *= 1f - cover * 0.8f; if (step > 10) break; continue; }
                                var mirror = Vector3.Reflect(d, n3); float sky = 0.35f + 0.65f * MathF.Pow(MathF.Max(0f, mirror.Y * 0.5f + 0.5f), 2f) + (MathF.Abs(mirror.X - 0.4f) < 0.2f ? 0.5f : 0f); color += through * (c * (open * 0.62f + open * k * 0.95f + 0.25f * MathF.Max(0f, Vector3.Dot(n3, rim))) * (metal ? 0.35f : 1f) + (metal ? c * sky * open * 1.1f : new Vector3(0.05f * gloss * MathF.Pow(MathF.Max(0f, Vector3.Dot(n3, h)), 40f) * 4f))); break;
                            }
                            sum += color;
                        }
                        sheet.P[(oy + y) * sheet.W + ox + x] = new Vector4(sum / 4f, 1f);
                    }
                });
            }
        }
        sheet.Save(file); Console.WriteLine($"{names.Length} things in {file}: {sheet.W} x {sheet.H}");
    }

    /// <summary>About as big as the game's: 0.34 wide, 0.43 to the top, the chin at the neck, eyes at 0.235.</summary>
    static void Head(Model m, Vector3 at)
    {
        void On(Vector4 tint) { m.Mat = Mat.Paint; m.Tint = tint; } m.Split = 0f; m.Zone = Zone.Lobby; On(new(0.86f, 0.70f, 0.56f, 0.6f)); (float y, float x, float front, float back)[] rings = [(0.000f, 0.070f, 0.115f, -0.060f), (0.030f, 0.105f, 0.140f, -0.100f), (0.110f, 0.140f, 0.160f, -0.140f), (0.200f, 0.164f, 0.166f, -0.165f), (0.300f, 0.168f, 0.172f, -0.172f), (0.370f, 0.140f, 0.135f, -0.140f), (0.415f, 0.085f, 0.080f, -0.085f), (0.428f, 0.001f, 0.001f, -0.001f)];
        m.Sheet(40, rings.Length - 1, (u, v) => { float a = u * MathF.Tau, f = v * (rings.Length - 1); int i = Math.Min(rings.Length - 2, (int)f); float t = f - i; float L(float p, float q) => p + (q - p) * t; float y = L(rings[i].y, rings[i + 1].y), x = L(rings[i].x, rings[i + 1].x), z0 = L(rings[i].front, rings[i + 1].front), z1 = L(rings[i].back, rings[i + 1].back), s = MathF.Sin(a); return at + new Vector3(MathF.Cos(a) * x, y, s > 0f ? s * z0 : -s * z1); }, new(1f, 1f), false, default, true);
        On(new(0.10f, 0.03f, 0.02f, 0.6f)); foreach (int e in new[] { -1, 1 }) m.Box(at + new Vector3(e * 0.062f - 0.034f, 0.218f, 0.12f), at + new Vector3(e * 0.062f + 0.034f, 0.250f, 0.1695f)); On(new(0.02f, 0.35f, 0.75f, 0.6f)); m.Box(at + new Vector3(-0.38f, -0.24f, -0.18f), at + new Vector3(0.38f, -0.03f, 0.18f), 0.06f);
        foreach (var part in m.Parts.Values) for (int i = 0; i < part.Vertices.Count; i++) { var v = part.Vertices[i]; v.Light = Vector3.One; part.Vertices[i] = v; }
    }
}

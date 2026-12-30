using System.Numerics;
using WebsiteMOTD;

/// <summary>
/// The light in the air, for players, who walk through it: on a grid at the height of their chests, in each room.
/// At each point, for the house lights' red, green and blue, the film's thirds and the lamps that stay on: how much
/// comes from where (x, y, z) and how much there is overall (w), so that a surface facing n gets dot(xyz, n) + w.
/// CinemaLight.cs in the mod reads it.
/// </summary>
static class Air
{
    const float Step = 1.5f, Above = 1.25f;
    const int Kinds = 7;

    public static void Write(Baker baker, IReadOnlyCollection<Zone> zones, string file)
    {
        var areas = new (Zone zone, float half, float from, float to)[]
        {
            (Zone.Street, CinemaPlan.StreetSide, CinemaPlan.StreetBack, CinemaPlan.Doors),
            (Zone.Lobby, CinemaPlan.LobbyHalf, CinemaPlan.Doors, CinemaPlan.LobbyTo),
            (Zone.Hall, CinemaPlan.LobbyHalf, CinemaPlan.LobbyTo, CinemaPlan.StageEnd),
        };
        var solids = CinemaPlan.Solids().Where(s => s.Kind != CinemaPlan.Kind.Floor).ToArray();
        using var stream = File.Create(file); using var writer = new BinaryWriter(stream);
        writer.Write(areas.Length);
        foreach (var (zone, half, from, to) in areas)
        {
            // From just off one wall to just off the other
            int nx = (int)MathF.Ceiling((2f * half - 1f) / Step) + 1, nz = (int)MathF.Ceiling((to - from - 1f) / Step) + 1;
            float x0 = -(nx - 1) * Step / 2f, z0 = (from + to) / 2f - (nz - 1) * Step / 2f;
            writer.Write(x0); writer.Write(z0); writer.Write(Step); writer.Write(nx); writer.Write(nz);
            var light = new Vector4[nx * nz][]; int blocked = 0;
            if (zones.Contains(zone)) Parallel.For(0, nx * nz, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(4, Environment.ProcessorCount - 4) }, i =>
            {
                float x = x0 + i % nx * Step, z = z0 + i / nx * Step;
                var p = new Vector3(x, CinemaPlan.Floor(x, z) + Above, z);
                if (solids.Any(s => Inside(s, p, 0.2f))) { Interlocked.Increment(ref blocked); return; }
                var here = baker.InTheAir(p, zone, i * 977 + (int)zone * 31, out float behind);
                if (behind < 0.2f) light[i] = here; else Interlocked.Increment(ref blocked);
            });
            Fill(light, nx, nz);
            foreach (var one in light)
                for (int k = 0; k < Kinds; k++) for (int c = 0; c < 4; c++) writer.Write((Half)(one != null ? one[k][c] : 0f));
            var open = light.Where(l => l != null).ToArray();
            float Mean(Func<Vector4[], float> of) => open.Length == 0 ? 0f : open.Average(of);
            Console.WriteLine($"air, {zone}: {nx} x {nz}, {blocked} blocked; house {Mean(l => l[0].W):0.000} {Mean(l => l[1].W):0.000} {Mean(l => l[2].W):0.000}, film {Mean(l => l[3].W + l[4].W + l[5].W):0.000}, always {Mean(l => l[6].W):0.000}");
        }
        // The claw machine has a lamp of its own, and toys that move in its light: from the bottom to the top, in the middle
        var low = new Vector3(CinemaPlan.ClawFront, CinemaPlan.ClawFloor - 0.05f, CinemaPlan.ClawFrom); var high = new Vector3(CinemaPlan.ClawBack, CinemaPlan.ClawFloor + CinemaPlan.ClawGlass, CinemaPlan.ClawTo); const int levels = 5;
        writer.Write(1); foreach (var corner in new[] { low, high }) for (int c = 0; c < 3; c++) writer.Write(corner[c]); writer.Write(levels);
        for (int i = 0; i < levels; i++)
        {
            var sum = new Vector4[Kinds];
            foreach (var (x, z) in new[] { (0.3f, 0.3f), (0.7f, 0.3f), (0.3f, 0.7f), (0.7f, 0.7f) }) { var one = baker.InTheAir(low + (high - low) * new Vector3(x, (i + 0.6f) / levels, z), Zone.Lobby, 7000 + i * 91 + (int)(x * 10f) + (int)(z * 100f), out _); for (int k = 0; k < Kinds; k++) sum[k] += one[k] * (1.12f / 4f); }
            foreach (var one in sum) for (int c = 0; c < 4; c++) writer.Write((Half)one[c]);
            Console.WriteLine($"air in the claw machine, {i}: {sum[0].W:0.000} {sum[1].W:0.000} {sum[2].W:0.000}, from above {sum[1].Y:0.000}");
        }
    }

    static bool Inside(CinemaPlan.Solid s, Vector3 p, float margin)
    {
        var d = p - new Vector3(s.X, s.Y, s.Z);
        float a = -s.Yaw * MathF.PI / 180f, cos = MathF.Cos(a), sin = MathF.Sin(a);
        float x = d.X * cos + d.Z * sin, z = -d.X * sin + d.Z * cos;
        return MathF.Abs(x) < s.SizeX / 2f + margin && MathF.Abs(z) < s.SizeZ / 2f + margin && MathF.Abs(d.Y) < s.SizeY / 2f;
    }

    /// <summary>Where nobody can stand, the light of the places beside it: a player next to a wall is between the two.</summary>
    static void Fill(Vector4[][] light, int nx, int nz)
    {
        for (int round = 0; round < nx + nz; round++)
        {
            var made = new List<(int, Vector4[])>();
            for (int i = 0; i < light.Length; i++)
            {
                if (light[i] != null) continue;
                var sum = new Vector4[Kinds]; int n = 0;
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int x = i % nx + dx, z = i / nx + dz;
                    if (x < 0 || z < 0 || x >= nx || z >= nz || light[z * nx + x] is not { } beside) continue;
                    for (int k = 0; k < Kinds; k++) sum[k] += beside[k];
                    n++;
                }
                if (n == 0) continue;
                for (int k = 0; k < Kinds; k++) sum[k] /= n;
                made.Add((i, sum));
            }
            if (made.Count == 0) return;
            foreach (var (i, sum) in made) light[i] = sum;
        }
    }
}

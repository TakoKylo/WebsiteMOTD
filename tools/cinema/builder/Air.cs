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
    const float Above = 1.25f;
    const int Kinds = 7;
    const float D = CinemaPlan.Deck;

    public static void Write(Baker baker, IReadOnlyCollection<Zone> zones, string file)
    {
        const float upstairs = CinemaPlan.Upstairs, side = CinemaPlan.LobbyHalf;
        var areas = new (string name, Zone zone, float left, float right, float from, float to, float y, float step)[]
        {
            ("street", Zone.Street, -CinemaPlan.StreetSide, CinemaPlan.StreetSide, CinemaPlan.StreetBack, CinemaPlan.Doors, D, 1.5f),
            ("lobby", Zone.Lobby, -side, side, CinemaPlan.Doors, CinemaPlan.LobbyTo, D, 1.5f),
            ("hall", Zone.Hall, -side, side, CinemaPlan.LobbyTo, CinemaPlan.StageEnd, D, 1.5f),
            // Behind the lobby's back wall, on the stairs and in the lounge, and out on the balcony
            ("stairs", Zone.Lobby, CinemaPlan.WellLeft, CinemaPlan.WellRight, CinemaPlan.LobbyTo, 0f, upstairs, 0.8f),
            ("balcony", Zone.Hall, -CinemaPlan.BalconyHalf, CinemaPlan.BalconyHalf, 0f, CinemaPlan.BalconyEdge, upstairs, 1.5f),
        };
        var solids = CinemaPlan.Solids().Where(s => s.Kind is CinemaPlan.Kind.Wall or CinemaPlan.Kind.Furniture).ToArray();
        using var stream = File.Create(file); using var writer = new BinaryWriter(stream);
        writer.Write(areas.Length);
        foreach (var (name, zone, left, right, from, to, y, step) in areas)
        {
            // From just off one wall to just off the other
            int nx = (int)MathF.Ceiling((right - left - 1f) / step) + 1, nz = (int)MathF.Ceiling((to - from - 1f) / step) + 1; bool isStairs = name == "stairs";
            float x0 = (left + right) / 2f - (nx - 1) * step / 2f, z0 = (from + to) / 2f - (nz - 1) * step / 2f;
            writer.Write(x0); writer.Write(z0); writer.Write(step); writer.Write(nx); writer.Write(nz);
            var light = new Vector4[nx * nz][]; int blocked = 0;
            if (zones.Contains(zone)) Parallel.For(0, nx * nz, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(4, Environment.ProcessorCount - 4) }, i =>
            {
                float x = x0 + i % nx * step, z = z0 + i / nx * step;
                var p = new Vector3(x, CinemaPlan.Floor(x, y, z) + Above, z);
                if (CinemaPlan.IsStairwell(x, y, z) != isStairs || solids.Any(s => Inside(s, p, 0.2f))) { Interlocked.Increment(ref blocked); return; }
                var here = baker.InTheAir(p, zone, i * 977 + (int)zone * 31, out float behind);
                if (behind < 0.2f) light[i] = here; else Interlocked.Increment(ref blocked);
            });
            Fill(light, nx, nz);
            foreach (var one in light)
                for (int k = 0; k < Kinds; k++) for (int c = 0; c < 4; c++) writer.Write((Half)(one != null ? one[k][c] : 0f));
            var open = light.Where(l => l != null).ToArray();
            float Mean(Func<Vector4[], float> of) => open.Length == 0 ? 0f : open.Average(of);
            Console.WriteLine($"air, {name}: {nx} x {nz}, {blocked} blocked; house {Mean(l => l[0].W):0.000} {Mean(l => l[1].W):0.000} {Mean(l => l[2].W):0.000}, film {Mean(l => l[3].W + l[4].W + l[5].W):0.000}, always {Mean(l => l[6].W):0.000}");
        }
        // Boxes with lamps of their own: from the bottom to the top, in the middle. The claw machine, whose toys move in its light
        void Box(string what, Vector3 low, Vector3 high, int levels, float more, Func<int, Vector3[]> places)
        {
            foreach (var corner in new[] { low, high }) for (int c = 0; c < 3; c++) writer.Write(corner[c]); writer.Write(levels);
            for (int i = 0; i < levels; i++)
            {
                var sum = new Vector4[Kinds]; var all = places(i); for (int j = 0; j < all.Length; j++) { var one = baker.InTheAir(all[j], Zone.Lobby, 7000 + i * 91 + j * 23, out _); for (int k = 0; k < Kinds; k++) sum[k] += one[k] * (more / all.Length); }
                foreach (var one in sum) for (int c = 0; c < 4; c++) writer.Write((Half)one[c]);
                Console.WriteLine($"air in the {what}, {i}: {sum[0].W:0.000} {sum[1].W:0.000} {sum[2].W:0.000}, from above {sum[1].Y:0.000}, from the front {sum[1].Z:0.000}");
            }
        }
        writer.Write(3);
        Vector3 a = new(CinemaPlan.ClawFront, CinemaPlan.ClawFloor - 0.05f, CinemaPlan.ClawFrom), b = new(CinemaPlan.ClawBack, CinemaPlan.ClawFloor + CinemaPlan.ClawGlass, CinemaPlan.ClawTo);
        Box("claw machine", a, b, 5, 1.12f, i => new[] { (0.3f, 0.3f), (0.7f, 0.3f), (0.3f, 0.7f), (0.7f, 0.7f) }.Select(p => a + (b - a) * new Vector3(p.Item1, (i + 0.6f) / 5, p.Item2)).ToArray());
        // The photo booth. A player counts where their feet are, which is under its floor: everywhere in it is what there is at their heads
        Box("photo booth", new(-side + 0.06f, D - 0.6f, CinemaPlan.BoothFrom + 0.06f), new(CinemaPlan.BoothFront - 0.06f, D + 2.1f, CinemaPlan.BoothGlassZ), 2, 1f, _ => [new(CinemaPlan.BoothX - CinemaPlan.BoothApart, D + 1.2f, CinemaPlan.BoothSeatZ), new(CinemaPlan.BoothX + CinemaPlan.BoothApart, D + 1.2f, CinemaPlan.BoothSeatZ)]);
        // The fortune teller, who also counts where the feet would be
        const float half = CinemaPlan.TellerHalf - 0.04f, z = CinemaPlan.TellerZ; Box("fortune teller", new(-side + 0.04f, D - 0.2f, z - half), new(CinemaPlan.TellerFront - 0.03f, D + CinemaPlan.TellerGlass, z + half), 2, 1f, _ => [new(CinemaPlan.TellerFront - 0.45f, D + 1.5f, z - 0.2f), new(CinemaPlan.TellerFront - 0.45f, D + 1.5f, z + 0.2f)]);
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

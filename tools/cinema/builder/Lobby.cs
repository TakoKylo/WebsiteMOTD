using System.Numerics;
using WebsiteMOTD;

/// <summary>The lobby: a high middle between columns, lower sides. Snack bar in front of you, games on the right, the photo booth on the left.</summary>
sealed partial class Lobby : Builder
{
    const float Z0 = CinemaPlan.LobbyFrom, Z1 = CinemaPlan.LobbyTo, H = CinemaPlan.LobbyHalf, CX = CinemaPlan.ColumnX;
    const float Side = D + 5f, Nave = D + 8.4f;         // the ceilings
    const float Beam0 = D + 4.4f, Beam1 = D + 5.55f;    // the beam that lies on the columns
    const float NaveHalf = CX - 0.38f;
    static readonly float[] Cols = CinemaPlan.ColumnZ;

    public Lobby(Model model, List<Lamp> lamps, Art art) : base(model, lamps, art, Zone.Lobby) { }

    public void Build()
    {
        m.Zone = Zone.Lobby;
        Floor(); Columns(); Ceilings(); Walls(); Chandelier(new(0f, 0f, CinemaPlan.SofaZ)); Sofa(); FilmMachine(); Bar(); Games(); LeftSide(); HallDoors();
        foreach (var (x, z) in new[] { (-11.3f, -29f), (11.3f, -29f), (-10.6f, -7.7f), (10.6f, -7.7f) }) Palm(new(x, D, z));
    }

    // ---- floor ----

    void Floor()
    {
        var chart = m.NewChart("lobby floor", new(-H, D, Z0), X * (2f * H), Z * (Z1 - Z0), Y, 15f); void Mapped(Mat mat, Vector4 tint) { On(mat, tint); m.Chart = chart; }
        void Rect(Mat mat, Vector4 tint, float x0, float z0, float x1, float z1) { Mapped(mat, tint); m.Flat(new(x0, D, z0), new(x1, D, z0), new(x1, D, z1), new(x0, D, z1), Y); }
        Vector4 cream = Rgb(226, 208, 176), dark = Rgb(30, 60, 60), red = Rgb(120, 28, 36), black = Rgb(36, 36, 40); const float in1 = CinemaPlan.RugHalf;
        // The middle: stone at the doors, then carpet up to the bar, round the sofa a disc of terrazzo
        float c0 = CinemaPlan.RugFrom, c1 = CinemaPlan.TilesFrom; var centre = new Vector2(0f, CinemaPlan.SofaZ); const float disc = CinemaPlan.SofaDisc;
        Rect(Mat.Terrazzo, cream, -NaveHalf, Z0, NaveHalf, c0); foreach (int s in new[] { -1, 1 }) Rect(Mat.Terrazzo, cream, s < 0 ? -NaveHalf : in1, c0, s < 0 ? -in1 : NaveHalf, Z1);
        var field = new Vector4(-in1, c0, in1, c1); const int parts = 48; Mapped(Mat.Carpet, Vector4.One);
        for (int i = 0; i < parts; i++) { float a = MathF.Tau * i / parts, b = MathF.Tau * (i + 1) / parts; Tile([Polar(centre, disc, a), Polar(centre, 16f, a), Polar(centre, 16f, b), Polar(centre, disc, b)], field, D, Y); }
        for (int i = 0; i < parts; i++) { float a = MathF.Tau * i / parts, b = MathF.Tau * (i + 1) / parts; Mapped(Mat.Terrazzo, black); Tile([Polar(centre, disc - 0.35f, a), Polar(centre, disc, a), Polar(centre, disc, b), Polar(centre, disc - 0.35f, b)], field, D, Y); Mapped(Mat.Terrazzo, i / 3 % 2 == 0 ? cream : red); Tile([Polar(centre, 1.2f, a), Polar(centre, disc - 0.35f, a), Polar(centre, disc - 0.35f, b), Polar(centre, 1.2f, b)], field, D, Y); }
        // In front of the bar: marble, black and cream, laid cornerwise
        float b0 = c1, bx = CinemaPlan.TilesHalf; const float t = 0.62f; var apron = new Vector4(-bx, b0, bx, Z1); for (int i = -20; i <= 20; i++) for (int j = -20; j <= 20; j++) { var c = new Vector2((i + j) * t / 1.41421356f, -11.3f + (i - j) * t / 1.41421356f); if (MathF.Abs(c.X) > bx + t || c.Y < b0 - t || c.Y > Z1 + t) continue; bool on = ((i & 1) == 0) ^ ((j & 1) == 0); Mapped(on ? Mat.Noir : Mat.Marble, on ? Vector4.One : Rgb(232, 218, 194)); float r = t / 1.41421356f; Tile([c + new Vector2(r, 0), c + new Vector2(0, r), c - new Vector2(r, 0), c - new Vector2(0, r)], apron, D, Y); }
        foreach (int s in new[] { -1, 1 }) Rect(Mat.Carpet, Vector4.One, s < 0 ? -in1 : bx, c1, s < 0 ? -bx : in1, Z1);
        // The sides: dark terrazzo in fields with cream between
        foreach (int s in new[] { -1, 1 })
        {
            float x0 = NaveHalf, x1 = H; int nz = 6; float dz = (Z1 - Z0) / nz; const float band = 0.34f; void S(Mat mat, Vector4 tint, float a, float za, float b, float zb) => Rect(mat, tint, s < 0 ? -b : a, za, s < 0 ? -a : b, zb);
            S(Mat.Terrazzo, black, x0, Z0, x0 + 1.05f, Z1); for (int i = 0; i < nz; i++) { float za = Z0 + i * dz, zb = za + dz; S(Mat.Terrazzo, cream, x0 + 1.05f, za, x1, za + band); S(Mat.Terrazzo, cream, x0 + 1.05f, za + band, x0 + 1.05f + band, zb); S(Mat.Terrazzo, cream, x1 - band, za + band, x1, zb); S(Mat.Terrazzo, i % 2 == 0 ? dark : red, x0 + 1.05f + band, za + band, x1 - band, zb); }
            On(Mat.Brass, Gold); for (int i = 0; i <= nz; i++) foreach (float o in new[] { 0f, band }) { if (i == nz && o > 0f || i == 0 && o == 0f) continue; Inlay(new(s * (x0 + 1.05f), Z0 + i * dz + o), new(s * x1, Z0 + i * dz + o), D, 0.012f); } foreach (float x in new[] { x0, x0 + 1.05f, x0 + 1.05f + band, x1 - band }) Inlay(new(s * x, Z0), new(s * x, Z1), D, 0.014f);
            foreach (float x in new[] { in1 }) Inlay(new(s * x, c0), new(s * x, Z1), D, 0.03f); Inlay(new(s * bx, c1), new(s * bx, Z1), D, 0.03f);
        }
        On(Mat.Brass, Gold); Inlay(new(-in1, c0), new(in1, c0), D, 0.03f); Inlay(new(-in1, c1), new(in1, c1), D, 0.03f); for (int i = 0; i < parts; i++) { float a = MathF.Tau * i / parts, b = MathF.Tau * (i + 1) / parts; foreach (float r in new[] { disc, disc - 0.35f }) Inlay(Polar(centre, r, a), Polar(centre, r, b), D, 0.026f); if (i % 3 == 0) Inlay(Polar(centre, 1.2f, a), Polar(centre, disc - 0.35f, a), D, 0.014f); }
        // Mats inside the doors, let into the floor
        foreach (int s in new[] { -1, 1 }) { float x0 = s < 0 ? -CinemaPlan.WayInTo : CinemaPlan.WayInFrom, x1 = x0 + CinemaPlan.WayInTo - CinemaPlan.WayInFrom; On(Mat.Pile, Rgb(34, 30, 30)); m.Panel("mat", new(x0, D + 0.008f, Z0 + 0.12f), X * (x1 - x0), Z * 1.7f, 14f); On(Mat.Brass, Gold); foreach (var (a, b, c, d) in new[] { (x0 - 0.05f, Z0 + 0.07f, x1 + 0.05f, Z0 + 0.12f), (x0 - 0.05f, Z0 + 1.82f, x1 + 0.05f, Z0 + 1.87f), (x0 - 0.05f, Z0 + 0.12f, x0, Z0 + 1.82f), (x1, Z0 + 0.12f, x1 + 0.05f, Z0 + 1.82f) }) m.Box(new(a, D, b), new(c, D + 0.012f, d), 0f, Model.Side.Top); }
    }

    // ---- columns and beams ----

    void Columns()
    {
        foreach (int s in new[] { -1, 1 }) foreach (float z in Cols)
        {
            var at = new Vector3(s * CX, D, z); const float r = CinemaPlan.ColumnRadius; float h = Beam0 - D;
            On(Mat.Noir); m.Lathe(at, Y, [new(0f, 0f), new(r + 0.02f, 0f), new(r + 0.02f, 0.30f), new(r - 0.02f, 0.34f), new(r - 0.02f, 0.40f)], 32); On(Mat.Brass, Gold); m.Lathe(at + Y * 0.34f, Y, [new(r - 0.03f, 0f), new(r + 0.012f, 0.02f), new(r + 0.012f, 0.07f), new(r - 0.03f, 0.1f), new(r - 0.1f, 0.1f)], 32);
            On(Mat.Marble, Rgb(238, 220, 188)); m.Fluted(at + Y * 0.44f, r - 0.05f, h - 1.34f, 20, 0.035f, 5, 5);
            // The capital: rings of leaves like a fountain, lit from inside
            On(Mat.Brass, Gold); m.Lathe(at + Y * (h - 0.92f), Y, [new(r - 0.1f, 0f), new(r, 0.02f), new(r, 0.08f), new(r - 0.07f, 0.1f)], 32); m.LetsLightBy = true; m.Lathe(at + Y * (h - 0.16f), Y, [new(r - 0.1f, 0f), new(r + 0.36f, 0.04f), new(r + 0.36f, 0.16f), new(0.2f, 0.16f)], 32); m.LetsLightBy = false;
            m.Split = 0f; m.Shining(WarmGlow, 1.1f); m.Lathe(at + Y * (h - 0.82f), Y, [new(r - 0.06f, -0.012f), new(r - 0.03f, 0.3f), new(r + 0.06f, 0.5f), new(r + 0.22f, 0.66f), new(r + 0.25f, 0.695f)], 24); On(Mat.Brass, Gold);
            m.BothSides(() => { for (int k = 0; k < 24; k++) { float a = MathF.Tau * k / 24f, w = MathF.Tau / 24f * 0.3f; var pts = new[] { (0f, r - 0.02f), (0.3f, r + 0.0f), (0.52f, r + 0.1f), (0.68f, r + 0.28f) }; for (int j = 0; j + 1 < pts.Length; j++) { Vector3 P(int i, float e) => at + new Vector3(MathF.Cos(a + e * w * (1f - i * 0.1f)) * pts[i].Item2, h - 0.82f + pts[i].Item1, MathF.Sin(a + e * w * (1f - i * 0.1f)) * pts[i].Item2); var o = new Vector3(MathF.Cos(a), -0.35f, MathF.Sin(a)); m.Quad(new(P(j, -1), Vector3.Normalize(o), default), new(P(j, 1), Vector3.Normalize(o), new(0.1f, 0)), new(P(j + 1, 1), Vector3.Normalize(o), new(0.1f, 0.4f)), new(P(j + 1, -1), Vector3.Normalize(o), new(0f, 0.4f)), o); } } }); m.Split = 1.4f;
            m.Halo(at + Y * (h - 0.4f), 1.3f, WarmGlow, 0.16f); for (int k = 0; k < 6; k++) { float a = MathF.Tau * k / 6f; lamps.Add(Lamp.Disc(zone, at + new Vector3(MathF.Cos(a) * (r + 0.18f), h - 0.38f, MathF.Sin(a) * (r + 0.18f)), new(MathF.Cos(a), 0.25f, MathF.Sin(a)), 0.14f, L(WarmGlow, 4.5f))); }
        }
        // The beam over them, and over it the wall of the high middle, with lunettes of coloured glass
        foreach (int s in new[] { -1, 1 })
        {
            float inner = s * NaveHalf, outer = s * (CX + 0.38f); var n = X * -s; var from = s < 0 ? new Vector3(inner, 0, Z0) : new Vector3(inner, 0, Z1); var along = Z * (s < 0 ? Z1 - Z0 : Z0 - Z1);
            On(Mat.Marble, Rgb(232, 212, 178)); m.Panel("beam", from + Y * Beam0, along, Y * (Beam1 - Beam0), 10f); m.Panel("beam outside", (s < 0 ? new Vector3(outer, Beam0, Z1) : new Vector3(outer, Beam0, Z0)), -along, Y * (Side - Beam0), 8f); m.Panel("beam under", s < 0 ? new Vector3(outer, Beam0, Z1) : new Vector3(inner, Beam0, Z1), X * 0.76f, Z * (Z0 - Z1), 10f);
            On(Mat.Paint, Rgb(20, 78, 78, 1.1f)); m.Box(new(inner - s * 0.02f, Beam0 + 0.34f, Z0), new(inner, Beam0 + 0.86f, Z1), 0f, s < 0 ? Model.Side.Right : Model.Side.Left); On(Mat.Brass, Gold); foreach (float y in new[] { 0f, 0.30f, 0.86f, 1.09f }) m.Box(new(inner - s * 0.05f, Beam0 + y, Z0), new(inner, Beam0 + y + 0.045f, Z1), 0.01f, Model.Side.All & ~(Model.Side.Back | Model.Side.Front));
            // Zigzags along it
            m.Split = 0f; float step = 0.38f; for (float z = Z0 + 0.2f; z < Z1 - 0.2f; z += step * 2f) { m.Beam(new(inner - s * 0.03f, Beam0 + 0.40f, z), new(inner - s * 0.03f, Beam0 + 0.80f, z + step), 0.03f, 0.035f); m.Beam(new(inner - s * 0.03f, Beam0 + 0.80f, z + step), new(inner - s * 0.03f, Beam0 + 0.40f, z + step * 2f), 0.03f, 0.035f); } m.Split = 1.4f;
            On(Mat.Plaster, Rgb(208, 176, 132)); m.Panel("clerestory", from + Y * Beam1, along, Y * (Nave - Beam1), 10f);
            var bays = new[] { (Z0, Cols[0]), (Cols[0], Cols[1]), (Cols[1], Cols[2]), (Cols[2], Z1) };
            foreach (var (za, zb) in bays)
            {
                float zc = (za + zb) / 2f, half = MathF.Min((zb - za) / 2f - 0.75f, 2.2f), rise = MathF.Min(half * 0.82f, 1.9f); var o = new Vector3(inner - s * 0.02f, Beam1 + 0.22f, zc); const int rays = 9;
                for (int i = 0; i < rays; i++) for (int ring = 0; ring < 2; ring++) { float a = MathF.PI * i / rays, b = MathF.PI * (i + 1) / rays, k0 = ring == 0 ? 0.22f : 0.63f, k1 = ring == 0 ? 0.6f : 0.95f; Vector2 E(float r, float k) => new(MathF.Cos(r) * half * k, MathF.Sin(r) * rise * k); var tone = (i + ring) % 3 == 0 ? Rgb(255, 176, 84) : (i + ring) % 3 == 1 ? Rgb(255, 104, 70) : Rgb(84, 214, 200); m.Split = 0f; m.Shining(tone, (i + ring) % 3 == 0 ? 0.85f : 0.62f); m.Fill(Outline.Of([E(a, k0), E(a, k1), E((a + b) / 2f, k1 * 1.012f), E(b, k1), E(b, k0)]), p => o + Z * p.X + Y * p.Y + n * 0.0f, n); }
                m.Split = 1.4f; On(Mat.Brass, Gold); for (int i = 0; i <= rays; i++) { float a = MathF.PI * i / rays; m.Beam(o + n * 0.01f + Z * (MathF.Cos(a) * half * 0.2f) + Y * (MathF.Sin(a) * rise * 0.2f), o + n * 0.01f + Z * (MathF.Cos(a) * half) + Y * (MathF.Sin(a) * rise), 0.03f, 0.035f); } foreach (float k in new[] { 0.2f, 0.615f, 0.98f }) m.Tube(Enumerable.Range(0, 21).Select(i => { float a = MathF.PI * i / 20f; return o + n * 0.01f + Z * (MathF.Cos(a) * half * k) + Y * (MathF.Sin(a) * rise * k); }).ToArray(), k > 0.9f ? 0.045f : 0.02f, 7); m.Box(o + new Vector3(-0.06f, -0.07f, -half - 0.06f), o + new Vector3(0.06f, 0f, half + 0.06f), 0.015f);
                lamps.Add(Lamp.Panel(zone, o + Y * rise * 0.45f + n * 0.12f, Vector3.Cross(Y, n) * (half * 0.7f), Y * (rise * 0.35f), L(Rgb(255, 176, 104), 0.9f)));
            }
            foreach (float z in Cols) { On(Mat.Marble, Rgb(232, 212, 178)); m.Box(new(inner - s * 0.16f, Beam1 + 0.02f, z - 0.34f), new(inner, Nave - 0.5f, z + 0.34f), 0.03f); On(Mat.Brass, Gold); for (int k = -1; k <= 1; k++) m.Box(new(inner - s * 0.19f, Beam1 + 0.05f, z + k * 0.2f - 0.035f), new(inner - s * 0.15f, Nave - 0.7f, z + k * 0.2f + 0.035f), 0.01f); }
        }
    }

    // ---- ceilings ----

    void Ceilings()
    {
        // The high one goes up in three steps, each hiding a line of light
        float za = Z0, zb = Z1, half = NaveHalf, y = Nave; Vector4 plaster = Rgb(240, 216, 176); const int steps = 3; const float inset = 1.35f, rise = 0.34f;
        for (int k = 0; k < steps; k++)
        {
            float x1 = half - inset * k, x0 = x1 - inset, z0 = za + inset * k, z1 = zb - inset * k; var tint = k == 1 ? Rgb(196, 152, 104) : plaster; On(Mat.Plaster, tint);
            m.Panel("nave " + k, new(-x1, y, z1), X * (2f * x1), Z * (z0 - z1), 9f, new Vector4(x1 - x0, inset, x1 + x0, z1 - z0 - inset));
            On(Mat.Plaster, plaster); float y1 = y + rise; m.Panel("riser", new(-x0, y, z0 + inset), Z * (z1 - z0 - 2f * inset), Y * rise, 10f); m.Panel("riser", new(x0, y, z1 - inset), Z * -(z1 - z0 - 2f * inset), Y * rise, 10f); m.Panel("riser", new(x0, y, z0 + inset), X * (-2f * x0), Y * rise, 10f); m.Panel("riser", new(-x0, y, z1 - inset), X * (2f * x0), Y * rise, 10f);
            // The lip in front of the light
            On(Mat.Brass, Gold); Vector3[] path = [new(-x0, y, z0 + inset), new(x0, y, z0 + inset), new(x0, y, z1 - inset), new(-x0, y, z1 - inset)]; Vector3[] outs = [Z, -X, -Z, X]; m.Moulding(path, true, Y, i => outs[i], [new(-0.16f, -0.0f), new(-0.02f, -0.02f), new(0.05f, 0.01f), new(0.06f, 0.09f), new(0.02f, 0.11f), new(-0.1f, 0.11f)]);
            foreach (var (a, b) in new[] { (new Vector3(-x0 - 0.02f, y1 - 0.13f, z0 + inset), new Vector3(-x0 - 0.02f, y1 - 0.13f, z1 - inset)), (new Vector3(x0 + 0.02f, y1 - 0.13f, z0 + inset), new Vector3(x0 + 0.02f, y1 - 0.13f, z1 - inset)), (new Vector3(-x0, y1 - 0.13f, z0 + inset - 0.02f), new Vector3(x0, y1 - 0.13f, z0 + inset - 0.02f)), (new Vector3(-x0, y1 - 0.13f, z1 - inset + 0.02f), new Vector3(x0, y1 - 0.13f, z1 - inset + 0.02f)) })
            { var inwards = MathF.Abs(a.X - b.X) < 0.01f ? X * -MathF.Sign(a.X) : Z * (a.Z < (z0 + z1) / 2f ? 1f : -1f); var mid = (a + b) / 2f + inwards * 0.16f; lamps.Add(Lamp.Panel(zone, mid, (b - a) / 2f, Vector3.Cross(Vector3.Normalize(b - a), Vector3.Normalize(Y * 0.8f + inwards)) * -0.055f, L(Rgb(255, 190, 112), 9f))); if (lamps[^1].N.Y < 0f) { lamps[^1].N = -lamps[^1].N; } }
            y = y1;
        }
        {
            float x1 = half - inset * steps, z0 = za + inset * steps, z1 = zb - inset * steps; On(Mat.Plaster, plaster); m.Panel("nave top", new(-x1, y, z1), X * (2f * x1), Z * (z0 - z1), 9f);
            // A sun of gold around the chandelier
            var c = new Vector3(0f, y - 0.012f, CinemaPlan.SofaZ); On(Mat.Brass, OldGold); for (int i = 0; i < 48; i++) { float a = MathF.Tau * i / 48f, r1 = i % 4 == 0 ? 4.0f : i % 2 == 0 ? 3.1f : 2.4f; var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var sd = Vector3.Cross(d, Y); m.Split = 0f; m.Quad(new(c + d * 0.9f - sd * 0.045f, -Y, default), new(c + d * 0.9f + sd * 0.045f, -Y, new(0.1f, 0)), new(c + d * r1 + sd * 0.006f, -Y, new(0.1f, 3)), new(c + d * r1 - sd * 0.006f, -Y, new(0, 3)), -Y); } m.Split = 1.4f; m.Lathe(c, -Y, [new(1.0f, -0.02f), new(1.0f, 0.05f), new(0.86f, 0.1f), new(0.8f, 0.05f), new(0.4f, 0.05f), new(0.34f, 0.12f), new(0f, 0.16f)], 40);
            for (int i = 0; i < 3; i++) { float r = 4.2f + 0.16f * i; m.Tube(Enumerable.Range(0, 64).Select(k => { float a = MathF.Tau * k / 64f; return c + new Vector3(MathF.Cos(a) * r, 0f, MathF.Sin(a) * r); }).ToArray(), 0.02f, 5, true); }
        }
        // The low ones on the sides: fields with a dome of milk glass in each
        foreach (int s in new[] { -1, 1 })
        {
            float x0 = CX + 0.38f, x1 = H; On(Mat.Plaster, Rgb(226, 196, 150)); m.Panel("side ceiling", new(s < 0 ? -x1 : x0, Side, Z1), X * (x1 - x0), Z * (Z0 - Z1), 9f); float xc = s * (x0 + x1) / 2f;
            On(Mat.Marble, Rgb(232, 212, 178)); foreach (float z in Cols) m.Box(new(s * x0, Side - 0.34f, z - 0.26f), new(s * x1, Side, z + 0.26f), 0.03f, Model.Side.All & ~(Model.Side.Top | Model.Side.Left | Model.Side.Right)); On(Mat.Brass, Gold); foreach (float z in Cols) foreach (float e in new[] { -0.27f, 0.23f }) m.Box(new(s * x0, Side - 0.36f, z + e), new(s * x1, Side - 0.31f, z + e + 0.04f), 0f, Model.Side.All & ~(Model.Side.Left | Model.Side.Right));
            foreach (float z in new[] { (Z0 + Cols[0]) / 2f, (Cols[0] + Cols[1]) / 2f, (Cols[1] + Cols[2]) / 2f, (Cols[2] + Z1) / 2f })
            {
                var c = new Vector3(xc, Side, z); On(Mat.Brass, Gold); m.Lathe(c, -Y, [new(0.78f, 0f), new(0.78f, 0.05f), new(0.7f, 0.08f), new(0.6f, 0.05f), new(0.6f, 0.02f)], 32); for (int i = 0; i < 12; i++) { float a = MathF.Tau * i / 12f; var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); m.Beam(c + d * 0.8f - Y * 0.012f, c + d * (i % 3 == 0 ? 1.6f : 1.15f) - Y * 0.012f, 0.035f, 0.024f); m.Tube(Enumerable.Range(0, 5).Select(k => { float t = k / 4f * MathF.PI / 2f; return c + d * (0.58f * MathF.Cos(t)) - Y * (0.04f + 0.24f * MathF.Sin(t)); }).ToArray(), 0.012f, 5); }
                m.Split = 0f; m.Shining(WarmGlow, 1.45f); m.Lathe(c, -Y, [new(0.58f, 0.03f), new(0.53f, 0.12f), new(0.4f, 0.2f), new(0.2f, 0.25f), new(0f, 0.265f)], 24); m.Split = 1.4f; m.Halo(c - Y * 0.3f, 1.5f, WarmGlow, 0.25f); lamps.Add(Lamp.Bulb(zone, c - Y * 0.34f, 0.3f, L(WarmGlow, 23f)));
            }
        }
    }

    void Chandelier(Vector3 at)
    {
        float top = Nave + 1.02f, y = Nave - 1.1f; On(Mat.Brass, Gold); m.Rod(new(at.X, y + 0.3f, at.Z), new(at.X, top, at.Z), 0.035f, 8); m.Ball(new(at.X, y + 0.45f, at.Z), 0.16f, 14, 8);
        var tiers = new (float r, float y, float length, int count)[] { (1.75f, 0f, 0.62f, 56), (1.3f, -0.34f, 0.62f, 42), (0.86f, -0.68f, 0.6f, 28), (0.44f, -1.0f, 0.55f, 14) }; int n = 0;
        foreach (var t in tiers)
        {
            var c = new Vector3(at.X, y + t.y, at.Z); On(Mat.Brass, Gold); foreach (float d in new[] { 0f, -0.09f }) m.Tube(Enumerable.Range(0, 40).Select(i => { float a = MathF.Tau * i / 40f; return c + new Vector3(MathF.Cos(a) * t.r, d, MathF.Sin(a) * t.r); }).ToArray(), 0.018f, 6, true); for (int i = 0; i < 6; i++) { float a = MathF.Tau * i / 6f; m.Beam(c, c + new Vector3(MathF.Cos(a) * t.r, 0f, MathF.Sin(a) * t.r), 0.02f, 0.03f, 0f, false); }
            m.Split = 0f; for (int i = 0; i < t.count; i++) { float a = MathF.Tau * i / t.count; var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var p = c + d * t.r - Y * 0.05f; m.Shining(i % 2 == 0 ? Rgb(255, 214, 150) : Rgb(255, 232, 190), i % 2 == 0 ? 1.5f : 1.15f, Shine.Twinkle, Model.Random(n++, 9)); m.Oriented(p - Y * t.length / 2f, d, Y, Vector3.Cross(d, Y), new(0.018f, t.length / 2f, 0.028f)); m.BothSides(() => m.Three(new(p - Y * (t.length + 0.09f), d, default), new(p - Y * t.length + Vector3.Cross(d, Y) * 0.028f, d, default), new(p - Y * t.length - Vector3.Cross(d, Y) * 0.028f, d, default), d)); } m.Split = 1.4f;
        }
        On(Mat.Brass, Gold); m.Ball(new(at.X, y - 1.72f, at.Z), 0.1f, 12, 8); m.Halo(new(at.X, y - 0.6f, at.Z), 4.2f, WarmGlow, 0.3f); m.Halo(new(at.X, y - 0.6f, at.Z), 2.2f, WarmGlow, 0.35f); lamps.Add(Lamp.Bulb(zone, new(at.X, y - 0.6f, at.Z), 1.0f, L(Rgb(255, 206, 136), 15f)));
    }

    // ---- walls ----

    /// <summary>Walnut below, silk above, a rail between them. From left to right as you look at it.</summary>
    void Panelling(string name, Vector3 from, Vector3 to, float top, Vector4 silk, params Vector4[] holes)
    {
        var r = Vector3.Normalize(to - from); var n = Vector3.Normalize(Vector3.Cross(Y, r)); float w = (to - from).Length(); const float rail = 1.25f; Vector3 At(float x, float y, float d) => from + r * x + Y * y + n * d;
        On(Mat.Walnut, Walnut); m.Panel(name + " foot", from, r * w, Y * rail, 14f, holes.Select(h => h with { W = MathF.Min(h.W, rail) }).ToArray()); On(Mat.Damask, silk); m.Panel(name + " silk", from + Y * rail, r * w, Y * (top - D - rail), 14f, holes.Where(h => h.W > rail).Select(h => new Vector4(h.X, MathF.Max(0f, h.Y - rail), h.Z, h.W - rail)).ToArray());
        // Pieces between the holes get skirting, rail and raised fields
        var cuts = new List<(float, float)>(); float x = 0f; foreach (var h in holes.Where(h => h.Y < 0.2f).OrderBy(h => h.X)) { cuts.Add((x, h.X)); x = h.Z; } cuts.Add((x, w));
        foreach (var (a, b) in cuts)
        {
            if (b - a < 0.12f) continue; void Bar(Mat mat, Vector4 tint, float y0, float y1, float d) { On(mat, tint); m.Oriented(At((a + b) / 2f, (y0 + y1) / 2f, d / 2f), r, Y, n, new((b - a) / 2f, (y1 - y0) / 2f, d / 2f), MathF.Min(0.01f, d * 0.3f), Model.Side.All & ~Model.Side.Back); }
            Bar(Mat.Noir, Vector4.One, 0f, 0.16f, 0.035f); Bar(Mat.Walnut, DarkWalnut, rail - 0.06f, rail + 0.03f, 0.05f); Bar(Mat.Brass, Gold, rail + 0.03f, rail + 0.055f, 0.03f); int fields = Math.Max(1, (int)MathF.Round((b - a) / 1.15f)); float fw = (b - a) / fields;
            for (int i = 0; i < fields; i++) { float c = a + (i + 0.5f) * fw; if (fw < 0.35f) continue; On(Mat.Walnut, Rgb(112, 64, 36)); m.Oriented(At(c, 0.68f, 0.012f), r, Y, n, new(fw / 2f - 0.13f, 0.38f, 0.012f), 0.012f, Model.Side.All & ~Model.Side.Back); On(Mat.Brass, OldGold); foreach (var (dx, dy, hx, hy) in new[] { (0f, 0.42f, fw / 2f - 0.09f, 0.006f), (0f, -0.42f, fw / 2f - 0.09f, 0.006f), (fw / 2f - 0.09f, 0f, 0.006f, 0.42f), (-fw / 2f + 0.09f, 0f, 0.006f, 0.42f) }) m.Oriented(At(c + dx, 0.68f + dy, 0.006f), r, Y, n, new(hx, hy, 0.006f), 0f, Model.Side.All & ~Model.Side.Back); }
        }
        On(Mat.Brass, Gold); m.Moulding([from + Y * (top - D), to + Y * (top - D)], false, Y, _ => n, [new(0f, -0.30f), new(0.03f, -0.29f), new(0.035f, -0.24f), new(0.06f, -0.23f), new(0.07f, -0.14f), new(0.13f, -0.08f), new(0.14f, 0f)]);
    }

    void Pilaster(Vector3 at, Vector3 n, float top)
    {
        var r = Right(n); On(Mat.Noir); m.Oriented(at + n * 0.09f + Y * 0.2f, r, Y, n, new(0.36f, 0.2f, 0.09f), 0.015f, Model.Side.All & ~Model.Side.Back); float h = top - D - 0.4f; On(Mat.Marble, Rgb(238, 220, 188)); m.Oriented(at + n * 0.07f + Y * (0.4f + h / 2f), r, Y, n, new(0.31f, h / 2f, 0.07f), 0.015f, Model.Side.All & ~Model.Side.Back);
        On(Mat.Brass, Gold); for (int k = -1; k <= 1; k++) m.Oriented(at + n * 0.145f + r * (k * 0.17f) + Y * (0.4f + h / 2f), r, Y, n, new(0.03f, h / 2f - 0.35f, 0.012f), 0.006f, Model.Side.All & ~Model.Side.Back); foreach (float y in new[] { 0.42f, h + 0.12f, h + 0.3f }) m.Oriented(at + n * 0.09f + Y * y, r, Y, n, new(0.34f, 0.025f, 0.1f), 0.01f, Model.Side.All & ~Model.Side.Back);
    }

    void Walls()
    {
        var silk = Rgb(146, 30, 42); foreach (int s in new[] { -1, 1 })
        {
            // The long sides
            Vector3 a = new(s * H, D, s < 0 ? Z0 : Z1), b = new(s * H, D, s < 0 ? Z1 : Z0); Panelling("side", a, b, Side, silk); foreach (float z in Cols) Pilaster(new(s * H, D, z), X * -s, Side);
            // Beside the middle, at the front and at the back
            Panelling("front side", s < 0 ? new(-CX, D, Z0) : new(H, D, Z0), s < 0 ? new(-H, D, Z0) : new(CX, D, Z0), Side, silk);
            Panelling("back side", s < 0 ? new(-H, D, Z1) : new(CX, D, Z1), s < 0 ? new(-CX, D, Z1) : new(H, D, Z1), Side, silk);
            foreach (float z in new[] { Z0, Z1 }) Pilaster(new(s * CX, D, z), Z * (z == Z0 ? 1f : -1f), Beam0);
        }
        // The front, from inside: doors, and over them a greeting
        const float da = CinemaPlan.WayInFrom, db = CinemaPlan.WayInTo, dh = CinemaPlan.WayInHeight; Panelling("front", new(CX, D, Z0), new(-CX, D, Z0), Nave, silk, new Vector4(CX - db, 0f, CX - da, dh), new Vector4(CX + da, 0f, CX + db, dh));
        On(Mat.Brass, Gold); foreach (int s in new[] { -1, 1 }) { m.Box(new(s * (da - 0.09f), D, Z0), new(s * (da - 0.004f), D + dh + 0.09f, Z0 + 0.06f), 0.012f); m.Box(new(s * (db + 0.004f), D, Z0), new(s * (db + 0.09f), D + dh + 0.09f, Z0 + 0.06f), 0.012f); m.Box(new(s * da, D + dh + 0.004f, Z0), new(s * db, D + dh + 0.09f, Z0 + 0.06f), 0.012f); }
        Neon("enjoy", new(0f, D + 5.2f, Z0 + 0.14f), -X, Y, 1.35f, NeonPink, 1.2f); Tube([new(5.2f, D + 4.2f, Z0 + 0.1f), new(-5.2f, D + 4.2f, Z0 + 0.1f)], NeonTeal, 2.2f, 0.022f, 10f, Shine.Steady, 0f, false, 0.25f, Z);
        Poster("giant goalie", new(0f, D + 2.25f, Z0), -X, 1.75f, null, false); foreach (int s in new[] { -1, 1 }) Sconce(new(s * 1.55f, D + 2.3f, Z0), Z, 0.6f, 5f);
        // The back: over the bar the boards, left and right the ways into the hall
        const float ax = CinemaPlan.AisleX, pd = CinemaPlan.PassDoorHalf, ph = CinemaPlan.PassDoorHeight; Panelling("back", new(-CX, D, Z1), new(CX, D, Z1), Nave, silk, new Vector4(CX - ax - pd, 0f, CX - ax + pd, ph), new Vector4(CX + ax - pd, 0f, CX + ax + pd, ph));
        // Posters and lamps along the sides
        string[] right = ["resurfacer", "blue line"], left = ["penalty box", "hat trick", "line change"];
        Poster(left[0], new(-H, D + 2.55f, -28f), Z, 1.75f, "coming"); Poster(left[1], new(-H, D + 2.55f, -22f), Z, 1.75f, "now"); Poster(left[2], new(-H, D + 2.55f, -16.2f), Z, 1.75f, "coming");
        Poster(right[0], new(H, D + 2.55f, -15.4f), -Z, 1.75f, "coming"); Poster(right[1], new(H, D + 2.55f, -10.4f), -Z, 1.75f, "coming");
        foreach (float z in Cols) { Sconce(new(-H + 0.15f, D + 2.9f, z), X, 0.62f, 5f); Sconce(new(H - 0.15f, D + 2.9f, z), -X, 0.62f, 5f); }
        Poster("five hole", new(-15f, D + 2.4f, Z1), X, 1.9f, "coming"); Poster("breakaway", new(15f, D + 2.4f, Z1), X, 1.9f, "now"); Poster("ghost", new(-15f, D + 2.4f, Z0), -X, 1.9f, "coming"); Poster("twister", new(15f, D + 2.4f, Z0), -X, 1.9f, "now");
        foreach (float x in new[] { -17.4f, -12.6f, 12.6f, 17.4f }) { Sconce(new(x, D + 2.5f, Z0), Z, 0.6f, 5f); Sconce(new(x, D + 2.5f, Z1), -Z, 0.6f, 5f); }
        // A door nobody but the staff goes through
        var sd = new Vector3(-18.2f, D, Z1); On(Mat.Walnut, DarkWalnut); m.Box(sd + new Vector3(-0.5f, 0f, -0.05f), sd + new Vector3(0.5f, 2.2f, 0f), 0.01f); On(Mat.Brass, Gold); m.Box(sd + new Vector3(-0.57f, 0f, -0.07f), sd + new Vector3(-0.5f, 2.27f, 0f), 0.01f); m.Box(sd + new Vector3(0.5f, 0f, -0.07f), sd + new Vector3(0.57f, 2.27f, 0f), 0.01f); m.Box(sd + new Vector3(-0.57f, 2.2f, -0.07f), sd + new Vector3(0.57f, 2.27f, 0f), 0.01f); m.Ball(sd + new Vector3(0.4f, 1.0f, -0.1f), 0.032f, 10, 6); m.Box(sd + new Vector3(-0.3f, 1.55f, -0.06f), sd + new Vector3(0.3f, 1.69f, -0.045f), 0.004f); Painted("staff", sd + new Vector3(0f, 1.62f, -0.064f), X, Y, 0.06f, Rgb(40, 16, 12));
    }

    // ---- the ways into the hall ----

    void HallDoors()
    {
        const float ax = CinemaPlan.AisleX, half = CinemaPlan.PassDoorHalf, h = CinemaPlan.PassDoorHeight; int number = 0;
        foreach (int s in new[] { -1, 1 })
        {
            float cx = s * ax; var n = -Z; On(Mat.Brass, Gold); foreach (int e in new[] { -1, 1 }) { m.Box(new(cx + e * half, D, Z1 - 0.12f), new(cx + e * (half + 0.13f), D + h + 0.13f, Z1 + 0.02f), 0.02f); On(Mat.Noir); m.Box(new(cx + e * (half + 0.13f), D, Z1 - 0.07f), new(cx + e * (half + 0.34f), D + h + 0.34f, Z1), 0.015f); On(Mat.Brass, Gold); } m.Box(new(cx - half, D + h, Z1 - 0.12f), new(cx + half, D + h + 0.13f, Z1 + 0.02f), 0.02f); On(Mat.Noir); m.Box(new(cx - half - 0.13f, D + h + 0.13f, Z1 - 0.07f), new(cx + half + 0.13f, D + h + 0.34f, Z1), 0.015f);
            // The sign above: a lit box under a fan
            var c = new Vector3(cx, D + h + 0.78f, Z1); On(Mat.Paint, Rgb(16, 14, 16, 1.2f)); m.Box(c + new Vector3(-1.5f, -0.33f, -0.2f), c + new Vector3(1.5f, 0.33f, 0f), 0.02f); On(Mat.Brass, Gold); foreach (float y in new[] { -0.35f, 0.31f }) m.Box(c + new Vector3(-1.54f, y, -0.24f), c + new Vector3(1.54f, y + 0.045f, 0f), 0.01f); Neon("auditorium", c - Z * 0.215f, X, Y, 0.32f, NeonRed, 1.5f); foreach (float y in new[] { -0.26f, 0.26f }) Row(c + new Vector3(-1.4f, y, -0.2f), c + new Vector3(1.4f, y, -0.2f), n, 0.14f, 0.02f, Shine.Chase, 4f, 2.4f, 0.09f);
            var f = c + new Vector3(0f, 0.38f, -0.03f); for (int i = 0; i < 7; i++) { float a = MathF.PI * i / 7f, b = MathF.PI * (i + 1) / 7f; m.Split = 0f; m.Shining(i % 2 == 0 ? Rgb(255, 176, 84) : Rgb(84, 214, 200), 0.75f); m.Fill(Outline.Shape([new(MathF.Cos(a) * 0.4f, MathF.Sin(a) * 0.24f), new(MathF.Cos(a) * 1.4f, MathF.Sin(a) * 0.86f), new(MathF.Cos(b) * 1.4f, MathF.Sin(b) * 0.86f), new(MathF.Cos(b) * 0.4f, MathF.Sin(b) * 0.24f)]), p => f + new Vector3(p.X, p.Y, 0f), n); m.Split = 1.4f; } On(Mat.Brass, Gold); for (int i = 0; i <= 7; i++) { float a = MathF.PI * i / 7f; m.Beam(f + new Vector3(MathF.Cos(a) * 0.38f, MathF.Sin(a) * 0.22f, -0.01f), f + new Vector3(MathF.Cos(a) * 1.44f, MathF.Sin(a) * 0.89f, -0.01f), 0.025f, 0.03f); } foreach (float k in new[] { 0.28f, 1f }) m.Tube(Enumerable.Range(0, 19).Select(i => { float a = MathF.PI * i / 18f; return f + new Vector3(MathF.Cos(a) * 1.44f * k, MathF.Sin(a) * 0.89f * k, -0.01f); }).ToArray(), 0.026f, 7);
            lamps.Add(Lamp.Panel(zone, f + new Vector3(0f, 0.4f, -0.25f), X * 1.1f, Y * -0.3f, L(Rgb(255, 176, 104), 0.9f)));
            // Two leaves, padded, with portholes
            foreach (int e in new[] { -1, 1 }) PaddedLeaf("Hall door " + number++, new(cx + e * half, D, Z1 + 0.08f), X * (-e * half), h, n);
        }
    }

    void PaddedLeaf(string name, Vector3 hinge, Vector3 to, float h, Vector3 n)
    {
        m.Own = name; m.Pivots[name] = hinge; float w = to.Length() - 0.006f; var r = Vector3.Normalize(to); Vector3 At(float x, float y, float d) => hinge + r * x + Y * y + n * d; const float t = 0.035f; var hole = new Vector2(w * 0.5f, 1.85f); const float hr = 0.24f;
        On(Mat.Walnut, DarkWalnut); m.Oriented(At(w / 2f, h / 2f, 0f), r, Y, Vector3.Cross(r, Y), new(w / 2f - 0.003f, h / 2f - 0.006f, t - 0.01f), 0.006f);
        foreach (int side in new[] { 1, -1 })
        {
            // Red leather in diamonds, buttoned down with brass
            var o = n * side; On(Mat.Leather, Rgb(132, 20, 30, 1.1f)); const float dx = 0.21f, dy = 0.26f; float x0 = 0.1f, x1 = w - 0.1f, y0 = 0.42f, y1 = h - 0.12f; const int fine = 5; int nx = (int)MathF.Round((x1 - x0) / dx) * fine, ny = (int)MathF.Round((y1 - y0) / dy) * fine;
            float Puff(float x, float y) { float u = (x - x0) / (x1 - x0) * nx / fine, v = (y - y0) / (y1 - y0) * ny / fine; float p = MathF.Abs(MathF.Sin(MathF.PI * (u + v) / 1f)), q = MathF.Abs(MathF.Sin(MathF.PI * (u - v) / 1f)); float edge = MathF.Min(MathF.Min(x - x0, x1 - x), MathF.Min(y - y0, y1 - y)); float window = MathF.Max(0f, (new Vector2(x, y) - hole).Length() - hr - 0.02f); return MathF.Min(MathF.Sqrt(MathF.Min(p, 1f) * MathF.Min(q, 1f)) * 0.034f, MathF.Min(edge * 0.8f + 0.002f, window * 0.9f)); }
            m.Split = 0f; m.Sheet(nx, ny, (u, v) => { float x = x0 + (x1 - x0) * u, y = y0 + (y1 - y0) * v; return At(x, y, side * (t + Puff(x, y))); }, new((x1 - x0) / 0.8f, (y1 - y0) / 0.8f), false, o); m.Split = 1.4f;
            On(Mat.Brass, Gold); for (int i = 0; i <= nx / fine * 2; i++) for (int j = 0; j <= ny / fine * 2; j++) { if (((i + j) & 1) != 0) continue; float x = x0 + (x1 - x0) * i / (nx / fine * 2f), y = y0 + (y1 - y0) * j / (ny / fine * 2f); if ((new Vector2(x, y) - hole).Length() < hr + 0.05f || i == 0 || j == 0 || i == nx / fine * 2 || j == ny / fine * 2) continue; m.Lathe(At(x, y, side * (t + 0.002f)), o, [new(0.013f, 0f), new(0.009f, 0.006f), new(0f, 0.009f)], 6); }
            m.Oriented(At(w / 2f, 0.22f, side * (t + 0.004f)), r, Y, Vector3.Cross(r, Y), new(w / 2f - 0.06f, 0.18f, 0.004f), 0.003f); foreach (var (cx, cy, hx, hy) in new[] { (w / 2f, y1 + 0.03f, w / 2f - 0.05f, 0.018f), (w / 2f, y0 - 0.02f, w / 2f - 0.05f, 0.012f), (0.07f, (y0 + y1) / 2f, 0.018f, (y1 - y0) / 2f + 0.04f), (w - 0.07f, (y0 + y1) / 2f, 0.018f, (y1 - y0) / 2f + 0.04f) }) m.Oriented(At(cx, cy, side * (t + 0.008f)), r, Y, Vector3.Cross(r, Y), new(hx, hy, 0.01f), 0.004f);
            // The porthole and the handle
            var c = At(hole.X, hole.Y, 0f); m.Lathe(c, o, [new(hr + 0.04f, t), new(hr + 0.035f, t + 0.045f), new(hr, t + 0.055f), new(hr - 0.03f, t + 0.045f), new(hr - 0.03f, t)], 28); for (int i = 0; i < 8; i++) { float a = MathF.Tau * i / 8f; m.Ball(c + (r * MathF.Cos(a) + Y * MathF.Sin(a)) * (hr + 0.004f) + o * (t + 0.052f), 0.009f, 6, 4); }
            m.Split = 0f; m.Shining(Rgb(255, 140, 70), side > 0 ? 0.13f : 0.4f); m.Lathe(c + o * (t + 0.012f), o, [new(hr - 0.02f, 0f), new(0f, 0.001f)], 24); On(Mat.Glass); m.Lathe(c + o * (t + 0.03f), o, [new(hr - 0.02f, 0f), new(0f, 0.001f)], 24); m.Split = 1.4f; On(Mat.Brass, Gold); m.Tube([At(w - 0.13f, 0.86f, side * t), At(w - 0.13f, 0.88f, side * (t + 0.06f)), At(w - 0.13f, 1.0f, side * (t + 0.075f)), At(w - 0.13f, 1.34f, side * (t + 0.075f)), At(w - 0.13f, 1.46f, side * (t + 0.06f)), At(w - 0.13f, 1.48f, side * t)], 0.014f, 8);
        }
        m.Own = null;
    }

    // ---- what stands around ----

    void Sofa()
    {
        // Round, everybody looks outwards. In its middle a pot with a palm
        var c = new Vector3(0f, D, CinemaPlan.SofaZ); const float R = CinemaPlan.SofaRadius; On(Mat.Walnut, DarkWalnut); m.Lathe(c, Y, [new(0f, 0f), new(R - 0.1f, 0f), new(R - 0.1f, 0.12f), new(R - 0.14f, 0.14f)], 48); On(Mat.Brass, Gold); m.Lathe(c + Y * 0.12f, Y, [new(R - 0.12f, 0f), new(R - 0.07f, 0.01f), new(R - 0.07f, 0.035f), new(R - 0.16f, 0.045f)], 48);
        // Cushions with seams
        On(Mat.Velvet, Rgb(20, 104, 104)); const int seats = 12; Vector3 P(float a, float r, float y) => c + new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r);
        var seat = new Vector2[] { new(R - 0.1f, 0.17f), new(R - 0.03f, 0.2f), new(R, 0.3f), new(R - 0.02f, 0.4f), new(R - 0.09f, 0.45f), new(R - 0.35f, 0.47f), new(R - 0.62f, 0.45f), new(R - 0.7f, 0.42f) }; var back = new Vector2[] { new(R - 0.66f, 0.42f), new(R - 0.68f, 0.6f), new(R - 0.76f, 0.95f), new(R - 0.82f, 1.05f), new(R - 0.9f, 1.09f), new(R - 0.98f, 1.06f), new(R - 1.02f, 0.98f) };
        foreach (var line in new[] { seat, back }) for (int k = 0; k < seats; k++)
        {
            float a0 = MathF.Tau * k / seats, a1 = MathF.Tau * (k + 1) / seats; m.Split = 0f; m.Sheet(8, (line.Length - 1) * 2, (u, v) => { float f = v * (line.Length - 1); int i = Math.Min(line.Length - 2, (int)f); var q = Vector2.Lerp(line[i], line[i + 1], f - i); float seam = MathF.Pow(MathF.Abs(2f * u - 1f), 8f) * 0.035f; return P(a0 + (a1 - a0) * u, q.X - seam, q.Y - seam * 0.6f); }, new(2.4f, 2.4f)); m.Split = 1.4f;
        }
        On(Mat.Brass, Gold); m.Lathe(c + Y * 0.96f, Y, [new(R - 1.02f, 0f), new(R - 1.0f, 0.06f), new(R - 1.05f, 0.09f), new(0.56f, 0.09f), new(0.5f, 0.02f), new(0f, 0.0f)], 40); On(Mat.Noir); m.Lathe(c + Y * 0.96f, Y, [new(0.3f, 0f), new(0.46f, 0.3f), new(0.5f, 0.42f), new(0.46f, 0.46f), new(0.42f, 0.4f), new(0f, 0.38f)], 28); Fronds(c + Y * 1.36f, 1.15f, 13, 3);
    }

    /// <summary>A palm in a tub of brass.</summary>
    void Palm(Vector3 at)
    {
        On(Mat.Brass, OldGold); m.Lathe(at, Y, [new(0f, 0f), new(0.2f, 0f), new(0.24f, 0.06f), new(0.29f, 0.4f), new(0.31f, 0.44f), new(0.28f, 0.46f), new(0.26f, 0.42f), new(0f, 0.41f)], 24); On(Mat.Pile, Rgb(96, 66, 40)); m.Tube([at + Y * 0.4f, at + new Vector3(0.03f, 0.8f, 0.01f), at + new Vector3(0.0f, 1.15f, 0.03f)], 0.055f, 8); Fronds(at + new Vector3(0f, 1.12f, 0.03f), 1.05f, 12, (int)(at.X * 7f));
    }

    void Fronds(Vector3 at, float size, int count, int seed)
    {
        m.Split = 0f; for (int k = 0; k < count; k++)
        {
            float a = MathF.Tau * (k + 0.5f * Model.Random(seed + k, 1)) / count * 1f + (k % 2) * 0.12f, lift = 0.55f + 0.75f * Model.Random(seed + k, 2), len = size * (0.75f + 0.3f * Model.Random(seed + k, 3)); var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var side = Vector3.Cross(o, Y); Vector3 S(float t) => at + o * (len * (t * (1f - 0.18f * t))) + Y * (len * (lift * t - (0.35f + lift * 0.75f) * t * t)); On(Mat.Paint, Rgb(46, 92, 40, 0.8f));
            for (int i = 0; i < 6; i++) m.Beam(S(i / 6f), S((i + 1) / 6f), 0.012f * (1.2f - i / 6f), 0.01f);
            for (int i = 2; i <= 17; i++) foreach (int s in new[] { -1, 1 })
            {
                float t = i / 17f; var p = S(t); var dir = Vector3.Normalize(S(MathF.Min(1f, t + 0.05f)) - S(t - 0.05f)); float l = len * 0.36f * MathF.Sin(MathF.PI * MathF.Pow(t, 0.7f) * 0.92f + 0.12f); var tip = p + Vector3.Normalize(side * s + dir * 0.75f - Y * 0.42f) * l; var wide = dir * 0.022f * size; var n = Vector3.Normalize(Vector3.Cross(tip - p, dir) * s); if (n.Y < 0f) n = -n; On(Mat.Paint, i % 2 == 0 ? Rgb(52, 108, 46, 0.7f) : Rgb(62, 122, 52, 0.7f));
                var mid = Vector3.Lerp(p, tip, 0.45f) + Y * l * 0.03f; m.Three(new(p, n, default), new(mid + wide, n, default), new(mid - wide, n, default), n); m.Three(new(tip, n, default), new(mid + wide, n, default), new(mid - wide, n, default), n); m.Three(new(p, -n, default), new(mid + wide, -n, default), new(mid - wide, -n, default), -n); m.Three(new(tip, -n, default), new(mid + wide, -n, default), new(mid - wide, -n, default), -n);
            }
        }
        m.Split = 1.4f;
    }

    /// <summary>The Film-O-Matic: a jukebox for films, looking at the doors.</summary>
    void FilmMachine()
    {
        var c = new Vector3(0f, D, -24.2f); const float half = 0.62f, deep = 0.33f; var n = -Z; float front = c.Z - deep; Vector2[] Arch(float w, float foot, float shoulder) { var p = new List<Vector2> { new(w, foot) }; for (int i = 0; i <= 36; i++) { float a = MathF.PI * i / 36f; p.Add(new(MathF.Cos(a) * w, shoulder + MathF.Sin(a) * w * 0.92f)); } p.Add(new(-w, foot)); return p.ToArray(); }
        Vector3 F(Vector2 p, float d) => new(c.X + p.X, D + p.Y, front - d); m.Split = 0.7f; On(Mat.Walnut, Rgb(120, 66, 36, 1.2f)); var body = Arch(half, 0.1f, 1.42f); m.Raise(Outline.Of(body), new(c.X, D, c.Z + deep), X, Y, 1f, 2f * deep, () => On(Mat.Walnut, Rgb(120, 66, 36, 1.2f)), () => On(Mat.Walnut, Rgb(120, 66, 36, 1.2f))); m.Fill(Outline.Of(body), p => new(c.X + p.X, D + p.Y, c.Z + deep), Z); On(Mat.Noir); m.Box(new(-half - 0.03f, D, c.Z - deep - 0.03f), new(half + 0.03f, D + 0.1f, c.Z + deep + 0.03f), 0.015f);
        // Two bows of neon with bubbles between them
        foreach (var (w, tone) in new[] { (half - 0.05f, NeonPink), (half - 0.115f, NeonGold), (half - 0.18f, NeonTeal) }) Tube(Arch(w, 0.2f, 1.42f).Select(p => F(p, 0.02f)).ToArray(), tone, 2.4f, 0.021f, tone == NeonGold ? 9f : 0f, Shine.Steady, 0f, false, 0.15f, n);
        On(Mat.Brass, Gold); foreach (float w in new[] { half - 0.01f, half - 0.082f, half - 0.148f, half - 0.215f }) m.Tube(Arch(w, 0.14f, 1.42f).Select(p => F(p, 0.004f)).ToArray(), 0.012f, 6);
        m.Split = 0f; On(Mat.Paint, Rgb(10, 34, 40, 1.3f)); m.Fill(Outline.Of(Arch(half - 0.22f, 0.14f, 1.42f)), p => F(p, 0.006f), n); Print("kiosk", F(new(0f, 1.1f), 0.012f), X, Y, 1.0f, 0.95f); m.Split = 1.4f; On(Mat.Brass, Gold); m.Raise(Outline.Of(Outline.Star(5, 1f, 0.42f)), F(new(0f, 1.72f), 0.006f), X, Y, 0.085f, 0.03f, () => On(Mat.Brass, Gold), () => On(Mat.Brass, Gold)); On(Mat.Brass, Gold); m.Tube([F(new(-0.375f, 0.59f), 0.015f), F(new(-0.375f, 1.61f), 0.015f), F(new(0.375f, 1.61f), 0.015f), F(new(0.375f, 0.59f), 0.015f)], 0.014f, 6, true);
        // Below: a grille like a fan, and a slot for coins that takes none
        var g = F(new(0f, 0.2f), 0.012f); for (int i = 0; i <= 10; i++) { float a = MathF.PI * i / 10f; m.Beam(g + new Vector3(MathF.Cos(a), MathF.Sin(a), 0f) * 0.06f, g + new Vector3(MathF.Cos(a) * 0.36f, MathF.Sin(a) * 0.33f, 0f), 0.016f, 0.016f, 0f, false); } foreach (float r in new[] { 0.06f, 0.2f, 0.36f }) m.Tube(Enumerable.Range(0, 15).Select(i => { float a = MathF.PI * i / 14f; return g + new Vector3(MathF.Cos(a) * r, MathF.Sin(a) * r * 0.92f, 0f); }).ToArray(), 0.01f, 6); m.Shining(NeonGold, 0.5f); m.Split = 0f; m.Fill(Outline.Of(Enumerable.Range(0, 15).Select(i => { float a = MathF.PI * i / 14f; return new Vector2(MathF.Cos(a) * 0.36f, MathF.Sin(a) * 0.33f); }).ToArray()), p => g + new Vector3(p.X, p.Y, 0.004f), n); m.Split = 1.4f;
        for (int i = 0; i < 9; i++) { float a = MathF.PI * i / 8f; m.Bulb(F(new(MathF.Cos(a) * (half + 0.0f), 1.42f + MathF.Sin(a) * half * 0.92f), -0.05f) + new Vector3(MathF.Cos(a), MathF.Sin(a), 0f) * 0.005f, Vector3.Normalize(new(MathF.Cos(a), MathF.Sin(a), 0f)), 0.03f, Bulbs, 2.5f, Shine.Chase, i / 4f % 1f, 0.14f); }
        lamps.Add(Lamp.Panel(zone, F(new(0f, 1.15f), 0.12f), X * 0.4f, Y * -0.55f, L(Rgb(150, 225, 230), 0.9f))); m.Places.Add(("film machine", c + Y * 1.1f, n, default));
    }

    // ---- the snack bar ----

    void Bar()
    {
        const float half = CinemaPlan.BarHalf, front = CinemaPlan.BarFront, ch = CinemaPlan.BarChamfer, deep = CinemaPlan.BarDepth, h = CinemaPlan.BarHeight; float gap = CinemaPlan.BarGapFrom;
        // Its outline, from the wall on the left round to the gap on the right; each piece with the way it faces
        Vector3[] path = [new(-half, D, Z1), new(-half, D, front + ch), new(-half + ch, D, front), new(half - ch, D, front), new(half, D, front + ch), new(half, D, gap)]; Vector3[] outs = [-X, Vector3.Normalize(new(-1, 0, -1)), -Z, Vector3.Normalize(new(1, 0, -1)), X];
        void Run(Mat mat, Vector4 tint, params Vector2[] outline) { On(mat, tint); m.Moulding(path, false, Y, i => outs[i], outline); }
        Run(Mat.Noir, Vector4.One, new(-0.08f, 0f), new(-0.08f, 0.14f)); Run(Mat.Brass, Gold, new(-0.08f, 0.14f), new(0f, 0.14f), new(0f, 0.17f), new(-0.02f, 0.18f)); Run(Mat.Walnut, Rgb(120, 66, 36, 1.2f), new(-0.02f, 0.18f), new(-0.02f, h - 0.05f)); Run(Mat.Brass, Gold, new(-0.02f, 0.92f), new(0.012f, 0.93f), new(0.012f, 0.955f), new(-0.02f, 0.965f)); Run(Mat.Noir, Vector4.One, new(-0.05f, h - 0.055f), new(0.05f, h - 0.055f), new(0.06f, h - 0.045f), new(0.06f, h - 0.012f), new(0.05f, h), new(-deep, h), new(-deep, h - 0.06f)); Run(Mat.Walnut, DarkWalnut, new(-deep + 0.03f, h - 0.05f), new(-deep + 0.03f, 0f));
        On(Mat.Walnut, DarkWalnut); m.Box(new(half - deep, D, gap), new(half, D + h - 0.05f, gap + 0.02f)); On(Mat.Noir); m.Box(new(half - deep, D + h - 0.06f, gap - 0.002f), new(half + 0.055f, D + h, gap + 0.026f), 0.006f);
        // Ribs all along the front, and a line of light under the top
        for (int i = 0; i + 1 < path.Length; i++) { var a = path[i]; var b = path[i + 1]; float l = (b - a).Length(); var r = (b - a) / l; int ribs = (int)(l / 0.115f); for (int k = 0; k < ribs; k++) { On(Mat.Walnut, k % 6 == 0 ? Rgb(170, 110, 62) : Rgb(108, 58, 32, 1.2f)); if (k % 6 == 0) On(Mat.Brass, Gold); var p = a + r * ((k + 0.5f) * l / ribs) + outs[i] * -0.018f; m.Split = 0f; m.Tube([p + Y * 0.19f, p + Y * 0.915f], k % 6 == 0 ? 0.02f : 0.034f, 6, false, true); m.Split = 1.4f; } Tube([a + r * 0.02f + outs[i] * 0.02f + Y * 1.01f, b - r * 0.02f + outs[i] * 0.02f + Y * 1.01f], NeonGold, 2.0f, 0.012f, 12f, Shine.Steady, 0f, false, 0.12f, outs[i]); }
        // Behind it: shelves up to the boards
        float sz = CinemaPlan.BarShelves + 0.15f; On(Mat.Walnut, Rgb(108, 58, 32)); m.Box(new(-half + 0.05f, D, sz - 0.14f), new(half - 0.05f, D + 0.92f, Z1), 0.01f); On(Mat.Noir); m.Box(new(-half + 0.03f, D + 0.92f, sz - 0.18f), new(half - 0.03f, D + 0.965f, Z1), 0.01f); On(Mat.Brass, Gold); for (int i = 0; i < 8; i++) { float x = -half + 0.6f + i * 1.143f; m.Box(new(x - 0.5f, D + 0.12f, sz - 0.165f), new(x + 0.5f, D + 0.135f, sz - 0.14f)); m.Rod(new(x - 0.08f, D + 0.72f, sz - 0.175f), new(x + 0.08f, D + 0.72f, sz - 0.175f), 0.01f, 6, true); }
        m.Split = 0f; m.Shining(Rgb(255, 158, 78), 0.24f); m.Picture(new(-half + 0.1f, D + 0.97f, Z1 - 0.03f), X * (2f * half - 0.2f), Y * 1.33f, Vector4.Zero); m.Split = 1.4f; foreach (float y in new[] { 1.38f, 1.82f }) { On(Mat.Glass); m.Box(new(-half + 0.15f, D + y, Z1 - 0.38f), new(half - 0.15f, D + y + 0.012f, Z1 - 0.05f)); On(Mat.Brass, Gold); m.Rod(new(-half + 0.15f, D + y, Z1 - 0.385f), new(half - 0.15f, D + y, Z1 - 0.385f), 0.012f, 6, true); }
        On(Mat.Brass, Gold); for (int k = 0; k <= 4; k++) m.Box(new(-4.42f + k * 2.21f - 0.02f, D + 0.96f, Z1 - 0.4f), new(-4.42f + k * 2.21f + 0.02f, D + 2.3f, Z1 - 0.02f), 0.006f);
        Snacks();
        lamps.Add(Lamp.Panel(zone, new(0f, D + 1.6f, Z1 - 0.12f), X * 4f, Y * -0.55f, L(Rgb(255, 190, 120), 0.8f)));
        // The boards, leaning forward, and the sign
        On(Mat.Paint, Rgb(24, 16, 16)); var up = Vector3.Normalize(new(0f, 1f, -0.18f)); for (int k = 0; k < 4; k++) { float w = 2.18f, bh = w / art.PrintAspect("menu 1"); var c = new Vector3((k - 1.5f) * 2.26f, D + 3.06f, Z1 - 0.34f); var n = Vector3.Normalize(Vector3.Cross(up, X)); m.Oriented(c - n * 0.03f, X, up, n, new(w / 2f + 0.03f, bh / 2f + 0.03f, 0.025f), 0.008f); Print("menu " + (k + 1), c, X, up, bh, 1.05f); On(Mat.Brass, Gold); m.Tube([c + X * (w / 2f + 0.02f) + up * (bh / 2f + 0.02f), c + X * (w / 2f + 0.02f) - up * (bh / 2f + 0.02f), c - X * (w / 2f + 0.02f) - up * (bh / 2f + 0.02f), c - X * (w / 2f + 0.02f) + up * (bh / 2f + 0.02f)], 0.016f, 6, true); lamps.Add(Lamp.Panel(zone, c + n * 0.1f, X * (w * 0.45f), up * (-bh * 0.4f), L(Rgb(255, 214, 150), 0.32f))); }
        On(Mat.Paint, Rgb(120, 14, 28, 1.1f)); m.Box(new(-half, D + 3.86f, Z1 - 0.75f), new(half, D + 4.22f, Z1), 0.03f); On(Mat.Brass, Gold); foreach (float y in new[] { 3.84f, 4.19f }) m.Box(new(-half - 0.03f, D + y, Z1 - 0.79f), new(half + 0.03f, D + y + 0.05f, Z1), 0.012f); Row(new(-half + 0.12f, D + 4.04f, Z1 - 0.75f), new(half - 0.12f, D + 4.04f, Z1 - 0.75f), -Z, 0.2f, 0.036f, Shine.Chase, 4f, 2.6f, 0.17f);
        for (int k = 0; k < 9; k++) { var p = new Vector3(-4f + k, D + 3.855f, Z1 - 0.5f); m.Shining(WarmGlow, 2f); m.Lathe(p, -Y, [new(0.09f, 0f), new(0.06f, 0.012f), new(0f, 0.015f)], 14); lamps.Add(Lamp.Spot(zone, p - Y * 0.03f, new(0f, -1f, -0.25f), 20f, 62f, L(WarmGlow, 1.6f))); }
        Neon("snacks", new(0f, D + 5.45f, Z1 - 0.3f), X, Y, 1.7f, NeonRed, 1.5f); Tube([new(-3.4f, D + 4.42f, Z1 - 0.28f), new(3.4f, D + 4.42f, Z1 - 0.28f)], NeonGold, 2.2f, 0.024f, 0f, Shine.Steady, 0f, false, 0.25f, -Z);
        On(Mat.Paint, Rgb(20, 16, 16)); foreach (float x in new[] { -2.4f, 0f, 2.4f }) m.Rod(new(x, D + 5.5f, Z1), new(x, D + 5.5f, Z1 - 0.28f), 0.02f, 5, true);
        m.Places.Add(("snack bar", new(0f, D + 1.4f, front + 0.6f), -Z, default));
    }

    // ---- the left side ----

    void LeftSide()
    {
        foreach (float zc in new[] { -25.2f, -19f }) Bench(new(-H + 0.5f, D, zc), 2.7f);
        PhotoBooth();
        // House rules, framed; and a stand with tickets for the lost and found
        var rc = new Vector3(-H, D + 2.3f, -9.3f); On(Mat.Brass, Gold); m.Oriented(rc + X * 0.02f, Z, Y, X, new(0.62f, 0.83f, 0.02f), 0.012f); Print("rules", rc + X * 0.045f, Z, Y, 1.5f); lamps.Add(Lamp.Spot(zone, rc + new Vector3(0.6f, 1.4f, 0f), new(-0.55f, -1f, 0f), 20f, 45f, L(WarmGlow, 2.2f))); On(Mat.Brass, Gold); m.Tube([rc + new Vector3(0.02f, 1.02f, 0f), rc + new Vector3(0.2f, 1.1f, 0f), rc + new Vector3(0.3f, 1.05f, 0f)], 0.012f, 6); m.Rod(rc + new Vector3(0.3f, 1.05f, -0.22f), rc + new Vector3(0.3f, 1.05f, 0.22f), 0.03f, 8, true);
    }

    void Bench(Vector3 at, float length)
    {
        float l = length / 2f; On(Mat.Walnut, DarkWalnut); m.Box(at + new Vector3(-0.32f, 0.06f, -l), at + new Vector3(0.32f, 0.2f, l), 0.02f); On(Mat.Brass, Gold); foreach (float z in new[] { -l + 0.2f, l - 0.2f }) foreach (float x in new[] { -0.25f, 0.25f }) m.Lathe(at + new Vector3(x, 0f, z), Y, [new(0.02f, 0f), new(0.03f, 0.06f), new(0.03f, 0.07f)], 8); m.Box(at + new Vector3(-0.33f, 0.19f, -l - 0.01f), at + new Vector3(0.33f, 0.215f, l + 0.01f), 0.006f);
        On(Mat.Velvet, Rgb(20, 104, 104)); int n = 3; for (int i = 0; i < n; i++) { float a = -l + length * i / n + 0.008f, b = -l + length * (i + 1) / n - 0.008f; m.Split = 0f; m.Sheet(14, 12, (u, v) => { float x = MathF.Sin((v - 0.5f) * MathF.PI), z = MathF.Sin((u - 0.5f) * MathF.PI), e = MathF.Pow(MathF.Abs(x), 8f) + MathF.Pow(MathF.Abs(z), 12f); return at + new Vector3(x * 0.32f, 0.212f + 0.225f * MathF.Pow(MathF.Max(0f, 1f - MathF.Min(1f, e)), 0.35f), (a + b) / 2f + z * (b - a) / 2f); }, new(2f, 1.8f), false, Y); m.Split = 1.4f; }
    }
}

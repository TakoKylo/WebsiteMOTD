using System.Diagnostics;
using System.Globalization;
using System.Numerics;

static class Program
{
    public static readonly string Home = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
    static string Out(string what) => Path.Combine(Home, "out", what);

    static int Main(string[] args)
    {
        try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture; CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var watch = Stopwatch.StartNew();
        switch (args.FirstOrDefault())
        {
            case "textures": Textures.Make(Path.Combine(Home, "sources"), Out("textures")); break;
            // art [label]: everything printed, or only the sheet with the small ones
            case "slides": Art.Slides(null, Out("sheets")); break;
            // scenes: what the photo booth puts around people, with somebody in it
            case "scenes": Art.Backdrops(Path.Combine(Out("textures"), "backdrops.png"), Out("sheets")); break;
            case "art": Art.Make(Out("textures"), args.Contains("label")); break;
            // things [names, e.g. "wear 1"]: what is loose, on its own
            case "things": Directory.CreateDirectory(Out("sheets")); Things.Look(Art.Load(Out("textures")), new Skins(Out("textures")), args[1..], Path.Combine(Out("sheets"), "things.png")); break;
            // posters [names, e.g. "save me", or any other print]: on their own, to look at
            case "posters": Art.Look(Out("posters"), args[1..]); break;
            // bake <quality> [zones, e.g. Street,Lobby] [pictures, e.g. front,sofa]: without an export when pictures are asked for
            case "bake": Bake(float.Parse(args[1]), args.Length > 2 && args[2] != "all" ? args[2].Split(',').Select(Enum.Parse<Zone>).ToArray() : Enum.GetValues<Zone>(), args.Length > 3 ? args[3].Split(',') : null); break;
            // check [open] [eyes]: looks around everywhere for what is wrong with the model
            case "check": { var art = Art.Load(Out("textures")); var model = new Model { Traced = true }; var lamps = new List<Lamp>(); foreach (var letter in art.Glyphs) model.Glyphs.Add(letter); new Street(model, lamps, art).Build(); new Lobby(model, lamps, art).Build(); new Hall(model, lamps, art).Build(); if (args.Length > 2 && args[1] == "views") Check.Views(model, File.ReadAllLines(args[2]), Out("check")); else Check.Run(model, args.Contains("open"), int.TryParse(args[^1], out int eyes) ? eyes : 40000); break; }
            // count: which methods make how many triangles
            case "count": { var art = Art.Load(Out("textures")); var model = new Model { Counts = new() }; var lamps = new List<Lamp>(); foreach (var letter in art.Glyphs) model.Glyphs.Add(letter); new Street(model, lamps, art).Build(); new Lobby(model, lamps, art).Build(); new Hall(model, lamps, art).Build(); foreach (var zone in Enum.GetValues<Zone>()) Console.WriteLine(zone + ": " + string.Join("  ", model.Counts.Where(c => c.Key.Item1 == zone).OrderByDescending(c => c.Value).Take(75).Select(c => c.Key.Item2 + " " + (c.Value / 1000f).ToString("0.0")))); break; }
            // ask <zone> <view of shots.txt> <x,y in 1600x900>...: which lamps reach a place in one of the pictures
            case "ask": Ask(Enum.Parse<Zone>(args[1]), args[2], args.Skip(3).ToArray()); break;
            default: Console.WriteLine("textures | art | bake <quality> [zones] [pictures] | check [open] [eyes] | check views <file like shots.txt> | ask <zone> <view> <x,y>..."); return 1;
        }
        Console.WriteLine($"done after {watch.Elapsed.TotalSeconds:0.0} s");
        return 0;
    }

    static void Ask(Zone zone, string view, string[] places)
    {
        var art = Art.Load(Out("textures")); var model = new Model(); var lamps = new List<Lamp>();
        foreach (var letter in art.Glyphs) model.Glyphs.Add(letter);
        new Street(model, lamps, art).Build(); new Lobby(model, lamps, art).Build(); new Hall(model, lamps, art).Build();
        var baker = new Baker(model); baker.Lamps.AddRange(lamps);
        Vector3 V(string s) { var n = s.Split(',').Select(float.Parse).ToArray(); return new Vector3(n[0], n[1], n[2]); }
        var p = File.ReadAllLines(Path.Combine(Home, "shots.txt")).Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Last(l => l.Length > 3 && l[0] == view);
        var (along, side, up) = Model.Axes(V(p[2]) - V(p[1])); float tan = MathF.Tan(float.Parse(p[3]) * MathF.PI / 360f);
        foreach (var place in places)
        {
            var at = place.Split(',').Select(float.Parse).ToArray(); float a = at[0] / 1600f * 2f - 1f, b = 1f - at[1] / 900f * 2f;
            Console.WriteLine(view + " " + place); baker.Ask(V(p[1]), Vector3.Normalize(along + side * (a * tan * 16f / 9f) + up * (b * tan)), zone);
        }
    }

    static void Bake(float quality, Zone[] zones, string[] pictures)
    {
        var watch = Stopwatch.StartNew();
        var art = Art.Load(Out("textures"));
        var model = new Model(); var lamps = new List<Lamp>();
        foreach (var letter in art.Glyphs) model.Glyphs.Add(letter);
        if (zones.Contains(Zone.Street)) new Street(model, lamps, art).Build();
        if (zones.Contains(Zone.Lobby)) new Lobby(model, lamps, art).Build();
        if (zones.Contains(Zone.Hall)) new Hall(model, lamps, art).Build();
        Console.WriteLine($"modelled after {watch.Elapsed.TotalSeconds:0.0} s");
        foreach (var chart in model.Charts) chart.Density *= MathF.Min(1.5f, MathF.Sqrt(quality)); quality = MathF.Min(quality, 1.25f);
        var skins = new Skins(Out("textures"));
        var baker = new Baker(model) { Albedo = skins.At, Letter = art.Letter, DirectRays = Math.Max(12, (int)(110 * quality)), BounceRays = Math.Max(24, (int)(200 * quality)), Bounces = quality < 0.2f ? 2 : 4 };
        baker.Lamps.AddRange(lamps);
        baker.Run();
        if (pictures != null) Pictures.Take(baker, pictures, Out("looks"));
        else
        {
            var loose = new Model(); new LooseThings(loose, art).Build(); LooseThings.Shade(loose);
            Export.Write(model, baker, Out("model"), Rooms.All, 2048, loose);
        }
        Console.WriteLine($"baked after {watch.Elapsed.TotalSeconds:0.0} s");
    }
}

static class Rooms
{
    public static readonly Dictionary<Zone, Room> All = new()
    {
        [Zone.Street] = new(new(0f, 6.6f, -40.2f), new(-24f, 4.68f, -52f), new(24f, 22f, -34f), 512),
        [Zone.Lobby] = new(new(0f, 6.9f, -23.6f), new(-19.5f, 4.8f, -29.8f), new(19.5f, 11.4f, -7f), 512),
        [Zone.Hall] = new(new(0f, 4.2f, 27f), new(-17.6f, 0f, 0f), new(17.6f, 19f, 45.6f), 256),
    };
}

/// <summary>The materials' colours for the bake and for pictures: small copies are enough.</summary>
sealed class Skins
{
    readonly Dictionary<Mat, (Img img, float scale)> all = new();

    public Skins(string folder)
    {
        var loaded = Textures.Of.AsParallel().Select(p =>
        {
            // Colour pictures keep how smooth they are in their alpha: it is of no use here
            var file = Path.Combine(folder, p.Value.file + ".png"); var img = p.Key == Mat.Print ? Img.Load(file, 2048, 1024) : p.Key == Mat.Label ? Img.Load(file, 1024, 1536) : Img.Load(file).Resize(256, 256);
            return (p.Key, img, p.Value.own ? 1f : 1f / Textures.Even);
        }).ToList();
        foreach (var (mat, img, scale) in loaded) all[mat] = (img, scale);
    }

    public Vector4 At(Mat mat, Vector3 place, Vector2 uv)
    {
        if (!all.TryGetValue(mat, out var skin)) return Vector4.One;
        var c = skin.img[(int)MathF.Floor(uv.X * skin.img.W), (int)MathF.Floor((1f - uv.Y) * skin.img.H)] * skin.scale;
        return c;
    }
}

/// <summary>Quick pictures of the model with its light, without the game: rays from an eye.</summary>
static class Pictures
{
    readonly record struct Shot(Vector3 From, Vector3 To, float Fov, float Film);

    public static void Take(Baker baker, string[] names, string to)
    {
        Directory.CreateDirectory(to);
        var all = new Dictionary<string, Shot>();
        foreach (var line in File.ReadAllLines(Path.Combine(Program.Home, "shots.txt")))
        {
            var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries); if (p.Length < 4 || p[0].StartsWith('#')) continue;
            Vector3 V(string s) { var n = s.Split(',').Select(float.Parse).ToArray(); return new Vector3(n[0], n[1], n[2]); }
            all[p[0]] = new Shot(V(p[1]), V(p[2]), float.Parse(p[3]), p.Length > 4 ? float.Parse(p[4]) : 0f);
        }
        foreach (var name in names)
        {
            var shot = all[name]; const int w = 1280, h = 720;
            var img = new Img(w, h); var (along, side, up) = Model.Axes(shot.To - shot.From); float tan = MathF.Tan(shot.Fov * MathF.PI / 360f);
            Parallel.For(0, h, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(4, Environment.ProcessorCount - 4) }, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    var sum = Vector3.Zero;
                    for (int s = 0; s < 4; s++)
                    {
                        float a = (x + 0.25f + 0.5f * (s & 1)) / w * 2f - 1f, b = 1f - (y + 0.25f + 0.5f * (s >> 1)) / h * 2f;
                        sum += Shown(baker.Look(shot.From, Vector3.Normalize(along + side * (a * tan * w / h) + up * (b * tan)), shot.Film));
                    }
                    img.P[y * w + x] = new Vector4(sum / 4f, 1f);
                }
            });
            img.Save(Path.Combine(to, name + ".png"));
        }
        Console.WriteLine("pictures: " + string.Join(" ", names));
    }

    static Vector3 Shown(Vector3 c)
    {
        c = Vector3.Max(c, Vector3.Zero); var over = Vector3.Max(c - new Vector3(0.7f), Vector3.Zero);
        static float E(float v) => 0.3f * (1f - MathF.Exp(-v / 0.3f));
        return Vector3.Min(c, new Vector3(0.7f)) + new Vector3(E(over.X), E(over.Y), E(over.Z));
    }
}

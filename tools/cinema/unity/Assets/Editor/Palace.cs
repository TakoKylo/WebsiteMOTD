using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Turns what the builder wrote (out) and the sounds (sounds\out) into the three asset bundles of the cinema. Run by unity.ps1.</summary>
public static class Palace
{
    const string Out = "../out/", Home = "Assets/Palace/", Made = "Assets/Palace/Made/";

    [Serializable] class Zone { public string name; public int width, height; public bool extra; public int mirror; public Vector3 from, min, max; }
    [Serializable] class Part { public string name, zone, mat, own; public int corners, triangles; public Vector3 pivot; }
    [Serializable] class Place { public string name; public Vector3 at, towards; public Vector4 size; }
    [Serializable] class Glyph { public string letter; public float left, bottom, right, top, lead, drop, width, height, advance; }
    [Serializable] class Info { public Zone[] zones; public Part[] parts; public Place[] places; public Glyph[] glyphs; }

    static Info info;
    static bool best;

    /// <summary>For trying things out: quicker, coarser compression.</summary>
    public static void Quick() { best = false; All(); }

    /// <summary>For what goes out.</summary>
    public static void Build() { best = true; All(); }

    static void All()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12, GraphicsDeviceType.Vulkan });
        Directory.CreateDirectory(Made); Directory.CreateDirectory(Home + "Textures");
        info = JsonUtility.FromJson<Info>(File.ReadAllText(Out + "model/palace.json"));

        Textures();
        Debug.Log($"PALACE textures after {watch.Elapsed.TotalSeconds:0.0} s");
        var root = new GameObject("Cinema Palace"); var rooms = new Dictionary<string, Transform>(); var materials = new Dictionary<string, Material>();
        foreach (var zone in info.zones)
        {
            var light = Raw("light-" + zone.name, zone, TextureFormat.RGBAHalf, TextureFormat.BC6H);
            var toward = Raw("toward-" + zone.name, zone, TextureFormat.RGBA32, TextureFormat.BC7);
            var extra = zone.name == "Hall" ? Raw("extra-" + zone.name, zone, TextureFormat.RGBA32, TextureFormat.BC7) : null;
            Materials(materials, zone, light, toward, extra, Cube(zone));
            rooms[zone.name] = Child(root.transform, zone.name, Vector3.zero);
        }
        Debug.Log($"PALACE light after {watch.Elapsed.TotalSeconds:0.0} s");

        // What the mod hands out, throws and plays with: copies of what lies in here, which is never shown itself
        rooms["Loose"] = Child(root.transform, "Loose", Vector3.zero); rooms["Loose"].gameObject.SetActive(false); Loose(materials, rooms["Loose"]);
        var own = new Dictionary<string, Transform>();
        foreach (var part in info.parts)
        {
            var under = rooms[part.zone];
            bool loose = part.zone == "Loose";
            if (part.own != "" && !own.TryGetValue(part.own, out under)) own[part.own] = under = Child(rooms[part.zone], part.own, loose ? Vector3.zero : part.pivot);
            string material = part.own.StartsWith("Curtain") ? part.own : part.zone + "-" + part.mat;
            var piece = Piece(under, part.name, Mesh(part.name), materials[material]);
            if (loose && part.mat != "Glass") piece.shadowCastingMode = ShadowCastingMode.On;
        }
        var places = Child(root.transform, "Places", Vector3.zero);
        foreach (var place in info.places)
        {
            var spot = Child(places, place.name, place.at);
            spot.localRotation = Quaternion.LookRotation(place.towards, Mathf.Abs(place.towards.y) > 0.9f ? Vector3.forward : Vector3.up);
            spot.localScale = new Vector3(Mathf.Max(0.001f, place.size.x), Mathf.Max(0.001f, place.size.y), Mathf.Max(0.001f, place.size.z));
        }
        Extras(rooms, own, materials);
        // The letters the game puts up itself, and what they are made of
        var table = new StringBuilder(); foreach (var g in info.glyphs) table.Append(g.letter[0]).Append(' ').AppendLine(string.Join(" ", new[] { g.left, g.bottom, g.right, g.top, g.lead, g.drop, g.width, g.height, g.advance }.Select(f => f.ToString("0.######"))));
        var glyphs = new TextAsset(table.ToString()) { name = "glyphs" }; AssetDatabase.CreateAsset(Fresh(glyphs, "glyphs.asset"), Made + "glyphs.asset");
        // The light in the air: a file of numbers. As .bytes, Unity takes it for one of its own kind
        File.Copy(Out + "model/air.bytes", Made + "air.bytes", true); AssetDatabase.ImportAsset(Made + "air.bytes");
        PrefabUtility.SaveAsPrefabAsset(root, Made + "Palace.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"PALACE prefab after {watch.Elapsed.TotalSeconds:0.0} s");

        Directory.CreateDirectory("Build");
        // Three files, so that none is over the 50 MB from which GitHub complains: the model with its light, what is printed large, and the other pictures with the sounds
        var bundle = BuildPipeline.BuildAssetBundles("Build", new[]
        {
            new AssetBundleBuild { assetBundleName = "palace.bundle", assetNames = new[] { Made + "Palace.prefab", Made + "glyphs.asset", Made + "air.bytes", Made + "Street-Letters.mat" } },
            new AssetBundleBuild { assetBundleName = "prints.bundle", assetNames = new[] { Home + "Textures/print.png", Home + "Textures/backdrops.png" } },
            new AssetBundleBuild { assetBundleName = "pictures.bundle", assetNames = Directory.GetFiles(Out + "textures", "*.png").Select(f => Home + "Textures/" + Path.GetFileName(f)).Where(f => !f.EndsWith("/print.png") && !f.EndsWith("/backdrops.png")).Concat(Sounds()).ToArray() },
        },
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, BuildTarget.StandaloneWindows64);
        bool broken = Directory.GetFiles(Home, "*.shader").Any(f => { var s = AssetDatabase.LoadAssetAtPath<Shader>(f.Replace('\\', '/')); if (s && !ShaderUtil.ShaderHasError(s)) return false; Debug.Log("PALACE FAILED shader " + f); return true; });
        // Without the audio module among the project's packages the sounds go missing without a word
        var check = bundle ? AssetBundle.LoadFromFile("Build/pictures.bundle") : null; int heard = check ? check.LoadAllAssets<AudioClip>().Length : 0, wanted = Directory.GetFiles(Home + "Sounds", "*.wav").Length; if (check) check.Unload(true);
        if (heard != wanted) { Debug.Log($"PALACE FAILED {heard} sounds of {wanted}"); broken = true; }
        Debug.Log($"PALACE {(bundle && !broken ? "built" : "FAILED")}, {heard} sounds, {string.Join(", ", new[] { "palace", "prints", "pictures" }.Select(f => f + " " + (bundle ? new FileInfo("Build/" + f + ".bundle").Length / 1e6 : 0).ToString("0.0")))} MB, after {watch.Elapsed.TotalSeconds:0.0} s");
        if (!bundle || broken) EditorApplication.Exit(1);
    }

    static Transform Child(Transform under, string name, Vector3 at)
    {
        var made = new GameObject(name).transform; made.SetParent(under, false); made.localPosition = at; return made;
    }

    static MeshRenderer Piece(Transform under, string name, Mesh mesh, Material material)
    {
        var piece = Child(under, name, Vector3.zero).gameObject;
        piece.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = piece.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
        renderer.allowOcclusionWhenDynamic = false;
        return renderer;
    }

    // ---- pictures ----

    static void Textures()
    {
        var changed = new List<string>();
        foreach (var from in Directory.GetFiles(Out + "textures", "*.png"))
        {
            string to = Home + "Textures/" + Path.GetFileName(from);
            if (File.Exists(to) && new FileInfo(to).Length == new FileInfo(from).Length && File.ReadAllBytes(to).SequenceEqual(File.ReadAllBytes(from)) && Importer(to) is TextureImporter had && Set(had, false)) continue;
            File.Copy(from, to, true);
            changed.Add(to);
        }
        AssetDatabase.Refresh();
        AssetDatabase.StartAssetEditing();
        foreach (var path in changed) { var importer = Importer(path); Set(importer, true); importer.SaveAndReimport(); }
        AssetDatabase.StopAssetEditing();
        Debug.Log("PALACE pictures new: " + string.Join(" ", changed.Select(Path.GetFileNameWithoutExtension)));
    }

    // ---- sounds ----

    /// <summary>What sounds\make.mjs made. What goes on all the time stays packed in memory, steps and doors have to be there at once.</summary>
    static IEnumerable<string> Sounds()
    {
        string to = Home + "Sounds/"; Directory.CreateDirectory(to);
        var from = Directory.Exists("../sounds/out") ? Directory.GetFiles("../sounds/out", "*.wav") : new string[0]; var paths = from.Select(f => to + Path.GetFileName(f)).ToArray();
        foreach (var old in Directory.GetFiles(to, "*.wav").Select(f => f.Replace('\\', '/')).Except(paths)) AssetDatabase.DeleteAsset(old);
        foreach (var f in from) { string copy = to + Path.GetFileName(f); if (!File.Exists(copy) || !File.ReadAllBytes(copy).SequenceEqual(File.ReadAllBytes(f))) File.Copy(f, copy, true); }
        AssetDatabase.Refresh();
        foreach (var path in paths)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path); string name = Path.GetFileNameWithoutExtension(path); bool once = char.IsDigit(name[name.Length - 1]);
            var settings = importer.defaultSampleSettings;
            settings.loadType = once ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory; settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = once ? 0.75f : name == "music" ? 0.55f : 0.45f; settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate; settings.preloadAudioData = true;
            if (importer.defaultSampleSettings.Equals(settings) && importer.loadInBackground == !once) continue;
            importer.defaultSampleSettings = settings; importer.loadInBackground = !once; importer.SaveAndReimport();
        }
        return paths;
    }

    static TextureImporter Importer(string path) => AssetImporter.GetAtPath(path) as TextureImporter;

    /// <summary>The settings of a picture. Without change: says if they were like this already.</summary>
    static bool Set(TextureImporter importer, bool change)
    {
        string name = Path.GetFileNameWithoutExtension(importer.assetPath);
        bool relief = name.EndsWith("_n"), data = relief || name is "marks" or "letters", clamp = name is "letters" or "print" or "label" or "slides" or "backdrops";
        var format = name == "letters" ? TextureImporterFormat.BC4 : TextureImporterFormat.BC7;
        var quality = best ? 100 : 0;
        var settings = importer.GetPlatformTextureSettings("Standalone");
        if (!change) return settings.overridden && settings.format == format && settings.compressionQuality >= quality && importer.sRGBTexture == !data;
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = !data;
        importer.alphaSource = relief || name is "letters" or "slides" or "print" or "label" ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.mipmapEnabled = name != "backdrops";       // these are always seen as large as they are
        importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = name is "carpet" or "terrazzo" or "asphalt" or "asphalt_n" ? 16 : name is "marks" ? 4 : 8;
        importer.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        importer.maxTextureSize = 8192;
        settings.overridden = true; settings.maxTextureSize = 8192; settings.format = format; settings.compressionQuality = quality;
        importer.SetPlatformTextureSettings(settings);
        return true;
    }

    static Texture2D Picture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Home + "Textures/" + name + ".png") ?? throw new Exception("no picture " + name);
    static Texture2D Relief(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Home + "Textures/" + name + "_n.png") ?? Picture("paint_n");

    static T Fresh<T>(T thing, string file) where T : UnityEngine.Object { if (AssetDatabase.LoadMainAssetAtPath(Made + file)) AssetDatabase.DeleteAsset(Made + file); return thing; }
    static T Keep<T>(T thing, string file) where T : UnityEngine.Object { AssetDatabase.CreateAsset(Fresh(thing, file), Made + file); return thing; }

    static Texture2D Raw(string name, Zone zone, TextureFormat format, TextureFormat packed)
    {
        var texture = new Texture2D(zone.width, zone.height, format, false, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 1 };
        texture.SetPixelData(File.ReadAllBytes(Out + "model/" + name + ".bin"), 0);
        texture.Apply(false, false);
        EditorUtility.CompressTexture(texture, packed, best ? TextureCompressionQuality.Best : TextureCompressionQuality.Fast);
        texture.Apply(false, true);
        return Keep(texture, name + ".asset");
    }

    static Cubemap Cube(Zone zone)
    {
        int n = zone.mirror;
        var bytes = File.ReadAllBytes(Out + "model/mirror-" + zone.name + ".bin");
        var cube = new Cubemap(n, TextureFormat.RGBAHalf, true) { name = "mirror-" + zone.name };
        for (int face = 0; face < 6; face++) cube.SetPixelData(bytes, 0, (CubemapFace)face, face * n * n * 8);
        cube.Apply(true, false);
        EditorUtility.CompressCubemapTexture(cube, TextureFormat.BC6H, best ? TextureCompressionQuality.Best : TextureCompressionQuality.Fast);
        cube.filterMode = FilterMode.Trilinear; cube.wrapMode = TextureWrapMode.Clamp;
        cube.Apply(false, true);
        return Keep(cube, "mirror-" + zone.name + ".asset");
    }

    // ---- materials ----

    static Shader Find(string shader) => AssetDatabase.LoadAssetAtPath<Shader>(Home + shader + ".shader") ?? throw new Exception("no shader " + shader);

    static void Materials(Dictionary<string, Material> made, Zone zone, Texture2D light, Texture2D toward, Texture2D extra, Cubemap mirror)
    {
        Material New(string name, string shader)
        {
            var material = new Material(Find(shader)) { name = name, enableInstancing = false };
            foreach (var (property, texture) in new (string, Texture)[] { ("_Light", light), ("_Toward", toward), ("_Extra", extra), ("_Mirror", mirror), ("_Marks", Picture("marks")) }) if (texture && material.HasProperty(property)) material.SetTexture(property, texture);
            if (material.HasProperty("_RoomFrom")) { material.SetVector("_RoomFrom", new Vector4(zone.from.x, zone.from.y, zone.from.z, zone.mirror)); material.SetVector("_RoomMin", zone.min); material.SetVector("_RoomMax", zone.max); }
            if (material.HasProperty("_Balance")) material.SetVector("_Balance", zone.name == "Lobby" ? new Vector4(1.08f, 1.18f, 1.50f, 1f) : zone.name == "Hall" ? new Vector4(1.10f, 1.12f, 1.22f, 1f) : Vector4.one);
            if (zone.name == "Hall") material.EnableKeyword("HALL"); else if (zone.name == "Street") material.EnableKeyword("STREET");
            made[name] = Keep(material, name + ".mat");
            return material;
        }
        var used = new HashSet<string>(info.parts.Where(p => p.zone == zone.name).Select(p => p.mat)) { "Letters" };
        Material Solid(string mat, string file, float smooth, float depth, bool own = false, float metal = 0f, float sheen = 0f, float grime = 0f, string shader = "Surface", string name = null, string relief = null, float fine = 1f)
        {
            if (!used.Contains(mat)) return null;
            var m = New(name ?? zone.name + "-" + mat, shader);
            m.SetTexture("_Color", Picture(file)); m.SetTexture("_Relief", Relief(relief ?? file)); m.SetFloat("_Scale", own ? 1f : 1f / 0.6f);
            m.SetFloat("_Smooth", smooth); m.SetFloat("_Depth", depth); m.SetFloat("_Metal", metal); m.SetFloat("_Sheen", sheen); m.SetFloat("_Grime", grime); m.SetFloat("_Fine", fine);
            return m;
        }
        bool street = zone.name == "Street";
        Solid("Stone", "stone", 1f, 1f, grime: 0.55f); Solid("Brick", "brick", 1f, 1f, grime: 0.6f);
        foreach (var (mat, file) in new[] { ("Asphalt", "asphalt"), ("Paving", "paving") }) if (Solid(mat, file, 1f, 1f, grime: 0.5f) is Material wet) wet.EnableKeyword("WET");
        Solid("Terrazzo", "terrazzo", 1f, 0.12f, grime: street ? 0.2f : 0f); Solid("Marble", "marble", 1f, 0.15f, grime: 0.2f); Solid("Noir", "noir", 1f, 0.1f, own: true);
        Solid("Plaster", "plaster", 1f, 1f); Solid("Carpet", "carpet", 0.4f, 0.9f, own: true, sheen: 0.10f, relief: "pile", fine: 3f); Solid("Pile", "pile", 0.5f, 1f, sheen: 0.10f);
        Solid("Damask", "damask", 1f, 1f, sheen: 0.12f); Solid("Velvet", "velvet", 0.6f, 1f, sheen: 0.42f); Solid("Leather", "leather", 1f, 1f); Solid("Walnut", "walnut", 1.1f, 0.8f);
        Solid("Paint", "paint", 1f, 1f, grime: 0.35f); Solid("Brass", "brass", 1f, 0.6f, metal: 1f, grime: 0.1f);
        foreach (var (mat, file) in new[] { ("Print", "print"), ("Label", "label") }) if (Solid(mat, file, 1f, 0.25f, own: true, relief: "paint", fine: 4f) is Material print) print.EnableKeyword("PICTURE");
        New(zone.name + "-Letters", "Letters").SetTexture("_Letters", Picture("letters"));
        if (used.Contains("Glow")) New(zone.name + "-Glow", "Glow");
        if (used.Contains("Neon")) New(zone.name + "-Neon", "Neon").SetTexture("_Letters", Picture("letters"));
        if (used.Contains("Halo")) New(zone.name + "-Halo", "Halo");
        if (used.Contains("Glass")) New(zone.name + "-Glass", "Glass");
        if (zone.name == "Hall") foreach (var (name, side) in new[] { ("Curtain left", -1f), ("Curtain right", 1f) }) Solid("Velvet", "velvet", 0.6f, 1f, sheen: 0.42f, shader: "Curtain", name: name).SetFloat("_Side", side);
        if (zone.name == "Hall") New("Screen", "Screen").SetTexture("_Slides", Picture("slides"));
        if (zone.name == "Hall") New("Beam", "Beam");
        if (street) { New("Sky", "Sky"); New("Shaft", "Shaft"); New("Snow", "Snow"); }
    }

    /// <summary>For what is carried about: the same surfaces, but their light and the room they mirror are set by the mod, thing by thing.</summary>
    static void Loose(Dictionary<string, Material> made, Transform under)
    {
        var used = new HashSet<string>(info.parts.Where(p => p.zone == "Loose").Select(p => p.mat)); var lobby = made["Lobby-Paint"];
        Material New(string name, string shader) { var m = new Material(Find(shader)) { name = name, enableInstancing = false }; if (m.HasProperty("_Mirror")) { m.SetTexture("_Mirror", lobby.GetTexture("_Mirror")); foreach (var p in new[] { "_RoomFrom", "_RoomMin", "_RoomMax" }) m.SetVector(p, lobby.GetVector(p)); } made[name] = Keep(m, name + ".mat"); return m; }
        void Solid(string mat, string file, float smooth, float depth, bool own = false, float metal = 0f, float sheen = 0f, string relief = null, float fine = 1f, string name = null, string keyword = null)
        {
            if (name == null && !used.Contains(mat)) return; var m = New(name ?? "Loose-" + mat, "Loose"); m.SetTexture("_Color", Picture(file)); m.SetTexture("_Relief", Relief(relief ?? file)); m.SetFloat("_Scale", own ? 1f : 1f / 0.6f);
            m.SetFloat("_Smooth", smooth); m.SetFloat("_Depth", depth); m.SetFloat("_Metal", metal); m.SetFloat("_Sheen", sheen); m.SetFloat("_Fine", fine); if (keyword != null) m.EnableKeyword(keyword);
        }
        Solid("Paint", "paint", 1f, 1f); Solid("Brass", "brass", 1f, 0.6f, metal: 1f); Solid("Leather", "leather", 1f, 1f); Solid("Walnut", "walnut", 1.1f, 0.8f); Solid("Pile", "pile", 0.5f, 1f, sheen: 0.10f); Solid("Velvet", "velvet", 0.6f, 1f, sheen: 0.42f);
        Solid("Label", "label", 1f, 0.25f, own: true, relief: "paint", fine: 4f, keyword: "PICTURE"); Solid("Paint", "paint", 1f, 1f, name: "Crumbs", keyword: "CRUMBS"); if (used.Contains("Glass")) New("Loose-Glass", "LooseGlass");
        // Squares to show and to spill on and to shine, one metre wide, with their front to z
        var quad = Keep(new Mesh { name = "Square", vertices = new[] { new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) }, normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward }, uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) }, triangles = new[] { 0, 2, 1, 0, 3, 2 } }, "Square.mesh.asset"); quad.RecalculateBounds();
        foreach (var name in new[] { "Display", "Stain", "Spark" }) Piece(Child(under, name, Vector3.zero), name, quad, New(name, name)); Piece(Child(under, "Crumbs", Vector3.zero), "Crumbs", quad, made["Crumbs"]);
        // What is around people in the photo booth, and what its pictures are put together with
        var backdrop = New("Backdrop", "Photo"); backdrop.SetTexture("_Picture", Picture("backdrops")); Piece(Child(under, "Backdrop", Vector3.zero), "Backdrop", quad, backdrop);
    }

    // ---- what the builder does not make ----

    static void Extras(Dictionary<string, Transform> rooms, Dictionary<string, Transform> own, Dictionary<string, Material> materials)
    {
        Vector3 At(string place) => info.places.First(p => p.name == place).at; Vector4 Size(string place) => info.places.First(p => p.name == place).size;
        // The screen, and the light on its way there
        var s = At("screen"); float w = Size("screen").x / 2f, h = Size("screen").y / 2f;
        var screen = new Mesh { name = "Screen", vertices = new[] { s + new Vector3(-w, -h, 0f), s + new Vector3(-w, h, 0f), s + new Vector3(w, h, 0f), s + new Vector3(w, -h, 0f) }, uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
        screen.RecalculateBounds(); Piece(rooms["Hall"], "Screen", Keep(screen, "Screen.mesh.asset"), materials["Screen"]);
        var from = new Vector3(0f, 14.3f, 0.6f); const float deep = 45.6f, start = 0.45f; Vector3 Edge(float x, float y, float z) { var to = new Vector3(s.x + x * w, s.y + y * h, s.z); return Vector3.Lerp(from, to, z / deep); }
        var hull = new List<Vector3>(); var faces = new List<int>(); foreach (float z in new[] { start, deep - 0.25f }) foreach (var (x, y) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) }) hull.Add(Edge(x, y, z));
        for (int k = 0; k < 4; k++) { int a = k, b = (k + 1) % 4; faces.AddRange(new[] { a, a + 4, b + 4, a, b + 4, b }); } faces.AddRange(new[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 });
        var middle = Edge(0f, 0f, deep / 2f); for (int k = 0; k < faces.Count; k += 3) { Vector3 a = hull[faces[k]], b = hull[faces[k + 1]], c = hull[faces[k + 2]]; if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - middle) < 0f) (faces[k + 1], faces[k + 2]) = (faces[k + 2], faces[k + 1]); }
        var beam = new Mesh { name = "Beam" }; beam.SetVertices(hull); beam.SetTriangles(faces, 0); beam.RecalculateBounds(); Piece(rooms["Hall"], "Beam", Keep(beam, "Beam.mesh.asset"), materials["Beam"]);
        // Night, snow, and the searchlights' beams, which turn with them
        var sky = new Mesh { name = "Sky" }; var dome = new List<Vector3>(); var shell = new List<int>(); const int around = 24, rows = 8; for (int j = 0; j <= rows; j++) for (int i = 0; i <= around; i++) { float a = Mathf.PI * 2f * i / around, b = Mathf.Lerp(-0.6f, Mathf.PI / 2f, j / (float)rows); dome.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b))); } for (int j = 0; j < rows; j++) for (int i = 0; i < around; i++) { int k = j * (around + 1) + i; shell.AddRange(new[] { k, k + around + 1, k + 1, k + 1, k + around + 1, k + around + 2 }); }
        sky.SetVertices(dome); sky.SetTriangles(shell, 0); sky.bounds = new Bounds(new Vector3(0f, 0f, 0f), Vector3.one * 400f); Piece(rooms["Street"], "Sky", Keep(sky, "Sky.mesh.asset"), materials["Sky"]);
        var random = new System.Random(5); const int flakes = 2600; var p = new Vector3[flakes * 4]; var uv = new Vector2[flakes * 4]; var seed = new Vector2[flakes * 4]; var t = new int[flakes * 6]; for (int i = 0; i < flakes; i++) { var c = new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble()); var r = new Vector2((float)random.NextDouble(), (float)random.NextDouble()); for (int k = 0; k < 4; k++) { p[i * 4 + k] = c; seed[i * 4 + k] = r; uv[i * 4 + k] = new Vector2(k is 1 or 2 ? 1f : -1f, k >= 2 ? 1f : -1f); } new[] { 0, 1, 2, 0, 2, 3 }.Select(k => i * 4 + k).ToArray().CopyTo(t, i * 6); }
        var snow = new Mesh { name = "Snow", vertices = p, uv = uv, uv2 = seed, triangles = t, bounds = new Bounds(Vector3.zero, Vector3.one * 400f) }; Piece(rooms["Street"], "Snow", Keep(snow, "Snow.mesh.asset"), materials["Snow"]);
        var shaft = Shaft(0.44f, 2.6f, Size("searchlight 0").y); foreach (int i in new[] { 0, 1 }) { var piece = Piece(own["Searchlight " + i], "Shaft", shaft, materials["Shaft"]); piece.transform.localPosition = At("searchlight " + i) - own["Searchlight " + i].localPosition; }
    }

    static Mesh Shaft(float low, float high, float length)
    {
        const int sides = 32; var p = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int j = 0; j < 2; j++) for (int i = 0; i <= sides; i++) { float a = Mathf.PI * 2f * i / sides, r = j == 0 ? low : high; p.Add(new Vector3(Mathf.Cos(a) * r, j * length, Mathf.Sin(a) * r)); n.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))); uv.Add(new Vector2(i / (float)sides, j)); }
        for (int i = 0; i < sides; i++) { int k = i + sides + 1; t.AddRange(new[] { i, k, i + 1, i + 1, k, k + 1 }); }
        var mesh = new Mesh { name = "Shaft" }; mesh.SetVertices(p); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateBounds(); return Keep(mesh, "Shaft.mesh.asset");
    }

    // ---- shapes ----

    static readonly VertexAttributeDescriptor[] Layout =
    {
        new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
        new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
        new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm16, 2),
        new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float16, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.UNorm8, 4),
    };
    const int Stride = 48;

    static Mesh Mesh(string name)
    {
        var bytes = File.ReadAllBytes(Out + "model/" + name + ".mesh");
        int corners = BitConverter.ToInt32(bytes, 0), indices = BitConverter.ToInt32(bytes, 4);
        var mesh = new Mesh { name = name };
        mesh.SetVertexBufferParams(corners, Layout);
        mesh.SetVertexBufferData(bytes, 8, 0, corners * Stride);
        bool wide = corners > 65535;
        mesh.SetIndexBufferParams(indices, wide ? IndexFormat.UInt32 : IndexFormat.UInt16);
        if (wide) { var i = new uint[indices]; Buffer.BlockCopy(bytes, 8 + corners * Stride, i, 0, indices * 4); mesh.SetIndexBufferData(i, 0, 0, indices); }
        else { var i = new ushort[indices]; for (int k = 0; k < indices; k++) i[k] = (ushort)BitConverter.ToInt32(bytes, 8 + corners * Stride + k * 4); mesh.SetIndexBufferData(i, 0, 0, indices); }
        mesh.subMeshCount = 1;
        mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices));
        mesh.RecalculateBounds();
        // Cards get their size in the shader; the curtain moves
        if (name.Contains("-Halo")) { var b = mesh.bounds; b.Expand(6f); mesh.bounds = b; }
        if (name.StartsWith("Curtain")) { var b = mesh.bounds; b.Expand(1f); mesh.bounds = b; }
        mesh.UploadMeshData(false);
        return Keep(mesh, name + ".mesh.asset");
    }
}

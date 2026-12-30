using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>Everything that stands in front of the camera, its lamps, and the camera. Lives far away from the level, on a layer of its own.</summary>
public sealed partial class Set : IDisposable
{
    public const int Room = 31;
    public static readonly Vector3 Place = new Vector3(0f, 1500f, 0f);
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public readonly Transform Root;
    readonly List<Light> lamps = new List<Light>();
    readonly List<Object> made = new List<Object>();
    /// <summary>The light from everywhere: from above, from below.</summary>
    public Color Sky = new Color(0.05f, 0.05f, 0.06f), Ground = new Color(0.02f, 0.02f, 0.02f);
    /// <summary>What shiny things mirror: a function from a direction to light.</summary>
    public Func<Vector3, Color> Mirror = d => new Color(0.03f, 0.03f, 0.035f);
    public float Exposure = 1f;
    /// <summary>Exposes so that the brightest hundredth of the picture comes out at this. 0: as Exposure says.</summary>
    public float Auto;

    static Shader lit; static Shader Lit => lit ? lit : lit = Resources.FindObjectsOfTypeAll<Material>().First(m => m && m.shader && m.shader.name == "Universal Render Pipeline/Lit").shader;

    public Set() { Root = new GameObject("Studio set").transform; Root.position = Place; }

    // ---- the game's characters ----

    static Player AnyPlayer => Resources.FindObjectsOfTypeAll<Player>().First(p => typeof(Player).GetField("playerBodyAttackerPrefab", All).GetValue(p) != null);
    static Component Prefab(string field) => (Component)typeof(Player).GetField(field, All).GetValue(AnyPlayer);
    static T Field<T>(object of, string name) { for (var t = of.GetType(); t != null; t = t.BaseType) { var f = t.GetField(name, All | BindingFlags.DeclaredOnly); if (f != null) return (T)f.GetValue(of); } throw new Exception("no " + name + " in " + of.GetType()); }

    public sealed class Actor
    {
        public Transform Body, Groin, Torso, Head, Face, PadLeft, PadRight;
        public TMP_Text Number, Name;
        public Actor Turn(float yaw, float pitch = 0f, float roll = 0f) { Body.localRotation = Quaternion.Euler(pitch, yaw, roll); return this; }
        public Actor At(float x, float y, float z) { Body.localPosition = new Vector3(x, y, z); return this; }
        /// <summary>How the upper body is turned against the hips, and the head against the upper body.</summary>
        public Actor Pose(float pitch, float yaw, float roll, float headPitch, float headYaw, float headRoll) { Torso.localRotation = Quaternion.Euler(pitch, yaw, roll); Head.localRotation = Quaternion.Euler(headPitch, headYaw, headRoll); return this; }
        public Actor Hips(float pitch, float yaw, float roll) { Groin.localRotation = Quaternion.Euler(pitch, yaw, roll); return this; }
        public Actor Pads(Vector3 left, Vector3 leftTurn, Vector3 right, Vector3 rightTurn) { PadLeft.localPosition = left; PadLeft.localEulerAngles = leftTurn; PadRight.localPosition = right; PadRight.localEulerAngles = rightTurn; return this; }
    }

    static Transform Find(Transform under, string name) => under.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

    public Actor Actor_(bool goalie, bool blue, int jersey = 2048, int headgear = -1, int mustache = -1, int beard = -1, string number = "", string name = "", int flag = -1)
    {
        var prefab = Prefab(goalie ? "playerBodyGoaliePrefab" : "playerBodyAttackerPrefab");
        var body = Object.Instantiate(prefab.transform.Find("Player Mesh").gameObject, Root); body.name = goalie ? "Goalie" : "Attacker";
        var mesh = body.GetComponent<PlayerMesh>(); var role = goalie ? PlayerRole.Goalie : PlayerRole.Attacker; var team = blue ? PlayerTeam.Blue : PlayerTeam.Red;
        bool hair = headgear is >= 537 and <= 539;
        mesh.SetHeadgearID(headgear == -1 ? goalie ? 527 : 513 : headgear == 0 || hair ? -1 : headgear, role); mesh.SetMustacheID(mustache); mesh.SetBeardID(beard); mesh.SetFlagID(flag);
        if (hair) Find(body.transform, headgear == 537 ? "Hair Buzz Cut" : headgear == 538 ? "Hair Mohawk" : "Hair Pony Tail").gameObject.SetActive(true);
        // Spectators' jerseys are for any team
        var torso = mesh.PlayerTorso; var picture = Field<List<Jersey>>(torso, "jerseys").First(j => j.ID == jersey && (j.IsForTeam(team) || j.Team == JerseyTeam.Any)).Texture; torso.GetComponent<MeshRendererTexturer>().SetTexture(picture);
        var trousers = Field<List<Jersey>>(mesh.PlayerGroin, "jerseys").FirstOrDefault(j => j.ID == jersey && (j.IsForTeam(team) || j.Team == JerseyTeam.Any)); if (trousers != null) mesh.PlayerGroin.GetComponent<MeshRendererTexturer>().SetTexture(trousers.Texture);
        mesh.SetNumber(number); mesh.SetUsername(name);
        var a = new Actor { Body = body.transform, Groin = Find(body.transform, "Groin Bone"), Torso = Find(body.transform, "Torso Bone"), Head = Find(body.transform, "Head Bone"), Face = Find(body.transform, "Player Head"), PadLeft = Find(body.transform, "Leg Pad Left"), PadRight = Find(body.transform, "Leg Pad Right"), Number = Field<TMP_Text>(torso, "numberText"), Name = Field<TMP_Text>(torso, "usernameText") };
        a.PadLeft.gameObject.SetActive(goalie); a.PadRight.gameObject.SetActive(goalie);
        foreach (var r in body.GetComponentsInChildren<Renderer>(true)) if (r.name.Contains("Collider")) r.enabled = false;
        foreach (var script in body.GetComponentsInChildren<MonoBehaviour>(true).Where(b => !(b is TMP_Text)).OrderBy(b => b.GetType().Name == "MeshRendererTexturer")) Object.DestroyImmediate(script);
        foreach (var c in body.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        return a;
    }

    /// <summary>Another colour for all parts of an actor whose material is called so (Hair, Facial Hair, Skin, Eyes, Torso, Groin, Helmet, Leg Pad, Cage).</summary>
    public Actor Dye(Actor a, string part, Color color, float smooth = -1f, Color? glow = null)
    {
        foreach (var r in a.Body.GetComponentsInChildren<Renderer>(true))
        {
            var all = r.sharedMaterials; bool any = false;
            for (int i = 0; i < all.Length; i++) if (all[i] && all[i].name.StartsWith(part))
            {
                var m = new Material(all[i]); made.Add(m); all[i] = m; any = true; r.SetPropertyBlock(null, i);
                if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", color); if (m.HasProperty("_BaseColor")) { m.SetColor("_BaseColor", color); m.SetTexture("_BaseMap", null); } if (smooth >= 0f && m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                if (glow is Color g) { if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", g); if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", g); } }
            }
            if (any) r.sharedMaterials = all;
        }
        return a;
    }

    /// <summary>All of a thing in one material: glowing sticks, statues, shadows.</summary>
    public Transform Cover(Transform thing, Material mat) { foreach (var r in thing.GetComponentsInChildren<MeshRenderer>(true)) if (!r.GetComponent<TMP_Text>()) { var all = r.sharedMaterials; for (int i = 0; i < all.Length; i++) { all[i] = mat; r.SetPropertyBlock(null, i); } r.sharedMaterials = all; } return thing; }

    /// <summary>A piece of cloth over a part of an actor: what of its surface is on the good side of all planes (x, y, z in the part's own measures, facing the way it looks; w: distance), a little further out.</summary>
    public Transform Patch(Transform part, string child, float out_, Material mat, params Vector4[] planes)
    {
        var from = part.GetComponentsInChildren<MeshFilter>(true).First(m => m.name == child); var mesh = from.sharedMesh; var here = part.worldToLocalMatrix * from.transform.localToWorldMatrix; float size = here.MultiplyVector(Vector3.right).magnitude; var p = mesh.vertices; var n = mesh.normals; var t = mesh.triangles;
        var v2 = new List<Vector3>(); var n2 = new List<Vector3>(); var t2 = new List<int>();
        for (int k = 0; k < t.Length; k += 3)
        {
            var poly = new List<(Vector3 p, Vector3 n)> { (p[t[k]], n[t[k]]), (p[t[k + 1]], n[t[k + 1]]), (p[t[k + 2]], n[t[k + 2]]) };
            foreach (var plane in planes)
            {
                var next = new List<(Vector3 p, Vector3 n)>(); float D(Vector3 q) { q = here.MultiplyPoint3x4(q); return plane.x * q.x + plane.y * q.y + plane.z * q.z + plane.w; }
                for (int i = 0; i < poly.Count; i++) { var a = poly[i]; var b = poly[(i + 1) % poly.Count]; float da = D(a.p), db = D(b.p); if (da >= 0f) next.Add(a); if (da >= 0f != db >= 0f) { float s = da / (da - db); next.Add((Vector3.Lerp(a.p, b.p, s), Vector3.Lerp(a.n, b.n, s))); } }
                poly = next; if (poly.Count < 3) break;
            }
            if (poly.Count < 3) continue; int first = v2.Count; foreach (var c in poly) { v2.Add(c.p + c.n.normalized * (out_ / size)); n2.Add(c.n); } for (int i = 1; i + 1 < poly.Count; i++) t2.AddRange(new[] { first, first + i, first + i + 1 });
        }
        return Shape(from.transform, Vector3.zero, Vector3.zero, mat, v2, n2, t2);
    }

    /// <summary>A stick. Its blade's end is at +z, the end of the shaft at -z.</summary>
    public Transform Stick(bool goalie, bool blue, int skin, Vector3 at, Vector3 turn, int bladeTape = -1, int shaftTape = -1, Transform under = null)
    {
        var from = Prefab(goalie ? "stickGoaliePrefab" : "stickAttackerPrefab").GetComponentInChildren<StickMesh>(true);
        var holder = new GameObject("Stick").transform; holder.SetParent(under ? under : Root, false); holder.localPosition = at; holder.localEulerAngles = turn;
        var stick = Object.Instantiate(from.gameObject, holder); stick.transform.localPosition = Vector3.zero; stick.transform.localRotation = Quaternion.identity;
        var mesh = stick.GetComponent<StickMesh>(); mesh.SetSkinID(skin, blue ? PlayerTeam.Blue : PlayerTeam.Red); try { mesh.SetBladeTapeID(bladeTape); mesh.SetShaftTapeID(shaftTape); } catch (Exception e) { Debug.Log("STUDIO tape " + e.Message); }
        foreach (var c in stick.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        return holder;
    }

    public Transform Puck(Vector3 at, Vector3 turn, float scale = 1f, Transform under = null)
    {
        var from = Resources.FindObjectsOfTypeAll<Puck>().First(); var mesh = from.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == "puck");
        var t = new GameObject("Puck").transform; t.SetParent(under ? under : Root, false); t.localPosition = at; t.localEulerAngles = turn; t.localScale = Vector3.one * 4f * scale;
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh; t.gameObject.AddComponent<MeshRenderer>().sharedMaterials = mesh.GetComponent<MeshRenderer>().sharedMaterials; return t;
    }

    // ---- things of my own ----

    public Material Paint(Color color, float smooth = 0.4f, float metal = 0f, Color? glow = null, Texture picture = null)
    {
        var m = new Material(Lit); made.Add(m); m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); if (picture) m.SetTexture("_BaseMap", picture);
        if (glow is Color g) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", g); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; } return m;
    }

    public Transform Thing(PrimitiveType kind, Transform under, Vector3 at, Vector3 turn, Vector3 size, Material mat)
    {
        var g = GameObject.CreatePrimitive(kind); foreach (var c in g.GetComponents<Collider>()) Object.DestroyImmediate(c); g.transform.SetParent(under ? under : Root, false); g.transform.localPosition = at; g.transform.localEulerAngles = turn; g.transform.localScale = size; g.GetComponent<MeshRenderer>().sharedMaterial = mat; return g.transform;
    }

    /// <summary>Turned on a lathe around y: radius and height of each ring.</summary>
    public Transform Lathe(Transform under, Vector3 at, Vector3 turn, Material mat, params Vector2[] line)
    {
        const int sides = 64; var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i + 1 < line.Length; i++)
        {
            Vector2 a = line[i], b = line[i + 1]; var side = new Vector2(b.y - a.y, a.x - b.x).normalized; int first = v.Count;
            for (int k = 0; k <= sides; k++) { float w = Mathf.PI * 2f * k / sides; var o = new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w)); v.Add(o * a.x + Vector3.up * a.y); v.Add(o * b.x + Vector3.up * b.y); var m = o * side.x + Vector3.up * side.y; n.Add(m); n.Add(m); }
            for (int k = 0; k < sides; k++) { int p = first + k * 2; t.AddRange(new[] { p, p + 1, p + 3, p, p + 3, p + 2 }); }
        }
        return Shape(under, at, turn, mat, v, n, t);
    }

    public Transform Shape(Transform under, Vector3 at, Vector3 turn, Material mat, List<Vector3> v, List<Vector3> n, List<int> t, List<Vector2> uv = null)
    {
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32 }; made.Add(mesh); mesh.SetVertices(v); if (n != null) mesh.SetNormals(n); if (uv != null) mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); if (n == null) mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var g = new GameObject("Shape").transform; g.SetParent(under ? under : Root, false); g.localPosition = at; g.localEulerAngles = turn; g.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; g.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat; return g;
    }

    // ---- light ----

    /// <summary>A lamp somewhere that looks somewhere. angle 0: shines everywhere.</summary>
    public Light Lamp(Vector3 from, Vector3 to, Color color, float strength, float angle = 60f, bool shadow = true, float range = 40f)
    {
        var l = new GameObject("Lamp").AddComponent<Light>(); l.transform.SetParent(Root, false); l.transform.localPosition = from; if ((to - from).sqrMagnitude > 0f) l.transform.rotation = Quaternion.LookRotation(to - from);
        l.type = angle > 0f ? LightType.Spot : LightType.Point; if (angle > 0f) { l.spotAngle = angle; l.innerSpotAngle = angle * 0.6f; }
        l.color = color; l.intensity = strength; l.range = range; l.shadows = shadow ? LightShadows.Soft : LightShadows.None; l.shadowStrength = 1f; l.shadowBias = 0.02f; l.shadowNormalBias = 0.1f; l.cullingMask = 1 << Room; Fine(l); lamps.Add(l); return l;
    }

    static void Fine(Light l) { var d = l.gameObject.GetComponent<UniversalAdditionalLightData>(); if (!d) d = l.gameObject.AddComponent<UniversalAdditionalLightData>(); d.usePipelineSettings = false; d.softShadowQuality = SoftShadowQuality.High; if (l.type != LightType.Directional) d.additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh; }

    /// <summary>Finer shadows than the game's, for as long as the picture takes.</summary>
    static Action Shadows()
    {
        var asset = GraphicsSettings.currentRenderPipeline; var kept = new List<(FieldInfo f, object v)>();
        void Put(string name, object v) { var f = typeof(UniversalRenderPipelineAsset).GetField(name, All); if (f == null) { Debug.Log("STUDIO no " + name); return; } kept.Add((f, f.GetValue(asset))); f.SetValue(asset, f.FieldType.IsEnum ? Enum.ToObject(f.FieldType, v) : v); }
        Put("m_MainLightShadowsSupported", true); Put("m_MainLightShadowmapResolution", 8192); Put("m_AdditionalLightShadowsSupported", true); Put("m_AdditionalLightsShadowmapResolution", 8192); Put("m_AdditionalLightsShadowResolutionTierHigh", 4096);
        Put("m_SoftShadowsSupported", true); Put("m_SoftShadowQuality", 3); Put("m_ShadowDistance", Reach); Put("m_ShadowCascadeCount", 1); Put("m_AdditionalLightsRenderingMode", 1); Put("m_AdditionalLightsPerObjectLimit", 8);
        return () => { foreach (var (f, v) in kept) f.SetValue(asset, v); };
    }
    /// <summary>How far from the camera things still throw shadows. The nearer, the sharper.</summary>
    public static float Reach = 14f;

    /// <summary>The sun of this set: from a direction, everywhere the same.</summary>
    public Light Sun(Vector3 from, Color color, float strength, bool shadow = true)
    {
        var l = new GameObject("Sun").AddComponent<Light>(); l.transform.SetParent(Root, false); l.transform.rotation = Quaternion.LookRotation(-from); l.type = LightType.Directional; l.color = color; l.intensity = strength; l.shadows = shadow ? LightShadows.Soft : LightShadows.None; l.shadowBias = 0.02f; l.shadowNormalBias = 0.1f; l.cullingMask = 1 << Room; Fine(l); lamps.Add(l); return l;
    }

    Cubemap Cube()
    {
        const int size = 128; var cube = new Cubemap(size, TextureFormat.RGBAHalf, true); made.Add(cube);
        for (int f = 0; f < 6; f++)
        {
            var p = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                var d = f == 0 ? new Vector3(1f, -v, -u) : f == 1 ? new Vector3(-1f, -v, u) : f == 2 ? new Vector3(u, 1f, v) : f == 3 ? new Vector3(u, -1f, -v) : f == 4 ? new Vector3(u, -v, 1f) : new Vector3(-u, -v, -1f);
                p[y * size + x] = Mirror(d.normalized);
            }
            cube.SetPixels(p, (CubemapFace)f);
        }
        cube.Apply(true); return cube;
    }

    void Around()
    {
        // The light from everywhere, as the shaders want it: a level and a slope
        Color flat = (Sky + Ground) * 0.5f, slope = (Sky - Ground) * 0.5f; var block = new MaterialPropertyBlock();
        foreach (var t in Root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Room;
        foreach (var r in Root.GetComponentsInChildren<Renderer>(true))
        {
            r.lightProbeUsage = LightProbeUsage.CustomProvided; r.reflectionProbeUsage = ReflectionProbeUsage.Simple; r.shadowCastingMode = r.sharedMaterial && r.sharedMaterial.renderQueue > 2600 ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
            for (int i = 0; i < r.sharedMaterials.Length; i++)
            {
                r.GetPropertyBlock(block, i);
                block.SetVector("unity_SHAr", new Vector4(0f, slope.r, 0f, flat.r)); block.SetVector("unity_SHAg", new Vector4(0f, slope.g, 0f, flat.g)); block.SetVector("unity_SHAb", new Vector4(0f, slope.b, 0f, flat.b));
                foreach (var id in new[] { "unity_SHBr", "unity_SHBg", "unity_SHBb", "unity_SHC" }) block.SetVector(id, Vector4.zero);
                r.SetPropertyBlock(block, i);
            }
        }
    }

    // ---- the picture ----

    /// <summary>Where a picture is taken from. It is written down next to the pictures, so that what is painted around them later fits.</summary>
    public sealed class Cam
    {
        public int W = 1008, H = 1494; public Vector3 From, To; public float Fov, Roll, ShiftX, ShiftY;
        public Cam(Vector3 from, Vector3 to, float fov, float roll = 0f, float shiftX = 0f, float shiftY = 0f) { From = from; To = to; Fov = fov; Roll = roll; ShiftX = shiftX; ShiftY = shiftY; }
        public Cam Size(int w, int h) { W = w; H = h; return this; }
        static string N(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
        public string Text => string.Join(" ", new float[] { W, H, From.x, From.y, From.z, To.x, To.y, To.z, Fov, Roll, ShiftX, ShiftY }.Select(N));
    }

    /// <summary>One layer of a picture: only these things are seen, everything else just throws its shadow on them.</summary>
    public IEnumerator Layer(string file, Cam cam, params Transform[] show) => Some(file, cam, false, show);
    /// <summary>The same as the ice would mirror it.</summary>
    public IEnumerator Below(string file, Cam cam, params Transform[] show) => Some(file, cam, true, show);

    IEnumerator Some(string file, Cam cam, bool below, Transform[] show)
    {
        Around(); var all = Root.GetComponentsInChildren<Renderer>(true); var were = all.Select(r => r.shadowCastingMode).ToArray();
        if (show.Length > 0) for (int i = 0; i < all.Length; i++) { bool seen = false; foreach (var s in show) seen |= all[i].transform.IsChildOf(s); if (!seen) all[i].shadowCastingMode = below || were[i] == ShadowCastingMode.Off ? ShadowCastingMode.Off : ShadowCastingMode.ShadowsOnly; if (!seen && all[i].shadowCastingMode == ShadowCastingMode.Off) all[i].forceRenderingOff = true; }
        kept = true; yield return Take(file, cam.W, cam.H, cam.From, cam.To, cam.Fov, below, cam.Roll, cam.ShiftX, cam.ShiftY); kept = false;
        for (int i = 0; i < all.Length; i++) if (all[i]) { all[i].shadowCastingMode = were[i]; all[i].forceRenderingOff = false; }
        File.WriteAllText(System.IO.Path.ChangeExtension(file, ".cam"), cam.Text);
    }
    bool kept;

    /// <summary>How much light gets to each place of the floor, with everybody's shadows on it.</summary>
    public IEnumerator Light(string file, Cam cam, float size = 60f)
    {
        var white = Paint(Color.white, 0f); white.SetFloat("_SpecularHighlights", 0f); white.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); white.SetFloat("_EnvironmentReflections", 0f); white.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        var floor = Thing(PrimitiveType.Plane, null, Vector3.zero, Vector3.zero, Vector3.one * size / 10f, white); var (sky, ground) = (Sky, Ground); Ground = Sky; Auto = 0.55f; yield return Layer(file, cam, floor); Auto = 0f; (Sky, Ground) = (sky, ground); Object.DestroyImmediate(floor.gameObject);
    }

    /// <summary>A photo of the game's own rink, as it stands there, from where the poster's camera would be if the set stood at this place of it, turned by so much.</summary>
    public static IEnumerator Real(string file, Cam cam, Vector3 set, float yaw, float exposure)
    {
        var turn = Quaternion.Euler(0f, yaw, 0f); var holder = new GameObject("Studio camera"); var c = holder.AddComponent<Camera>(); const int fine = 2;
        var big = new RenderTexture(cam.W * fine, cam.H * fine, 32, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 8 }; var small = new RenderTexture(cam.W, cam.H, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear); var tall = new Texture2D(cam.W, cam.H, TextureFormat.RGBAHalf, false, true);
        c.enabled = false; c.targetTexture = big; c.fieldOfView = cam.Fov; c.nearClipPlane = 0.05f; c.farClipPlane = 300f; c.cullingMask = ~((1 << Room) | (1 << 5)); c.clearFlags = CameraClearFlags.Skybox; c.allowHDR = true; c.allowMSAA = true;
        var data = c.GetUniversalAdditionalCameraData(); data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None; data.renderShadows = true;
        // The people of the match stay out of it
        var hidden = Object.FindObjectsByType<PlayerBody>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Cast<Component>().Concat(Object.FindObjectsByType<Stick>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)).Concat(Object.FindObjectsByType<Puck>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)).SelectMany(p => p.GetComponentsInChildren<Renderer>()).Concat(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(r => r.name.ToLowerInvariant().Contains("christmas"))).Where(r => !r.forceRenderingOff).ToArray(); foreach (var r in hidden) r.forceRenderingOff = true;
        holder.transform.position = set + turn * cam.From; holder.transform.rotation = turn * Quaternion.LookRotation(cam.To - cam.From) * Quaternion.Euler(0f, 0f, cam.Roll);
        if (cam.ShiftX != 0f || cam.ShiftY != 0f) { c.ResetProjectionMatrix(); var p = c.projectionMatrix; p.m02 = cam.ShiftX; p.m12 = cam.ShiftY; c.projectionMatrix = p; }
        for (int k = 0; k < 4; k++) { yield return null; RenderPipeline.SubmitRenderRequest(c, new UniversalRenderPipeline.SingleCameraRequest { destination = big }); }
        foreach (var r in hidden) if (r) r.forceRenderingOff = false;
        Graphics.Blit(big, small); var was = RenderTexture.active; RenderTexture.active = small; tall.ReadPixels(new Rect(0, 0, cam.W, cam.H), 0, 0); tall.Apply(); RenderTexture.active = was; var got = tall.GetPixels();
        var made8 = new Texture2D(cam.W, cam.H, TextureFormat.RGB24, false, true); made8.SetPixels(got.Select(p => new Color(Film(p.r * exposure), Film(p.g * exposure), Film(p.b * exposure))).ToArray());
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)); File.WriteAllBytes(file, made8.EncodeToPNG()); File.WriteAllText(System.IO.Path.ChangeExtension(file, ".cam"), cam.Text);
        Object.DestroyImmediate(holder); big.Release(); small.Release(); Object.DestroyImmediate(big); Object.DestroyImmediate(small); Object.DestroyImmediate(tall); Object.DestroyImmediate(made8);
    }

    /// <summary>Takes the picture and cuts it out: once before black, once before white. below: as a mirror on the floor (y = 0) would show it.</summary>
    public IEnumerator Take(string file, int w, int h, Vector3 from, Vector3 to, float fov, bool below = false, float roll = 0f, float shiftX = 0f, float shiftY = 0f)
    {
        if (!kept) Around();
        var others = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.enabled && !lamps.Contains(l)).ToArray(); foreach (var l in others) l.enabled = false;
        var (mode, mirror, strength, fog) = (RenderSettings.defaultReflectionMode, RenderSettings.customReflectionTexture, RenderSettings.reflectionIntensity, RenderSettings.fog);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = Cube(); RenderSettings.reflectionIntensity = 1f; RenderSettings.fog = false;
        const int fine = 2; var big = new RenderTexture(w * fine, h * fine, 32, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 8 }; var small = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear); var tall = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true);
        var holder = new GameObject("Studio camera"); var cam = holder.AddComponent<Camera>(); cam.enabled = false; cam.targetTexture = big; cam.fieldOfView = fov; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200f; cam.cullingMask = 1 << Room; cam.clearFlags = CameraClearFlags.SolidColor; cam.allowHDR = true; cam.allowMSAA = true;
        var data = cam.GetUniversalAdditionalCameraData(); data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None; data.renderShadows = true;
        if (below) { from.y = -from.y; to.y = -to.y; } holder.transform.position = Place + from; holder.transform.rotation = Quaternion.LookRotation(to - from) * Quaternion.Euler(0f, 0f, below ? -roll : roll);
        if (shiftX != 0f || shiftY != 0f) { cam.ResetProjectionMatrix(); var p = cam.projectionMatrix; p.m02 = shiftX; p.m12 = below ? -shiftY : shiftY; cam.projectionMatrix = p; }
        var back = Shadows(); var got = new Color[2][]; var request = new UniversalRenderPipeline.SingleCameraRequest { destination = big };
        for (int pass = 0; pass < 2; pass++)
        {
            cam.backgroundColor = pass == 0 ? Color.black : Color.white;
            for (int again = 0; again < (pass == 0 ? 3 : 2); again++) { yield return null; RenderPipeline.SubmitRenderRequest(cam, request); }
            Graphics.Blit(big, small); var was = RenderTexture.active; RenderTexture.active = small; tall.ReadPixels(new Rect(0, 0, w, h), 0, 0); tall.Apply(); RenderTexture.active = was; got[pass] = tall.GetPixels();
        }
        back(); foreach (var l in others) if (l) l.enabled = true;
        (RenderSettings.defaultReflectionMode, RenderSettings.customReflectionTexture, RenderSettings.reflectionIntensity, RenderSettings.fog) = (mode, mirror, strength, fog);
        Object.DestroyImmediate(holder); big.Release(); small.Release(); Object.DestroyImmediate(big); Object.DestroyImmediate(small); Object.DestroyImmediate(tall);

        float was_ = Exposure; if (Auto > 0f) { var levels = new List<float>(); for (int i = 0; i < w * h; i += 7) { float a = 1f - ((got[1][i].r - got[0][i].r) + (got[1][i].g - got[0][i].g) + (got[1][i].b - got[0][i].b)) / 3f; if (a > 0.9f) levels.Add(Mathf.Max(got[0][i].r, got[0][i].g, got[0][i].b)); } levels.Sort(); if (levels.Count > 0) Exposure = Auto / Mathf.Max(1e-4f, levels[(int)(levels.Count * 0.99f)]); }
        var made8 = new Texture2D(w, h, TextureFormat.RGBA32, false, true); var pixels = new Color32[w * h]; byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int i = y * w + x; Color k = got[0][i], l = got[1][i]; float a = Mathf.Clamp01(1f - ((l.r - k.r) + (l.g - k.g) + (l.b - k.b)) / 3f); if (a < 0.002f) continue; if (a > 0.985f) a = 1f;
            pixels[(below ? h - 1 - y : y) * w + x] = new Color32(B(Film(k.r / a * Exposure)), B(Film(k.g / a * Exposure)), B(Film(k.b / a * Exposure)), B(a));
        }
        Exposure = was_; made8.SetPixels32(pixels); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)); File.WriteAllBytes(file, made8.EncodeToPNG()); Object.DestroyImmediate(made8);
    }

    /// <summary>From light to a picture's numbers: a straight middle, a soft shoulder.</summary>
    static float Film(float v) { v = Mathf.Max(0f, v); const float knee = 0.6f; if (v > knee) v = knee + (1f - knee) * (1f - Mathf.Exp(-(v - knee) / (1f - knee))); return Mathf.LinearToGammaSpace(v); }

    public void Dispose() { Object.DestroyImmediate(Root.gameObject); foreach (var o in made) if (o) Object.DestroyImmediate(o); }
}

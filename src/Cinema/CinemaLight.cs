using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace WebsiteMOTD
{
    /// <summary>
    /// The building's light on what moves in it: players and their sticks. The walls have theirs painted on, but
    /// players would look as they do on the ice. So each gets the light of the air around them (see
    /// <see cref="CinemaAir"/>), warm under the marquee, dim in the hall, and in the colours of the film. The rink's
    /// one live lamp stays, because it throws their shadows, but only as strong as what comes from above there.
    /// </summary>
    internal static class CinemaLight
    {
        private const float FollowSeconds = 0.12f;
        private const float Notable = 0.006f;           // a change too small to see isn't passed on
        private const float LookAgainSeconds = 2f;      // for a helmet that was put on, or a new stick
        private const float LampShare = 0.3f;
        private const float AsWhite = 0.35f;
        private static readonly Vector3 LowLamps = new Vector3(1f, 0.68f, 0.38f);       // LOW_LIGHT in Palace.hlsl
        // As the shaders have it for each room (_Balance)
        private static readonly Vector3[] Balance = { Vector3.one, new Vector3(1.08f, 1.18f, 1.50f), new Vector3(1.10f, 1.12f, 1.22f) };

        private static readonly int[] Straight = { Shader.PropertyToID("unity_SHAr"), Shader.PropertyToID("unity_SHAg"), Shader.PropertyToID("unity_SHAb") };
        private static readonly int[] Curved = { Shader.PropertyToID("unity_SHBr"), Shader.PropertyToID("unity_SHBg"), Shader.PropertyToID("unity_SHBb"), Shader.PropertyToID("unity_SHC") };
        private static readonly int FaceColor = Shader.PropertyToID("_FaceColor");
        private static readonly int Exposure = Shader.PropertyToID("_Exposure");

        private sealed class Part
        {
            public Renderer Renderer;
            public int Materials;
            public bool IsText;
            public LightProbeUsage Before;
            public ReflectionProbeUsage MirroredBefore;
        }

        private sealed class Lit
        {
            public Stick Stick;
            public List<Part> Parts = new List<Part>();
            public readonly Vector4[] Now = new Vector4[3], Told = new Vector4[3];
            public float LookAgain;
            public bool IsNew = true, IsSeen;
            public System.Action<Vector4[]> Own;
        }

        private static CinemaAir air;
        private static readonly Dictionary<PlayerBody, Lit> players = new Dictionary<PlayerBody, Lit>();
        private static readonly List<PlayerBody> gone = new List<PlayerBody>();
        private static readonly Dictionary<Transform, Lit> figures = new Dictionary<Transform, Lit>();
        private static readonly Vector4[] around = new Vector4[CinemaAir.Kinds], light = new Vector4[3];
        private static MaterialPropertyBlock block;

        private static Light lamp;
        private static float lampStrength;
        private static Color lampColor;
        private static AmbientMode ambient;
        private static Color ambientColor;
        private static DefaultReflectionMode reflection;
        private static Texture reflected;
        private static float reflectionStrength;
        private static Material sky, darkness;
        private static bool changed;
        private static readonly Material[] mirrors = new Material[3];

        private static readonly int Mirror = Shader.PropertyToID("_Mirror");
        private static readonly int[] Walls = { Shader.PropertyToID("_RoomFrom"), Shader.PropertyToID("_RoomMin"), Shader.PropertyToID("_RoomMax") };
        /// <summary>How bright a room is in something shiny, for the shaders of loose things.</summary>
        public static readonly int Mirrored = Shader.PropertyToID("_LooseMirror");

        /// <summary>Whether it is known how bright it is anywhere.</summary>
        public static bool IsReady => air != null;

        public static void Start()
        {
            air = CinemaAir.Read(CinemaBundle.Air);
            if (air == null) return;
            block ??= new MaterialPropertyBlock();
            lamp = CinemaView.Level.GetComponentsInChildren<Light>(false).Where(l => l.type == LightType.Directional && l.enabled && l.intensity > 0f).OrderByDescending(l => l.intensity).FirstOrDefault();
            if (lamp)
            {
                lampStrength = lamp.intensity;
                lampColor = lamp.color;
            }
            ambient = RenderSettings.ambientMode;
            ambientColor = RenderSettings.ambientLight;
            reflection = RenderSettings.defaultReflectionMode;
            reflected = RenderSettings.customReflectionTexture;
            reflectionStrength = RenderSettings.reflectionIntensity;
            // The street has its own sky, and behind the walls it is dark. The rink's sky would shine through every crack beside a door.
            sky = RenderSettings.skybox;
            if (sky && sky.HasProperty(Exposure))
            {
                darkness = new Material(sky);
                darkness.SetFloat(Exposure, 0f);
                RenderSettings.skybox = darkness;
            }
            changed = true;
            for (int room = 0; room < mirrors.Length; room++) mirrors[room] = FindMirror(((CinemaPlan.Room)room).ToString());
        }

        /// <summary>Something shiny in a room, that knows what it mirrors. Helmets and visors, and what is carried, do the same.</summary>
        private static Material FindMirror(string room)
        {
            var place = CinemaView.Root.Find(room);
            if (!place) return null;
            foreach (var renderer in place.GetComponentsInChildren<MeshRenderer>(true))
            {
                var material = renderer.sharedMaterial;
                if (material && material.HasProperty(Mirror) && material.GetTexture(Mirror)) return material;
            }
            return null;
        }

        public static void Stop()
        {
            foreach (var lit in players.Values) Forget(lit);
            players.Clear();
            figures.Clear();
            if (lamp)
            {
                lamp.intensity = lampStrength;
                lamp.color = lampColor;
            }
            lamp = null;
            // Another scene has its own, and it isn't up to us to change that
            if (changed && CinemaView.SceneIsStill)
            {
                RenderSettings.ambientMode = ambient;
                RenderSettings.ambientLight = ambientColor;
                RenderSettings.defaultReflectionMode = reflection;
                RenderSettings.customReflectionTexture = reflected;
                RenderSettings.reflectionIntensity = reflectionStrength;
                if (darkness && RenderSettings.skybox == darkness) RenderSettings.skybox = sky;
            }
            changed = false;
            if (darkness) Object.Destroy(darkness);
            sky = darkness = null;
            reflected = null;
            for (int room = 0; room < mirrors.Length; room++) mirrors[room] = null;
            air = null;
        }

        public static void LateTick()
        {
            if (air == null) return;
            if (darkness) darkness.SetFloat(Exposure, 0f);      // a mod with a day and a night sets it all the time
            var eye = CinemaLook.Eye;
            LightRoom(eye);

            foreach (var player in players) player.Value.IsSeen = false;
            foreach (var body in PlayerRegistry.GetPlayerBodies())
            {
                if (!body) continue;
                if (!players.TryGetValue(body, out var lit)) players[body] = lit = new Lit();
                lit.IsSeen = true;
                LightOne(body, body.Player ? body.Player.Stick : null, lit);
            }
            foreach (var player in players) if (!player.Value.IsSeen) gone.Add(player.Key);
            foreach (var body in gone) players.Remove(body);
            gone.Clear();
            foreach (var figure in figures) if (figure.Key) LightOne(figure.Key, null, figure.Value);
        }

        /// <summary>Somebody who only looks like a player, see <see cref="CinemaStaff"/>.</summary>
        /// <param name="own">What light they are in, if that isn't what there is where they stand. As <see cref="LightAt"/> has it.</param>
        internal static void Add(Transform figure, System.Action<Vector4[]> own = null) => figures[figure] = new Lit { Own = own };

        internal static void Forget(Transform figure) => figures.Remove(figure);

        /// <summary>For a photo: a player in other light than there is around them. Null: as they were before.</summary>
        internal static void Shine(PlayerBody body, Vector4[] on)
        {
            if (!players.TryGetValue(body, out var lit)) return;
            foreach (var part in lit.Parts) if (part.Renderer && part.Renderer.gameObject.activeInHierarchy) Tell(part, on ?? lit.Told);
        }

        /// <summary>Whoever is in a photo is somewhere else: the rink's lamp doesn't reach there, and helmets mirror another room. Null: back in this one.</summary>
        internal static void Elsewhere(Texture mirror)
        {
            if (lamp) lamp.enabled = !mirror;
            if (mirror) here = (RenderSettings.defaultReflectionMode, RenderSettings.customReflectionTexture, RenderSettings.reflectionIntensity);
            RenderSettings.defaultReflectionMode = mirror ? DefaultReflectionMode.Custom : here.Mode;
            RenderSettings.customReflectionTexture = mirror ? mirror : here.Mirror;
            RenderSettings.reflectionIntensity = mirror ? 1f : here.Strength;
        }

        private static (DefaultReflectionMode Mode, Texture Mirror, float Strength) here;

        // ---- the light at a place ----

        /// <summary>For red, green and blue: how much comes from where, and how much there is overall.</summary>
        internal static void LightAt(Vector3 at, Vector4[] into)
        {
            air.Sample(at, around);
            // Not from one moment to the next in the doorway
            float hall = Mathf.SmoothStep(0f, 1f, (at.IntoHall() + 0.9f) / 1.8f), lobby = Mathf.SmoothStep(0f, 1f, (at.z - CinemaPlan.Doors + 0.9f) / 1.8f);
            var balance = Vector3.Lerp(Vector3.Lerp(Balance[0], Balance[1], lobby), Balance[2], hall);
            float house = Mathf.Lerp(1f, CinemaShow.House, hall), low = hall * Mathf.Lerp(0.55f, 1f, CinemaShow.House);
            for (int c = 0; c < 3; c++)
            {
                var sum = around[CinemaAir.Red + c] * house + around[CinemaAir.Always] * (LowLamps[c] * low);
                for (int k = 0; k < 3; k++) sum += around[CinemaAir.Film + k] * (CinemaShow.Film(k)[c] * hall);
                into[c] = sum * balance[c];
            }
        }

        /// <summary>
        /// The same for small things. Whoever has been in warm light for a while sees white popcorn white, and it is
        /// shown a good part of the way there: seen from so close, there is nothing else to compare it with.
        /// </summary>
        internal static void LightThings(Vector3 at, Vector4[] into)
        {
            LightAt(at, into);
            var even = into[0] * 0.2126f + into[1] * 0.7152f + into[2] * 0.0722f;
            for (int c = 0; c < 3; c++) into[c] = Vector4.Lerp(into[c], even, AsWhite);
        }

        /// <summary>For something shiny in a room: what it mirrors, and where the walls are.</summary>
        internal static void Surround(CinemaPlan.Room room, MaterialPropertyBlock block)
        {
            var like = mirrors[(int)room];
            if (!like) return;
            block.SetTexture(Mirror, like.GetTexture(Mirror));
            foreach (int wall in Walls) if (like.HasProperty(wall)) block.SetVector(wall, like.GetVector(wall));
        }

        /// <summary>How bright that is just now. The pictures of the rooms were taken with all the lights on.</summary>
        internal static float MirrorIn(CinemaPlan.Room room) => room == CinemaPlan.Room.Hall ? Mathf.Clamp01(CinemaShow.House + 0.25f * CinemaShow.Film(1).magnitude) : 1f;

        private static void LightRoom(Vector3 eye)
        {
            LightAt(eye, light);
            var above = new Vector3(light[0].y + light[0].w, light[1].y + light[1].w, light[2].y + light[2].w);
            var all = new Vector3(light[0].w, light[1].w, light[2].w);
            float most = Mathf.Max(above.x, above.y, above.z, 0.001f);
            if (lamp)
            {
                // The shaders draw the shadows it throws, however weak it is itself. Off, there would be none.
                lamp.intensity = Mathf.Clamp(most * LampShare, 0.01f, lampStrength);
                lamp.color = new Color(above.x / most, above.y / most, above.z / most).gamma;
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(all.x, all.y, all.z).gamma;
            var room = eye.Room();
            var mirror = mirrors[(int)room] ? mirrors[(int)room].GetTexture(Mirror) : null;
            if (!mirror) return;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            if (RenderSettings.customReflectionTexture != mirror) RenderSettings.customReflectionTexture = mirror;
            RenderSettings.reflectionIntensity = MirrorIn(room);
        }

        // ---- on a player ----

        private static void LightOne(Component body, Stick stick, Lit lit)
        {
            if (lit.Own != null) lit.Own(light);
            else LightAt(body.transform.position, light);
            float follow = lit.IsNew ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime / FollowSeconds);
            float change = 0f;
            for (int c = 0; c < 3; c++)
            {
                lit.Now[c] = Vector4.Lerp(lit.Now[c], light[c], follow);
                var step = lit.Now[c] - lit.Told[c];
                change = Mathf.Max(change, Mathf.Abs(step.x), Mathf.Abs(step.y), Mathf.Abs(step.z), Mathf.Abs(step.w));
            }
            bool look = lit.Stick != stick || Time.unscaledTime >= lit.LookAgain;
            if (look) Look(body, stick, lit);
            if (!look && change < Notable) return;
            for (int c = 0; c < 3; c++) lit.Told[c] = lit.Now[c];
            lit.IsNew = false;
            foreach (var part in lit.Parts) if (part.Renderer && part.Renderer.gameObject.activeInHierarchy) Tell(part, lit.Told);
        }

        /// <summary>Everything a player is drawn with, also what they could put on.</summary>
        private static void Look(Component body, Stick stick, Lit lit)
        {
            lit.LookAgain = Time.unscaledTime + LookAgainSeconds;
            if (lit.Parts.Count > 0 && lit.Stick == stick) return;
            lit.Stick = stick;
            var known = lit.Parts.Where(p => p.Renderer).ToDictionary(p => p.Renderer);
            lit.Parts.Clear();
            foreach (var root in new Component[] { body, stick })
            {
                if (!root) continue;
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                    lit.Parts.Add(known.TryGetValue(renderer, out var part) ? part : new Part { Renderer = renderer, Materials = renderer.sharedMaterials.Length, IsText = renderer.GetComponent<TMP_Text>(), Before = renderer.lightProbeUsage, MirroredBefore = renderer.reflectionProbeUsage });
            }
        }

        private static void Tell(Part part, Vector4[] now)
        {
            var renderer = part.Renderer;
            renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;      // the room's (see LightRoom) and not the rink's
            for (int i = 0; i < part.Materials; i++)
            {
                // The game keeps a jersey's picture in the same place.
                renderer.GetPropertyBlock(block, i);
                if (part.IsText) block.SetColor(FaceColor, new Color(Shown(now[0]), Shown(now[1]), Shown(now[2])).gamma);
                else
                {
                    for (int c = 0; c < 3; c++) block.SetVector(Straight[c], now[c]);
                    foreach (int id in Curved) block.SetVector(id, Vector4.zero);
                }
                renderer.SetPropertyBlock(block, i);
            }
        }

        // Letters have no light of their own; they get what falls on a back on average.
        private static float Shown(Vector4 one) => Mathf.Clamp01(one.w + 0.3f * one.y);

        private static readonly System.Reflection.FieldInfo PictureName = AccessTools.Field(typeof(MeshRendererTexturer), "texturePropertyName");

        private static void Forget(Lit lit)
        {
            foreach (var part in lit.Parts)
            {
                var renderer = part.Renderer;
                if (!renderer) continue;
                renderer.lightProbeUsage = part.Before;
                renderer.reflectionProbeUsage = part.MirroredBefore;
                string name = "_BaseMap";
                var texturer = renderer.GetComponentInParent<MeshRendererTexturer>(true);
                if (texturer && PictureName?.GetValue(texturer) is string { Length: > 0 } given) name = given;
                for (int i = 0; i < part.Materials; i++)
                {
                    renderer.GetPropertyBlock(block, i);
                    if (block.isEmpty) continue;
                    var picture = block.GetTexture(name);
                    block.Clear();
                    if (picture) block.SetTexture(name, picture);
                    renderer.SetPropertyBlock(picture ? block : null, i);
                }
            }
            lit.Parts.Clear();
        }
    }
}

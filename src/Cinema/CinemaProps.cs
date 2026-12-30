using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WebsiteMOTD
{
    /// <summary>
    /// What isn't nailed down: things to eat and to drink, toys, and the parts of the games that move. The model has
    /// one of each in a room that nobody sees, and here copies are made of them. Walls have their light painted on, but
    /// these go anywhere, so each gets the light of the air around it, as players do (see <see cref="CinemaLight"/>).
    /// </summary>
    internal static class CinemaProps
    {
        private const int Rarely = 6;                   // what lies still is lit again in every sixth frame
        private const float Notable = 0.004f;           // a change too small to see isn't passed on
        private const float Dim = 0.2f, Used = 0.65f;   // darker than this, eyes get used to it, and how well
        private const float Through = 0.45f;            // of the light that comes from one side, what shines through

        private static readonly int[] Straight = { Shader.PropertyToID("_LooseR"), Shader.PropertyToID("_LooseG"), Shader.PropertyToID("_LooseB") };
        private static readonly int InHand = Shader.PropertyToID("_LooseHeld"), Bitten = Shader.PropertyToID("_LooseBites"), Inside = Shader.PropertyToID("_LooseInside");

        private static readonly Dictionary<string, GameObject> templates = new Dictionary<string, GameObject>();
        private static readonly List<Prop> all = new List<Prop>();
        private static readonly Vector4[] light = new Vector4[3];
        private static GameObject root;
        private static int turn;

        /// <summary>Whether there are any. The plain cinema, without its files, has none.</summary>
        public static bool Any => templates.Count > 0 && CinemaLight.IsReady;

        public static Transform Root => root ? root.transform : null;

        public static void Start()
        {
            root = new GameObject("Props");
            root.transform.SetParent(CinemaView.Root, false);
            var loose = CinemaView.Root.Find("Loose");
            if (!loose) return;
            foreach (Transform thing in loose) templates[thing.name] = thing.gameObject;
        }

        public static void Stop()
        {
            all.Clear();
            templates.Clear();
            if (root) Object.Destroy(root);
            root = null;
        }

        /// <summary>A copy of a thing, or null if the model has none of that name.</summary>
        public static Prop Make(string name, Transform under = null)
        {
            if (!root || !templates.TryGetValue(name, out var like)) return null;
            var made = Object.Instantiate(like, under ? under : root.transform);
            made.name = name;
            var prop = new Prop(made);
            all.Add(prop);
            return prop;
        }

        /// <summary>The shape and the material of a thing that is all of one piece.</summary>
        public static bool Piece(string name, out Mesh mesh, out Material material)
        {
            mesh = null;
            material = null;
            if (!templates.TryGetValue(name, out var like)) return false;
            var shape = like.GetComponentInChildren<MeshFilter>(true);
            var drawn = like.GetComponentInChildren<MeshRenderer>(true);
            if (!shape || !drawn) return false;
            mesh = shape.sharedMesh;
            material = drawn.sharedMaterial;
            return mesh && material;
        }

        public static void LateTick()
        {
            turn++;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var prop = all[i];
                if (!prop.Host) all.RemoveAt(i);
                else if (prop.Host.activeInHierarchy && (prop.IsNew || prop.Moves || (i + turn) % Rarely == 0)) prop.Shade(light);
            }
        }

        /// <summary>A thing in the cinema. Where it is, is up to whoever made it.</summary>
        internal sealed class Prop
        {
            public readonly GameObject Host;
            public readonly Transform At;
            public bool Moves = true, IsNew = true;
            /// <summary>Red, green and blue from a lamp behind it, besides the light that is there.</summary>
            public Vector3 Glow;

            private readonly MeshRenderer[] parts;
            private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            private readonly Vector4[] told = new Vector4[3];
            private CinemaPlan.Room room;
            private float mirrored = -1f;
            private bool isHeld;

            public Prop(GameObject host)
            {
                Host = host;
                At = host.transform;
                parts = host.GetComponentsInChildren<MeshRenderer>(true);
            }

            /// <summary>Of one of its own numbers, for the shader. It is passed on with the light.</summary>
            public MaterialPropertyBlock Numbers
            {
                get
                {
                    IsNew = true;
                    return block;
                }
            }

            public void Show(bool on)
            {
                if (Host && Host.activeSelf != on) Host.SetActive(on);
            }

            /// <summary>
            /// In front of one's own eyes: seen through a lens of its own, narrower than that of the camera, as things
            /// close by would be drawn out at the edge of the picture otherwise. And in front of any wall.
            /// </summary>
            public void Hold(float narrower, float nearer)
            {
                isHeld = true;
                Numbers.SetVector(InHand, new Vector4(1f, narrower, nearer, 0f));
                foreach (var part in parts)
                {
                    // The game would leave out what the camera's own lens doesn't show.
                    part.localBounds = new Bounds(Vector3.zero, Vector3.one * 20f);
                    part.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            /// <summary>Where teeth have been, up to four times: places in the thing, and how wide.</summary>
            public void Bite(Vector4[] bites, Color inside)
            {
                var numbers = Numbers;
                numbers.SetVectorArray(Bitten, bites);
                numbers.SetVector(Inside, inside.linear);
            }

            public void Remove()
            {
                if (Host) Object.Destroy(Host);
            }

            /// <summary>
            /// In front of a film there is hardly any light on what one holds. Eyes get used to that, a picture on a
            /// screen doesn't, and popcorn would look like coal.
            /// </summary>
            private static void SeeInTheDark(Vector4[] light)
            {
                float most = 0.001f;
                for (int c = 0; c < 3; c++)
                {
                    float straight = ((Vector3)light[c]).magnitude;
                    most = Mathf.Max(most, straight + light[c].w);
                    float all = light[c].w + Through * straight;
                    light[c] *= 1f - Through;
                    light[c].w = all;
                }
                if (most >= Dim) return;
                float more = Mathf.Pow(Dim / most, Used);
                for (int c = 0; c < 3; c++) light[c] *= more;
            }

            /// <summary>In other light than there is, for a photo. In this frame it gets its own back.</summary>
            public void Shine(Vector4[] light)
            {
                IsNew = true;
                for (int c = 0; c < 3; c++) block.SetVector(Straight[c], light[c]);
                block.SetVector(CinemaLight.Mirrored, Vector4.one * 0.7f);
                foreach (var part in parts) if (part) part.SetPropertyBlock(block);
            }

            /// <summary>The light where it is now.</summary>
            public void Shade(Vector4[] scratch)
            {
                var at = At.position;
                CinemaLight.LightThings(at, scratch);
                if (isHeld) SeeInTheDark(scratch);
                for (int c = 0; c < 3; c++) scratch[c].w += Glow[c];
                var here = at.Room();
                float mirrors = CinemaLight.MirrorIn(here), change = Mathf.Abs(mirrors - mirrored);
                for (int c = 0; c < 3; c++)
                {
                    var step = scratch[c] - told[c];
                    change = Mathf.Max(change, Mathf.Abs(step.x), Mathf.Abs(step.y), Mathf.Abs(step.z), Mathf.Abs(step.w));
                }
                if (!IsNew && here == room && change < Notable) return;
                if (IsNew || here != room) CinemaLight.Surround(here, block);
                IsNew = false;
                room = here;
                mirrored = mirrors;
                for (int c = 0; c < 3; c++) block.SetVector(Straight[c], told[c] = scratch[c]);
                block.SetVector(CinemaLight.Mirrored, Vector4.one * mirrors);
                foreach (var part in parts) if (part) part.SetPropertyBlock(block);
            }
        }
    }
}

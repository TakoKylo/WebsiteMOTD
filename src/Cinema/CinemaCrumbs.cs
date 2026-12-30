using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace WebsiteMOTD
{
    /// <summary>
    /// All the small stuff: popcorn in the air and on the floor, gummy pucks, crumbs, drops and ice. There can be more
    /// than a thousand, so they aren't things of their own in the scene. They are kept in one list here, and the
    /// graphics card draws all of a kind at once.
    /// </summary>
    internal static class CinemaCrumbs
    {
        public enum Kind { Kernel, Kernel2, Kernel3, Kernel4, Gummy, Chunk, Crumb, Drop, Ice }
        public const int Kernels = 4;

        private const int Most = 1700;
        private const int Kinds = 9;
        private const float LieSeconds = 95f, ShrinkSeconds = 1.2f;
        private const float Gravity = 9.81f;
        private const int LightEvery = 24;          // frames, for those that lie still

        private static readonly string[] Names = { "kernel 0", "kernel 1", "kernel 2", "kernel 3", "gummy", "chunk", "crumb", "drop", "ice" };
        // For each kind: how much the air slows it down, how much of its speed is left after a bounce, and how high its middle is when it lies, in radii
        private static readonly float[] Drag = { 0.24f, 0.24f, 0.24f, 0.24f, 0.03f, 0.05f, 0.35f, 0.02f, 0.02f };
        private static readonly float[] Bounce = { 0.28f, 0.28f, 0.28f, 0.28f, 0.34f, 0.2f, 0.15f, 0f, 0.38f };
        private static readonly float[] Lying = { 0.62f, 0.62f, 0.62f, 0.62f, 0.4f, 0.5f, 0.4f, 0f, 0.6f };

        private struct Bit
        {
            public Kind Kind;
            public Vector3 At, Speed, Spin;
            public Quaternion Turn;
            public float Size, Dies;
            public bool Rests, IsLit;
            public Vector4 Tint, R, G, B;
            public PlayerBody From;         // whom it doesn't hit
        }

        // As in Loose.hlsl
        [StructLayout(LayoutKind.Sequential)]
        private struct Drawn
        {
            public Vector3 At;
            public float Size;
            public Quaternion Turn;
            public Vector4 R, G, B, Tint;
        }

        private static readonly Bit[] bits = new Bit[Most];
        private static readonly Drawn[] drawn = new Drawn[Most];
        private static readonly int[] first = new int[Kinds + 1], next = new int[Kinds];
        private static readonly Mesh[] meshes = new Mesh[Kinds];
        private static readonly MaterialPropertyBlock[] blocks = new MaterialPropertyBlock[Kinds];
        private static readonly Vector4[] light = new Vector4[3];
        private static int count, frame;
        private static GraphicsBuffer buffer;
        private static Material material;

        private static readonly int Crumbs = Shader.PropertyToID("_Crumbs"), From = Shader.PropertyToID("_CrumbsFrom");

        public static void Start()
        {
            count = 0;
            if (!CinemaProps.Any || !CinemaProps.Piece("Crumbs", out _, out material)) return;
            for (int k = 0; k < Kinds; k++) CinemaProps.Piece(Names[k], out meshes[k], out _);
            buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Most, Marshal.SizeOf<Drawn>());
            for (int k = 0; k < Kinds; k++)
            {
                blocks[k] = new MaterialPropertyBlock();
                blocks[k].SetBuffer(Crumbs, buffer);
                blocks[k].SetVector(CinemaLight.Mirrored, Vector4.one);
            }
        }

        public static void Stop()
        {
            count = 0;
            buffer?.Dispose();
            buffer = null;
            material = null;
            for (int k = 0; k < Kinds; k++) meshes[k] = null;
            for (int i = 0; i < Most; i++) bits[i].From = null;
        }

        /// <param name="size">Its radius, more or less.</param>
        public static void Add(Kind kind, Vector3 at, Vector3 speed, float size, Color tint, PlayerBody from = null)
        {
            if (buffer == null) return;
            int i = count < Most ? count++ : Oldest();
            bits[i] = new Bit
            {
                Kind = kind, At = at, Speed = speed, Spin = Random.insideUnitSphere * 14f, Turn = Random.rotationUniform, Size = size, Dies = float.MaxValue,
                Tint = new Vector4(tint.r, tint.g, tint.b, tint.a), From = from,
            };
        }

        // The one that has lain there the longest, or if none does just any
        private static int Oldest()
        {
            int best = 0;
            for (int i = 1; i < count; i++) if (bits[i].Dies < bits[best].Dies) best = i;
            return best;
        }

        public static void LateTick()
        {
            if (buffer == null || count == 0) return;
            frame++;
            float seconds = Mathf.Min(Time.deltaTime, 0.05f), now = Time.time;
            int landed = 0;
            var where = Vector3.zero;
            for (int i = count - 1; i >= 0; i--)
            {
                ref var bit = ref bits[i];
                if (!bit.Rests && Fly(ref bit, seconds, now))
                {
                    landed++;
                    where = bit.At;
                }
                if (now >= bit.Dies || bit.At.y < -3f)
                {
                    bits[i] = bits[--count];
                    bits[count].From = null;
                    continue;
                }
                if (bit.IsLit && (i + frame) % (bit.Rests ? LightEvery : 3) != 0) continue;
                if (bit.Rests && CinemaTouch.IsKicked(bit.At, out var kick))
                {
                    bit.Rests = false;
                    bit.Speed = kick * Random.Range(0.85f, 1.2f) + Random.insideUnitSphere * 0.5f;
                    bit.Spin = Random.insideUnitSphere * 16f;
                }
                CinemaLight.LightThings(bit.At, light);
                bit.R = light[0];
                bit.G = light[1];
                bit.B = light[2];
                bit.IsLit = true;
            }
            if (landed > 0) CinemaSound.Patter(where, landed);
            Draw(now);
        }

        /// <summary>One step of its way. True when it hits something hard enough to be heard.</summary>
        private static bool Fly(ref Bit bit, float seconds, float now)
        {
            int kind = (int)bit.Kind;
            bit.Speed.y -= Gravity * seconds;
            bit.Speed /= 1f + Drag[kind] * bit.Speed.magnitude * seconds;
            var move = bit.Speed * seconds;
            bit.Turn = Quaternion.AngleAxis(bit.Spin.magnitude * Mathf.Rad2Deg * seconds, bit.Spin) * bit.Turn;
            float radius = bit.Size * 0.8f;
            if (!CinemaTouch.Find(bit.At, move, radius, bit.From, out var hit))
            {
                bit.At += move;
                return false;
            }
            bit.At = hit.At;
            if (bit.Kind == Kind.Drop)
            {
                bit.Dies = now;
                return false;
            }
            float into = -Vector3.Dot(bit.Speed, hit.Normal);
            var along = bit.Speed + hit.Normal * into;
            bit.Speed = along * (hit.IsSoft ? 0.45f : 0.7f) + hit.Normal * (into * Bounce[kind] * (hit.IsSoft ? 0.5f : 1f));
            bit.Spin = Random.insideUnitSphere * Mathf.Min(16f, bit.Speed.magnitude / radius * 0.5f);
            if (hit.Who) bit.Speed += CinemaTouch.Off(hit) * 0.4f + Random.insideUnitSphere * 0.25f;       // off their helmet
            else if (hit.Normal.y > 0.7f && bit.Speed.sqrMagnitude < 0.16f)
            {
                bit.Rests = true;
                bit.At -= hit.Normal * (radius - bit.Size * Lying[kind]);
                if (bit.Kind == Kind.Gummy) bit.Turn = Quaternion.AngleAxis(Random.value * 360f, Vector3.up);
                bit.Dies = now + LieSeconds * Random.Range(0.8f, 1.2f);
                bit.From = null;
            }
            return into > 0.7f;
        }

        private static void Draw(float now)
        {
            System.Array.Clear(first, 0, first.Length);
            for (int i = 0; i < count; i++) first[(int)bits[i].Kind + 1]++;
            for (int k = 0; k < Kinds; k++)
            {
                first[k + 1] += first[k];
                next[k] = first[k];
            }
            for (int i = 0; i < count; i++)
            {
                ref var bit = ref bits[i];
                ref var to = ref drawn[next[(int)bit.Kind]++];
                to.At = bit.At;
                to.Size = bit.Size * Mathf.Clamp01((bit.Dies - now) / ShrinkSeconds);
                to.Turn = bit.Turn;
                to.R = bit.R;
                to.G = bit.G;
                to.B = bit.B;
                to.Tint = bit.Tint;
            }
            buffer.SetData(drawn, 0, 0, count);
            for (int k = 0; k < Kinds; k++)
            {
                int many = first[k + 1] - first[k];
                if (many == 0 || !meshes[k]) continue;
                blocks[k].SetInteger(From, first[k]);
                var how = new RenderParams(material) { matProps = blocks[k], worldBounds = new Bounds(Vector3.zero, Vector3.one * 250f), shadowCastingMode = ShadowCastingMode.On, layer = 0 };
                Graphics.RenderMeshPrimitives(how, meshes[k], 0, many);
            }
        }

        // ---- what it is made of ----

        public static readonly Color White = Color.white;

        /// <summary>Popcorn, thrown or spilled: a cloud that spreads on its way.</summary>
        public static void Popcorn(Vector3 at, Vector3 speed, int many, float spread, PlayerBody from)
        {
            for (int i = 0; i < many; i++)
            {
                var aside = Random.insideUnitSphere;
                float butter = Random.Range(0.86f, 1f);
                Add((Kind)Random.Range(0, Kernels), at + aside * 0.045f, speed * Random.Range(0.72f, 1.12f) + aside * spread, Random.Range(0.0115f, 0.0165f), new Color(1f, butter, butter * butter * 0.94f), from);
            }
        }

        private static readonly Color[] Sweets = { new Color(0.75f, 0.03f, 0.04f), new Color(0.05f, 0.42f, 0.08f), new Color(0.9f, 0.32f, 0.02f), new Color(0.92f, 0.66f, 0.03f), new Color(0.02f, 0.02f, 0.025f) };

        public static void Gummies(Vector3 at, Vector3 speed, int many, float spread, PlayerBody from)
        {
            for (int i = 0; i < many; i++)
            {
                var aside = Random.insideUnitSphere;
                Add(Kind.Gummy, at + aside * 0.03f, speed * Random.Range(0.82f, 1.08f) + aside * spread, 0.0115f, Sweets[Random.Range(0, Sweets.Length)], from);
            }
        }

        public static void Crumble(Vector3 at, Vector3 speed, int many, float spread, Color tint, PlayerBody from, float size = 0.0045f)
        {
            for (int i = 0; i < many; i++)
                Add(i % 5 == 0 ? Kind.Chunk : Kind.Crumb, at + Random.insideUnitSphere * 0.02f, speed + Random.insideUnitSphere * spread, size * Random.Range(0.6f, 1.5f), tint * Random.Range(0.75f, 1.1f), from);
        }

        /// <param name="ice">Lumps of it among the drops.</param>
        public static void Splash(Vector3 at, Vector3 normal, Vector3 speed, int many, int ice, Color tint, PlayerBody from)
        {
            for (int i = 0; i < many; i++)
            {
                var way = (Random.onUnitSphere + normal * 1.1f) * Random.Range(0.6f, 2.4f) + speed * Random.Range(0.05f, 0.35f);
                Add(Kind.Drop, at + normal * 0.03f, way, Random.Range(0.004f, 0.011f), tint, from);
            }
            for (int i = 0; i < ice; i++)
                Add(Kind.Ice, at + normal * 0.03f + Random.insideUnitSphere * 0.03f, (Random.onUnitSphere + normal) * Random.Range(0.4f, 1.5f) + speed * 0.15f, Random.Range(0.009f, 0.013f), new Color(0.75f, 0.85f, 0.95f), from);
        }
    }
}

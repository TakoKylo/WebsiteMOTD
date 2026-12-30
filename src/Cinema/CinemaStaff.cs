using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace WebsiteMOTD
{
    /// <summary>
    /// Who works here: somebody behind the snack bar and somebody in the box office. They are the game's own players to
    /// look at, in the clothes of the house, but nobody plays them. Each client has its own, the server knows nothing of
    /// them, and they are where no player can get to.
    /// </summary>
    internal static class CinemaStaff
    {
        private const float BehindBar = CinemaPlan.BarFront + 1.42f, AlongBar = 3.05f;
        private const float CustomerFront = 4.2f, CustomerSide = 1.6f;      // how far from the counter one is still a customer
        private const float SeesFrom = 9f;                                  // the box office
        private static readonly Vector3 Stool = new Vector3(0.05f, CinemaPlan.Deck + 0.03f, CinemaPlan.BoxOfficeZ + 0.05f);

        internal sealed class Worker
        {
            public Transform Body, Hips, Chest, Head;
            public readonly List<Material> Materials = new List<Material>();
            public readonly List<Mesh> Meshes = new List<Mesh>();
            public readonly List<Worn> Clothes = new List<Worn>();
            public float Size = 1f, Stoop;      // and how far they bend forward, in degrees
            public float Yaw, HeadYaw, HeadPitch, ChestYaw, Lean;
            public float NodSince = -10f;
            public float Phase;

            /// <summary>For good, with all they had on.</summary>
            public void Leave()
            {
                if (Body)
                {
                    CinemaLight.Forget(Body);
                    Object.Destroy(Body.gameObject);
                }
                foreach (var worn in Clothes) worn.Prop.Remove();
                foreach (var material in Materials) if (material) Object.Destroy(material);
                foreach (var mesh in Meshes) if (mesh) Object.Destroy(mesh);
            }
        }

        internal sealed class Worn
        {
            public CinemaProps.Prop Prop;
            public Transform On;
            public Vector3 At;
            public Quaternion Turn;
        }

        private static Worker seller, teller;
        private static PlayerBody customer, guest;
        private static float along, glide, idleSince, turnedAway, greeted;
        private static bool hiring;

        public static void Start()
        {
            hiring = CinemaProps.Any;
            Hire();
        }

        private static void Hire()
        {
            // They are cut to the pattern of a player. Who has only just joined may not have seen one yet.
            var pattern = PlayerRegistry.LocalPlayer ? PlayerRegistry.LocalPlayer : PlayerRegistry.GetPlayers().FirstOrDefault(player => player);
            if (!pattern) return;
            hiring = false;
            try
            {
                seller = Make(pattern, Color(0xf4efe2), Color(0x1a1a20), 537, 1030, Color(0x9a9a9a));
                Button(seller, Color(0xc8202e));
                Wear(seller, "cap", seller.Head, new Vector3(0f, 0.322f, -0.008f), Quaternion.Euler(-5f, 0f, 4f));
                Wear(seller, "bow tie", seller.Chest, new Vector3(0f, 0.555f, Front(seller, 0f, 0.555f) + 0.02f), Quaternion.identity);
                teller = Make(pattern, Color(0x7c1424), Color(0x17141c), 539, -1, Color(0x4a2814));
                Shirt(teller, Color(0xf4efe2), Color(0xd9a640));
                Button(teller, Color(0xd9a640));
                Wear(teller, "pillbox", teller.Head, new Vector3(0.012f, 0.326f, -0.004f), Quaternion.Euler(-4f, 0f, -9f));
                Wear(teller, "bow tie", teller.Chest, new Vector3(0f, 0.555f, Front(teller, 0f, 0.555f) + 0.02f), Quaternion.identity);
                along = 0.4f;
                glide = turnedAway = greeted = 0f;
                idleSince = Time.time;
                seller.Yaw = teller.Yaw = 180f;
                teller.Phase = 2f;
                PlaceSeller(0f);
                PlaceTeller(0f);
            }
            catch (Exception e)
            {
                // Another build of the game may have other players. Nobody works here then.
                Plugin.LogError("Cinema: nobody works here today: " + e.Message);
                Stop();
            }
        }

        public static void Stop()
        {
            hiring = false;
            seller?.Leave();
            teller?.Leave();
            seller = teller = null;
            customer = guest = null;
        }

        /// <summary>Somebody got what they wanted.</summary>
        public static void Served(Vector3 at)
        {
            if (seller != null && CinemaSnacks.IsNearBar(at)) seller.NodSince = Time.time;
        }

        public static void LateTick()
        {
            if (hiring) Hire();
            if (seller == null || teller == null) return;
            float seconds = Mathf.Min(Time.deltaTime, 0.1f);
            Look();
            PlaceSeller(seconds);
            PlaceTeller(seconds);
        }

        // ---- what they do ----

        /// <summary>Whoever is closest to the counter is next. Another has to be a good deal closer to be served before.</summary>
        private static void Look()
        {
            float best = float.MaxValue, near = float.MaxValue;
            PlayerBody next = null, seen = null;
            foreach (var body in PlayerRegistry.GetPlayerBodies())
            {
                if (!body) continue;
                var at = body.transform.position;
                float before = CinemaPlan.BarFront - at.z, beside = Mathf.Max(0f, Mathf.Abs(at.x) - CinemaPlan.BarHalf);
                if (before > -CinemaPlan.BarDepth - 1.2f && before < CustomerFront && beside < CustomerSide)
                {
                    float far = before + beside + (body == customer ? -0.8f : 0f);
                    if (far < best) { best = far; next = body; }
                }
                float away = (at - Stool).magnitude + (body == guest ? -1f : 0f);
                if (away < SeesFrom && away < near) { near = away; seen = body; }
            }
            if (next && !customer) turnedAway = 0f;
            if (!next && customer) idleSince = Time.time;
            customer = next;
            if (seen && seen != guest && Time.time - greeted > 6f)
            {
                greeted = Time.time;
                teller.NodSince = Time.time + 0.5f;
            }
            guest = seen;
        }

        private static void PlaceSeller(float seconds)
        {
            float target = along;
            if (customer) target = Mathf.Clamp(customer.transform.position.x, -AlongBar, AlongBar);
            else if (seconds > 0f && Time.time - idleSince > 7f)
            {
                // Nothing to do: now and then something on the shelves wants to be put straight.
                idleSince = Time.time - Random.Range(0f, 4f);
                turnedAway = turnedAway > 0f ? 0f : Time.time;
                idleTarget = Random.Range(-1.9f, 2.3f);      // not behind the popcorn machine
            }
            if (!customer) target = turnedAway > 0f ? idleTarget : along;
            float before = along;
            if (seconds > 0f) along = Mathf.SmoothDamp(along, target, ref glide, customer ? 0.32f : 0.7f, customer ? 3.4f : 1.3f, seconds);
            float speed = seconds > 0f ? (along - before) / seconds : 0f;
            var at = new Vector3(along, CinemaPlan.Deck, BehindBar);
            var eyes = customer ? customer.transform.position + Vector3.up * 1.75f : new Vector3(along + 1.5f * Mathf.Sin(Time.time * 0.37f), CinemaPlan.Deck + 1.7f, BehindBar - 5f);
            float yaw = !customer && turnedAway > 0f ? 0f : 180f - Mathf.Clamp(speed * 9f, -24f, 24f);
            if (!customer && turnedAway > 0f) eyes = new Vector3(along + 0.8f * Mathf.Sin(Time.time * 0.8f), CinemaPlan.Deck + 1.5f + 0.4f * Mathf.Sin(Time.time * 0.5f), BehindBar + 2.4f);
            Pose(seller, at, yaw, eyes, speed, seconds);
        }

        private static float idleTarget;

        private static void PlaceTeller(float seconds)
        {
            var eyes = guest ? guest.transform.position + Vector3.up * 1.75f : new Vector3(3f * Mathf.Sin(Time.time * 0.21f), CinemaPlan.Deck + 1.6f, CinemaPlan.BoxOfficeZ - 6f);
            // The stool turns, but not all the way: the money is on the side of the street.
            float yaw = 180f;
            if (guest) yaw = 180f + Mathf.Clamp(Mathf.DeltaAngle(180f, YawTo(Stool, eyes)) * 0.75f, -100f, 100f);
            Pose(teller, Stool, yaw, eyes, 0f, seconds);
        }

        internal static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;

        /// <summary>Stands there and looks at something, with the head first and the rest after.</summary>
        internal static void Pose(Worker one, Vector3 at, float yaw, Vector3 eyes, float speed, float seconds)
        {
            float quick = seconds > 0f ? 1f - Mathf.Exp(-seconds * 9f) : 1f, slow = seconds > 0f ? 1f - Mathf.Exp(-seconds * 4.5f) : 1f;
            float t = Time.time + one.Phase, nod = Time.time - one.NodSince, bow = nod > 0f && nod < 0.75f ? Mathf.Sin(nod / 0.75f * Mathf.PI) : 0f;
            one.Yaw = Mathf.LerpAngle(one.Yaw, yaw, slow);
            float to = Mathf.DeltaAngle(one.Yaw, YawTo(at, eyes));
            one.ChestYaw = Mathf.Lerp(one.ChestYaw, Mathf.Clamp(to * 0.4f, -28f, 28f), slow);
            one.HeadYaw = Mathf.Lerp(one.HeadYaw, Mathf.Clamp(to - one.ChestYaw, -62f, 62f), quick);
            var line = eyes - (at + Vector3.up * (1.75f * one.Size));
            float down = -Mathf.Atan2(line.y, new Vector2(line.x, line.z).magnitude) * Mathf.Rad2Deg;
            one.HeadPitch = Mathf.Lerp(one.HeadPitch, Mathf.Clamp(down - one.Stoop, -30f, 34f), quick);
            one.Lean = Mathf.Lerp(one.Lean, Mathf.Clamp(speed * 4f, -9f, 9f), quick);
            one.Body.SetPositionAndRotation(at + Vector3.up * ((0.008f * Mathf.Sin(t * 1.9f) - 0.03f * bow) * one.Size), Quaternion.Euler(0f, one.Yaw, 0f));
            one.Hips.localRotation = Quaternion.Euler(0f, one.ChestYaw * -0.3f, one.Lean);
            one.Chest.localRotation = Quaternion.Euler(1.2f * Mathf.Sin(t * 1.9f + 0.6f) + 13f * bow + one.Stoop, one.ChestYaw, one.Lean + 0.8f * Mathf.Sin(t * 0.83f));
            one.Head.localRotation = Quaternion.Euler(one.HeadPitch + 10f * bow, one.HeadYaw, 1.6f * Mathf.Sin(t * 0.61f));
            foreach (var worn in one.Clothes) worn.Prop.At.SetPositionAndRotation(worn.On.TransformPoint(worn.At), worn.On.rotation * worn.Turn);
        }

        // ---- who they are ----

        internal static Color Color(int rgb) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);

        private static Transform Find(Transform under, string name) => under.GetComponentsInChildren<Transform>(true).First(part => part.name == name);

        /// <summary>One of the game's players without anything that makes them one. For what they don't have, -1.</summary>
        /// <param name="mask">With one it is a goalie.</param>
        /// <param name="light">For who has a light of their own, see <see cref="CinemaLight.Add"/>.</param>
        internal static Worker Make(Player pattern, Color jacket, Color trousers, int hair, int mustache, Color hairs, int mask = -1, int beard = -1, Action<Vector4[]> light = null)
        {
            var prefab = (PlayerBody)AccessTools.Field(typeof(Player), mask < 0 ? "playerBodyAttackerPrefab" : "playerBodyGoaliePrefab").GetValue(pattern);
            var body = Object.Instantiate(prefab.transform.Find("Player Mesh").gameObject, CinemaView.Root);
            var one = new Worker { Body = body.transform };
            body.name = "Staff";
            try
            {
                var mesh = body.GetComponent<PlayerMesh>();
                mesh.SetHeadgearID(mask, mask < 0 ? PlayerRole.Attacker : PlayerRole.Goalie);
                mesh.SetMustacheID(mustache);
                mesh.SetBeardID(beard);
                mesh.SetFlagID(-1);
                string cut = hair == 537 ? "Hair Buzz Cut" : hair == 538 ? "Hair Mohawk" : hair == 539 ? "Hair Pony Tail" : null;
                foreach (var part in body.GetComponentsInChildren<Transform>(true))
                    if (part.name.StartsWith("Leg Pad ", StringComparison.Ordinal)) part.gameObject.SetActive(false);
                    else if (part.name == cut) part.gameObject.SetActive(true);
                one.Hips = Find(body.transform, "Groin Bone");
                one.Chest = Find(body.transform, "Torso Bone");
                one.Head = Find(body.transform, "Head Bone");
                foreach (var text in body.GetComponentsInChildren<TMP_Text>(true)) text.gameObject.SetActive(false);
                foreach (var renderer in body.GetComponentsInChildren<Renderer>(true)) if (renderer.name.Contains("Collider")) renderer.enabled = false;
                // What another needs goes last
                foreach (var script in body.GetComponentsInChildren<MonoBehaviour>(true).Where(b => !(b is TMP_Text)).OrderBy(b => b is MeshRendererTexturer)) Object.DestroyImmediate(script);
                foreach (var collider in body.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
                Dye(one, "Torso", jacket);
                Dye(one, "Groin", trousers);
                Dye(one, "Hair", hairs);
                Dye(one, "Facial Hair", hairs);
                CinemaLight.Add(body.transform, light);
            }
            catch
            {
                Object.Destroy(body);
                throw;
            }
            return one;
        }

        private static readonly int Base = Shader.PropertyToID("_BaseColor"), BaseMap = Shader.PropertyToID("_BaseMap"), Factor = Shader.PropertyToID("baseColorFactor"), Smooth = Shader.PropertyToID("_Smoothness");

        internal static void Dye(Worker one, string kind, Color color, float smooth = 0.3f)
        {
            foreach (var renderer in one.Body.GetComponentsInChildren<Renderer>(true))
            {
                var all = renderer.sharedMaterials;
                bool any = false;
                for (int i = 0; i < all.Length; i++)
                {
                    if (!all[i] || !all[i].name.StartsWith(kind, StringComparison.Ordinal)) continue;
                    all[i] = Plain(one, all[i], color, smooth);
                    renderer.SetPropertyBlock(null, i);
                    any = true;
                }
                if (any) renderer.sharedMaterials = all;
            }
        }

        private static Material Plain(Worker one, Material like, Color color, float smooth)
        {
            var made = new Material(like);
            one.Materials.Add(made);
            if (made.HasProperty(Factor)) made.SetColor(Factor, color);
            if (made.HasProperty(Base)) made.SetColor(Base, color);
            if (made.HasProperty(BaseMap)) made.SetTexture(BaseMap, null);
            if (made.HasProperty(Smooth)) made.SetFloat(Smooth, smooth);
            return made;
        }

        internal static void Wear(Worker one, string what, Transform on, Vector3 at, Quaternion turn, float larger = 1f)
        {
            var prop = CinemaProps.Make(what);
            if (prop == null) return;
            prop.At.localScale = Vector3.one * (one.Size * larger);
            one.Clothes.Add(new Worn { Prop = prop, On = on, At = at, Turn = turn });
        }

        // ---- tailoring ----

        private static MeshFilter Torso(Worker one) => one.Chest.GetComponentsInChildren<MeshFilter>(true).First(part => part.name == "torso");

        /// <summary>How far to the front the chest reaches at a place, measured from its bone.</summary>
        private static float Front(Worker one, float x, float y)
        {
            var torso = Torso(one);
            var here = one.Chest.worldToLocalMatrix * torso.transform.localToWorldMatrix;
            var points = torso.sharedMesh.vertices.Select(p => here.MultiplyPoint3x4(p)).ToArray();
            var corners = torso.sharedMesh.triangles;
            float best = 0f;
            for (int k = 0; k < corners.Length; k += 3)
            {
                Vector3 a = points[corners[k]], b = points[corners[k + 1]], c = points[corners[k + 2]];
                float all = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                if (Mathf.Abs(all) < 1e-9f) continue;
                float u = ((b.y - c.y) * (x - c.x) + (c.x - b.x) * (y - c.y)) / all, w = ((c.y - a.y) * (x - c.x) + (a.x - c.x) * (y - c.y)) / all;
                if (u >= 0f && w >= 0f && u + w <= 1f) best = Mathf.Max(best, u * a.z + w * b.z + (1f - u - w) * c.z);
            }
            return best;
        }

        /// <summary>
        /// A piece of cloth on the chest: what of its surface is on the good side of all planes (x, y and z from the bone,
        /// w: distance), a little further out.
        /// </summary>
        internal static void Patch(Worker one, float off, Color color, float smooth, params Vector4[] planes)
        {
            var torso = Torso(one);
            var from = torso.sharedMesh;
            var here = one.Chest.worldToLocalMatrix * torso.transform.localToWorldMatrix;
            float size = here.MultiplyVector(Vector3.right).magnitude;
            Vector3[] points = from.vertices, normals = from.normals;
            var corners = from.triangles;
            var into = new List<Vector3>();
            var facing = new List<Vector3>();
            var order = new List<int>();
            for (int k = 0; k < corners.Length; k += 3)
            {
                var piece = new List<(Vector3 At, Vector3 Normal)>();
                for (int i = 0; i < 3; i++) piece.Add((points[corners[k + i]], normals[corners[k + i]]));
                foreach (var plane in planes)
                {
                    float Side(Vector3 p)
                    {
                        p = here.MultiplyPoint3x4(p);
                        return plane.x * p.x + plane.y * p.y + plane.z * p.z + plane.w;
                    }
                    var rest = new List<(Vector3, Vector3)>();
                    for (int i = 0; i < piece.Count; i++)
                    {
                        var a = piece[i];
                        var b = piece[(i + 1) % piece.Count];
                        float before = Side(a.At), after = Side(b.At);
                        if (before >= 0f) rest.Add(a);
                        if (before >= 0f == after >= 0f) continue;
                        float s = before / (before - after);
                        rest.Add((Vector3.Lerp(a.At, b.At, s), Vector3.Lerp(a.Normal, b.Normal, s)));
                    }
                    piece = rest;
                    if (piece.Count < 3) break;
                }
                if (piece.Count < 3) continue;
                int first = into.Count;
                foreach (var corner in piece)
                {
                    into.Add(corner.At + corner.Normal.normalized * (off / size));
                    facing.Add(corner.Normal);
                }
                for (int i = 1; i + 1 < piece.Count; i++) order.AddRange(new[] { first, first + i, first + i + 1 });
            }
            var mesh = new Mesh { name = "Cloth" };
            one.Meshes.Add(mesh);
            mesh.SetVertices(into);
            mesh.SetNormals(facing);
            mesh.SetTriangles(order, 0);
            mesh.RecalculateBounds();
            var cloth = new GameObject("Cloth");
            cloth.transform.SetParent(torso.transform, false);
            cloth.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = cloth.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { Plain(one, torso.GetComponent<MeshRenderer>().sharedMaterials[0], color, smooth) };
        }

        /// <summary>A white front between golden lapels.</summary>
        private static void Shirt(Worker one, Color shirt, Color lapels)
        {
            const float slope = 0.34f, low = 0.06f, wide = 0.44f;
            Patch(one, 0.004f, shirt, 0.25f, new Vector4(0f, 0f, 1f, -0.02f), new Vector4(-1f, slope, 0f, -slope * low), new Vector4(1f, slope, 0f, -slope * low));
            foreach (float side in new[] { -1f, 1f })
                Patch(one, 0.012f, lapels, 0.6f, new Vector4(0f, 0f, 1f, -0.02f), new Vector4(side, -slope, 0f, slope * low), new Vector4(-side, wide, 0f, -wide * 0.10f), new Vector4(0f, -1f, 0f, 0.575f));
        }

        internal static void Button(Worker one, Color color)
        {
            foreach (float y in new[] { 0.15f, 0.27f, 0.39f })
            {
                var button = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                button.name = "Button";
                Object.DestroyImmediate(button.GetComponent<Collider>());
                button.transform.SetParent(one.Chest, false);
                button.transform.localPosition = new Vector3(0f, y, Front(one, 0f, y) + 0.008f);
                button.transform.localScale = new Vector3(0.03f, 0.03f, 0.016f);
                button.GetComponent<MeshRenderer>().sharedMaterials = new[] { Plain(one, Torso(one).GetComponent<MeshRenderer>().sharedMaterials[0], color, 0.75f) };
            }
        }
    }
}

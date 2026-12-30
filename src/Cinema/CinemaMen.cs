using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using WebsiteMOTD.Arcade;
using Object = UnityEngine.Object;

namespace WebsiteMOTD
{
    /// <summary>
    /// The men on the foosball table: the game's own players, cast in plastic. Both teams are in their jerseys, the
    /// goalkeepers in mask and pads, and no two have the same beard. They have no legs, as on the ice, so the model has
    /// the peg with the foot that comes out below. All men on a rod are one mesh.
    /// </summary>
    internal static class CinemaMen
    {
        private const float Small = 1f / 12.4f, Chest = 1.24f, Deep = 0.02f;     // the rod goes through so far above where they stand
        private const float Gloss = 0.62f;

        private static readonly Transform[] men = new Transform[FoosTable.Rods];
        private static readonly List<Mesh> meshes = new List<Mesh>();
        private static readonly List<Material> materials = new List<Material>();
        private static Transform root;
        private static bool failed;

        public static void Stop()
        {
            if (root)
            {
                CinemaLight.Forget(root);
                Object.Destroy(root.gameObject);
            }
            foreach (var mesh in meshes) if (mesh) Object.Destroy(mesh);
            foreach (var material in materials) if (material) Object.Destroy(material);
            meshes.Clear();
            materials.Clear();
            root = null;
            failed = false;
        }

        /// <summary>They go where their rods are.</summary>
        public static void LateTick(CinemaProps.Prop[] rods)
        {
            if (!root && !failed) Cast();
            if (!root) return;
            for (int i = 0; i < men.Length; i++) if (men[i] && rods[i] != null) men[i].SetPositionAndRotation(rods[i].At.position, rods[i].At.rotation);
        }

        private static void Cast()
        {
            // They are cut to the pattern of a player. Who has only just joined may not have seen one yet.
            var pattern = PlayerRegistry.LocalPlayer ? PlayerRegistry.LocalPlayer : PlayerRegistry.GetPlayers().FirstOrDefault(player => player);
            if (!pattern) return;
            root = new GameObject("Foosball men").transform;
            root.SetParent(CinemaView.Root, false);
            root.position = CinemaFoosball.World(0f, 0f, 0.1f);
            try
            {
                var rods = new Mould[FoosTable.Rods];
                for (int i = 0; i < rods.Length; i++) rods[i] = new Mould();
                for (int side = 0; side < 2; side++)
                    foreach (bool keeps in new[] { false, true })
                    {
                        var body = Dress(pattern, side == 0 ? PlayerTeam.Blue : PlayerTeam.Red, keeps);
                        try
                        {
                            for (int i = 0; i < rods.Length; i++)
                                if (FoosTable.SideOf(i) == side && FoosTable.MenOn(i) == 1 == keeps)
                                    for (int man = 0; man < FoosTable.MenOn(i); man++) Pour(body, rods[i], i, man);
                        }
                        finally { Object.DestroyImmediate(body); }
                    }
                for (int i = 0; i < rods.Length; i++) men[i] = Turn(rods[i], i);
                CinemaLight.Add(root);
            }
            catch (Exception e)
            {
                // Another build of the game may have other players. Then only the pegs play.
                Plugin.LogError("Cinema: the foosball table has no men: " + e.Message);
                Stop();
                failed = true;
            }
        }

        /// <summary>All that is on one rod, sorted by what it is made of.</summary>
        private sealed class Mould
        {
            public readonly List<(Material Like, Texture Picture, List<CombineInstance> Parts)> Kinds = new List<(Material, Texture, List<CombineInstance>)>();
        }

        /// <summary>One of the game's players, standing in no scene but with everything they wear.</summary>
        private static GameObject Dress(Player pattern, PlayerTeam team, bool keeps)
        {
            var prefab = (PlayerBody)AccessTools.Field(typeof(Player), keeps ? "playerBodyGoaliePrefab" : "playerBodyAttackerPrefab").GetValue(pattern);
            var body = Object.Instantiate(prefab.transform.Find("Player Mesh").gameObject);
            body.name = "Pattern";
            body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var mesh = body.GetComponent<PlayerMesh>();
            mesh.SetJerseyID(2048, team);
            mesh.SetFlagID(-1);
            mesh.SetHeadgearID(keeps ? 527 : 512, keeps ? PlayerRole.Goalie : PlayerRole.Attacker);
            return body;
        }

        private static readonly int[] Beards = { -1, 1536, -1, 1538, 1537, -1, 1539, 1540 }, Mustaches = { 1024, -1, 1026, -1, 1025, 1030, -1, 1029, -1, 1027 };

        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), Smooth = Shader.PropertyToID("_Smoothness");

        /// <summary>One man into the mould of a rod.</summary>
        private static void Pour(GameObject body, Mould rod, int number, int man)
        {
            int face = number * 5 + man * 3;
            var mesh = body.GetComponent<PlayerMesh>();
            mesh.SetBeardID(Beards[face % Beards.Length]);
            mesh.SetMustacheID(Mustaches[face % Mustaches.Length]);
            // To the right of a rod is the other way for the two sides
            var place = Matrix4x4.TRS(new Vector3(-FoosTable.Way(FoosTable.SideOf(number)) * FoosTable.ManY(number, man), -Chest * Small, -Deep * Small), Quaternion.identity, Vector3.one * Small);
            var block = new MaterialPropertyBlock();
            foreach (var renderer in body.GetComponentsInChildren<MeshRenderer>(false))
            {
                var shape = renderer.GetComponent<MeshFilter>();
                if (!renderer.enabled || !shape || !shape.sharedMesh || renderer.name.Contains("Collider") || renderer.GetComponent<TMP_Text>()) continue;
                var all = renderer.sharedMaterials;
                for (int i = 0; i < all.Length && i < shape.sharedMesh.subMeshCount; i++)
                {
                    if (!all[i]) continue;
                    // The game keeps a jersey's picture beside its material.
                    renderer.GetPropertyBlock(block, i);
                    var picture = block.isEmpty ? null : block.GetTexture(BaseMap);
                    int kind = rod.Kinds.FindIndex(one => one.Like == all[i] && one.Picture == picture);
                    if (kind < 0)
                    {
                        kind = rod.Kinds.Count;
                        rod.Kinds.Add((all[i], picture, new List<CombineInstance>()));
                    }
                    rod.Kinds[kind].Parts.Add(new CombineInstance { mesh = shape.sharedMesh, subMeshIndex = i, transform = place * renderer.transform.localToWorldMatrix });
                }
            }
        }

        /// <summary>Out of the mould.</summary>
        private static Transform Turn(Mould rod, int number)
        {
            var kinds = new List<CombineInstance>();
            foreach (var kind in rod.Kinds)
            {
                var one = new Mesh { name = "Some of them" };
                meshes.Add(one);
                one.CombineMeshes(kind.Parts.ToArray(), true, true);
                kinds.Add(new CombineInstance { mesh = one });
            }
            var all = new Mesh { name = "Foosball men " + number };
            meshes.Add(all);
            all.CombineMeshes(kinds.ToArray(), false, false);
            var host = new GameObject("Men " + number);
            host.transform.SetParent(root, false);
            host.AddComponent<MeshFilter>().sharedMesh = all;
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = rod.Kinds.Select(kind => Plastic(kind.Like, kind.Picture)).ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return host.transform;
        }

        private static readonly Dictionary<(Material, Texture), Material> known = new Dictionary<(Material, Texture), Material>();

        private static Material Plastic(Material like, Texture picture)
        {
            if (known.TryGetValue((like, picture), out var made) && made) return made;
            made = new Material(like);
            materials.Add(made);
            if (picture && made.HasProperty(BaseMap)) made.SetTexture(BaseMap, picture);
            if (made.HasProperty(Smooth)) made.SetFloat(Smooth, Mathf.Max(Gloss, made.GetFloat(Smooth)));
            return known[(like, picture)] = made;
        }
    }
}

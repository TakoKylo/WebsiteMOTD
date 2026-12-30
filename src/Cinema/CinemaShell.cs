using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WebsiteMOTD
{
    /// <summary>
    /// The cinema's floors and walls, as colliders in place of the rink's. The server needs them to move players,
    /// and clients so that nothing they do there still finds the rink, so both build the same ones from
    /// <see cref="CinemaPlan"/>. On a player's own server the two share one.
    ///
    /// They stand beside the level and not in it, as all of the cinema does: mods like CompetitiveAdjustments make
    /// a rink larger or shift it by doing that to the level as a whole.
    /// </summary>
    internal static class CinemaShell
    {
        private static readonly HashSet<object> users = new HashSet<object>();
        private static readonly HashSet<Collider> hidden = new HashSet<Collider>();
        private static readonly List<GameObject> roots = new List<GameObject>();
        private static readonly List<Collider> found = new List<Collider>();
        private static Level level;
        private static GameObject root;

        public static bool IsUp => root;

        public static bool Use(object user, Level inPlaceOf)
        {
            if (!inPlaceOf) return false;
            users.Add(user);
            if (root) return true;
            hidden.Clear();     // of a level that is gone
            level = inPlaceOf;
            Build();
            return root;
        }

        public static void Leave(object user)
        {
            if (!users.Remove(user) || users.Count > 0) return;
            foreach (var collider in hidden) if (collider) collider.enabled = true;
            hidden.Clear();
            if (root)
            {
                // Destroy waits for the end of the frame, and the rink's own are back already.
                root.SetActive(false);
                Object.Destroy(root);
            }
            root = null;
            level = null;
        }

        /// <summary>
        /// What stands where the cinema is: the rink, and what other mods have put there. People and what they carry
        /// aren't part of it.
        /// </summary>
        public static IEnumerable<GameObject> Around(Level level)
        {
            level.gameObject.scene.GetRootGameObjects(roots);
            foreach (var one in roots)
                if (one != root && one.transform != CinemaView.Root && (one == level.gameObject || !one.TryGetComponent<NetworkObject>(out _))) yield return one;
        }

        /// <summary>Whether a part belongs to a player, or to something else that the server moves.</summary>
        public static bool IsSomebodys(Component part, Level level) => part.GetComponentInParent<NetworkObject>() is { } owner && owner.gameObject != level.gameObject;

        /// <summary>
        /// The ice lies a little above the lowest floor, and the goals stand in the way. Another mod can put up more
        /// at any time, like the higher glass of CompetitiveAdjustments, so this is done again and again.
        /// </summary>
        public static void KeepClear()
        {
            if (!root || !level) return;
            foreach (var one in Around(level))
            {
                one.GetComponentsInChildren(true, found);
                foreach (var collider in found)
                {
                    if (!collider.enabled || IsSomebodys(collider, level)) continue;
                    collider.enabled = false;
                    hidden.Add(collider);
                }
            }
        }

        private static void Build()
        {
            var ice = Find("Rink/Colliders/Bottom Collider");
            var boards = Find("Rink/Colliders/Barrier Collider");
            if (!ice || !boards)
            {
                Plugin.LogError("Cinema: the rink's floor or boards were not found");
                return;
            }

            root = new GameObject("MOTD Cinema Shell");
            SceneManager.MoveGameObjectToScene(root, level.gameObject.scene);
            KeepClear();
            var kinds = new Dictionary<CinemaPlan.Kind, GameObject>();
            foreach (var solid in CinemaPlan.Solids())
            {
                bool floor = solid.Kind == CinemaPlan.Kind.Floor;
                var like = floor ? ice : boards;
                var centre = new Vector3(solid.X, solid.Y, solid.Z);
                var size = new Vector3(solid.SizeX, solid.SizeY, solid.SizeZ);
                bool turned = solid.Yaw != 0f || solid.Pitch != 0f;
                if (turned || !kinds.TryGetValue(solid.Kind, out var host))
                {
                    host = new GameObject(turned ? solid.Name : solid.Kind.ToString()) { layer = like.gameObject.layer };
                    host.transform.SetParent(root.transform, false);
                    if (turned) host.transform.SetLocalPositionAndRotation(centre, Quaternion.Euler(solid.Pitch, solid.Yaw, 0f));
                    else kinds[solid.Kind] = host;
                }
                Collider made;
                if (solid.Round)
                {
                    var capsule = host.AddComponent<CapsuleCollider>();
                    capsule.radius = solid.SizeX / 2f;
                    // Its round ends go above and below, so that the part in between is straight.
                    capsule.height = solid.SizeY + solid.SizeX;
                    capsule.center = turned ? Vector3.zero : centre;
                    made = capsule;
                }
                else
                {
                    var box = host.AddComponent<BoxCollider>();
                    box.center = turned ? Vector3.zero : centre;
                    box.size = size;
                    made = box;
                }
                made.sharedMaterial = like.sharedMaterial;
                made.contactOffset = like.contactOffset;
            }
            Physics.SyncTransforms();
        }

        private static Collider Find(string path)
        {
            var found = level.transform.Find(path);
            return found ? found.GetComponent<Collider>() : null;
        }
    }
}

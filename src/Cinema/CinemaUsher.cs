using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace WebsiteMOTD
{
    /// <summary>
    /// The light of an usher's torch, on the seat a player is about to take: its number alone would mean little in
    /// a dark hall.
    /// </summary>
    internal static class CinemaUsher
    {
        private const float Height = 0.62f, Radius = 0.62f, Strength = 0.55f;
        private const float FadeSeconds = 0.18f;
        private const float Pulses = 3f / 255f;     // Shine.Twinkle in the builder: it breathes

        private static readonly Color Light = new Color(1f, 0.80f, 0.46f);

        private static GameObject torch;
        private static Mesh mesh;
        private static int at = -1;
        private static float lit;

        public static void Start()
        {
            var hall = CinemaView.Root.Find("Hall");
            var lamps = hall ? hall.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(part => part.sharedMaterial && part.sharedMaterial.name == "Hall-Halo") : null;
            if (!lamps) return;
            torch = new GameObject("Usher");
            torch.transform.SetParent(hall, false);
            // One card, like those around the lamps: the shader gives it its size and turns it to you.
            mesh = new Mesh { name = "MOTD Cinema Usher" };
            mesh.MarkDynamic();
            mesh.SetVertices(new Vector3[4]);
            mesh.SetNormals(new Vector3[4]);
            mesh.SetUVs(0, new[] { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f) });
            // The shader squares the colour.
            var tint = new Color(Mathf.Sqrt(Light.r), Mathf.Sqrt(Light.g), Mathf.Sqrt(Light.b), Pulses);
            mesh.SetColors(new[] { tint, tint, tint, tint });
            Shine(0f);
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            torch.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = torch.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = lamps.sharedMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            torch.SetActive(false);
        }

        public static void Stop()
        {
            if (torch) Object.Destroy(torch);
            if (mesh) Object.Destroy(mesh);
            torch = null;
            mesh = null;
            at = -1;
            lit = 0f;
        }

        /// <summary>Every frame: the seat to light up, or -1 for none.</summary>
        public static void Point(int seat)
        {
            if (!torch) return;
            // From one seat to the next it goes at once, and only on and off softly.
            if (seat >= 0 && seat != at)
            {
                at = seat;
                var place = CinemaPlan.Seats[seat];
                torch.transform.localPosition = new Vector3(place.X, place.Y + Height, place.Z);
            }
            float before = lit;
            lit = Mathf.MoveTowards(lit, seat >= 0 ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds);
            if (lit != before) Shine(lit);
            if (torch.activeSelf != lit > 0f) torch.SetActive(lit > 0f);
            if (lit <= 0f) at = -1;
        }

        private static void Shine(float share)
        {
            var size = new Vector4(Radius, 0.35f, Strength * share, 0f);
            mesh.SetUVs(2, new[] { size, size, size, size });
        }
    }
}

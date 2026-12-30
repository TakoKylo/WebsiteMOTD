using UnityEngine;
using WebsiteMOTD.Arcade;

namespace WebsiteMOTD
{
    /// <summary>
    /// The score at the foosball table, as it is on real ones: on each long rim a bar with five blue and five red
    /// beads. For a goal one is pushed over to the end of whoever has made it, so everybody has their own at the left.
    /// </summary>
    internal static class CinemaBeads
    {
        private const int Each = CinemaFoosball.Goals, All = Each * 4;
        private const float Wide = CinemaPlan.FoosBead * 2f, Middle = 0.011f, PushSeconds = 0.3f;

        private static readonly CinemaProps.Prop[] beads = new CinemaProps.Prop[All];
        private static readonly float[] from = new float[All], to = new float[All];
        private static readonly int[] score = new int[2];
        private static float since = -1f;

        public static void Start()
        {
            for (int i = 0; i < All; i++)
            {
                beads[i] = CinemaProps.Make("foos bead " + i / Each % 2);
                from[i] = to[i] = Along(i);
                if (beads[i] != null) beads[i].Moves = false;
            }
            Place(1f);
        }

        public static void Stop()
        {
            for (int i = 0; i < All; i++)
            {
                beads[i]?.Remove();
                beads[i] = null;
            }
        }

        /// <summary>Where a bead belongs along its bar. The outermost is the first to go.</summary>
        private static float Along(int i)
        {
            int side = i / Each % 2, number = i % Each;
            return -FoosTable.Way(side) * (number >= Each - score[side] ? CinemaPlan.FoosBar - Wide * (Each - number - 0.5f) : Middle + Wide * (number + 0.5f));
        }

        public static void Count(int blue, int red)
        {
            if (blue == score[0] && red == score[1]) return;
            float share = Share;
            for (int i = 0; i < All; i++) from[i] = Mathf.Lerp(from[i], to[i], share);
            score[0] = Mathf.Min(blue, Each);
            score[1] = Mathf.Min(red, Each);
            for (int i = 0; i < All; i++) to[i] = Along(i);
            since = Time.unscaledTime + 0.35f;
        }

        private static float Share => Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - since) / PushSeconds);

        public static void Tick()
        {
            if (since < 0f || Time.unscaledTime < since) return;
            float share = Share;
            Place(share);
            if (share < 1f) return;
            since = -1f;
            for (int i = 0; i < All; i++) from[i] = to[i];
            CinemaSound.Say("foos-bead", CinemaFoosball.World(0f, 0f, 0.2f), 0.35f, 1f);
        }

        private static void Place(float share)
        {
            for (int i = 0; i < All; i++)
            {
                if (beads[i] == null) continue;
                float across = (i < Each * 2 ? -1f : 1f) * (CinemaPlan.FoosHalfWide + CinemaPlan.FoosRim / 2f);
                beads[i].At.SetPositionAndRotation(CinemaFoosball.World(Mathf.Lerp(from[i], to[i], share), across, CinemaPlan.FoosBarUp), Quaternion.identity);
                beads[i].IsNew = true;
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// The doors of the entrance and of the hall. They swing open for whoever comes, away from them, and shut
    /// behind them. Nothing is in the way of players there, so every client moves its own. And the searchlights
    /// in the street, which sweep the sky.
    /// </summary>
    internal static class CinemaDoors
    {
        private const float Wide = 82f;             // degrees
        private const float OpenSeconds = 0.14f, ShutSeconds = 0.42f;      // to get most of the way
        private const float Near = 2.5f, Aside = 1.7f, StayNear = 3f, Over = 3.6f;      // over that somebody is in the lounge upstairs

        private sealed class Pair
        {
            public Transform Left, Right;           // hinged at the lower x, and at the higher
            public Vector3 Middle;
            public bool IsHall;
            public bool IsOpen;
            public float Way;                       // 1: into the building
            public float Amount, Speed;
        }

        private static readonly List<Pair> pairs = new List<Pair>();
        private static readonly List<Vector3> people = new List<Vector3>();
        private static readonly Transform[] searchlights = new Transform[2];

        /// <summary>How far the hall's doors are open, the one that is furthest, 0 to 1.</summary>
        public static float HallOpen { get; private set; }

        /// <summary>The same for the doors to the street.</summary>
        public static float EntranceOpen { get; private set; }

        public static void Start()
        {
            pairs.Clear();
            foreach (var name in new[] { "Entrance ", "Hall door " })
                for (int i = 0; ; i += 2)
                {
                    var left = Find(name + i);
                    var right = Find(name + (i + 1));
                    if (!left || !right) break;
                    pairs.Add(new Pair { Left = left, Right = right, Middle = (left.position + right.position) / 2f, IsHall = name[0] == 'H' });
                }
            for (int i = 0; i < searchlights.Length; i++) searchlights[i] = Find("Searchlight " + i);
        }

        public static void Stop()
        {
            pairs.Clear();
            HallOpen = EntranceOpen = 0f;
            searchlights[0] = searchlights[1] = null;
        }

        private static Transform Find(string name)
        {
            foreach (Transform room in CinemaView.Root)
            {
                var found = room.Find(name);
                if (found) return found;
            }
            return null;
        }

        public static void Tick()
        {
            people.Clear();
            foreach (var body in PlayerRegistry.GetPlayerBodies())
                if (body) people.Add(body.transform.position);
            // Somebody who looks around with the free camera goes through doors as well.
            var me = PlayerRegistry.LocalPlayer;
            if (me && me.SpectatorCamera && me.SpectatorCamera.IsEnabled) people.Add(CinemaLook.Eye);

            HallOpen = EntranceOpen = 0f;
            foreach (var pair in pairs)
            {
                Swing(pair);
                if (pair.IsHall) HallOpen = Mathf.Max(HallOpen, pair.Amount);
                else EntranceOpen = Mathf.Max(EntranceOpen, pair.Amount);
            }
            Sweep();
        }

        private static void Swing(Pair pair)
        {
            float reach = pair.IsOpen ? StayNear : Near;
            float nearest = float.MaxValue, from = 0f;
            foreach (var one in people)
            {
                float along = one.z - pair.Middle.z, aside = Mathf.Abs(one.x - pair.Middle.x);
                if (one.y > pair.Middle.y + Over || aside > Aside + (pair.IsOpen ? 0.3f : 0f) || Mathf.Abs(along) > reach || Mathf.Abs(along) >= nearest) continue;
                nearest = Mathf.Abs(along);
                from = along;
            }
            bool wanted = nearest < float.MaxValue;
            if (wanted && !pair.IsOpen && pair.Amount <= 0.02f)
            {
                // Which way is only chosen while they are shut: they don't swing through the frame.
                pair.Way = from < 0f ? 1f : -1f;
            }
            if (wanted != pair.IsOpen)
            {
                pair.IsOpen = wanted;
                CinemaSound.Door(pair.Middle, wanted, pair.IsHall);
            }
            float goal = wanted ? 1f : 0f;
            if (pair.Amount == goal) return;
            pair.Amount = Mathf.SmoothDamp(pair.Amount, goal, ref pair.Speed, wanted ? OpenSeconds : ShutSeconds);
            if (Mathf.Abs(pair.Amount - goal) < 0.003f)
            {
                pair.Amount = goal;
                pair.Speed = 0f;
            }
            float angle = Wide * pair.Amount * pair.Way;
            pair.Left.localRotation = Quaternion.Euler(0f, -angle, 0f);
            pair.Right.localRotation = Quaternion.Euler(0f, angle, 0f);
        }

        private static void Sweep()
        {
            float t = Time.time;
            for (int i = 0; i < searchlights.Length; i++)
            {
                if (!searchlights[i]) continue;
                float side = i == 0 ? -1f : 1f;
                searchlights[i].localRotation = Quaternion.Euler(12f + 9f * Mathf.Sin(t * 0.21f + i * 1.7f), 0f, -side * (9f + 15f * Mathf.Sin(t * 0.33f + i * 2.4f)));
            }
        }
    }
}

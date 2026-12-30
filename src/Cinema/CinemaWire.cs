using System;
using System.Globalization;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace WebsiteMOTD
{
    /// <summary>
    /// Keeps people where they are for a player whose game reads positions otherwise than the server writes them.
    ///
    /// The game sends a position as three whole numbers, and how far one of them goes depends on how large a place they
    /// have to cover. On a rink that was made larger CompetitiveAdjustments has them cover more, on the server and for
    /// every player who has that mod too. Anybody else would see all the guests closer to the middle, by as much as the
    /// rink has grown, and would walk through the walls themselves. So the server says what it writes for one and the
    /// same place, and a player whose own game writes something else makes up for it while the cinema is on.
    /// </summary>
    internal static class CinemaWire
    {
        private const string HarmonyId = "WebsiteMOTD.CinemaWire";

        /// <summary>The corner of what the numbers cover in the game as it is.</summary>
        private static readonly Vector3 Place = new Vector3(25f, 50f, 50f);

        private static Harmony harmony;
        private static Vector3 factor = Vector3.one;
        // What the server writes for that place, and what the positions here were read by. Zero while there is nothing to go by.
        private static Vector3 server, read;
        private static string told;

        /// <summary>What this machine writes for the place.</summary>
        private static Vector3 Written()
        {
            // With a number that no object has: CompetitiveAdjustments keeps books by it.
            var data = new SynchronizedObjectData(ulong.MaxValue, Place, Quaternion.identity, Vector3.zero, Vector3.zero);
            return new Vector3(data.X, data.Y, data.Z);
        }

        // ---- server ----

        /// <summary>What the players have to know, as it goes into a message.</summary>
        public static string Say()
        {
            Vector3 now;
            // Not worth the switch to the cinema.
            try { now = Written(); }
            catch (Exception e)
            {
                Plugin.LogError("Cinema: can't tell how positions are sent: " + e.Message);
                now = Vector3.zero;
            }
            return told = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", (int)now.x, (int)now.y, (int)now.z);
        }

        /// <summary>Whether it is no longer what the players were told: an admin has changed the rink.</summary>
        public static bool HasChanged()
        {
            string before = told;
            return before != Say();
        }

        // ---- client ----

        public static void Hear(string message)
        {
            var parts = message.Split(',');
            if (parts.Length != 3 || !int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y) || !int.TryParse(parts[2], out int z)) return;
            if (x <= 0 || y <= 0 || z <= 0) return;
            server = new Vector3(x, y, z);
            Check();
        }

        /// <summary>
        /// In every frame, as the other mod may get to know the size of the rink later than this one hears of the
        /// cinema, and from then on reads the numbers right by itself.
        /// </summary>
        public static void Check()
        {
            if (server == Vector3.zero) return;
            var own = Written();
            if (read == Vector3.zero) read = own;
            factor = Over(own, server);
            bool right = Same(factor, Vector3.one);
            if (right && harmony != null) Unpatch();
            else if (!right && harmony == null) Patch();
            Reread(server);
        }

        public static void Stop()
        {
            if (server == Vector3.zero) return;
            server = Vector3.zero;
            if (harmony != null)
            {
                Unpatch();
                Reread(Written());
            }
            read = Vector3.zero;
            factor = Vector3.one;
        }

        private static void Patch()
        {
            harmony = new Harmony(HarmonyId);
            var prefix = new HarmonyMethod(typeof(CinemaWire), nameof(MakeUp));
            harmony.Patch(AccessTools.Method(typeof(SynchronizedObject), nameof(SynchronizedObject.Client_BufferSynchronizedObjectData)), prefix);
            harmony.Patch(AccessTools.Method(typeof(SynchronizedObject), nameof(SynchronizedObject.Client_ApplyReliableSynchronizedObjectData)), prefix);
            Plugin.Log("Cinema: the server sends positions for a larger rink, " + factor.ToString("F3") + " times the usual one.");
        }

        private static void Unpatch()
        {
            harmony.UnpatchSelf();
            harmony = null;
        }

        private static void MakeUp(ref Vector3 position) => position.Scale(factor);

        /// <summary>
        /// Those who don't move are not sent again, so they go to where they would be if they had been read like this.
        /// Whoever nothing has been sent of yet stands where the game has put them, and that is right.
        /// </summary>
        private static void Reread(Vector3 by)
        {
            var move = Over(read, by);
            read = by;
            if (Same(move, Vector3.one)) return;
            foreach (var one in Object.FindObjectsByType<SynchronizedObject>())
            {
                if (!one.Client_HasNewerDataThan(0.0)) continue;
                one.Client_ResetInterpolation();
                one.transform.position = Vector3.Scale(one.transform.position, move);
            }
        }

        private static Vector3 Over(Vector3 a, Vector3 b) => new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);

        /// <summary>Half a step of the numbers is no difference.</summary>
        private static bool Same(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-6f;
    }
}

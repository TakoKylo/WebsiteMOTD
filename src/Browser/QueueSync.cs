using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// Keeps everybody who watches the queue at the same moment of the same video, although each of them has a page of
    /// their own. The server has a clock for the item that is on. It starts it when most have got the video as far as
    /// its first picture, and tells everybody how far on it is; page.js keeps the video there. The players tell the
    /// server how long the item goes on, when it is over, and when it can't be shown.
    ///
    ///   server to clients:  clock:id:milliseconds[:seconds]   below 0 it begins that much later. Then its length, if that is known
    ///   client to server:   loading:id   ready:id   length:id:seconds   failed:id:why   ended:id
    ///
    /// Older versions of this mod leave alone what they don't know. They start a video when they hear of it, know the
    /// clock as "tick:id:seconds", and go ahead when they are far behind. An old server has just that for us, too.
    /// A new one says in the queue's state what it is, see <see cref="Mark"/>.
    /// </summary>
    internal static class QueueSync
    {
        /// <summary>Stands at the end of the server's line in the queue's state.</summary>
        public const int Mark = 2;

        private static NetworkManager Net => NetworkManager.Singleton;
        private static double Now => Time.unscaledTimeAsDouble;

        // ---- on every player's side ----

        private static bool marked;
        private static long running;            // the item our clock is for
        private static double began;            // when it was at its beginning, by our own time
        private static long measured;
        private static double length;

        /// <summary>Whether the server has a clock to wait for. An old one hasn't.</summary>
        public static bool ServerKeepsTime => marked || Net && Net.IsServer;

        /// <summary>How far on an item is, in seconds. Below 0 it begins that much later, and 0 it is also while nobody knows.</summary>
        public static double Elapsed(long item) => item != 0 && item == running ? Now - began : 0;

        /// <summary>In how many seconds an item begins, for whoever wants to be there in time. Without end while nobody knows.</summary>
        public static double BeginsIn(long item) => item != 0 && item == running ? began - Now : double.PositiveInfinity;

        /// <summary>How long an item goes on in all, in seconds. 0 while nobody knows, and for a stream.</summary>
        public static double Length(long item) => item != 0 && item == measured ? length : 0;

        public static void Tell(string message)
        {
            if (!Net) return;
            var parts = message.Split(':');
            if (parts[0] == "length" && long.TryParse(parts[1], out long item) && Number(parts[2], out double seconds)) SetLength(item, seconds);
            if (Net.IsServer) FromClient(Net.LocalClientId, message);
            else if (Net.IsConnectedClient) Plugin.SendScreenMsg(message);
        }

        /// <summary>From the queue's state: whether the server is a new one, what is on, and how far on it is.</summary>
        public static void HearState(bool isMarked, long item, int elapsed)
        {
            marked = isMarked;
            if (item == running) return;
            // A new server says 0 for as long as its clock stands still.
            running = marked && elapsed <= 0 ? 0 : item;
            began = Now - elapsed;
        }

        /// <summary>An old server's clock. It counts whole seconds.</summary>
        public static void HearTick(long item, int elapsed)
        {
            if (ServerKeepsTime) return;
            running = item;
            began = Now - elapsed;
            ScreenPage.Clock(item, elapsed + 0.5, loose: true);
        }

        /// <summary>A message of the server's. False if it isn't for here.</summary>
        public static bool FromServer(string message)
        {
            if (!message.StartsWith("clock:")) return false;
            var parts = message.Split(':');
            if (parts.Length < 3 || !long.TryParse(parts[1], out long item) || !Number(parts[2], out double milliseconds)) return true;
            SetClock(item, milliseconds / 1000 + Way());
            if (parts.Length > 3 && Number(parts[3], out double seconds)) HearLength(item, seconds);
            return true;
        }

        /// <summary>For those whose own page hasn't found out yet, or who have none.</summary>
        private static void HearLength(long item, double seconds)
        {
            if (seconds > 0 && measured != item) SetLength(item, seconds);
        }

        private static void SetLength(long item, double seconds)
        {
            measured = item;
            length = seconds;
            Plugin.QueueHasNews();
        }

        private static void SetClock(long item, double seconds)
        {
            running = item;
            began = Now - seconds;
            ScreenPage.Clock(item, seconds, loose: false);
        }

        /// <summary>How long the server's message has been on its way.</summary>
        private static double Way()
        {
            try { return Math.Min(Net.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId) / 2000.0, 0.5); }
            catch (Exception) { return 0; }
        }

        public static void Reset()
        {
            marked = false;
            running = measured = 0;
            on = null;
        }

        // ---- on the server ----

        private const double Settle = 1.0;                  // until everybody has had the time to say that they are loading
        private const double NobodySays = 1.5;              // only old versions here, or nobody who watches
        private const double Most = 0.6, ForMost = 3.0;     // that share is ready, and the others have had this long
        private const double AnyReady = 10.0, Longest = 25.0;
        private const double Ahead = 0.3, AheadInCinema = 1.6;      // the start is told that much before; the cinema has a curtain to open
        private const double AtEnd = 0.5, Late = 8.0;       // so close to its end one is enough to say that it is over, and so long after it nobody has to
        private const double Shortest = 3.0;                // a whole queue must not rush through because something is wrong
        private const double GiveUp = 10.0;                 // after the first who can't show it

        private sealed class Showing
        {
            public long Item;
            public double Since, Earliest, Began, FirstReady, FirstFailed;
            public bool Runs;
            public readonly HashSet<ulong> Loading = new HashSet<ulong>(), Ready = new HashSet<ulong>(), Ended = new HashSet<ulong>();
            public readonly Dictionary<ulong, double> Lengths = new Dictionary<ulong, double>();
            public readonly Dictionary<ulong, string> Failed = new Dictionary<ulong, string>();

            /// <summary>What most say. One who makes things up must not end a video for all.</summary>
            public double Length => Lengths.Count == 0 ? 0 : Lengths.Values.OrderBy(l => l).ElementAt(Lengths.Count / 2);
        }
        private static Showing on;

        /// <summary>How far on the item is by the server's clock, in seconds. 0 while it stands still.</summary>
        public static double ServerElapsed => on != null && on.Runs ? Math.Max(0, Now - on.Began) : 0;

        /// <summary>The server has put an item on, or 0 for none. Its clock stands still until enough players are ready.</summary>
        public static void ServerPuts(long item)
        {
            on = item == 0 ? null : new Showing { Item = item, Since = Now, Earliest = Now + Cinema.CurtainSeconds };
            running = 0;
        }

        public static void ServerForget(ulong client)
        {
            if (on == null) return;
            on.Loading.Remove(client);
            on.Ready.Remove(client);
            on.Ended.Remove(client);
            on.Lengths.Remove(client);
            on.Failed.Remove(client);
        }

        /// <summary>A message of a player's. False if it isn't for here.</summary>
        public static bool FromClient(ulong client, string message)
        {
            var parts = message.Split(new[] { ':' }, 3);
            string word = parts[0], rest = parts.Length > 2 ? parts[2] : "";
            if (word != "loading" && word != "ready" && word != "length" && word != "failed" && word != "ended") return false;
            // Often it is about the item before: whoever says that one is over is rarely the only one.
            if (on == null || parts.Length < 2 || !long.TryParse(parts[1], out long item) || item != on.Item) return true;
            if (word == "loading" || word == "ready")
            {
                on.Loading.Add(client);
                if (word == "ready")
                {
                    if (on.Ready.Count == 0) on.FirstReady = Now;
                    on.Ready.Add(client);
                    on.Failed.Remove(client);
                }
                if (!on.Runs) { }
                else if (client == Net.LocalClientId) SetClock(on.Item, Now - on.Began);
                else Plugin.SendScreenMsgTo(client, Clock());
            }
            else if (word == "length") { if (Number(rest, out double seconds) && seconds > 0) on.Lengths[client] = seconds; }
            else if (word == "failed")
            {
                if (on.Failed.Count == 0) on.FirstFailed = Now;
                on.Failed[client] = rest.Length > 40 ? rest.Substring(0, 40) : rest;
                on.Ready.Remove(client);        // it may stop working in the middle
            }
            // So soon an old version, which doesn't say that it is loading, may still mean the item before.
            else if (on.Loading.Contains(client) || Now - on.Since > Shortest) on.Ended.Add(client);
            return true;
        }

        private static string Clock() => "clock:" + on.Item + ":" + ((Now - on.Began) * 1000).ToString("0", CultureInfo.InvariantCulture)
            + (on.Length > 0 ? ":" + on.Length.ToString("0.0", CultureInfo.InvariantCulture) : "");

        /// <summary>To everybody, at the start and now and then after it.</summary>
        public static void ServerSendClock()
        {
            if (on == null || !on.Runs) return;
            Plugin.BroadcastScreenMsg(Clock());
            SetClock(on.Item, Now - on.Began);
            HearLength(on.Item, on.Length);
        }

        private static double looked;

        /// <summary>Every frame. Starts the clock, and goes on to the next item when this one is over.</summary>
        public static void ServerTick()
        {
            // Going through everybody's answers 20 times a second is enough.
            if (on == null || Now - looked < 0.05) return;
            looked = Now;
            if (!on.Runs && IsTime())
            {
                on.Runs = true;
                // If nobody is waiting for a clock, those who watch have begun when they heard of the item.
                on.Began = on.Loading.Count == 0 ? on.Earliest : Math.Max(on.Earliest, Now + (Cinema.IsOn ? AheadInCinema : Ahead));
                if (on.Loading.Count > 0) Plugin.Log("Item " + on.Item + " starts, " + on.Ready.Count + " of " + on.Loading.Count + " ready after " + (Now - on.Since).ToString("0.0", CultureInfo.InvariantCulture) + " s.");
                ServerSendClock();
            }
            if (HasFailed(out string why)) Plugin.ServerSkip(on.Item, why);
            else if (IsOver()) Plugin.ServerSkip(on.Item, null);
        }

        private static bool IsTime()
        {
            double since = Now - on.Since;
            int loading = on.Loading.Count(c => !on.Failed.ContainsKey(c)), ready = on.Ready.Count;
            if (on.Loading.Count == 0) return since > NobodySays;
            if (since < Settle && on.Loading.Count < Net.ConnectedClientsIds.Count) return false;
            return since > Longest || ready > 0 && (ready >= loading || since > AnyReady || ready >= loading * Most && Now - on.FirstReady > ForMost);
        }

        private static bool HasFailed(out string why)
        {
            why = null;
            // It is enough that one can see it. And whoever has only just come may still say that it works.
            if (on.Failed.Count == 0 || on.Ready.Count > 0 || Now - on.Since < Shortest) return false;
            if (on.Failed.Count < on.Loading.Count && Now - on.FirstFailed < GiveUp) return false;
            why = on.Failed.Values.GroupBy(w => w).OrderByDescending(g => g.Count()).First().Key;
            return true;
        }

        /// <summary>
        /// At its end anybody may say that an item is over. Before that, or when nobody knows how long it is, half of
        /// those who watch have to: it may have stopped for one of them only. Old versions never say that they watch,
        /// and with nobody else around one of them is enough, as it was before.
        /// </summary>
        private static bool IsOver()
        {
            if (Now - on.Since < Shortest) return false;
            double left = on.Runs && on.Length > 0 ? on.Length - ServerElapsed : double.PositiveInfinity;
            if (left < -Late) return true;
            return on.Ended.Count > 0 && (left < AtEnd || on.Ended.Count * 2 >= on.Loading.Where(c => !on.Failed.ContainsKey(c)).Union(on.Ended).Count());
        }

        /// <summary>For whoever has queued something that nobody can see.</summary>
        public static string Explain(string why)
        {
            if (why.StartsWith("youtube")) return "YouTube doesn't show it to everybody: it is gone, private or has an age limit";
            if (why == "twitch") return "Twitch doesn't show it to everybody: it is gone, for subscribers or only for grown-ups";
            if (why.StartsWith("file")) return "the browser can't play that file";
            switch (why)
            {
                case "offline": return "the channel is not live";
                case "page": case "unreachable": return "there is no way to that site";
                case "silent": return "nothing began to play";
                case "crashed": return "the browser keeps crashing on it";
                default: return "it could not be shown";
            }
        }

        private static bool Number(string text, out double number) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && !double.IsNaN(number) && !double.IsInfinity(number);
    }
}

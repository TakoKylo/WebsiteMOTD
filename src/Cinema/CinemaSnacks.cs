using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Random = UnityEngine.Random;

namespace WebsiteMOTD
{
    /// <summary>Something the snack bar sells, or the claw machine gives away.</summary>
    internal sealed class Snack
    {
        public enum Way
        {
            /// <summary>Out of a tub or a bag, which is left over.</summary>
            Handfuls,
            /// <summary>Through a straw. The cup is left over.</summary>
            Sips,
            /// <summary>Until nothing is left.</summary>
            Bites,
            /// <summary>Not at all.</summary>
            Hugs,
        }

        /// <summary>As in "to buy popcorn", and as in "it", for one that isn't bought.</summary>
        public string Name;
        /// <summary>Where it stands on the counter: "sold ..." among the places in the model.</summary>
        public string Place;
        public int Price, Portions;
        public Way Eaten;
        /// <summary>What it looks like, in the model's room of loose things. The server draws lots which it is.</summary>
        public string[] Things;

        // How it flies: its middle, seen from where it is held, how big it is, how high the middle is when it lies, and whether that is on its side
        public Vector3 Middle;
        public float Radius, Height, Bounce = 0.32f;
        public bool Rolls;
        public Vector3 Face = Vector3.up;       // what of it is above or below when it lies flat

        // In front of one's own eyes: where, and turned how. Then the same at the mouth.
        public Vector3 View, ViewTurn, Mouth, MouthTurn;
        public Color Crumbs;
        public Vector4[] Bites;     // where, and how wide

        public bool IsLeftOver => Eaten == Way.Handfuls || Eaten == Way.Sips;
    }

    /// <summary>
    /// The snack bar. The server knows who has how much money and who holds what, and says so to everybody; what
    /// that looks like is up to <see cref="CinemaHands"/>. Once something has been thrown, every machine works out by
    /// itself where it goes (see <see cref="CinemaLitter"/>).
    ///
    ///   client to server:   buy|what    bite    fling|all of it (1 or 0)|from x|y|z|speed x|y|z    take|a toy's number
    ///   server to clients:  purse|dollars (yours)       hold|player|what|which kind|how much is left (what is -1: nothing)
    ///                       bite|player|how much is left
    ///                       fling|player|what|kind|how much|all of it|toy's number|lots|x|y|z|speed x|y|z
    ///                       lies|toy's number|kind|x|y|z|turned      gone|toy's number
    /// </summary>
    internal static class CinemaSnacks
    {
        public const int Allowance = 20, DollarSeconds = 30, Richest = 99;
        public const float ShoutAt = 3.4f;      // metres from the counter
        private const float BiteSeconds = 0.4f, ThrowSeconds = 0.35f, BuySeconds = 0.4f;
        public const float Hardest = 11f;       // metres a second
        private const int MostToys = 24;

        public const int Toy = 8;

        // The menu over the counter has the same prices, see tools\cinema.
        public static readonly Snack[] All =
        {
            new Snack
            {
                Name = "popcorn", Place = "popcorn", Price = 6, Portions = 8, Eaten = Snack.Way.Handfuls, Things = new[] { "tub" }, Middle = new Vector3(0f, 0.085f, 0f), Radius = 0.08f, Height = 0.08f, Rolls = true,
                View = new Vector3(0.25f, -0.345f, 0.56f), ViewTurn = new Vector3(-10f, 0f, -4f), Mouth = new Vector3(0.10f, -0.27f, 0.42f), MouthTurn = new Vector3(-24f, 0f, 6f), Crumbs = new Color(0.9f, 0.8f, 0.55f),
            },
            new Snack
            {
                Name = "a Faceoff Fizz", Place = "fizz", Price = 4, Portions = 6, Eaten = Snack.Way.Sips, Things = new[] { "fizz" }, Middle = new Vector3(0f, 0.08f, 0f), Radius = 0.05f, Height = 0.045f, Rolls = true,
                View = new Vector3(0.23f, -0.31f, 0.50f), ViewTurn = new Vector3(-6f, 0f, -5f), Mouth = new Vector3(0.012f, -0.268f, 0.23f), MouthTurn = new Vector3(-26f, 0f, 3f), Crumbs = new Color(0.10f, 0.035f, 0.012f),
            },
            new Snack
            {
                Name = "a slushy", Place = "slushy", Price = 5, Portions = 6, Eaten = Snack.Way.Sips, Things = new[] { "slush red", "slush blue" }, Middle = new Vector3(0f, 0.075f, 0f), Radius = 0.05f, Height = 0.045f, Rolls = true,
                View = new Vector3(0.23f, -0.30f, 0.50f), ViewTurn = new Vector3(-6f, 0f, -5f), Mouth = new Vector3(0.012f, -0.262f, 0.23f), MouthTurn = new Vector3(-26f, 0f, 3f), Crumbs = new Color(0.7f, 0.02f, 0.05f),
            },
            new Snack
            {
                Name = "a hot dog", Place = "hot dog", Price = 6, Portions = 4, Eaten = Snack.Way.Bites, Things = new[] { "dog" }, Middle = new Vector3(0f, 0.022f, 0f), Radius = 0.028f, Height = 0.024f,
                View = new Vector3(0.20f, -0.185f, 0.46f), ViewTurn = new Vector3(-14f, 62f, 10f), Mouth = new Vector3(0.03f, -0.13f, 0.25f), MouthTurn = new Vector3(-6f, 84f, 4f), Crumbs = new Color(0.62f, 0.36f, 0.14f),
                Bites = Along(0.081f, 0.0325f),
            },
            new Snack
            {
                Name = "a doughnut", Place = "doughnut", Price = 3, Portions = 4, Eaten = Snack.Way.Bites, Things = new[] { "doughnut 0", "doughnut 1", "doughnut 2" }, Radius = 0.03f, Height = 0.019f,
                View = new Vector3(0.185f, -0.155f, 0.45f), ViewTurn = new Vector3(-58f, 0f, -14f), Mouth = new Vector3(0.02f, -0.125f, 0.24f), MouthTurn = new Vector3(-24f, 0f, -4f), Crumbs = new Color(0.72f, 0.45f, 0.18f),
                Bites = Round(0.036f, 0.0375f),
            },
            new Snack
            {
                Name = "a pretzel", Place = "pretzel", Price = 5, Portions = 4, Eaten = Snack.Way.Bites, Things = new[] { "pretzel" }, Radius = 0.03f, Height = 0.012f,
                View = new Vector3(0.195f, -0.165f, 0.47f), ViewTurn = new Vector3(-62f, 0f, -12f), Mouth = new Vector3(0.02f, -0.13f, 0.26f), MouthTurn = new Vector3(-26f, 0f, -4f), Crumbs = new Color(0.45f, 0.20f, 0.06f),
                Bites = Round(0.05f, 0.062f),
            },
            new Snack
            {
                Name = "Gummy Pucks", Place = "gummies", Price = 3, Portions = 8, Eaten = Snack.Way.Handfuls, Things = new[] { "pouch" }, Middle = new Vector3(0f, 0.08f, 0f), Radius = 0.045f, Height = 0.018f, Face = Vector3.forward,
                View = new Vector3(0.215f, -0.30f, 0.52f), ViewTurn = new Vector3(-12f, 180f, 5f), Mouth = new Vector3(0.09f, -0.245f, 0.38f), MouthTurn = new Vector3(18f, 180f, -8f), Crumbs = Color.white,
            },
            new Snack
            {
                Name = "a Crossbar", Place = "crossbar", Price = 4, Portions = 4, Eaten = Snack.Way.Bites, Things = new[] { "chocolate" }, Radius = 0.025f, Height = 0.008f,
                // Its open end is up, and that is where one begins.
                View = new Vector3(0.195f, -0.185f, 0.44f), ViewTurn = new Vector3(-23f, 79f, -73f), Mouth = new Vector3(0.05f, -0.15f, 0.26f), MouthTurn = new Vector3(1f, -68f, -25f), Crumbs = new Color(0.12f, 0.045f, 0.02f),
                Bites = Along(-0.079f, 0.034f),
            },
            new Snack
            {
                Name = "it", Eaten = Snack.Way.Hugs, Things = new[] { "toy 0", "toy 1", "toy 2", "toy 3", "toy 4" }, Middle = new Vector3(0f, 0.09f, 0f), Radius = 0.075f, Height = 0.075f, Bounce = 0.42f,
                View = new Vector3(0.215f, -0.265f, 0.52f), ViewTurn = new Vector3(-6f, 200f, 0f), Mouth = new Vector3(0.10f, -0.23f, 0.36f), MouthTurn = new Vector3(-6f, 190f, 0f), Crumbs = Color.white,
            },
        };

        /// <summary>Four bites from one end to the other, along x.</summary>
        private static Vector4[] Along(float half, float wide) => new[] { new Vector4(half * 0.75f, 0.018f, 0f, wide), new Vector4(half * 0.25f, 0.018f, 0f, wide), new Vector4(half * -0.25f, 0.018f, 0f, wide), new Vector4(half * -0.75f, 0.018f, 0f, wide) };

        /// <summary>Four bites around the middle.</summary>
        private static Vector4[] Round(float off, float wide) => new[] { new Vector4(off, 0f, off, wide * 1.2f), new Vector4(-off, 0f, off, wide * 1.2f), new Vector4(off, 0f, -off, wide * 1.2f), new Vector4(-off, 0f, -off, wide * 1.2f) };

        // ---- numbers in a message: whole millimetres ----

        public static string Write(Vector3 v) => FormattableString.Invariant($"{v.x * 1000f:0}|{v.y * 1000f:0}|{v.z * 1000f:0}");

        public static bool Read(string[] parts, int from, out Vector3 v)
        {
            v = default;
            if (parts.Length < from + 3) return false;
            for (int i = 0; i < 3; i++)
            {
                if (!int.TryParse(parts[from + i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int one) || Math.Abs((long)one) > 200000) return false;
                v[i] = one / 1000f;
            }
            return true;
        }

        // ---- server ----

        /// <summary>What somebody has on them. It lasts while they are on the server and the cinema is on.</summary>
        private sealed class Pocket
        {
            public int Money = Allowance;
            public float Since;             // when the last dollar came
            public int What = -1, Kind, Left;
            public float NextBite, NextThrow, NextBuy;
        }

        private sealed class LyingToy
        {
            public int Kind;
            public bool Rests;
            public Vector3 At;
            public float Yaw;
        }

        private static readonly Dictionary<ulong, Pocket> pockets = new Dictionary<ulong, Pocket>();
        private static readonly SortedDictionary<int, LyingToy> toys = new SortedDictionary<int, LyingToy>();
        private static int lastToy;

        public static void ServerStop()
        {
            pockets.Clear();
            toys.Clear();
        }

        public static void ServerForget(Player player)
        {
            if (player) pockets.Remove(player.NetworkObjectId);
        }

        private static Pocket Of(Player player)
        {
            if (!pockets.TryGetValue(player.NetworkObjectId, out var pocket)) pockets[player.NetworkObjectId] = pocket = new Pocket { Since = Time.time };
            // Everybody finds a dollar now and then, until they have what they came with.
            int found = (int)((Time.time - pocket.Since) / DollarSeconds);
            if (found <= 0) return pocket;
            pocket.Since += found * DollarSeconds;
            if (pocket.Money < Allowance) pocket.Money = Math.Min(Allowance, pocket.Money + found);
            return pocket;
        }

        /// <summary>To somebody who has just come in: what everybody holds, and the toys that lie around.</summary>
        public static void ServerGreet(ulong client)
        {
            foreach (var one in pockets) if (one.Value.What >= 0) Cinema.ServerTell(client, Holds(one.Key, one.Value));
            foreach (var one in toys) if (one.Value.Rests) Cinema.ServerTell(client, Lies(one.Key, one.Value));
            var player = PlayerRegistry.GetPlayerByClientId(client);
            if (player) TellMoney(player, Of(player));
        }

        private static string Holds(ulong player, Pocket pocket) => "hold|" + player + "|" + pocket.What + "|" + pocket.Kind + "|" + pocket.Left;

        private static string Lies(int number, LyingToy toy) => "lies|" + number + "|" + toy.Kind + "|" + Write(toy.At) + "|" + (int)toy.Yaw;

        /// <summary>How much, and how many tenths of a second the next dollar has been on its way.</summary>
        private static void TellMoney(Player player, Pocket pocket)
        {
            if (!player.IsBot) Cinema.ServerTell(player, "purse|" + pocket.Money + "|" + (int)((Time.time - pocket.Since) * 10f));
        }

        /// <summary>Something a player wants. False if this isn't about snacks.</summary>
        public static bool FromClient(Player player, string[] parts)
        {
            switch (parts[0])
            {
                case "buy" when parts.Length > 1 && int.TryParse(parts[1], out int what):
                    ServerBuy(player, what);
                    return true;
                case "bite":
                    ServerBite(player);
                    return true;
                case "fling" when Read(parts, 2, out var from) && Read(parts, 5, out var speed):
                    ServerFling(player, parts[1] == "1", from, speed);
                    return true;
                case "take" when parts.Length > 1 && int.TryParse(parts[1], out int number):
                    ServerTake(player, number);
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsNearBar(Vector3 at) => Mathf.Abs(at.x) < CinemaPlan.BarHalf + ShoutAt && at.z > CinemaPlan.BarFront - ShoutAt && at.z < CinemaPlan.LobbyTo;

        /// <summary>For a bot, who can't ask. True when it has got it.</summary>
        public static bool ServerServe(Player bot, int what)
        {
            ServerBuy(bot, what);
            return ServerHolds(bot, out int has, out _) && has == what;
        }

        private static void ServerBuy(Player player, int what)
        {
            if (what < 0 || what >= Toy || !player.PlayerBody || !IsNearBar(player.PlayerBody.transform.position)) return;
            var pocket = Of(player);
            if (Time.time < pocket.NextBuy) return;
            pocket.NextBuy = Time.time + BuySeconds;
            var snack = All[what];
            // What is empty goes into the bin behind the counter.
            if (pocket.What >= 0 && pocket.Left > 0 || pocket.What == Toy || pocket.Money < snack.Price)
            {
                TellMoney(player, pocket);
                return;
            }
            pocket.Money -= snack.Price;
            TellMoney(player, pocket);
            ServerGive(player, what, Random.Range(0, snack.Things.Length));
        }

        /// <summary>Into their hands. What they held before is gone.</summary>
        public static void ServerGive(Player player, int what, int kind)
        {
            var pocket = Of(player);
            pocket.What = what;
            pocket.Kind = kind;
            pocket.Left = All[what].Portions;
            pocket.NextBite = pocket.NextThrow = Time.time + 0.2f;
            Cinema.ServerTell(Holds(player.NetworkObjectId, pocket));
        }

        /// <summary>A prize of the claw machine: into their hands if there is room, and otherwise to their feet.</summary>
        public static void ServerPrize(Player player, int kind, Vector3 from, Vector3 speed)
        {
            var pocket = Of(player);
            if (pocket.What < 0) ServerGive(player, Toy, kind);
            else ServerThrowToy(0ul, kind, from, speed);      // nobody has thrown it
        }

        public static void ServerPay(Player player, int dollars)
        {
            var pocket = Of(player);
            pocket.Money = Math.Min(Richest, pocket.Money + dollars);
            TellMoney(player, pocket);
        }

        public static bool ServerHolds(Player player, out int what, out int left)
        {
            what = -1;
            left = 0;
            if (!pockets.TryGetValue(player.NetworkObjectId, out var pocket)) return false;
            what = pocket.What;
            left = pocket.Left;
            return what >= 0;
        }

        public static void ServerBite(Player player)
        {
            var pocket = Of(player);
            if (pocket.What < 0 || pocket.What != Toy && pocket.Left <= 0 || Time.time < pocket.NextBite) return;
            pocket.NextBite = Time.time + BiteSeconds;
            if (pocket.What != Toy) pocket.Left--;
            Cinema.ServerTell("bite|" + player.NetworkObjectId + "|" + pocket.Left);
            // Nothing is left of what doesn't come in a cup. Everybody sees that by themselves.
            if (pocket.Left <= 0 && All[pocket.What].Eaten == Snack.Way.Bites) pocket.What = -1;
        }

        public static void ServerFling(Player player, bool all, Vector3 from, Vector3 speed)
        {
            var pocket = Of(player);
            var body = player.PlayerBody;
            if (pocket.What < 0 || !body || Time.time < pocket.NextThrow) return;
            // A client can say what it likes.
            var eye = body.transform.position + Vector3.up * 1.6f;
            if ((from - eye).sqrMagnitude > 9f) from = eye;
            speed = Vector3.ClampMagnitude(speed, Hardest + 5f);
            var snack = All[pocket.What];
            all |= snack.Eaten != Snack.Way.Handfuls || pocket.Left <= 0;
            int much = all ? pocket.Left : 1, what = pocket.What, kind = pocket.Kind;
            pocket.NextThrow = Time.time + ThrowSeconds;
            pocket.Left -= much;
            if (all) pocket.What = -1;
            if (what == Toy) ServerThrowToy(player.NetworkObjectId, kind, from, speed);
            else Cinema.ServerTell(Flies(player.NetworkObjectId, what, kind, much, all, 0, from, speed));
        }

        private static string Flies(ulong player, int what, int kind, int much, bool all, int toy, Vector3 from, Vector3 speed) =>
            "fling|" + player + "|" + what + "|" + kind + "|" + much + "|" + (all ? 1 : 0) + "|" + toy + "|" + Random.Range(0, 100000) + "|" + Write(from) + "|" + Write(speed);

        private static void ServerThrowToy(ulong player, int kind, Vector3 from, Vector3 speed)
        {
            int number = ++lastToy;
            toys[number] = new LyingToy { Kind = kind, At = from };
            string message = Flies(player, Toy, kind, 0, true, number, from, speed);
            Cinema.ServerTell(message);
            // Without a screen nobody else here would work out where it goes.
            if (Plugin.IsHeadless()) CinemaLitter.Flung(message.Split('|'));
            if (toys.Count <= MostToys) return;
            foreach (int oldest in toys.Keys)
            {
                ServerTakeAway(oldest);
                break;
            }
        }

        private static void ServerTakeAway(int number)
        {
            toys.Remove(number);
            CinemaLitter.Take(number);
            Cinema.ServerTell("gone|" + number);
        }

        /// <summary>A toy has come to rest on the server. That is where it is for everybody.</summary>
        public static void ServerRests(int number, Vector3 at, float yaw)
        {
            if (!toys.TryGetValue(number, out var toy) || toy.Rests) return;
            toy.Rests = true;
            toy.At = at;
            toy.Yaw = yaw;
            Cinema.ServerTell(Lies(number, toy));
        }

        /// <summary>It has been kicked, and comes to rest once more.</summary>
        public static void ServerStirs(int number)
        {
            if (toys.TryGetValue(number, out var toy)) toy.Rests = false;
        }

        private static void ServerTake(Player player, int number)
        {
            if (!player.PlayerBody || !toys.TryGetValue(number, out var toy) || !toy.Rests) return;
            if ((player.PlayerBody.transform.position - toy.At).sqrMagnitude > 12f) return;
            var pocket = Of(player);
            if (pocket.What >= 0 && (pocket.Left > 0 || pocket.What == Toy)) return;
            int kind = toy.Kind;
            ServerTakeAway(number);
            ServerGive(player, Toy, kind);
        }
    }
}

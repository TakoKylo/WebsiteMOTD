using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using WebsiteMOTD.Arcade;
using Keys = WebsiteMOTD.Arcade.Keys;

namespace WebsiteMOTD
{
    /// <summary>
    /// The games in the lobby: eight cabinets, the claw machine, the two ends of the air hockey table, the four places
    /// at the foosball table, and the two seats in the photo booth. Whoever takes one is put in front of it by the server
    /// and stays there until they leave it. In this class is who is where. What they see is in <see cref="CinemaArcade"/>,
    /// <see cref="CinemaClaw"/>, <see cref="CinemaHockey"/>, <see cref="CinemaFoosball"/> and <see cref="CinemaBooth"/>.
    /// And there is the fortune teller, whom one only asks something: <see cref="CinemaTeller"/>.
    ///
    ///   client to server:   play|place   leave   keys|place|from which step|the keys since (see <see cref="Runs"/>)
    ///   server to clients:  play|place|player|number it begins with (player 0: nobody)
    ///                       keys|place|from which step|the keys since
    ///                       best|game|score|name|score|name...   won|dollars|rank
    ///
    /// The cabinets and the claw do the same everywhere when they get the same keys, see <see cref="Machine"/>. The
    /// server keeps all keys of a game, so somebody who comes later gets to see it as it stands.
    /// </summary>
    internal static class CinemaPlay
    {
        // What is new comes last: a player with an older version doesn't know of it, and to them the others keep their numbers.
        public const int Claw = CinemaPlan.Cabinets, South = Claw + 1, North = Claw + 2, Foosball = North + 1, Booth = Foosball + 4, Places = Booth + CinemaBooth.Seats;
        /// <summary>So many there were before the lobby had anything to do on its left.</summary>
        private const int OnTheRight = North + 1;

        private static bool IsHockey(int place) => place == South || place == North;
        public static bool IsFoosball(int place) => place >= Foosball && place < Foosball + 4;
        public static bool IsBooth(int place) => place >= Booth && place < Places;

        private const float Reach = 1.35f, ServerReach = 4f, Facing = 62f;      // metres from where one stands at it, and degrees
        private const float SendSeconds = 0.1f, TellSeconds = 0.15f, AskSeconds = 0.3f;
        private const float SettleSeconds = 0.3f;       // the key that got them here isn't meant to take them away again
        private const float HintSeconds = 9f, WonSeconds = 6f;

        /// <summary>Which of the three games stands in a cabinet.</summary>
        public static int KindOf(int place) => place % CinemaScores.Kinds.Length;

        private static readonly string[] Names = { "MARTIAN ICING", "GLACIER RACER", "SLAP-O-RAMA" };

        public static Vector3 StandAt(int place)
        {
            if (place < Claw) return new Vector3(CinemaPlan.LobbyHalf - 1.66f, CinemaPlan.Deck, CinemaPlan.CabinetZ(place));
            if (place == Claw) return new Vector3(CinemaPlan.ClawFront - 0.55f, CinemaPlan.Deck, (CinemaPlan.ClawFrom + CinemaPlan.ClawTo) / 2f);
            if (IsFoosball(place)) return CinemaFoosball.StandAt(place - Foosball);
            if (IsBooth(place)) return CinemaBooth.SeatAt(place - Booth);
            return new Vector3(CinemaPlan.HockeyX, CinemaPlan.Deck, CinemaPlan.HockeyZ + (place == South ? -1f : 1f) * (CinemaPlan.HockeyHalfZ + 0.52f));
        }

        public static float YawAt(int place) => place <= Claw ? 90f : IsFoosball(place) ? CinemaFoosball.YawAt(place - Foosball) : place == South || IsBooth(place) ? 0f : 180f;

        // From where one gets to it: there already, but for the booth, which has a way in.
        private static Vector3 ComeFrom(int place) => IsBooth(place) ? CinemaBooth.Entry : StandAt(place);
        private static float ComeYaw(int place) => IsBooth(place) ? CinemaBooth.EntryYaw : YawAt(place);

        private static Machine Make(int place, int seed)
        {
            if (place == Claw) return new ClawMachine(seed);
            if (place > Claw) return null;
            return MakeGame(KindOf(place), seed);
        }

        public static Game MakeGame(int kind, int seed) => kind == 0 ? new MartianIcing(seed) : kind == 1 ? new GlacierRacer(seed) : (Game)new SlapORama(seed);

        // ---- server ----

        private sealed class Session
        {
            public Player Player;
            public ulong Id;
            public int Seed;
            public Machine Machine;             // null at the tables
            public readonly Runs Past = new Runs();
            public float Since;
            public int Finished, Wins;
        }

        private static readonly Session[] sessions = new Session[Places];
        private static readonly Dictionary<ulong, int[]> told = new Dictionary<ulong, int[]>();         // how many steps of each game everybody has had
        private static readonly Dictionary<ulong, float> nextAsk = new Dictionary<ulong, float>();
        private static readonly List<Run> fresh = new List<Run>();
        private static readonly System.Random seeds = new System.Random();
        private static float nextTell;

        public static void ServerStop()
        {
            Array.Clear(sessions, 0, sessions.Length);
            told.Clear();
            nextAsk.Clear();
            CinemaHockey.ServerStop();
            CinemaFoosball.ServerStop();
            CinemaBooth.ServerStop();
            CinemaTeller.ServerStop();
        }

        /// <summary>To somebody who has just come: who plays, and the best scores.</summary>
        public static void ServerGreet(ulong client)
        {
            told[client] = new int[Places];
            for (int place = 0; place < Places; place++) if (sessions[place] != null) Cinema.ServerTell(client, Says(place));
            for (int kind = 0; kind < CinemaScores.Kinds.Length; kind++) Cinema.ServerTell(client, Best(kind));
            CinemaHockey.ServerGreet(client);
            CinemaFoosball.ServerGreet(client);
            CinemaBooth.ServerGreet(client);
        }

        public static void ServerForget(ulong client) => told.Remove(client);

        private static string Says(int place) => "play|" + place + "|" + (sessions[place]?.Id ?? 0ul) + "|" + (sessions[place]?.Seed ?? 0);

        private static string Best(int kind)
        {
            var text = new StringBuilder("best|" + kind);
            foreach (var one in CinemaScores.Of(kind)) text.Append('|').Append(one.Score).Append('|').Append(one.Name);
            return text.ToString();
        }

        public static void FromClient(Player player, string[] parts)
        {
            int Number(int i) => i < parts.Length && int.TryParse(parts[i], out int value) ? value : -1;
            switch (parts[0])
            {
                case "play":
                    ServerTake(player, Number(1));
                    break;
                case "leave":
                    ServerLeave(player);
                    break;
                case "keys" when parts.Length > 3:
                    ServerKeys(player, Number(1), Number(2), parts[3]);
                    break;
                case "goal":
                    CinemaHockey.ServerGoal(player, Number(1), Number(2));
                    break;
                case "foosgoal":
                    CinemaFoosball.ServerGoal(player, Number(1), Number(2));
                    break;
                case "booth":
                    CinemaBooth.FromClient(player, parts);
                    break;
                case "fortune":
                    CinemaTeller.FromClient(player);
                    break;
            }
        }

        /// <summary>Where a player stands, or -1.</summary>
        public static int ServerPlaceOf(Player player) => Array.FindIndex(sessions, one => one != null && one.Player == player);

        /// <summary>Who stands there, or null.</summary>
        public static Player ServerPlayerAt(int place) => sessions[place]?.Player;

        private static void ServerTake(Player player, int place)
        {
            if (place < 0 || place >= Places || sessions[place] != null || ServerPlaceOf(player) >= 0) return;
            if (nextAsk.TryGetValue(player.NetworkObjectId, out float next) && Time.unscaledTime < next) return;
            nextAsk[player.NetworkObjectId] = Time.unscaledTime + AskSeconds;
            var body = player.PlayerBody;
            if (!body || (body.transform.position - StandAt(place)).sqrMagnitude > ServerReach * ServerReach) return;
            if (!CinemaGameMode.Running.StandAt(player, StandAt(place), YawAt(place))) return;
            int seed = seeds.Next(1, int.MaxValue);
            sessions[place] = new Session { Player = player, Id = player.NetworkObjectId, Seed = seed, Machine = Make(place, seed), Since = Time.unscaledTime };
            foreach (var one in told.Values) one[place] = 0;
            Cinema.ServerTell(Says(place));
            ServerChanged(place, true);
        }

        private static void ServerChanged(int place, bool came)
        {
            if (IsHockey(place)) CinemaHockey.ServerMatch();
            else if (IsFoosball(place)) CinemaFoosball.ServerChanged(place, came);
            else if (IsBooth(place)) CinemaBooth.ServerChanged(place - Booth);
        }

        private static void ServerLeave(Player player)
        {
            int place = ServerPlaceOf(player);
            if (ServerEnd(player)) CinemaGameMode.Running.StepBack(player, IsBooth(place) ? CinemaBooth.Outside(place - Booth) : null);
        }

        /// <summary>The game is over for them, one way or the other. False if there was none.</summary>
        public static bool ServerEnd(Player player)
        {
            int place = ServerPlaceOf(player);
            if (place < 0) return false;
            if (sessions[place].Machine is ClawMachine claw && player && player.PlayerBody)
            {
                // What the claw has got hold of is theirs, also when they don't wait for it.
                for (int i = 0; i < 1500 && claw.IsBusy; i++) claw.Step(Keys.None);
                ServerPrizes(player, sessions[place]);
            }
            sessions[place] = null;
            Cinema.ServerTell(Says(place));
            ServerChanged(place, false);
            return true;
        }

        private static void ServerKeys(Player player, int place, int from, string text)
        {
            var session = place >= 0 && place < Places ? sessions[place] : null;
            if (session?.Machine == null || session.Player != player || from != session.Past.Steps) return;
            // Nobody has more than sixty steps a second.
            int allowed = (int)((Time.unscaledTime - session.Since) * Machine.StepsASecond * 1.08f) + 5 * Machine.StepsASecond - from;
            fresh.Clear();
            if (!session.Past.Read(text, 0, allowed, fresh)) return;
            foreach (var run in fresh) for (int i = 0; i < run.Count; i++) session.Machine.Step(run.Keys);
            session.Machine.Heard.Clear();
            if (session.Machine is Game game && game.Finished > session.Finished)
            {
                session.Finished = game.Finished;
                ServerScored(player, KindOf(place), game.Score);
            }
            else ServerPrizes(player, session);
        }

        private static void ServerPrizes(Player player, Session session)
        {
            if (!(session.Machine is ClawMachine claw) || claw.Wins <= session.Wins) return;
            session.Wins = claw.Wins;
            // Not all on one heap
            var speed = new Vector3(UnityEngine.Random.Range(-1.8f, -0.9f), UnityEngine.Random.Range(1.2f, 1.7f), UnityEngine.Random.Range(-0.9f, 0.7f));
            CinemaSnacks.ServerPrize(player, claw.Won, CinemaClaw.Chute, speed);
            Cinema.ServerTell(player, "won|0|0");
        }

        private static readonly int[] Good = { 700, 4000, 5000 };       // for a dollar

        private static void ServerScored(Player player, int kind, int score)
        {
            int rank = CinemaScores.Enter(kind, player.Username, score);
            if (rank > 0) Cinema.ServerTell(Best(kind));
            int dollars = (score >= Good[kind] * 4 ? 3 : score >= Good[kind] * 2 ? 2 : score >= Good[kind] ? 1 : 0) + (rank == 1 ? 3 : rank > 0 ? 1 : 0);
            ServerReward(player, dollars, rank);
        }

        public static void ServerReward(Player player, int dollars, int rank)
        {
            if (dollars > 0) CinemaSnacks.ServerPay(player, dollars);
            if (dollars > 0 || rank > 0) Cinema.ServerTell(player, "won|" + dollars + "|" + rank);
        }

        /// <summary>In every step of the physics: everybody in the lobby gets the keys they haven't had yet.</summary>
        public static void ServerTick()
        {
            CinemaHockey.ServerTick();
            CinemaFoosball.ServerTick();
            CinemaBooth.ServerTick();
            if (Time.unscaledTime < nextTell) return;
            nextTell = Time.unscaledTime + TellSeconds;
            if (sessions.All(one => one?.Machine == null)) return;
            foreach (ulong client in Cinema.Audience())
            {
                var viewer = Cinema.PlayerOf(client);
                if (viewer && viewer.PlayerBody && !viewer.PlayerBody.transform.position.SeesLobby()) continue;
                if (!told.TryGetValue(client, out var had)) told[client] = had = new int[Places];
                for (int place = 0; place <= Claw; place++)
                {
                    var session = sessions[place];
                    if (session == null || session.Player == viewer || had[place] >= session.Past.Steps) continue;
                    Cinema.ServerTell(client, "keys|" + place + "|" + had[place] + "|" + session.Past.Write(had[place]));
                    had[place] = session.Past.Steps;
                }
            }
        }

        // ---- on this machine ----

        /// <summary>Somebody at one of the places, as far as this machine has heard of it.</summary>
        internal sealed class Round
        {
            private const int InHand = 18, Late = 45, Lost = 420;       // steps

            public readonly int Place;
            public readonly ulong Who;
            public readonly int Seed;
            public readonly bool IsMine;
            public readonly Machine Machine;
            public readonly Runs Known = new Runs();

            private readonly Queue<Run> waiting = new Queue<Run>();
            private int waits, sent;
            private float owed, nextSend;
            private bool runs, begun;

            public Round(int place, ulong who, int seed, bool isMine)
            {
                Place = place;
                Who = who;
                Seed = seed;
                IsMine = isMine;
                Machine = Make(place, seed);
            }

            public void Hear(int from, string text)
            {
                if (IsMine || from > Known.Steps) return;
                var added = new List<Run>();
                if (!Known.Read(text, Known.Steps - from, int.MaxValue, added)) return;
                foreach (var run in added)
                {
                    waiting.Enqueue(run);
                    waits += run.Count;
                }
            }

            /// <summary>The keys of the steps that are due now.</summary>
            public void Take(float seconds, List<Keys> due)
            {
                if (IsMine)
                {
                    owed = Mathf.Min(owed + seconds * Machine.StepsASecond, 8f);
                    var keys = Pushed();
                    for (; owed >= 1f; owed--)
                    {
                        due.Add(keys);
                        Known.Add(keys);
                    }
                    if (Time.unscaledTime < nextSend || Known.Steps == sent) return;
                    nextSend = Time.unscaledTime + SendSeconds;
                    Cinema.Ask("keys|" + Place + "|" + sent + "|" + Known.Write(sent));
                    sent = Known.Steps;
                    return;
                }
                // The others' come a few at a time. With some in hand it goes on evenly between two messages.
                if (!runs && waits < InHand) return;
                runs = true;
                int now;
                // Who has only just come sees it as it is now.
                if (waits > (begun ? Lost : Late)) now = waits - InHand;
                else
                {
                    owed = Mathf.Min(owed + seconds * Machine.StepsASecond * (waits > Late ? 1.35f : 1f), 30f);
                    now = Mathf.Min((int)owed, waits);
                    owed -= now;
                }
                begun = true;
                waits -= now;
                if (waits == 0) runs = false;
                while (now > 0)
                {
                    var run = waiting.Dequeue();
                    int count = Mathf.Min(run.Count, now);
                    for (int i = 0; i < count; i++) due.Add(run.Keys);
                    now -= count;
                    if (count == run.Count) continue;
                    // The rest of it stays at the front.
                    var rest = waiting.ToArray();
                    waiting.Clear();
                    waiting.Enqueue(new Run { Keys = run.Keys, Count = run.Count - count });
                    foreach (var one in rest) waiting.Enqueue(one);
                }
            }

            private static Keys Pushed()
            {
                if (!InputUtils.IsGameplayInputAllowed() || MOTDUI.IsAnyOverlayVisible) return Keys.None;
                Keys One(UnityEngine.InputSystem.InputAction action, Keys key) => action.IsPressed() || action.WasPressedThisFrame() ? key : Keys.None;
                return One(InputManager.TurnLeftAction, Keys.Left) | One(InputManager.TurnRightAction, Keys.Right) | One(InputManager.MoveForwardAction, Keys.Up) | One(InputManager.MoveBackwardAction, Keys.Down) | One(InputManager.JumpAction, Keys.Fire);
            }
        }

        private static readonly Round[] rounds = new Round[Places];
        private static readonly IReadOnlyList<(string Name, int Score)>[] best = Names.Select(_ => (IReadOnlyList<(string, int)>)Array.Empty<(string, int)>()).ToArray();
        private static int mine = -1;
        private static float mineSince, leftAt, wonAt = -100f;
        private static string wonText;

        /// <summary>The place the player on this machine stands at, or -1.</summary>
        public static int Mine => mine;
        public static bool IsPlaying => mine >= 0;
        /// <summary>Who is there, or null.</summary>
        public static Round At(int place) => rounds[place];
        /// <summary>The best scores of one of the games.</summary>
        public static IReadOnlyList<(string Name, int Score)> BestOf(int kind) => best[kind];

        public static void Start()
        {
            CinemaArcade.Start();
            CinemaClaw.Start();
            CinemaHockey.Start();
            CinemaFoosball.Start();
            CinemaBooth.Start();
            CinemaTeller.Start();
        }

        public static void Stop()
        {
            CinemaTeller.Stop();
            CinemaBooth.Stop();
            CinemaFoosball.Stop();
            CinemaHockey.Stop();
            CinemaClaw.Stop();
            CinemaArcade.Stop();
        }

        /// <summary>Nobody plays any more.</summary>
        public static void Forget()
        {
            Array.Clear(rounds, 0, rounds.Length);
            mine = -1;
            wonAt = -100f;
            CinemaHockey.Forget();
            CinemaFoosball.Forget();
            CinemaBooth.Forget();
            CinemaTeller.Forget();
        }

        public static void FromServer(string[] parts)
        {
            int Number(int i) => i < parts.Length && int.TryParse(parts[i], out int value) ? value : -1;
            int place = Number(1);
            switch (parts[0])
            {
                case "play" when parts.Length > 3 && place >= 0 && place < Places && ulong.TryParse(parts[2], out ulong who):
                    Hear(place, who, Number(3));
                    break;
                case "keys" when parts.Length > 3 && place >= 0 && place < Places:
                    rounds[place]?.Hear(Number(2), parts[3]);
                    break;
                case "best" when place >= 0 && place < best.Length:
                    var list = new List<(string, int)>();
                    for (int i = 2; i + 1 < parts.Length; i += 2) if (int.TryParse(parts[i], out int score)) list.Add((parts[i + 1], score));
                    best[place] = list;
                    break;
                case "won":
                    Won(Number(1), Number(2));
                    break;
                case "foos":
                    CinemaFoosball.FromServer(parts);
                    break;
                case "booth":
                    CinemaBooth.FromServer(parts);
                    break;
                case "fortune":
                    CinemaTeller.FromServer(parts);
                    break;
                default:
                    CinemaHockey.FromServer(parts);
                    break;
            }
        }

        private static void Hear(int place, ulong who, int seed)
        {
            var before = rounds[place];
            if (before != null && before.Who == who && before.Seed == seed) return;
            var me = PlayerRegistry.LocalPlayer;
            bool isMine = who != 0ul && me && me.NetworkObjectId == who;
            rounds[place] = who == 0ul ? null : new Round(place, who, seed, isMine);
            if (isMine)
            {
                mine = place;
                mineSince = Time.unscaledTime;
                wonAt = -100f;
            }
            else if (mine == place)
            {
                mine = -1;
                leftAt = Time.unscaledTime;
            }
            if (IsHockey(place)) CinemaHockey.PlayersChanged();
            else if (IsFoosball(place)) CinemaFoosball.PlayersChanged();
            else if (IsBooth(place)) CinemaBooth.PlayersChanged(place - Booth);
        }

        private static void Won(int dollars, int rank)
        {
            wonAt = Time.unscaledTime;
            if (rank == 1) wonText = "**The best score on this server!** You win $" + dollars;
            else if (rank > 1) wonText = "Number " + rank + " on this server! You win $" + dollars;
            else if (dollars > 0) wonText = "You win **$" + dollars + "**";
            else wonText = "It's yours! {press,press:Use} to take it along";
        }

        public static void Tick()
        {
            if (mine >= 0 && Time.unscaledTime - mineSince > SettleSeconds && InputUtils.IsGameplayInputAllowed() && !MOTDUI.IsAnyOverlayVisible && InputManager.UseAction.WasPressedThisFrame()) Cinema.Ask("leave");
            CinemaArcade.Tick();
            CinemaClaw.Tick();
            CinemaHockey.Tick();
            CinemaFoosball.Tick();
            CinemaBooth.Tick();
        }

        public static void LateTick()
        {
            CinemaClaw.LateTick();
            CinemaHockey.LateTick();
            CinemaFoosball.LateTick();
            CinemaBooth.LateTick();
            CinemaTeller.LateTick();
        }

        /// <summary>Where the camera is while the player plays: close enough to see well, and looking at it.</summary>
        public static void View(out Vector3 eye, out Quaternion look, out float field)
        {
            if (mine < Claw) CinemaArcade.View(mine, out eye, out look, out field);
            else if (mine == Claw) CinemaClaw.View(out eye, out look, out field);
            else if (IsFoosball(mine)) CinemaFoosball.View(mine - Foosball, out eye, out look, out field);
            else if (IsBooth(mine)) CinemaBooth.View(out eye, out look, out field);
            else CinemaHockey.View(mine == North ? 1 : 0, out eye, out look, out field);
        }

        // ---- what to say about it ----

        private static readonly string[] HowTo =
        {
            "{Turn Left} {Turn Right} to move, {Jump} to shoot",
            "{Turn Left} {Turn Right} to steer, {Move Forward} to speed up, {Move Backward} to brake",
            "{Turn Left} {Turn Right} to move, {Jump} to let the puck go. Hit it with the red heel",
        };
        private const string Leave = ". {Use} to stop playing";

        /// <summary>While the player plays. Null: nothing.</summary>
        public static string Hint()
        {
            float now = Time.unscaledTime;
            if (now - wonAt < WonSeconds) return wonText;
            if (IsFoosball(mine) && CinemaFoosball.News() is { } news) return news;
            if (IsBooth(mine)) return CinemaBooth.Hint(now - mineSince < HintSeconds);
            if (now - mineSince > HintSeconds) return null;
            if (mine < Claw) return HowTo[KindOf(mine)] + Leave;
            if (mine == Claw) return "{Move Forward} {Turn Left} {Move Backward} {Turn Right} to move the claw, {Jump} to let it down" + Leave;
            if (IsFoosball(mine)) return "Move the mouse to push and turn " + (CinemaFoosball.HasMate ? "your two rods" : "the rods") + ", {Track} or {Jump} to kick" + (CinemaFoosball.IsAlone ? ". First to " + CinemaFoosball.Goals + " wins, others can join" : ". First to " + CinemaFoosball.Goals + " wins") + Leave;
            return "Move the mouse to play" + (CinemaHockey.IsAlone ? ", until somebody takes the other end" : "") + ". First to " + CinemaHockey.Goals + " wins" + Leave;
        }

        /// <summary>What there is to play right here. Null: nothing.</summary>
        public static string Offer(Vector3 at, bool pressed)
        {
            // An older server knows only of what is on the right.
            int all = Cinema.HasLeftSide ? Places : OnTheRight;
            if (!CinemaProps.Any || Mathf.Abs(at.x) < CinemaPlan.HockeyX - 3f) return Time.unscaledTime - wonAt < WonSeconds ? wonText : null;
            int best = -1;
            float least = float.MaxValue;
            for (int place = 0; place < all; place++)
            {
                float away = (ComeFrom(place) - at).sqrMagnitude;
                if (away > Reach * Reach) continue;
                // Where somebody stands is only of interest if there is nothing free beside it.
                if (rounds[place] != null) away += Reach * Reach;
                if (away >= least) continue;
                least = away;
                best = place;
            }
            if (best < 0) return Cinema.HasLeftSide ? CinemaTeller.Offer(at, pressed) : null;
            var ahead = CinemaLook.Ahead;
            if (Vector3.Angle(new Vector3(ahead.x, 0f, ahead.z), Quaternion.Euler(0f, ComeYaw(best), 0f) * Vector3.forward) > Facing) return null;
            var there = rounds[best];
            if (there != null && !IsBooth(best))
            {
                var player = CinemaHands.PlayerOf(there.Who);
                return "**" + (player ? CinemaScores.Clean(player.Username) : "Somebody") + "** is playing";
            }
            if (pressed && there == null && Time.unscaledTime - leftAt > SettleSeconds) Cinema.Ask("play|" + best);
            if (IsBooth(best)) return CinemaBooth.Offer();
            string what = best < Claw ? "**" + Names[KindOf(best)] + "**" : best == Claw ? "the claw machine" : IsFoosball(best) ? "foosball" : "air hockey";
            return "{press,press:Use} to play " + what + Company(best);
        }

        /// <summary>Who is at a table already: " with ...", " against ...", or nothing.</summary>
        private static string Company(int place)
        {
            string Name(int at)
            {
                var player = rounds[at] == null ? null : CinemaHands.PlayerOf(rounds[at].Who);
                return player ? "**" + CinemaScores.Clean(player.Username) + "**" : null;
            }
            if (IsHockey(place)) return Name(place == South ? North : South) is { } other ? " against " + other : "";
            if (!IsFoosball(place)) return "";
            int slot = place - Foosball, first = Foosball + (slot < 2 ? 2 : 0);
            string mate = Name(Foosball + (slot ^ 1)), one = Name(first), two = Name(first + 1);
            return (mate == null ? "" : " with " + mate) + (one == null && two == null ? "" : " against " + (one == null ? two : two == null ? one : one + " and " + two));
        }
    }
}

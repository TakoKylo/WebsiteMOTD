using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using WebsiteMOTD.Arcade;
using Random = UnityEngine.Random;

namespace WebsiteMOTD
{
    /// <summary>
    /// Foosball for one to four: two places on each long side. Whoever is alone on a side has all its rods, and with
    /// somebody beside them one has the back two and the other the rest. A side with nobody on it is played by a
    /// robot, on the machine of whoever stands at the lowest place.
    ///
    /// Whether a man hits the ball is decided on the machine of whoever holds him, so that nobody misses what they
    /// have hit on their own screen. Every touch makes a number go up, whose last two bits say at which place it was
    /// made. The highest number is right, and its owner tells the others thirty times a second where the ball is. On
    /// all other machines it bounces off the men as they are seen there, which is only a guess: when the owner's ball
    /// gets to somebody else's men, they wait a moment for what is said about it over there.
    ///
    ///   client to server:   foosgoal|into whose goal|number
    ///   server to clients:  foos|score|side 0|side 1|who made it (-1: nobody)    foos|serve|side|number
    ///                       foos|match|who has won    foos|new
    ///
    /// Where the rods and the ball are goes over a channel of its own, where a message that gets lost isn't sent again.
    /// </summary>
    internal static class CinemaFoosball
    {
        public const int Goals = 5;

        private const string Channel = "MOTD_Foosball";
        private const byte Version = 1;
        private const int Slots = 4, Rods = FoosTable.Rods;
        private const float SendSeconds = 1f / 30f;
        private const float ServeSeconds = 1.9f, NextMatchSeconds = 5f, TellAgainSeconds = 1f;
        private const float Settle = 0.09f;             // how fast a correction is made up for, in seconds
        private const float LeadSeconds = 0.042f;       // a rod on another machine gets to where it was last seen in this time
        private const float GuessSeconds = 0.35f;       // so long the owner waits for what others say about their men
        private const float WitnessReach = 0.13f;       // of a rod
        private const float HandSpeed = 0.0056f;        // metres for each step of the mouse, at a look sensitivity of 1
        private const float FullPush = 0.16f, TurnReach = FoosTable.Leg / 1.6f, UprightSeconds = 0.17f;      // metres of the hand
        private const float NewsSeconds = 1.9f;

        private static bool IsIn(int side) => side == 0 || side == 1;

        /// <summary>Whose turn it is by a number, and the next one for somebody.</summary>
        private static int OwnerOf(int number) => number & 3;
        private static int Next(int number, int slot) => ((number >> 2) + 1) << 2 | slot;

        // ---- server ----

        private static readonly int[] score = new int[2];
        private static int number;              // the highest that has gone round
        private static int serveTo = -1;        // who gets the ball next, and when
        private static float serveAt;
        private static bool matchOver;

        public static void ServerStop()
        {
            score[0] = score[1] = 0;
            serveTo = -1;
            matchOver = false;
        }

        private static string Score(int by) => "foos|score|" + score[0] + "|" + score[1] + "|" + by;

        public static void ServerGreet(ulong client) => Cinema.ServerTell(client, Score(-1));

        private static Player ServerAt(int slot) => CinemaPlay.ServerPlayerAt(CinemaPlay.Foosball + slot);

        /// <summary>How many there are on a side.</summary>
        private static int ServerCount(int side) => (ServerAt(side * 2) ? 1 : 0) + (ServerAt(side * 2 + 1) ? 1 : 0);

        /// <summary>The first one on a side, who also has the goalkeeper, or -1.</summary>
        private static int ServerFirst(int side) => ServerAt(side * 2) ? side * 2 : ServerAt(side * 2 + 1) ? side * 2 + 1 : -1;

        /// <summary>Somebody has come to a place, or gone from it. With somebody new to play against it starts again, but not for a second one on the same side.</summary>
        public static void ServerChanged(int place, bool came)
        {
            if (ServerCount((place - CinemaPlay.Foosball) / 2) != (came ? 1 : 0)) return;
            score[0] = score[1] = 0;
            matchOver = false;
            Cinema.ServerTell("foos|new");
            Cinema.ServerTell(Score(-1));
            bool any = ServerCount(0) + ServerCount(1) > 0;
            serveTo = any ? Random.Range(0, 2) : -1;
            serveAt = Time.unscaledTime + 1.2f;
        }

        public static void ServerGoal(Player player, int into, int at)
        {
            int slot = CinemaPlay.ServerPlaceOf(player) - CinemaPlay.Foosball;
            if (slot < 0 || slot >= Slots || !IsIn(into) || serveTo >= 0) return;
            // The one it has happened to says so, and for a robot whoever has it.
            int judge = ServerFirst(into);
            if (judge < 0) judge = ServerFirst(1 - into);
            if (slot != judge) return;
            Highest(at);
            int by = 1 - into;
            score[by]++;
            Cinema.ServerTell(Score(by));
            serveTo = into;
            serveAt = Time.unscaledTime + ServeSeconds;
            if (score[by] < Goals) return;
            matchOver = true;
            serveAt = Time.unscaledTime + NextMatchSeconds;
            Cinema.ServerTell("foos|match|" + by);
            int dollars = ServerCount(into) > 0 ? 3 : 1;
            for (int i = by * 2; i < by * 2 + 2; i++) if (ServerAt(i) is { } winner && winner) CinemaPlay.ServerReward(winner, dollars, 0);
        }

        private static void Highest(int seen)
        {
            if (seen > number && seen < number + 40000) number = seen;
        }

        public static void ServerTick()
        {
            Connect(true);
            if (serveTo < 0 || Time.unscaledTime < serveAt) return;
            if (matchOver)
            {
                matchOver = false;
                score[0] = score[1] = 0;
                Cinema.ServerTell(Score(-1));
            }
            int first = ServerFirst(serveTo);
            if (first < 0) first = ServerFirst(1 - serveTo);
            // Far enough ahead of whatever is still on its way
            if (first >= 0) Cinema.ServerTell("foos|serve|" + serveTo + "|" + (number = Next(number + 40, first)));
            serveTo = -1;
        }

        // ---- on this machine ----

        /// <summary>A rod that somebody else turns: how it was and how it is.</summary>
        private struct Led
        {
            public float Slide, Angle, ToSlide, ToAngle, At;
            public int Swing;
        }

        private static readonly FoosTable table = new FoosTable();
        private static readonly FoosTable.Hand[] hands = new FoosTable.Hand[Rods];
        private static readonly bool[] drives = new bool[Rods], counts = new bool[Rods], ownRods = new bool[Rods];
        private static readonly int[] holder = new int[Rods];           // the place whoever has the rod stands at, -1: a robot
        private static readonly Led[] led = new Led[Rods];
        private static readonly int[] heard = { -1, -1, -1, -1 };       // the last message of each place
        private static readonly int[] shownScore = new int[2];
        private static FoosTable.Robot robot;
        private static FoosTable.Hand hand;
        private static int turn;                // the number, as far as this machine knows
        private static float touchedAt = -100f, guessUntil, ownerHeard = -100f;
        private static float nextTold;          // of the goal
        private static int sent;
        private static float nextSend;
        private static Vector2 offBall;         // where it is shown, away from where it is

        private static CinemaProps.Prop ball;
        private static readonly CinemaProps.Prop[] rods = new CinemaProps.Prop[Rods];
        private static Quaternion rolled = Quaternion.identity;
        private static Vector2 rolledTo;
        private static float goalAt = -100f, wonAt = -100f, sunkAt = -100f;
        private static Vector2 sunkSpeed;
        private static int goalBy, wonBy;
        private static bool wasIn;              // the ball, in a goal

        private static CustomMessagingManager messages;

        private static bool HasPlayer(int slot) => CinemaPlay.At(CinemaPlay.Foosball + slot) != null;
        private static bool HasSide(int side) => HasPlayer(side * 2) || HasPlayer(side * 2 + 1);
        /// <summary>The place at the table where the player here stands, or -1.</summary>
        private static int Me => CinemaPlay.IsFoosball(CinemaPlay.Mine) ? CinemaPlay.Mine - CinemaPlay.Foosball : -1;
        private static int MySide => Me < 0 ? -1 : Me / 2;
        /// <summary>The lowest place somebody stands at, or -1.</summary>
        private static int Keeper => HasPlayer(0) ? 0 : HasPlayer(1) ? 1 : HasPlayer(2) ? 2 : HasPlayer(3) ? 3 : -1;
        /// <summary>Whether somebody plays.</summary>
        public static bool IsOn => Keeper >= 0;
        /// <summary>Whether the player here plays against a robot.</summary>
        public static bool IsAlone => Me >= 0 && !HasSide(1 - MySide);
        /// <summary>Whether somebody is beside the player here.</summary>
        public static bool HasMate => Me >= 0 && HasPlayer(Me ^ 1);

        /// <summary>From the table's own measures: along it, across it, and up from the pitch.</summary>
        internal static Vector3 World(float x, float y, float up = 0f) => new Vector3(CinemaPlan.FoosX + y, CinemaPlan.FoosTop + up, CinemaPlan.FoosZ - x);

        /// <summary>Somebody plays, as far as this machine knows. A server without a screen knows it from its own list.</summary>
        public static bool IsBusy => HasSide(0) || HasSide(1) || ServerCount(0) + ServerCount(1) > 0;

        /// <summary>Two on each side: the one at their own goal, and the one before them.</summary>
        public static Vector3 StandAt(int slot) => new Vector3(CinemaPlan.FoosX + (slot < 2 ? -1f : 1f) * CinemaPlan.FoosStand, CinemaPlan.Deck, CinemaPlan.FoosZ + (slot == 0 || slot == 3 ? 1f : -1f) * CinemaPlan.FoosApart);
        public static float YawAt(int slot) => slot < 2 ? 90f : 270f;

        public static void Start()
        {
            if (!CinemaProps.Any) return;
            ball = CinemaProps.Make("foos ball");
            if (ball == null) return;
            for (int i = 0; i < Rods; i++) rods[i] = CinemaProps.Make("foos rod " + i);
            CinemaBeads.Start();
            PlayersChanged();
        }

        public static void Stop()
        {
            CinemaMen.Stop();
            CinemaBeads.Stop();
            ball?.Remove();
            ball = null;
            for (int i = 0; i < Rods; i++)
            {
                rods[i]?.Remove();
                rods[i] = null;
            }
        }

        public static void Forget()
        {
            Connect(false);
            shownScore[0] = shownScore[1] = 0;
            turn = 0;
            goalAt = wonAt = -100f;
            PlayersChanged();
            TakeAway();
        }

        /// <summary>Somebody has taken one of the places, or left it: who has which rod.</summary>
        public static void PlayersChanged()
        {
            int me = Me, keeper = Keeper;
            for (int i = 0; i < Slots; i++) if (!HasPlayer(i)) heard[i] = -1;
            for (int i = 0; i < Rods; i++)
            {
                int back = FoosTable.SideOf(i) * 2, front = back + 1;
                holder[i] = HasPlayer(back) && (FoosTable.IsDefence(i) || !HasPlayer(front)) ? back : HasPlayer(front) ? front : -1;
                ownRods[i] = me >= 0 && holder[i] == me;
                drives[i] = ownRods[i] || holder[i] < 0 && (me == keeper || keeper < 0);
                led[i] = new Led { Slide = table.All[i].Slide, ToSlide = table.All[i].Slide, Angle = table.All[i].Angle, ToAngle = table.All[i].Angle };
            }
            bool needed = me >= 0 && me == keeper && !(HasSide(0) && HasSide(1));
            if (!needed) robot = null;
            else robot ??= new FoosTable.Robot(HasSide(0) ? 1 : 0, Random.Range(1, int.MaxValue));
            if (me < 0) hand = default;
        }

        /// <summary>There is no ball on the table.</summary>
        private static void TakeAway()
        {
            table.Lies = true;
            offBall = Vector2.zero;
            wasIn = false;
        }

        /// <summary>From one moment to the next it is elsewhere, and what is shown catches up.</summary>
        private static void PutBall(FoosTable.Disc now)
        {
            offBall += new Vector2(table.Ball.X - now.X, table.Ball.Y - now.Y);
            if (table.InGoal >= 0 || offBall.sqrMagnitude > 0.25f) offBall = Vector2.zero;
            table.PutBall(now);
        }

        public static void FromServer(string[] parts)
        {
            int Number(int i) => i < parts.Length && int.TryParse(parts[i], out int value) ? value : -1;
            if (parts.Length < 2) return;
            switch (parts[1])
            {
                case "new":
                    goalAt = wonAt = -100f;
                    TakeAway();
                    break;
                case "score":
                    shownScore[0] = Mathf.Max(0, Number(2));
                    shownScore[1] = Mathf.Max(0, Number(3));
                    CinemaBeads.Count(shownScore[0], shownScore[1]);
                    if (!IsIn(Number(4))) break;
                    goalBy = Number(4);
                    goalAt = Time.unscaledTime;
                    if (table.InGoal < 0) Sink(1 - goalBy);
                    table.Lies = true;
                    break;
                case "serve" when IsIn(Number(2)):
                    // What somebody has done with it since may have been faster.
                    if (Number(3) > turn)
                    {
                        turn = Number(3);
                        table.Serve(Number(2), turn);
                        offBall = Vector2.zero;
                        guessUntil = 0f;
                        CinemaSound.Say("foos-serve", World(table.Ball.X, table.Ball.Y), Me >= 0 ? 0.5f : 0.35f, 1.2f);
                    }
                    table.Lies = false;
                    break;
                case "match" when IsIn(Number(2)):
                    wonBy = Number(2);
                    wonAt = Time.unscaledTime;
                    CinemaSound.Say("foos-won", World(0f, 0f, 0.3f), Me >= 0 ? 0.5f : 0.3f, 1.4f);
                    break;
            }
        }

        /// <summary>It was said to be in a goal before it got there here.</summary>
        private static void Sink(int into)
        {
            float way = into == 0 ? -1f : 1f;
            table.Ball = new FoosTable.Disc { X = way * FoosTable.HalfX, Y = Mathf.Clamp(table.Ball.Y, -0.06f, 0.06f), SpeedX = way * 1.5f };
            table.Sink(into);
        }

        /// <summary>Whether this machine works out the ball now.</summary>
        private static bool IsMine
        {
            get
            {
                int me = Me;
                return me >= 0 && (HasPlayer(OwnerOf(turn)) ? OwnerOf(turn) : Keeper) == me;
            }
        }

        /// <summary>Whether this machine says when the ball is in a goal: the one that has its goalkeeper.</summary>
        private static bool Judges(int side) => Me >= 0 && (HasSide(side) ? HasPlayer(side * 2) ? side * 2 : side * 2 + 1 : Keeper) == Me;

        public static void Tick()
        {
            Connect(Cinema.IsOn);
            if (ball == null) return;
            float seconds = Mathf.Min(Time.unscaledDeltaTime, 0.1f), now = Time.unscaledTime;
            int me = Me;
            bool isOn = IsOn;
            if (me >= 0) MoveHand(me / 2, seconds);
            var others = robot != null ? robot.Think(table, seconds) : default;
            for (int i = 0; i < Rods; i++)
            {
                hands[i] = ownRods[i] ? hand : others;
                counts[i] = isOn;
                if (!drives[i]) Follow(i, now);
            }
            var before = new Vector2(table.Ball.SpeedX, table.Ball.SpeedY);
            table.Go(seconds, hands, drives, counts);
            if (table.Touched >= 0) Touch(table.Touched, me, now);
            table.Touched = -1;
            Sound(before, now);
            if (!table.Lies && table.InGoal >= 0 && now >= nextTold && Judges(table.InGoal))
            {
                nextTold = now + TellAgainSeconds;
                Cinema.Ask("foosgoal|" + table.InGoal + "|" + turn);
            }
            offBall *= Mathf.Exp(-seconds / Settle);
            if (me >= 0 && now >= nextSend) SendMine(me, now);
            CinemaBeads.Tick();
        }

        private static void Touch(int rod, int me, float now)
        {
            if (me < 0) return;
            if (drives[rod])
            {
                if (now - touchedAt > 0.05f || !IsMine) turn = Next(turn, me);
                touchedAt = now;
                guessUntil = 0f;
            }
            else if (IsMine) guessUntil = now + GuessSeconds;
        }

        private static void Sound(Vector2 before, float now)
        {
            float volume = Me >= 0 ? 0.6f : 0.45f;
            var at = World(table.Ball.X, table.Ball.Y, 0.02f);
            if (table.OnFoot > 0.25f) CinemaSound.Say("foos-kick", at, volume * Mathf.Clamp(table.OnFoot / 4f, 0.1f, 1f), 1.2f);
            if (table.OnWall > 0.2f) CinemaSound.Say("foos-wall", at, volume * Mathf.Clamp(table.OnWall / 4.5f, 0.08f, 0.8f), 1.2f);
            table.OnFoot = table.OnWall = 0f;
            bool isIn = table.InGoal >= 0;
            if (isIn && !wasIn)
            {
                sunkAt = now;
                sunkSpeed = before.sqrMagnitude > 0.04f ? before : new Vector2(table.InGoal == 0 ? -1f : 1f, 0f);
                CinemaSound.Say("foos-goal", World(table.InGoal == 0 ? -FoosTable.HalfX : FoosTable.HalfX, 0f), volume, 1.4f);
            }
            wasIn = isIn;
        }

        private static void MoveHand(int side, float seconds)
        {
            hand.Tilt *= Mathf.Exp(-seconds / UprightSeconds);
            if (!InputUtils.IsGameplayInputAllowed() || GlobalStateManager.UIState.IsGameMouseInputBlocked || MOTDUI.IsAnyOverlayVisible) return;
            var mouse = InputManager.StickAction.ReadValue<Vector2>() * (SettingsManager.LookSensitivity * HandSpeed);
            if (!float.IsNaN(mouse.x) && !float.IsNaN(mouse.y))
            {
                hand.Across = Mathf.Clamp(hand.Across + (side == 0 ? 1f : -1f) * mouse.y / FullPush, -1f, 1f);
                hand.Tilt = Mathf.Clamp(hand.Tilt + mouse.x / TurnReach, -FoosTable.MostTilt, FoosTable.MostTilt);
            }
            if (!InputManager.TrackAction.WasPressedThisFrame() && !InputManager.JumpAction.WasPressedThisFrame()) return;
            table.Kick(ownRods);
            CinemaSound.Say("foos-rod", World(Mathf.Clamp(table.Ball.X, -0.5f, 0.5f), side == 0 ? -0.5f : 0.5f, 0.1f), 0.28f, 1f);
        }

        /// <summary>A rod that is turned elsewhere, on its way to how it was last seen.</summary>
        private static void Follow(int i, float now)
        {
            ref var rod = ref table.All[i];
            ref var to = ref led[i];
            float share = (now - to.At) / LeadSeconds;
            bool moves = share < 1.5f;
            rod.Slide = Mathf.Lerp(to.Slide, to.ToSlide, share);
            rod.Angle = Mathf.Lerp(to.Angle, to.ToAngle, share);
            rod.SlideSpeed = moves ? (to.ToSlide - to.Slide) / LeadSeconds : 0f;
            rod.Turn = moves ? (to.ToAngle - to.Angle) / LeadSeconds : 0f;
            rod.Swing = to.Swing;
        }

        public static void LateTick()
        {
            if (ball == null || !CinemaLook.Eye.SeesLobby()) return;
            bool isOn = IsOn;
            for (int i = 0; i < Rods; i++)
            {
                if (rods[i] == null) continue;
                var rod = table.All[i];
                float way = FoosTable.Way(FoosTable.SideOf(i));
                rods[i].At.SetPositionAndRotation(World(FoosTable.RodX(i), rod.Slide, FoosTable.RodUp), Quaternion.LookRotation(new Vector3(0f, 0f, -way)) * Quaternion.Euler(-rod.Angle * Mathf.Rad2Deg, 0f, 0f));
                rods[i].Moves = isOn;
            }
            ShowBall(isOn);
            CinemaMen.LateTick(rods);
        }

        private static void ShowBall(bool isOn)
        {
            float x = table.Ball.X + offBall.x, y = table.Ball.Y + offBall.y, gone = Time.unscaledTime - sunkAt;
            bool isIn = table.InGoal >= 0;
            // On into the goal, where it is dark
            if (isIn)
            {
                x += sunkSpeed.x * gone;
                y += sunkSpeed.y * gone * 0.5f;
            }
            ball.Show(isOn && (isIn ? Mathf.Abs(x) < FoosTable.HalfX + 0.1f && gone < 0.5f : !table.Lies));
            ball.Moves = isOn;
            var now = new Vector2(table.RolledX, table.RolledY);
            var step = now - rolledTo;
            rolledTo = now;
            // Along the table is -z, and across it x
            var way = new Vector3(step.y, 0f, -step.x);
            if (way.sqrMagnitude > 1e-10f) rolled = Quaternion.AngleAxis(way.magnitude / FoosTable.BallR * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, way)) * rolled;
            ball.At.SetPositionAndRotation(World(x, y, FoosTable.BallR), rolled);
        }

        // ---- the network ----

        /// <summary>The network makes a new place for messages each time it starts.</summary>
        private static void Connect(bool on)
        {
            var net = NetworkManager.Singleton;
            var now = on && net && net.IsListening ? net.CustomMessagingManager : null;
            if (now == messages) return;
            try { messages?.UnregisterNamedMessageHandler(Channel); }
            catch (Exception e) { Plugin.Log("Cinema: the foosball table's channel was gone already: " + e.Message); }
            messages = now;
            messages?.RegisterNamedMessageHandler(Channel, Hear);
        }

        private static short Small(float metres) => (short)Mathf.Clamp(Mathf.RoundToInt(metres * 10000f), short.MinValue, short.MaxValue);
        private static short Quick(float speed) => (short)Mathf.Clamp(Mathf.RoundToInt(speed * 4000f), short.MinValue, short.MaxValue);
        private static sbyte Turned(float angle) => (sbyte)Mathf.Clamp(Mathf.RoundToInt(angle * 80f), sbyte.MinValue, sbyte.MaxValue);

        private const byte WithBall = 1, WithRobot = 2, IsWitness = 4, LastSide = 8;
        private const int InAll = 64;       // bytes, more than one message ever has

        private static bool IsNear(float x)
        {
            for (int i = 0; i < Rods; i++) if (drives[i] && Mathf.Abs(FoosTable.RodX(i) - x) < WitnessReach) return true;
            return false;
        }

        private static void SendMine(int me, float now)
        {
            nextSend = now + SendSeconds;
            var net = NetworkManager.Singleton;
            if (messages == null || !net || !net.IsServer && !net.IsConnectedClient) return;
            byte what = 0;
            if (!table.Lies && table.InGoal < 0)
            {
                if (IsMine) what = now < guessUntil ? (byte)0 : WithBall;
                else if (IsNear(table.Ball.X)) what = WithBall | IsWitness;
            }
            if (robot != null) what |= WithRobot;
            if (table.Last == 1) what |= LastSide;
            using (var writer = new FastBufferWriter(InAll, Allocator.Temp))
            {
                writer.WriteValueSafe(Version);
                writer.WriteValueSafe((byte)me);
                writer.WriteValueSafe(what);
                writer.WriteValueSafe((ushort)sent++);
                writer.WriteValueSafe(turn);
                WriteRods(writer, me / 2);
                if ((what & WithRobot) != 0) WriteRods(writer, 1 - me / 2);
                if ((what & WithBall) != 0)
                {
                    writer.WriteValueSafe(Small(table.Ball.X));
                    writer.WriteValueSafe(Small(table.Ball.Y));
                    writer.WriteValueSafe(Quick(table.Ball.SpeedX));
                    writer.WriteValueSafe(Quick(table.Ball.SpeedY));
                }
                // Whoever has it alone passes nothing on, but the next one has to know.
                if (net.IsServer) PassOn(writer, turn, net.LocalClientId);
                else messages.SendNamedMessage(Channel, NetworkManager.ServerClientId, writer, NetworkDelivery.UnreliableSequenced);
            }
        }

        private static void WriteRods(FastBufferWriter writer, int side)
        {
            byte swings = 0;
            for (int i = 0, k = 0; i < Rods; i++)
            {
                if (FoosTable.SideOf(i) != side) continue;
                writer.WriteValueSafe(Small(table.All[i].Slide));
                writer.WriteValueSafe(Turned(table.All[i].Angle));
                swings |= (byte)(table.All[i].Swing << 2 * k++);
            }
            writer.WriteValueSafe(swings);
        }

        /// <summary>Server: to everybody who can see the table.</summary>
        private static void PassOn(FastBufferWriter writer, int seen, ulong from)
        {
            Highest(seen);
            foreach (ulong client in Cinema.Audience())
            {
                if (client == from || client == NetworkManager.Singleton.LocalClientId) continue;
                var viewer = Cinema.PlayerOf(client);
                if (viewer && viewer.PlayerBody && !viewer.PlayerBody.transform.position.SeesLobby()) continue;
                messages.SendNamedMessage(Channel, client, writer, NetworkDelivery.UnreliableSequenced);
            }
        }

        private static byte[] copy = new byte[InAll];

        private static void Hear(ulong sender, FastBufferReader reader)
        {
            // Whatever comes in here, the network goes on.
            try
            {
                int start = reader.Position, length = reader.Length - start;
                reader.ReadValueSafe(out byte version);
                reader.ReadValueSafe(out byte who);
                if (version != Version || who >= Slots || length > InAll) return;
                reader.ReadValueSafe(out byte what);
                reader.ReadValueSafe(out ushort count);
                reader.ReadValueSafe(out int seen);
                var net = NetworkManager.Singleton;
                if (net.IsServer)
                {
                    if (CinemaGameMode.Running == null || CinemaPlay.ServerPlaceOf(Cinema.PlayerOf(sender)) != CinemaPlay.Foosball + who) return;
                    int here = reader.Position;
                    reader.Seek(start);
                    reader.ReadBytesSafe(ref copy, length);
                    reader.Seek(here);
                    using (var writer = new FastBufferWriter(InAll, Allocator.Temp))
                    {
                        writer.WriteBytesSafe(copy, length);
                        PassOn(writer, seen, sender);
                    }
                    if (Plugin.IsHeadless()) return;
                }
                Take(reader, who, what, count, seen);
            }
            catch (Exception e) { Plugin.Log("Cinema: a message about the foosball table made no sense: " + e.Message); }
        }

        private static void Take(FastBufferReader reader, int who, byte what, ushort count, int seen)
        {
            if (who == Me || !HasPlayer(who)) return;
            // One that was overtaken on the way
            if (heard[who] >= 0 && (ushort)(count - heard[who]) > 30000) return;
            heard[who] = count;
            float now = Time.unscaledTime;
            ReadRods(reader, who / 2, who, now);
            if ((what & WithRobot) != 0) ReadRods(reader, 1 - who / 2, -1, now);
            if ((what & WithBall) == 0) return;
            reader.ReadValueSafe(out short x);
            reader.ReadValueSafe(out short y);
            reader.ReadValueSafe(out short speedX);
            reader.ReadValueSafe(out short speedY);
            if (seen < turn || table.Lies && seen == turn) return;
            bool isWitness = (what & IsWitness) != 0;
            if (seen == turn)
            {
                // It is one's own ball, and only somebody whose men it has come to knows better.
                if (IsMine && !(isWitness && now < guessUntil)) return;
                if (isWitness && !IsMine && now - ownerHeard < 0.1f) return;
            }
            if (!isWitness) ownerHeard = now;
            turn = seen;
            table.Lies = false;
            table.Last = (what & LastSide) != 0 ? 1 : 0;
            PutBall(new FoosTable.Disc { X = x / 10000f, Y = y / 10000f, SpeedX = speedX / 4000f, SpeedY = speedY / 4000f });
        }

        private static void ReadRods(FastBufferReader reader, int side, int who, float now)
        {
            int first = -1, k = 0;
            for (int i = 0; i < Rods; i++)
            {
                if (FoosTable.SideOf(i) != side) continue;
                reader.ReadValueSafe(out short slide);
                reader.ReadValueSafe(out sbyte angle);
                if (holder[i] != who || drives[i]) continue;
                if (first < 0) first = i;
                led[i] = new Led { Slide = table.All[i].Slide, Angle = table.All[i].Angle, ToSlide = slide / 10000f, ToAngle = angle / 80f, At = now };
            }
            reader.ReadValueSafe(out byte swings);
            if (first < 0) return;
            for (int i = 0; i < Rods; i++) if (FoosTable.SideOf(i) == side) { if (holder[i] == who && !drives[i]) led[i].Swing = swings >> 2 * k & 3; k++; }
        }

        // ---- what to see and to say ----

        /// <summary>From one's own long side, over the handles, with the whole table in view. Two beside each other each see their own half a little better.</summary>
        public static void View(int slot, out Vector3 eye, out Quaternion look, out float field)
        {
            float way = slot < 2 ? -1f : 1f, along = HasMate ? (slot == 0 || slot == 3 ? -0.2f : 0.2f) : 0f;
            eye = World(along, way * 0.8f, 1.1f);
            look = Quaternion.LookRotation(World(along * 0.55f, way * 0.09f) - eye);
            field = 58f;
        }

        /// <summary>What has just happened, for whoever plays. Null: nothing.</summary>
        public static string News()
        {
            float now = Time.unscaledTime;
            int side = MySide;
            if (side < 0) return null;
            string all = shownScore[side] + " : " + shownScore[1 - side];
            if (now - wonAt < NextMatchSeconds - 0.6f) return (wonBy == side ? "**You win!** " : "You lose. ") + all;
            if (now - goalAt < NewsSeconds) return (goalBy == side ? "**Goal!** " : "They score. ") + all;
            return null;
        }
    }
}

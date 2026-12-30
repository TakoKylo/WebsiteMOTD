using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using WebsiteMOTD.Arcade;
using Canvas = WebsiteMOTD.Arcade.Canvas;
using Random = UnityEngine.Random;

namespace WebsiteMOTD
{
    /// <summary>
    /// Air hockey. The puck belongs to the player on whose half it is: their machine works it out, so that their own
    /// mallet hits it without any delay, and tells the others thirty times a second. When it has crossed the middle
    /// the other player's machine takes it over, and until that is heard of it just glides on. Each time it changes
    /// hands a number goes up by one. Whether that is even or odd says whose it is, and the higher number is right.
    ///
    /// Whoever is alone plays against a robot, which their own machine works out as well.
    ///
    ///   client to server:   goal|into whose slot|number
    ///   server to clients:  score|side 0|side 1|who made it (-1: nobody)    serve|side|number    match|who has won
    ///
    /// Where mallets and puck are goes over a channel of its own, where a message that gets lost isn't sent again.
    /// </summary>
    internal static class CinemaHockey
    {
        public const int Goals = 7;

        private const string Channel = "MOTD_Hockey";
        private const byte Version = 1;
        private const float SendSeconds = 1f / 30f;
        private const float ServeSeconds = 1.7f, NextMatchSeconds = 5f, TellAgainSeconds = 1f;
        private const float Settle = 0.09f;             // how fast a correction is made up for, in seconds
        private const float LeadSeconds = 0.042f;       // a mallet on another machine gets to where it was last seen in this time
        private const float HandSpeed = 0.0056f;        // metres for each step of the mouse, at a look sensitivity of 1
        private const float BoardSeconds = 0.05f;

        private static bool IsIn(int side) => side == 0 || side == 1;

        // ---- server ----

        private static readonly int[] score = new int[2];
        private static int number;              // see above: the highest that has gone round
        private static int serveTo = -1;        // who gets the puck next, and when
        private static float serveAt;
        private static bool matchOver;

        public static void ServerStop()
        {
            score[0] = score[1] = 0;
            serveTo = -1;
            matchOver = false;
        }

        private static string Score(int by) => "score|" + score[0] + "|" + score[1] + "|" + by;

        public static void ServerGreet(ulong client) => Cinema.ServerTell(client, Score(-1));

        /// <summary>Somebody has come or gone, so it starts again.</summary>
        public static void ServerMatch()
        {
            score[0] = score[1] = 0;
            matchOver = false;
            Cinema.ServerTell(Score(-1));
            bool south = CinemaPlay.ServerPlayerAt(CinemaPlay.South), north = CinemaPlay.ServerPlayerAt(CinemaPlay.North);
            serveTo = south && north ? Random.Range(0, 2) : south ? 0 : north ? 1 : -1;
            serveAt = Time.unscaledTime + 1.2f;
        }

        public static void ServerGoal(Player player, int into, int at)
        {
            int side = CinemaPlay.ServerPlaceOf(player) - CinemaPlay.South;
            if (!IsIn(side) || !IsIn(into) || serveTo >= 0) return;
            // The one it has happened to says so. Alone, one says it for both.
            bool alone = !CinemaPlay.ServerPlayerAt(CinemaPlay.South + 1 - side);
            if (!alone && side != into) return;
            Highest(at);
            int by = 1 - into;
            score[by]++;
            Cinema.ServerTell(Score(by));
            serveTo = into;
            serveAt = Time.unscaledTime + ServeSeconds;
            if (score[by] < Goals) return;
            matchOver = true;
            serveAt = Time.unscaledTime + NextMatchSeconds;
            Cinema.ServerTell("match|" + by);
            var winner = CinemaPlay.ServerPlayerAt(CinemaPlay.South + by);
            if (winner) CinemaPlay.ServerReward(winner, alone ? 1 : 3, 0);
        }

        private static void Highest(int seen)
        {
            if (seen > number && seen < number + 10000) number = seen;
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
            // Far enough ahead of whatever is still on its way
            number += 10;
            if ((number & 1) != serveTo) number++;
            Cinema.ServerTell("serve|" + serveTo + "|" + number);
            serveTo = -1;
        }

        // ---- on this machine ----

        private static readonly HockeyTable table = new HockeyTable();
        private static readonly float[] aimX = new float[2], aimZ = new float[2];
        private static readonly bool[] counts = new bool[2];
        private static readonly Vector2[] leadFrom = new Vector2[2], leadTo = new Vector2[2];     // where the mallets of others were and are
        private static readonly float[] ledAt = new float[2];
        private static readonly int[] shownScore = new int[2];
        private static readonly int[] heard = { -1, -1 };       // the last message of each side
        private static HockeyTable.Robot robot;
        private static int turn;                // the number, as far as this machine knows
        private static float nextTold;          // of the goal
        private static bool wasIn;              // the puck, in a goal
        private static int sent;
        private static float nextSend;
        private static Vector2 offPuck;         // where it is shown, away from where it is

        private static CinemaProps.Prop puck;
        private static readonly CinemaProps.Prop[] mallets = new CinemaProps.Prop[2], boards = new CinemaProps.Prop[2];
        private static readonly Texture2D[] lamps = new Texture2D[2];
        private static readonly Canvas board = new Canvas(60, 18);
        private static readonly uint[] flipped = new uint[60 * 18];
        private static float nextBoard, goalAt = -100f, wonAt = -100f;
        private static int goalBy, wonBy;

        private static CustomMessagingManager messages;

        private static int MySide => CinemaPlay.Mine - CinemaPlay.South;
        private static bool HasPlayer(int side) => CinemaPlay.At(CinemaPlay.South + side) != null;
        /// <summary>Whether the player here plays against the robot.</summary>
        public static bool IsAlone => IsIn(MySide) && !HasPlayer(1 - MySide);
        /// <summary>Whether the table is on.</summary>
        public static bool IsOn => HasPlayer(0) || HasPlayer(1);

        private static Vector3 World(float x, float z, float up = 0f) => new Vector3(CinemaPlan.HockeyX + x, CinemaPlan.HockeyTop + up, CinemaPlan.HockeyZ + z);

        public static void Start()
        {
            if (!CinemaProps.Any) return;
            puck = CinemaProps.Make("puck");
            for (int i = 0; i < 2; i++)
            {
                mallets[i] = CinemaProps.Make("mallet " + i);
                var place = CinemaView.Root.Find("Places/score " + i);
                boards[i] = place ? CinemaProps.Make("Display") : null;
                if (boards[i] == null) continue;
                lamps[i] = new Texture2D(60, 18, TextureFormat.RGBA32, false, false) { name = "Hockey score", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                boards[i].At.SetPositionAndRotation(place.position + place.forward * 0.0015f, place.rotation);
                boards[i].At.localScale = new Vector3(place.localScale.x, place.localScale.y, 1f);
                boards[i].Numbers.SetTexture(Shader.PropertyToID("_Picture"), lamps[i]);
                boards[i].Numbers.SetVector(Shader.PropertyToID("_Size"), new Vector4(60f, 18f, 1f, 3f));
                boards[i].Moves = false;
            }
        }

        public static void Stop()
        {
            puck?.Remove();
            puck = null;
            for (int i = 0; i < 2; i++)
            {
                mallets[i]?.Remove();
                boards[i]?.Remove();
                if (lamps[i]) UnityEngine.Object.Destroy(lamps[i]);
                mallets[i] = boards[i] = null;
                lamps[i] = null;
            }
        }

        public static void Forget()
        {
            Connect(false);
            shownScore[0] = shownScore[1] = 0;
            turn = 0;
            goalAt = wonAt = -100f;
            PlayersChanged();
        }

        /// <summary>Somebody has taken one of the ends, or left it. The mallets that nobody holds go home.</summary>
        public static void PlayersChanged()
        {
            int side = MySide;
            for (int i = 0; i < 2; i++)
            {
                heard[i] = -1;
                bool stays = HasPlayer(i);
                aimX[i] = stays ? table.Mallets[i].X : 0f;
                aimZ[i] = stays ? table.Mallets[i].Z : (i == 0 ? -1f : 1f) * HockeyTable.Home;
                leadFrom[i] = leadTo[i] = new Vector2(aimX[i], aimZ[i]);
            }
            robot = IsAlone ? new HockeyTable.Robot(1 - side, Random.Range(1, int.MaxValue)) : null;
            table.Lies = true;
            PutPuck(new HockeyTable.Disc());
        }

        /// <summary>From one moment to the next it is elsewhere, and what is shown catches up.</summary>
        private static void PutPuck(HockeyTable.Disc now)
        {
            offPuck += new Vector2(table.Puck.X - now.X, table.Puck.Z - now.Z);
            if (table.InGoal >= 0 || offPuck.sqrMagnitude > 0.6f) offPuck = Vector2.zero;
            table.PutPuck(now);
        }

        public static void FromServer(string[] parts)
        {
            int Number(int i) => i < parts.Length && int.TryParse(parts[i], out int value) ? value : -1;
            switch (parts[0])
            {
                case "score":
                    shownScore[0] = Mathf.Max(0, Number(1));
                    shownScore[1] = Mathf.Max(0, Number(2));
                    if (!IsIn(Number(3))) break;
                    goalBy = Number(3);
                    goalAt = Time.unscaledTime;
                    table.Sink(1 - goalBy);
                    table.Lies = true;
                    CinemaChips.Say("hockey", "goal", World(0f, 0f, 0.8f), IsIn(MySide));
                    break;
                case "serve" when IsIn(Number(1)):
                    // What the other one has done with it since may have been faster.
                    if (Number(2) > turn)
                    {
                        turn = Number(2);
                        table.Serve(Number(1));
                        offPuck = Vector2.zero;
                    }
                    table.Lies = false;
                    CinemaChips.Say("hockey", "serve", World(0f, 0f, 0.8f), IsIn(MySide));
                    break;
                case "match" when IsIn(Number(1)):
                    wonBy = Number(1);
                    wonAt = Time.unscaledTime;
                    if (IsIn(MySide)) CinemaChips.Say("hockey", MySide == wonBy ? "won" : "lost", World(0f, 0f, 0.8f), true);
                    break;
            }
        }

        /// <summary>Whether this machine works out the puck now.</summary>
        private static bool IsMine => IsIn(MySide) && (IsAlone || (turn & 1) == MySide);

        public static void Tick()
        {
            Connect(Cinema.IsOn);
            if (puck == null) return;
            float seconds = Mathf.Min(Time.unscaledDeltaTime, 0.1f), now = Time.unscaledTime;
            int side = MySide;
            for (int i = 0; i < 2; i++)
            {
                if (i == side || !IsOn || IsAlone) continue;
                var led = Vector2.Lerp(leadFrom[i], leadTo[i], (now - ledAt[i]) / LeadSeconds);
                aimX[i] = led.x;
                aimZ[i] = led.y;
            }
            if (IsIn(side)) MoveHand(side);
            if (IsAlone && robot != null) robot.Think(table, seconds, out aimX[1 - side], out aimZ[1 - side]);
            // On the own half it is one's own puck, whatever the other machine still thinks.
            if (IsIn(side) && !IsMine && !table.Lies && table.InGoal < 0 && table.Puck.Z * (side == 0 ? -1f : 1f) > 0f) turn++;
            for (int i = 0; i < 2; i++) counts[i] = IsMine && !table.Lies && (IsAlone || side == i);
            table.Go(seconds, aimX, aimZ, counts);
            Sound();
            if (!table.Lies && table.InGoal >= 0 && now >= nextTold && IsMine && (IsAlone || table.InGoal == side))
            {
                nextTold = now + TellAgainSeconds;
                Cinema.Ask("goal|" + table.InGoal + "|" + turn);
            }
            offPuck *= Mathf.Exp(-seconds / Settle);
            if (IsIn(side) && now >= nextSend) SendMine(side);
            ShowBoards();
        }

        private static void Sound()
        {
            float volume = IsIn(MySide) ? 0.55f : 0.4f;
            var at = World(table.Puck.X, table.Puck.Z, 0.02f);
            if (table.OnMallet > 0.12f) CinemaSound.Say("mallet", at, volume * Mathf.Clamp(table.OnMallet / 4.5f, 0.12f, 1f), 1.3f);
            if (table.OnRail > 0.12f) CinemaSound.Say("rail", at, volume * Mathf.Clamp(table.OnRail / 5f, 0.08f, 0.8f), 1.3f);
            table.OnMallet = table.OnRail = 0f;
            bool isIn = table.InGoal >= 0;
            if (isIn && !wasIn) CinemaSound.Say("slot", World(0f, table.InGoal == 0 ? -HockeyTable.HalfZ : HockeyTable.HalfZ), volume, 1.4f);
            wasIn = isIn;
        }

        private static void MoveHand(int side)
        {
            if (!InputUtils.IsGameplayInputAllowed() || GlobalStateManager.UIState.IsGameMouseInputBlocked || MOTDUI.IsAnyOverlayVisible) return;
            var mouse = InputManager.StickAction.ReadValue<Vector2>() * (SettingsManager.LookSensitivity * HandSpeed * (side == 0 ? 1f : -1f));
            if (float.IsNaN(mouse.x) || float.IsNaN(mouse.y)) return;
            aimX[side] += mouse.x;
            aimZ[side] += mouse.y;
            HockeyTable.Keep(side, ref aimX[side], ref aimZ[side]);
        }

        public static void LateTick()
        {
            if (puck == null || CinemaPlan.RoomAt(CinemaLook.Eye.z) == CinemaPlan.Room.Hall) return;
            for (int i = 0; i < 2; i++)
            {
                var mallet = table.Mallets[i];
                if (mallets[i] == null) continue;
                mallets[i].At.SetPositionAndRotation(World(mallet.X, mallet.Z), Quaternion.identity);
                mallets[i].Moves = IsOn;
            }
            bool gone = table.InGoal >= 0;
            puck.Show(!gone);
            puck.Moves = IsOn;
            if (!gone) puck.At.SetPositionAndRotation(World(table.Puck.X + offPuck.x, table.Puck.Z + offPuck.y, IsOn ? 0.0018f : 0.0004f), Quaternion.Euler(0f, table.Angle, 0f));
        }

        // ---- the network ----

        /// <summary>The network makes a new place for messages each time it starts.</summary>
        private static void Connect(bool on)
        {
            var net = NetworkManager.Singleton;
            var now = on && net && net.IsListening ? net.CustomMessagingManager : null;
            if (now == messages) return;
            try { messages?.UnregisterNamedMessageHandler(Channel); }
            catch (Exception e) { Plugin.Log("Cinema: the hockey table's channel was gone already: " + e.Message); }
            messages = now;
            messages?.RegisterNamedMessageHandler(Channel, Hear);
        }

        private static short Small(float metres) => (short)Mathf.Clamp(Mathf.RoundToInt(metres * 10000f), short.MinValue, short.MaxValue);
        private static short Quick(float speed) => (short)Mathf.Clamp(Mathf.RoundToInt(speed * 2000f), short.MinValue, short.MaxValue);

        private struct News
        {
            public byte Side, What;     // 1: the puck too, 2: the robot too
            public ushort Count;
            public int Turn;
            public short X, Z, PuckX, PuckZ, SpeedX, SpeedZ, Spin, RobotX, RobotZ;
        }

        private static void SendMine(int side)
        {
            nextSend = Time.unscaledTime + SendSeconds;
            var hand = table.Mallets[side];
            var news = new News { Side = (byte)side, Count = (ushort)sent++, Turn = turn, X = Small(hand.X), Z = Small(hand.Z) };
            if (IsMine && !table.Lies && table.InGoal < 0)
            {
                news.What |= 1;
                news.PuckX = Small(table.Puck.X);
                news.PuckZ = Small(table.Puck.Z);
                news.SpeedX = Quick(table.Puck.SpeedX);
                news.SpeedZ = Quick(table.Puck.SpeedZ);
                news.Spin = Quick(table.Spin / 10f);
            }
            if (IsAlone)
            {
                news.What |= 2;
                news.RobotX = Small(table.Mallets[1 - side].X);
                news.RobotZ = Small(table.Mallets[1 - side].Z);
            }
            var net = NetworkManager.Singleton;
            if (messages == null || !net) return;
            // Whoever has it alone passes nothing on, but the next one has to know.
            if (net.IsServer) PassOn(news, net.LocalClientId);
            else if (net.IsConnectedClient) Send(news, NetworkManager.ServerClientId);
        }

        private static void Send(News news, ulong to)
        {
            using (var writer = new FastBufferWriter(32, Allocator.Temp))
            {
                writer.WriteValueSafe(Version);
                writer.WriteValueSafe(news.Side);
                writer.WriteValueSafe(news.What);
                writer.WriteValueSafe(news.Count);
                writer.WriteValueSafe(news.Turn);
                writer.WriteValueSafe(news.X);
                writer.WriteValueSafe(news.Z);
                if ((news.What & 1) != 0)
                {
                    writer.WriteValueSafe(news.PuckX);
                    writer.WriteValueSafe(news.PuckZ);
                    writer.WriteValueSafe(news.SpeedX);
                    writer.WriteValueSafe(news.SpeedZ);
                    writer.WriteValueSafe(news.Spin);
                }
                if ((news.What & 2) != 0)
                {
                    writer.WriteValueSafe(news.RobotX);
                    writer.WriteValueSafe(news.RobotZ);
                }
                messages.SendNamedMessage(Channel, to, writer, NetworkDelivery.UnreliableSequenced);
            }
        }

        /// <summary>Server: to everybody who can see the table.</summary>
        private static void PassOn(News news, ulong from)
        {
            Highest(news.Turn);
            foreach (ulong client in Cinema.Audience())
            {
                if (client == from || client == NetworkManager.Singleton.LocalClientId) continue;
                var viewer = Cinema.PlayerOf(client);
                if (viewer && viewer.PlayerBody && viewer.PlayerBody.transform.position.z > CinemaPlan.LobbyTo + 3f) continue;
                Send(news, client);
            }
        }

        private static void Hear(ulong sender, FastBufferReader reader)
        {
            // Whatever comes in here, the network goes on.
            try
            {
                reader.ReadValueSafe(out byte version);
                if (version != Version) return;
                var news = new News();
                reader.ReadValueSafe(out news.Side);
                reader.ReadValueSafe(out news.What);
                reader.ReadValueSafe(out news.Count);
                reader.ReadValueSafe(out news.Turn);
                reader.ReadValueSafe(out news.X);
                reader.ReadValueSafe(out news.Z);
                if ((news.What & 1) != 0)
                {
                    reader.ReadValueSafe(out news.PuckX);
                    reader.ReadValueSafe(out news.PuckZ);
                    reader.ReadValueSafe(out news.SpeedX);
                    reader.ReadValueSafe(out news.SpeedZ);
                    reader.ReadValueSafe(out news.Spin);
                }
                if ((news.What & 2) != 0)
                {
                    reader.ReadValueSafe(out news.RobotX);
                    reader.ReadValueSafe(out news.RobotZ);
                }
                if (!IsIn(news.Side)) return;
                var net = NetworkManager.Singleton;
                if (net.IsServer)
                {
                    if (CinemaGameMode.Running == null || CinemaPlay.ServerPlaceOf(Cinema.PlayerOf(sender)) != CinemaPlay.South + news.Side) return;
                    PassOn(news, sender);
                    if (Plugin.IsHeadless()) return;
                }
                Take(news);
            }
            catch (Exception e) { Plugin.Log("Cinema: a message about the hockey table made no sense: " + e.Message); }
        }

        private static void Take(News news)
        {
            int side = news.Side;
            if (side == MySide || !HasPlayer(side)) return;
            // One that was overtaken on the way
            if (heard[side] >= 0 && (ushort)(news.Count - heard[side]) > 30000) return;
            heard[side] = news.Count;
            Lead(side, news.X, news.Z);
            if ((news.What & 2) != 0 && !HasPlayer(1 - side)) Lead(1 - side, news.RobotX, news.RobotZ);
            if ((news.What & 1) == 0 || news.Turn < turn || table.Lies && news.Turn == turn) return;
            // The puck is mine by now, and they haven't heard of it.
            if (news.Turn == turn && IsMine) return;
            turn = news.Turn;
            table.Lies = false;
            PutPuck(new HockeyTable.Disc { X = news.PuckX / 10000f, Z = news.PuckZ / 10000f, SpeedX = news.SpeedX / 2000f, SpeedZ = news.SpeedZ / 2000f });
            table.Spin = news.Spin / 200f;
        }

        private static void Lead(int side, short x, short z)
        {
            leadFrom[side] = new Vector2(table.Mallets[side].X, table.Mallets[side].Z);
            leadTo[side] = new Vector2(x / 10000f, z / 10000f);
            ledAt[side] = Time.unscaledTime;
        }

        // ---- the board over the table ----

        private static readonly uint Off = Canvas.Rgb(0, 0, 0), Amber = Canvas.Rgb(255, 150, 24), Red = Canvas.Rgb(255, 44, 30), Green = Canvas.Rgb(60, 255, 110);

        private static void ShowBoards()
        {
            if (Time.unscaledTime < nextBoard || CinemaPlan.RoomAt(CinemaLook.Eye.z) == CinemaPlan.Room.Hall) return;
            nextBoard = Time.unscaledTime + BoardSeconds;
            for (int side = 0; side < 2; side++)
            {
                if (!lamps[side]) continue;
                DrawBoard(side);
                for (int y = 0; y < 18; y++) Array.Copy(board.Dots, y * 60, flipped, (17 - y) * 60, 60);
                lamps[side].SetPixelData(flipped, 0);
                lamps[side].Apply(false);
            }
        }

        /// <summary>As it is read from one of the ends: the own goals on the left.</summary>
        private static void DrawBoard(int side)
        {
            board.Clear(Off);
            float now = Time.unscaledTime;
            if (!IsOn)
            {
                const string text = "AIR HOCKEY  *  STEP UP AND PLAY  *  FIRST TO 7 WINS  *  ";
                int wide = text.Length * 6, at = (int)(now * 22f) % wide;
                board.Text(text, -at, 6, Amber);
                board.Text(text, wide - at, 6, Amber);
                return;
            }
            if (now - wonAt < NextMatchSeconds - 0.5f)
            {
                if ((int)(now * 3f) % 4 != 3) board.Centred(wonBy == side ? "YOU WIN" : "YOU LOSE", 6, wonBy == side ? Green : Red);
                return;
            }
            if (now - goalAt < 1.4f)
            {
                if ((int)(now * 7f) % 2 == 0) board.Centred("GOAL!", 2, goalBy == side ? Green : Red, 2);
                return;
            }
            string own = shownScore[side].ToString(), theirs = shownScore[1 - side].ToString();
            board.Text(own, 26 - Canvas.Wide(own, 2), 2, Green, 2);
            board.Fill(28, 8, 4, 2, Amber);
            board.Text(theirs, 35, 2, Red, 2);
        }

        /// <summary>Over one's own end of the table, with all of it in view, and the board as well.</summary>
        public static void View(int side, out Vector3 eye, out Quaternion look, out float field)
        {
            float way = side == 0 ? -1f : 1f;
            eye = World(0f, way * (HockeyTable.HalfZ + 0.55f), 1.25f);
            look = Quaternion.LookRotation(World(0f, way * 0.42f) - eye);
            field = 64f;
        }
    }
}

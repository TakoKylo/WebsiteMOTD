using System;
using System.Collections.Generic;

namespace WebsiteMOTD.Arcade
{
    /// <summary>
    /// An ice resurfacer down a glacier, against the clock: every gate gives more time, the snow beside the road
    /// slows it down, and the penguins have not heard of the race.
    /// </summary>
    internal sealed class GlacierRacer : Game
    {
        // A segment of the road is four metres. A lap has twelve gates.
        private const int Segments = 1800, GateEvery = 150, Metre = 256, Segment = 4 * Metre, Lap = Segments * Segment;
        private const int Top = 300, OnSnow = 110;              // in 1/256 m a step
        private const int Half = 16384;                         // of the road's width, for what lies beside each other
        private const int Penguins = 10, Rivals = 5;

        public GlacierRacer(int seed) : base(seed) { }

        public override string Name => "GLACIER RACER";
        public override int Hum => Now == Phase.Play ? 42 + speed * 118 / Top + (offRoad ? Clock % 3 * 5 : 0) : 0;

        private int way, speed, x, drift, turned, time, gates, gained, gainSteps, spin, passed, passSteps, coast;
        private bool offRoad;
        private readonly int[] penguinAt = new int[Penguins], penguinX = new int[Penguins], penguinGoes = new int[Penguins], penguinFlies = new int[Penguins];
        private readonly int[] rivalAt = new int[Rivals], rivalX = new int[Rivals], rivalSpeed = new int[Rivals], rivalColor = new int[Rivals];
        private readonly bool[] rivalBehind = new bool[Rivals];

        protected override void Begin()
        {
            way = 0;
            speed = x = drift = turned = gates = gained = gainSteps = spin = passed = passSteps = coast = 0;
            time = 20 * StepsASecond;
            for (int i = 0; i < Penguins; i++) { penguinAt[i] = -1; penguinFlies[i] = 0; }
            for (int i = 0; i < Rivals; i++)
            {
                rivalAt[i] = (40 + i * 70) * Segment;
                rivalX[i] = (i % 2 == 0 ? -1 : 1) * Half * 45 / 100;
                rivalSpeed[i] = 175 + i * 9;
                rivalColor[i] = i % 3;
                rivalBehind[i] = false;
            }
        }

        /// <summary>What a gate gives, in steps: less and less.</summary>
        private int GateGives => Math.Max(8 * StepsASecond + 30, 14 * StepsASecond - gates * 24);

        protected override void Play()
        {
            if (gainSteps > 0) gainSteps--;
            if (passSteps > 0) passSteps--;
            for (int i = 0; i < Rivals; i++) if (!IsIntro) MoveRival(i);
            if (IsIntro)
            {
                if (Steps % 26 == 1) Say(Steps > 70 ? "go" : "ready");
                return;
            }

            bool can = time > 0 && spin == 0;
            offRoad = Math.Abs(x) > Half;
            int most = offRoad ? OnSnow : Top;
            if (can && Down(Keys.Down)) speed -= 6;
            else if (can && Down(Keys.Up)) speed += speed < most ? 1 + (Top - speed) / 80 : 0;
            else speed -= 1 + (time > 0 ? 0 : 2);
            if (speed > most) speed -= Math.Min(speed - most, 5);
            if (speed < 0) speed = 0;

            int steer = can ? (Down(Keys.Right) ? 1 : 0) - (Down(Keys.Left) ? 1 : 0) : 0;
            // It slides a little before it follows.
            drift += (steer * speed * 430 / Top - drift) / 7;
            int curve = Curves[way / Segment % Segments];
            x += drift - curve * speed / 88;
            turned += curve * speed / 64;
            x = Math.Max(-Half * 21 / 10, Math.Min(Half * 21 / 10, x));
            if (offRoad && speed > 60 && Clock % 9 == 0) Say("snow road");
            if (spin > 0) spin--;

            int before = way;
            way += speed;
            Score += way / (2 * Metre) - before / (2 * Metre);
            if (before / (GateEvery * Segment) != way / (GateEvery * Segment))
            {
                gained = GateGives;
                gainSteps = 100;
                gates++;
                time += gained;
                Score += 500;
                Say("gate");
            }

            Trees(before);
            MovePenguins(before);
            if (time > 0)
            {
                time--;
                if (time < 5 * StepsASecond && time % StepsASecond == 0) Say("hurry");
                return;
            }
            // Time is up: it rolls to a stand.
            if (speed == 0 && ++coast > 50) End();
        }

        private void Trees(int before)
        {
            // Whoever leaves the road far enough meets what stands there.
            if (Math.Abs(x) < Half * 145 / 100 || way / Segment == before / Segment) return;
            int at = way / Segment % Segments;
            if ((x > 0 ? RightThings : LeftThings)[at] is Thing.None or Thing.Pole) return;
            speed /= 5;
            x = Math.Sign(x) * Half * 125 / 100;
            drift = 0;
            Say("bump");
        }

        private void MovePenguins(int before)
        {
            for (int i = 0; i < Penguins; i++)
            {
                if (penguinAt[i] < 0)
                {
                    // More of them the further it goes
                    if (speed < 60 || Lot(Math.Max(36, 190 - gates * 9)) != 0) continue;
                    penguinAt[i] = way + (62 + Lot(30)) * Segment;
                    // Not where a gate gives other things to look at
                    if (penguinAt[i] / Segment % GateEvery < 5) { penguinAt[i] = -1; continue; }
                    penguinX[i] = (Lot(180) - 90) * Half / 100;
                    penguinGoes[i] = Lot(4) == 0 ? 0 : (Lot(2) == 0 ? 1 : -1) * (30 + Lot(50 + Math.Min(60, gates * 4)));
                    penguinFlies[i] = 0;
                    continue;
                }
                if (penguinFlies[i] > 0)
                {
                    penguinFlies[i]++;
                    penguinAt[i] += Math.Max(0, 330 - penguinFlies[i] * 3);
                    penguinX[i] += penguinGoes[i];
                    if (penguinFlies[i] > 110) penguinAt[i] = -1;
                    continue;
                }
                penguinX[i] += penguinGoes[i];
                if (Math.Abs(penguinX[i]) > Half * 12 / 10) penguinGoes[i] = -Math.Sign(penguinX[i]) * Math.Abs(penguinGoes[i]);
                if (penguinAt[i] < way - 3 * Metre) { penguinAt[i] = -1; continue; }
                if (penguinAt[i] > way + Metre || Math.Abs(penguinX[i] - x) > Half * 27 / 100) continue;
                penguinFlies[i] = 1;
                penguinGoes[i] = penguinX[i] >= x ? 260 : -260;
                speed = speed * 2 / 5;
                spin = 34;
                Say("penguin");
            }
        }

        private void MoveRival(int i)
        {
            rivalAt[i] += rivalSpeed[i];
            int ahead = rivalAt[i] - way;
            // They keep to their lane, with a little swing
            rivalX[i] += (Clock + i * 97) % 240 < 120 ? 9 : -9;
            if (ahead < -30 * Metre || ahead > 420 * Metre && rivalBehind[i])
            {
                rivalAt[i] = way + (90 + Lot(60)) * Segment;
                rivalX[i] = (Lot(130) - 65) * Half / 100;
                rivalSpeed[i] = 165 + Lot(60) + Math.Min(40, gates * 3);
                rivalColor[i] = Lot(3);
                rivalBehind[i] = false;
                return;
            }
            if (ahead < 0 && !rivalBehind[i])
            {
                rivalBehind[i] = true;
                passed++;
                passSteps = 50;
                Score += 100;
                Say("pass");
            }
            if (ahead > 0 && ahead < 3 * Metre && Math.Abs(rivalX[i] - x) < Half * 38 / 100 && speed > rivalSpeed[i])
            {
                speed = rivalSpeed[i] * 2 / 3;
                drift += x >= rivalX[i] ? 260 : -260;
                Say("bump");
            }
        }

        // ---- the road, the same for every race ----

        private enum Thing : byte { None, Pine, Crystal, Snowman, Igloo, Rock, Pole, ArrowLeft, ArrowRight }

        private static readonly int[] Curves = new int[Segments];           // sixteenths, to the right
        private static readonly float[] Rises = new float[Segments];        // metres
        private static readonly Thing[] LeftThings = new Thing[Segments], RightThings = new Thing[Segments];
        private static readonly float[] LeftAt = new float[Segments], RightAt = new float[Segments];

        static GlacierRacer()
        {
            uint lot = 20291229u;
            int Roll(int below)
            {
                lot ^= lot << 13;
                lot ^= lot >> 17;
                lot ^= lot << 5;
                return (int)(lot % (uint)below);
            }
            int at = 0;
            float height = 0f;
            void Add(int enter, int hold, int leave, int curve, float to)
            {
                int all = enter + hold + leave;
                float from = height;
                for (int i = 0; i < all && at < Segments; i++, at++)
                {
                    Curves[at] = i < enter ? curve * i / enter : i < enter + hold ? curve : curve * (all - i) / leave;
                    float t = (i + 1f) / all;
                    Rises[at] = from + (to - from) * t * t * (3f - 2f * t);
                }
                height = to;
            }
            Add(10, 40, 10, 0, 0f);
            while (at < Segments - 170)
            {
                int hard = at * 40 / Segments;
                int curve = Roll(5) == 0 ? 0 : (Roll(2) == 0 ? 1 : -1) * (26 + Roll(24 + hard));
                Add(18 + Roll(14), 14 + Roll(34), 18 + Roll(14), curve, Math.Max(-40f, Math.Min(40f, height + (Roll(2) == 0 ? 1 : -1) * (8 + Roll(26)))));
            }
            Add(30, Segments - at - 60 - 30, 30, 22, 0f);
            Add(20, 40, 20, 0, 0f);

            for (int i = 0; i < Segments; i++)
            {
                LeftAt[i] = RightAt[i] = 1f;
                foreach (bool right in new[] { false, true })
                {
                    var thing = Thing.None;
                    float beside = 1.5f + Roll(100) / 55f;
                    int roll = Roll(100);
                    if (i % 6 == 0) { thing = Thing.Pole; beside = 1.08f; }
                    else if (Math.Abs(Curves[i]) > 26 && i % 9 == 4 && right == Curves[i] < 0) { thing = Curves[i] > 0 ? Thing.ArrowRight : Thing.ArrowLeft; beside = 1.5f; }
                    else if (roll < 26) thing = Thing.Pine;
                    else if (roll < 33) thing = Thing.Crystal;
                    else if (roll < 36) thing = Thing.Rock;
                    else if (roll == 40) thing = Thing.Snowman;
                    else if (roll == 41) { thing = Thing.Igloo; beside += 0.5f; }
                    (right ? RightThings : LeftThings)[i] = thing;
                    (right ? RightAt : LeftAt)[i] = beside;
                }
            }
        }

        // ---- the picture ----

        private const int Horizon = 74, Seen = 110;
        private const float Focus = 112f, Eye = 4f, Back = 5.3f, HalfRoad = 6f, Bend = 0.0042f;

        /// <summary>The colours of an hour of the day.</summary>
        private struct Hour
        {
            public uint High, Low, Peaks, Caps, SnowA, SnowB, IceA, IceB, Edge, Line;
            public int Stars;

            public static Hour Between(Hour a, Hour b, int share) => new Hour
            {
                High = Canvas.Mix(a.High, b.High, share), Low = Canvas.Mix(a.Low, b.Low, share), Peaks = Canvas.Mix(a.Peaks, b.Peaks, share), Caps = Canvas.Mix(a.Caps, b.Caps, share),
                SnowA = Canvas.Mix(a.SnowA, b.SnowA, share), SnowB = Canvas.Mix(a.SnowB, b.SnowB, share), IceA = Canvas.Mix(a.IceA, b.IceA, share), IceB = Canvas.Mix(a.IceB, b.IceB, share),
                Edge = Canvas.Mix(a.Edge, b.Edge, share), Line = Canvas.Mix(a.Line, b.Line, share), Stars = a.Stars + (b.Stars - a.Stars) * share / 256,
            };
        }

        private static readonly Hour[] Hours =
        {
            new Hour { High = Canvas.Rgb(30, 104, 206), Low = Canvas.Rgb(196, 236, 255), Peaks = Canvas.Rgb(92, 142, 196), Caps = Canvas.Rgb(244, 250, 255), SnowA = Canvas.Rgb(240, 248, 255), SnowB = Canvas.Rgb(222, 236, 250), IceA = Canvas.Rgb(140, 196, 232), IceB = Canvas.Rgb(128, 186, 226), Edge = Canvas.Rgb(224, 52, 52), Line = Canvas.Rgb(250, 254, 255) },
            new Hour { High = Canvas.Rgb(66, 40, 126), Low = Canvas.Rgb(255, 158, 92), Peaks = Canvas.Rgb(98, 66, 128), Caps = Canvas.Rgb(255, 204, 176), SnowA = Canvas.Rgb(255, 222, 208), SnowB = Canvas.Rgb(240, 200, 200), IceA = Canvas.Rgb(176, 138, 190), IceB = Canvas.Rgb(162, 126, 182), Edge = Canvas.Rgb(214, 44, 62), Line = Canvas.Rgb(255, 236, 220) },
            new Hour { High = Canvas.Rgb(4, 8, 34), Low = Canvas.Rgb(24, 58, 112), Peaks = Canvas.Rgb(22, 38, 82), Caps = Canvas.Rgb(120, 160, 214), SnowA = Canvas.Rgb(110, 140, 196), SnowB = Canvas.Rgb(96, 124, 182), IceA = Canvas.Rgb(44, 78, 140), IceB = Canvas.Rgb(38, 68, 126), Edge = Canvas.Rgb(200, 40, 64), Line = Canvas.Rgb(190, 220, 255), Stars = 256 },
            new Hour { High = Canvas.Rgb(52, 84, 168), Low = Canvas.Rgb(255, 204, 214), Peaks = Canvas.Rgb(112, 118, 172), Caps = Canvas.Rgb(255, 228, 232), SnowA = Canvas.Rgb(246, 232, 244), SnowB = Canvas.Rgb(230, 214, 236), IceA = Canvas.Rgb(150, 172, 220), IceB = Canvas.Rgb(138, 160, 212), Edge = Canvas.Rgb(222, 50, 60), Line = Canvas.Rgb(255, 250, 252), Stars = 20 },
        };

        private Hour Light()
        {
            // Every hour lasts for three gates, and passes over into the next within a hundred segments.
            int long3 = 3 * GateEvery, at = way / Segment, hour = at / long3 % Hours.Length, into = at % long3;
            int share = Math.Max(0, (into - (long3 - 100)) * 256 / 100);
            return share == 0 ? Hours[hour] : Hour.Between(Hours[hour], Hours[(hour + 1) % Hours.Length], share);
        }

        private readonly float[] middle = new float[Seen + 1], row = new float[Seen + 1], size = new float[Seen + 1];
        private readonly int[] clip = new int[Seen + 1];

        private static float Peak(float x) => 13f + 9f * (float)Math.Sin(x * 0.031f) + 6f * (float)Math.Sin(x * 0.083f + 1.7f) + 3.5f * Math.Abs((float)Math.Sin(x * 0.19f + 0.4f)) + 1.6f * (float)Math.Sin(x * 0.61f);
        private static float Ridge(float x) => 5f + 3f * (float)Math.Sin(x * 0.047f + 2f) + 2f * (float)Math.Sin(x * 0.13f);

        private void DrawSky(Canvas to, Hour light, int horizon)
        {
            for (int y = 0; y < Height; y++) to.Fill(0, y, Width, 1, y < horizon ? Canvas.Mix(light.High, light.Low, y * 256 / Math.Max(1, horizon)) : light.Low);
            float shift = turned / 5200f;
            if (light.Stars > 0)
            {
                uint star = 4711u;
                for (int i = 0; i < 60; i++)
                {
                    star = star * 1103515245u + 12345u;
                    int sx = (int)((star >> 8) % 480) - (int)(shift * 0.6f) % 480, sy = (int)(star >> 20) % 56;
                    sx = ((sx % 480) + 480) % 480;
                    if (sx < Width) to.Tint(sx, sy, 1, 1, White, light.Stars * (90 + (int)(star >> 12) % 160) / 256);
                }
                // The northern lights
                if (light.Stars > 60)
                    for (int ax = 0; ax < Width; ax++)
                    {
                        float wave = 24f + 9f * (float)Math.Sin((ax + shift) * 0.026f + Clock * 0.006f) + 5f * (float)Math.Sin((ax + shift) * 0.071f - Clock * 0.011f);
                        int glow = (int)(light.Stars * (0.34f + 0.2f * (float)Math.Sin((ax + shift) * 0.11f + Clock * 0.02f)));
                        for (int k = 0; k < 22; k++) to.Tint(ax, (int)wave - k, 1, 1, k < 12 ? Canvas.Rgb(70, 240, 160) : Canvas.Rgb(150, 90, 230), glow * (22 - k) / 26);
                    }
            }
            else
            {
                int sunX = (int)(((168f - shift * 0.7f) % 480f + 480f) % 480f);
                to.Disc(sunX, horizon - 40, 9, Canvas.Mix(light.Low, White, 200));
                to.Disc(sunX, horizon - 40, 7, Canvas.Rgb(255, 250, 226));
            }
            for (int ax = 0; ax < Width; ax++)
            {
                float peak = Peak(ax + shift), before = Peak(ax + shift - 1.5f);
                int top = horizon - (int)peak;
                to.Fill(ax, top, 1, horizon - top + 24, Canvas.Mix(light.Peaks, light.Low, 60));
                // Snow on the peaks, more of it on the side of the sun
                int cap = (int)Math.Max(0f, (peak - 13f) * 0.55f + (peak > before ? 2.5f : 0f));
                to.Fill(ax, top, 1, cap, light.Caps);
                if (peak < before) to.Tint(ax, top + cap, 1, horizon - top, light.High, 46);
                int ridge = horizon - (int)Ridge((ax + shift * 2.1f) * 1.3f);
                to.Fill(ax, ridge, 1, horizon - ridge + 24, Canvas.Mix(light.SnowB, light.Peaks, 90));
            }
        }

        protected override void DrawPlay(Canvas to) => DrawRoad(to, true);

        private void DrawRoad(Canvas to, bool withMachine)
        {
            var light = Light();
            int first = way / Segment;
            float into = way % Segment / (float)Segment, across = x / (float)Half;
            // The camera hangs behind the machine, which is where the race is.
            float ground = Rises[first % Segments] + (Rises[(first + 1) % Segments] - Rises[first % Segments]) * into;
            float ahead = Rises[(first + 12) % Segments];
            int horizon = Horizon + (int)Math.Max(-13f, Math.Min(13f, (ahead - ground) * 1.1f));
            DrawSky(to, light, horizon);

            // Where the edges of the segments lie in the picture
            float bend = 0f, turn = -Curves[first % Segments] / 16f * Bend * into;
            for (int n = 0; n <= Seen; n++)
            {
                int s = (first + n) % Segments;
                float z = n * 4f - into * 4f + Back - 2.2f;
                if (z < 1.6f) z = 1.6f;
                float scale = Focus / z;
                float up = Rises[s] - ground;
                middle[n] = Width / 2f + (bend * 4f - across * HalfRoad * 0.92f) * scale;
                row[n] = horizon + (Eye - up) * scale;
                size[n] = scale;
                bend += turn;
                turn += Curves[s] / 16f * Bend;
            }
            int lowest = Height;
            for (int n = 0; n < Seen; n++)
            {
                clip[n] = lowest;
                float y0 = n == 0 ? Math.Max(Height, row[0]) : row[n], y1 = row[n + 1];
                int from = Math.Min(lowest, (int)Math.Ceiling(y0)), upTo = (int)Math.Ceiling(y1);
                if (upTo >= from) continue;
                int s = first + n, haze = Haze(n);
                bool even = s / 3 % 2 == 0;
                uint snow = Canvas.Mix(even ? light.SnowA : light.SnowB, light.Low, haze), ice = Canvas.Mix(even ? light.IceA : light.IceB, light.Low, haze);
                uint edge = Canvas.Mix(n > 46 ? Canvas.Mix(light.Edge, light.Line, 128) : even ? light.Edge : light.Line, light.Low, haze), line = Canvas.Mix(light.Line, light.Low, haze);
                for (int y = Math.Max(0, upTo); y < from; y++)
                {
                    float t = Math.Abs(y0 - y1) < 0.001f ? 0f : (row[n] - y - 0.5f) / (row[n] - y1);
                    float mid = middle[n] + (middle[n + 1] - middle[n]) * t, scale = size[n] + (size[n + 1] - size[n]) * t, half = HalfRoad * scale;
                    to.Fill(0, y, Width, 1, snow);
                    int l = Round(mid - half), r = Round(mid + half), rim = Math.Max(1, Round(half * 0.09f));
                    to.Fill(l - rim, y, r - l + 2 * rim, 1, edge);
                    to.Fill(l, y, r - l, 1, ice);
                    // The shine of the ice, and tracks along it
                    int shine = Round(mid - half * 0.42f);
                    to.Tint(shine, y, Math.Max(1, Round(half * 0.2f)), 1, White, 34);
                    to.Tint(Round(mid + half * 0.3f), y, Math.Max(1, Round(half * 0.1f)), 1, White, 24);
                    if (even && half > 8f) to.Fill(Round(mid - half * 0.018f), y, Math.Max(1, Round(half * 0.036f)), 1, line);
                    // A crack here and there
                    uint crack = (uint)(s * 2654435761u >> 7);
                    if (half > 22f && crack % 5 == 0) to.Fill(Round(mid + half * ((crack >> 4) % 160 / 100f - 0.8f) + (y & 1)), y, Math.Max(1, Round(half * 0.02f)), 1, Canvas.Mix(ice, White, 130));
                }
                lowest = Math.Min(lowest, Math.Max(0, upTo));
            }

            for (int n = Seen - 1; n >= 0; n--)
            {
                int s = first + n, at = s % Segments, haze = Haze(n);
                float foot = row[n];
                if (n > 0 || into < 0.3f)
                {
                    Stand(to, LeftThings[at], middle[n] - LeftAt[at] * HalfRoad * size[n], foot, size[n], clip[n], false, light, haze);
                    Stand(to, RightThings[at], middle[n] + RightAt[at] * HalfRoad * size[n], foot, size[n], clip[n], true, light, haze);
                    if (s % GateEvery == 0 && s > 0) Gate(to, middle[n], foot, size[n], clip[n], s / GateEvery, haze, light);
                }
                for (int i = 0; i < Rivals; i++)
                {
                    int far = rivalAt[i] - way + (int)(2.2f * Metre);
                    if (rivalAt[i] / Segment != s || far < 2 * Metre) continue;
                    Between(n, rivalAt[i] % Segment / (float)Segment, out float mid, out float low, out float scale);
                    float wide = 2.5f * scale;
                    to.DrawScaled(Machines[1 + rivalColor[i]], mid + rivalX[i] / (float)Half * HalfRoad * scale, low + (Clock / 4 % 2 == 0 ? 0f : scale * 0.03f), wide, clip[n], false, light.Low, haze);
                }
                for (int i = 0; i < Penguins; i++)
                {
                    if (penguinAt[i] < 0 || penguinAt[i] / Segment != s) continue;
                    Between(n, penguinAt[i] % Segment / (float)Segment, out float mid, out float low, out float scale);
                    float px = mid + penguinX[i] / (float)Half * HalfRoad * scale;
                    if (penguinFlies[i] > 0)
                    {
                        float t = Math.Min(1f, penguinFlies[i] / 60f), high = 3.2f * 4f * t * (1f - t);
                        to.DrawScaled(t < 1f ? Flying[Clock / 5 % 2] : Sliding, px, low - high * scale, 1.5f * scale, clip[n], penguinGoes[i] < 0, light.Low, haze);
                    }
                    else to.DrawScaled(Waddling[(Clock + i * 7) / 9 % 2], px, low, 0.95f * scale, clip[n], penguinGoes[i] < 0, light.Low, haze);
                }
            }
            if (!withMachine) return;
            DrawMachine(to);
            DrawDials(to);
        }

        private static int Round(float v) => (int)Math.Floor(v + 0.5f);

        private static int Haze(int n) => n < 40 ? 0 : Math.Min(230, (n - 40) * (n - 40) * 230 / ((Seen - 40) * (Seen - 40)));

        private void Between(int n, float t, out float mid, out float low, out float scale)
        {
            // Along the road the picture shrinks with the distance, so the distance is what gets shared out.
            float za = 1f / size[n], zb = 1f / size[n + 1];
            scale = 1f / (za + (zb - za) * t);
            float share = Math.Abs(size[n + 1] - size[n]) < 1e-5f ? t : (scale - size[n]) / (size[n + 1] - size[n]);
            mid = middle[n] + (middle[n + 1] - middle[n]) * share;
            low = row[n] + (row[n + 1] - row[n]) * share;
        }

        private static void Stand(Canvas to, Thing thing, float at, float foot, float scale, int below, bool right, Hour light, int haze)
        {
            switch (thing)
            {
                case Thing.Pine: to.DrawScaled(Pine, at, foot, 3.4f * scale, below, right, light.Low, haze + light.Stars / 4); break;
                case Thing.Crystal: to.DrawScaled(Crystal, at, foot, 2.6f * scale, below, right, light.Low, haze); break;
                case Thing.Snowman: to.DrawScaled(Snowman, at, foot, 1.9f * scale, below, right, light.Low, haze + light.Stars / 5); break;
                case Thing.Igloo: to.DrawScaled(Igloo, at, foot, 5.2f * scale, below, right, light.Low, haze + light.Stars / 5); break;
                case Thing.Rock: to.DrawScaled(Rock, at, foot, 2.4f * scale, below, right, light.Low, haze + light.Stars / 4); break;
                case Thing.Pole: if (scale > 0.9f) to.DrawScaled(Pole, at, foot, Math.Max(1f, 0.22f * scale), below, false, light.Low, haze); break;
                case Thing.ArrowLeft: to.DrawScaled(Arrow, at, foot, 2.7f * scale, below, true, light.Low, haze); break;
                case Thing.ArrowRight: to.DrawScaled(Arrow, at, foot, 2.7f * scale, below, false, light.Low, haze); break;
            }
        }

        private void Gate(Canvas to, float mid, float foot, float scale, int below, int number, int haze, Hour light)
        {
            float half = HalfRoad * 1.2f * scale, high = 6.4f * scale, beam = 1.9f * scale, post = Math.Max(1f, 0.6f * scale);
            uint gold = Canvas.Mix(Gold, light.Low, haze), blue = Canvas.Mix(Canvas.Rgb(22, 74, 172), light.Low, haze), white = Canvas.Mix(White, light.Low, haze), red = Canvas.Mix(Red, light.Low, haze);
            void Piece(float x0, float y0, float x1, float y1, uint color)
            {
                int a = Round(x0), b = Round(y0), c = Math.Max(a + 1, Round(x1)), d = Math.Min(below, Math.Max(b + 1, Round(y1)));
                if (d > b) to.Fill(a, b, c - a, d - b, color);
            }
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < 8; k++) Piece(mid + side * half - post, foot - high * (k + 1) / 8f, mid + side * half + post, foot - high * k / 8f, k % 2 == 0 ? red : white);
            Piece(mid - half - post, foot - high - beam, mid + half + post, foot - high, blue);
            Piece(mid - half - post, foot - high - beam, mid + half + post, foot - high - beam * 0.86f, gold);
            Piece(mid - half - post, foot - high - beam * 0.12f, mid + half + post, foot - high, gold);
            int letters = (int)(beam * 0.66f / 7f);
            if (letters < 1) return;
            string text = "GATE " + number;
            int y = Round(foot - high - beam / 2f - letters * 3.5f);
            if (y + letters * 7 < below) to.Text(text, Round(mid - Canvas.Wide(text, letters) / 2f), y, white, letters);
        }

        private void DrawMachine(Canvas to)
        {
            int steer = spin > 0 ? 0 : (Down(Keys.Right) ? 1 : 0) - (Down(Keys.Left) ? 1 : 0);
            int cx = Width / 2 + Round(x / (float)Half * HalfRoad * 0.08f * Focus / Back) + drift / 60, foot = 170 + (speed > 40 && Clock / 3 % 2 == 0 ? 1 : 0) + (offRoad && speed > 30 ? Clock % 3 - 1 : 0);
            // Its shadow, and what its scraper throws up
            to.Tint(cx - 27, foot - 3, 54, 5, Black, 90);
            if (speed > 90)
            {
                uint spray = 97u * (uint)Clock;
                for (int i = 0; i < 26; i++)
                {
                    spray = spray * 1103515245u + 12345u;
                    int side = i % 2 == 0 ? -1 : 1, out1 = (int)(spray >> 16) % 17;
                    to.Fill(cx + side * (20 + out1) - drift / 40, foot - 2 - (int)(spray >> 21) % (4 + out1 / (offRoad ? 1 : 2)), offRoad ? 2 : 1, offRoad ? 2 : 1, White);
                }
            }
            // It leans, and turns round itself when it has met a penguin.
            float lean = spin > 0 ? (float)Math.Sin(spin * 0.55f) * 7f : -drift / 75f;
            var body = Machines[0];
            for (int j = 0; j < body.Height; j++)
            {
                int push = Round(lean * (body.Height - j) / body.Height);
                for (int i = 0; i < body.Width; i++)
                {
                    uint dot = body[i, j];
                    if (dot != 0u) to.Dot(cx - body.Width / 2 + i + push, foot - body.Height + j, dot);
                }
            }
            if (steer != 0 && speed > 0) to.Fill(cx + steer * 24 - 2 + Round(lean * 0.3f), foot - 9, 4, 2, Canvas.Rgb(255, 190, 60));
        }

        private void DrawDials(Canvas to)
        {
            to.Tint(0, 0, Width, 21, Black, 92);
            to.Text("SCORE", 6, 3, Grey);
            to.Text(Score.ToString(), 6, 12, White);
            int left = (time + StepsASecond - 1) / StepsASecond;
            uint hurry = left <= 5 && time / 15 % 2 == 0 ? Red : Gold;
            to.Centred("TIME", 2, Grey);
            to.Centred(left.ToString(), 10, hurry, 2);
            to.Right(speed * 216 / 256 + " KMH", Width - 6, 3, White);
            to.Right("GATE " + gates, Width - 6, 12, Canvas.Rgb(150, 210, 255));
            if (Now != Phase.Play) return;
            if (IsIntro) to.Big(Steps > 70 ? "GO!" : Steps > 26 ? "SET" : "READY", 40, White, Gold, Canvas.Rgb(90, 20, 20), Black, 3);
            else if (gainSteps > 0) to.Big("+" + (gained / (float)StepsASecond).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " SEC", 34, White, Gold, Canvas.Rgb(20, 40, 110), Black, 2);
            else if (time <= 0) to.Big("TIME IS UP", 40, White, Canvas.Rgb(255, 150, 130), Canvas.Rgb(110, 10, 20), Black, 3);
            else if (passSteps > 0) to.Centred("PASSED! +100", 32, White);
            else if (offRoad && speed > 30 && Clock / 16 % 2 == 0) to.Centred("BACK ONTO THE ICE!", 32, Red);
        }

        protected override void DrawTitle(Canvas to)
        {
            // The road rolls by behind it.
            int kept = way, keptX = x, turnedBefore = turned;
            way = Clock * 90 % Lap;
            x = 0;
            turned = Clock * 40;
            DrawRoad(to, false);
            way = kept;
            x = keptX;
            turned = turnedBefore;
            to.Big("GLACIER", 12, White, Canvas.Rgb(120, 200, 255), Canvas.Rgb(12, 46, 122), Black, 4);
            to.Big("RACER", 45, Canvas.Rgb(255, 240, 160), Canvas.Rgb(255, 160, 40), Canvas.Rgb(120, 30, 14), Black, 4);
            to.Tint(28, 84, Width - 56, 78, Canvas.Rgb(6, 14, 40), 176);
            if (Clock / 300 % 2 == 0)
            {
                to.Draw(Waddling[Clock / 9 % 2], 44, 92);
                to.Text("MIND THE PENGUINS", 64, 96, White);
                to.Text("EVERY GATE  +TIME", 64, 112, Gold);
                to.Draw(Waddling[(Clock + 4) / 9 % 2], 180, 124, true);
                to.Text("STAY ON THE ICE", 64, 128, Canvas.Rgb(150, 210, 255));
            }
            else DrawBest(to, 87, Canvas.Rgb(150, 210, 255));
            DrawPress(to, 151);
        }

        // ---- drawings ----

        private static readonly Dictionary<char, uint> Paint = new Dictionary<char, uint>
        {
            ['k'] = Canvas.Rgb(22, 24, 36), ['K'] = Canvas.Rgb(52, 58, 80), ['w'] = Canvas.Rgb(250, 252, 255), ['s'] = Canvas.Rgb(200, 214, 232), ['o'] = Canvas.Rgb(255, 156, 32), ['O'] = Canvas.Rgb(214, 110, 16), ['r'] = Canvas.Rgb(224, 44, 48), ['R'] = Canvas.Rgb(150, 22, 34),
        };

        private static readonly Canvas.Drawing[] Waddling =
        {
            new Canvas.Drawing(Paint, "    kkkk    ", "   kkkkkk   ", "   kwkkwk   ", "   kkooko   ", "   krrrrk   ", "  krrrrrrk  ", " kkwwwwwwkk ", " kwwwwwwwwk ", "kKwwwwwwwwKk", "k kwwwwwwk k", "  kwwwwwwk  ", "  kswwwwsk  ", "   kssssk   ", "   oo  kk   ", "  ooo   oo  "),
            new Canvas.Drawing(Paint, "    kkkk    ", "   kkkkkk   ", "   kwkkwk   ", "   okookk   ", "   krrrrk   ", "  krrrrrrk  ", " kkwwwwwwkk ", "kkwwwwwwwwkk", "k wwwwwwww k", "  kwwwwwwk  ", "  kwwwwwwk  ", "  kswwwwsk  ", "   kssssk   ", "   kk  oo   ", "  oo   ooo  "),
        };
        private static readonly Canvas.Drawing[] Flying =
        {
            new Canvas.Drawing(Paint, " k        k ", " kk  kk  kk ", "  kkkkkkkk  ", "   kwkkwk   ", "   kkookk   ", "   krrrrk   ", "  kwwwwwwk  ", "  kwwwwwwk  ", "  kwwwwwwk  ", "   kwwwwk   ", "  oo    oo  ", " oo      oo "),
            new Canvas.Drawing(Paint, "  oo    oo  ", "   oo  oo   ", "   kwwwwk   ", "  kwwwwwwk  ", "  kwwwwwwk  ", "  kwwwwwwk  ", "   krrrrk   ", "   kkookk   ", "   kwkkwk   ", " kkkkkkkkkk ", "kk   kk   kk", "k          k"),
        };
        private static readonly Canvas.Drawing Sliding = new Canvas.Drawing(Paint, "                ", "      kkkkkk    ", "o  kkkkkkkkkkk  ", "ookkkkkkkkkkwkkk", "o kkwwwwwwrrkkoo", "   wwwwwwwwr kk ");

        private static readonly Canvas.Drawing Pine = new Canvas.Drawing(26, 36, c =>
        {
            uint dark = Canvas.Rgb(18, 74, 62), mid = Canvas.Rgb(32, 104, 80), snow = Canvas.Rgb(244, 250, 255), shade = Canvas.Rgb(190, 214, 236);
            c.Fill(11, 30, 4, 6, Canvas.Rgb(92, 58, 34));
            foreach (var (top, high, wide) in new[] { (14, 18, 13), (7, 16, 10), (0, 13, 7) })
                for (int y = 0; y < high; y++)
                {
                    int half = 1 + y * wide / high;
                    c.Fill(13 - half, top + y, half * 2, 1, y % 3 == 2 ? dark : mid);
                    c.Fill(13, top + y, half, 1, dark);
                    if (y > high - 5) for (int i = 13 - half; i < 13 + half; i++) if ((i * 7 + y * 5) % 4 != 0) c.Dot(i, top + y, i < 13 ? snow : shade);
                    if (y < 4) c.Fill(13 - half, top + y, half * 2, 1, snow);
                }
        });
        private static readonly Canvas.Drawing Crystal = new Canvas.Drawing(24, 26, c =>
        {
            uint light = Canvas.Rgb(214, 250, 255), mid = Canvas.Rgb(116, 212, 244), dark = Canvas.Rgb(48, 140, 208);
            foreach (var (foot, lean, high, wide) in new[] { (6, -3, 15, 3), (18, 4, 17, 3), (12, 0, 26, 5) })
                for (int y = 0; y < high; y++)
                {
                    int half = Math.Min(wide, 1 + y * wide / Math.Max(1, high / 3)), at = foot + lean * (high - y) / high;
                    c.Fill(at - half, 26 - high + y, half, 1, light);
                    c.Fill(at, 26 - high + y, half, 1, y % 7 == 3 ? light : mid);
                    c.Fill(at + half - 1, 26 - high + y, 1, 1, dark);
                }
        });
        private static readonly Canvas.Drawing Snowman = new Canvas.Drawing(18, 28, c =>
        {
            uint snow = Canvas.Rgb(250, 252, 255), shade = Canvas.Rgb(196, 214, 236), black = Canvas.Rgb(24, 24, 34);
            foreach (var (y, r) in new[] { (22, 6), (13, 5), (7, 4) }) { c.Disc(9, y, r, shade); c.Disc(8, y - 1, r - 1, snow); }
            c.Fill(4, 3, 10, 1, black); c.Fill(6, 0, 6, 3, black);
            c.Dot(7, 6, black); c.Dot(10, 6, black); c.Fill(8, 8, 4, 1, Canvas.Rgb(255, 140, 30));
            c.Fill(5, 10, 8, 2, Canvas.Rgb(220, 40, 50)); c.Fill(11, 12, 2, 4, Canvas.Rgb(220, 40, 50));
            c.Line(3, 14, 0, 9, Canvas.Rgb(100, 66, 40)); c.Line(14, 14, 17, 10, Canvas.Rgb(100, 66, 40));
        });
        private static readonly Canvas.Drawing Igloo = new Canvas.Drawing(38, 20, c =>
        {
            uint snow = Canvas.Rgb(246, 250, 255), line = Canvas.Rgb(172, 200, 228);
            for (int y = 0; y < 20; y++)
            {
                int half = (int)Math.Sqrt(Math.Max(0, 18 * 18 - (19 - y) * (19 - y) * 18 / 19 * 18 / 19));
                c.Fill(19 - half, y, half * 2, 1, y % 5 == 4 ? line : snow);
                if (y % 5 != 4) for (int i = 19 - half + (y / 5 % 2) * 4; i < 19 + half; i += 8) c.Dot(i, y, line);
            }
            c.Disc(12, 18, 5, line); c.Disc(12, 18, 4, Canvas.Rgb(20, 30, 60));
        });
        private static readonly Canvas.Drawing Rock = new Canvas.Drawing(22, 13, c =>
        {
            for (int y = 0; y < 13; y++)
            {
                int half = Math.Min(10, 4 + y);
                c.Fill(11 - half, y, half * 2, 1, Canvas.Rgb(104, 116, 144));
                c.Fill(11 + half / 3, y, half * 2 / 3, 1, Canvas.Rgb(66, 76, 104));
                if (y < 4) c.Fill(11 - half, y, half * 2 - 2, 1, Canvas.Rgb(244, 250, 255));
            }
        });
        private static readonly Canvas.Drawing Pole = new Canvas.Drawing(2, 16, c =>
        {
            for (int y = 0; y < 16; y++) c.Fill(0, y, 2, 1, y / 4 % 2 == 0 ? Canvas.Rgb(230, 44, 48) : Canvas.Rgb(250, 250, 250));
        });
        private static readonly Canvas.Drawing Arrow = new Canvas.Drawing(28, 26, c =>
        {
            c.Fill(5, 14, 2, 12, Canvas.Rgb(90, 98, 120)); c.Fill(21, 14, 2, 12, Canvas.Rgb(90, 98, 120));
            c.Fill(0, 0, 28, 15, Canvas.Rgb(250, 250, 250)); c.Fill(1, 1, 26, 13, Canvas.Rgb(226, 38, 44));
            for (int k = 0; k < 2; k++) for (int y = 0; y < 9; y++) c.Fill(5 + k * 10 + (y < 5 ? y : 8 - y) , 3 + y, 4, 1, Canvas.Rgb(255, 255, 255));
        });

        /// <summary>The resurfacers from behind: the own one, and three of the others.</summary>
        private static readonly Canvas.Drawing[] Machines =
        {
            Machine(Canvas.Rgb(30, 96, 214), Canvas.Rgb(16, 58, 150), Canvas.Rgb(92, 160, 255), Canvas.Rgb(228, 44, 48), "ICE"),
            Machine(Canvas.Rgb(212, 48, 44), Canvas.Rgb(140, 24, 32), Canvas.Rgb(255, 128, 110), Canvas.Rgb(250, 206, 60), "HOT"),
            Machine(Canvas.Rgb(38, 158, 84), Canvas.Rgb(20, 104, 60), Canvas.Rgb(120, 226, 150), Canvas.Rgb(250, 250, 250), "GO!"),
            Machine(Canvas.Rgb(136, 66, 190), Canvas.Rgb(86, 34, 136), Canvas.Rgb(200, 140, 250), Canvas.Rgb(80, 220, 240), "BRR"),
        };

        private static Canvas.Drawing Machine(uint body, uint dark, uint light, uint helmet, string says) => new Canvas.Drawing(50, 44, c =>
        {
            uint steel = Canvas.Rgb(176, 188, 208), steelDark = Canvas.Rgb(96, 106, 130), black = Canvas.Rgb(20, 20, 30);
            // Who drives it: a helmet, shoulders, arms at the wheel
            c.Fill(18, 8, 14, 8, Canvas.Rgb(48, 54, 78));
            c.Fill(15, 10, 20, 5, Canvas.Rgb(64, 72, 102));
            c.Disc(25, 5, 5, helmet);
            c.Fill(20, 5, 11, 2, Canvas.Rgb(255, 255, 255));
            c.Fill(22, 1, 3, 2, Canvas.Mix(helmet, Canvas.Rgb(255, 255, 255), 140));
            // Wheels
            c.Fill(4, 30, 9, 12, black); c.Fill(37, 30, 9, 12, black);
            for (int y = 31; y < 42; y += 3) { c.Fill(4, y, 9, 1, Canvas.Rgb(60, 60, 74)); c.Fill(37, y, 9, 1, Canvas.Rgb(60, 60, 74)); }
            // The snow tank, its lid, a white stripe
            c.Fill(5, 15, 40, 20, body);
            c.Fill(7, 13, 36, 2, light);
            c.Fill(5, 15, 40, 1, light);
            c.Fill(5, 15, 2, 20, light);
            c.Fill(42, 15, 3, 20, dark);
            c.Fill(5, 32, 40, 3, dark);
            c.Fill(7, 19, 35, 2, Canvas.Rgb(250, 252, 255));
            c.Fill(13, 23, 24, 9, dark);
            c.Text(says, 16, 24, Canvas.Rgb(255, 255, 255));
            c.Fill(7, 24, 4, 4, Canvas.Rgb(255, 60, 50)); c.Fill(8, 25, 2, 1, Canvas.Rgb(255, 190, 170));
            c.Fill(39, 24, 3, 4, Canvas.Rgb(255, 60, 50)); c.Fill(39, 25, 2, 1, Canvas.Rgb(255, 190, 170));
            // The scraper that makes the ice new
            c.Fill(0, 36, 50, 4, steel); c.Fill(0, 36, 50, 1, Canvas.Rgb(232, 240, 250)); c.Fill(0, 39, 50, 2, steelDark);
            c.Fill(10, 33, 3, 4, steelDark); c.Fill(37, 33, 3, 4, steelDark);
            c.Fill(1, 41, 48, 2, black);
        });

        // ---- for nobody at the machine ----

        /// <summary>What somebody would press who drives it fairly well.</summary>
        public static Keys Robot(GlacierRacer it)
        {
            var keys = Keys.Up;
            int curve = Curves[(it.way / Segment + 6) % Segments], aim = curve * Half / 160;
            // Round whoever is close ahead
            int ahead = int.MaxValue, at = 0, room = 0;
            for (int i = 0; i < Penguins; i++)
            {
                int far = it.penguinAt[i] - it.way;
                if (it.penguinAt[i] >= 0 && it.penguinFlies[i] == 0 && far > 0 && far < 34 * Segment && far < ahead) { ahead = far; at = it.penguinX[i] + it.penguinGoes[i] * 24; room = Half * 42 / 100; }
            }
            for (int i = 0; i < Rivals; i++)
            {
                int far = it.rivalAt[i] - it.way;
                if (far > 0 && far < 20 * Segment && far < ahead) { ahead = far; at = it.rivalX[i]; room = Half * 55 / 100; }
            }
            if (ahead != int.MaxValue && Math.Abs(at - it.x) < room) aim = at > 0 ? at - room * 3 / 2 : at + room * 3 / 2;
            if (it.x < aim - Half / 20) keys |= Keys.Right;
            else if (it.x > aim + Half / 20) keys |= Keys.Left;
            if (Math.Abs(it.x) > Half * 85 / 100 && it.speed > 200) keys = keys & ~Keys.Up | Keys.Down;
            return keys;
        }
    }
}

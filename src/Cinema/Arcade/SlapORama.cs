using System;
using System.Collections.Generic;

namespace WebsiteMOTD.Arcade
{
    /// <summary>
    /// A wall of ice blocks in front of a goal, and a stick that sends the puck back up. Hit with the heel it is a slap
    /// shot, and goes through the blocks instead of off them. Behind the wall waits a goalie.
    /// </summary>
    internal sealed class SlapORama : Game
    {
        private const int Left = 9, Right = Width - 9, Roof = 20, Floor = Height;
        private const int Across = 12, Rows = 8, BlockWide = 18, BlockHigh = 8, WallX = (Width - Across * BlockWide) / 2 + 0, WallY = 50;
        private const int StickY = 163, Pucks = 3, Falling = 4;
        private const int Goal = 58, GoalLeft = (Width - Goal) / 2;

        public SlapORama(int seed) : base(seed) { }

        public override string Name => "SLAP-O-RAMA";

        private readonly byte[] wall = new byte[Across * Rows];         // hits left; the colour comes from the row
        private readonly int[] shine = new int[Across * Rows];
        private readonly int[] px = new int[Pucks], py = new int[Pucks], vx = new int[Pucks], vy = new int[Pucks], slap = new int[Pucks];
        private readonly bool[] flies = new bool[Pucks];
        private readonly int[] extraX = new int[Falling], extraY = new int[Falling], extraKind = new int[Falling];
        private readonly int[] trail = new int[8];
        private int level, lives, left, stick, wide, slow, goalie, goalieX, keeperX, keeperWay, held, shake, cleared, lost, rally, slapSteps, goalSteps, pace, nextLife, trailAt;

        private enum Extra { Wide, Multi, Slow, Goalie }

        private int StickWide => wide > 0 ? 52 : 36;

        protected override void Begin()
        {
            lives = 3;
            level = 0;
            nextLife = 10000;
            goalie = 0;
            stick = Width / 2;
            keeperX = Width / 2;
            keeperWay = 1;
            NextWall();
        }

        private static readonly string[][] Walls =
        {
            new[] { "............", "111111111111", "111111111111", "111111111111", "111111111111", "111111111111", "............", "............" },
            new[] { "............", "1..111111..1", "11..1111..11", "111..11..111", "1111....1111", "111..11..111", "11..1111..11", "1..111111..1" },
            new[] { "....1111....", "..11111111..", ".1122112211.", ".1112112111.", ".1111221111.", "..11111111..", "...111111...", "...22..22..." },
            new[] { "222222222222", "1.1.1.1.1.1.", ".1.1.1.1.1.1", "1.1.1.1.1.1.", ".1.1.1.1.1.1", "1.1.1.1.1.1.", "111111111111", "............" },
            new[] { "111111111111", "1..........1", "1.22222222.1", "1.21111112.1", "1.21111112.1", "1.22222222.1", "1..........1", "111111111111" },
            new[] { "22..2222..22", "11.111111.11", "11.111111.11", "22.222222.22", "11.111111.11", "11.111111.11", "22.222222.22", "............" },
        };

        private void NextWall()
        {
            var rows = Walls[level % Walls.Length];
            level++;
            left = 0;
            for (int i = 0; i < wall.Length; i++)
            {
                char c = rows[i / Across][i % Across];
                wall[i] = (byte)(c == '.' ? 0 : c - '0');
                shine[i] = 0;
                if (wall[i] > 0) left++;
            }
            for (int i = 0; i < Falling; i++) extraY[i] = -1;
            wide = slow = cleared = 0;
            Serve();
        }

        private void Serve()
        {
            for (int i = 0; i < Pucks; i++) flies[i] = false;
            held = 1;
            rally = 0;
            pace = 440 + Math.Min(260, (level - 1) * 45);
            lost = 0;
        }

        // How far to the side and up for each of 17 places on the stick, in 1/256, from the one end to the other
        private static readonly int[] Side = { -222, -204, -181, -154, -128, -100, -71, -40, 0, 40, 71, 100, 128, 154, 181, 204, 222 };
        private static readonly int[] Upward = { -128, -154, -181, -204, -222, -236, -246, -253, -256, -253, -246, -236, -222, -204, -181, -154, -128 };

        private int Pace(int i) => (slow > 0 ? pace * 5 / 8 : pace) * (slap[i] > 0 ? 3 : 2) / 2;

        private void Send(int i, int place)
        {
            place = Math.Max(0, Math.Min(16, place));
            // Straight up for ever would be dull.
            if (place == 8) place = Lot(2) == 0 ? 7 : 9;
            vx[i] = Side[place];
            vy[i] = Upward[place];
        }

        protected override void Play()
        {
            if (shake > 0) shake--;
            if (slapSteps > 0) slapSteps--;
            if (goalSteps > 0) goalSteps--;
            for (int i = 0; i < shine.Length; i++) if (shine[i] > 0) shine[i]--;
            keeperX += keeperWay * (Clock % 2);
            if (keeperX <= GoalLeft + 12) keeperWay = 1;
            else if (keeperX >= GoalLeft + Goal - 12) keeperWay = -1;
            if (cleared > 0)
            {
                if (--cleared == 0) NextWall();
                return;
            }
            if (lost > 0)
            {
                if (--lost > 0) return;
                if (lives == 0) { End(); return; }
                Serve();
            }
            int half = StickWide / 2;
            if (Down(Keys.Left)) stick -= 4;
            if (Down(Keys.Right)) stick += 4;
            stick = Math.Max(Left + half, Math.Min(Right - half, stick));
            if (wide > 0) wide--;
            if (slow > 0) slow--;

            if (held > 0)
            {
                held++;
                flies[0] = false;
                px[0] = (stick + 4) * Part;
                py[0] = (StickY - 4) * Part;
                slap[0] = 0;
                if (!IsIntro && (Pressed(Keys.Fire) || held > 600))
                {
                    held = 0;
                    flies[0] = true;
                    Send(0, 5 + Lot(7));
                    Say("shoot");
                }
            }
            else
            {
                int flying = 0;
                for (int i = 0; i < Pucks; i++) if (flies[i]) { Fly(i); if (flies[i]) flying++; }
                if (Clock % 2 == 0) { trailAt = (trailAt + 1) % trail.Length; }
                if (flying == 0 && cleared == 0)
                {
                    lives--;
                    lost = 70;
                    wide = slow = 0;
                    for (int i = 0; i < Falling; i++) extraY[i] = -1;
                    Say("dead");
                }
            }
            Extras(half);
            if (goalie > 0) MoveGoalie();
            if (Score >= nextLife)
            {
                nextLife += 15000;
                lives = Math.Min(6, lives + 1);
                Say("extra");
            }
        }

        private void Fly(int i)
        {
            int far = Pace(i);
            // In pieces of a dot at most, first across, then up or down
            int pieces = far / 220 + 1;
            for (int k = 0; k < pieces && flies[i]; k++)
            {
                int dx = vx[i] * far / Part / pieces, dy = vy[i] * far / Part / pieces;
                px[i] += dx;
                int hit;
                int x = px[i] / Part, y = py[i] / Part;
                if (x < Left + 3) { px[i] = (Left + 3) * Part; vx[i] = Math.Abs(vx[i]); Say("board"); }
                else if (x > Right - 3) { px[i] = (Right - 3) * Part; vx[i] = -Math.Abs(vx[i]); Say("board"); }
                else if (Meets(x + (dx > 0 ? 3 : -3), y, out hit)) { if (Strike(i, hit)) { vx[i] = -vx[i]; px[i] -= 2 * dx; } }
                py[i] += dy;
                x = px[i] / Part;
                y = py[i] / Part;
                if (dy < 0 && Meets(x, y - 2, out hit) || dy > 0 && Meets(x, y + 2, out hit)) { if (Strike(i, hit)) { vy[i] = -vy[i]; py[i] -= 2 * dy; } }
                if (cleared > 0) return;
                if (y < Roof + 3) AtTheTop(i, x);
                else if (dy > 0 && y >= StickY - 3 && y <= StickY + 4) AtTheStick(i, x);
                if (dy > 0 && goalie > 0 && y >= Floor - 9 && y < Floor && Math.Abs(x - goalieX) < 15)
                {
                    goalie--;
                    vy[i] = -Math.Abs(vy[i]);
                    Say("save");
                }
                if (y > Floor + 4) flies[i] = false;
            }
        }

        private void AtTheTop(int i, int x)
        {
            bool inGoal = x > GoalLeft + 2 && x < GoalLeft + Goal - 2;
            if (inGoal && Math.Abs(x - keeperX) > 10)
            {
                // In the net. It comes back from the middle, slowly.
                Score += 500;
                goalSteps = 90;
                shake = 10;
                px[i] = Width / 2 * Part;
                py[i] = (Roof + 8) * Part;
                vx[i] = Side[6 + Lot(5)];
                vy[i] = Math.Abs(Upward[8]);
                slap[i] = 0;
                Say("goal");
                return;
            }
            py[i] = (Roof + 3) * Part;
            vy[i] = Math.Abs(vy[i]);
            Say(inGoal ? "save" : "board");
        }

        private void AtTheStick(int i, int x)
        {
            int half = StickWide / 2, off = x - stick;
            if (Math.Abs(off) > half + 3) return;
            py[i] = (StickY - 4) * Part;
            rally++;
            if (rally % 6 == 0) pace = Math.Min(900, pace + 26);
            // The blade is at the right end, the heel where it meets the shaft.
            bool heel = IsHeel(off, half);
            slap[i] = heel ? 5 : 0;
            Send(i, heel ? 8 + Math.Sign(vx[i] == 0 ? 1 : vx[i]) * (1 + Lot(4)) : (off + half + 3) * 16 / (StickWide + 6));
            if (heel)
            {
                slapSteps = 40;
                shake = 7;
                Say("slap");
            }
            else Say("stick");
        }

        private static int HeelAt(int half) => half - 13;
        private static bool IsHeel(int off, int half) => Math.Abs(off - HeelAt(half)) <= 3;

        private bool Meets(int x, int y, out int hit)
        {
            hit = 0;
            int dx = x - WallX, dy = y - WallY;
            if (dx < 0 || dy < 0) return false;
            int column = dx / BlockWide, row = dy / BlockHigh;
            if (column >= Across || row >= Rows) return false;
            hit = row * Across + column;
            return wall[hit] > 0;
        }

        /// <summary>A block is hit. True if the puck comes back from it.</summary>
        private bool Strike(int i, int hit)
        {
            bool through = slap[i] > 0;
            wall[hit] = through ? (byte)0 : (byte)(wall[hit] - 1);
            shine[hit] = 10;
            if (wall[hit] > 0)
            {
                Say("board");
                Score += 10;
                return true;
            }
            left--;
            int row = hit / Across;
            Score += (Rows - row) * 10 + (through ? 40 : 0);
            Say("block " + row % 8);
            if (through) { slap[i]--; shake = Math.Max(shake, 3); }
            if (left == 0)
            {
                cleared = 100;
                Score += 1000;
                Say("clear");
                return !through;
            }
            if (Lot(8) == 0) Drop(hit);
            return !through;
        }

        private void Drop(int hit)
        {
            for (int k = 0; k < Falling; k++)
            {
                if (extraY[k] >= 0) continue;
                extraX[k] = WallX + hit % Across * BlockWide + BlockWide / 2;
                extraY[k] = (WallY + hit / Across * BlockHigh) * 2;
                extraKind[k] = Lot(4);
                return;
            }
        }

        private void Extras(int half)
        {
            for (int k = 0; k < Falling; k++)
            {
                if (extraY[k] < 0) continue;
                extraY[k] += 2;
                int y = extraY[k] / 2;
                if (y > Floor) { extraY[k] = -1; continue; }
                if (y < StickY - 7 || y > StickY + 6 || Math.Abs(extraX[k] - stick) > half + 7) continue;
                extraY[k] = -1;
                Score += 50;
                Say("extra");
                switch ((Extra)extraKind[k])
                {
                    case Extra.Wide: wide = 18 * StepsASecond; break;
                    case Extra.Slow: slow = 12 * StepsASecond; break;
                    case Extra.Goalie: goalie = Math.Min(3, goalie + 1); goalieX = stick; break;
                    case Extra.Multi:
                        int from = -1;
                        for (int i = 0; i < Pucks; i++) if (flies[i]) { from = i; break; }
                        if (from < 0) break;
                        for (int i = 0, n = 0; i < Pucks; i++)
                        {
                            if (flies[i]) continue;
                            flies[i] = true;
                            px[i] = px[from];
                            py[i] = py[from];
                            slap[i] = 0;
                            Send(i, n++ == 0 ? 4 : 12);
                        }
                        break;
                }
            }
        }

        private void MoveGoalie()
        {
            // He follows the puck that comes down next.
            int lowest = -1;
            for (int i = 0; i < Pucks; i++) if (flies[i] && vy[i] > 0 && (lowest < 0 || py[i] > py[lowest])) lowest = i;
            int aim = lowest < 0 ? stick : px[lowest] / Part;
            goalieX += Math.Max(-4, Math.Min(4, aim - goalieX));
            goalieX = Math.Max(Left + 12, Math.Min(Right - 12, goalieX));
        }

        // ---- the picture ----

        private static readonly uint[] Colors = { Canvas.Rgb(236, 52, 60), Canvas.Rgb(250, 122, 36), Canvas.Rgb(252, 196, 44), Canvas.Rgb(92, 200, 82), Canvas.Rgb(48, 176, 220), Canvas.Rgb(74, 108, 232), Canvas.Rgb(152, 84, 224), Canvas.Rgb(236, 96, 176) };
        private static readonly uint[] ExtraColors = { Canvas.Rgb(58, 190, 90), Canvas.Rgb(230, 60, 160), Canvas.Rgb(60, 140, 240), Canvas.Rgb(240, 150, 40) };
        private const string ExtraLetters = "WMSG";
        private static readonly string[] ExtraNames = { "WIDE STICK", "TWO MORE PUCKS", "SLOW PUCK", "A GOALIE" };

        private static readonly Dictionary<char, uint> Paint = new Dictionary<char, uint>
        {
            ['w'] = Canvas.Rgb(250, 252, 255), ['s'] = Canvas.Rgb(186, 196, 214), ['k'] = Canvas.Rgb(26, 26, 36), ['r'] = Canvas.Rgb(214, 36, 46), ['R'] = Canvas.Rgb(140, 18, 32), ['y'] = Canvas.Rgb(255, 208, 72), ['n'] = Canvas.Rgb(150, 98, 50), ['b'] = Canvas.Rgb(40, 84, 200),
        };
        private static readonly Canvas.Drawing Keeper = new Canvas.Drawing(Paint,
            "        rrrrr         ", "       rrrrrrr        ", "       wkwkwkw        ", "       wwkwkww        ", "   rrrrrrrrrrrrrr     ", "wwwrrrrwwwwwwrrrrnn   ", "wwwwrrrwrrrrwrrrnnnn  ", "wwwwrrrwwwwwwrrrnnnn n", " ww rrrrrrrrrrrr nn n ", "   wwwww  wwwwww   n  ", "   wwwww  wwwwww kkk  ", "   wwwww  wwwwww      ");
        private static readonly Canvas.Drawing Puck = new Canvas.Drawing(Paint, " kkkk ", "ksssskk", "kkkkkkk", "kkkkkkk", " kkkkk ");

        private void DrawRink(Canvas to)
        {
            uint a = Canvas.Rgb(38, 16, 62), b = Canvas.Rgb(92, 22, 52);
            for (int y = 0; y < Height; y++) to.Fill(0, y, Width, 1, Canvas.Mix(a, b, y * 256 / Height));
            // Rays out of the goal, as on the side of the machine
            for (int y = Roof; y < Height; y++)
                for (int x = Left; x < Right; x++)
                {
                    int dx = x - Width / 2, dy = y + 30;
                    if (((dx * 14 / dy + 200 + Clock / 40) & 1) == 0) to.Tint(x, y, 1, 1, Canvas.Rgb(255, 150, 60), 22);
                }
        }

        private void DrawGoal(Canvas to)
        {
            to.Fill(GoalLeft, Roof - 1, Goal, 16, Canvas.Rgb(24, 10, 34));
            for (int x = GoalLeft; x < GoalLeft + Goal; x++) for (int y = Roof - 1; y < Roof + 15; y++) if ((x + y) % 5 == 0 || (x - y + 100) % 5 == 0) to.Dot(x, y, Canvas.Rgb(132, 128, 160));
            to.Fill(GoalLeft - 2, Roof - 2, 2, 17, Red);
            to.Fill(GoalLeft + Goal, Roof - 2, 2, 17, Red);
            to.Fill(GoalLeft - 2, Roof - 3, Goal + 4, 2, Red);
            to.Draw(Keeper, keeperX - 11, Roof + 3, keeperWay < 0);
        }

        private void DrawBlock(Canvas to, int x, int y, uint color, bool hard, bool lit)
        {
            int w = BlockWide - 1, h = BlockHigh - 1;
            uint light = Canvas.Mix(color, White, 120), dark = Canvas.Mix(color, Black, 110);
            to.Fill(x, y, w, h, lit ? White : color);
            if (lit) return;
            to.Fill(x, y, w, 1, light);
            to.Fill(x, y, 1, h, light);
            to.Fill(x, y + h - 1, w, 1, dark);
            to.Fill(x + w - 1, y, 1, h, dark);
            to.Dot(x + 3, y + 2, White);
            to.Dot(x + 4, y + 2, White);
            if (!hard) return;
            // Two hits: a frame of steel
            to.Frame(x, y, w, h, Canvas.Rgb(206, 214, 230));
            foreach (int i in new[] { 2, w - 3 }) to.Dot(x + i, y + h / 2, Canvas.Rgb(255, 255, 255));
        }

        private void DrawStick(Canvas to)
        {
            int half = StickWide / 2, heel = stick + HeelAt(half), l = stick - half, r = stick + half;
            uint wood = Canvas.Rgb(232, 178, 96), woodLight = Canvas.Rgb(255, 222, 158), woodDark = Canvas.Rgb(150, 98, 44), tape = Canvas.Rgb(28, 28, 38);
            to.Tint(l, StickY + 6, StickWide, 3, Black, 90);
            // The shaft with its grip, the heel in red, the blade in tape
            to.Fill(l, StickY, heel - l, 4, wood);
            to.Fill(l, StickY, heel - l, 1, woodLight);
            to.Fill(l, StickY + 3, heel - l, 1, woodDark);
            to.Fill(l, StickY - 1, 6, 6, tape);
            to.Fill(l + 1, StickY - 1, 1, 6, Canvas.Rgb(90, 90, 110));
            to.Fill(l + 4, StickY - 1, 1, 6, Canvas.Rgb(90, 90, 110));
            uint hot = slapSteps > 0 && Clock / 3 % 2 == 0 ? White : Canvas.Rgb(240, 44, 52);
            to.Fill(heel - 3, StickY - 1, 7, 7, hot);
            to.Fill(heel - 3, StickY - 1, 7, 1, Canvas.Rgb(255, 170, 160));
            to.Fill(heel + 4, StickY, r - heel - 4, 6, tape);
            for (int x = heel + 5; x < r; x += 3) to.Fill(x, StickY, 1, 6, Canvas.Rgb(78, 80, 100));
            to.Fill(r - 1, StickY + 1, 1, 4, woodLight);
        }

        protected override void DrawPlay(Canvas to)
        {
            DrawRink(to);
            DrawGoal(to);
            int jolt = shake > 0 ? Clock % 2 * 2 - 1 : 0;
            for (int i = 0; i < wall.Length; i++)
            {
                int x = WallX + i % Across * BlockWide, y = WallY + i / Across * BlockHigh + jolt;
                if (wall[i] > 0) DrawBlock(to, x, y, Colors[i / Across], wall[i] > 1, shine[i] > 5);
                else if (shine[i] > 0)
                {
                    // Splinters
                    int t = 10 - shine[i];
                    for (int k = 0; k < 6; k++) to.Fill(x + BlockWide / 2 + (k % 3 - 1) * (3 + t), y + 3 + (k / 3 * 2 - 1) * (1 + t / 2) + t * t / 14, 2, 2, k % 2 == 0 ? White : Colors[i / Across]);
                }
            }
            // The boards round the rink
            to.Fill(0, Roof - 3, Left, Height, Canvas.Rgb(236, 240, 248));
            to.Fill(Right, Roof - 3, Left, Height, Canvas.Rgb(236, 240, 248));
            to.Fill(Left - 2, Roof - 3, 2, Height, Canvas.Rgb(250, 200, 50));
            to.Fill(Right, Roof - 3, 2, Height, Canvas.Rgb(250, 200, 50));
            to.Fill(0, Roof - 3, GoalLeft - 2, 3, Canvas.Rgb(236, 240, 248));
            to.Fill(GoalLeft + Goal + 2, Roof - 3, Width, 3, Canvas.Rgb(236, 240, 248));
            to.Fill(0, 0, Width, Roof - 3, Canvas.Rgb(20, 8, 26));
            to.Text("SCORE " + Score, 6, 5, White);
            to.Centred("WALL " + level, 5, Gold);
            for (int i = 0; i < lives - (held > 0 || lost > 0 ? 0 : 1) && i < 6; i++) to.Draw(Puck, Width - 13 - i * 10, 6);
            if (lives > 0) for (int i = 0; i < Math.Min(6, lives); i++) to.Frame(Width - 14 - i * 10, 5, 9, 7, Canvas.Rgb(90, 70, 110));

            for (int k = 0; k < Falling; k++)
            {
                if (extraY[k] < 0) continue;
                int x = extraX[k], y = extraY[k] / 2, kind = extraKind[k];
                to.Fill(x - 7, y - 5, 14, 11, White);
                to.Fill(x - 6, y - 4, 12, 9, ExtraColors[kind]);
                to.Text(ExtraLetters[kind].ToString(), x - 3, y - 3, White);
            }
            if (goalie > 0)
            {
                to.Draw(Keeper, goalieX - 11, Height - 11);
                for (int i = 1; i < goalie; i++) to.Fill(goalieX - 11 + i * 5, Height - 2, 3, 2, Gold);
            }
            if (lost == 0 || lost / 6 % 2 == 0) DrawStick(to);
            for (int i = 0; i < Pucks; i++)
            {
                if (!flies[i] && !(i == 0 && held > 0)) continue;
                int x = px[i] / Part, y = py[i] / Part;
                if (slap[i] > 0)
                    for (int k = 6; k > 0; k--)
                    {
                        int tx = x - vx[i] * k * 3 / Part, ty = y - vy[i] * k * 3 / Part;
                        to.Disc(tx, ty, k > 4 ? 1 : k > 2 ? 2 : 3, k > 4 ? Canvas.Rgb(150, 40, 30) : k > 2 ? Canvas.Rgb(240, 96, 30) : Canvas.Rgb(255, 208, 80));
                    }
                else if (flies[i]) for (int k = 3; k > 0; k--) to.Tint(x - 2 - vx[i] * k * 3 / Part, y - 2 - vy[i] * k * 3 / Part, 5, 4, Black, 70 / k);
                uint rim = slap[i] > 0 ? Canvas.Rgb(255, 230, 140) : Canvas.Rgb(224, 230, 242);
                to.Fill(x - 3, y - 3, 7, 7, rim);
                to.Fill(x - 4, y - 2, 9, 5, rim);
                to.Draw(Puck, x - 3, y - 2);
            }
            if (Now != Phase.Play) return;
            if (cleared > 0)
            {
                to.Big("WALL DOWN!", 84, White, Gold, Canvas.Rgb(120, 14, 24), Black, 3);
                to.Centred("+1000", 112, White);
            }
            else if (goalSteps > 0) to.Big("GOAL! +500", 124, White, Canvas.Rgb(255, 120, 100), Canvas.Rgb(120, 10, 24), Black, 2);
            else if (slapSteps > 12) to.Big("SLAP!", 122, Canvas.Rgb(255, 244, 150), Canvas.Rgb(255, 120, 30), Canvas.Rgb(120, 14, 24), Black, 3);
            else if (held > 0 && !IsIntro && held / 24 % 3 != 2) to.Centred("SPACE LETS THE PUCK GO", 138, White);
            else if (held > 0 && IsIntro) to.Centred("BREAK DOWN THE WALL", 138, Gold);
        }

        protected override void DrawTitle(Canvas to)
        {
            DrawRink(to);
            for (int i = 0; i < Across * 2; i++) DrawBlock(to, WallX + i % Across * BlockWide, 2 + i / Across * BlockHigh, Colors[(i + Clock / 20) % 8], false, false);
            to.Big("SLAP-O-RAMA", 27, Canvas.Rgb(255, 246, 170), Canvas.Rgb(255, 112, 30), Canvas.Rgb(120, 10, 26), Black, 3);
            if (Clock / 300 % 2 == 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    int y = 60 + i * 15;
                    to.Fill(62, y - 2, 14, 11, White);
                    to.Fill(63, y - 1, 12, 9, ExtraColors[i]);
                    to.Text(ExtraLetters[i].ToString(), 66, y, White);
                    to.Text(ExtraNames[i], 84, y, White);
                }
                to.Centred("HIT IT WITH THE RED HEEL!", 124, Gold);
            }
            else DrawBest(to, 62, Gold);
            DrawPress(to, 141);
            int kept = stick, keptWide = wide;
            stick = Width / 2 + Sway(Clock);
            wide = 1;
            DrawStick(to);
            stick = kept;
            wide = keptWide;
        }

        private static int Sway(int clock) => (int)(Math.Sin(clock * 0.02) * 60);

        // ---- for nobody at the machine ----

        /// <summary>What somebody would press who plays it fairly well.</summary>
        public static Keys Robot(SlapORama it)
        {
            if (it.held > 0) return it.held % 60 > 50 ? Keys.Fire : Keys.None;
            int lowest = -1;
            for (int i = 0; i < Pucks; i++) if (it.flies[i] && it.vy[i] > 0 && (lowest < 0 || it.py[i] > it.py[lowest])) lowest = i;
            int half = it.StickWide / 2, aim = Width / 2;
            if (lowest >= 0)
            {
                int down = (StickY - it.py[lowest] / Part) * it.vx[lowest] / Math.Max(1, it.vy[lowest]), x = it.px[lowest] / Part + down;
                if (x < Left) x = 2 * Left - x;
                if (x > Right) x = 2 * Right - x;
                aim = x - (it.rally % 3 == 0 ? HeelAt(half) : it.rally % 5 * 5 - 10);
            }
            return it.stick < aim - 3 ? Keys.Right : it.stick > aim + 3 ? Keys.Left : Keys.None;
        }
    }
}

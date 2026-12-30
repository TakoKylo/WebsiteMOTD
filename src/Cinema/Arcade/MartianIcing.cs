using System;
using System.Collections.Generic;

namespace WebsiteMOTD.Arcade
{
    /// <summary>
    /// They come down the ice in rows, faster and faster, and the goalie shoots pucks at them from behind walls of
    /// snow that melt.
    /// </summary>
    internal sealed class MartianIcing : Game
    {
        private const int Across = 9, Rows = 5, StepX = 18, StepY = 13;
        private const int Ice = 158, ManY = Ice - 11, Walls = 4, WallWide = 24, WallHigh = 13, WallY = 128;
        private const int Bombs = 4;

        public MartianIcing(int seed) : base(seed) { }

        public override string Name => "MARTIAN ICING";

        private readonly bool[] alive = new bool[Across * Rows];
        private readonly bool[] snow = new bool[Walls * WallWide * WallHigh];
        private readonly int[] bombX = new int[Bombs], bombY = new int[Bombs];
        private int left, wave, lives, nextLife;
        private int groupX, groupY, way, wait, pose, tone;
        private int manX, puckX, puckY, dead, cleared;
        private int saucerX, saucerWay, saucerWait, gainX, gainY, gain, gainSteps;
        private int burstX, burstY, burstSteps;
        private uint burstColor;

        protected override void Begin()
        {
            lives = 3;
            wave = 0;
            nextLife = 1500;
            manX = Width / 2 - 7;
            NextWave();
        }

        private void NextWave()
        {
            wave++;
            for (int i = 0; i < alive.Length; i++) alive[i] = true;
            left = alive.Length;
            groupX = 30;
            groupY = 26 + Math.Min(5, wave - 1) * 6;
            way = 1;
            wait = 40;
            puckY = -1;
            cleared = 0;
            saucerX = -100;
            saucerWait = 500 + Lot(500);
            for (int i = 0; i < Bombs; i++) bombY[i] = -1;
            for (int w = 0; w < Walls; w++)
                for (int y = 0; y < WallHigh; y++)
                    for (int x = 0; x < WallWide; x++)
                    {
                        // A heap with round shoulders and a hollow to stand in
                        int fromEdge = Math.Min(x, WallWide - 1 - x);
                        bool round = y < 4 && fromEdge < 4 - y, hollow = y > WallHigh - 5 && Math.Abs(x * 2 - WallWide + 1) < 9 + (y - WallHigh + 5) * 2;
                        snow[(w * WallHigh + y) * WallWide + x] = !round && !hollow;
                    }
        }

        private static int WallX(int w) => 24 + w * 56;

        private static int Worth(int row) => row == 0 ? 30 : row < 3 ? 20 : 10;

        protected override void Play()
        {
            if (gainSteps > 0) gainSteps--;
            if (burstSteps > 0) burstSteps--;
            if (dead > 0)
            {
                if (--dead > 0) return;
                if (lives == 0) { End(); return; }
                manX = Width / 2 - 7;
                for (int i = 0; i < Bombs; i++) bombY[i] = -1;
            }
            if (cleared > 0)
            {
                if (--cleared == 0) NextWave();
                return;
            }

            if (Down(Keys.Left)) manX = Math.Max(4, manX - 2);
            if (Down(Keys.Right)) manX = Math.Min(Width - 19, manX + 2);
            if (IsIntro && wave == 1) return;
            if (Down(Keys.Fire) && puckY < 0)
            {
                puckX = manX + 7;
                puckY = ManY - 2;
                Say("shoot");
            }
            MovePuck();
            March();
            DropBombs();
            Saucer();
            if (Clock % 34 == 0) Melt();
            if (Score >= nextLife)
            {
                nextLife += 2500;
                lives = Math.Min(5, lives + 1);
                Say("extra");
            }
        }

        private void MovePuck()
        {
            if (puckY < 0) return;
            for (int i = 0; i < 4 && puckY >= 0; i++)
            {
                puckY--;
                if (puckY < 14) { puckY = -1; return; }
                if (HitsSnow(puckX, puckY, -1)) { puckY = -1; return; }
                for (int k = 0; k < Bombs; k++)
                    if (bombY[k] >= 0 && Math.Abs(bombX[k] - puckX) < 3 && Math.Abs(bombY[k] - puckY) < 4)
                    {
                        bombY[k] = -1;
                        puckY = -1;
                        Say("tick");
                        return;
                    }
                if (saucerX > -50 && puckY < 24 && puckX >= saucerX && puckX < saucerX + 17)
                {
                    Gain(150, saucerX + 8, 20, Red);
                    saucerX = -100;
                    saucerWait = 700 + Lot(700);
                    puckY = -1;
                    Say("saucer hit");
                    return;
                }
                int dx = puckX - groupX, dy = puckY - groupY;
                if (dx < 0 || dy < 0 || dx >= Across * StepX || dy >= Rows * StepY || dx % StepX >= 12 || dy % StepY >= 9) continue;
                int at = dy / StepY * Across + dx / StepX;
                if (!alive[at]) continue;
                alive[at] = false;
                left--;
                int row = dy / StepY;
                Score += Worth(row);
                burstX = groupX + dx / StepX * StepX;
                burstY = groupY + row * StepY;
                burstSteps = 12;
                burstColor = Color(row);
                puckY = -1;
                Say("hit");
                if (left == 0) cleared = 70;
                return;
            }
        }

        private void Gain(int points, int x, int y, uint color)
        {
            Score += points;
            gain = points;
            gainX = x;
            gainY = y;
            gainSteps = 60;
            burstX = x - 6;
            burstY = y - 4;
            burstSteps = 14;
            burstColor = color;
        }

        private void March()
        {
            if (left == 0 || --wait > 0) return;
            // The fewer there are the faster they go, and each wave is a little faster than the last.
            wait = Math.Max(1, left * 34 / alive.Length + 2 - Math.Min(8, wave - 1));
            pose ^= 1;
            Say("step " + tone);
            tone = (tone + 1) % 4;
            int first = Across, last = -1, lowest = 0;
            for (int i = 0; i < alive.Length; i++)
            {
                if (!alive[i]) continue;
                first = Math.Min(first, i % Across);
                last = Math.Max(last, i % Across);
                lowest = Math.Max(lowest, i / Across);
            }
            bool turns = way > 0 ? groupX + last * StepX + 12 >= Width - 6 : groupX + first * StepX <= 6;
            if (turns)
            {
                way = -way;
                groupY += 5;
            }
            else groupX += way * 2;
            int foot = groupY + lowest * StepY + 9;
            if (foot > WallY) Trample(first, last, lowest);
            if (foot >= ManY + 2) { lives = 1; Die(); }
        }

        private void Trample(int first, int last, int lowest)
        {
            for (int column = first; column <= last; column++)
                for (int row = 0; row <= lowest; row++)
                    if (alive[row * Across + column])
                        for (int y = 0; y < 9; y++) for (int x = 0; x < 12; x++) Clear(groupX + column * StepX + x, groupY + row * StepY + y);
        }

        private void DropBombs()
        {
            int many = Math.Min(Bombs, 2 + wave / 2);
            for (int k = 0; k < many; k++)
            {
                if (bombY[k] < 0)
                {
                    if (left == 0 || Lot(110 - Math.Min(50, wave * 8)) != 0) continue;
                    // The lowest of a column, rather one above the goalie
                    int column = Lot(3) == 0 ? (manX + 7 - groupX) / StepX : Lot(Across);
                    for (int row = Rows - 1; row >= 0 && column >= 0 && column < Across; row--)
                    {
                        if (!alive[row * Across + column]) continue;
                        bombX[k] = groupX + column * StepX + 6;
                        bombY[k] = groupY + row * StepY + 10;
                        break;
                    }
                    continue;
                }
                if (Clock % 3 == 0 && wave < 4) continue;
                bombY[k] += wave > 6 ? 2 : 1;
                if (HitsSnow(bombX[k], bombY[k] + 3, 1) || bombY[k] > Ice - 2) bombY[k] = -1;
                else if (bombY[k] + 4 > ManY && bombX[k] >= manX && bombX[k] < manX + 15)
                {
                    bombY[k] = -1;
                    Die();
                }
            }
        }

        private void Die()
        {
            if (dead > 0) return;
            lives--;
            dead = 110;
            puckY = -1;
            Say("dead");
        }

        private void Saucer()
        {
            if (saucerX > -50)
            {
                if (Clock % 2 == 0) saucerX += saucerWay;
                if (Clock % 16 == 0) Say("saucer");
                if (saucerX > Width + 4 || saucerX < -20) saucerX = -100;
            }
            else if (--saucerWait <= 0 && left > 7)
            {
                saucerWay = Lot(2) == 0 ? 1 : -1;
                saucerX = saucerWay > 0 ? -18 : Width;
                saucerWait = 900 + Lot(900);
            }
        }

        // ---- snow ----

        private bool At(int x, int y, out int index)
        {
            index = 0;
            if (y < WallY || y >= WallY + WallHigh) return false;
            for (int w = 0; w < Walls; w++)
            {
                int dx = x - WallX(w);
                if (dx < 0 || dx >= WallWide) continue;
                index = (w * WallHigh + y - WallY) * WallWide + dx;
                return true;
            }
            return false;
        }

        private void Clear(int x, int y)
        {
            if (At(x, y, out int i)) snow[i] = false;
        }

        private bool HitsSnow(int x, int y, int down)
        {
            if (!At(x, y, out int i) || !snow[i]) return false;
            for (int dy = -1; dy <= 3; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    if (Math.Abs(dx) + Math.Abs(dy) < 4 && (Math.Abs(dx) < 2 || Lot(3) > 0)) Clear(x + dx, y + dy * down);
            Say("snow");
            return true;
        }

        private void Melt()
        {
            int from = Lot(snow.Length);
            for (int k = 0; k < snow.Length; k++)
            {
                int i = (from + k) % snow.Length;
                if (!snow[i]) continue;
                // From its edges
                int x = i % WallWide, y = i / WallWide % WallHigh;
                bool edge = x == 0 || x == WallWide - 1 || y == 0 || y == WallHigh - 1 || !snow[i - 1] || !snow[i + 1] || !snow[i - WallWide] || !snow[i + WallWide];
                if (!edge) continue;
                snow[i] = false;
                return;
            }
        }

        // ---- the picture ----

        private static readonly uint Pink = Canvas.Rgb(255, 92, 190), Blue = Canvas.Rgb(80, 170, 255), Green = Canvas.Rgb(110, 235, 100), Night = Canvas.Rgb(10, 9, 34), Dusk = Canvas.Rgb(44, 24, 84), Rink = Canvas.Rgb(196, 224, 244), Deep = Canvas.Rgb(120, 168, 214);

        private static readonly Dictionary<char, uint> Paint = new Dictionary<char, uint>
        {
            ['p'] = Pink, ['P'] = Canvas.Rgb(196, 44, 146), ['b'] = Blue, ['B'] = Canvas.Rgb(34, 104, 214), ['g'] = Green, ['G'] = Canvas.Rgb(44, 160, 62), ['w'] = Canvas.Rgb(255, 255, 255), ['k'] = Canvas.Rgb(16, 12, 30), ['r'] = Canvas.Rgb(236, 44, 52), ['R'] = Canvas.Rgb(160, 20, 36),
            ['y'] = Canvas.Rgb(255, 206, 72), ['n'] = Canvas.Rgb(170, 110, 54), ['s'] = Canvas.Rgb(176, 184, 204), ['S'] = Canvas.Rgb(108, 116, 142), ['u'] = Canvas.Rgb(38, 66, 180), ['f'] = Canvas.Rgb(246, 196, 150),
        };

        private static readonly Canvas.Drawing[][] Martians =
        {
            new[]
            {
                new Canvas.Drawing(Paint, "    p  p    ", "   pppppp   ", "  pppppppp  ", " ppwkppwkpp ", " pppppppppp ", " ppkkkkkkpp ", "  PPPPPPPP  ", "  P  PP  P  ", " P  P  P  P "),
                new Canvas.Drawing(Paint, "   p    p   ", "   pppppp   ", "  pppppppp  ", " ppkwppkwpp ", " pppppppppp ", " pppkkkkppp ", "  PPPPPPPP  ", "   P PP P   ", "  P  PP  P  "),
            },
            new[]
            {
                new Canvas.Drawing(Paint, "  b      b  ", "   b    b   ", "  bbbbbbbb  ", " bbwkbbwkbb ", "bbbbbbbbbbbb", "bBbbkkkkbbBb", "b BBBBBBBB b", "  B      B  ", "   BB  BB   "),
                new Canvas.Drawing(Paint, "   b    b   ", "b  b    b  b", "b bbbbbbbb b", "bbbkwbbkwbbb", "bbbbbbbbbbbb", " Bbbbkkbbbb ", "  BBBBBBBB  ", "  B      B  ", " B        B "),
            },
            new[]
            {
                new Canvas.Drawing(Paint, "    gggg    ", "  gggggggg  ", " gggggggggg ", "gggwkggwkggg", "gggggggggggg", " GGgkkkkgGG ", "   GG  GG   ", "  GG GG GG  ", "GG        GG"),
                new Canvas.Drawing(Paint, "    gggg    ", "  gggggggg  ", " gggggggggg ", "gggkwggkwggg", "gggggggggggg", " GGgkggkgGG ", "  GGG  GGG  ", " GG  GG  GG ", "  GG    GG  "),
            },
        };

        private static readonly Canvas.Drawing Goalie = new Canvas.Drawing(Paint,
            "       k       ", "       n       ", "      rrr      ", "     rrrrr     ", "     sfsfs     ", " ww uuuuuuu nn ", "wwwwuuwwwuu nnn", "wwwwuuuuuuuunnn", " ww wwwkwww  n ", "    wwwkwww kkk", "    www www    ");
        private static readonly Canvas.Drawing Spot = new Canvas.Drawing(Paint, "   w  s  ", " s  ww  w", "  wwwwww ", " wwwwwwww", "s wwwww s", "  w wwww ", " s  w   w");
        private static readonly Canvas.Drawing Ship = new Canvas.Drawing(Paint, "      ssss       ", "    ssbbbbss     ", "   sbbwbbbbbs    ", " rrrrrrrrrrrrrr  ", "rryrrryrrryrrryrr", " RRRRRRRRRRRRRRR ", "    S   S   S    ");

        private static uint Color(int row) => row == 0 ? Pink : row < 3 ? Blue : Green;

        private static Canvas.Drawing Martian(int row, int pose) => Martians[row == 0 ? 0 : row < 3 ? 1 : 2][pose];

        private void DrawPlace(Canvas to)
        {
            for (int y = 0; y < Ice; y++) to.Fill(0, y, Width, 1, Canvas.Mix(Night, Dusk, y * 256 / Ice));
            // Stars that twinkle, always the same ones
            uint star = 77u;
            for (int i = 0; i < 46; i++)
            {
                star = star * 1103515245u + 12345u;
                int x = (int)(star >> 16) % Width, y = 14 + (int)(star >> 5 & 0xFFFF) % 110;
                int bright = ((int)(star >> 9) + Clock / 6) % 24 < 3 ? 230 : 70 + (int)(star >> 20) % 80;
                to.Dot(Math.Abs(x), y, Canvas.Rgb(bright, bright, Math.Min(255, bright + 40)));
            }
            to.Disc(206, 40, 13, Canvas.Rgb(92, 38, 60));
            to.Disc(202, 37, 9, Canvas.Rgb(118, 50, 62));
            to.Disc(210, 45, 2, Canvas.Rgb(74, 28, 54));
            to.Disc(200, 34, 2, Canvas.Rgb(92, 38, 60));
            for (int y = Ice; y < Height; y++) to.Fill(0, y, Width, 1, Canvas.Mix(Rink, Deep, (y - Ice) * 256 / (Height - Ice)));
            to.Fill(0, Ice, Width, 1, White);
            to.Fill(0, Ice + 9, Width, 3, Canvas.Rgb(226, 60, 70));
            for (int x = 6; x < Width; x += 23) to.Fill(x + (Ice + 5) % 7, Ice + 5, 8, 1, White);
        }

        protected override void DrawPlay(Canvas to)
        {
            DrawPlace(to);
            to.Text("SCORE " + Score, 5, 3, White);
            to.Right("WAVE " + wave, Width - 5, 3, Gold);
            for (int i = 0; i < Math.Max(0, lives - (dead > 0 ? 0 : 1)); i++) to.Draw(Goalie, 92 + i * 17, 1);

            uint flake = Canvas.Rgb(240, 248, 255), shade = Canvas.Rgb(168, 200, 232);
            for (int i = 0; i < snow.Length; i++)
                if (snow[i]) to.Dot(WallX(i / (WallWide * WallHigh)) + i % WallWide, WallY + i / WallWide % WallHigh, i / WallWide % WallHigh > 7 || i % 7 == 3 ? shade : flake);
            for (int i = 0; i < alive.Length; i++)
                if (alive[i]) to.Draw(Martian(i / Across, pose), groupX + i % Across * StepX, groupY + i / Across * StepY);
            if (saucerX > -50) to.Draw(Ship, saucerX, 15);
            if (burstSteps > 0) to.Draw(Spot, burstX + 1, burstY + 1, false, burstSteps > 7 ? White : burstColor);
            if (gainSteps > 0) to.Text(gain.ToString(), gainX - 8, gainY - 4, Gold);
            if (puckY >= 0)
            {
                to.Fill(puckX, puckY + 3, 2, 6, Canvas.Rgb(150, 170, 240));
                to.Fill(puckX - 2, puckY - 1, 6, 4, Canvas.Rgb(226, 234, 250));
                to.Fill(puckX - 1, puckY - 2, 4, 6, Canvas.Rgb(226, 234, 250));
                to.Fill(puckX - 1, puckY - 1, 4, 4, Black);
                to.Fill(puckX, puckY - 1, 2, 1, Canvas.Rgb(120, 124, 150));
            }
            for (int k = 0; k < Bombs; k++)
            {
                if (bombY[k] < 0) continue;
                bool turned = Clock / 5 % 2 == 0;
                for (int j = 0; j < 6; j++) to.Fill(bombX[k] + (j % 2 == 0 == turned ? 0 : 1), bombY[k] + j, 2, 1, j < 3 ? White : Canvas.Rgb(150, 220, 255));
            }
            if (dead > 0) { if (dead / 5 % 2 == 0) to.Draw(Spot, manX + 2, ManY + 2, false, Red, 1); }
            else to.Draw(Goalie, manX, ManY);
            if (Now != Phase.Play) return;
            if (IsIntro && wave == 1) to.Centred("GET READY", 108, White);
            else if (cleared > 0) to.Centred("ICE CLEARED!", 80, Gold);
        }

        protected override void DrawTitle(Canvas to)
        {
            DrawPlace(to);
            to.Big("MARTIAN", 14, Canvas.Rgb(200, 255, 190), Green, Canvas.Rgb(8, 74, 40), Black, 4);
            to.Big("ICING", 47, Canvas.Rgb(255, 250, 190), Gold, Canvas.Rgb(110, 50, 10), Black, 4);
            if (Clock / 300 % 2 == 0)
            {
                int[] rows = { 0, 1, 4 };
                for (int i = 0; i < 3; i++)
                {
                    to.Draw(Martian(rows[i], Clock / 20 % 2), 82, 88 + i * 14);
                    to.Text(Worth(rows[i]) + " POINTS", 102, 89 + i * 14, Color(rows[i]));
                }
                to.Draw(Ship, 79, 130);
                to.Text("150 POINTS", 102, 130, Red);
            }
            else DrawBest(to, 86, Pink);
            DrawPress(to, 168 - 21);
            to.Draw(Goalie, 20 + Clock / 2 % (Width - 20), ManY + 6);
        }

        // ---- for nobody at the machine ----

        /// <summary>What somebody would press who plays it fairly well.</summary>
        public static Keys Robot(MartianIcing it)
        {
            var keys = it.Clock % 9 < 5 ? Keys.Fire : Keys.None;
            int man = it.manX + 7, target = man;
            int best = int.MaxValue;
            for (int i = 0; i < it.alive.Length; i++)
            {
                if (!it.alive[i]) continue;
                int x = it.groupX + i % Across * StepX + 6 + it.way * 8, cost = Math.Abs(x - man) - i / Across * 6;
                if (cost < best) { best = cost; target = x; }
            }
            for (int k = 0; k < Bombs; k++)
                if (it.bombY[k] > ManY - 42 && Math.Abs(it.bombX[k] - man) < 11) target = man + (it.bombX[k] >= man && man > 24 || man > Width - 24 ? -30 : 30);
            if (target < man - 2) keys |= Keys.Left;
            else if (target > man + 2) keys |= Keys.Right;
            return keys;
        }
    }
}

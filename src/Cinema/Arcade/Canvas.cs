using System;
using System.Collections.Generic;

namespace WebsiteMOTD.Arcade
{
    /// <summary>
    /// A picture made of dots, as the machines of the arcade show them: 240 across and 180 down, the first at the
    /// upper left. Nothing in here knows of Unity, so the games can be tried without the game.
    /// </summary>
    internal sealed class Canvas
    {
        public readonly int Width, Height;
        /// <summary>Row after row from the top. Red in the lowest byte, then green, blue, and 255.</summary>
        public readonly uint[] Dots;

        public Canvas(int width, int height)
        {
            Width = width;
            Height = height;
            Dots = new uint[width * height];
        }

        public static uint Rgb(int r, int g, int b) => 0xFF000000u | (uint)Limit(b) << 16 | (uint)Limit(g) << 8 | (uint)Limit(r);

        private static int Limit(int v) => v < 0 ? 0 : v > 255 ? 255 : v;

        /// <summary>From one colour to another, 0 to 256.</summary>
        public static uint Mix(uint a, uint b, int share)
        {
            if (share <= 0) return a;
            if (share >= 256) return b;
            int One(int shift) => (int)(a >> shift & 255) + ((int)(b >> shift & 255) - (int)(a >> shift & 255)) * share / 256;
            return Rgb(One(0), One(8), One(16));
        }

        public void Clear(uint color)
        {
            for (int i = 0; i < Dots.Length; i++) Dots[i] = color;
        }

        public void Dot(int x, int y, uint color)
        {
            if (x >= 0 && y >= 0 && x < Width && y < Height) Dots[y * Width + x] = color;
        }

        public void Fill(int x, int y, int w, int h, uint color)
        {
            int x0 = Math.Max(0, x), x1 = Math.Min(Width, x + w), y0 = Math.Max(0, y), y1 = Math.Min(Height, y + h);
            for (int j = y0; j < y1; j++)
                for (int i = x0, at = j * Width + x0; i < x1; i++) Dots[at++] = color;
        }

        /// <summary>As if seen through something of that colour, 0 to 256.</summary>
        public void Tint(int x, int y, int w, int h, uint color, int share)
        {
            int x0 = Math.Max(0, x), x1 = Math.Min(Width, x + w), y0 = Math.Max(0, y), y1 = Math.Min(Height, y + h);
            for (int j = y0; j < y1; j++)
                for (int i = x0, at = j * Width + x0; i < x1; i++, at++) Dots[at] = Mix(Dots[at], color, share);
        }

        public void Frame(int x, int y, int w, int h, uint color)
        {
            Fill(x, y, w, 1, color);
            Fill(x, y + h - 1, w, 1, color);
            Fill(x, y, 1, h, color);
            Fill(x + w - 1, y, 1, h, color);
        }

        public void Line(int x0, int y0, int x1, int y1, uint color)
        {
            int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, off = dx + dy;
            while (true)
            {
                Dot(x0, y0, color);
                if (x0 == x1 && y0 == y1) return;
                int twice = 2 * off;
                if (twice >= dy) { off += dy; x0 += sx; }
                if (twice <= dx) { off += dx; y0 += sy; }
            }
        }

        public void Disc(int cx, int cy, int r, uint color)
        {
            for (int y = -r; y <= r; y++)
            {
                int half = (int)Math.Sqrt(r * r + r - y * y);
                Fill(cx - half, cy + y, 2 * half + 1, 1, color);
            }
        }

        public void Ring(int cx, int cy, int r, uint color)
        {
            for (int i = 0; i < r * 8; i++)
            {
                double a = i * Math.PI / (r * 4);
                Dot(cx + (int)Math.Round(Math.Cos(a) * r), cy + (int)Math.Round(Math.Sin(a) * r), color);
            }
        }

        // ---- drawings ----

        /// <summary>A small drawing: a letter for each dot, and what colour each letter stands for. A blank is nothing.</summary>
        internal sealed class Drawing
        {
            public readonly int Width, Height;
            private readonly uint[] dots;       // 0: nothing

            public Drawing(Dictionary<char, uint> colors, params string[] rows)
            {
                Height = rows.Length;
                foreach (var row in rows) Width = Math.Max(Width, row.Length);
                dots = new uint[Width * Height];
                for (int y = 0; y < Height; y++)
                    for (int x = 0; x < rows[y].Length; x++) dots[y * Width + x] = colors.TryGetValue(rows[y][x], out uint color) ? color : 0u;
            }

            /// <summary>Drawn with everything else a canvas can do. What is not touched is nothing.</summary>
            public Drawing(int width, int height, Action<Canvas> how)
            {
                Width = width;
                Height = height;
                var canvas = new Canvas(width, height);
                how(canvas);
                dots = canvas.Dots;
            }

            public uint this[int x, int y] => dots[y * Width + x];
        }

        /// <param name="flash">Everything in this one colour. 0: as it is.</param>
        public void Draw(Drawing drawing, int x, int y, bool mirrored = false, uint flash = 0u, int scale = 1)
        {
            for (int j = 0; j < drawing.Height * scale; j++)
            {
                int to = y + j;
                if (to < 0 || to >= Height) continue;
                for (int i = 0; i < drawing.Width * scale; i++)
                {
                    int across = x + i;
                    if (across < 0 || across >= Width) continue;
                    uint dot = drawing[mirrored ? drawing.Width - 1 - i / scale : i / scale, j / scale];
                    if (dot != 0u) Dots[to * Width + across] = flash != 0u ? flash : dot;
                }
            }
        }

        /// <summary>At any size, standing on (cx, foot), and nothing below or beside the given borders.</summary>
        public void DrawScaled(Drawing drawing, float cx, float foot, float width, int below, bool mirrored = false, uint haze = 0u, int share = 0)
        {
            if (width < 1f) return;
            float height = width * drawing.Height / drawing.Width;
            int x0 = (int)Math.Floor(cx - width / 2f + 0.5f), x1 = (int)Math.Floor(cx + width / 2f + 0.5f), y0 = (int)Math.Floor(foot - height + 0.5f), y1 = (int)Math.Floor(foot + 0.5f);
            for (int y = Math.Max(0, y0); y < Math.Min(Math.Min(Height, below), y1); y++)
            {
                int v = Math.Min(drawing.Height - 1, (int)((y - y0 + 0.5f) * drawing.Height / (y1 - y0)));
                for (int x = Math.Max(0, x0); x < Math.Min(Width, x1); x++)
                {
                    int u = Math.Min(drawing.Width - 1, (int)((x - x0 + 0.5f) * drawing.Width / (x1 - x0)));
                    uint dot = drawing[mirrored ? drawing.Width - 1 - u : u, v];
                    if (dot != 0u) Dots[y * Width + x] = share > 0 ? Mix(dot, haze, share) : dot;
                }
            }
        }

        // ---- letters ----

        private const string Letters = " !$%'()+,-./0123456789:?ABCDEFGHIJKLMNOPQRSTUVWXYZ*<>";
        // Five columns for each, the top in the lowest bit
        private static readonly byte[] Columns =
        {
            0, 0, 0, 0, 0,  0, 0, 0x5F, 0, 0,  0x24, 0x2A, 0x7F, 0x2A, 0x12,  0x23, 0x13, 0x08, 0x64, 0x62,  0, 0, 0x07, 0, 0,  0, 0x1C, 0x22, 0x41, 0,  0, 0x41, 0x22, 0x1C, 0,  0x08, 0x08, 0x3E, 0x08, 0x08,
            0, 0x50, 0x30, 0, 0,  0x08, 0x08, 0x08, 0x08, 0x08,  0, 0x60, 0x60, 0, 0,  0x20, 0x10, 0x08, 0x04, 0x02,
            0x3E, 0x51, 0x49, 0x45, 0x3E,  0, 0x42, 0x7F, 0x40, 0,  0x62, 0x51, 0x49, 0x49, 0x46,  0x22, 0x41, 0x49, 0x49, 0x36,  0x18, 0x14, 0x12, 0x7F, 0x10,  0x27, 0x45, 0x45, 0x45, 0x39,  0x3E, 0x49, 0x49, 0x49, 0x32,  0x01, 0x71, 0x09, 0x05, 0x03,  0x36, 0x49, 0x49, 0x49, 0x36,  0x26, 0x49, 0x49, 0x49, 0x3E,
            0, 0x36, 0x36, 0, 0,  0x02, 0x01, 0x59, 0x09, 0x06,
            0x7E, 0x09, 0x09, 0x09, 0x7E,  0x7F, 0x49, 0x49, 0x49, 0x36,  0x3E, 0x41, 0x41, 0x41, 0x22,  0x7F, 0x41, 0x41, 0x41, 0x3E,  0x7F, 0x49, 0x49, 0x49, 0x41,  0x7F, 0x09, 0x09, 0x09, 0x01,  0x3E, 0x41, 0x49, 0x49, 0x3A,
            0x7F, 0x08, 0x08, 0x08, 0x7F,  0, 0x41, 0x7F, 0x41, 0,  0x20, 0x40, 0x40, 0x40, 0x3F,  0x7F, 0x08, 0x14, 0x22, 0x41,  0x7F, 0x40, 0x40, 0x40, 0x40,  0x7F, 0x02, 0x0C, 0x02, 0x7F,  0x7F, 0x04, 0x08, 0x10, 0x7F,
            0x3E, 0x41, 0x41, 0x41, 0x3E,  0x7F, 0x09, 0x09, 0x09, 0x06,  0x3E, 0x41, 0x51, 0x21, 0x5E,  0x7F, 0x09, 0x19, 0x29, 0x46,  0x26, 0x49, 0x49, 0x49, 0x32,  0x01, 0x01, 0x7F, 0x01, 0x01,  0x3F, 0x40, 0x40, 0x40, 0x3F,
            0x1F, 0x20, 0x40, 0x20, 0x1F,  0x3F, 0x40, 0x38, 0x40, 0x3F,  0x63, 0x14, 0x08, 0x14, 0x63,  0x07, 0x08, 0x70, 0x08, 0x07,  0x61, 0x51, 0x49, 0x45, 0x43,  0x2A, 0x1C, 0x7F, 0x1C, 0x2A,  0x08, 0x14, 0x22, 0x41, 0,  0, 0x41, 0x22, 0x14, 0x08,
        };

        public static int Wide(string text, int scale = 1) => text.Length == 0 ? 0 : (text.Length * 6 - 1) * scale;

        /// <param name="lower">The colour at its foot, if it goes from one to another. 0: one colour.</param>
        public void Text(string text, int x, int y, uint color, int scale = 1, uint lower = 0u)
        {
            foreach (char c in text)
            {
                int letter = Letters.IndexOf(char.ToUpperInvariant(c));
                if (letter < 0) letter = Letters.IndexOf('?');
                for (int i = 0; i < 5; i++)
                    for (int j = 0; j < 7; j++)
                        if ((Columns[letter * 5 + i] >> j & 1) != 0) Fill(x + i * scale, y + j * scale, scale, scale, lower == 0u ? color : Mix(color, lower, j * 256 / 6));
                x += 6 * scale;
            }
        }

        public void Centred(string text, int y, uint color, int scale = 1, uint lower = 0u) => Text(text, (Width - Wide(text, scale)) / 2, y, color, scale, lower);

        public void Right(string text, int x, int y, uint color, int scale = 1) => Text(text, x - Wide(text, scale), y, color, scale);

        /// <summary>For titles: with an edge around it and a shadow.</summary>
        public void Big(string text, int y, uint color, uint lower, uint edge, uint shadow, int scale)
        {
            int x = (Width - Wide(text, scale)) / 2;
            Text(text, x + 2, y + 3, shadow, scale);
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (i != 0 || j != 0) Text(text, x + i, y + j, edge, scale);
            Text(text, x, y, color, scale, lower);
        }
    }
}

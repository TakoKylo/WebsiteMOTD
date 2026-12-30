using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace WebsiteMOTD
{
    /// <summary>
    /// The three white boards on the marquee, with letters somebody has put up by hand: what is on and who
    /// picked it, or something to pass the time when nothing is.
    /// </summary>
    internal static class CinemaBoards
    {
        private const float RowHeight = 0.583f, FirstRow = -0.875f + 0.06f;     // from the middle of a board
        private const float LetterHeight = 0.42f, Gap = 0.022f, Margin = 0.22f;
        private const float Off = 0.012f;                       // in front of the board
        private const int Rows = 3;
        private const float LookEvery = 0.4f;

        private static readonly Color Black = new Color(0.018f, 0.018f, 0.022f), Red = new Color(0.52f, 0.012f, 0.016f);

        private struct Glyph
        {
            public Rect Uv;
            public float Lead, Drop, Width, Height, Advance;
        }

        private sealed class Board
        {
            public Transform Place;
            public Mesh Mesh;
            public string Says;
        }

        private static readonly Dictionary<char, Glyph> glyphs = new Dictionary<char, Glyph>();
        private static Board front, left, right;
        private static float nextLook;

        public static void Start()
        {
            nextLook = 0f;
            var places = CinemaView.Root.Find("Places");
            var street = CinemaView.Root.Find("Street");
            if (!places || !street || !CinemaBundle.Letters || string.IsNullOrEmpty(CinemaBundle.Glyphs)) return;
            glyphs.Clear();
            foreach (var line in CinemaBundle.Glyphs.Split('\n'))
            {
                var part = line.Trim().Split(' ');
                if (part.Length != 10 || part[0].Length != 1) continue;
                var n = part.Skip(1).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
                glyphs[part[0][0]] = new Glyph { Uv = Rect.MinMaxRect(n[0], n[1], n[2], n[3]), Lead = n[4], Drop = n[5], Width = n[6], Height = n[7], Advance = n[8] };
            }
            front = Make("board front");
            left = Make("board left");
            right = Make("board right");

            Board Make(string name)
            {
                var place = places.Find(name);
                if (!place) return null;
                var holder = new GameObject("Letters " + name);
                holder.transform.SetParent(street, false);
                var mesh = new Mesh { name = "MOTD Cinema " + name };
                mesh.MarkDynamic();
                holder.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = holder.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = CinemaBundle.Letters;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                return new Board { Place = place, Mesh = mesh };
            }
        }

        public static void Stop()
        {
            foreach (var board in new[] { front, left, right }) if (board != null && board.Mesh) Object.Destroy(board.Mesh);
            front = left = right = null;
            glyphs.Clear();
        }

        public static void Tick()
        {
            if (front == null || Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + LookEvery;
            var on = Plugin.Current;
            if (on == null)
            {
                Put(front, "WELCOME TO THE PUCK PALACE", "WHAT ARE WE WATCHING?", "SEE THE MACHINE IN THE LOBBY");
                Put(left, "FRESH POPCORN", "HEATED SEATS", "OPEN ALL NIGHT");
                Put(right, "NO SKATES", "ON THE CARPET", "PLEASE");
                return;
            }
            string film = Letters(CinemaShow.Title);
            if (Regex.Matches(film, "[A-Z0-9]").Count < 2) film = "TONIGHT'S FILM";
            string by = Letters(Regex.Replace(on.Username ?? "", "<[^>]*>", ""));
            by = by.Length == 0 ? "" : Wrap("PICKED BY " + by, Room(front), 1)[0];
            var lines = Wrap(film, Room(front), 2);
            string both = by.Length == 0 ? "NOW SHOWING" : "NOW SHOWING   " + by;
            if (lines.Count == 1) Put(front, "NOW SHOWING", lines[0], by);
            else Put(front, Wide(both) <= Room(front) ? both : "NOW SHOWING", lines[0], lines[1]);

            var small = Wrap(film, Room(left), 2);
            Put(left, "NOW SHOWING", small[0], small.Count > 1 ? small[1] : "");
            int more = Plugin.Queue.Count;
            if (more == 0) Put(right, "NOW SHOWING", small[0], small.Count > 1 ? small[1] : "");
            else Put(right, "COMING SOON", more == 1 ? "1 MORE FILM" : more + " MORE FILMS", "TONIGHT");
        }

        // ---- the words ----

        /// <summary>In the letters there are: capitals, without accents, and a gap for what the box doesn't have.</summary>
        private static string Letters(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var made = new StringBuilder();
            foreach (char c in text.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                char letter = char.ToUpperInvariant(c);
                if (letter == '\u2019' || letter == '\u2018' || letter == '`') letter = '\'';
                else if (letter == '\u201C' || letter == '\u201D') letter = '"';
                else if (letter == '\u2013' || letter == '\u2014' || letter == '|' || letter == '_') letter = '-';
                else if (letter == '[' || letter == '{') letter = '(';
                else if (letter == ']' || letter == '}') letter = ')';
                if (letter == '\u00DF') made.Append("SS");
                else if (letter == '\u00C6') made.Append("AE");
                else if (letter == '\u00D8') made.Append('O');
                else if (letter == '\u2026') made.Append("...");
                else made.Append(glyphs.ContainsKey(letter) ? letter : ' ');
            }
            return Regex.Replace(made.ToString(), @"\s+", " ").Trim();
        }

        private static float Room(Board board) => board.Place.localScale.x - 2f * Margin;

        private static float Wide(string text) => text.Sum(Advance);

        private static float Advance(char c) => (glyphs.TryGetValue(c, out var glyph) ? glyph.Advance * LetterHeight : 0.26f * LetterHeight) + Gap;

        /// <summary>Broken into lines between words. What doesn't fit on the last one is left off.</summary>
        private static List<string> Wrap(string text, float room, int most)
        {
            var lines = new List<string>();
            string line = "";
            var words = text.Split(' ');
            int used = 0;
            foreach (var word in words)
            {
                string longer = line.Length == 0 ? word : line + " " + word;
                if (Wide(longer) <= room)
                {
                    line = longer;
                    used++;
                    continue;
                }
                if (line.Length > 0) lines.Add(line);
                if (lines.Count == most) break;
                line = word;
                used++;
                while (Wide(line) > room) line = line.Substring(0, line.Length - 1);
            }
            if (lines.Count < most && line.Length > 0) lines.Add(line);
            // A name that was cut doesn't end with a word that waits for the next one.
            if (used < words.Length && lines.Count > 0)
            {
                string last = lines[lines.Count - 1], shorter;
                while ((shorter = Dangling.Replace(last, "")) != last && shorter.Length > 0) last = shorter;
                lines[lines.Count - 1] = last;
            }
            for (int i = 0; i < lines.Count; i++) lines[i] = lines[i].Trim(' ', '-', ',', '(', ':');
            if (lines.Count == 0) lines.Add("");
            return lines;
        }

        private static readonly Regex Dangling = new Regex(@"[\s:,\-(&]+(THE|AN?|OF|AND|OR|TO|IN|ON|AT|BY|FOR|FROM|WITH|VS\.?|FT\.?|FEAT\.?)?$", RegexOptions.Compiled);

        // ---- putting them up ----

        private static readonly List<Vector3> corners = new List<Vector3>(), normals = new List<Vector3>();
        private static readonly List<Vector4> tangents = new List<Vector4>(), lights = new List<Vector4>();
        private static readonly List<Vector2> uvs = new List<Vector2>(), spots = new List<Vector2>();
        private static readonly List<Color> colors = new List<Color>();
        private static readonly List<int> triangles = new List<int>();

        private static void Put(Board board, params string[] rows)
        {
            if (board == null) return;
            string says = string.Join("\n", rows);
            if (board.Says == says) return;
            board.Says = says;

            var place = board.Place;
            Vector3 along = -place.right, up = place.up, facing = place.forward;    // as you read it
            var map = CinemaBundle.Letters.GetTexture("_Light");
            var white = map ? new Vector2(2.5f / map.width, 2.5f / map.height) : Vector2.zero;
            var random = new System.Random(says.GetHashCode());
            float Wobble(float most) => (float)(random.NextDouble() * 2.0 - 1.0) * most;

            for (int row = 0; row < Rows; row++)
            {
                string text = rows[row];
                float x = -Wide(text) / 2f, y = FirstRow + RowHeight * (Rows - 1 - row);
                bool red = row == 0 || text.StartsWith("PICKED BY", StringComparison.Ordinal);
                foreach (char c in text)
                {
                    float advance = Advance(c);
                    if (glyphs.TryGetValue(c, out var glyph))
                    {
                        // Nobody hangs them quite straight
                        float lean = (random.Next(17) == 0 ? Wobble(3.4f) : Wobble(1f)) * Mathf.Deg2Rad, cos = Mathf.Cos(lean), sin = Mathf.Sin(lean);
                        var middle = new Vector2(x + advance / 2f + Wobble(0.006f), y + LetterHeight / 2f + Wobble(0.007f));
                        float x0 = x + glyph.Lead * LetterHeight - (x + advance / 2f), y0 = glyph.Drop * LetterHeight - LetterHeight / 2f;
                        float x1 = x0 + glyph.Width * LetterHeight, y1 = y0 + glyph.Height * LetterHeight;
                        int first = corners.Count;
                        foreach (var (px, py, u, v) in new[] { (x0, y0, glyph.Uv.xMin, glyph.Uv.yMin), (x0, y1, glyph.Uv.xMin, glyph.Uv.yMax), (x1, y1, glyph.Uv.xMax, glyph.Uv.yMax), (x1, y0, glyph.Uv.xMax, glyph.Uv.yMin) })
                        {
                            var at = middle + new Vector2(px * cos - py * sin, px * sin + py * cos);
                            corners.Add(place.position + along * at.x + up * at.y + facing * Off);
                            normals.Add(facing);
                            tangents.Add(new Vector4(along.x, along.y, along.z, 1f));
                            uvs.Add(new Vector2(u, v));
                            spots.Add(white);
                            lights.Add(new Vector4(0.5f, 0.42f, 0.36f, 0f));
                            var tint = red ? Red : Black;
                            // The shader squares the colour, and cuts the letter out where the picture is brighter than twice the alpha.
                            colors.Add(new Color(Mathf.Sqrt(tint.r), Mathf.Sqrt(tint.g), Mathf.Sqrt(tint.b), 0.25f));
                        }
                        foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) triangles.Add(first + k);
                    }
                    x += advance;
                }
            }

            var mesh = board.Mesh;
            mesh.Clear();
            mesh.SetVertices(corners);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, spots);
            mesh.SetUVs(2, lights);
            mesh.SetUVs(3, lights);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            corners.Clear();
            normals.Clear();
            tangents.Clear();
            colors.Clear();
            uvs.Clear();
            spots.Clear();
            lights.Clear();
            triangles.Clear();
        }
    }
}

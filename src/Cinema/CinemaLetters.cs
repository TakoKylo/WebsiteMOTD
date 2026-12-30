using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// The box of letters that belongs to the marquee: capitals, numbers and a few signs. Where each is in the picture of
    /// them, and its measures for a letter of height 1. The photo booth writes with them too.
    /// </summary>
    internal static class CinemaLetters
    {
        internal struct Glyph
        {
            public Rect Uv;
            public float Lead, Drop, Width, Height, Advance;
        }

        private static readonly Dictionary<char, Glyph> glyphs = new Dictionary<char, Glyph>();

        public static void Start()
        {
            glyphs.Clear();
            foreach (var line in (CinemaBundle.Glyphs ?? "").Split('\n'))
            {
                var part = line.Trim().Split(' ');
                if (part.Length != 10 || part[0].Length != 1) continue;
                var n = part.Skip(1).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
                glyphs[part[0][0]] = new Glyph { Uv = Rect.MinMaxRect(n[0], n[1], n[2], n[3]), Lead = n[4], Drop = n[5], Width = n[6], Height = n[7], Advance = n[8] };
            }
        }

        public static void Stop() => glyphs.Clear();

        /// <summary>False for a gap, and for what the box doesn't have.</summary>
        public static bool Has(char c, out Glyph glyph) => glyphs.TryGetValue(c, out glyph);

        /// <summary>In the letters there are: capitals, without accents, and a gap for what the box doesn't have.</summary>
        public static string Spell(string text)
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
    }
}

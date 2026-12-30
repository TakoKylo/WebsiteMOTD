using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace WebsiteMOTD
{
    /// <summary>
    /// The best scores of the arcade on this server, five for each game. They are kept in a file beside the server's
    /// settings, a line for each: the game, the score, and who it was.
    /// </summary>
    internal static class CinemaScores
    {
        public static readonly string[] Kinds = { "martian", "glacier", "slap" };
        private const int Most = 5, LongestName = 20;

        private static readonly List<(string Name, int Score)>[] lists = Kinds.Select(_ => new List<(string, int)>()).ToArray();
        private static bool loaded, complained;

        private static string PathOfFile => Path.Combine(ConfigPaths.ConfigDir(), "CinemaScores.txt");

        public static IReadOnlyList<(string Name, int Score)> Of(int kind)
        {
            Load();
            return lists[kind];
        }

        /// <summary>Which place that is, from 1, or 0 if it isn't among the best.</summary>
        public static int Enter(int kind, string name, int score)
        {
            Load();
            if (score <= 0) return 0;
            var list = lists[kind];
            name = Clean(name);
            // Everybody is on it once, with their best.
            int before = list.FindIndex(one => one.Name == name);
            if (before >= 0 && list[before].Score >= score) return 0;
            if (before >= 0) list.RemoveAt(before);
            int at = list.FindIndex(one => one.Score < score);
            if (at < 0) at = list.Count;
            if (at >= Most) return 0;
            list.Insert(at, (name, score));
            if (list.Count > Most) list.RemoveRange(Most, list.Count - Most);
            Save();
            return at + 1;
        }

        /// <summary>A name as the machines can write it, and as it can go into a message.</summary>
        public static string Clean(string name)
        {
            var clean = new StringBuilder();
            bool inTag = false;
            foreach (char c in (name ?? "").Normalize(NormalizationForm.FormD))
            {
                if (c == '<') inTag = true;
                else if (c == '>' && inTag) inTag = false;
                else if (!inTag && c != '|' && !char.IsControl(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) clean.Append(c);
            }
            string text = clean.ToString().Trim();
            if (text.Length > LongestName) text = text.Substring(0, LongestName).Trim();
            return text.Length == 0 ? "SOMEBODY" : text;
        }

        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                if (!File.Exists(PathOfFile)) return;
                foreach (string line in File.ReadAllLines(PathOfFile))
                {
                    var parts = line.Split(new[] { ' ' }, 3);
                    int kind = Array.IndexOf(Kinds, parts[0]);
                    if (kind >= 0 && parts.Length == 3 && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int score)) lists[kind].Add((Clean(parts[2]), score));
                }
                for (int i = 0; i < lists.Length; i++)
                {
                    var best = lists[i].OrderByDescending(one => one.Score).Take(Most).ToList();
                    lists[i].Clear();
                    lists[i].AddRange(best);
                }
            }
            catch (Exception e) { Complain("read", e); }
        }

        private static void Save()
        {
            try
            {
                Directory.CreateDirectory(ConfigPaths.ConfigDir());
                File.WriteAllLines(PathOfFile, Kinds.SelectMany((kind, i) => lists[i].Select(one => kind + " " + one.Score.ToString(CultureInfo.InvariantCulture) + " " + one.Name)));
            }
            catch (Exception e) { Complain("write", e); }
        }

        private static void Complain(string what, Exception e)
        {
            if (complained) return;
            complained = true;
            Plugin.LogError("Cinema: can't " + what + " the arcade's best scores in " + PathOfFile + ": " + e.Message);
        }
    }
}

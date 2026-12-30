using System.Collections.Generic;
using System.Text;

namespace WebsiteMOTD.Arcade
{
    /// <summary>The same keys, held for so many steps.</summary>
    internal struct Run
    {
        public Keys Keys;
        public int Count;
    }

    /// <summary>
    /// The keys of a game, one step after the other. In a message each run is a letter for the keys and how many steps
    /// they were held, if it was more than one: "A40B3A" is nothing for forty steps, left for three, and nothing for one.
    /// </summary>
    internal sealed class Runs
    {
        private const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdef";       // one for each value of Keys

        private readonly List<Run> all = new List<Run>();

        /// <summary>How many steps they are.</summary>
        public int Steps { get; private set; }

        public void Add(Keys keys, int count = 1)
        {
            if (count <= 0) return;
            Steps += count;
            int last = all.Count - 1;
            if (last >= 0 && all[last].Keys == keys) all[last] = new Run { Keys = keys, Count = all[last].Count + count };
            else all.Add(new Run { Keys = keys, Count = count });
        }

        public void Clear()
        {
            all.Clear();
            Steps = 0;
        }

        /// <summary>From this step on.</summary>
        public string Write(int from)
        {
            var text = new StringBuilder();
            // Mostly only the end is wanted.
            int first = all.Count, at = Steps;
            while (first > 0 && at > from) at -= all[--first].Count;
            for (int i = first; i < all.Count; i++)
            {
                int count = all[i].Count;
                if (i == first) count -= from - at;
                if (count <= 0) continue;
                text.Append(Letters[(int)all[i].Keys & 31]);
                if (count > 1) text.Append(count);
            }
            return text.ToString();
        }

        /// <summary>Adds what a message says. False, and nothing is added, if it makes no sense or is more than allowed.</summary>
        /// <param name="skip">So many of its first steps are known already.</param>
        public bool Read(string text, int skip, int most, List<Run> added = null)
        {
            var read = new List<Run>();
            long steps = 0;
            for (int i = 0; i < text.Length;)
            {
                int keys = Letters.IndexOf(text[i++]);
                if (keys < 0) return false;
                long count = 0;
                bool counted = false;
                for (; i < text.Length && text[i] >= '0' && text[i] <= '9'; i++)
                {
                    counted = true;
                    count = count * 10 + text[i] - '0';
                    if (count > 1000000) return false;
                }
                if (!counted) count = 1;
                steps += count;
                read.Add(new Run { Keys = (Keys)keys, Count = (int)count });
            }
            if (steps - skip > most) return false;
            foreach (var run in read)
            {
                int left = run.Count - skip;
                skip = System.Math.Max(0, skip - run.Count);
                if (left <= 0) continue;
                Add(run.Keys, left);
                added?.Add(new Run { Keys = run.Keys, Count = left });
            }
            return true;
        }
    }
}

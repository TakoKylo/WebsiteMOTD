using System;
using System.Collections.Generic;

namespace WebsiteMOTD.Arcade
{
    /// <summary>
    /// The sounds of the machines, made of what the chips of their time could do: a pulse, a triangle and noise. They
    /// come out of a small speaker in a wooden box, without anything deep or sharp. Nothing in here knows of Unity.
    /// </summary>
    internal static class Chip
    {
        public const int Rate = 24000;

        private enum Wave { Pulse, Thin, Triangle, Noise }

        /// <summary>One tone: when, from which pitch to which, how long, how loud.</summary>
        private struct Tone
        {
            public Wave Wave;
            public float At, From, To, Seconds, Loud;
        }

        private static Tone T(Wave wave, float at, float from, float to, float seconds, float loud) => new Tone { Wave = wave, At = at, From = from, To = to, Seconds = seconds, Loud = loud };

        private static float Note(int key) => 440f * (float)Math.Pow(2.0, (key - 69) / 12.0);

        private static List<Tone> Tune(Wave wave, float each, float loud, params int[] keys)
        {
            var all = new List<Tone>();
            for (int i = 0; i < keys.Length; i++) if (keys[i] > 0) all.Add(T(wave, i * each, Note(keys[i]), Note(keys[i]), i == keys.Length - 1 ? each * 3f : each * 0.95f, loud));
            return all;
        }

        /// <summary>What each sound is made of. Those of one game come first, then those that several have.</summary>
        private static List<Tone> Recipe(string kind, string sound)
        {
            var name = sound.Split(' ');
            int number = name.Length > 1 && int.TryParse(name[name.Length - 1], out int n) ? n : 0;
            switch (kind + " " + sound)
            {
                case "martian start": return Tune(Wave.Thin, 0.085f, 0.5f, 69, 72, 76, 81, 76, 81, 84);
                case "martian shoot": return new List<Tone> { T(Wave.Pulse, 0f, 1700f, 280f, 0.17f, 0.36f) };
                case "martian hit": return new List<Tone> { T(Wave.Noise, 0f, 5200f, 900f, 0.16f, 0.42f), T(Wave.Pulse, 0f, 620f, 180f, 0.13f, 0.3f) };
                case "martian snow": return new List<Tone> { T(Wave.Noise, 0f, 9000f, 5000f, 0.05f, 0.16f) };
                case "martian saucer": return new List<Tone> { T(Wave.Thin, 0f, 700f, 930f, 0.12f, 0.14f), T(Wave.Thin, 0.12f, 930f, 700f, 0.12f, 0.14f) };
                case "martian saucer hit": return Tune(Wave.Pulse, 0.055f, 0.42f, 72, 76, 79, 84, 79, 84, 88);
                case "martian tick": return new List<Tone> { T(Wave.Pulse, 0f, 1300f, 1100f, 0.035f, 0.25f) };
                case "glacier ready": return new List<Tone> { T(Wave.Pulse, 0f, 440f, 440f, 0.2f, 0.42f) };
                case "glacier go": return new List<Tone> { T(Wave.Pulse, 0f, 880f, 880f, 0.5f, 0.42f) };
                case "glacier start": return Tune(Wave.Thin, 0.07f, 0.45f, 76, 79, 83, 88);
                case "glacier gate": return Tune(Wave.Pulse, 0.075f, 0.42f, 79, 84, 88, 91);
                case "glacier pass": return new List<Tone> { T(Wave.Thin, 0f, 1200f, 1250f, 0.05f, 0.32f), T(Wave.Thin, 0.07f, 1600f, 1650f, 0.08f, 0.32f) };
                case "glacier penguin": return new List<Tone> { T(Wave.Pulse, 0f, 700f, 1500f, 0.09f, 0.45f), T(Wave.Pulse, 0.1f, 1450f, 420f, 0.22f, 0.45f), T(Wave.Noise, 0f, 4200f, 1500f, 0.14f, 0.3f) };
                case "glacier bump": return new List<Tone> { T(Wave.Noise, 0f, 2600f, 700f, 0.2f, 0.5f), T(Wave.Triangle, 0f, 300f, 170f, 0.14f, 0.3f) };
                case "glacier hurry": return new List<Tone> { T(Wave.Pulse, 0f, 1050f, 1050f, 0.07f, 0.4f), T(Wave.Pulse, 0.11f, 1050f, 1050f, 0.07f, 0.4f) };
                case "glacier snow road": return new List<Tone> { T(Wave.Noise, 0f, 3400f, 2200f, 0.11f, 0.13f) };
                case "slap start": return Tune(Wave.Pulse, 0.08f, 0.45f, 67, 67, 72, 0, 67, 72, 76);
                case "slap shoot": return new List<Tone> { T(Wave.Pulse, 0f, 300f, 640f, 0.09f, 0.4f) };
                case "slap stick": return new List<Tone> { T(Wave.Pulse, 0f, 420f, 400f, 0.055f, 0.42f) };
                case "slap slap": return new List<Tone> { T(Wave.Noise, 0f, 8000f, 2600f, 0.09f, 0.55f), T(Wave.Pulse, 0.01f, 260f, 1250f, 0.2f, 0.42f) };
                case "slap board": return new List<Tone> { T(Wave.Triangle, 0f, 330f, 300f, 0.04f, 0.4f) };
                case "slap goal": return new List<Tone> { T(Wave.Pulse, 0f, 466f, 466f, 0.28f, 0.45f), T(Wave.Pulse, 0.3f, 466f, 466f, 0.28f, 0.45f), T(Wave.Pulse, 0.6f, 466f, 466f, 0.5f, 0.45f), T(Wave.Thin, 0f, 587f, 587f, 0.28f, 0.3f), T(Wave.Thin, 0.3f, 587f, 587f, 0.28f, 0.3f), T(Wave.Thin, 0.6f, 587f, 587f, 0.5f, 0.3f) };
                case "slap save": return new List<Tone> { T(Wave.Pulse, 0f, 520f, 250f, 0.13f, 0.42f) };
                case "slap clear": return Tune(Wave.Pulse, 0.1f, 0.45f, 72, 72, 72, 76, 74, 76, 79, 84);
                case "claw drop": return new List<Tone> { T(Wave.Pulse, 0f, 500f, 760f, 0.09f, 0.3f), T(Wave.Pulse, 0.1f, 760f, 500f, 0.12f, 0.3f) };
                case "claw grab": return new List<Tone> { T(Wave.Noise, 0f, 3000f, 1400f, 0.05f, 0.4f), T(Wave.Triangle, 0.04f, 420f, 300f, 0.06f, 0.4f) };
                case "claw slip": return new List<Tone> { T(Wave.Pulse, 0f, 660f, 620f, 0.16f, 0.36f), T(Wave.Pulse, 0.18f, 560f, 520f, 0.16f, 0.36f), T(Wave.Pulse, 0.36f, 470f, 300f, 0.5f, 0.36f) };
                case "claw win": return Tune(Wave.Pulse, 0.09f, 0.45f, 72, 76, 79, 84, 0, 79, 84, 88);
                case "hockey goal": return new List<Tone> { T(Wave.Pulse, 0f, 392f, 392f, 0.9f, 0.4f), T(Wave.Thin, 0f, 494f, 494f, 0.9f, 0.3f), T(Wave.Thin, 0f, 587f, 587f, 0.9f, 0.22f) };
                case "hockey serve": return new List<Tone> { T(Wave.Pulse, 0f, 784f, 784f, 0.12f, 0.35f) };
                case "hockey won": return Tune(Wave.Pulse, 0.11f, 0.45f, 67, 72, 76, 79, 0, 76, 79);
                case "hockey lost": return Tune(Wave.Pulse, 0.2f, 0.36f, 67, 66, 65, 64);
            }
            switch (name[0])
            {
                // Four steps, always the same four
                case "step": return new List<Tone> { T(Wave.Triangle, 0f, new[] { 262f, 233f, 220f, 208f }[number & 3], new[] { 247f, 220f, 208f, 196f }[number & 3], 0.075f, 0.42f) };
                case "block": return new List<Tone> { T(Wave.Pulse, 0f, Note(88 - 2 * number), Note(88 - 2 * number), 0.07f, 0.38f) };
                case "extra": return new List<Tone> { T(Wave.Pulse, 0f, 988f, 988f, 0.075f, 0.42f), T(Wave.Pulse, 0.08f, 1319f, 1319f, 0.3f, 0.42f) };
                case "dead": return new List<Tone> { T(Wave.Noise, 0f, 5000f, 500f, 0.5f, 0.45f), T(Wave.Pulse, 0f, 520f, 160f, 0.45f, 0.36f) };
                case "over": return Tune(Wave.Pulse, 0.17f, 0.4f, 72, 67, 64, 60);
                default: return null;
            }
        }

        /// <summary>The sound, or null if there is no such.</summary>
        public static float[] Make(string kind, string sound)
        {
            var tones = Recipe(kind, sound);
            if (tones == null) return null;
            float seconds = 0f;
            foreach (var tone in tones) seconds = Math.Max(seconds, tone.At + tone.Seconds);
            var all = new float[(int)((seconds + 0.06f) * Rate)];
            foreach (var tone in tones) Add(all, tone);
            Box(all);
            return all;
        }

        private static void Add(float[] to, Tone tone)
        {
            int from = (int)(tone.At * Rate), many = (int)(tone.Seconds * Rate);
            double phase = 0.0;
            uint noise = 0x1F35u;
            float bit = 1f;
            for (int i = 0; i < many && from + i < to.Length; i++)
            {
                float t = i / (float)many, pitch = tone.From * (float)Math.Pow(tone.To / tone.From, t);
                double before = phase;
                phase += pitch / Rate;
                float v;
                if (tone.Wave == Wave.Noise)
                {
                    if ((int)phase != (int)before)
                    {
                        noise = noise >> 1 ^ (uint)-(int)(noise & 1u) & 0xB400u;
                        bit = (noise & 1u) != 0u ? 1f : -1f;
                    }
                    v = bit;
                }
                else
                {
                    double at = phase - Math.Floor(phase);
                    v = tone.Wave == Wave.Triangle ? (float)(4.0 * Math.Abs(at - 0.5) - 1.0) * 1.5f : at < (tone.Wave == Wave.Thin ? 0.25 : 0.5) ? 1f : -1f;
                }
                // Sixteen steps of loudness, down to nothing, and no click at either end
                float loud = (float)Math.Ceiling(15.0 * Math.Pow(1.0 - t, 0.7)) / 15f;
                to[from + i] += v * tone.Loud * loud * Math.Min(1f, Math.Min(i, many - i) / 40f);
            }
        }

        /// <summary>The speaker: what is below 200 Hz and above 5000 Hz doesn't get out of it, and the box rings a little.</summary>
        private static void Box(float[] x)
        {
            float low = 0f, low2 = 0f, soft = 0f, soft2 = 0f;
            const float deep = 2f * (float)Math.PI * 190f / Rate, sharp = 0.68f;
            for (int i = 0; i < x.Length; i++)
            {
                low += (x[i] - low) * deep;
                float a = x[i] - low;
                low2 += (a - low2) * deep;
                a -= low2;
                soft += (a - soft) * sharp;
                soft2 += (soft - soft2) * sharp;
                x[i] = (float)Math.Tanh(soft2 * 1.1f);
            }
        }

        /// <summary>A motor, at a hundred turns a second: half a second that goes round without a seam.</summary>
        public static float[] Hum()
        {
            var all = new float[Rate / 2];
            for (int i = 0; i < all.Length; i++)
            {
                double t = i / (double)Rate, v = 0.0;
                for (int k = 1; k <= 24; k++) v += Math.Sin(2.0 * Math.PI * 100.0 * k * t + k * k * 0.7) / (k < 3 ? 6.0 : k + 1.0) * (k % 3 == 0 ? 1.5 : 1.0);
                v += 0.12 * Math.Sin(2.0 * Math.PI * 4.0 * t) * Math.Sin(2.0 * Math.PI * 300.0 * t);
                all[i] = (float)Math.Tanh(v * 0.55) * 0.5f;
            }
            return all;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using WebsiteMOTD.Arcade;

namespace WebsiteMOTD
{
    /// <summary>What the machines in the arcade have to say. The sounds are made when they are first wanted, see <see cref="Chip"/>.</summary>
    internal static class CinemaChips
    {
        private const float Own = 0.34f, Others = 0.24f, Near = 0.9f;
        private const float OwnHum = 0.10f, OthersHum = 0.07f;

        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private static AudioClip hum;

        private static AudioClip Clip(string name, float[] sound)
        {
            var clip = AudioClip.Create(name, sound.Length, 1, Chip.Rate, false);
            clip.SetData(sound, 0);
            return clip;
        }

        public static void Say(string kind, string sound, Vector3 where, bool isMine)
        {
            string name = kind + " " + sound;
            if (!clips.TryGetValue(name, out var clip))
            {
                var made = Chip.Make(kind, sound);
                clips[name] = clip = made == null ? null : Clip(name, made);
            }
            if (clip) CinemaSound.Say(clip, where, isMine ? Own : Others, Near);
        }

        /// <summary>The motor of one machine.</summary>
        internal sealed class Hum
        {
            private readonly AudioSource source;
            private float volume, pitch;

            public Hum(Vector3 where)
            {
                if (!hum) hum = Clip("hum", Chip.Hum());
                source = CinemaSound.Voice(where, Near);
                if (!source) return;
                source.clip = hum;
                source.loop = true;
                source.volume = 0f;
            }

            /// <param name="tone">Turns a second, 0 to be quiet.</param>
            public void Set(int tone, bool isMine)
            {
                volume = tone > 0 ? isMine ? OwnHum : OthersHum : 0f;
                if (tone > 0) pitch = tone / 100f;
            }

            public void Tick()
            {
                if (!source || volume <= 0f && source.volume <= 0f) return;
                source.volume = Mathf.MoveTowards(source.volume, volume, Time.unscaledDeltaTime * 0.8f);
                source.pitch = Mathf.MoveTowards(source.pitch, pitch, Time.unscaledDeltaTime * 6f);
                if (source.volume <= 0f) source.Stop();
                else if (!source.isPlaying) source.Play();
            }

            public void Remove()
            {
                if (source) Object.Destroy(source.gameObject);
            }
        }
    }
}

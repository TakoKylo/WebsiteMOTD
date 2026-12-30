using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Audio;
using Random = UnityEngine.Random;

namespace WebsiteMOTD
{
    /// <summary>
    /// What the cinema sounds like, apart from the film: the city outside, the lobby with its music, popcorn and
    /// arcade, doors, the curtain, and steps in place of skates. All of it goes through the game's own mixer, so
    /// its volume sliders are for this too. What the recordings are and where they come from is in tools\cinema.
    /// </summary>
    internal static class CinemaSound
    {
        // ---- what goes on all the time ----

        /// <summary>A sound that never ends: everywhere at once, or from a place.</summary>
        private sealed class Loop
        {
            public AudioSource Source;
            public AudioLowPassFilter Muffle;
            public AudioHighPassFilter Thin;
            public Func<Vector3, float> Loudness;       // where the ears are: 0 to 1
            public Func<Vector3, float> Muffled;        // the same: 0 as it is, 1 as through a wall
            public float Volume, Seconds = 0.6f, Now;
        }

        private static readonly List<Loop> loops = new List<Loop>();
        private static GameObject root;
        private static AudioMixerGroup game, ambient, music;
        private static AudioReverbZone echo;

        public static void Start()
        {
            root = new GameObject("Sound");
            root.transform.SetParent(CinemaView.Root, false);
            FindMixer();
            sets.Clear();
            last.Clear();

            Everywhere("city", 0.5f, ambient, City);
            Everywhere("lobby", 0.4f, ambient, Lobby);
            Everywhere("hall", 0.3f, ambient, Hall);
            Everywhere("music", 0.9f, music, Music, MusicMuffled);
            From("popcorn", "popcorn", 0.8f, 2.2f);
            From("arcade", "arcade", 0.6f, 2.4f);
            From("hockey-air", "air hockey", 0.55f, 1.8f, () => CinemaHockey.IsOn ? 1f : 0f);
            From("neon", "snack bar", 0.15f, 2f);
            From("neon", "board front", 0.2f, 3f);
            From("projector", "projector", 1f, 4f, () => CinemaShow.IsFilmOn ? 1f : 0f);
            From("curtain", "screen", 0.9f, 18f, () => CinemaShow.CurtainMoves ? 1f : 0f, 0.25f);

            var zone = new GameObject("Echo");
            zone.transform.SetParent(root.transform, false);
            echo = zone.AddComponent<AudioReverbZone>();
            echo.minDistance = 20f;
            echo.maxDistance = 25f;
            echo.reverbPreset = AudioReverbPreset.User;
            echoNow = EchoAt(CinemaLook.Eye);
        }

        public static void Stop()
        {
            foreach (var steps in walking.Values) Unmute(steps);
            walking.Clear();
            loops.Clear();
            voices.Clear();
            sets.Clear();
            last.Clear();
            if (root) UnityEngine.Object.Destroy(root);
            root = null;
            echo = null;
            game = ambient = music = null;
        }

        private static void FindMixer()
        {
            var manager = UnityEngine.Object.FindAnyObjectByType<AudioManager>();
            var mixer = manager ? AccessTools.Field(typeof(AudioManager), "mixer")?.GetValue(manager) as AudioMixer : null;
            if (!mixer) return;
            AudioMixerGroup Group(string name) => mixer.FindMatchingGroups(name).FirstOrDefault(group => group.name == name);
            game = Group("Game");
            ambient = Group("Ambient");
            music = Group("Music");
        }

        private static Loop Add(string clip, float volume, AudioMixerGroup group)
        {
            var sound = CinemaBundle.Clip(clip);
            if (!sound) return null;
            var host = new GameObject("Loop " + clip);
            host.transform.SetParent(root.transform, false);
            var source = host.AddComponent<AudioSource>();
            source.clip = sound;
            source.loop = true;
            source.playOnAwake = false;
            source.volume = 0f;
            source.dopplerLevel = 0f;
            source.priority = 60;
            source.outputAudioMixerGroup = group;
            source.spatialBlend = 0f;
            source.reverbZoneMix = 0f;
            var loop = new Loop { Source = source, Volume = volume };
            loops.Add(loop);
            return loop;
        }

        private static void Everywhere(string clip, float volume, AudioMixerGroup group, Func<Vector3, float> loudness, Func<Vector3, float> muffled = null)
        {
            var loop = Add(clip, volume, group);
            if (loop == null) return;
            loop.Loudness = loudness;
            loop.Muffled = muffled;
            if (muffled == null) return;
            loop.Muffle = loop.Source.gameObject.AddComponent<AudioLowPassFilter>();
            loop.Thin = loop.Source.gameObject.AddComponent<AudioHighPassFilter>();
        }

        /// <param name="near">Up to so many metres away it has its full volume, twice as far half of that.</param>
        /// <param name="on">Whether it can be heard just now, or how much of it.</param>
        private static void From(string clip, string place, float volume, float near, Func<float> on = null, float seconds = 0.6f)
        {
            var at = CinemaView.Root.Find("Places/" + place);
            var loop = at ? Add(clip, volume, ambient) : null;
            if (loop == null) return;
            loop.Seconds = seconds;
            var source = loop.Source;
            source.transform.position = at.position;
            source.spatialBlend = 1f;
            source.spread = 40f;
            source.reverbZoneMix = 0.6f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = near;
            source.maxDistance = 60f;
            source.priority = 90;
            var room = at.position.Room();
            loop.Loudness = ears => (on?.Invoke() ?? 1f) * Between(room, ears.Room());
        }

        /// <summary>How much of a sound gets from one room into another.</summary>
        private static float Between(CinemaPlan.Room from, CinemaPlan.Room to)
        {
            if (from == to) return 1f;
            float share = 1f;
            if (Mathf.Min((int)from, (int)to) == 0) share *= 0.10f + 0.35f * CinemaDoors.EntranceOpen;
            if (Mathf.Max((int)from, (int)to) == 2) share *= 0.06f + 0.35f * CinemaDoors.HallOpen;
            return share;
        }

        private static float City(Vector3 ears) => ears.z < CinemaPlan.Doors
            ? Mathf.Lerp(1f, 0.8f, (ears.z - CinemaPlan.Facade + 3f) / 5f)
            : (0.10f + 0.30f * CinemaDoors.EntranceOpen) * Mathf.Clamp01(1f - (ears.z - CinemaPlan.Doors) / 14f);

        private static float Lobby(Vector3 ears)
        {
            if (ears.z < CinemaPlan.Doors) return (0.05f + 0.25f * CinemaDoors.EntranceOpen) * Mathf.Clamp01(1f + (ears.z - CinemaPlan.Doors) / 9f);
            if (ears.IsStairwell()) return 0.7f;
            return !ears.IsInHall() ? 1f : (0.10f + (ears.IsUpstairs() ? 0.12f : 0.4f * CinemaDoors.HallOpen)) * Mathf.Clamp01(1f - ears.IntoHall() / 12f);
        }

        // Downstairs one gets there by a passage, and to the balcony through a curtain.
        private static float Hall(Vector3 ears) => ears.IsUpstairs() || ears.IsStairwell() ? Mathf.Clamp01((ears.z + 1f) / 3f) : Mathf.Clamp01((ears.z - CinemaPlan.LobbyTo) / 7f);

        /// <summary>In the lobby from the ceiling, outside through the doors, and in the hall while the lights are up.</summary>
        private static float Music(Vector3 ears)
        {
            if (ears.z < CinemaPlan.Doors) return (0.14f + 0.4f * CinemaDoors.EntranceOpen) * Mathf.Clamp01(1f + (ears.z - CinemaPlan.Doors) / 13f);
            if (!ears.IsInHall()) return ears.IsStairwell() ? 0.8f : 1f;
            float before = Mathf.Clamp01((CinemaShow.House - 0.45f) / 0.25f) * 0.75f, through = 0.12f * Mathf.Clamp01(1f - ears.IntoHall() / 9f);
            return Mathf.Max(before, through);
        }

        private static float MusicMuffled(Vector3 ears) => ears.z < CinemaPlan.Doors ? 1f - 0.7f * CinemaDoors.EntranceOpen
            : ears.IsInHall() && CinemaShow.House < 0.6f ? 1f - 0.6f * CinemaDoors.HallOpen : 0f;

        // ---- every frame ----

        public static void LateTick()
        {
            if (!root) return;
            var ears = CinemaLook.Eye;
            float step = Time.unscaledDeltaTime;
            foreach (var loop in loops)
            {
                loop.Now = Mathf.MoveTowards(loop.Now, loop.Loudness(ears), step / loop.Seconds);
                loop.Source.volume = loop.Now * loop.Volume;
                // Also after the player has plugged in a headset: that stops everything.
                if (loop.Now > 0.002f && !loop.Source.isPlaying) loop.Source.Play();
                else if (loop.Now <= 0.002f && loop.Source.isPlaying) loop.Source.Pause();
                if (!loop.Muffle) continue;
                // A real wall lets the deep notes through. Without their tune those are only thumps in the night, so they stay inside too.
                float wall = Mathf.Sqrt(loop.Muffled(ears));
                loop.Muffle.cutoffFrequency = Mathf.Lerp(21000f, 1500f, wall);
                loop.Thin.cutoffFrequency = Mathf.Lerp(10f, 300f, wall);
            }
            Echo(ears, step);
            Walk();
        }

        // ---- the echo of each room ----

        private struct Sounding
        {
            public float Room, High, Seconds, HighSeconds, Early, Late;     // the first two and the last two in hundredths of a decibel
        }

        private static readonly Sounding[] Rooms =
        {
            new Sounding { Room = -2300f, High = -900f, Seconds = 1.5f, HighSeconds = 0.6f, Early = -2300f, Late = -1700f },
            new Sounding { Room = -1500f, High = -1100f, Seconds = 1.3f, HighSeconds = 0.5f, Early = -1400f, Late = -300f },
            new Sounding { Room = -1600f, High = -1500f, Seconds = 1.1f, HighSeconds = 0.45f, Early = -1900f, Late = -600f },
        };

        private static Sounding echoNow;

        private static Sounding EchoAt(Vector3 ears) => Rooms[(int)ears.Room()];

        private static void Echo(Vector3 ears, float step)
        {
            var to = EchoAt(ears);
            float share = 1f - Mathf.Exp(-step * 4f);
            echoNow.Room = Mathf.Lerp(echoNow.Room, to.Room, share);
            echoNow.High = Mathf.Lerp(echoNow.High, to.High, share);
            echoNow.Seconds = Mathf.Lerp(echoNow.Seconds, to.Seconds, share);
            echoNow.HighSeconds = Mathf.Lerp(echoNow.HighSeconds, to.HighSeconds, share);
            echoNow.Early = Mathf.Lerp(echoNow.Early, to.Early, share);
            echoNow.Late = Mathf.Lerp(echoNow.Late, to.Late, share);
            echo.transform.position = ears;
            echo.room = (int)echoNow.Room;
            echo.roomHF = (int)echoNow.High;
            echo.decayTime = echoNow.Seconds;
            echo.decayHFRatio = echoNow.HighSeconds;
            echo.reflections = (int)echoNow.Early;
            echo.reverb = (int)echoNow.Late;
        }

        // ---- steps ----

        private sealed class Steps
        {
            public Vector3 At;
            public float Since;             // metres since the last one
            public bool Sat, IsSeen, IsNew = true;
            public StickPositioner Hands;
            public readonly List<AudioSource> Muted = new List<AudioSource>();
        }

        private const float Stride = 1.05f, FastStride = 1.55f;

        private static readonly Dictionary<PlayerBody, Steps> walking = new Dictionary<PlayerBody, Steps>();
        private static readonly List<PlayerBody> gone = new List<PlayerBody>();

        private static void Walk()
        {
            foreach (var steps in walking.Values) steps.IsSeen = false;
            foreach (var body in PlayerRegistry.GetPlayerBodies())
            {
                if (!body || !body.Player) continue;
                if (!walking.TryGetValue(body, out var steps)) walking[body] = steps = new Steps();
                steps.IsSeen = true;
                Hush(body, steps);
                Step(body, steps);
            }
            foreach (var one in walking) if (!one.Value.IsSeen) gone.Add(one.Key);
            foreach (var body in gone) walking.Remove(body);
            gone.Clear();
        }

        private static void Step(PlayerBody body, Steps steps)
        {
            var at = body.transform.position;
            bool sits = CinemaPlan.IsSeated(at.x, at.y, at.z), isMe = body.Player.IsLocalPlayer;
            var moved = at - steps.At;
            steps.At = at;
            if (steps.IsNew)
            {
                steps.IsNew = false;
                steps.Sat = sits;
                return;
            }
            if (sits != steps.Sat)
            {
                steps.Sat = sits;
                steps.Since = 0f;
                if (at.IsInHall()) Play(sits ? "seat-down" : "seat-up", at + Vector3.up * 0.4f, 0.55f, 2.5f);
                return;
            }
            float up = moved.y;
            moved.y = 0f;
            float distance = moved.magnitude, seconds = Mathf.Max(0.001f, Time.deltaTime), speed = distance / seconds;
            // Put somewhere else, or in the air: up or down faster than any stairs go
            if (sits || distance > 1f || Mathf.Abs(up) > Mathf.Max(2.2f * seconds, 0.62f * distance) || speed < 0.4f) return;
            steps.Since += distance;
            float share = Mathf.InverseLerp(1.5f, 6.5f, speed);
            if (steps.Since < Mathf.Lerp(Stride, FastStride, share)) return;
            steps.Since = 0f;
            Play(CinemaPlan.IsSoft(at.x, at.y, at.z) ? "step-soft" : "step-hard", at + Vector3.up * 0.1f, Mathf.Lerp(0.38f, 0.75f, share) * (isMe ? 0.8f : 1f), 2.2f, 170);
        }

        // The sounds of skates, and of a stick that isn't there
        private static readonly System.Reflection.FieldInfo[] OfBody = new[] { "windAudioSource", "iceAudioSource", "gruntAudioSource" }.Select(name => AccessTools.Field(typeof(PlayerBody), name)).ToArray(),
            OfStick = new[] { "windAudioSource", "iceHitAudioSource", "iceDragAudioSource" }.Select(name => AccessTools.Field(typeof(StickPositioner), name)).ToArray();

        private static void Hush(PlayerBody body, Steps steps)
        {
            var hands = body.Player.StickPositioner;
            if (steps.Muted.Count > 0 && steps.Hands == hands) return;
            steps.Hands = hands;
            Mute(OfBody, body);
            if (hands) Mute(OfStick, hands);

            void Mute(System.Reflection.FieldInfo[] fields, Component on)
            {
                foreach (var field in fields)
                {
                    if (!(field?.GetValue(on) is Component part) || !part || !part.TryGetComponent<AudioSource>(out var source) || source.mute) continue;
                    source.mute = true;
                    steps.Muted.Add(source);
                }
            }
        }

        private static void Unmute(Steps steps)
        {
            foreach (var source in steps.Muted) if (source) source.mute = false;
        }

        // ---- single sounds ----

        private const int Voices = 24;
        private static readonly List<AudioSource> voices = new List<AudioSource>();
        private static readonly Dictionary<string, AudioClip[]> sets = new Dictionary<string, AudioClip[]>();
        private static readonly Dictionary<string, int> last = new Dictionary<string, int>();

        /// <summary>A door that begins to open or to shut.</summary>
        public static void Door(Vector3 middle, bool opens, bool isHall)
        {
            if (!root) return;
            string name = (isHall ? "hall-door-" : "door-") + (opens ? "open" : "shut");
            // Shut, it is heard when it gets there.
            Play(name, middle + Vector3.up * 1.2f, isHall ? 0.5f : 0.6f, 2.5f, 110, opens ? 0f : 0.55f);
        }

        /// <summary>The till, which rings when somebody pays.</summary>
        public static readonly Vector3 Till = new Vector3(0f, CinemaPlan.Deck + 1.35f, CinemaPlan.BarFront + 0.46f);

        /// <summary>One of a set, at a place.</summary>
        public static void Say(string set, Vector3 where, float volume, float near)
        {
            if (root) Play(set, where, volume, near);
        }

        /// <summary>A sound that isn't from the recordings.</summary>
        public static void Say(AudioClip clip, Vector3 where, float volume, float near)
        {
            if (root) Play(clip, where, volume, 1f, near, 100, 0f);
        }

        /// <summary>A source of its own at a place, for whoever wants to play something there for longer. Null while there are no sounds.</summary>
        public static AudioSource Voice(Vector3 where, float near)
        {
            if (!root) return null;
            var voice = MakeVoice();
            voice.transform.position = where;
            voice.minDistance = near;
            voice.priority = 120;
            return voice;
        }

        private static float nextPatter;

        /// <summary>Small things that come down, so many in this frame.</summary>
        public static void Patter(Vector3 where, int landed)
        {
            if (!root || Time.unscaledTime < nextPatter) return;
            nextPatter = Time.unscaledTime + 0.075f;
            Play("patter", where, Mathf.Min(0.5f, 0.1f + landed * 0.035f), 1.6f, 180);
        }

        /// <summary>One of a set, "step-soft-1", "step-soft-2" and so on, but not the same twice.</summary>
        private static void Play(string set, Vector3 where, float volume, float near, int priority = 128, float delay = 0f)
        {
            if (!sets.TryGetValue(set, out var clips)) sets[set] = clips = CinemaBundle.Clips(set + "-");
            if (clips.Length == 0) return;
            last.TryGetValue(set, out int before);
            int next = clips.Length == 1 ? 0 : (before + Random.Range(1, clips.Length)) % clips.Length;
            last[set] = next;
            Play(clips[next], where, volume * Random.Range(0.85f, 1f), Random.Range(0.94f, 1.06f), near, priority, delay);
        }

        private static void Play(AudioClip clip, Vector3 where, float volume, float pitch, float near, int priority, float delay)
        {
            volume *= Between(where.Room(), CinemaLook.Eye.Room());
            if (volume < 0.02f || (where - CinemaLook.Eye).sqrMagnitude > 45f * 45f) return;
            var voice = Free();
            voice.transform.position = where;
            voice.clip = clip;
            voice.volume = Mathf.Clamp01(volume);
            voice.pitch = pitch;
            voice.minDistance = near;
            voice.priority = priority;
            if (delay > 0f) voice.PlayDelayed(delay);
            else voice.Play();
        }

        private static AudioSource Free()
        {
            foreach (var voice in voices) if (!voice.isPlaying) return voice;
            if (voices.Count >= Voices) return voices.OrderByDescending(voice => voice.time).First();
            var made = MakeVoice();
            voices.Add(made);
            return made;
        }

        private static AudioSource MakeVoice()
        {
            var made = new GameObject("Voice").AddComponent<AudioSource>();
            made.transform.SetParent(root.transform, false);
            made.playOnAwake = false;
            made.dopplerLevel = 0f;
            made.spatialBlend = 1f;
            made.rolloffMode = AudioRolloffMode.Logarithmic;
            made.maxDistance = 60f;
            made.outputAudioMixerGroup = game;
            return made;
        }
    }
}

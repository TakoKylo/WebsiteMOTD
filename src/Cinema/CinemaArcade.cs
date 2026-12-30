using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using WebsiteMOTD.Arcade;
using Canvas = WebsiteMOTD.Arcade.Canvas;
using Keys = WebsiteMOTD.Arcade.Keys;
using Random = UnityEngine.Random;

namespace WebsiteMOTD
{
    /// <summary>
    /// The screens and the sticks of the eight cabinets. While somebody plays there, everybody sees their game. The
    /// others show off: the title, the best scores, and a robot that plays for a while.
    ///
    /// The games are worked out and drawn beside the main thread, one picture after the other, and only the finished
    /// picture is handed over here.
    /// </summary>
    internal static class CinemaArcade
    {
        private const float Watched = 17f;              // metres from which one can still see something on a screen
        private const float Heard = 9f;                 // and from which one can hear it
        private const int Burst = 30;                   // so many steps at once are not for the ears
        private const float IdleSeconds = 1f / 12f;     // between two pictures when nobody plays
        private const int IdleSteps = Machine.StepsASecond / 12;
        private const int TitleSteps = 9 * Machine.StepsASecond, DemoSteps = 24 * Machine.StepsASecond;       // for as long, more or less
        private const int Levels = 5;                   // of the picture, each half as large as the one before
        private const float Bright = 1.75f;
        private const float Tilt = 15f;                 // degrees, a stick that is pushed

        private static readonly int Picture = Shader.PropertyToID("_Picture"), Size = Shader.PropertyToID("_Size");
        private static readonly List<Screen> screens = new List<Screen>();
        private static bool complained;

        public static void Start()
        {
            if (!CinemaProps.Any) return;
            var places = CinemaView.Root.Find("Places");
            if (!places) return;
            for (int i = 0; i < CinemaPlan.Cabinets; i++)
            {
                var place = places.Find("cabinet " + i);
                if (place) screens.Add(new Screen(i, place, places.Find("stick " + i + " 0"), places.Find("stick " + i + " 1")));
            }
        }

        public static void Stop()
        {
            foreach (var screen in screens) screen.Remove();
            screens.Clear();
        }

        public static void Tick()
        {
            foreach (var screen in screens) screen.Tick();
        }

        public static void View(int number, out Vector3 eye, out Quaternion look, out float field)
        {
            var screen = screens.Find(one => one.Number == number);
            var at = screen != null ? screen.Place.position : new Vector3(CinemaPlan.LobbyHalf - 0.57f, CinemaPlan.Deck + 1.33f, CinemaPlan.CabinetZ(number));
            var towards = screen != null ? screen.Place.forward : Vector3.left;
            var up = screen != null ? screen.Place.up : Vector3.up;
            // A little lower than the middle, so that there is room below it for a line of text
            eye = at + towards * 0.63f - up * 0.02f;
            look = Quaternion.LookRotation(-towards, up);
            field = 42f;
        }

        private sealed class Screen
        {
            public readonly int Number;
            public readonly Transform Place;

            private readonly int kind;
            private readonly CinemaProps.Prop glass;
            private readonly CinemaProps.Prop[] sticks = new CinemaProps.Prop[2];
            private readonly Quaternion[] upright = new Quaternion[2];
            private readonly Texture2D picture;
            private readonly Canvas canvas = new Canvas(Game.Width, Game.Height);
            private readonly uint[][] levels = new uint[Levels][];
            private readonly List<Keys> due = new List<Keys>();
            private readonly CinemaChips.Hum hum;

            private CinemaPlay.Round round;
            private Game game;
            private Task job;
            private Game worked;            // the game the job is about
            private bool drew, silent;
            private int shownSteps;         // of the show for nobody
            private int titleSteps, showSteps;      // how long the title is up, and all of it
            private float nextIdle;
            private Vector2 pushed;

            public Screen(int number, Transform place, Transform left, Transform right)
            {
                Number = number;
                Place = place;
                kind = CinemaPlay.KindOf(number);
                picture = new Texture2D(Game.Width, Game.Height, TextureFormat.RGBA32, Levels, false) { name = "Arcade " + number, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
                for (int i = 0; i < Levels; i++) levels[i] = new uint[Math.Max(1, Game.Width >> i) * Math.Max(1, Game.Height >> i)];
                glass = CinemaProps.Make("Display");
                if (glass != null)
                {
                    glass.At.SetPositionAndRotation(place.position, place.rotation);
                    glass.At.localScale = new Vector3(place.localScale.x, place.localScale.y, 1f);
                    glass.Numbers.SetTexture(Picture, picture);
                    glass.Numbers.SetVector(Size, new Vector4(Game.Width, Game.Height, 0f, Bright));
                    glass.Moves = false;
                }
                for (int i = 0; i < 2; i++)
                {
                    var at = i == 0 ? left : right;
                    sticks[i] = at ? CinemaProps.Make("stick " + i) : null;
                    if (sticks[i] == null) continue;
                    // Up out of the panel, and its own front away from whoever stands before it
                    upright[i] = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.right, at.forward), at.forward);
                    sticks[i].At.SetPositionAndRotation(at.position, upright[i]);
                    sticks[i].Moves = false;
                }
                hum = new CinemaChips.Hum(place.position);
                nextIdle = Time.unscaledTime + number * 0.011f;
                // Eight that do the same at the same time would look like one.
                titleSteps = 40 + number * 5 % CinemaPlan.Cabinets * TitleSteps / CinemaPlan.Cabinets;
                showSteps = titleSteps + DemoSteps * (6 + number * 3 % CinemaPlan.Cabinets) / 10;
            }

            public void Remove()
            {
                // What is being drawn right now is drawn into nothing.
                glass?.Remove();
                foreach (var stick in sticks) stick?.Remove();
                hum.Remove();
                UnityEngine.Object.Destroy(picture);
            }

            private bool IsWatched()
            {
                if (round != null && round.IsMine) return true;
                var to = Place.position - CinemaLook.Eye;
                return to.sqrMagnitude < Watched * Watched && Vector3.Dot(to, Place.forward) < 0f && Vector3.Dot(to.normalized, CinemaLook.Ahead) > 0.2f;
            }

            public void Tick()
            {
                Collect();
                var now = CinemaPlay.At(Number);
                if (now != round)
                {
                    round = now;
                    game = round?.Machine as Game;
                    due.Clear();
                    shownSteps = 0;
                }
                round?.Take(Time.unscaledDeltaTime, due);
                MoveStick();
                if (job != null) return;            // it hasn't finished the last picture
                bool watched = IsWatched();
                if (round == null)
                {
                    if (!watched || Time.unscaledTime < nextIdle) return;
                    nextIdle = Mathf.Max(nextIdle + IdleSeconds, Time.unscaledTime + IdleSeconds * 0.5f);
                    if (game == null) game = CinemaPlay.MakeGame(kind, Random.Range(1, int.MaxValue));
                    else if (shownSteps > showSteps || game.Now == Game.Phase.Title && shownSteps > titleSteps + 60)
                    {
                        game = CinemaPlay.MakeGame(kind, Random.Range(1, int.MaxValue));
                        shownSteps = 0;
                        titleSteps = TitleSteps * Random.Range(8, 13) / 10;
                        showSteps = titleSteps + DemoSteps * Random.Range(8, 14) / 10;
                    }
                    Work(null, true);
                    shownSteps += IdleSteps;
                }
                // Nobody sees it: no picture. Nobody hears it either: many steps at a time. Not one may get lost, or it is another game.
                else if (due.Count > 0 && (watched || due.Count > 200 || (Place.position - CinemaLook.Eye).sqrMagnitude < Heard * Heard))
                {
                    silent = due.Count > Burst;
                    Work(due.ToArray(), watched);
                    due.Clear();
                }
            }

            /// <summary>Beside the main thread: these steps, and then the picture. Without keys it is the robot who plays.</summary>
            private void Work(Keys[] keys, bool draws)
            {
                var it = worked = game;
                it.Best = CinemaPlay.BestOf(kind);
                drew = draws;
                int from = shownSteps, title = titleSteps;
                job = Task.Run(() =>
                {
                    if (keys != null) foreach (var key in keys) it.Step(key);
                    else for (int i = 0; i < IdleSteps; i++) it.Step(it.Now == Game.Phase.Play ? Robot(it) : from + i == title ? Keys.Fire : Keys.None);
                    if (!draws) return;
                    it.Draw(canvas);
                    if (keys == null && it.Now == Game.Phase.Play) Invite(canvas, from);
                    Shrink();
                });
            }

            private static Keys Robot(Game game) => game is MartianIcing martian ? MartianIcing.Robot(martian) : game is GlacierRacer racer ? GlacierRacer.Robot(racer) : game is SlapORama slap ? SlapORama.Robot(slap) : Keys.None;

            private static void Invite(Canvas canvas, int steps)
            {
                if (steps / 45 % 2 == 0) return;
                uint white = Canvas.Rgb(255, 255, 255);
                canvas.Tint(0, 92, canvas.Width, 17, Canvas.Rgb(0, 0, 0), 170);
                canvas.Centred("STEP UP AND PLAY!", 97, white);
            }

            /// <summary>Upside down, as the graphics card has it, and smaller and smaller.</summary>
            private void Shrink()
            {
                const int width = Game.Width, height = Game.Height;
                for (int y = 0; y < height; y++) Array.Copy(canvas.Dots, y * width, levels[0], (height - 1 - y) * width, width);
                for (int level = 1; level < Levels; level++)
                {
                    uint[] from = levels[level - 1], to = levels[level];
                    int fromWide = width >> level - 1, wide = width >> level, high = height >> level;
                    for (int y = 0; y < high; y++)
                        for (int x = 0; x < wide; x++)
                        {
                            int at = y * 2 * fromWide + x * 2;
                            uint a = from[at], b = from[at + 1], c = from[at + fromWide], d = from[at + fromWide + 1];
                            // Four dots at once, two of their colours at a time
                            uint even = (a & 0x00FF00FF) + (b & 0x00FF00FF) + (c & 0x00FF00FF) + (d & 0x00FF00FF), odd = (a >> 8 & 0x00FF00FF) + (b >> 8 & 0x00FF00FF) + (c >> 8 & 0x00FF00FF) + (d >> 8 & 0x00FF00FF);
                            to[y * wide + x] = even >> 2 & 0x00FF00FF | (odd >> 2 & 0x00FF00FF) << 8;
                        }
                }
            }

            /// <summary>What the job has done, if it has.</summary>
            private void Collect()
            {
                if (job == null || !job.IsCompleted) return;
                var done = job;
                job = null;
                if (done.IsFaulted)
                {
                    if (!complained) Plugin.LogError("Cinema: a machine in the arcade has failed: " + done.Exception?.GetBaseException());
                    complained = true;
                    return;
                }
                if (drew)
                {
                    for (int i = 0; i < Levels; i++) picture.SetPixelData(levels[i], i);
                    picture.Apply(false);
                }
                bool plays = round != null && worked == game;
                if (plays && !silent) foreach (string sound in worked.Heard) CinemaChips.Say(CinemaScores.Kinds[kind], sound, Place.position, round.IsMine);
                worked.Heard.Clear();
                hum.Set(plays ? worked.Hum : 0, round != null && round.IsMine);
            }

            private void MoveStick()
            {
                hum.Tick();
                if (sticks[0] == null) return;
                var keys = round == null ? Keys.None : due.Count > 0 ? due[due.Count - 1] : round.Machine.Keys;
                var to = new Vector2(((keys & Keys.Right) != 0 ? 1f : 0f) - ((keys & Keys.Left) != 0 ? 1f : 0f), ((keys & Keys.Up) != 0 ? 1f : 0f) - ((keys & Keys.Down) != 0 ? 1f : 0f));
                var next = Vector2.MoveTowards(pushed, to, Time.unscaledDeltaTime * 14f);
                sticks[0].Moves = next != pushed;
                if (next == pushed) return;
                pushed = next;
                sticks[0].At.rotation = upright[0] * Quaternion.Euler(pushed.y * Tilt, 0f, -pushed.x * Tilt);
            }
        }
    }
}

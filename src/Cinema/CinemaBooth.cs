using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace WebsiteMOTD
{
    /// <summary>
    /// The photo booth, for one or two. Whoever sits in it sees themselves in the glass, puts something on, picks a place
    /// to be, and turns their head and leans with the mouse. Then it takes four photos. Every machine takes them by
    /// itself, of the players as it has them, and puts them on a strip of paper, which falls out in front of the booth
    /// and after a while hangs on the wall beside it. So everybody has the same strips without any being sent.
    ///
    ///   client to server:   booth|wear|which   booth|scene|which   booth|go
    ///   server to clients:  booth|wear|seat|which   booth|scene|which   booth|go|how many strips there were before   booth|stop
    /// </summary>
    internal static class CinemaBooth
    {
        public const int Seats = 2;
        private const int Shots = 4, Hung = CinemaPlan.PhotosAcross * CinemaPlan.PhotosDown;

        private const float First = 3.3f, Apart = 2.9f;     // seconds until the first photo, and from one to the next
        private const float Looks = 0.95f;                  // so long one stands in the glass
        private const float Develops = 3.1f;                // from the last one until the strip falls out
        private const float Falls = First + (Shots - 1) * Apart + Develops;
        private const float ShownSeconds = 11f;             // the strip in the glass
        private const float LiesSeconds = 6f, LiesMost = 40f;       // in the slot, after they have come out and in all, before it hangs on the wall

        /// <summary>What there is to put on, as it says in the glass. The model has them as "wear 1" and so on.</summary>
        private static readonly string[] Wears =
        {
            "JUST YOURSELF", "CROWN", "TOP HAT", "COWBOY HAT", "PARTY HAT", "POPCORN", "HORNS", "BUNNY EARS", "CHEF'S HAT", "GOAL LIGHT", "3D GLASSES", "STAR GLASSES", "DISGUISE", "TRAFFIC CONE", "WIZARD HAT",
        };
        private const int Glasses = 10, GlassesTo = 12;     // these go with any helmet, and on top of its visor

        private static bool IsHat(int wear) => wear > 0 && (wear < Glasses || wear > GlassesTo);

        /// <summary>A place to be: its name, the light there, and what the paper makes of its colours.</summary>
        private sealed class Scene
        {
            public readonly string Name;
            public readonly Vector3 Front, Other, From;     // red, green and blue from the glass and from elsewhere: to their right, up, and towards the glass
            public readonly float Grey, Brown;

            public Scene(string name, Vector3 front, Vector3 other, Vector3 from, float grey = 0f, float brown = 0f)
            {
                Name = name;
                Front = front;
                Other = other;
                From = from.normalized;
                Grey = grey;
                Brown = brown;
            }
        }

        // The pictures of them are all on one sheet, two for each: what is behind, and what is before whoever sits there.
        private static readonly Scene[] Scenes =
        {
            new Scene("RED CURTAIN", new Vector3(1.00f, 0.94f, 0.87f), new Vector3(0.34f, 0.10f, 0.08f), new Vector3(0f, 0.2f, -1f)),
            new Scene("CENTER ICE", new Vector3(0.90f, 0.93f, 0.98f), new Vector3(0.26f, 0.30f, 0.36f), new Vector3(0f, -1f, 0.3f)),
            new Scene("DOUBLE MINOR", new Vector3(0.88f, 0.74f, 0.60f), new Vector3(0.95f, 0.50f, 0.14f), new Vector3(0f, -0.5f, -0.7f)),
            new Scene("WANTED", new Vector3(0.95f, 0.95f, 0.95f), new Vector3(0.20f, 0.20f, 0.20f), new Vector3(-1f, 0.6f, 0f), 0f, 1f),
            new Scene("THE LINEUP", new Vector3(1.02f, 1.02f, 1.02f), new Vector3(0.16f, 0.16f, 0.16f), new Vector3(0f, 1f, 0f), 1f),
            new Scene("THE MOON", new Vector3(0.88f, 0.90f, 1.00f), new Vector3(0.12f, 0.18f, 0.60f), new Vector3(-0.8f, 0.2f, -0.6f)),
            new Scene("THE BEACH", new Vector3(0.98f, 0.92f, 0.82f), new Vector3(0.50f, 0.40f, 0.22f), new Vector3(0.6f, 1f, -0.3f)),
            new Scene("DOWNTOWN", new Vector3(0.82f, 0.68f, 0.78f), new Vector3(1.00f, 0.42f, 0.16f), new Vector3(0f, -0.8f, -0.6f)),
            new Scene("PENALTY BOX", new Vector3(0.82f, 0.86f, 0.95f), new Vector3(0.40f, 0.08f, 0.05f), new Vector3(0f, 1f, -0.4f)),
            new Scene("LINE MATES", new Vector3(1.00f, 0.92f, 0.92f), new Vector3(0.55f, 0.18f, 0.30f), new Vector3(0f, 0f, -1f)),
        };

        // ---- where one sits ----

        private const float MostYaw = 75f, MostUp = 24f, MostDown = 55f;        // degrees a head turns in there
        private const float MostLean = 7f, LeanAt = 60f;                        // to the side they look, and all of it at so many degrees
        private const float Ducks = 0.3f, Rises = 0.07f;                        // metres, for looking down and up
        private const float LeanSeconds = 0.13f;

        public static Vector3 SeatAt(int seat) => new Vector3(CinemaPlan.BoothX + (seat == 0 ? -1f : 1f) * CinemaPlan.BoothApart, CinemaPlan.Deck - CinemaPlan.SeatSink, CinemaPlan.BoothSeatZ);

        /// <summary>Before the curtain, from where one gets in.</summary>
        public static readonly Vector3 Entry = new Vector3(CinemaPlan.BoothOut, CinemaPlan.Deck, (CinemaPlan.BoothInFrom + CinemaPlan.BoothInTo) / 2f);
        public const float EntryYaw = 270f;

        /// <summary>And where one gets out, so that two don't stand in each other.</summary>
        public static Pose Outside(int seat) => new Pose(Entry + new Vector3(0.05f, 0f, seat == 0 ? -0.4f : 0.4f), Quaternion.Euler(0f, EntryYaw, 0f));

        // ---- server ----

        private const float PressSeconds = 0.05f, PressesAhead = 1f;        // nobody presses the keys faster than that, all in all

        private static readonly int[] worn = new int[Seats];
        private static readonly Vector2[] leans = new Vector2[Seats];       // how far they lean: degrees to their right, metres up
        private static readonly float[] pressed = new float[Seats];
        private static int picked, strips;
        private static float busyUntil, firstAt;                            // when a run is over, and when it takes the first photo

        public static void ServerStop()
        {
            picked = 0;
            busyUntil = firstAt = 0f;
            for (int seat = 0; seat < Seats; seat++) ServerChanged(seat);
        }

        public static void ServerGreet(ulong client)
        {
            Cinema.ServerTell(client, "booth|scene|" + picked);
            for (int seat = 0; seat < Seats; seat++) if (worn[seat] > 0) Cinema.ServerTell(client, Wearing(seat));
        }

        private static string Wearing(int seat) => "booth|wear|" + seat + "|" + worn[seat];

        /// <summary>Somebody has come to a seat, or gone from it. What was worn there stays behind.</summary>
        public static void ServerChanged(int seat)
        {
            worn[seat] = 0;
            leans[seat] = Vector2.zero;
            if (Time.unscaledTime >= firstAt || Enumerable.Range(CinemaPlay.Booth, Seats).Any(place => CinemaPlay.ServerPlayerAt(place))) return;
            // All out again before the first photo: then there are none. Later on it doesn't notice, and goes on by itself.
            busyUntil = firstAt = 0f;
            Cinema.ServerTell("booth|stop");
        }

        public static void FromClient(Player player, string[] parts)
        {
            int seat = CinemaPlay.ServerPlaceOf(player) - CinemaPlay.Booth;
            if (seat < 0 || seat >= Seats || parts.Length < 2) return;
            float now = Time.unscaledTime;
            if (pressed[seat] > now + PressesAhead) return;
            pressed[seat] = Mathf.Max(pressed[seat], now) + PressSeconds;
            int which = parts.Length > 2 && int.TryParse(parts[2], out int value) ? value : -1;
            switch (parts[1])
            {
                case "wear" when which >= 0 && which < Wears.Length:
                    worn[seat] = which;
                    Cinema.ServerTell(Wearing(seat));
                    break;
                case "scene" when which >= 0 && which < Scenes.Length:
                    picked = which;
                    Cinema.ServerTell("booth|scene|" + picked);
                    break;
                case "go" when now >= busyUntil:
                    busyUntil = now + Falls + 0.4f;
                    firstAt = now + First;
                    Cinema.ServerTell("booth|go|" + strips++);
                    break;
            }
        }

        /// <summary>
        /// Who looks to the side leans there, and who looks down ducks. That way two can put their heads together, and hide
        /// from the camera.
        /// </summary>
        public static void ServerTick()
        {
            for (int seat = 0; seat < Seats; seat++)
            {
                var player = CinemaPlay.ServerPlayerAt(CinemaPlay.Booth + seat);
                if (!player || !player.PlayerBody || !player.PlayerInput) continue;
                var look = player.PlayerInput.LookAngleInput.ServerValue;
                float up = look.x < 0f ? Rises * Mathf.Clamp01(-look.x / MostUp) : -Ducks * Mathf.SmoothStep(0f, 1f, (look.x - 12f) / (MostDown - 14f));
                var to = new Vector2(MostLean * Mathf.Clamp(look.y / LeanAt, -1f, 1f), up);
                if ((to - leans[seat]).sqrMagnitude < 1e-6f) continue;
                leans[seat] = Vector2.Lerp(leans[seat], to, 1f - Mathf.Exp(-Time.unscaledDeltaTime / LeanSeconds));
                CinemaGameMode.Running.Lean(player, new Pose(SeatAt(seat) + Vector3.up * leans[seat].y, Quaternion.Euler(0f, 0f, -leans[seat].x)));
            }
        }

        // ---- on this machine ----

        private sealed class Sitter
        {
            public int Wear;
            public PlayerBody Body;
            public Transform Head;
            public CinemaProps.Prop Prop;
            public int Dressed;             // what the prop is
            public bool IsBare;             // without the helmet, which is not to be seen under a hat

            public bool IsThere => Body && Head;
        }

        private static readonly Sitter[] sitters = { new Sitter(), new Sitter() };
        private static int scene;
        private static float runSince = -1f;        // when the last run began, -1 without one
        private static int taken, number;           // photos in it, and which strip it is
        private static bool hasFallen, isPinned;
        private static string names;                // who is on it
        private static float keptAt = -100f;
        private static volatile int keeping;        // 0 nothing, 1 it is being written, 2 it is there, 3 it didn't work
        private static Vector2 head;                // where the player on this machine turns theirs: down, and to the right
        private static bool away;                   // they have seen the finished strip, and go on

        private static int Mine => CinemaPlay.IsBooth(CinemaPlay.Mine) ? CinemaPlay.Mine - CinemaPlay.Booth : -1;
        private static bool HasPlayer(int seat) => CinemaPlay.At(CinemaPlay.Booth + seat) != null;
        private static bool HasAny => HasPlayer(0) || HasPlayer(1);

        private static float Since => runSince < 0f ? float.MaxValue : Time.unscaledTime - runSince;
        private static bool IsRunning => Since < Falls;
        private static bool IsShown => !away && taken == Shots && Since >= Falls && Since < Falls + ShownSeconds;

        private static float ShotAt(int shot) => First + shot * Apart;

        /// <summary>Nobody is in it any more, and nothing goes on.</summary>
        public static void Forget()
        {
            runSince = -1f;
            scene = taken = 0;
            foreach (var one in sitters)
            {
                Undress(one);
                one.Wear = 0;
            }
        }

        /// <summary>Somebody has come or gone.</summary>
        public static void PlayersChanged(int seat)
        {
            var one = sitters[seat];
            Undress(one);
            one.Wear = 0;
            if (seat == Mine)
            {
                head = Vector2.zero;
                away = true;
            }
        }

        public static void FromServer(string[] parts)
        {
            int Number(int i) => i < parts.Length && int.TryParse(parts[i], out int value) ? value : -1;
            if (parts.Length < 2) return;
            switch (parts[1])
            {
                case "wear" when Number(2) >= 0 && Number(2) < Seats && Number(3) >= 0 && Number(3) < Wears.Length:
                    sitters[Number(2)].Wear = Number(3);
                    break;
                case "scene" when Number(2) >= 0 && Number(2) < Scenes.Length:
                    scene = Number(2);
                    break;
                case "go" when Number(2) >= 0:
                    Begin(Number(2));
                    break;
                case "stop" when IsRunning && taken == 0:
                    runSince = -1f;
                    hasFallen = isPinned = true;
                    break;
            }
        }

        // ---- the things it is made of ----

        private const int GlassW = 1536, GlassH = 960, PhotoW = 1344, PhotoH = 1008, PaperW = 768, PaperH = 2304;
        private const int Layer = 30;               // nothing else is on it
        private const float DrawSeconds = 1f / 30f, IdleSeconds = 25f;

        private static readonly int Picture = Shader.PropertyToID("_Picture"), Size = Shader.PropertyToID("_Size"), Printed = Shader.PropertyToID("_Color"), Part = Shader.PropertyToID("_Part"), Tint = Shader.PropertyToID("_Tint");
        private static readonly Color Paper = new Color(0.965f, 0.95f, 0.92f), Unexposed = new Color(0.80f, 0.78f, 0.745f), Ink = new Color(0.13f, 0.11f, 0.12f), Red = new Color(0.78f, 0.12f, 0.13f),
            Yellow = new Color(0.98f, 0.79f, 0.22f), Teal = new Color(0.16f, 0.76f, 0.72f), Dark = new Color(0.055f, 0.05f, 0.065f), Pale = new Color(1f, 0.95f, 0.85f);

        private static Mesh square;
        private static Texture places;              // the sheet with the scenes
        private static Material paint, nearPaint;
        private static Cubemap studio;
        private static CinemaCanvas glass, paper;
        private static CinemaProps.Prop pane, curtain, lying;
        private static readonly CinemaProps.Prop[] wall = new CinemaProps.Prop[Hung];
        private static readonly RenderTexture[] hung = new RenderTexture[Hung];
        private static RenderTexture film;          // the photo just taken, or what the camera sees
        private static Camera camera;
        private static MeshRenderer behind, before;
        private static float cameraX, cameraField, nextDraw, usedAt, shut, fallenAt, leftAt;
        private static bool isCard;                 // the glass shows what it does when nobody is in there

        private static bool IsReady => glass != null;

        public static void Start()
        {
            if (!CinemaProps.Any || !CinemaProps.Piece("Backdrop", out square, out paint)) return;
            places = paint.GetTexture(Picture);
            pane = CinemaProps.Make("Display");
            curtain = CinemaProps.Make("booth curtain");
            lying = CinemaProps.Make("strip");
            if (!places || pane == null || curtain == null || lying == null) return;
            // What is before the people is drawn after them, and after their visors.
            nearPaint = new Material(paint) { renderQueue = (int)RenderQueue.Transparent + 50 };
            studio = MakeStudio();
            glass = new CinemaCanvas("booth glass", GlassW, GlassH, square, paint);
            paper = new CinemaCanvas("strip", PaperW, PaperH, square, paint);

            pane.At.SetPositionAndRotation(new Vector3(CinemaPlan.BoothX, CinemaPlan.Deck + CinemaPlan.BoothGlassUp, CinemaPlan.BoothGlassZ - 0.0245f), Quaternion.Euler(0f, 180f, 0f));
            pane.At.localScale = new Vector3(CinemaPlan.BoothGlassWide, CinemaPlan.BoothGlassHigh, 1f);
            pane.Numbers.SetTexture(Picture, glass.Sheet);
            pane.Numbers.SetVector(Size, new Vector4(GlassW, GlassH, 2f, 1f));
            pane.Moves = false;
            // It is pushed together at the end where one's back is.
            curtain.At.SetPositionAndRotation(new Vector3(CinemaPlan.BoothFront - 0.035f, CinemaPlan.Deck + 2.035f, CinemaPlan.BoothInFrom), Quaternion.LookRotation(Vector3.left));
            shut = HasAny ? 1f : 0f;
            Draw(0f);
            lying.Show(false);
            lying.Moves = false;
            hasFallen = isPinned = true;
            Blank();
            ShowCard();
        }

        public static void Stop()
        {
            foreach (var one in sitters) Undress(one);
            glass?.Remove();
            paper?.Remove();
            glass = paper = null;
            PutCameraAway();
            for (int i = 0; i < Hung; i++)
            {
                if (hung[i]) Object.Destroy(hung[i]);
                hung[i] = null;
                wall[i] = null;
            }
            if (nearPaint) Object.Destroy(nearPaint);
            if (studio) Object.Destroy(studio);
            nearPaint = paint = null;
            studio = null;
            pane = curtain = lying = null;
            square = null;
            places = null;
            runSince = -1f;
        }

        /// <summary>What a helmet mirrors in a photo: it is dark there, but for a large soft lamp on one side and a narrow one on the other.</summary>
        private static Cubemap MakeStudio()
        {
            const int size = 32;
            var made = new Cubemap(size, TextureFormat.RGBA32, true) { name = "MOTD studio", filterMode = FilterMode.Trilinear };
            var dots = new Color[size * size];
            Quaternion large = Quaternion.LookRotation(new Vector3(0.75f, 0.8f, 0.7f)), narrow = Quaternion.LookRotation(new Vector3(-1f, 0.25f, 0.35f));
            for (int face = 0; face < 6; face++)
            {
                for (int i = 0; i < dots.Length; i++)
                {
                    float u = (i % size + 0.5f) / size * 2f - 1f, v = (i / size + 0.5f) / size * 2f - 1f;
                    var to = (face == 0 ? new Vector3(1f, -v, -u) : face == 1 ? new Vector3(-1f, -v, u) : face == 2 ? new Vector3(u, 1f, v) : face == 3 ? new Vector3(u, -1f, -v) : face == 4 ? new Vector3(u, -v, 1f) : new Vector3(-u, -v, -1f)).normalized;
                    float grey = 0.10f + 0.12f * Mathf.Clamp01(0.5f + to.y) + 0.85f * Lamp(to, large, 0.62f, 0.42f) + 0.7f * Lamp(to, narrow, 0.16f, 0.9f);
                    dots[i] = new Color(grey, grey, grey, 1f);
                }
                made.SetPixels(dots, (CubemapFace)face);
            }
            made.Apply(true, true);
            return made;

            float Lamp(Vector3 to, Quaternion turned, float wide, float high)
            {
                var seen = Quaternion.Inverse(turned) * to;
                return seen.z <= 0.05f ? 0f : Mathf.SmoothStep(1f, 0f, (Mathf.Abs(seen.x / seen.z) - wide) / 0.18f + 0.5f) * Mathf.SmoothStep(1f, 0f, (Mathf.Abs(seen.y / seen.z) - high) / 0.18f + 0.5f);
            }
        }

        private static void SetUpCamera()
        {
            usedAt = Time.unscaledTime;
            if (camera) return;
            film = new RenderTexture(PhotoW, PhotoH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "MOTD film", antiAliasing = 4, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            camera = new GameObject("Booth camera").AddComponent<Camera>();
            camera.transform.SetParent(CinemaView.Root, false);
            camera.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            camera.enabled = false;
            camera.cullingMask = 1 << Layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 8f;
            camera.allowHDR = false;
            camera.useOcclusionCulling = false;
            behind = Hang("Behind", paint);
            before = Hang("Before", nearPaint);
            cameraX = CinemaPlan.BoothX;
            cameraField = ForTwo;

            MeshRenderer Hang(string name, Material of)
            {
                var host = new GameObject(name) { layer = Layer };
                host.transform.SetParent(camera.transform, false);
                host.AddComponent<MeshFilter>().sharedMesh = square;
                var made = host.AddComponent<MeshRenderer>();
                made.sharedMaterial = of;
                made.shadowCastingMode = ShadowCastingMode.Off;
                made.forceRenderingOff = true;
                return made;
            }
        }

        private static void PutCameraAway()
        {
            if (camera) Object.Destroy(camera.gameObject);
            if (film) Object.Destroy(film);
            camera = null;
            film = null;
            behind = before = null;
        }

        // ---- every frame ----

        /// <summary>The mouse, for whoever sits in there: their head, down and to the right.</summary>
        public static Vector2 Look()
        {
            if (!GlobalStateManager.UIState.IsGameMouseInputBlocked && !MOTDUI.IsAnyOverlayVisible)
            {
                var mouse = InputManager.StickAction.ReadValue<Vector2>() * (SettingsManager.LookSensitivity / 2f);
                if (!float.IsNaN(mouse.x) && !float.IsNaN(mouse.y)) head = new Vector2(Mathf.Clamp(head.x - mouse.y, -MostUp, MostDown), Mathf.Clamp(head.y + mouse.x, -MostYaw, MostYaw));
            }
            return head;
        }

        /// <summary>From between the two seats, with the glass in the middle and the keys below it.</summary>
        public static void View(out Vector3 eye, out Quaternion look, out float field)
        {
            eye = new Vector3(CinemaPlan.BoothX, CinemaPlan.Deck + CinemaPlan.BoothGlassUp, CinemaPlan.BoothGlassZ - 1.05f);
            look = Quaternion.Euler(5f, 0f, 0f);
            field = 51f;
        }

        public static void Tick()
        {
            int me = Mine;
            if (me < 0 || !IsReady || !InputUtils.IsGameplayInputAllowed() || MOTDUI.IsAnyOverlayVisible) return;
            int dress = Pushed(InputManager.TurnRightAction) - Pushed(InputManager.TurnLeftAction), move = Pushed(InputManager.MoveForwardAction) - Pushed(InputManager.MoveBackwardAction);
            // Here it is done at once. The server says the same a moment later.
            if (dress != 0)
            {
                sitters[me].Wear = (sitters[me].Wear + dress + Wears.Length) % Wears.Length;
                Cinema.Ask("booth|wear|" + sitters[me].Wear);
            }
            if (move != 0)
            {
                scene = (scene + move + Scenes.Length) % Scenes.Length;
                Cinema.Ask("booth|scene|" + scene);
            }
            bool starts = InputManager.JumpAction.WasPressedThisFrame() && !IsRunning;
            if (starts) Cinema.Ask("booth|go");
            if (dress != 0 || move != 0 || starts)
            {
                if (Since >= Falls + 0.8f) away = true;
                Say("booth-click", 0.4f);
            }
            if (IsShown && keeping == 0 && InputManager.TrackAction.WasPressedThisFrame()) Keep();
        }

        private static int Pushed(UnityEngine.InputSystem.InputAction action) => action.WasPressedThisFrame() ? 1 : 0;

        private static void Say(string sound, float volume) => CinemaSound.Say(sound, new Vector3(CinemaPlan.BoothX, CinemaPlan.Deck + CinemaPlan.BoothGlassUp, CinemaPlan.BoothGlassZ - 0.1f), volume, 1.3f);

        private static int beat;        // of the countdown, as last heard

        public static void LateTick()
        {
            if (!IsReady) return;
            float now = Time.unscaledTime, seconds = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            for (int seat = 0; seat < Seats; seat++) Dress(seat);
            Draw(seconds);
            if (IsRunning) Run();
            if (!hasFallen && Since >= Falls) Fall(now);
            if (!hasFallen || !isPinned) Lie(now);
            if (Mine >= 0)
            {
                if (now >= nextDraw)
                {
                    nextDraw = now + DrawSeconds;
                    Show(now);
                }
            }
            else if (!isCard) ShowCard();
            if (camera && now - usedAt > IdleSeconds) PutCameraAway();
        }

        private static void Begin(int strip)
        {
            if (!IsReady) return;
            Pin();
            runSince = Time.unscaledTime;
            taken = 0;
            beat = 0;
            number = strip;
            hasFallen = isPinned = away = false;
            keeping = 0;
            Blank();
        }

        private static void Run()
        {
            float since = Since;
            if (taken < Shots)
            {
                int now = Mathf.CeilToInt((ShotAt(taken) - since) / Beat(taken));
                if (now != beat && now >= 1 && now <= 3) Say("booth-beep", 0.35f);
                beat = now;
            }
            // After a frame that took long there may be more than one to make up for.
            while (taken < Shots && since >= ShotAt(taken)) Take();
        }

        /// <summary>How long a number stands in the glass before a photo.</summary>
        private static float Beat(int shot) => shot == 0 ? 0.95f : 0.62f;

        private static void Take()
        {
            var at = Scenes[scene];
            SetUpCamera();
            Aim(10f);
            Expose(at, false, 0.42f);
            paper.Begin();
            paper.Photo(film, Frame(taken), CinemaCanvas.All, at.Grey, at.Brown, number * 4 + taken);
            if (taken == 0) Sign();
            paper.End();
            taken++;
            Say("booth-flash", 0.8f);
            if (Mine >= 0) CinemaHud.Flash();
            if (taken == Shots) Say("booth-whirr", 0.6f);
        }

        // ---- the strip ----

        private static Rect Frame(int shot) => new Rect(48f, 48f + shot * 528f, 672f, 504f);

        /// <summary>Paper with nothing on it yet but the name of the house.</summary>
        private static void Blank()
        {
            paper.Begin();
            paper.Plain(new Rect(0f, 0f, PaperW, PaperH), Paper);
            for (int i = 0; i < Shots; i++)
            {
                var at = Frame(i);
                paper.Plain(at, Unexposed);
                paper.Write((i + 1).ToString(), at.center.x, at.center.y - 90f, 180f, Paper, 0.5f);
            }
            paper.Write("PUCK PALACE", PaperW / 2f, 2154f, 58f, Red, 0.5f);
            paper.End();
        }

        /// <summary>Who it is, and when.</summary>
        private static void Sign()
        {
            names = string.Join(" & ", Enumerable.Range(0, Seats).Select(NameOf).Where(name => name.Length > 0));
            string day = DateTime.Now.ToString("MMM d yyyy", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
            if (names.Length > 0) paper.Write(names, PaperW / 2f, 2226f, 30f, Ink, 0.5f, 672f);
            paper.Write(day, PaperW / 2f, names.Length > 0 ? 2270f : 2234f, names.Length > 0 ? 19f : 26f, Ink, 0.5f);
        }

        private static string NameOf(int seat)
        {
            var player = HasPlayer(seat) ? CinemaHands.PlayerOf(CinemaPlay.At(CinemaPlay.Booth + seat).Who) : null;
            return player ? CinemaLetters.Spell(CinemaScores.Clean(player.Username)) : "";
        }

        /// <summary>Out of the slot. From here on it is one of the things of this place, and half as fine is enough.</summary>
        private static void Fall(float now)
        {
            hasFallen = true;
            fallenAt = now;
            int at = number % Hung;
            if (!hung[at]) hung[at] = CinemaCanvas.MakeSheet("strip on the wall", PaperW / 2, PaperH / 2);
            if (!hung[at].IsCreated()) hung[at].Create();
            for (int fine = 0; fine < hung[at].mipmapCount; fine++) Graphics.CopyTexture(paper.Sheet, 0, fine + 1, hung[at], 0, fine);
            wall[at]?.Show(false);
            lying.Numbers.SetTexture(Printed, hung[at]);
            lying.Show(true);
            CinemaSound.Say("booth-drop", SlotAt, 0.6f, 1.6f);
        }

        private const float Small = 0.39f;
        private static readonly Vector3 SlotAt = new Vector3(CinemaPlan.BoothFront, CinemaPlan.Deck + CinemaPlan.BoothSlotUp, CinemaPlan.BoothSlotZ);

        /// <summary>It comes out of the dark, slips down, and leans there until it is hung up.</summary>
        private static void Lie(float now)
        {
            if (!hasFallen) return;
            float since = now - fallenAt;
            if (HasAny) leftAt = now;
            if (since > LiesMost || now - Mathf.Max(leftAt, fallenAt) > LiesSeconds)
            {
                Pin();
                return;
            }
            float share = Mathf.Clamp01(since / 0.24f), drop = Mathf.Max(0f, since - 0.16f);
            float up = Mathf.Max(0f, 0.05f - 4.9f * drop * drop), wobble = since > 0.26f ? Mathf.Exp(-(since - 0.26f) * 9f) * Mathf.Sin((since - 0.26f) * 34f) : 0f;
            lying.At.localScale = Vector3.one * Small;
            lying.At.SetPositionAndRotation(SlotAt + new Vector3(Mathf.Lerp(-0.03f, 0.034f, Mathf.SmoothStep(0f, 1f, share)), up - 0.0015f, 0f), Quaternion.LookRotation(Vector3.right) * Quaternion.Euler(-4.9f + 3f * wobble, 0f, 0.6f + 1.5f * wobble));
            lying.Moves = since < 1f;
        }

        // The lamp over the board is so close that the light of the air there knows little of it.
        private static readonly Vector3 UnderTheLamp = new Vector3(0.60f, 0.44f, 0.14f), FarFromIt = new Vector3(0.15f, 0.06f, 0f);

        /// <summary>Onto the wall, over the oldest one there.</summary>
        private static void Pin()
        {
            if (isPinned) return;
            isPinned = true;
            lying.Show(false);
            if (!hasFallen) return;
            int at = number % Hung;
            wall[at] ??= CinemaProps.Make("strip");
            if (wall[at] == null) return;
            var place = new Vector3(-CinemaPlan.LobbyHalf + 0.0232f, CinemaPlan.Deck + CinemaPlan.PhotoUp - at / CinemaPlan.PhotosAcross * CinemaPlan.PhotoDrop, CinemaPlan.PhotoZ + at % CinemaPlan.PhotosAcross * CinemaPlan.PhotoStep);
            wall[at].At.SetPositionAndRotation(place, Quaternion.LookRotation(Vector3.right) * Quaternion.Euler(0f, 0f, CinemaPlan.PhotoTurn(at)));
            wall[at].Numbers.SetTexture(Printed, hung[at]);
            wall[at].Glow = at < CinemaPlan.PhotosAcross ? UnderTheLamp : FarFromIt;
            wall[at].Moves = false;
            wall[at].Show(true);
        }

        /// <summary>Among the player's own pictures, and only when they have asked for it.</summary>
        private static void Keep()
        {
            keeping = 1;
            keptAt = Time.unscaledTime;
            string home = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            string folder = Path.Combine(string.IsNullOrEmpty(home) ? Application.persistentDataPath : home, "Puck Palace"), file = "Puck Palace " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".png";
            AsyncGPUReadback.Request(paper.Sheet, 0, TextureFormat.RGBA32, request =>
            {
                if (request.hasError)
                {
                    keeping = 3;
                    return;
                }
                var dots = request.GetData<byte>().ToArray();
                // To press it into a file takes longer than a frame.
                Task.Run(() =>
                {
                    try
                    {
                        Directory.CreateDirectory(folder);
                        File.WriteAllBytes(Path.Combine(folder, file), ImageConversion.EncodeArrayToPNG(dots, GraphicsFormat.R8G8B8A8_SRGB, PaperW, PaperH));
                        keeping = 2;
                    }
                    catch (Exception e)
                    {
                        keeping = 3;
                        Plugin.LogError("Cinema: the strip could not be kept: " + e.Message);
                    }
                });
            });
        }

        // ---- the curtain ----

        private const float ShutSeconds = 0.75f, Together = 0.17f;

        /// <summary>Nothing gets in that somebody throws.</summary>
        public static bool IsShut => curtain != null && shut > 0.5f;

        private static void Draw(float seconds)
        {
            float to = HasAny ? 1f : 0f;
            bool moves = shut != to;
            if (moves && (shut == 0f || shut == 1f)) CinemaSound.Say("booth-curtain", curtain.At.position + new Vector3(0f, -0.8f, 0.85f), 0.5f, 1.8f);
            shut = Mathf.MoveTowards(shut, to, seconds / ShutSeconds);
            curtain.At.localScale = new Vector3(Mathf.Lerp(Together, 1f, Mathf.SmoothStep(0f, 1f, shut)), 1f, 1f);
            // It glows a little from the lamps in there, and for a moment from the flash.
            float flash = taken > 0 && IsRunning ? Mathf.Exp(-(Since - ShotAt(taken - 1)) / 0.075f) : 0f;
            var glow = new Vector3(1f, 0.86f, 0.68f) * (0.10f * shut) + new Vector3(1.6f, 1.6f, 1.7f) * (flash > 0.004f ? flash : 0f);
            curtain.Moves = moves || flash > 0.004f || (curtain.Glow - glow).sqrMagnitude > 1e-6f;
            curtain.Glow = glow;
        }

        // ---- who sits there ----

        private const int BuzzCut = 537, PonyTail = 539;
        private static readonly System.Reflection.FieldInfo Headgears = AccessTools.Field(typeof(PlayerHead), "headgear");

        private static void Dress(int seat)
        {
            var one = sitters[seat];
            var round = CinemaPlay.At(CinemaPlay.Booth + seat);
            var body = round == null ? null : CinemaHands.BodyOf(round.Who);
            if (one.Body != body)
            {
                int wear = one.Wear;
                Undress(one);
                one.Wear = wear;
                one.Body = body;
                one.Head = body ? body.PlayerMesh.GetComponentsInChildren<Transform>(true).FirstOrDefault(part => part.name == "Head Bone") : null;
            }
            if (!one.IsThere) return;
            // Nobody else sees one's own head as fast as the glass does, so it isn't left to follow slowly.
            if (seat == Mine) body.PlayerMesh.LookAt(body.transform.position + Vector3.up * CinemaLook.EyesUp + Quaternion.Euler(head.x, head.y, 0f) * Vector3.forward * 10f, 1f);
            if (one.Dressed != one.Wear)
            {
                one.Prop?.Remove();
                one.Prop = one.Wear > 0 ? CinemaProps.Make("wear " + one.Wear) : null;
                one.Dressed = one.Wear;
            }
            Bare(one, IsHat(one.Wear));
            // Glasses go over a visor.
            one.Prop?.At.SetPositionAndRotation(one.Head.TransformPoint(0f, 0f, !IsHat(one.Wear) && HasHelmet(one.Body) ? 0.07f : 0f), one.Head.rotation);
        }

        private static bool HasHelmet(PlayerBody body)
        {
            int own = body.Player ? body.Player.Loadout.HeadgearID : -1;
            return own != -1 && (own < BuzzCut || own > PonyTail);
        }

        /// <summary>Under a hat goes no helmet and no mohawk, but short hair. The game may put them back at any time.</summary>
        private static void Bare(Sitter one, bool bare)
        {
            if (!one.Body || !one.Body.Player) return;
            var mesh = one.Body.PlayerMesh;
            int own = one.Body.Player.Loadout.HeadgearID;
            if (!bare)
            {
                if (one.IsBare) mesh.SetHeadgearID(own, one.Body.Player.Role);
                one.IsBare = false;
                return;
            }
            if (own == -1 || own == BuzzCut || own == PonyTail || !(Headgears?.GetValue(mesh.PlayerHead) is List<Headgear> all)) return;
            foreach (var gear in all)
            {
                bool on = gear.ID == BuzzCut;
                if (gear.GameObject && gear.GameObject.activeSelf != on) gear.GameObject.SetActive(on);
            }
            one.IsBare = true;
        }

        private static void Undress(Sitter one)
        {
            Bare(one, false);
            one.Prop?.Remove();
            one.Prop = null;
            one.Dressed = 0;
            one.Body = null;
            one.Head = null;
        }

        // ---- the camera ----

        private const float LensZ = CinemaPlan.BoothGlassZ - 0.06f, LensUp = CinemaPlan.BoothGlassUp + 0.035f, ForOne = 40f, ForTwo = 47.5f;
        private const float Far = 3.3f, Near = 0.72f;       // metres from the lens, what is behind and what is before them

        /// <summary>One in the middle, or two beside each other. When somebody comes in it gets to that smoothly.</summary>
        private static void Aim(float seconds)
        {
            bool first = sitters[0].IsThere, second = sitters[1].IsThere;
            float x = first == second ? CinemaPlan.BoothX : SeatAt(first ? 0 : 1).x, share = 1f - Mathf.Exp(-seconds / 0.16f);
            cameraX = Mathf.Lerp(cameraX, x, share);
            cameraField = Mathf.Lerp(cameraField, first && second ? ForTwo : ForOne, share);
            camera.transform.position = new Vector3(cameraX, CinemaPlan.Deck + LensUp, LensZ);
            camera.fieldOfView = cameraField;
        }

        private static readonly List<Renderer> parts = new List<Renderer>(), woken = new List<Renderer>();
        private static readonly List<(GameObject Host, int Layer)> guests = new List<(GameObject, int)>();
        private static readonly Vector4[] light = new Vector4[3];
        private static MaterialPropertyBlock block;

        /// <summary>
        /// A picture of whoever sits there, with nothing around them but the scene: for that moment they are in a layer of
        /// their own, in the light of the place they have picked.
        /// </summary>
        private static void Expose(Scene at, bool mirrored, float flash)
        {
            for (int c = 0; c < 3; c++) light[c] = Vector4.zero;
            Add(at.Front, new Vector3(0.25f, 0.4f, 1f).normalized);
            Add(at.Other, at.From);
            Add(Vector3.one * flash, Vector3.forward);
            Stretch(behind, Far, scene * 2, mirrored);
            // The first two have nothing in front. What else the glass says is kept there.
            if (scene > 1) Stretch(before, Near, scene * 2 + 1, mirrored);
            try
            {
                CinemaLight.Elsewhere(studio);
                foreach (var one in sitters)
                {
                    if (!one.IsThere) continue;
                    var hider = one.Body.MeshRendererHider;
                    // One's own body isn't there for one's own eyes.
                    if (hider && one.Body.Player && one.Body.Player.IsLocalPlayer)
                        foreach (var part in hider.meshRenderers)
                            if (part && !part.enabled)
                            {
                                part.enabled = true;
                                woken.Add(part);
                            }
                    CinemaLight.Shine(one.Body, light);
                    Invite(one.Body.PlayerMesh);
                    if (one.Prop == null || !one.Prop.Host) continue;
                    one.Prop.Shine(light);
                    Invite(one.Prop.At);
                }
                var request = new RenderPipeline.StandardRequest { destination = film };
                if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
            }
            finally
            {
                foreach (var (host, layer) in guests) if (host) host.layer = layer;
                guests.Clear();
                foreach (var part in woken) if (part) part.enabled = false;
                woken.Clear();
                foreach (var one in sitters) if (one.IsThere) CinemaLight.Shine(one.Body, null);
                CinemaLight.Elsewhere(null);
                behind.forceRenderingOff = before.forceRenderingOff = true;
            }

            void Add(Vector3 color, Vector3 from)
            {
                for (int c = 0; c < 3; c++) light[c] += new Vector4(from.x, from.y, from.z, 1f) * (color[c] * 0.5f);
            }
        }

        /// <summary>What has a collider stays where it is: the physics would have to sort it in again.</summary>
        private static void Invite(Component whole)
        {
            whole.GetComponentsInChildren(false, parts);
            foreach (var part in parts)
            {
                if (!part.enabled || part.TryGetComponent<Collider>(out _)) continue;
                guests.Add((part.gameObject, part.gameObject.layer));
                part.gameObject.layer = Layer;
            }
        }

        /// <summary>Across all the camera sees, so far away. In a mirror it is the wrong way round, so that one can read it there.</summary>
        private static void Stretch(MeshRenderer one, float away, int cell, bool mirrored)
        {
            float high = 2f * away * Mathf.Tan(cameraField * Mathf.Deg2Rad / 2f) * 1.002f;
            // The camera's right is the square's left
            one.transform.localPosition = new Vector3(0f, 0f, away);
            one.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            one.transform.localScale = new Vector3(high * PhotoW / PhotoH, high, 1f);
            var part = Cell(cell, new Rect(0.5f, 0.5f, CellW - 1f, CellH - 1f));
            block ??= new MaterialPropertyBlock();
            block.SetVector(Part, mirrored ? new Vector4(part.xMax, part.y, -part.width, part.height) : new Vector4(part.x, part.y, part.width, part.height));
            block.SetVector(Tint, Vector4.one);
            one.SetPropertyBlock(block);
            one.forceRenderingOff = false;
        }

        private const float CellW = 768f, CellH = 576f;
        private const int CellsAcross = 4, CellsDown = 5;

        /// <summary>A part of one of the pictures on the sheet, in dots from its upper left.</summary>
        private static Rect Cell(int cell, Rect part)
        {
            float x = cell % CellsAcross * CellW + part.x, y = cell / CellsAcross * CellH + part.y;
            return new Rect(x / (CellW * CellsAcross), 1f - (y + part.height) / (CellH * CellsDown), part.width / (CellW * CellsAcross), part.height / (CellH * CellsDown));
        }

        // ---- the glass ----

        private const int Words = 1, Card = 3;      // among the pictures of the scenes
        private static readonly Rect Live = new Rect(40f, 40f, 1008f, 756f), Strip = new Rect(1128f, 40f, 880f * PaperW / PaperH, 880f), Below = new Rect(40f, 820f, 1008f, 100f);

        /// <summary>For those who pass by, and look in.</summary>
        private static void ShowCard()
        {
            isCard = true;
            glass.Begin();
            glass.Plain(new Rect(0f, 0f, GlassW, GlassH), Dark);
            glass.Picture(places, new Rect((GlassW - GlassH * CellW / CellH) / 2f, 0f, GlassH * CellW / CellH, GlassH), Cell(Card, new Rect(1f, 1f, CellW - 2f, CellH - 2f)), Color.white);
            glass.End();
        }

        private static void Show(float now)
        {
            isCard = false;
            float since = Since;
            bool isRunning = IsRunning, looks = isRunning && taken > 0 && since - ShotAt(taken - 1) < Looks, develops = isRunning && taken == Shots && !looks, shown = IsShown;
            var at = Scenes[scene];
            if (!looks && !develops && !shown)
            {
                SetUpCamera();
                Aim(DrawSeconds);
                Expose(at, true, 0f);
            }
            else usedAt = now;

            glass.Begin();
            glass.Plain(new Rect(0f, 0f, GlassW, GlassH), Dark);
            glass.Picture(paper.Sheet, Strip, CinemaCanvas.All, Color.white);
            if (shown) ShowStrip(since - Falls);
            else if (develops) ShowDeveloping(since);
            else if (looks)
            {
                // It takes a moment until one sees again.
                float dazzled = 1f - Mathf.Clamp01((since - ShotAt(taken - 1)) / 0.3f);
                glass.Plain(Live, Color.white, 10f);
                glass.Picture(paper.Sheet, new Rect(Live.x + 18f, Live.y + 14f, Live.width - 36f, Live.height - 28f), PartOf(Frame(taken - 1)), Color.white);
                glass.Plain(Live, new Color(1f, 1f, 1f, dazzled), 10f);
                glass.Write(taken + " OF " + Shots, Below.center.x, Below.y + 30f, 40f, Pale, 0.5f);
            }
            else
            {
                glass.Photo(film, Live, CinemaCanvas.Mirrored, at.Grey, at.Brown, now % 60f, 10f);
                if (isRunning) CountDown(ShotAt(taken) - since);
                else
                {
                    float beats = 0.5f + 0.5f * Mathf.Sin(now * 4f);
                    var plate = new Rect(Live.center.x - 235f, Live.yMax - 84f, 470f, 62f);
                    glass.Plain(plate, new Color(Red.r, Red.g, Red.b, 0.80f + 0.2f * beats), 31f);
                    glass.Write("PRESS JUMP TO START", plate.center.x, plate.y + 17f, 28f, Color.white, 0.5f, 400f);
                }
                ShowChoice(new Rect(Below.x, Below.y, 492f, Below.height), Yellow, Wears[sitters[Mine].Wear], false);
                ShowChoice(new Rect(Below.xMax - 492f, Below.y, 492f, Below.height), Teal, at.Name, true);
            }
            glass.End();
        }

        private static Rect PartOf(Rect dots) => new Rect(dots.x / PaperW, 1f - dots.yMax / PaperH, dots.width / PaperW, dots.height / PaperH);

        /// <summary>What one has picked, between two arrows, in the colour of the keys for it.</summary>
        private static void ShowChoice(Rect at, Color color, string text, bool upright)
        {
            glass.Plain(at, color, 16f);
            glass.Write(text, at.center.x, at.y + 34f, 32f, Ink, 0.5f, at.width - 150f);
            const float size = 30f, step = 2f;
            for (float i = 0f; i < size / 2f; i += step)
            {
                // From the point to the back
                float half = i + step, y = at.center.y;
                if (upright)
                {
                    glass.Plain(new Rect(at.x + 45f - half, y + (i - size / 4f) * 1.6f, half * 2f, step * 1.6f), Ink);
                    glass.Plain(new Rect(at.xMax - 45f - half, y - (i + step - size / 4f) * 1.6f, half * 2f, step * 1.6f), Ink);
                }
                else
                {
                    glass.Plain(new Rect(at.x + 30f + i * 1.6f, y - half, step * 1.6f, half * 2f), Ink);
                    glass.Plain(new Rect(at.xMax - 30f - (i + step) * 1.6f, y - half, step * 1.6f, half * 2f), Ink);
                }
            }
        }

        private static void CountDown(float left)
        {
            float length = Beat(taken);
            int count = Mathf.CeilToInt(left / length);
            if (count < 1 || count > 3) return;
            float share = left / length - (count - 1);      // 1 when a number comes, 0 when it goes
            // Not on somebody's face: between two, and beside one
            float x = sitters[0].IsThere && sitters[1].IsThere ? Live.center.x : Live.xMax - 150f, size = Mathf.Lerp(0.62f, 0.74f, share * share);
            glass.Picture(places, new Rect(x - 128f * size, Live.y + 300f - 192f * size, 256f * size, 384f * size), Cell(Words, new Rect((3 - count) * 256f, 0f, 256f, 384f)), new Color(1f, 1f, 1f, Mathf.Clamp01(share * 3f)));
            if (count == 1) glass.Picture(places, new Rect(Live.center.x - 192f, Live.yMax - 134f, 384f, 128f), Cell(Words, new Rect(0f, 384f, 384f, 128f)), Color.white);
        }

        private static void ShowDeveloping(float since)
        {
            float share = Mathf.InverseLerp(ShotAt(Shots - 1) + Looks, Falls, since);
            glass.Plain(Live, new Color(0.10f, 0.035f, 0.04f), 10f);
            glass.Picture(places, new Rect(Live.center.x - 288f, Live.center.y - 150f, 576f, 192f), Cell(Words, new Rect(384f, 384f, 384f, 128f)), Color.white);
            var bar = new Rect(Live.center.x - 240f, Live.center.y + 90f, 480f, 22f);
            glass.Plain(bar, new Color(0.26f, 0.09f, 0.09f), 11f);
            glass.Plain(new Rect(bar.x, bar.y, Mathf.Max(22f, bar.width * share), bar.height), Yellow, 11f);
        }

        /// <summary>All four, large, and what to do with them.</summary>
        private static void ShowStrip(float since)
        {
            for (int i = 0; i < Shots; i++)
            {
                float come = Mathf.SmoothStep(0f, 1f, (since - i * 0.08f) / 0.25f);
                var at = new Rect(Live.x + i % 2 * 510f, Live.y + i / 2 * 384f, 498f, 373.5f);
                glass.Plain(at, new Color(Paper.r, Paper.g, Paper.b, come), 6f);
                glass.Picture(paper.Sheet, new Rect(at.x + 10f, at.y + 8f, at.width - 20f, at.height - 16f), PartOf(Frame(i)), new Color(1f, 1f, 1f, come));
            }
            glass.Picture(places, new Rect(Below.x + 20f, Below.y + 2f, 576f, 96f), Cell(Words, new Rect(0f, 512f, 384f, 64f)), Color.white);
            glass.Write("OUTSIDE, IN THE SLOT", Below.xMax - 20f, Below.y + 38f, 26f, Pale, 1f, 380f);
        }

        // ---- what to say about it ----

        /// <summary>To whoever sits there. Null: nothing.</summary>
        public static string Hint(bool isNew)
        {
            if (keeping == 3) return "The strip could not be saved";
            if (keeping > 0) return Time.unscaledTime - keptAt < 7f ? "The strip is in your pictures, in the folder **Puck Palace**" : null;
            if (IsShown) return "{press,press:Track} to save the strip as a picture";
            return isNew && !IsRunning ? "{Turn Left} {Turn Right} to dress up, {Move Forward} {Move Backward} to go somewhere else, {Jump} for four photos. Pose with the mouse. {Use} to get out" : null;
        }

        /// <summary>To somebody before the curtain.</summary>
        public static string Offer()
        {
            string Name(int seat)
            {
                var round = CinemaPlay.At(CinemaPlay.Booth + seat);
                var player = round == null ? null : CinemaHands.PlayerOf(round.Who);
                return round == null ? null : "**" + (player ? CinemaScores.Clean(player.Username) : "Somebody") + "**";
            }
            string one = Name(0), two = Name(1);
            if (one != null && two != null) return one + " and " + two + " are in there";
            string other = one ?? two;
            return "{press,press:Use} to have your photo taken" + (other == null ? "" : " with " + other);
        }
    }
}

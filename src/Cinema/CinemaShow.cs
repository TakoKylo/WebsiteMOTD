using System;
using System.Text.RegularExpressions;
using UnityEngine;
using Object = UnityEngine.Object;

namespace WebsiteMOTD
{
    /// <summary>
    /// The programme. With nothing in the queue the lights are up and the house's slides run. When somebody has
    /// picked something the curtain shuts, the lights go down, and once its page is there the curtain opens and
    /// the film begins. The light the picture throws into the hall comes from here too: the shaders read all of
    /// this from the globals set below (Palace.hlsl in tools\cinema).
    /// </summary>
    internal static class CinemaShow
    {
        private const float ShutSeconds = 1.7f, OpenSeconds = 2.8f;
        private const float DarkSeconds = 0.35f, BrightSeconds = 0.9f;
        private const float LightsDownSeconds = 3f, LightsUpSeconds = 4f;
        private const float HouseIdle = 0.72f, HouseFilm = 0.07f, HouseWithout = 0.42f;
        private const float LeadSeconds = 1.4f;         // the curtain is half open when the film begins
        private const float SettleSeconds = 0.25f;      // from a film beginning that nobody has announced to the curtain opening
        private const float StillSeconds = 5f;          // with a page where nothing begins
        private const float PatienceSeconds = 8f;       // and with one that never says that it is there
        private const float SlideSeconds = 9f, TurnSeconds = 1.2f;
        private const int Slides = 4;
        private const float Thrown = 1.7f, ThrownBySlides = 0.22f;
        private const int Columns = 16, Rows = 9;       // the small picture for what the film lights up

        private const long Nothing = -1, OnlySlides = 0;

        private static long behind;             // what is on the screen, behind the curtain or not: Nothing, OnlySlides or a film
        private static float house, curtain, bright, sound;
        private static float waiting, begun;
        private static int slide, slideBefore;
        private static float slideSince;
        private static bool fromStart;

        private static Texture2D small;
        private static RenderTexture still;     // the end of a film that is over: its page is on its way to another already
        private static readonly Vector3[] seen = new Vector3[Columns * Rows], shown = new Vector3[Columns * Rows];
        private static readonly Color[] pixels = new Color[Columns * Rows];
        private static readonly Vector3[] thirds = new Vector3[3];
        private static Material plain;

        /// <summary>
        /// Whether this player lets the mod show them films, and the game can. The switch for the screens at the rink
        /// has no say in it, there is one for screens like this.
        /// </summary>
        public static bool CanShowFilms => MOTDUI.CinemaScreensEnabled && !MOTDUI.IsOptedOut && WebViewGate.Allowed;

        /// <summary>Whether there is a film to be seen at this moment.</summary>
        public static bool IsFilmOn => behind > OnlySlides && curtain > 0.35f && bright > 0.5f;

        /// <summary>How far the hall's own lights are up, 0 to 1.</summary>
        public static float House => house;

        /// <summary>How far the curtain is open, and whether it is moving.</summary>
        public static float Curtain => curtain;
        public static bool CurtainMoves { get; private set; }

        /// <summary>The colour the picture throws into the hall, by the left, middle and right of the screen.</summary>
        public static Vector3 Film(int third) => thirds[third];

        /// <summary>What is on, in words. Null while there is nothing on or nobody has said what it is called.</summary>
        public static string Title { get; private set; }

        private static readonly int LevelId = Shader.PropertyToID("_PalaceLevel"), ShowId = Shader.PropertyToID("_PalaceShow"), TurnId = Shader.PropertyToID("_PalaceTurn"),
            ScreenId = Shader.PropertyToID("_PalaceScreen"), FitId = Shader.PropertyToID("_PalaceFit"), SmallId = Shader.PropertyToID("_PalaceSmall"),
            LeftId = Shader.PropertyToID("_PalaceFilmLeft"), MiddleId = Shader.PropertyToID("_PalaceFilmMiddle"), RightId = Shader.PropertyToID("_PalaceFilmRight");

        public static void Start()
        {
            behind = Nothing;
            curtain = bright = sound = waiting = begun = 0f;
            house = Wanted() > OnlySlides ? HouseFilm : HouseIdle;
            slide = slideBefore = 0;
            slideSince = Time.unscaledTime;
            fromStart = true;
            Title = null;
            small = new Texture2D(Columns, Rows, TextureFormat.RGBAHalf, false, true) { name = "MOTD Cinema Small", wrapMode = TextureWrapMode.Clamp };
            var screen = CinemaView.Root.Find("Plain Screen");
            plain = screen ? screen.GetComponent<Renderer>().sharedMaterial : null;
            Array.Clear(shown, 0, shown.Length);
        }

        public static void Stop()
        {
            if (small) Object.Destroy(small);
            small = null;
            Release();
            plain = null;
            Title = null;
            behind = Nothing;
            sound = 0f;
            Shader.SetGlobalVector(LevelId, Vector4.zero);
            // The textures are gone or somebody else's from now on.
            Shader.SetGlobalTexture(ScreenId, Texture2D.blackTexture);
            Shader.SetGlobalTexture(SmallId, Texture2D.blackTexture);
        }

        private static long Wanted() => CanShowFilms && Plugin.Current != null ? Plugin.Current.Id : OnlySlides;

        public static void LateTick()
        {
            float step = Time.unscaledDeltaTime;
            Play(step);
            TurnSlides();
            var film = Plugin.Current;
            // Who doesn't see it can still read what it is.
            Title = film == null ? null : Tidy(CanShowFilms && ScreenPage.LoadedItem == film.Id ? ScreenPage.LoadedTitle : QueueTitles.Of(film.Url));
            Paint(step);
        }

        // ---- the programme ----

        private static void Play(float step)
        {
            long wanted = Wanted();
            bool others = wanted == OnlySlides && Plugin.Current != null;     // they are watching something you can't see
            float lights = wanted > OnlySlides ? HouseFilm : others ? HouseWithout : HouseIdle;
            house = Mathf.MoveTowards(house, lights, step / (lights < house ? LightsDownSeconds : LightsUpSeconds));

            float was = curtain;
            if (wanted != behind)
            {
                // Dark first: what comes next would be seen loading.
                if (behind > OnlySlides && !still) still = ScreenPage.CopyPicture();
                bright = Mathf.MoveTowards(bright, 0f, step / DarkSeconds);
                sound = Mathf.MoveTowards(sound, 0f, step / DarkSeconds);
                if (bright <= 0f) curtain = Mathf.MoveTowards(curtain, 0f, step / ShutSeconds);
                waiting += step;
                begun = ScreenPage.LoadedItem == wanted && ScreenPage.HasBegun ? begun + step : 0f;
                if (curtain <= 0f && bright <= 0f && IsReady(wanted))
                {
                    behind = wanted;
                    if (behind > OnlySlides) ScreenPage.FromTheTop();
                    Release();
                    slide = slideBefore = 0;
                    slideSince = Time.unscaledTime;
                }
            }
            else
            {
                waiting = 0f;
                Release();
                curtain = Mathf.MoveTowards(curtain, 1f, step / OpenSeconds);
                bright = Mathf.MoveTowards(bright, 1f, step / BrightSeconds);
                sound = Mathf.MoveTowards(sound, 1f, step / BrightSeconds);
            }
            CurtainMoves = curtain != was;
            fromStart &= behind == Nothing;
        }


        private static void Release()
        {
            if (still) Object.Destroy(still);
            still = null;
        }

        private static bool IsReady(long wanted)
        {
            if (wanted == OnlySlides) return true;
            bool isThere = ScreenPage.LoadedItem == wanted && ScreenPage.Picture;
            // The server starts the film for everybody at the same moment, and says so a little before.
            double beginsIn = QueueSync.BeginsIn(wanted);
            if (isThere && (beginsIn < LeadSeconds || begun > SettleSeconds)) return true;
            if (QueueSync.ServerKeepsTime && double.IsPositiveInfinity(beginsIn)) return false;     // it waits for somebody, but not for long
            // On coming in there is nothing to shut first, so the page has had less time.
            return isThere && ScreenPage.LoadedFor > StillSeconds || waiting > (fromStart ? PatienceSeconds + 4f : PatienceSeconds);
        }

        private static void TurnSlides()
        {
            if (behind != OnlySlides || Time.unscaledTime - slideSince < SlideSeconds) return;
            slideBefore = slide;
            slide = (slide + 1) % Slides;
            slideSince = Time.unscaledTime;
        }

        // ---- what the shaders are told ----

        private static void Paint(float step)
        {
            bool film = behind > OnlySlides;
            var picture = still ? still : ScreenPage.Picture;
            float open = Mathf.SmoothStep(0f, 1f, curtain);
            float filmed = film && picture ? bright : 0f, slides = behind == OnlySlides ? bright : 0f;

            // The small picture, a little behind the big one: a cut would make the whole hall flash.
            bool any = filmed > 0f && (still || ScreenPage.Sample(Columns, Rows, seen));
            var slideLight = new Vector3(0.42f, 0.24f, 0.17f);
            float follow = 1f - Mathf.Exp(-step * 14f);
            for (int k = 0; k < 3; k++) thirds[k] = Vector3.zero;
            for (int i = 0; i < shown.Length; i++)
            {
                shown[i] = Vector3.Lerp(shown[i], any ? seen[i] : slides > 0f ? slideLight : Vector3.zero, follow);
                pixels[i] = new Color(shown[i].x, shown[i].y, shown[i].z);
                thirds[Third(i % Columns)] += shown[i];
            }
            small.SetPixels(pixels);
            small.Apply(false);
            for (int k = 0; k < 3; k++)
            {
                // The left and the right third are six and five fields wide, and the middle five.
                thirds[k] /= (k == 0 ? 6 : 5) * Rows;
                thirds[k] = thirds[k] * (Thrown * filmed * open) + Vector3.one * (ThrownBySlides * slides * open);
            }

            Shader.SetGlobalVector(LevelId, new Vector4(house, curtain, Mathf.Max(filmed * 1.6f, slides * 0.6f) * open, 1f));
            Shader.SetGlobalVector(ShowId, new Vector4(filmed, slides, slide, slideBefore));
            Shader.SetGlobalVector(TurnId, new Vector4(Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - slideSince) / TurnSeconds), picture ? picture.width : 1f, picture ? picture.height : 1f, 0f));
            Shader.SetGlobalVector(LeftId, thirds[0]);
            Shader.SetGlobalVector(MiddleId, thirds[1]);
            Shader.SetGlobalVector(RightId, thirds[2]);
            Shader.SetGlobalTexture(SmallId, small);
            if (picture)
            {
                Shader.SetGlobalTexture(ScreenId, picture);
                // Bars where the picture has another shape than the screen. The browser gives its top row first.
                float shape = picture.width / (float)picture.height / (CinemaPlan.ScreenWidth / CinemaPlan.ScreenHeight);
                Shader.SetGlobalVector(FitId, new Vector4(Mathf.Min(1f, shape), Mathf.Min(1f, 1f / shape), 0f, -1f));
            }
            if (plain)
            {
                plain.mainTexture = filmed > 0f ? picture : null;
                plain.mainTextureScale = new Vector2(1f, -1f);
                plain.mainTextureOffset = new Vector2(0f, 1f);
                plain.color = Color.white * filmed;
            }
        }

        private static readonly Vector3 UpstairsDoor = new Vector3(CinemaPlan.BalconyDoorX, CinemaPlan.Upstairs + 1.5f, 0f);

        private static int Third(int column) => column < 6 ? 0 : column < 11 ? 1 : 2;

        // ---- how loud ----

        /// <summary>
        /// How loud the film is at a place, 0 to 1. In the hall it is everywhere, from the speakers behind the screen
        /// and along the walls. Out in the lobby only what comes through the doors is left of it, and on the way up to
        /// the balcony what comes down from there.
        /// </summary>
        public static float Loudness(Vector3 at)
        {
            if (!CinemaView.IsUp || behind <= OnlySlides) return 0f;
            // The next film is there already, behind the curtain, and waits for its beginning.
            if (ScreenPage.LoadedItem != 0 && ScreenPage.LoadedItem != behind) return 0f;
            float z = at.z, share;
            if (at.IsStairwell()) return sound * Mathf.Lerp(0.55f, 0.13f, (at - UpstairsDoor).magnitude / 7f);
            if (z >= 0f) share = Mathf.Lerp(0.86f, 1f, z / 14f);
            else if (z >= CinemaPlan.LobbyTo) share = Mathf.Lerp(0.24f, 0.86f, 1f + z / -CinemaPlan.LobbyTo);
            else if (z >= CinemaPlan.Doors) share = Mathf.Lerp(0.03f, 0.13f, (z - CinemaPlan.Doors) / (CinemaPlan.LobbyTo - CinemaPlan.Doors));
            else share = Mathf.Lerp(0f, 0.03f, (z - CinemaPlan.Facade) / (CinemaPlan.Doors - CinemaPlan.Facade));
            if (z < CinemaPlan.LobbyTo) share *= 1f + 0.8f * CinemaDoors.HallOpen;
            return share * sound;
        }

        // ---- the title ----


        private static readonly Regex Around = new Regex(@"^\(\d+\+?\)\s*|\s+[-–—|•]\s+(YouTube( Music)?|Twitch|Vimeo|Dailymotion|SoundCloud|Kick|TikTok|X|Reddit|Bilibili)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static string tidied, tidy;

        /// <summary>The name of the film, without the number of news and the name of the site that pages put around it.</summary>
        private static string Tidy(string title)
        {
            if (title == tidied) return tidy;
            tidied = title;
            tidy = null;
            if (string.IsNullOrWhiteSpace(title)) return null;
            string clean = title.Trim();
            for (string before = null; before != clean;)
            {
                before = clean;
                clean = Around.Replace(clean, "").Trim();
            }
            // A page that has no name for the video yet
            if (clean.Length == 0 || clean.Equals("YouTube", StringComparison.OrdinalIgnoreCase) || clean.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return null;
            return tidy = clean;
        }
    }
}

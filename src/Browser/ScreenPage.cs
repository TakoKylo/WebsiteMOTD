using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace WebsiteMOTD
{
    /// <summary>
    /// The one page behind all screens in the world: the two at the goals, the one in Open World's theatre and the one
    /// in the cinema. <see cref="MOTDWorldScreen"/> has the screens, here is what is on them.
    ///
    /// Most of what gets queued plays on the stage (stage.html), which stays loaded between two videos. The rest is
    /// shown as the page it is, and page.js finds its video. Both say the same things about it. Steam's browser can't
    /// have the stage: there the player that would be on it is the page.
    /// </summary>
    internal static class ScreenPage
    {
        private const int Width = 1920, Height = 1080;
        private const float FallbackSeconds = 25f;

        private static WebPage page;
        private static bool onStage;            // it is there and takes orders
        private static bool dead, resting, attended;
        private static float size = 1f, volume;

        private static string address;          // what is on, as it was asked for
        private static QueueLink link;
        private static long item;               // its number in the queue, 0 for the server's own page
        private static bool plain;              // its player could not show it, so it is shown as the page it is on
        private static bool isReady;
        private static float hopeUntil = float.MaxValue;    // there has to be a video by then, on a page that is there for one
        private static float loadedAt;

        /// <summary>Whether it is shown in its site's player for embedding.</summary>
        private static bool HasPlayer => item != 0 && link.Kind != null && !plain;

        public static bool IsOpen => page != null;

        /// <summary>The page itself, for whoever gives it the mouse.</summary>
        public static WebPage Page => page;

        /// <summary>What the page shows, its top row first. Null while there is nothing.</summary>
        public static RenderTexture Picture => page != null && !resting ? page.Picture.Texture : null;

        /// <summary>The queue item that is there and could be watched, and for how many seconds it has been.</summary>
        public static long LoadedItem { get; private set; }
        public static float LoadedFor => LoadedItem != 0 ? Time.unscaledTime - loadedAt : 0f;

        /// <summary>The name of it, or null while it isn't known.</summary>
        public static string LoadedTitle { get; private set; }

        /// <summary>Whether its video has begun to play.</summary>
        public static bool HasBegun { get; private set; }

        /// <summary>Whether it was already running when it was loaded here.</summary>
        public static bool CameLate { get; private set; }

        public static void Open()
        {
            if (page != null || !Browser.Load()) return;
            dead = false;
            Measure(out int width, out int height, out float scale);
            page = WebPage.Open("Screen", width, height, scale, forTheWorld: true);
            page.Said += Hear;
        }

        public static void Close()
        {
            if (page == null) return;
            page.Close();
            page = null;
            onStage = resting = false;
            Forget();
            if (small) Object.Destroy(small);
            small = null;
            hasFields = isNew = false;
        }

        /// <summary>How sharp the picture is: 1 is 1080 lines. The page itself doesn't change with it.</summary>
        public static void Resize(float to)
        {
            size = Mathf.Clamp(to, 0.4f, 1f);
            if (page == null) return;
            Measure(out int width, out int height, out float scale);
            page.Resize(width, height, scale);
        }

        private static void Measure(out int width, out int height, out float scale)
        {
            width = Mathf.RoundToInt(Width * size / 2f) * 2;
            height = Mathf.RoundToInt(Height * size / 2f) * 2;
            scale = height / (float)Height;
        }

        public static void SetVolume(float to)
        {
            volume = to;
            if (page == null) return;
            page.Muted = volume <= 0f;
            page.Run("window.__motd&&__motd.set({volume:" + Number(volume) + "})");
        }

        /// <summary>Whether anybody can see it. If not, it goes on without its pictures being copied.</summary>
        public static bool IsWatched { set { if (page != null) page.Asleep = !value; } }

        /// <summary>Whether somebody has the mouse on it, in the browser. Then a video may stand still.</summary>
        public static bool IsAttended
        {
            set
            {
                attended = value;
                page?.Run("window.__motd&&__motd.set({attended:" + Truth(value) + "})");
            }
        }

        // ---- what is on ----

        /// <summary>Whether that is what is on. The same video queued twice is two items.</summary>
        public static bool Shows(string url, long id) => page != null && !resting && address == url && item == id;

        /// <summary>From the beginning, or where the item is by now.</summary>
        public static void Reload() { if (address != null) Load(address, item); }

        /// <param name="id">Its number in the queue, or 0 for a page that is just there.</param>
        public static void Load(string url, long id)
        {
            if (page == null) return;
            Forget();
            address = url;
            item = id;
            link = QueueLink.Parse(url);
            CameLate = item != 0 && QueueSync.Elapsed(item) > 1.0;
            LoadedTitle = item != 0 ? QueueTitles.Of(url) : null;
            if (resting) page.Show(true);
            resting = false;
            if (item != 0 && !dead) QueueSync.Tell("loading:" + item);
            Plugin.Log("On the screens" + (item != 0 ? " (id=" + item + ")" : "") + ": " + url);
            Start();
        }

        private static void Start()
        {
            hopeUntil = float.MaxValue;
            if (HasPlayer && page.HasStage)
            {
                if (onStage) Play();
                else page.Go(Browser.Stage);        // and it will say when it is there
                return;
            }
            onStage = false;
            if (plain || HasPlayer) hopeUntil = Time.unscaledTime + FallbackSeconds;
            page.Go(item == 0 ? address : HasPlayer ? link.Alone(QueueSync.Elapsed(item)) : link.Url);
        }

        /// <summary>Nothing to show: whatever plays stops.</summary>
        public static void Rest()
        {
            if (page == null || resting) return;
            Forget();
            resting = true;
            if (onStage) page.Run("stage.stop()");
            else page.Go("about:blank");
            page.Show(false);
        }

        private static void Forget()
        {
            address = null;
            link = null;
            item = LoadedItem = 0;
            LoadedTitle = null;
            HasBegun = CameLate = plain = isReady = false;
            hopeUntil = float.MaxValue;
        }

        private static string Item(string more) => "{item:" + item + ",base:" + Number(link.From) + ",at:" + Number(Math.Max(0, QueueSync.Elapsed(item)))
            + ",hold:" + Truth(QueueSync.ServerKeepsTime) + ",loose:" + Truth(!QueueSync.ServerKeepsTime) + ",live:" + Truth(link.Live) + more + "}";

        private static void Play()
        {
            string who = Plugin.Current != null && Plugin.Current.Id == item ? Plugin.Current.Username : null;
            page.Run("stage.play(" + Item(",kind:" + Browser.Quote(link.Kind) + ",id:" + Browser.Quote(link.Id)
                + ",title:" + Browser.Quote(LoadedTitle) + ",by:" + Browser.Quote(string.IsNullOrEmpty(who) ? "" : "Queued by " + who)) + ")");
        }

        /// <summary>The server's clock: the item is that many seconds on. Below 0 it begins that much later.</summary>
        public static void Clock(long id, double seconds, bool loose)
        {
            if (page == null || id != item || item == 0) return;
            page.Run("window.__motd&&__motd.clock(" + item + "," + Number(seconds) + "," + Truth(loose) + ")");
        }

        /// <summary>Back to where the video began, for when it has been playing behind a curtain.</summary>
        public static void FromTheTop()
        {
            if (page != null && item != 0 && !CameLate) page.Run("window.__motd&&__motd.fromTheTop(" + item + ")");
        }

        /// <summary>The name of an item has come in some other way than from its page.</summary>
        public static void Titled(string url, string title)
        {
            if (page == null || item == 0 || url != address) return;
            LoadedTitle = title;
            if (onStage) page.Run("stage.title(" + item + "," + Browser.Quote(title) + ")");
        }

        // ---- what the page says ----

        /// <summary>Every frame.</summary>
        public static void Tick()
        {
            if (page == null) return;
            if (page.Tick()) isNew = true;
            Shrink();
            if (HasBegun && !page.Asleep) page.ExpectPictures();
            if (!isReady && hopeUntil < Time.unscaledTime)
            {
                hopeUntil = float.MaxValue;
                QueueSync.Tell("failed:" + item + ":" + (plain ? "youtube" : "silent"));
            }
        }

        private static void Hear(string word, string rest)
        {
            switch (word)
            {
                case "js":
                    Script(rest);
                    break;
                case "start":
                    if (rest == Browser.Stage) break;
                    // Somebody who watches in the browser has clicked on something that led away. Back to it.
                    if (onStage && item != 0) page.Go(Browser.Stage);
                    onStage = false;
                    break;
                case "loaded":
                    if (item == 0 || HasPlayer || rest == Browser.Stage || LoadedItem != 0) break;      // a player says when it is ready
                    Loaded();
                    break;
                case "title":
                    // Not every page has a name for its video, but it has one for itself. Not so the players, but for YouTube's.
                    if (item != 0 && (!HasPlayer || link.IsYouTube && !page.HasStage) && !string.IsNullOrWhiteSpace(rest) && !rest.StartsWith("http")) LoadedTitle = QueueTitles.Of(address) ?? rest;
                    break;
                case "broken":
                    // With an answer from the site there is at least something to look at.
                    if (item != 0 && !(HasPlayer && page.HasStage) && rest.Split(':') is { Length: > 1 } parts && parts[1] == "0") QueueSync.Tell("failed:" + item + ":page");
                    break;
                case "again":
                    onStage = false;
                    if (resting || address == null) break;
                    LoadedItem = 0;
                    HasBegun = isReady = false;
                    Start();
                    break;
                case "crashed":
                    onStage = false;
                    if (item != 0) QueueSync.Tell("failed:" + item + ":crashed");
                    break;
                case "failed":
                    dead = true;
                    if (item != 0) QueueSync.Tell("failed:" + item + ":browser");
                    break;
            }
        }

        /// <summary>Messages from page.js and stage.html: a word, the number of the item, and what goes with it.</summary>
        private static void Script(string message)
        {
            string[] parts = message.Split(new[] { ':' }, 3);
            string word = parts[0];
            if (word == "page")
            {
                bool isPlayer = HasPlayer && !page.HasStage;     // with nothing around it that somebody could want to click on
                page.Run("__motd.set({world:true,volume:" + Number(volume) + ",attended:" + Truth(attended) + (isPlayer ? ",stays:true" : "") + "})");
                if (item != 0 && !onStage && !message.EndsWith(Browser.Stage)) page.Run("__motd.begin(" + Item("") + ")");
                return;
            }
            if (word == "stage")
            {
                if (item != 0 && !HasPlayer) return;    // it was still on its way when something else came up
                onStage = true;
                if (HasPlayer) Play();
                return;
            }
            // From an item that is over the page may still have something to say.
            if (parts.Length < 2 || !long.TryParse(parts[1], out long id) || id != item || item == 0) return;
            string rest = parts.Length > 2 ? parts[2] : "";
            switch (word)
            {
                case "ready":
                    isReady = true;
                    Loaded();
                    QueueSync.Tell("ready:" + item);
                    break;
                case "began":
                    HasBegun = true;
                    break;
                case "length":
                    QueueSync.Tell("length:" + item + ":" + rest);
                    break;
                case "title":
                    if (string.IsNullOrWhiteSpace(rest)) break;
                    LoadedTitle = rest;
                    QueueTitles.Learn(address, rest);
                    break;
                case "ended":
                    QueueSync.Tell("ended:" + item);
                    break;
                case "refused":
                    Refused(rest);
                    break;
            }
        }

        private static void Loaded()
        {
            LoadedItem = item;
            loadedAt = Time.unscaledTime;
        }

        private static void Refused(string why)
        {
            Plugin.Log("Item " + item + " can't be shown: " + why);
            // Some videos may only be watched on YouTube itself. So there. The stage says why, by a number.
            if (link.IsYouTube && !plain && why.StartsWith(page.HasStage ? "youtube-" : "youtube"))
            {
                plain = true;
                Start();
            }
            else QueueSync.Tell("failed:" + item + ":" + why);
        }

        // ---- the light of the picture ----

        private const int Columns = 16, Rows = 9;
        private static RenderTexture small;
        private static readonly Vector3[] fields = new Vector3[Columns * Rows];
        private static bool hasFields, wanted, underway, isNew;

        /// <summary>
        /// The picture in 16 x 9 fields, from the bottom left: the average colour of each, as light. They are a few
        /// frames old, the graphics card works them out in passing. False while there are none.
        /// </summary>
        public static bool Sample(int columns, int rows, Vector3[] into)
        {
            wanted = true;
            if (!hasFields || Picture == null || columns != Columns || rows != Rows) return false;
            Array.Copy(fields, into, fields.Length);
            return true;
        }

        private static void Shrink()
        {
            if (!wanted || !isNew || underway || Picture == null) return;
            wanted = isNew = false;
            if (!small) small = new RenderTexture(Columns, Rows, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { name = "MOTD Page Light", hideFlags = HideFlags.HideAndDontSave };
            var before = RenderTexture.active;
            Graphics.Blit(Picture, small);      // from its smaller versions, so every point is an average
            RenderTexture.active = before;
            underway = true;
            AsyncGPUReadback.Request(small, 0, request =>
            {
                underway = false;
                if (request.hasError || page == null) return;
                var light = request.GetData<Color>();
                // Its top row comes first
                for (int row = 0; row < Rows; row++)
                for (int column = 0; column < Columns; column++)
                {
                    var c = light[(Rows - 1 - row) * Columns + column];
                    fields[row * Columns + column] = new Vector3(c.r, c.g, c.b);
                }
                hasFields = true;
            });
        }

        /// <summary>The picture as it is now, for whoever wants to keep it. Null if there is none.</summary>
        public static RenderTexture CopyPicture()
        {
            var picture = Picture;
            if (picture == null) return null;
            var copy = new RenderTexture(picture.descriptor) { name = "MOTD Page Copy", filterMode = picture.filterMode, wrapMode = picture.wrapMode, anisoLevel = picture.anisoLevel };
            copy.Create();
            Graphics.CopyTexture(picture, copy);
            return copy;
        }

        private static string Number(double number) => number.ToString("0.###", CultureInfo.InvariantCulture);
        private static string Truth(bool truth) => truth ? "true" : "false";
    }
}

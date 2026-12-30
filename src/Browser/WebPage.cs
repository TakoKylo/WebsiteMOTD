using System;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// One page of the browser. It lives in processes of its own, so the game never waits for it: everything asked of
    /// it happens a little later, and what it has to say arrives in <see cref="Tick"/>.
    ///
    /// There are two kinds: <see cref="EdgePage"/> is Windows' own browser, <see cref="SteamPage"/> the one that Steam
    /// has on every system.
    /// </summary>
    internal abstract class WebPage
    {
        // A page that crashes every time must not be loaded for ever.
        private const int Crashes = 3;
        private const float CrashSeconds = 300f;
        private int crashes;
        private float crashedAt = float.MinValue;
        private bool asleep, muted;

        /// <summary>
        /// What the page says: a word, and what goes with it.
        /// <list type="bullet">
        /// <item>js: a message from a script, see page.js and stage.html</item>
        /// <item>start, loaded, url: with the address. The last also comes when a page changes its address by itself</item>
        /// <item>broken: status:http:address, there is no such page or no way to it</item>
        /// <item>title, history</item>
        /// <item>again: the page is gone, because it or the browser has crashed. Whatever it showed has to be loaded again</item>
        /// <item>crashed: the same, but it has happened too often. Better something else next time</item>
        /// <item>failed: there is no browser, and there won't be</item>
        /// </list>
        /// </summary>
        public event Action<string, string> Said;

        protected string Name { get; }
        protected bool IsClosed { get; private set; }

        public WebPicture Picture { get; }
        public bool CanGoBack { get; protected set; }
        public bool CanGoForward { get; protected set; }

        protected WebPage(string name, int width, int height, bool forTheWorld)
        {
            Name = name;
            Picture = new WebPicture(forTheWorld);
            WebViewGate.MarkNativeInitStarting();
            Plugin.Log(name + " page opened, " + width + "x" + height + (WebViewGate.UsesSteam ? ", in Steam's browser." : ClientConfig.WebViewSafe ? ", in safe mode." : "."));
        }

        /// <summary>After <see cref="Browser.Load"/> has said that there is a browser.</summary>
        /// <param name="scale">How many pixels of the picture go into one of the page's.</param>
        public static WebPage Open(string name, int width, int height, float scale, bool forTheWorld)
        {
            if (WebViewGate.UsesSteam) return new SteamPage(name, width, height, scale, forTheWorld);
            return new EdgePage(name, width, height, scale, forTheWorld);
        }

        /// <summary>
        /// Whether it can have the stage, stage.html, with the sites' players in it. That takes scripts in the frames
        /// of a page. Without it each of those players is a page of its own.
        /// </summary>
        public abstract bool HasStage { get; }

        public abstract void Go(string url);
        public abstract void Run(string script);
        public abstract void Back();
        public abstract void Forward();
        public abstract void Reload();
        public abstract void Resize(int width, int height, float scale);

        /// <summary>While nobody can see the page its pictures stay where they are. It goes on running, and can be heard.</summary>
        public bool Asleep
        {
            get => asleep;
            set
            {
                if (asleep == value) return;
                asleep = value;
                Sleep(value);
            }
        }
        protected abstract void Sleep(bool on);

        /// <summary>No sound from it at all, whatever its scripts do. How loud it is otherwise is up to page.js.</summary>
        public bool Muted
        {
            set
            {
                if (muted == value) return;
                muted = value;
                Mute(value);
            }
        }
        protected abstract void Mute(bool on);

        /// <summary>Puts the page away like a tab in the background: it draws nothing and gives memory back.</summary>
        public abstract void Show(bool visible);

        public abstract void Mouse(Native.Mouse input);
        public abstract void Key(bool down, int key, int modifiers = 0, bool repeat = false, string text = "");
        public abstract void Type(string text);

        /// <summary>Every frame. True if there is a new picture.</summary>
        public abstract bool Tick();

        /// <summary>Every frame in which a video plays: there have to be new pictures.</summary>
        public abstract void ExpectPictures();

        public void Close()
        {
            if (IsClosed) return;
            IsClosed = true;
            Picture.Destroy();
            End();
        }
        protected abstract void End();

        protected void Say(string word, string rest) => Said?.Invoke(word, rest);

        /// <summary>The page is gone. Whatever it showed gets loaded again, unless that hasn't helped before.</summary>
        protected void SayCrashed(string rest)
        {
            CanGoBack = CanGoForward = false;
            if (Time.unscaledTime - crashedAt > CrashSeconds) crashes = 0;
            crashedAt = Time.unscaledTime;
            bool enough = ++crashes > Crashes;
            Plugin.LogError(Name + (enough ? " page keeps crashing and is left alone." : " page has crashed, and is loaded again."));
            Say(enough ? "crashed" : "again", rest);
        }
    }
}

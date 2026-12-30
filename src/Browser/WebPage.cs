using System;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// One page of the browser. It lives in processes of its own, so the game never waits for it: everything asked of
    /// it happens a little later, and what it has to say arrives in <see cref="Tick"/>.
    /// </summary>
    internal sealed class WebPage
    {
        private readonly int id;
        private readonly string name;
        private readonly bool forTheWorld;
        private char[] heard = new char[2048];
        private bool closed, asleep, muted;

        // A page that crashes every time must not be loaded for ever.
        private const int Crashes = 3;
        private const float CrashSeconds = 300f;
        private int crashes;
        private float crashedAt = float.MinValue;

        // Windows may stop handing out pictures without a word.
        private const float StillSeconds = 5f, AnswerSeconds = 2f;
        private long arrived = -1;
        private float arrivedAt;
        private bool isAsked;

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

        public WebPicture Picture { get; }
        public bool CanGoBack { get; private set; }
        public bool CanGoForward { get; private set; }

        public WebPage(string name, int width, int height, float scale, bool forTheWorld)
        {
            this.name = name;
            this.forTheWorld = forTheWorld;
            Browser.Prepare();
            Picture = new WebPicture(forTheWorld);
            id = Native.Motd_Open(width, height, scale, 0);
            Native.Motd_RunOnEveryPage(id, Browser.Resource("page.js"));
            Plugin.Log(name + " page opened, " + width + "x" + height + ".");
        }

        public void Go(string url) => Native.Motd_Go(id, url);
        public void Run(string script) => Native.Motd_Run(id, script);
        public void Back() => Native.Motd_History(id, -1);
        public void Forward() => Native.Motd_History(id, 1);
        public void Reload() => Native.Motd_History(id, 0);

        /// <param name="scale">How many pixels of the picture go into one of the page's.</param>
        public void Resize(int width, int height, float scale) => Native.Motd_Size(id, width, height, scale);

        /// <summary>While nobody can see the page its pictures stay where they are. It goes on running, and can be heard.</summary>
        public bool Asleep
        {
            get => asleep;
            set
            {
                if (asleep == value) return;
                asleep = value;
                arrived = -1;
                Native.Motd_Sleep(id, value ? 1 : 0);
            }
        }

        /// <summary>No sound from it at all, whatever its scripts do. How loud it is otherwise is up to page.js.</summary>
        public bool Muted
        {
            set
            {
                if (muted == value) return;
                muted = value;
                Native.Motd_Mute(id, value ? 1 : 0);
            }
        }

        /// <summary>Puts the page away like a tab in the background: it draws nothing and gives memory back.</summary>
        public void Show(bool visible) => Native.Motd_Show(id, visible ? 1 : 0);

        public void Mouse(Native.Mouse input) => Native.Motd_Mouse(id, ref input);
        public void Key(bool down, int key, int modifiers = 0, bool repeat = false, string text = "") => Native.Motd_Key(id, down ? 1 : 0, key, modifiers, repeat ? 1 : 0, text);
        public void Type(string text) => Native.Motd_Type(id, text);

        /// <summary>Every frame. True if there is a new picture.</summary>
        public bool Tick()
        {
            // Not without end: a script can say things faster than they are read.
            for (int i = 0; i < 200 && !closed; i++)
            {
                string message = Next();
                if (message == null) break;
                try { Hear(message); }
                catch (Exception e) { Plugin.LogError(name + " page, " + message + ": " + e); }
            }
            return !closed && !asleep && Picture.Update(id);
        }

        /// <summary>
        /// While a video plays there have to be new pictures. If none come from Windows, the browser is asked for them
        /// one by one, which takes a lot more of the processor. But a sound has nothing to show either, nor has a video
        /// that waits for its site. So the page has to draw something first, and only if that doesn't arrive it is Windows.
        /// </summary>
        public void ExpectPictures()
        {
            long now = Native.Motd_Arrived(id);
            if (now != arrived || asleep || !Application.isFocused)
            {
                arrived = now;
                arrivedAt = Time.unscaledTime;
                isAsked = false;
            }
            else if (!isAsked)
            {
                if (Time.unscaledTime - arrivedAt < StillSeconds) return;
                isAsked = true;
                Run("__motd.draw()");
            }
            else if (Time.unscaledTime - arrivedAt > StillSeconds + AnswerSeconds)
            {
                arrivedAt = float.MaxValue;     // once is enough
                Native.Motd_TakeSlowRoad(id);
            }
        }

        public void Close()
        {
            if (closed) return;
            closed = true;
            Picture.Destroy();
            Native.Motd_Close(id);
        }

        private string Next()
        {
            int length = Native.Motd_Next(id, heard, heard.Length);
            if (length < 0)
            {
                heard = new char[-length];
                length = Native.Motd_Next(id, heard, heard.Length);
            }
            return length > 0 ? new string(heard, 0, length - 1) : null;
        }

        private void Hear(string message)
        {
            int colon = message.IndexOf(':');
            string word = colon < 0 ? message : message.Substring(0, colon), rest = colon < 0 ? "" : message.Substring(colon + 1);
            switch (word)
            {
                case "cursor":
                case "process":
                case "ready":
                    return;
                case "history":
                    CanGoBack = rest.Length > 0 && rest[0] == '1';
                    CanGoForward = rest.Length > 1 && rest[1] == '1';
                    break;
                case "extension":
                    if (rest.StartsWith("0x")) Plugin.LogError("The ad blocker could not be loaded: " + rest);
                    return;
                case "picture":
                    if (rest == "slow") Plugin.Log(name + " page: Windows hands out no pictures here, so they are fetched one by one. That is slower.");
                    return;
                case "lost":
                    Plugin.LogError("The browser has ended, and is started again.");
                    CanGoBack = CanGoForward = false;
                    word = "again";
                    break;
                case "crashed":
                    CanGoBack = CanGoForward = false;
                    if (Time.unscaledTime - crashedAt > CrashSeconds) crashes = 0;
                    crashedAt = Time.unscaledTime;
                    if (++crashes > Crashes)
                    {
                        Plugin.LogError(name + " page keeps crashing and is left alone.");
                        break;
                    }
                    Plugin.LogError(name + " page has crashed, and is loaded again.");
                    word = "again";
                    break;
                case "failed":
                    Plugin.LogError("There is no browser: " + rest);
                    break;
            }
            Said?.Invoke(word, rest);
        }
    }
}

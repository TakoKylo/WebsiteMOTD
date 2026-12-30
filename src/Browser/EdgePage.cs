using System;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>A page in Microsoft's WebView2, which Windows brings along. The plugin behind <see cref="Native"/> runs it.</summary>
    internal sealed class EdgePage : WebPage
    {
        private readonly int id;
        private char[] heard = new char[2048];

        // Windows may stop handing out pictures without a word.
        private const float StillSeconds = 5f, AnswerSeconds = 2f;
        private long arrived = -1;
        private float arrivedAt;
        private bool isAsked;

        public EdgePage(string name, int width, int height, float scale, bool forTheWorld) : base(name, width, height, forTheWorld)
        {
            Browser.Prepare();
            Native.Motd_Safe(ClientConfig.WebViewSafe ? 1 : 0);
            id = Native.Motd_Open(width, height, scale, 0);
            Native.Motd_RunOnEveryPage(id, Browser.Resource("page.js"));
        }

        public override bool HasStage => true;

        public override void Go(string url) => Native.Motd_Go(id, url);
        public override void Run(string script) => Native.Motd_Run(id, script);
        public override void Back() => Native.Motd_History(id, -1);
        public override void Forward() => Native.Motd_History(id, 1);
        public override void Reload() => Native.Motd_History(id, 0);
        public override void Resize(int width, int height, float scale) => Native.Motd_Size(id, width, height, scale);

        protected override void Sleep(bool on)
        {
            arrived = -1;
            Native.Motd_Sleep(id, on ? 1 : 0);
        }

        protected override void Mute(bool on) => Native.Motd_Mute(id, on ? 1 : 0);
        public override void Show(bool visible) => Native.Motd_Show(id, visible ? 1 : 0);

        public override void Mouse(Native.Mouse input) => Native.Motd_Mouse(id, ref input);
        public override void Key(bool down, int key, int modifiers = 0, bool repeat = false, string text = "") => Native.Motd_Key(id, down ? 1 : 0, key, modifiers, repeat ? 1 : 0, text);
        public override void Type(string text) => Native.Motd_Type(id, text);

        public override bool Tick()
        {
            // Not without end: a script can say things faster than they are read.
            for (int i = 0; i < 200 && !IsClosed; i++)
            {
                string message = Next();
                if (message == null) break;
                try { Hear(message); }
                catch (Exception e) { Plugin.LogError(Name + " page, " + message + ": " + e); }
            }
            return !IsClosed && !Asleep && Picture.Update(id);
        }

        /// <summary>
        /// If none come from Windows, the browser is asked for them one by one, which takes a lot more of the processor.
        /// But a sound has nothing to show either, nor has a video that waits for its site. So the page has to draw
        /// something first, and only if that doesn't arrive it is Windows.
        /// </summary>
        public override void ExpectPictures()
        {
            long now = Native.Motd_Arrived(id);
            if (now != arrived || Asleep || !Application.isFocused)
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

        protected override void End() => Native.Motd_Close(id);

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
                    if (rest == "slow") Plugin.Log(Name + " page: Windows hands out no pictures here, so they are fetched one by one. That is slower.");
                    return;
                case "lost":
                    Plugin.LogError("The browser has ended, and is started again.");
                    CanGoBack = CanGoForward = false;
                    word = "again";
                    break;
                case "crashed":
                    SayCrashed(rest);
                    return;
                case "failed":
                    Plugin.LogError("There is no browser: " + rest);
                    break;
            }
            Say(word, rest);
        }
    }
}

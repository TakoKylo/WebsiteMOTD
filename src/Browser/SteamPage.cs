using System;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// A page in the browser that Steam has on every system, for where there is no WebView2. It hands its pictures over
    /// in memory, and tells and allows less: steam.js goes into every page and makes up for that. Nothing gets into the
    /// frames of a page, so what is in them can't be steered, and has its own idea of how loud it is.
    /// </summary>
    internal sealed class SteamPage : WebPage
    {
        private const string Mark = "@motd:";           // as steam.js writes it
        private const string ErrorPage = "http://error/";
        private const float PatienceSeconds = 20f, SilentSeconds = 10f;

        private static readonly string scripts = "if(!window.__motd){" + Browser.Resource("steam.js") + "\n" + Browser.Resource("page.js") + "\n}";
        private CallResult<HTML_BrowserReady_t> made;       // null until there is anybody to ask for a browser
        private HHTMLBrowser browser;
        private bool isThere, hasFailed, isAway;
        private bool isNowhere, isBroken;   // on a page of our own that nobody has to know of, or on Steam's for one that can't be reached
        private float askedAt;              // since when Steam is to make a browser
        private float heardAt;              // when anything came from it last
        private bool isAsked;               // whether it is still there
        private int width, height;
        private float scale;
        private string wanted, address, title;
        private readonly Queue<KeyValuePair<string, string>> heard = new Queue<KeyValuePair<string, string>>();

        public SteamPage(string name, int width, int height, float scale, bool forTheWorld) : base(name, width, height, forTheWorld)
        {
            this.width = width;
            this.height = height;
            this.scale = scale;
            Make();
        }

        public override bool HasStage => false;

        // ---- coming and going ----

        private void Make()
        {
            isThere = false;
            made = null;
            askedAt = Time.unscaledTime;
            Ask();
        }

        private void Ask()
        {
            if (made != null || !SteamBrowser.Start()) return;
            made = CallResult<HTML_BrowserReady_t>.Create(OnMade);
            made.Set(SteamHTMLSurface.CreateBrowser(null, null));
        }

        private void OnMade(HTML_BrowserReady_t it, bool failed)
        {
            if (failed)
            {
                askedAt = float.MinValue;       // no use in waiting
                return;
            }
            if (IsClosed)
            {
                SteamHTMLSurface.RemoveBrowser(it.unBrowserHandle);
                return;
            }
            browser = it.unBrowserHandle;
            isThere = true;
            SteamBrowser.Add(browser, this);
            Settle();
            if (wanted != null) Go(wanted);
        }

        private void Settle()
        {
            Heard();
            SteamHTMLSurface.SetDPIScalingFactor(browser, scale);
            SteamHTMLSurface.SetSize(browser, (uint)width, (uint)height);
            SteamHTMLSurface.SetKeyFocus(browser, true);
            if (isAway) SteamHTMLSurface.SetBackgroundMode(browser, true);
        }

        protected override void End()
        {
            heard.Clear();
            if (!isThere) return;
            isThere = false;
            SteamBrowser.Remove(browser);
            try { SteamHTMLSurface.RemoveBrowser(browser); }
            catch (InvalidOperationException) { }       // the game has let go of Steam already
        }

        // ---- what is asked of it ----

        public override void Go(string url)
        {
            wanted = url;
            if (isThere) SteamHTMLSurface.LoadURL(browser, SteamBrowser.WayTo(url), null);
        }

        public override void Run(string script) { if (isThere) SteamHTMLSurface.ExecuteJavascript(browser, script); }
        public override void Back() { if (isThere) SteamHTMLSurface.GoBack(browser); }
        public override void Forward() { if (isThere) SteamHTMLSurface.GoForward(browser); }

        public override void Reload()
        {
            if (isBroken) Go(wanted);
            else if (isThere) SteamHTMLSurface.Reload(browser);
        }

        public override void Resize(int width, int height, float scale)
        {
            this.width = width;
            this.height = height;
            this.scale = scale;
            if (!isThere) return;
            SteamHTMLSurface.SetDPIScalingFactor(browser, scale);
            SteamHTMLSurface.SetSize(browser, (uint)width, (uint)height);
        }

        protected override void Sleep(bool on)
        {
            Heard();
            // A page that stands still doesn't send the picture again that nobody has looked at. This makes it.
            if (!on && isThere) SteamHTMLSurface.SetSize(browser, (uint)width, (uint)height);
        }

        protected override void Mute(bool on) { }       // there is no such switch, page.js does it alone

        public override void Show(bool visible)
        {
            isAway = !visible;
            if (isThere) SteamHTMLSurface.SetBackgroundMode(browser, isAway);
        }

        // ---- mouse and keyboard ----

        private const float Notch = 90f / 100f;     // what makes a page go as far as asked

        public override void Mouse(Native.Mouse input)
        {
            if (!isThere) return;
            var button = input.Button == 1 ? EHTMLMouseButton.eHTMLMouseButton_Right : input.Button == 2 ? EHTMLMouseButton.eHTMLMouseButton_Middle : EHTMLMouseButton.eHTMLMouseButton_Left;
            switch (input.Kind)
            {
                case Native.Move: SteamHTMLSurface.MouseMove(browser, input.X, input.Y); break;
                case Native.Leave: SteamHTMLSurface.MouseMove(browser, -1, -1); break;
                case Native.Wheel: SteamHTMLSurface.MouseWheel(browser, -Mathf.RoundToInt(input.WheelY * Notch)); break;
                case Native.Up: SteamHTMLSurface.MouseUp(browser, button); break;
                case Native.Down:
                    if (input.Clicks % 2 == 0) SteamHTMLSurface.MouseDoubleClick(browser, button);
                    else SteamHTMLSurface.MouseDown(browser, button);
                    break;
            }
        }

        public override void Key(bool down, int key, int modifiers = 0, bool repeat = false, string text = "")
        {
            if (!isThere) return;
            var held = ((modifiers & Native.Alt) != 0 ? EHTMLKeyModifiers.k_eHTMLKeyModifier_AltDown : 0) | ((modifiers & Native.Ctrl) != 0 ? EHTMLKeyModifiers.k_eHTMLKeyModifier_CtrlDown : 0)
                | ((modifiers & Native.Shift) != 0 ? EHTMLKeyModifiers.k_eHTMLKeyModifier_ShiftDown : 0);
            if (!down) SteamHTMLSurface.KeyUp(browser, (uint)key, held);
            else
            {
                SteamHTMLSurface.KeyDown(browser, (uint)key, held);
                Type(text);
            }
        }

        public override void Type(string text)
        {
            if (!isThere) return;
            foreach (char c in text) SteamHTMLSurface.KeyChar(browser, c, EHTMLKeyModifiers.k_eHTMLKeyModifier_None);
        }

        // ---- what comes from it ----
        // These are called from Steam's callbacks. What the page's owner has to know waits for Tick.

        private void Put(string word, string rest) => heard.Enqueue(new KeyValuePair<string, string>(word, rest));

        private void Heard()
        {
            heardAt = Time.unscaledTime;
            isAsked = false;
        }

        public void HearAddress(string url, bool isNew)
        {
            Heard();
            if (isNew)
            {
                title = null;
                isNowhere = SteamBrowser.IsDoor(url);
                isBroken = url.StartsWith(ErrorPage);
                if (isBroken) Put("broken", "0:0:" + wanted);
            }
            if (isNowhere || isBroken) return;
            if (isNew || url != address) Put(isNew ? "start" : "url", url);
            address = url;
            Run(scripts);
        }

        public void HearFinished(string url)
        {
            Heard();
            // Steam's page for this only has a number on it.
            if (isBroken) Run("document.title='';document.body.style.cssText='all:initial;display:flex;height:100vh;align-items:center;justify-content:center;background:#000;color:#fff;font:24px sans-serif';"
                + "document.body.textContent=\"This page can't be reached.\"");
            else if (!isNowhere && !string.IsNullOrEmpty(url))
            {
                Run(scripts);
                Put("loaded", url);
            }
        }

        public void HearTitle(string now)
        {
            Heard();
            if (now == null || isNowhere || isBroken) return;
            if (now.StartsWith(Mark))
            {
                string message = Uri.UnescapeDataString(now.Substring(Mark.Length));
                if (message == "touch:") Touch();
                else if (message != "here:") Put("js", message);
            }
            else if (now != title)
            {
                title = now;
                Run(scripts);
                Put("title", now);
            }
        }

        public void HearHistory(bool back, bool forward)
        {
            if (back == CanGoBack && forward == CanGoForward) return;
            CanGoBack = back;
            CanGoForward = forward;
            Put("history", "");
        }

        public void HearRestarted(HHTMLBrowser now)
        {
            SteamBrowser.Remove(browser);
            browser = now;
            SteamBrowser.Add(browser, this);
            Settle();
            Put("restarted", "");
        }

        /// <summary>A page may only be heard once somebody has clicked on it. It has put something in front of itself for that.</summary>
        private void Touch()
        {
            SteamHTMLSurface.MouseMove(browser, width / 2, height / 2);
            SteamHTMLSurface.MouseDown(browser, EHTMLMouseButton.eHTMLMouseButton_Left);
            SteamHTMLSurface.MouseUp(browser, EHTMLMouseButton.eHTMLMouseButton_Left);
            SteamHTMLSurface.MouseMove(browser, -1, -1);
        }

        public void Paint(IntPtr pixels, int wide, int tall)
        {
            Heard();
            if (!Asleep && !IsClosed) Picture.Take(pixels, wide, tall);
        }

        public override bool Tick()
        {
            SteamBrowser.Listen();
            if (!hasFailed) Ask();
            if (!isThere && !hasFailed && Time.unscaledTime - askedAt > PatienceSeconds)
            {
                hasFailed = true;
                Plugin.LogError("Steam has no browser for the game.");
                Put("failed", "");
            }
            for (int i = 0; i < 200 && heard.Count > 0 && !IsClosed; i++)
            {
                var message = heard.Dequeue();
                try
                {
                    if (message.Key == "restarted") SayCrashed("");
                    else Say(message.Key, message.Value);
                }
                catch (Exception e) { Plugin.LogError(Name + " page, " + message.Key + ":" + message.Value + ": " + e); }
            }
            return !IsClosed && !Asleep && Picture.Update();
        }

        /// <summary>Steam's browser doesn't always say so when it is no longer there. Then no pictures come, and no answers either.</summary>
        public override void ExpectPictures()
        {
            if (Asleep || !isThere || Time.unscaledTime - heardAt < SilentSeconds) return;
            if (!isAsked)
            {
                Heard();
                isAsked = true;
                Run("window.Unity&&Unity.call('here:')");
                return;
            }
            Plugin.LogError(Name + " page doesn't answer, and is made anew.");
            SteamBrowser.Remove(browser);
            SteamHTMLSurface.RemoveBrowser(browser);
            wanted = null;          // its owner will say where to go
            Make();
            SayCrashed("");
        }
    }
}

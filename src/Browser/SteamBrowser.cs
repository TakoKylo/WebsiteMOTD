using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Steamworks;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// What all pages in Steam's browser have in common (ISteamHTMLSurface). It is the browser of the Steam overlay,
    /// runs on Windows, Linux and macOS alike, and can hand its picture to a game. Here it is started, and what it has
    /// to say goes to the page it is about.
    /// </summary>
    internal static class SteamBrowser
    {
        private static readonly Dictionary<uint, SteamPage> pages = new Dictionary<uint, SteamPage>();
        private static readonly List<IDisposable> callbacks = new List<IDisposable>();
        private static bool loaded, tried, runs;
        private static float nextTryAt, wait;
        private static int heardIn = -1;

        /// <summary>Starts it, the first time. False if there can be no page in the game: see <see cref="WebViewGate"/>.</summary>
        public static bool Load()
        {
            if (loaded) return true;
            if (tried) return false;
            tried = true;
            if (!WebViewGate.Allowed)
            {
                Plugin.Log("The in-game browser stays off: " + WebViewGate.DisabledReason + ".");
                return false;
            }
            // If the game doesn't survive what comes now, the next start goes without.
            WebViewGate.MarkNativeInitStarting();
            nextTryAt = 0f;
            wait = 1f;
            try { Start(); }
            catch (Exception e)     // the game hasn't found Steam
            {
                Plugin.LogError("Steam's browser isn't there: " + e.Message);
                return false;
            }
            Subscribe();
            return loaded = true;
        }

        /// <summary>
        /// Whether it runs by now. Steam says no at times, and yes a second later. A no takes it half a second in
        /// which the game stands still, so it isn't asked too often.
        /// </summary>
        public static bool Start()
        {
            if (runs || Time.unscaledTime < nextTryAt) return runs;
            runs = SteamHTMLSurface.Init();
            nextTryAt = Time.unscaledTime + wait;
            wait = Mathf.Min(wait * 2f, 60f);
            Plugin.Log(runs ? "Using Steam's browser." : "Steam's browser isn't ready yet.");
            return runs;
        }

        /// <summary>After the player has switched the browser on again.</summary>
        public static void Retry() { if (!loaded) tried = false; }

        /// <summary>At the end of the game, and of the mod.</summary>
        public static void Stop()
        {
            if (!loaded) return;
            loaded = tried = false;
            foreach (var callback in callbacks) callback.Dispose();
            callbacks.Clear();
            pages.Clear();
            try { if (runs) SteamHTMLSurface.Shutdown(); }
            catch (Exception) { }       // the game has let go of Steam already
            runs = false;
            door?.Stop();
            door = null;
        }

        public static void Add(HHTMLBrowser browser, SteamPage page) => pages[browser.m_HHTMLBrowser] = page;
        public static void Remove(HHTMLBrowser browser) => pages.Remove(browser.m_HHTMLBrowser);

        /// <summary>
        /// Once a frame: asks Steam for news. The game does that as well, but only 30 times a second, and a video has
        /// more pictures than that.
        /// </summary>
        public static void Listen()
        {
            if (!loaded || heardIn == Time.frameCount) return;
            heardIn = Time.frameCount;
            try { SteamAPI.RunCallbacks(); }
            catch (InvalidOperationException) { }   // the game is about to end
        }

        private static void On<T>(Action<T> hear) => callbacks.Add(Callback<T>.Create(it => hear(it)));

        private static void With(HHTMLBrowser browser, Action<SteamPage> then)
        {
            if (pages.TryGetValue(browser.m_HHTMLBrowser, out var page)) then(page);
        }

        private static void Subscribe()
        {
            On<HTML_NeedsPaint_t>(it => { if (pages.TryGetValue(it.unBrowserHandle.m_HHTMLBrowser, out var page)) page.Paint(it.pBGRA, (int)it.unWide, (int)it.unTall); });
            On<HTML_URLChanged_t>(it => With(it.unBrowserHandle, page => page.HearAddress(it.pchURL, it.bNewNavigation)));
            On<HTML_FinishedRequest_t>(it => With(it.unBrowserHandle, page => page.HearFinished(it.pchURL)));
            On<HTML_ChangedTitle_t>(it => With(it.unBrowserHandle, page => page.HearTitle(it.pchTitle)));
            On<HTML_CanGoBackAndForward_t>(it => With(it.unBrowserHandle, page => page.HearHistory(it.bCanGoBack, it.bCanGoForward)));
            On<HTML_OpenLinkInNewTab_t>(it => With(it.unBrowserHandle, page => page.Go(it.pchURL)));
            On<HTML_BrowserRestarted_t>(it => With(it.unOldBrowserHandle, page => page.HearRestarted(it.unBrowserHandle)));
            On<HTML_NewWindow_t>(it => With(it.unBrowserHandle, page =>
            {
                SteamHTMLSurface.RemoveBrowser(it.unNewWindow_BrowserHandle_IGNORE);
                page.Go(it.pchURL);
            }));
            // These have to be answered, or the page waits for ever.
            On<HTML_StartRequest_t>(it => With(it.unBrowserHandle, _ => SteamHTMLSurface.AllowStartRequest(it.unBrowserHandle, true)));
            On<HTML_JSAlert_t>(it => With(it.unBrowserHandle, _ => SteamHTMLSurface.JSDialogResponse(it.unBrowserHandle, true)));
            On<HTML_JSConfirm_t>(it => With(it.unBrowserHandle, _ => SteamHTMLSurface.JSDialogResponse(it.unBrowserHandle, true)));     // "Leave this page?": see steam.js
            On<HTML_FileOpenDialog_t>(it => With(it.unBrowserHandle, _ => SteamHTMLSurface.FileLoadDialogResponse(it.unBrowserHandle, IntPtr.Zero)));
        }

        // ---- the door ----
        // YouTube's player only plays when it knows which page has sent somebody to it, and a page that the game asks
        // for comes from none. So it goes through a page of ours, which only this computer can reach. While there is
        // nothing to show it is also a page that is black, and not white like an empty one.

        private const string Player = "https://www.youtube.com/embed/";
        private static readonly byte[] Answer = Encoding.UTF8.GetBytes(Http("text/html; charset=utf-8",
            "<!doctype html><meta charset=\"utf-8\"><title>MOTD</title><meta name=\"referrer\" content=\"origin\"><style>html{background:#000}</style><script>"
            + "(onhashchange=()=>{const to=decodeURIComponent(location.hash.slice(1));if(to.startsWith('" + Player + "'))location.replace(to)})()</script>"));

        private static TcpListener door;
        private static string address;

        /// <summary>The way to a page: through the door, if it is one that asks for that.</summary>
        public static string WayTo(string url)
        {
            bool isEmpty = url == "about:blank";
            if (!isEmpty && !url.StartsWith(Player) || !Open()) return url;
            return address + (isEmpty ? "" : "#" + Uri.EscapeDataString(url));
        }

        public static bool IsDoor(string url) => url == "about:blank" || address != null && url.StartsWith(address);

        private static bool Open()
        {
            if (door != null) return true;
            try
            {
                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                door = listener;
                address = "http://localhost:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/";
                new Thread(() => Welcome(listener)) { IsBackground = true, Name = "MOTD door" }.Start();
                return true;
            }
            catch (Exception e)
            {
                Plugin.LogError("No page of our own: " + e.Message);
                return false;
            }
        }

        private static void Welcome(TcpListener listener)
        {
            while (true)
            {
                TcpClient visitor;
                try { visitor = listener.AcceptTcpClient(); }
                catch (Exception) { return; }       // closed
                // A browser also opens connections that it only might need, and is silent on them.
                ThreadPool.QueueUserWorkItem(_ => Serve(visitor));
            }
        }

        private static void Serve(TcpClient visitor)
        {
            try
            {
                using (visitor)
                using (var stream = visitor.GetStream())
                {
                    visitor.ReceiveTimeout = visitor.SendTimeout = 5000;
                    var question = new StringBuilder();
                    var buffer = new byte[2048];
                    while (question.Length < 32768 && question.ToString().IndexOf("\r\n\r\n", StringComparison.Ordinal) < 0)
                    {
                        int read = stream.Read(buffer, 0, buffer.Length);
                        if (read <= 0) return;
                        question.Append(Encoding.ASCII.GetString(buffer, 0, read));
                    }
                    stream.Write(Answer, 0, Answer.Length);
                }
            }
            catch (IOException) { }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
        }

        private static string Http(string type, string body) => "HTTP/1.1 200 OK\r\nContent-Type: " + type + "\r\nContent-Length: " + Encoding.UTF8.GetByteCount(body)
            + "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n" + body;
    }
}

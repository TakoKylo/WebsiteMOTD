using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace WebsiteMOTD
{
    /// <summary>
    /// What all pages have in common: Microsoft's WebView2, which Windows brings along. Here it gets loaded and told
    /// where to keep its things. The browser itself starts with the first page. For those who use Steam's browser
    /// instead, <see cref="SteamBrowser"/> has the same.
    /// </summary>
    internal static class Browser
    {
        /// <summary>
        /// A page of our own, stage.html, with the sites' players for embedding in it. The address doesn't exist, the
        /// plugin answers for it. It has to look like one that does: the players want to know who shows them.
        /// </summary>
        public const string Stage = "https://motd.puck.internal/stage";
        private const string StageHeaders = "Cache-Control: no-store\r\nReferrer-Policy: strict-origin-when-cross-origin";

        // Nobody clicks on a screen in the world before its video starts. And the keyboard's keys for music are for the
        // player's own: without this they'd go to whatever has begun to play last, which is the next video of the queue.
        private const string Arguments = "--autoplay-policy=no-user-gesture-required --disable-features=HardwareMediaKeyHandling";

        private static bool loaded, tried, prepared;

        /// <summary>
        /// Only Windows has WebView2. On Linux and macOS the first call into the plugin would throw, so everything
        /// asks here first. Wine, which is also what Proton is, passes for Windows but has neither WebView2 nor what
        /// its pictures come through.
        /// </summary>
        public static bool IsSupportedPlatform => supported ??= Application.platform == RuntimePlatform.WindowsPlayer && !IsWine();
        private static bool? supported;

        private static bool IsWine()
        {
            try { return Native.GetProcAddress(Native.GetModuleHandleW("ntdll.dll"), "wine_get_version") != IntPtr.Zero; }
            catch (Exception) { return false; }
        }

        /// <summary>Loads the plugin, the first time. False if there can be no page in the game: see <see cref="WebViewGate"/>.</summary>
        public static bool Load()
        {
            if (WebViewGate.UsesSteam) return SteamBrowser.Load();
            if (loaded) return true;
            if (tried) return false;
            tried = true;
            if (!WebViewGate.Allowed)
            {
                Plugin.Log("The in-game browser stays off: " + WebViewGate.DisabledReason + ".");
                return false;
            }
            string path = PuckCompat.ResolveModPath("native", "x64", Native.File);
            if (!File.Exists(path))
            {
                Plugin.LogError("The in-game browser is missing: " + path);
                return false;
            }
            // If the game doesn't survive what comes now, the next start goes without.
            WebViewGate.MarkNativeInitStarting();
            try
            {
                // Once it is loaded, the calls in Native find it by its name.
                if (Native.LoadLibraryW(path) == IntPtr.Zero)
                {
                    Plugin.LogError("The in-game browser could not be loaded (error " + Marshal.GetLastWin32Error() + "): " + path);
                    return false;
                }
                int version = Native.Motd_Version();
                if (version != Native.Version)
                {
                    Plugin.LogError(Native.File + " is version " + version + ", and this mod needs " + Native.Version + ": " + path);
                    return false;
                }
            }
            catch (Exception e)
            {
                Plugin.LogError("The in-game browser could not be loaded: " + e.Message);
                return false;
            }
            return loaded = true;
        }

        /// <summary>After the player has switched the browser on again.</summary>
        public static void Retry()
        {
            if (!loaded) tried = false;
            SteamBrowser.Retry();
        }

        /// <summary>Before the first page.</summary>
        public static void Prepare()
        {
            if (prepared) return;
            prepared = true;
            byte[] stage = Encoding.UTF8.GetBytes(Resource("stage.html"));
            Native.Motd_Serve(Stage, "text/html; charset=utf-8", StageHeaders, stage, stage.Length);
            // From any texture the plugin gets to the game's graphics device. Other kinds than Direct3D 11 can't share
            // pictures with the browser, so there they take the long way round.
            var texture = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 ? Texture2D.whiteTexture.GetNativeTexturePtr() : IntPtr.Zero;
            Native.Motd_Setup(Profile(), Arguments, AdBlocker(), texture, QualitySettings.activeColorSpace == ColorSpace.Linear ? 1 : 0);
        }

        /// <summary>
        /// At the end of the game, and of the mod. The browser saves what it has to before it ends, which takes a
        /// moment.
        /// </summary>
        public static void Stop()
        {
            SteamBrowser.Stop();
            if (!prepared) return;
            prepared = false;
            if (Native.Motd_Stop(1500) == 0) Plugin.Log("The browser takes its time to end.");
        }

        /// <summary>One of the files next to this one. They are inside the DLL.</summary>
        public static string Resource(string name)
        {
            using (var stream = typeof(Browser).Assembly.GetManifestResourceStream(name))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        /// <summary>The unpacked ad blocker that ships with the mod: the first folder in extensions\ with a manifest.</summary>
        private static string AdBlocker()
        {
            try
            {
                string folder = PuckCompat.ResolveModPath("native", "x64", "extensions");
                if (Directory.Exists(folder))
                    foreach (string extension in Directory.GetDirectories(folder))
                        if (File.Exists(Path.Combine(extension, "manifest.json"))) return extension;
            }
            catch (Exception e) { Plugin.LogError("No ad blocker: " + e.Message); }
            return "";
        }

        // ---- the profile ----

        /// <summary>Where the browser keeps cookies, logins and its cache.</summary>
        private static string Profile()
        {
            // Whoever starts the game with this set, as a test does, wants a profile of its own. WebView2 goes by it too.
            string given = Environment.GetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER");
            if (!string.IsNullOrEmpty(given)) return given;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string profile = Path.Combine(local, "WebsiteMOTD", "Browser");
            try { if (!Directory.Exists(profile)) TakeOver(Path.Combine(local, "UnityWebView2"), profile); }
            catch (Exception e) { Plugin.Log("Logins from before could not be taken over: " + e.Message); }
            return profile;
        }

        /// <summary>
        /// Until version 1.2 the mod used a folder that every game with the same browser plugin shares. Whoever was
        /// logged in somewhere stays that way. The rest of the old folder is cache.
        /// </summary>
        private static void TakeOver(string old, string profile)
        {
            var from = new DirectoryInfo(Path.Combine(old, "EBWebView"));
            string to = Path.Combine(profile, "EBWebView");
            var key = new FileInfo(Path.Combine(from.FullName, "Local State"));     // what the cookies are locked with
            if (!key.Exists) return;
            Copy(key, Path.Combine(to, "Local State"));
            var cookies = new DirectoryInfo(Path.Combine(from.FullName, "Default", "Network"));
            if (cookies.Exists) foreach (var file in cookies.GetFiles("Cookies*")) Copy(file, Path.Combine(to, "Default", "Network", file.Name));
            var storage = new DirectoryInfo(Path.Combine(from.FullName, "Default", "Local Storage", "leveldb"));
            if (storage.Exists) foreach (var file in storage.GetFiles()) if (file.Name != "LOCK") Copy(file, Path.Combine(to, "Default", "Local Storage", "leveldb", file.Name));
            Plugin.Log("Took the browser's logins over from " + from.FullName);
        }

        private static void Copy(FileInfo from, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            // Another program may be using it at this moment
            using (var read = new FileStream(from.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var write = File.Create(to))
                read.CopyTo(write);
        }

        // ---- talking to a page ----

        /// <summary>A text as JavaScript writes it, quotes included.</summary>
        public static string Quote(string text)
        {
            var quoted = new StringBuilder("\"");
            foreach (char c in text ?? "")
            {
                if (c == '"' || c == '\\') quoted.Append('\\').Append(c);
                else if (c < ' ' || c == '<' || c == '\u2028' || c == '\u2029' || c == '\u007f') quoted.Append("\\u").Append(((int)c).ToString("x4"));
                else quoted.Append(c);
            }
            return quoted.Append('"').ToString();
        }
    }
}

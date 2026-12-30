using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Steamworks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;
using Theme = WebsiteMOTD.PanelTheme;

namespace WebsiteMOTD
{
    /// <summary>
    /// Full-screen MOTD overlay with embedded web content rendering.
    /// Links navigate within the overlay. Editable URL bar. Back button for history.
    /// Auto-opens Steam browser for JS-heavy sites.
    /// </summary>
    public static class MOTDUI
    {
        private static VisualElement _overlay;
        private static VisualElement _browserHost;   // container the WebView element lives in
        private static TextField _urlField;
        private static Button _backBtn;
        private static Button _fwdBtn;
        private static bool _isVisible;
        private static string _url;
        private static string _homeUrl;
        private static bool _hasPage = true;         // false in the queue's window without a browser

        // ── WebView (sole rendering engine) ──
        private static MOTDWebView _webView;

        // ── Queue panel ──
        private static Button _queueTab;                   // thin clickable tab (always visible)
        private static Label _queueTabLabel;               // the letters down the tab
        private static VisualElement _queueContent;        // what the tab opens and closes
        private static VisualElement _queueNowPlayingBox;
        private static VisualElement _queueListBox;
        private static VisualElement _queueBrowseRow;
        private static TextField _queueUrlField;
        private static Label _queueErrorLabel;
        private static IVisualElementScheduledItem _queueErrorHide;
        private static bool _queueEventSubscribed;
        // Default expanded so the vote-skip / now-playing controls are visible the
        // first time the overlay opens. Persists across Show/Hide once the user
        // collapses it, but a fresh session starts with the panel open.
        private static bool _queueExpanded = true;

        // ── Audio / screen controls (client-side only) ──
        private static float _globalVolume = 0.5f;
        private static bool _isMuted;
        private static bool _screensDisabled;
        private static bool _cinemaScreensEnabled = true;
        // Persistent opt-out: set by "Deny & opt out" on the join dialog, cleared by
        // opening a site. While true the client gets no auto-overlay on join and no
        // in-world screens/theatre/queue content. Mirrors ClientConfig.OptedOut.
        private static bool _optedOut;

        /// <summary>
        /// A setting has moved, from whichever of the places that show it: the title bar,
        /// the settings page or the corner bar. Each control on screen draws itself again.
        /// </summary>
        private static event Action SettingsMoved;

        // ── Settings panel & minimize ──
        private static VisualElement _settingsPanel;
        private static Button _settingsBtn;
        private static bool _settingsOpen;
        private static float _zoomLevel = 1.0f;
        private static bool _isMinimized;
        private static VisualElement _miniBar;
        private static float _screenResolutionScale = 1.0f;

        // ── Settings persistence (delegated to ClientConfig) ──
        private static bool _settingsLoaded;

        // ── Site confirmation ──
        private static HashSet<string> _trustedDomains;
        private static VisualElement _confirmOverlay; // the confirmation dialog

        // The last URL we wrote into the URL field (any path). Used to detect whether
        // the user has been editing — if _urlField.value still equals this, they
        // haven't touched it and it's safe to overwrite with new navigation events.
        // (Focus-controller checks were unreliable: UI Toolkit panel focus can stick
        // to the URL field's inner text-input even after the user clicked back into
        // the WebView, which caused legitimate updates to be silently swallowed.)
        private static string _lastUrlFieldValue;

        // Action maps disabled by BlockGameplayInput. Restored by UnblockGameplayInput
        // so the game's input setup goes back to whatever it was before we touched it.
        // null when we're not currently blocking (overlay closed).
        private static List<InputActionMap> _disabledActionMaps;

        // ── ESC-to-close poller ──
        // UI Toolkit KeyDownEvents only fire when an inner element has focus, and the
        // WebView consumes its own key input. A small polling MonoBehaviour catches ESC
        // regardless of focus state.
        private static MOTDEscPoller _escPoller;

        // The frame in which ESC closed one of our layers. Closing gives the game its
        // actions back while the key is still down, and each of them looks at its key when
        // it is switched on, so the game gets the same press a frame later.
        private static int _escClosedFrame = -100;

        // ── Ctrl+F2 toggle poller ──
        // Lives for the whole plugin lifetime so the hotkey works even before the
        // overlay has ever been opened. Distinct from _escPoller (which only exists
        // while the overlay IS open) because that one would never get a chance to
        // see the OPEN keypress.
        private static MOTDHotkeyPoller _hotkeyPoller;

        public static bool IsVisible => _isVisible;

        /// <summary>
        /// True whenever a MOTD layer is taking the player's input — the main overlay OR
        /// just the confirm dialog. Used by the input-gating patches so chat / scoreboard /
        /// pause stay blocked during the confirm dialog too (otherwise ESC there
        /// dismisses the dialog AND opens the pause menu underneath).
        ///
        /// A minimised overlay doesn't count: the page plays on, and the player has the
        /// game back.
        /// </summary>
        public static bool IsAnyOverlayVisible => (_isVisible && !_isMinimized) || _confirmOverlay != null;

        /// <summary>
        /// True while ESC is not for the game: a layer is open, or this very press has just
        /// closed one.
        /// </summary>
        internal static bool OwnsEscape => IsAnyOverlayVisible || Time.frameCount - _escClosedFrame <= 1;

        // ─── Public API ─────────────────────────────────────────────

        public static void Show(string url)
        {
            if (Plugin.IsHeadless()) return;

            url = (url ?? "").Trim();
            if (string.IsNullOrEmpty(url))
            {
                Plugin.LogError("MOTDUI.Show called with empty URL — ignoring.");
                return;
            }
            if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                url = "https://" + url;

            string domain = GetDomain(url);
            LoadTrustedDomains();

            // If this domain is already trusted, go straight to the browser
            if (_trustedDomains.Contains(domain))
            {
                ShowConfirmed(url);
                return;
            }

            // Otherwise, show a confirmation dialog first
            ShowConfirmDialog(url, domain);
        }

        /// <summary>
        /// Actually show the MOTD overlay after the user has approved (or the domain was trusted).
        /// On platforms where the native WebView isn't available (Linux/macOS), pop the
        /// page in the Steam overlay browser instead — there's no inline renderer, and
        /// Steam's overlay works on every platform the game runs on.
        /// </summary>
        private static void ShowConfirmed(string url)
        {
            // Choosing to view a site clears any prior opt-out, so the in-world
            // screens/theatre come back. Covers both the trusted-domain fast path and
            // the dialog's "Open" button, since both land here.
            SetOptedOut(false);

            // Steam-overlay fallback covers BOTH unsupported platforms (Linux/macOS)
            // AND a gate-disabled WebView on Windows (crash safe-mode, missing
            // WebView2 runtime, or the user turned it off). In every case there's no
            // inline renderer, so hand the page to the Steam overlay.
            if (!WebViewGate.Allowed)
            {
                Plugin.Log("Opening MOTD in Steam overlay (" + WebViewGate.DisabledReason + "): " + url);
                // Tell the player why the in-game browser didn't open + how to fix it
                // (nothing actionable on unsupported platforms, so it says nothing there).
                WebViewGate.NotifyDisabledOnce();
                TryOpenSteamBrowser(url);
                // Nothing is shown in-game, so give back what the confirm dialog took: its
                // Open button gets here with the ESC poller running and the player's
                // controls still blocked, and nothing after this would release them.
                ReleaseInput();
                return;
            }

            if (!OpenWindow(url)) return;

            if (InitWebViewIfNeeded())
            {
                NavigateTo(url);
                RefreshQueuePanel();    // which has a button for the browser
            }
            else
            {
                // The browser's DLL is missing on a platform that should support it (broken
                // install). Show a notice in the browser area and hand the page to the
                // Steam / system browser. The overlay still opens so the queue panel and
                // controls remain usable.
                ShowNoBrowser();
                TryOpenSteamBrowser(url);
            }
        }

        /// <summary>
        /// Brings up the queue. It is in the browser's window. Those who have no browser in the
        /// game get that window without one: they can queue, vote, and watch along elsewhere.
        /// </summary>
        public static void ShowQueue()
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (Plugin.IsHeadless() || WebViewGate.Allowed || !Plugin.IsQueueEnabled || nm == null || !nm.IsConnectedClient)
            {
                Show(Plugin.MOTD_URL);
                return;
            }
            _queueExpanded = true;      // it is all there is in this window
            if (OpenWindow(Plugin.MOTD_URL ?? "", withPage: false)) ShowNoBrowser();
        }

        /// <summary>The window with its bars and the queue. What goes in its middle is up to the caller.</summary>
        /// <param name="withPage">Whether it is there to show the server's page, which has its rules.</param>
        private static bool OpenWindow(string url, bool withPage = true)
        {
            var root = PuckCompat.RootVisualElement;
            if (root == null)
            {
                Plugin.LogError("MOTDUI: RootVisualElement is null, cannot show.");
                ReleaseInput();
                return false;
            }

            _url = url;
            _homeUrl = url;
            _hasPage = withPage;

            DestroyMiniBar();
            _isMinimized = false;
            _settingsOpen = false;
            _overlay?.RemoveFromHierarchy();
            _confirmOverlay?.RemoveFromHierarchy();
            _confirmOverlay = null;

            // It belongs to the window that has just been closed.
            if (_webView != null) CleanupWebView();

            LoadSettings();
            if (_screensDisabled)
                MOTDWorldScreen.SetScreensVisible(false);

            Build();
            root.Add(_overlay);

            _isVisible = true;
            TakeInput();

            Plugin.Log("MOTD overlay shown" + (withPage ? " for URL: " + url : " without a browser (" + WebViewGate.DisabledReason + ")."));
            return true;
        }

        /// <summary>
        /// Fill the browser area with a notice that there is no browser. The page itself is
        /// opened in the Steam/system browser by the caller, if there is one to open.
        /// </summary>
        private static void ShowNoBrowser()
        {
            if (_browserHost == null) return;
            _browserHost.Clear();

            var box = new VisualElement();
            box.style.flexGrow = 1f;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.style.paddingLeft = 40f;
            box.style.paddingRight = 40f;
            _browserHost.Add(box);

            Label heading = Theme.MakeTitle("No browser in the game");
            heading.style.unityTextAlign = TextAnchor.MiddleCenter;
            heading.style.marginBottom = Theme.GAP;
            box.Add(heading);

            string why = WebViewGate.WhyDisabled;
            Label sub = Theme.MakeText(why == null
                ? "The in-game browser could not be started. The buttons below open the page in another one."
                : why + "\n\nYou can still queue videos and vote, and watch them in the Steam browser.", Theme.TextPrimary);
            sub.style.unityTextAlign = TextAnchor.MiddleCenter;
            box.Add(sub);
            if (!WebViewGate.CouldUseSteam) return;

            Label steam = Theme.MakeText(Browser.IsSupportedPlatform
                ? "Steam's own browser can also show pages and videos in here. It is new in this mod, and none of it runs inside the game."
                : "Steam's own browser can also show pages and videos in here, on any system. That is new, and has only been tried on Windows so far.", Theme.TextPrimary);
            steam.style.unityTextAlign = TextAnchor.MiddleCenter;
            steam.style.marginTop = Theme.PAD;
            steam.style.marginBottom = Theme.GAP;
            box.Add(steam);
            box.Add(Theme.MakeFooterButton("Try it", () =>
            {
                WebViewGate.SwitchOn(steam: true);
                ShowQueue();
            }, primary: true));
        }

        public static void Hide()
        {
            // Nothing on screen, nothing to put away. Callers ask for this on every
            // disconnect, and going on would touch the input state of whatever else is up.
            if (!_isVisible && _overlay == null && _confirmOverlay == null && _miniBar == null) return;

            DestroyMiniBar();
            if (_confirmOverlay != null)
            {
                _confirmOverlay.RemoveFromHierarchy();
                _confirmOverlay = null;
            }
            if (_overlay != null)
            {
                _overlay.RemoveFromHierarchy();
                _overlay = null;
                _browserHost = null;
                _urlField = null;
                _lastUrlFieldValue = null;
                _backBtn = null;
                _fwdBtn = null;
                _queueTab = null;
                _queueTabLabel = null;
                _queueContent = null;
                _queueNowPlayingBox = null;
                _queueListBox = null;
                _queueBrowseRow = null;
                _queueUrlField = null;
                _queueErrorLabel = null;
                _queueErrorHide = null;
                _settingsBtn = null;
                _settingsPanel = null;
                _settingsOpen = false;
                _isMinimized = false;
                _isVisible = false;
                CleanupWebView();
            }

            if (_queueEventSubscribed)
            {
                Plugin.OnQueueChanged -= RefreshQueuePanel;
                _queueEventSubscribed = false;
            }

            // The cursor is left to the game: it hides it again for play, and keeps it
            // when a menu is open.
            ReleaseInput();
        }

        /// <summary>
        /// Everything a MOTD layer needs from the player's input once it is up: the mouse,
        /// ESC, and the game kept from reacting to either of them or the keyboard.
        /// </summary>
        private static void TakeInput()
        {
            UnityEngine.Cursor.visible = true;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            EnsureEscPoller();
            BlockGameplayInput();
            DismissOpenChatInput();
        }

        /// <summary>
        /// Give the player's input back after a layer has gone, unless another one is still
        /// up. With the browser open under a dialog the block belongs to the browser, and
        /// with a minimised one the player is meant to be playing.
        /// </summary>
        private static void ReleaseInput()
        {
            if (IsAnyOverlayVisible) return;
            DestroyEscPoller();
            UnblockGameplayInput();
        }

        /// <summary>
        /// If the game's chat input was already in-progress when the overlay opens,
        /// dismiss it. Without this, the chat field keeps focus underneath the overlay
        /// and every keystroke the user types in the URL bar also goes into chat.
        /// </summary>
        private static void DismissOpenChatInput()
        {
            try
            {
                PuckCompat.StopChatInput();
            }
            catch (Exception ex)
            {
                Plugin.LogError("DismissOpenChatInput failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Block all gameplay/mod input while the overlay is open. Does three things:
        ///   1. Tells the game that the mouse is needed and its input is blocked, so
        ///      PlayerInput and the per-action handlers (Jump/Dash/BladeAngle)
        ///      short-circuit. The game works both out again every frame:
        ///      <see cref="OverlayDimView"/> and a Harmony patch on
        ///      <c>UIManager.RefreshUIState</c> keep them set while we're open.
        ///   2. Disables every <see cref="InputActionMap"/> on every loaded
        ///      <see cref="InputActionAsset"/> — except the one feeding the UI
        ///      Toolkit input module. This is the only way to reliably block keys
        ///      bound by other mods (custom UIs, debug commands, hotkey toggles)
        ///      that don't go through the stock handlers we've patched.
        ///   3. The WebView itself reads input through <c>Keyboard.current</c>
        ///      (device-level), not through actions, so its own typing/keystroke
        ///      forwarding keeps working with all maps disabled.
        /// </summary>
        private static void BlockGameplayInput()
        {
            try
            {
                PuckCompat.BlockGameInput();
            }
            catch (Exception ex)
            {
                Plugin.LogError("BlockGameplayInput failed: " + ex.Message);
            }

            DisableForeignActionMaps();
        }

        /// <summary>
        /// Disable every currently-enabled InputActionMap so game and mod actions
        /// stop firing. The map(s) backing the UI Toolkit input module are kept
        /// alive so the overlay's own clicks/keys still work. Idempotent — calling
        /// while already blocking is a no-op.
        /// </summary>
        private static void DisableForeignActionMaps()
        {
            if (_disabledActionMaps != null) return; // already blocking

            try
            {
                InputActionAsset uiAsset = GetUIInputAsset();
                var disabled = new List<InputActionMap>();

                // FindObjectsOfTypeAll catches assets that aren't in the active scene
                // (e.g. the global InputSystem.actions asset) which FindObjectsByType
                // misses.
                foreach (var asset in Resources.FindObjectsOfTypeAll<InputActionAsset>())
                {
                    if (asset == null) continue;
                    foreach (var map in asset.actionMaps)
                    {
                        if (map == null || !map.enabled) continue;
                        // Keep UI maps alive — that's what feeds the overlay's mouse
                        // clicks and keyboard navigation. Detection by either (a) being
                        // the asset the UI input module references, or (b) containing
                        // canonical UI actions in case some game consolidated them
                        // into a non-default asset.
                        if (asset == uiAsset || IsUIActionMap(map)) continue;

                        try
                        {
                            map.Disable();
                            disabled.Add(map);
                        }
                        catch (Exception ex)
                        {
                            Plugin.LogError("Disable map '" + map.name + "' failed: " + ex.Message);
                        }
                    }
                }
                _disabledActionMaps = disabled;
            }
            catch (Exception ex)
            {
                Plugin.LogError("DisableForeignActionMaps failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Catch action maps that got enabled AFTER our initial block sweep — e.g.
        /// a mod that lazily registers an action map the first time the user uses
        /// its feature. Called periodically from <see cref="MOTDHotkeyPoller"/>
        /// while the overlay is up. Maps we already disabled are skipped via
        /// reference equality, so we don't disable the same one twice or replace
        /// existing entries.
        /// </summary>
        internal static void ReDisableForeignActionMaps()
        {
            if (_disabledActionMaps == null) return; // not currently blocking
            try
            {
                InputActionAsset uiAsset = GetUIInputAsset();
                foreach (var asset in Resources.FindObjectsOfTypeAll<InputActionAsset>())
                {
                    if (asset == null || asset == uiAsset) continue;
                    foreach (var map in asset.actionMaps)
                    {
                        if (map == null || !map.enabled) continue;
                        if (IsUIActionMap(map)) continue;
                        if (_disabledActionMaps.Contains(map)) continue;

                        try
                        {
                            map.Disable();
                            _disabledActionMaps.Add(map);
                        }
                        catch (Exception ex)
                        {
                            Plugin.LogError("Late-disable map '" + map.name + "' failed: " + ex.Message);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError("ReDisableForeignActionMaps failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Re-enable any maps we disabled in <see cref="DisableForeignActionMaps"/>.
        /// Skips maps that the game/mods have already re-enabled themselves and ones
        /// that have been destroyed since (scene change, mod reload).
        /// </summary>
        private static void RestoreForeignActionMaps()
        {
            if (_disabledActionMaps == null) return;
            foreach (var map in _disabledActionMaps)
            {
                if (map == null) continue;
                try
                {
                    if (!map.enabled) map.Enable();
                }
                catch (Exception ex)
                {
                    Plugin.LogError("Re-enable map '" + map.name + "' failed: " + ex.Message);
                }
            }
            _disabledActionMaps = null;
        }

        /// <summary>
        /// Resolve the InputActionAsset feeding UI Toolkit's input module so we don't
        /// kill the overlay's own input when blocking. Returns null if the asset
        /// can't be found — we fall back to <see cref="IsUIActionMap"/> heuristics.
        /// </summary>
        private static InputActionAsset GetUIInputAsset()
        {
            try
            {
                var es = EventSystem.current;
                if (es != null)
                {
                    var module = es.GetComponent<InputSystemUIInputModule>();
                    if (module != null) return module.actionsAsset;
                }
                // Fallback: scan loaded modules in case EventSystem.current isn't set.
                foreach (var m in Resources.FindObjectsOfTypeAll<InputSystemUIInputModule>())
                {
                    if (m != null && m.actionsAsset != null) return m.actionsAsset;
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError("GetUIInputAsset failed: " + ex.Message);
            }
            return null;
        }

        /// <summary>
        /// Heuristic: a map containing canonical UI actions (Point/Click/Navigate/etc.)
        /// is treated as a UI map and kept enabled. Catches cases where a game/mod
        /// puts UI actions in a non-default asset that GetUIInputAsset doesn't find.
        /// </summary>
        private static bool IsUIActionMap(InputActionMap map)
        {
            foreach (var a in map.actions)
            {
                if (a == null || string.IsNullOrEmpty(a.name)) continue;
                string n = a.name;
                if (n == "Point" || n == "Click" || n == "Navigate"
                    || n == "Submit" || n == "Cancel" || n == "ScrollWheel"
                    || n == "MiddleClick" || n == "RightClick" || n == "TrackedDevicePosition"
                    || n == "TrackedDeviceOrientation")
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Gives the action maps back and has the game work out its input state again, so
        /// that it reflects whatever stock views are still open (pause menu, scoreboard,
        /// etc.). Clearing the flags outright would re-enable movement while the player
        /// still has the pause menu up.
        /// </summary>
        private static void UnblockGameplayInput()
        {
            // Re-enable action maps first so input is ready by the time the mouse-
            // required flag clears. Order matters: if a game system re-evaluates
            // input state on flag-change, it should see the maps already alive.
            RestoreForeignActionMaps();

            try
            {
                PuckCompat.ReleaseGameInput();
            }
            catch (Exception ex)
            {
                Plugin.LogError("UnblockGameplayInput failed: " + ex.Message);
            }
        }

        /// <summary>
        /// ESC handler: closes whichever MOTD layer is open. The confirm dialog
        /// takes priority so users can dismiss it without clobbering an already-open
        /// browser overlay underneath.
        /// </summary>
        internal static void OnEscapePressedFromPoller()
        {
            if (_confirmOverlay != null)
            {
                // The same as Deny: not this page, not now. Opting out has a button of its own.
                Plugin.Log("ESC pressed — dismissing the MOTD confirmation dialog.");
                _escClosedFrame = Time.frameCount;
                CloseConfirmDialog();
                return;
            }
            // Minimised, the player is in the game, and ESC is for its pause menu.
            if (_isVisible && !_isMinimized)
            {
                Plugin.Log("ESC pressed — closing MOTD overlay.");
                _escClosedFrame = Time.frameCount;
                Hide();
            }
        }

        /// <summary>Ctrl+F2: puts away what is on screen, or else brings up the browser.</summary>
        internal static void OnHotkeyPressed()
        {
            if (_confirmOverlay != null) CloseConfirmDialog();
            else if (_isVisible && _isMinimized) ToggleMinimize();
            else if (_isVisible) Hide();
            else ShowQueue();
        }

        /// <summary>Take the confirm dialog off the screen. No setting is touched.</summary>
        private static void CloseConfirmDialog()
        {
            _confirmOverlay?.RemoveFromHierarchy();
            _confirmOverlay = null;
            ReleaseInput();
        }

        private static void EnsureEscPoller()
        {
            if (_escPoller != null) return;
            var go = new GameObject("MOTD_EscPoller");
            go.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(go);
            _escPoller = go.AddComponent<MOTDEscPoller>();
        }

        private static void DestroyEscPoller()
        {
            if (_confirmOverlay != null || _isVisible) return;
            if (_escPoller == null) return;
            UnityEngine.Object.Destroy(_escPoller.gameObject);
            _escPoller = null;
        }

        /// <summary>
        /// Spawn the Ctrl+F2-toggle poller. Called from Plugin setup on non-dedicated
        /// clients. Safe on Linux: the poller only reads the keyboard device and
        /// calls <see cref="ShowQueue"/>, which does without the native WebView
        /// when it isn't available on the platform.
        ///
        /// The view that has the game darken the rink behind the overlay lives on the
        /// same object, so it comes and goes with the plugin too.
        /// </summary>
        public static void EnableHotkeys()
        {
            if (_hotkeyPoller != null) return;
            try
            {
                var go = new GameObject("MOTD_HotkeyPoller");
                go.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(go);
                _hotkeyPoller = go.AddComponent<MOTDHotkeyPoller>();
            }
            catch (Exception ex)
            {
                Plugin.LogError("EnableHotkeys failed: " + ex.Message);
                return;
            }

            try { AddDimView(_hotkeyPoller.gameObject); }
            catch (Exception ex) { Plugin.Log("The overlay darkens the rink by itself: " + ex.Message); }
        }

        // In a method of its own, so that a game update which changes UIView costs us the
        // darkened rink and not the hotkey: a class that no longer fits fails in here.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AddDimView(GameObject host) => host.AddComponent<OverlayDimView>();

        /// <summary>Tear down the Ctrl+F2 poller and the view. Called on plugin disable.</summary>
        public static void DisableHotkeys()
        {
            if (_hotkeyPoller == null) return;
            try { UnityEngine.Object.Destroy(_hotkeyPoller.gameObject); }
            catch (Exception ex) { Plugin.LogError("DisableHotkeys failed: " + ex.Message); }
            _hotkeyPoller = null;
        }

        // ─── Navigation ─────────────────────────────────────────────

        /// <summary>
        /// Navigate the in-overlay browser to a new URL.
        /// Called by the address bar, the Home button and the Browse row.
        /// </summary>
        public static void NavigateTo(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;

            url = url.Trim();
            if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                url = "https://" + url;

            _url = url;
            if (_urlField != null)
            {
                _urlField.value = url;
                _lastUrlFieldValue = url;
            }

            if (_webView != null)
            {
                Plugin.Log("Browser goes to: " + url);
                StopWatching();
                _webView.Go(url);
                return;
            }

            // No native WebView available — fall back to the external browser.
            TryOpenSteamBrowser(url);
        }

        private static void GoBack()
        {
            if (IsWatching) StopWatching();
            else _webView?.Back();
        }

        private static void GoForward() => _webView?.Forward();

        /// <summary>
        /// Update the URL bar from a WebView event, but skip if the user has edited
        /// the field since we last set it. Detection works by storing the last value
        /// we wrote and comparing — if the current field value differs, the user is
        /// mid-edit and we leave it alone.
        /// </summary>
        private static void SetUrlFieldIfNotEditing(string url)
        {
            if (_urlField == null) return;
            // If the user has typed something different from what we last set, they're
            // editing — don't clobber. Otherwise (matches our last write, or first
            // update), it's safe to overwrite.
            if (_lastUrlFieldValue != null && _urlField.value != _lastUrlFieldValue)
                return;
            _urlField.value = url;
            _lastUrlFieldValue = url;
        }

        /// <summary>The page is somewhere else now, or it is another one that is shown.</summary>
        private static void RefreshNavigation()
        {
            if (_webView == null) return;
            string address = IsWatching && Plugin.Current != null ? Plugin.Current.Url : _webView.Address;
            if (!string.IsNullOrEmpty(address))
            {
                _url = address;
                SetUrlFieldIfNotEditing(address);
            }
            if (_backBtn != null) Theme.SetOn(_backBtn, IsWatching || _webView.CanGoBack);
            if (_fwdBtn != null) Theme.SetOn(_fwdBtn, !IsWatching && _webView.CanGoForward);
        }

        // ─── WebView ───────────────────────────────────────────────

        private static bool InitWebViewIfNeeded()
        {
            if (_webView != null) return true;
            if (_browserHost == null) return false;
            _webView = MOTDWebView.Create(_browserHost, _zoomLevel, EffectiveVolume);
            if (_webView == null) return false;
            _webView.Changed += RefreshNavigation;
            _webView.Failed += () =>
            {
                // It can also fail later on, and then there is nothing new to be read.
                bool neverWorked = _webView.IsAt(_homeUrl);
                CleanupWebView();
                ShowNoBrowser();
                RefreshQueuePanel();
                if (neverWorked) TryOpenSteamBrowser(_homeUrl);
            };
            return true;
        }

        private static void CleanupWebView()
        {
            bool watched = IsWatching;
            if (_webView != null) _webView.Cleanup();
            _webView = null;
            if (watched) Plugin.RefreshWorldScreens(overlayFollows: false);
        }

        // ─── Watching the queue ─────────────────────────────────────

        /// <summary>
        /// Whether the overlay shows the queue's video, which is the page behind the screens in
        /// the world. A minimised one goes on with it: it can be heard as before.
        /// </summary>
        public static bool IsWatching => _webView != null && _webView.Watches;

        /// <summary>The same, and it can be seen.</summary>
        internal static bool SeesScreens => IsWatching && _isVisible && !_isMinimized && !_settingsOpen;

        private static void Watch()
        {
            if (_webView == null || Plugin.Current == null || Cinema.IsOn) return;
            _webView.Watches = true;
            // Without screens at the rink this is the first place to show it.
            Plugin.RefreshWorldScreens(overlayFollows: false);
            RefreshQueuePanel();
        }

        /// <summary>Back to the page that was there before.</summary>
        private static void StopWatching()
        {
            if (!IsWatching) return;
            _webView.Watches = false;
            Plugin.RefreshWorldScreens(overlayFollows: false);
            RefreshQueuePanel();
        }

        /// <summary>Nothing is on any more, or it is in the cinema now.</summary>
        internal static void NothingToWatch()
        {
            if (IsWatching) _webView.Watches = false;
        }

        /// <summary>
        /// A video begins on the screens. Whoever is still on the page that the browser opened with
        /// gets to see it here too, unless it was already running when they came: that page is
        /// the server's rules, more often than not.
        /// </summary>
        internal static void ScreensHaveNews()
        {
            if (_webView == null || IsWatching || ScreenPage.CameLate) return;
            if (_webView.IsAt(_homeUrl) || _webView.IsAt(Plugin.MOTD_URL)) _webView.Watches = true;
        }

        // ─── Volume ─────────────────────────────────────────────────

        public static float EffectiveVolume => _isMuted ? 0f : _globalVolume;

        private static void ApplyWebViewVolume()
        {
            if (_webView != null) _webView.Volume = EffectiveVolume;
        }

        private static void ApplyAllVolumes()
        {
            ApplyWebViewVolume();
            MOTDWorldScreen.SetVolume(EffectiveVolume);
        }

        // ─── Audio / Screen Toggle ──────────────────────────────────

        private static void ToggleMute()
        {
            _isMuted = !_isMuted;
            SettingsMoved?.Invoke();
            ApplyAllVolumes();
            SaveSettings();
        }

        private static void ToggleScreens()
        {
            _screensDisabled = !_screensDisabled;
            MOTDWorldScreen.SetScreensVisible(!_screensDisabled);
            SettingsMoved?.Invoke();
            SaveSettings();
        }

        private static void ToggleCinemaScreens()
        {
            _cinemaScreensEnabled = !_cinemaScreensEnabled;
            SettingsMoved?.Invoke();
            SaveSettings();
            Plugin.RefreshWorldScreens(overlayFollows: false);
        }

        // The sliders' setters. They run for every step of a drag, so that it can be heard
        // and seen while it lasts. MakeSlider saves the result once, when the drag is over.

        /// <summary>Turning the volume up or down also un-mutes.</summary>
        private static void SetVolume(float volume)
        {
            _globalVolume = Mathf.Clamp01(volume);
            _isMuted = false;
            SettingsMoved?.Invoke();
            ApplyAllVolumes();
        }

        private static void SetZoom(float zoom)
        {
            _zoomLevel = zoom;
            SettingsMoved?.Invoke();
            ApplyWebViewZoom();
        }


        private static void SetScreenResolutionScale(float scale)
        {
            _screenResolutionScale = scale;
            SettingsMoved?.Invoke();
            ScreenPage.Resize(_screenResolutionScale);
        }

        // ─── Settings Panel & Minimize ──────────────────────────────

        private static void ToggleSettings()
        {
            _settingsOpen = !_settingsOpen;
            if (_settingsPanel != null)
                _settingsPanel.style.display = _settingsOpen ? DisplayStyle.Flex : DisplayStyle.None;
            // The settings panel and the browser host are siblings — show one or the
            // other. The browser host holds the WebView element (or the unavailable
            // notice), so toggling its display is all that's needed.
            if (_browserHost != null)
                _browserHost.style.display = _settingsOpen ? DisplayStyle.None : DisplayStyle.Flex;
            Theme.SetChosen(_settingsBtn, _settingsOpen);
        }

        /// <summary>
        /// Minimise to the corner bar, or come back from it.
        ///
        /// The page keeps running either way, so a video can be left playing during a
        /// match. What changes hands is the input: minimising gives it back to the game
        /// just as closing does, and coming back takes it again. That includes the cursor,
        /// so the corner bar can only be clicked while one of the game's menus is open.
        /// Ctrl+F2 always brings the browser back.
        /// </summary>
        private static void ToggleMinimize()
        {
            _isMinimized = !_isMinimized;
            if (_overlay != null)
                _overlay.style.display = _isMinimized ? DisplayStyle.None : DisplayStyle.Flex;

            if (_isMinimized)
            {
                // The address bar would go on receiving what is typed in the game.
                _overlay?.panel?.focusController?.focusedElement?.Blur();
                BuildAndShowMiniBar();
                UnblockGameplayInput();
            }
            else
            {
                DestroyMiniBar();
                Theme.ResetButtons(_overlay);
                TakeInput();
            }

            if (_webView != null) _webView.Visible = !_isMinimized;
        }

        private static void BuildAndShowMiniBar()
        {
            DestroyMiniBar();
            var root = PuckCompat.RootVisualElement;
            if (root == null) return;

            _miniBar = new VisualElement { name = "MOTDMiniBar" };
            GameGlass.Make(_miniBar);
            _miniBar.style.position = Position.Absolute;
            _miniBar.style.right    = 24f;
            _miniBar.style.bottom   = 24f;
            _miniBar.style.flexDirection = FlexDirection.Row;
            _miniBar.style.alignItems    = Align.Center;
            Theme.SetPadding(_miniBar, Theme.GAP, Theme.GAP);

            Label wayBack = Theme.MakeLabel("Browser: Ctrl+F2", Theme.TEXT_SMALL, Theme.TextPrimary);
            wayBack.style.marginLeft = wayBack.style.marginRight = Theme.GAP;
            _miniBar.Add(wayBack);
            _miniBar.Add(MakeMuteButton());
            _miniBar.Add(MakeVolumeSlider());
            _miniBar.Add(Theme.MakeButton("Max", ToggleMinimize));
            _miniBar.Add(Theme.MakeButton("Close", Hide));

            root.Add(_miniBar);
        }

        private static void DestroyMiniBar()
        {
            _miniBar?.RemoveFromHierarchy();
            _miniBar = null;
        }

        private static void ApplyWebViewZoom()
        {
            if (_webView != null) _webView.Zoom = _zoomLevel;
        }

        // ─── Build Settings Panel ──────────────────────────────────

        private static void BuildSettingsPanel(VisualElement body)
        {
            _settingsPanel = new VisualElement();
            _settingsPanel.name = "MOTDSettings";
            Theme.TakeShare(_settingsPanel, 1f);
            _settingsPanel.style.alignItems = Align.Center;
            _settingsPanel.style.display  = DisplayStyle.None;
            body.Add(_settingsPanel);

            ScrollView scroll = Theme.MakeScrollView();
            scroll.style.width = Length.Percent(100f);
            scroll.style.maxWidth = 900f;
            Theme.SetPadding(scroll.contentContainer, Theme.PAD, Theme.PAD);
            _settingsPanel.Add(scroll);

            VisualElement display = Theme.MakeSection(scroll, "Display");
            AddSliderRow(display, "Page zoom", "How big the page is drawn, from 50% to 200%.",
                () => (_zoomLevel - 0.5f) / 1.5f, v => SetZoom(0.5f + v * 1.5f),
                () => Mathf.RoundToInt(_zoomLevel * 100f) + "%");
            AddSwitchRow(display, "Level screens",
                "The two video screens at the rink.",
                () => !_screensDisabled, ToggleScreens);
            AddSwitchRow(display, "Cinema screens",
                "The big screen in the cinema and the one in Open World's theatre.",
                () => _cinemaScreensEnabled, ToggleCinemaScreens);
            AddSliderRow(display, "Screen resolution",
                "How sharp all of these screens are. Lower is easier on an older graphics card.",
                () => (_screenResolutionScale - 0.4f) / 0.6f, v => SetScreenResolutionScale(0.4f + v * 0.6f),   // 0.4 to 1.0
                () => Mathf.RoundToInt(1080f * _screenResolutionScale) + "p");
            // Only for a way out of it: what gets a player into it is a crash.
            if (ClientConfig.WebViewSafe && WebViewGate.Allowed && !WebViewGate.UsesSteam)
                AddSwitchRow(display, "Safe mode", "For when the game crashes with the browser on. Video is choppier with it.",
                    () => ClientConfig.WebViewSafe, LeaveSafeMode);

            VisualElement sound = Theme.MakeSection(scroll, "Sound");
            AddSliderRow(sound, "Volume", "For the page and for all of the screens.",
                HeardVolume, SetVolume,
                () => Mathf.RoundToInt(HeardVolume() * 100f) + "%");
            AddSwitchRow(sound, "Mute", "No sound from either of them.", () => _isMuted, ToggleMute);
        }

        private static void LeaveSafeMode()
        {
            string url = _url;
            WebViewGate.SwitchOn(steam: false, safe: false);    // closes this window and its page
            ShowConfirmed(url);
        }

        /// <summary>
        /// A slider with its value written beside it. <paramref name="get"/> and
        /// <paramref name="set"/> go from 0 to 1.
        /// </summary>
        private static void AddSliderRow(VisualElement section, string title, string description,
            Func<float> get, Action<float> set, Func<string> value)
        {
            VisualElement row = Theme.MakeRow();
            row.Add(Theme.MakeRowText(title, description));
            row.Add(MakeSlider(Theme.SLIDER_W, get, set));

            Label shown = Theme.MakeLabel("", Theme.TEXT_SMALL, Theme.TextPrimary);
            shown.style.width = Theme.VALUE_W;
            shown.style.marginLeft = Theme.GAP;
            shown.style.flexShrink = 0f;
            shown.style.unityTextAlign = TextAnchor.MiddleCenter;
            KeepCurrent(shown, () => shown.text = value());
            row.Add(shown);
            section.Add(row);
        }

        private static void AddSwitchRow(VisualElement section, string title, string description,
            Func<bool> get, Action toggle)
        {
            VisualElement row = Theme.MakeRow();
            row.Add(Theme.MakeRowText(title, description));
            Button b = Theme.MakeSwitch(get, toggle, out Action refresh);
            KeepCurrent(b, refresh);
            row.Add(b);
            section.Add(row);
        }

        // ─── Site Confirmation Dialog ───────────────────────────────

        private static string GetDomain(string url)
        {
            try
            {
                var uri = new Uri(url);
                return uri.Host.ToLowerInvariant();
            }
            catch { return url; }
        }

        // Settings + trusted-sites are persisted through ClientConfig
        // (single ClientMOTD.json). These wrappers hydrate the UI's
        // in-memory cache fields from disk and push changes back.

        private static void LoadTrustedDomains()
        {
            if (_trustedDomains != null) return;
            _trustedDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (Plugin.IsHeadless()) return; // client-only file

            ClientConfig.EnsureLoaded();
            foreach (string d in ClientConfig.TrustedSites)
                _trustedDomains.Add(d);
        }

        private static void SaveTrustedDomain(string domain)
        {
            if (string.IsNullOrEmpty(domain)) return;
            _trustedDomains?.Add(domain);
            ClientConfig.AddTrusted(domain);
            Plugin.Log("Saved trusted domain: " + domain);
        }

        private static void LoadSettings() => EnsureSettingsLoaded();

        /// <summary>
        /// Hydrate the volume / mute / screens-disabled / zoom static fields from
        /// ClientMOTD.json. Idempotent. Called both lazily from Show() and eagerly
        /// from <see cref="Plugin.Setup"/> on non-dedicated clients — without the
        /// eager call, the world screens spawned on join (in response to the MOTD
        /// or queue-state messages) would ignore the saved preferences until the
        /// user first opens the overlay.
        /// </summary>
        public static void EnsureSettingsLoaded()
        {
            if (_settingsLoaded) return;
            if (Plugin.IsHeadless()) return; // client-only config

            ClientConfig.EnsureLoaded();
            _globalVolume          = ClientConfig.Volume;
            _isMuted               = ClientConfig.Muted;
            _screensDisabled       = ClientConfig.ScreensDisabled;
            _cinemaScreensEnabled  = ClientConfig.CinemaScreensEnabled;
            _zoomLevel             = ClientConfig.Zoom;
            _screenResolutionScale = ClientConfig.ScreenResolutionScale;
            _optedOut              = ClientConfig.OptedOut;
            _settingsLoaded        = true;
            Plugin.Log("MOTD settings loaded from ClientMOTD.json.");
        }

        /// <summary>True if the user has switched off the two screens at the rink.</summary>
        public static bool ScreensDisabled
        {
            get { EnsureSettingsLoaded(); return _screensDisabled; }
        }

        /// <summary>
        /// False if the user has switched off the screens one goes to in order to watch something:
        /// the big one in the cinema mode and the one in OpenWorld's theatre.
        /// </summary>
        public static bool CinemaScreensEnabled
        {
            get { EnsureSettingsLoaded(); return _cinemaScreensEnabled; }
        }

        /// <summary>
        /// True if the player opted out of all MOTD web content from the join dialog.
        /// Read by Plugin to suppress the auto-overlay and the in-world
        /// screens/theatre. False on dedicated servers (no client config).
        /// </summary>
        public static bool IsOptedOut
        {
            get { EnsureSettingsLoaded(); return _optedOut; }
        }

        /// <summary>
        /// Persist a new opt-out state and apply it immediately. Opting out tears down any
        /// live in-world screens/theatre; opening a site respawns them on the next
        /// world-screen refresh. No-op if the state is unchanged.
        /// </summary>
        private static void SetOptedOut(bool value)
        {
            EnsureSettingsLoaded();
            if (_optedOut == value) return;
            _optedOut = value;
            ClientConfig.OptedOut = value; // persists to ClientMOTD.json
            Plugin.Log(value
                ? "MOTD opt-out enabled — suppressing in-world screens/theatre."
                : "MOTD opt-out cleared — restoring in-world screens/theatre.");
            Plugin.RefreshWorldScreens();
        }

        private static void SaveSettings()
        {
            if (Plugin.IsHeadless()) return; // client-only config
            // Single disk write for all settings fields (batched save).
            ClientConfig.SaveSettings(_globalVolume, _isMuted, _screensDisabled, _cinemaScreensEnabled, _zoomLevel,
                                      _screenResolutionScale);
        }

        private static void ShowConfirmDialog(string url, string domain)
        {
            var root = PuckCompat.RootVisualElement;
            if (root == null) return;

            _confirmOverlay?.RemoveFromHierarchy();

            // The game darkens the rink behind this. The browser it leaves as it is.
            _confirmOverlay = Theme.MakeOverlay("MOTDConfirm");
            if (_isVisible && !_isMinimized) _confirmOverlay.style.backgroundColor = Theme.ModalBackdrop;
            else if (!GameGlass.DimsScene)   _confirmOverlay.style.backgroundColor = Theme.Backdrop;

            VisualElement dialog = Theme.MakeWindow();
            dialog.style.width = 640f;
            _confirmOverlay.Add(dialog);
            dialog.Add(Theme.MakeHeader("Open a web page?"));

            var words = new VisualElement();
            Theme.SetPadding(words, Theme.PAD, Theme.PAD);
            words.style.paddingBottom = 0f;
            dialog.Add(words);

            // Note the destination differs. The inline WebView only works on Windows, and can
            // be switched off, so others fall back to the Steam overlay browser (handled in
            // ShowConfirmed).
            string destination = WebViewGate.Allowed
                ? "in the MOTD browser"
                : "in the Steam overlay browser";
            words.Add(Theme.MakeText("The server wants to open this page " + destination + ":", Theme.TextPrimary));

            // The address is the server's, so markup in it is shown and not drawn.
            Label address = Theme.MakeText(url, Theme.TextPrimary);
            address.enableRichText = false;
            address.style.backgroundColor = Theme.Well;
            address.style.overflow = Overflow.Hidden;
            address.style.marginTop = Theme.GAP;
            address.style.marginBottom = Theme.PAD;
            Theme.SetPadding(address, Theme.PAD, Theme.GAP);
            words.Add(address);

            bool dontAskAgain = false;
            VisualElement remember = Theme.MakeRow();
            VisualElement question = Theme.MakeRowText("Don't ask again", domain);
            question.Query<Label>().ForEach(l => l.enableRichText = false);
            remember.Add(question);
            remember.Add(Theme.MakeSwitch(() => dontAskAgain, () => dontAskAgain = !dontAskAgain, out _));
            words.Add(remember);

            // Rules-agreement notice. Every button here closes the MOTD and is treated as
            // the player acknowledging the server rules — make that explicit so it can't
            // be missed.
            Label rules = Theme.MakeText("By continuing, you acknowledge that you have read and agree to the server rules.", Theme.TextPrimary);
            rules.style.marginTop = Theme.GAP;
            words.Add(rules);

            VisualElement footer = Theme.MakeFooter();
            dialog.Add(footer);

            // Opting out covers ALL MOTD web content: no auto-overlay on future joins, and
            // the in-world screens/theatre are torn down now. Persisted until they choose
            // to open a site again. That is a lot more than turning down one page, so it
            // is a button of its own and says what it does.
            Button optOut = Theme.MakeFooterButton("Deny & opt out", () =>
            {
                Plugin.Log("User denied MOTD and opted out of web content: " + url);
                SetOptedOut(true);
                CloseConfirmDialog();
            });
            optOut.style.marginLeft = 0f;
            footer.Add(optOut);
            footer.Add(Theme.MakeSpacer());

            // This page, this time. Nothing is saved, and the next join asks again.
            footer.Add(Theme.MakeFooterButton("Deny", () =>
            {
                Plugin.Log("User denied MOTD for: " + url);
                CloseConfirmDialog();
            }));

            footer.Add(Theme.MakeFooterButton("Open", () =>
            {
                if (dontAskAgain)
                    SaveTrustedDomain(domain);
                _confirmOverlay?.RemoveFromHierarchy();
                _confirmOverlay = null;
                ShowConfirmed(url);
            }, primary: true));

            root.Add(_confirmOverlay);
            // Right away — the dialog is modal, so we don't want stick input or chat keys
            // leaking through while the player is deciding whether to open the page.
            TakeInput();
        }

        private static void TryOpenSteamBrowser(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            try
            {
                // ActivateGameOverlayToWebPage silently no-ops when the user has
                // the Steam overlay disabled in client settings — Steamworks
                // returns success without doing anything. SteamUtils.IsOverlayEnabled
                // tells us whether the overlay is actually usable; if not, route
                // through the OS default browser so the user still sees the page
                // (matches the "Open in System Browser" button's behavior).
                bool overlayOk = SteamManager.IsInitialized && SteamUtils.IsOverlayEnabled();
                if (overlayOk)
                {
                    SteamFriends.ActivateGameOverlayToWebPage(url);
                    return;
                }
                Plugin.Log("Steam overlay disabled — opening in system browser instead.");
                Application.OpenURL(url);
            }
            catch (Exception ex)
            {
                Plugin.LogError("Steam overlay failed: " + ex.Message);
                // Last-ditch: try the system browser so the user isn't stranded.
                try { Application.OpenURL(url); } catch { }
            }
        }

        // ─── UI Construction ────────────────────────────────────────

        private static void Build()
        {
            // No colour of its own: the game darkens the rink behind the window.
            _overlay = Theme.MakeOverlay("MOTDOverlay");
            if (!GameGlass.DimsScene) _overlay.style.backgroundColor = Theme.Backdrop;

            VisualElement card = Theme.MakeWindow();
            card.style.width    = Length.Percent(88f);
            card.style.maxWidth = 1600f;
            card.style.height   = Length.Percent(88f);
            card.style.flexDirection = FlexDirection.Column;
            _overlay.Add(card);

            BuildTitleBar(card);
            BuildContentArea(card);
            BuildFooter(card);
        }

        private static void BuildTitleBar(VisualElement card)
        {
            var titleBar = new VisualElement();
            titleBar.style.flexDirection   = FlexDirection.Row;
            titleBar.style.alignItems      = Align.Center;
            titleBar.style.flexShrink      = 0f;
            titleBar.style.backgroundColor = Theme.Shade;
            Theme.SetPadding(titleBar, Theme.PAD, 12f);
            card.Add(titleBar);

            // All title-bar buttons are words: Puck's UI font does not include most BMP
            // symbols (arrows, gear, house, music notes, etc.) and emoji never render.
            _backBtn = Theme.MakeButton("Back", GoBack);
            _backBtn.style.marginLeft = 0f;
            Theme.SetOn(_backBtn, false);
            titleBar.Add(_backBtn);

            _fwdBtn = Theme.MakeButton("Forward", GoForward);
            Theme.SetOn(_fwdBtn, false);
            titleBar.Add(_fwdBtn);

            titleBar.Add(Theme.MakeButton("Reload", () =>
            {
                if (_webView != null) _webView.Reload();
                else NavigateTo(_url);
            }));

            titleBar.Add(Theme.MakeButton("Home", () =>
            {
                if (!string.IsNullOrEmpty(_homeUrl))
                    NavigateTo(_homeUrl);
            }));

            // Editable URL bar. It takes the width the nav buttons (left) and the
            // audio/settings/window controls (right) leave, and never pushes them off:
            // none of those shrink.
            _urlField = Theme.MakeTextField(_url);
            _lastUrlFieldValue = _urlField.value;
            Theme.TakeShare(_urlField, 1f);
            _urlField.style.minWidth   = 120f;
            _urlField.style.marginLeft = Theme.PAD;
            OnReturn(_urlField, () => NavigateTo(_urlField.value));
            titleBar.Add(_urlField);

            Button go = Theme.MakeButton("Go", () => NavigateTo(_urlField.value));
            go.style.minWidth = 56f;
            ButtonFace.Of(go).Rest = Theme.AccentDim;
            titleBar.Add(go);

            Button mute = MakeMuteButton();
            mute.style.marginLeft = Theme.PAD;
            titleBar.Add(mute);
            titleBar.Add(MakeVolumeSlider());

            _settingsBtn = Theme.MakeButton("Settings", ToggleSettings);
            _settingsBtn.style.marginLeft = Theme.PAD;
            titleBar.Add(_settingsBtn);
            titleBar.Add(Theme.MakeButton("Min", ToggleMinimize));
            titleBar.Add(Theme.MakeButton("Close", Hide));
        }

        private static void BuildContentArea(VisualElement card)
        {
            // Horizontal container: queue panel on left, browser on right
            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            Theme.TakeShare(body, 1f);
            body.style.minHeight = 0f;
            card.Add(body);

            // Queue panel on the left
            BuildQueuePanel(body);

            // Browser host on the right — MOTDWebView mounts its element here (or there is
            // the "Browser engine unavailable" notice).
            _browserHost = new VisualElement();
            Theme.TakeShare(_browserHost, 1f);
            _browserHost.style.backgroundColor = Theme.Shade;
            body.Add(_browserHost);

            // Settings panel (replaces the browser host while Settings is on)
            BuildSettingsPanel(body);

            // Initial queue render
            RefreshQueuePanel();

            // Subscribe to queue updates (once per session)
            if (!_queueEventSubscribed)
            {
                Plugin.OnQueueChanged += RefreshQueuePanel;
                _queueEventSubscribed = true;
            }
        }

        // ─── Queue Panel ────────────────────────────────────────────

        private static void BuildQueuePanel(VisualElement parent)
        {
            // Skip the entire panel when the server has the queue disabled — there's
            // nothing actionable in it, and showing a dead tab is worse than a clean
            // overlay. RefreshQueuePanel / ShowQueueError already null-guard so the
            // queue-disabled feedback for AddToQueue still surfaces via LocalChat.
            if (!Plugin.IsQueueEnabled) return;

            // ── Thin clickable tab (always visible) ──
            _queueTab = new Button(ToggleQueuePanel) { focusable = false };
            Theme.Flatten(_queueTab);
            _queueTab.style.width = _queueTab.style.minWidth = 32f;
            _queueTab.style.height = StyleKeyword.Auto;
            _queueTab.style.alignSelf = Align.Stretch;
            _queueTab.style.flexShrink = 0f;
            _queueTab.style.alignItems = Align.Center;
            _queueTab.style.justifyContent = Justify.Center;
            ButtonFace.Of(_queueTab).Rest = Theme.Shade;
            parent.Add(_queueTab);

            _queueTabLabel = Theme.MakeText("Q\nU\nE\nU\nE", Theme.TextPrimary);
            _queueTabLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _queueTab.Add(_queueTabLabel);

            // ── Expanded content (hidden when collapsed) ──
            _queueContent = new VisualElement();
            _queueContent.style.width = 360f;
            _queueContent.style.flexShrink = 0f;
            _queueContent.style.backgroundColor = Theme.Shade;
            Theme.SetPadding(_queueContent, Theme.PAD, Theme.PAD);
            parent.Add(_queueContent);
            ShowQueueExpanded();

            Label header = Theme.MakeLabel("SCREEN QUEUE", Theme.TEXT_BODY, Theme.TextPrimary);
            header.style.flexShrink = 0f;
            header.style.marginBottom = Theme.PAD;
            _queueContent.Add(header);

            AddQueueHeading("Now playing");
            _queueNowPlayingBox = new VisualElement();
            _queueNowPlayingBox.style.backgroundColor = Theme.Film;
            _queueNowPlayingBox.style.marginBottom = Theme.PAD;
            Theme.SetPadding(_queueNowPlayingBox, 12f, 12f);
            // flexShrink=0 so the column-flex parent (_queueContent, which has
            // a flexGrow=1 ScrollView for the queue list) can't compress this
            // card. Without it the box shrinks below its content height and the
            // child buttons — which themselves have flexShrink=0 — render
            // outside the visible background, colliding with the "Up next"
            // heading below.
            _queueNowPlayingBox.style.flexShrink = 0f;
            _queueContent.Add(_queueNowPlayingBox);

            AddQueueHeading("Up next");
            ScrollView list = Theme.MakeScrollView();
            list.style.marginBottom = Theme.PAD;
            _queueContent.Add(list);
            _queueListBox = list.contentContainer;

            AddQueueHeading("Add a page");

            // Inline error banner, shown when the server rejects a queue add. The words
            // can be the server's, so markup in them is shown and not drawn.
            _queueErrorLabel = Theme.MakeText("", Theme.DangerFaded);
            _queueErrorLabel.enableRichText = false;
            _queueErrorLabel.style.display = DisplayStyle.None;
            _queueErrorLabel.style.flexShrink = 0f;
            _queueErrorLabel.style.backgroundColor = Theme.Well;
            _queueErrorLabel.style.marginBottom = Theme.GAP;
            Theme.SetPadding(_queueErrorLabel, 12f, Theme.GAP);
            _queueContent.Add(_queueErrorLabel);

            _queueUrlField = Theme.MakeTextField("");
            _queueUrlField.style.flexShrink = 0f;
            _queueUrlField.style.marginBottom = Theme.GAP;
            OnReturn(_queueUrlField, SubmitQueueUrl);
            _queueContent.Add(_queueUrlField);

            var addRow = new VisualElement();
            addRow.style.flexDirection = FlexDirection.Row;
            addRow.style.flexShrink = 0f;
            addRow.style.marginBottom = Theme.PAD;
            _queueContent.Add(addRow);

            Button add = Theme.MakeButton("Add to queue", SubmitQueueUrl);
            add.style.flexGrow = 1f;
            add.style.marginLeft = 0f;
            ButtonFace.Of(add).Rest = Theme.AccentDim;
            addRow.Add(add);

            if (_hasPage) addRow.Add(Theme.MakeButton("Use current", () =>
            {
                if (!string.IsNullOrEmpty(_url))
                {
                    _queueUrlField.value = _url;
                    SubmitQueueUrl();
                }
            }));

            // Quick browse shortcuts — navigate the in-overlay WebView to the
            // major queue-friendly platforms so players can find a video and
            // copy its URL without alt-tabbing. NavigateTo handles the trusted-
            // domain bypass and goes through the same WebView the rest of the
            // overlay uses. Filled by RefreshQueuePanel.
            AddQueueHeading("Browse");
            _queueBrowseRow = new VisualElement();
            _queueBrowseRow.style.flexDirection = FlexDirection.Row;
            _queueBrowseRow.style.flexWrap = Wrap.Wrap;
            _queueBrowseRow.style.flexShrink = 0f;
            // Each button has a gap after and below it; these take the outer ones back.
            _queueBrowseRow.style.marginRight = _queueBrowseRow.style.marginBottom = -Theme.GAP;
            _queueContent.Add(_queueBrowseRow);
        }

        private static void AddQueueHeading(string text)
        {
            Label heading = Theme.MakeLabel(text.ToUpperInvariant(), Theme.TEXT_SMALL, Theme.TextMuted);
            heading.style.flexShrink = 0f;
            heading.style.marginBottom = Theme.GAP;
            _queueContent.Add(heading);
        }

        private static void ToggleQueuePanel()
        {
            _queueExpanded = !_queueExpanded;
            ShowQueueExpanded();
        }

        /// <summary>Open or close the panel beside the tab. The tab's letters are blue while it is open.</summary>
        private static void ShowQueueExpanded()
        {
            if (_queueContent == null) return;
            _queueContent.style.display = _queueExpanded ? DisplayStyle.Flex : DisplayStyle.None;
            ButtonFace.Of(_queueTab).SetInk(_queueTabLabel,
                _queueExpanded ? Theme.Accent : Theme.TextPrimary, Theme.InkOnLit);
        }

        private static void SubmitQueueUrl()
        {
            if (_queueUrlField == null) return;
            string url = _queueUrlField.value?.Trim();
            if (string.IsNullOrEmpty(url)) return;
            Plugin.AddToQueue(url);
            _queueUrlField.value = "";
        }

        /// <summary>
        /// Show a transient error banner in the queue panel (e.g. when the
        /// server rejects an add because the URL isn't on the allowlist).
        /// Auto-hides after ~6 seconds. No-ops if the queue panel isn't built.
        /// </summary>
        public static void ShowQueueError(string text)
        {
            if (_queueErrorLabel == null) return;
            _queueErrorLabel.text = text ?? "";
            _queueErrorLabel.style.display = DisplayStyle.Flex;
            _queueErrorHide?.Pause();
            _queueErrorHide = _queueErrorLabel.schedule.Execute(() =>
            {
                if (_queueErrorLabel != null)
                    _queueErrorLabel.style.display = DisplayStyle.None;
            }).StartingIn(6000);
        }

        private static void RefreshQueuePanel()
        {
            if (_queueNowPlayingBox == null || _queueListBox == null) return;

            // ── Now playing ──
            _queueNowPlayingBox.Clear();

            var current = Plugin.Current;
            if (current == null)
            {
                _queueNowPlayingBox.Add(Theme.MakeLabel("Nothing playing", Theme.TEXT_SMALL, Theme.TextMuted));
            }
            else
            {
                AddQueueItemText(_queueNowPlayingBox, "", current, 90);

                Label time = Theme.MakeLabel("", Theme.TEXT_SMALL, Theme.TextMuted);
                void Draw() => time.text = TimeOf(current);
                Draw();
                time.schedule.Execute(Draw).Every(500);
                _queueNowPlayingBox.Add(time);

                // In the cinema the place to watch it is the hall, for those who can see it there.
                bool elsewhere = _webView == null;
                if (elsewhere || !IsWatching && !Cinema.IsOn)
                {
                    Button watch = elsewhere
                        ? Theme.MakeRowButton("Watch in Steam", () => TryOpenSteamBrowser(AddressNow(current)))
                        : Theme.MakeRowButton("Watch it here", Watch);
                    watch.style.marginLeft = 0f;
                    watch.style.marginTop = Theme.GAP;
                    _queueNowPlayingBox.Add(watch);
                }

                // Skip control. Owners can drop their own video without needing votes
                // (single-click button). Everyone else gets a vote-skip with a progress
                // bar in it, so you can see the tally fill up as players vote without
                // needing to read text.
                //
                // Sizing rule: explicit pixel height + flexShrink=0, which row buttons
                // have. flexGrow=1 is one Yoga can resolve to zero when the column
                // parent has already laid itself out around earlier content (the bug
                // that ate the vote-skip bar).
                Button skip = Plugin.IsLocalOwnerOfCurrent()
                    ? Theme.MakeRowButton("Skip (your video)", Plugin.OwnerVetoCurrent)
                    : MakeVoteSkipButton(
                        current.VoteSkippers.Count,
                        Plugin.GetVoteSkipThreshold(),
                        Plugin.HasLocalVotedSkip());
                skip.style.marginLeft = 0f;
                skip.style.marginTop = Theme.GAP;
                _queueNowPlayingBox.Add(skip);

                // Admin force-skip — always visible to admins regardless of
                // ownership, so the same admin can drop someone else's video
                // (e.g. inappropriate content, broken stream) without rounding
                // up votes. Server validates the admin status independently.
                if (Plugin.IsLocalClientAdmin())
                {
                    Button force = Theme.MakeRowButton("Force skip (admin)", Plugin.AdminForceSkip);
                    force.style.marginLeft = 0f;
                    force.style.marginTop = Theme.GAP;
                    _queueNowPlayingBox.Add(force);
                }
            }

            // ── Queue list ──
            _queueListBox.Clear();

            var queue = Plugin.Queue;
            if (queue.Count == 0)
            {
                _queueListBox.Add(Theme.MakeLabel("Empty", Theme.TEXT_SMALL, Theme.TextMuted));
            }
            else
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                ulong localClientId = nm != null ? nm.LocalClientId : ulong.MaxValue;
                bool canModerate = Plugin.IsLocalClientAdmin();

                for (int i = 0; i < queue.Count; i++)
                {
                    var item = queue[i];
                    long itemId = item.Id; // capture for lambda — id is stable across shifts

                    VisualElement row = Theme.MakeRow();
                    var info = new VisualElement();
                    Theme.TakeShare(info, 1f);
                    info.style.overflow = Overflow.Hidden;
                    AddQueueItemText(info, (i + 1) + ". ", item, 60);
                    row.Add(info);

                    // Remove button: visible for your own items always, and for
                    // any item if you're an admin (moderation). The label is the
                    // ASCII letter "X" — Puck's UI font ships without most
                    // non-BMP symbols. The server enforces the permission
                    // independently in ServerRemoveItem.
                    if (item.ClientId == localClientId || canModerate)
                    {
                        Button remove = Theme.MakeRowButton("X", () => Plugin.RemoveFromQueue(itemId));
                        remove.style.minWidth = Theme.ROW_BTN_H;
                        row.Add(remove);
                    }

                    _queueListBox.Add(row);
                }
            }

            // ── Browse ──
            // One button per server-defined browse link (synced via the queue-state
            // header; falls back to YouTube + Twitch defaults). Edit browse_links in
            // ServerMOTD.json to change these. Done on every refresh because on join
            // the overlay is up before that header has arrived.
            _queueBrowseRow.Clear();
            foreach (string entry in Plugin.BrowseLinks)
            {
                BrowseLink link = BrowseLink.Parse(entry);   // "Name|URL"
                if (string.IsNullOrWhiteSpace(link.Url)) continue;

                string name = string.IsNullOrWhiteSpace(link.Name) ? link.Url : link.Name;
                Button b = Theme.MakeButton(ShortUrl(name, 24), () => NavigateTo(link.Url));
                b.enableRichText = false;
                b.style.flexGrow = 1f;
                b.style.marginLeft = 0f;
                b.style.marginRight = b.style.marginBottom = Theme.GAP;
                _queueBrowseRow.Add(b);
            }
        }

        /// <summary>
        /// What somebody has queued, and who. Both come from another player, so markup in them
        /// is shown and not drawn. While it isn't known how a video is called, its address has
        /// to do.
        ///
        /// It is cut by the character. The CSS recipe for that
        /// (NoWrap + overflow:Hidden + textOverflow:Ellipsis) makes the label collapse to
        /// invisible in our Unity build; UI Toolkit's min-width:auto interacts badly with it.
        /// </summary>
        private static void AddQueueItemText(VisualElement parent, string number, QueueItem item, int maxChars)
        {
            Label title = Theme.MakeText(number + (QueueTitles.Of(item.Url) is string name ? Shorten(name, maxChars) : ShortUrl(item.Url, 34)), Theme.TextPrimary);
            Label who = Theme.MakeText(item.Username, Theme.TextMuted);
            title.enableRichText = who.enableRichText = false;
            parent.Add(title);
            parent.Add(who);
        }

        /// <summary>
        /// Where to find an item outside the game, at the second the others are at. A live stream
        /// has no length, and is wanted as it is.
        /// </summary>
        private static string AddressNow(QueueItem item) =>
            QueueLink.Parse(item.Url).At(QueueSync.Length(item.Id) > 0 ? QueueSync.Elapsed(item.Id) : 0);

        /// <summary>How far on an item is, and how long it goes on, as far as that is known.</summary>
        private static string TimeOf(QueueItem item)
        {
            double elapsed = QueueSync.Elapsed(item.Id), length = QueueSync.Length(item.Id);
            if (elapsed <= 0) return QueueSync.ServerKeepsTime ? "Starting..." : "";
            string Clock(double seconds)
            {
                var time = TimeSpan.FromSeconds(Math.Floor(seconds));
                return time.TotalHours >= 1 ? (int)time.TotalHours + time.ToString(@"\:mm\:ss") : time.ToString(@"m\:ss");
            }
            return length > 0 ? Clock(Math.Min(elapsed, length)) + " / " + Clock(length) : Clock(elapsed);
        }

        /// <summary>
        /// Build the vote-skip control: a button that is also a progress bar. Fill width
        /// represents votes/threshold so the tally is visible at a glance. Clicking it
        /// toggles the local player's vote.
        /// </summary>
        private static Button MakeVoteSkipButton(int votes, int needed, bool voted)
        {
            // Clamp progress to [0, 1] — if for some reason votes exceeds needed (e.g.
            // server already advanced), avoid a fill wider than the button.
            float progress = needed > 0 ? Mathf.Clamp01((float)votes / needed) : 0f;

            Button b = Theme.MakeRowButton("", Plugin.ToggleVoteSkip);
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;

            // Clicks go through to the button. The fill is the full accent once your own
            // vote is part of it.
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            Theme.Cover(fill);
            fill.style.right = StyleKeyword.Auto;
            fill.style.width = Length.Percent(progress * 100f);
            fill.style.backgroundColor = voted ? Theme.AccentDim : Theme.AccentFilm;
            b.Add(fill);

            Label text = Theme.MakeLabel((voted ? "VOTED SKIP (" : "VOTE SKIP (") + votes + "/" + needed + ")",
                Theme.TEXT_SMALL, Theme.TextPrimary);
            b.Add(text);
            ButtonFace.Of(b).SetInk(text, Theme.TextPrimary, Theme.InkOnLit);
            return b;
        }

        /// <summary>An address without what they all start with, at most <paramref name="max"/> characters long.</summary>
        private static string ShortUrl(string url, int max)
        {
            string s = url ?? "";
            foreach (string start in new[] { "https://", "http://", "www." })
                if (s.StartsWith(start, StringComparison.OrdinalIgnoreCase)) s = s.Substring(start.Length);
            return Shorten(s, max);
        }

        private static string Shorten(string s, int max)
        {
            if (s.Length <= max) return s;
            // Not through the middle of an emoji
            return s.Substring(0, char.IsHighSurrogate(s[max - 2]) ? max - 2 : max - 1).TrimEnd() + "…";
        }

        private static void BuildFooter(VisualElement card)
        {
            VisualElement footer = Theme.MakeFooter();
            footer.style.paddingTop = footer.style.paddingBottom = 12f;
            card.Add(footer);

            Button steam = Theme.MakeFooterButton("Steam browser", () => TryOpenSteamBrowser(AddressInBar()));
            steam.style.marginLeft = 0f;
            footer.Add(steam);

            footer.Add(Theme.MakeFooterButton("My browser", () => OpenExternal(AddressInBar())));

            // Rules-acknowledgement notice — any way of dismissing/leaving this MOTD
            // (Got it!, Close, opening an external browser) is treated as the player
            // acknowledging the server rules, so state it where they can't miss it.
            Label rules = Theme.MakeText(_hasPage ? "Closing this window means you agree to the server rules." : "", Theme.TextPrimary);
            rules.style.unityTextAlign = TextAnchor.MiddleRight;
            Theme.TakeShare(rules, 1f);
            rules.style.marginLeft = Theme.PAD;
            rules.style.marginRight = Theme.GAP;
            footer.Add(rules);

            footer.Add(Theme.MakeFooterButton("Got it!", Hide, primary: true));
        }

        /// <summary>What is in the address bar, for a browser outside the game. Those only take it whole.</summary>
        private static string AddressInBar()
        {
            string url = _urlField?.value.Trim();
            if (string.IsNullOrEmpty(url)) url = _url;
            return string.IsNullOrEmpty(url) || url.StartsWith("http://") || url.StartsWith("https://") ? url : "https://" + url;
        }

        private static void OpenExternal(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            try
            {
                Application.OpenURL(url);
            }
            catch (Exception ex)
            {
                Plugin.LogError("Failed to open URL: " + ex.Message);
            }
        }

        // ─── Controls ───────────────────────────────────────────────

        /// <summary>
        /// Run something when Return is pressed in a text field. On the way down to the
        /// field's inner element: that one swallows the key on the way back up.
        /// </summary>
        private static void OnReturn(TextField field, Action action)
        {
            field.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) return;
                action();
                e.StopPropagation();
            }, TrickleDown.TrickleDown);
        }

        /// <summary>Draw something now, and again each time a setting moves while it is on screen.</summary>
        private static void KeepCurrent(VisualElement e, Action draw)
        {
            draw();
            e.RegisterCallback<AttachToPanelEvent>(_ => { draw(); SettingsMoved += draw; });
            e.RegisterCallback<DetachFromPanelEvent>(_ => SettingsMoved -= draw);
        }

        private static float HeardVolume() => _isMuted ? 0f : _globalVolume;

        private static Button MakeMuteButton()
        {
            Button b = Theme.MakeButton("", ToggleMute);
            KeepCurrent(b, () =>
            {
                b.text = _isMuted ? "MUTED" : "MUTE";
                Theme.SetChosen(b, _isMuted);
            });
            return b;
        }

        private static VisualElement MakeVolumeSlider() => MakeSlider(120f, HeardVolume, SetVolume);

        /// <summary>
        /// Custom slider built from plain VisualElements — fully styled, works in all Unity
        /// versions. Goes from 0 to 1.
        ///
        /// <paramref name="set"/> runs for every step of a drag. ClientMOTD.json is written
        /// once, when the drag is over.
        /// </summary>
        private static VisualElement MakeSlider(float width, Func<float> get, Action<float> set)
        {
            var track = new VisualElement();
            track.style.width = width;
            track.style.height = Theme.ROW_BTN_H;
            track.style.marginLeft = Theme.GAP;
            track.style.flexShrink = 0f;
            track.style.backgroundColor = Theme.Well;

            // Filled portion
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            Theme.Cover(fill);
            fill.style.right = StyleKeyword.Auto;
            fill.style.backgroundColor = Theme.AccentFilm;
            track.Add(fill);

            var thumb = new VisualElement { pickingMode = PickingMode.Ignore };
            Theme.Cover(thumb);
            thumb.style.right = StyleKeyword.Auto;
            thumb.style.width = Theme.SLIDER_THUMB;
            Theme.LightUnderPointer(track, thumb);
            track.Add(thumb);

            // The thumb stays inside the track, so its middle travels a thumb's width less.
            float travel = width - Theme.SLIDER_THUMB;
            KeepCurrent(track, () => fill.style.width = thumb.style.left = Mathf.Clamp01(get()) * travel);

            // Pointer interaction
            bool dragging = false;
            void Drag(float x) => set(Mathf.Clamp01((x - Theme.SLIDER_THUMB * 0.5f) / travel));

            track.RegisterCallback<PointerDownEvent>(e =>
            {
                dragging = true;
                track.CapturePointer(e.pointerId);
                Drag(e.localPosition.x);
            });
            track.RegisterCallback<PointerMoveEvent>(e => { if (dragging) Drag(e.localPosition.x); });
            track.RegisterCallback<PointerUpEvent>(e => track.ReleasePointer(e.pointerId));
            // The end of every drag: letting go releases the pointer above, and it is also
            // lost when the slider goes off screen in the middle of one.
            track.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                if (!dragging) return;
                dragging = false;
                SaveSettings();
            });
            return track;
        }
    }

    /// <summary>
    /// Polls the keyboard each frame and routes ESC to MOTDUI.OnEscapePressed.
    /// UI Toolkit's KeyDownEvent only fires for the focused element, and the
    /// WebView consumes its own key input, so a top-level poller is the only
    /// way to catch ESC reliably regardless of where focus lives.
    /// </summary>
    internal class MOTDEscPoller : MonoBehaviour
    {
        void Update()
        {
            try
            {
                var kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                    MOTDUI.OnEscapePressedFromPoller();
            }
            catch (Exception ex)
            {
                Plugin.LogError("EscPoller: " + ex.Message);
            }
        }
    }

    /// <summary>
    /// Persistent poller that toggles the MOTD overlay when Ctrl+F2 is pressed.
    /// Lives for the lifetime of the plugin (separate from the ESC poller, which
    /// only exists while the overlay is open). Uses device-level Keyboard.current
    /// polling so this still works even when our BlockGameplayInput has disabled
    /// every InputActionMap — and is cross-platform (Unity Input System works on
    /// Linux too), so this never reaches the native WebView code path on its own.
    /// Where there is no browser it brings up the queue without one.
    /// </summary>
    internal class MOTDHotkeyPoller : MonoBehaviour
    {
        // Periodic re-snapshot interval for the action-map blocker. The user can't
        // see this — it just defends against mods that lazily register a new
        // InputActionMap after the overlay was already open.
        private const int ActionMapRescanFrameInterval = 30; // ~0.5s @ 60fps

        void Update()
        {
            try
            {
                var kb = Keyboard.current;
                if (kb != null && kb.f2Key.wasPressedThisFrame && kb.ctrlKey.isPressed)
                    MOTDUI.OnHotkeyPressed();

                // While the overlay is open, periodically catch action maps that
                // got enabled after we did our initial sweep (e.g. mods that
                // lazily register a binding the first time their feature is used).
                if (MOTDUI.IsAnyOverlayVisible && Time.frameCount % ActionMapRescanFrameInterval == 0)
                    MOTDUI.ReDisableForeignActionMaps();
            }
            catch (Exception ex)
            {
                Plugin.LogError("HotkeyPoller: " + ex.Message);
            }
        }
    }
}

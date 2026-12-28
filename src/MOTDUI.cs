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

        // ── WebView (sole rendering engine) ──
        private static MOTDWebView _webView;
        private static VisualElement _webViewElement;
        private static bool _useWebView;
        private static int _lastWebViewWidth;
        private static int _lastWebViewHeight;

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
        // In-rink video screen capture tuning (smoothness ↔ sharpness/CPU).
        private static int   _screenCaptureFps = 60;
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
        // the WebView, which caused legitimate onLoaded/onStarted updates to be
        // silently swallowed.)
        private static string _lastUrlFieldValue;

        // Action maps disabled by BlockGameplayInput. Restored by UnblockGameplayInput
        // so the game's input setup goes back to whatever it was before we touched it.
        // null when we're not currently blocking (overlay closed).
        private static List<InputActionMap> _disabledActionMaps;

        // Non-zero when the overlay is currently displaying a specific queue item
        // (the URL was loaded via the queue path, not a user navigation). Injected
        // into the page as window.__motdItemId so the videoEnded JS hook can include
        // it in the message — the server then validates _current.Id == reportedId
        // and drops stale events. Cleared on any user-initiated navigation so a
        // random video the player happens to be browsing can't accidentally advance
        // the queue when it ends.
        private static long _overlayQueueItemId;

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
            if (!MOTDWebView.IsSupportedPlatform() || !WebViewGate.Allowed)
            {
                string why = !MOTDWebView.IsSupportedPlatform()
                    ? "native WebView unavailable on this platform"
                    : WebViewGate.DisabledReason;
                Plugin.Log("Opening MOTD in Steam overlay (" + why + "): " + url);
                // Tell the player why the in-game browser didn't open + how to fix it
                // (nothing actionable on unsupported platforms, so skip there).
                if (MOTDWebView.IsSupportedPlatform())
                    WebViewGate.NotifyDisabledOnce();
                TryOpenSteamBrowser(url);
                // Nothing is shown in-game, so give back what the confirm dialog took: its
                // Open button gets here with the ESC poller running and the player's
                // controls still blocked, and nothing after this would release them.
                ReleaseInput();
                return;
            }

            _url = url;
            _homeUrl = url;

            var root = PuckCompat.RootVisualElement;
            if (root == null)
            {
                Plugin.LogError("MOTDUI: RootVisualElement is null, cannot show.");
                ReleaseInput();
                return;
            }

            DestroyMiniBar();
            _isMinimized = false;
            _settingsOpen = false;
            _overlay?.RemoveFromHierarchy();
            _confirmOverlay?.RemoveFromHierarchy();
            _confirmOverlay = null;

            // If we already had a WebView, clean it up so InitWebViewIfNeeded() will
            // re-create _webViewElement and insert it into the new overlay hierarchy.
            if (_webView != null) CleanupWebView();

            LoadSettings();
            if (_screensDisabled)
                MOTDWorldScreen.SetScreensVisible(false);

            Build();
            root.Add(_overlay);

            _isVisible = true;
            TakeInput();

            Plugin.Log("MOTD overlay shown for URL: " + url);

            if (InitWebViewIfNeeded())
            {
                _useWebView = true;
                EnsureWebViewVisible();
                NavigateTo(url);
            }
            else
            {
                // WebView.dll is missing on a platform that should support it (broken
                // install). We have no inline renderer anymore, so show a notice in the
                // browser area and hand the page to the Steam / system browser. The
                // overlay still opens so the queue panel and controls remain usable.
                ShowWebViewUnavailable();
                TryOpenSteamBrowser(url);
            }
        }

        /// <summary>
        /// Fill the browser area with a "native WebView unavailable" notice. Shown when
        /// WebView.dll can't be loaded on a supported platform — the page itself is
        /// opened in the Steam/system browser by the caller.
        /// </summary>
        private static void ShowWebViewUnavailable()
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

            Label heading = Theme.MakeTitle("Browser engine unavailable");
            heading.style.unityTextAlign = TextAnchor.MiddleCenter;
            heading.style.marginBottom = Theme.GAP;
            box.Add(heading);

            Label sub = Theme.MakeText("WebView.dll could not be loaded, so the page has been opened "
                + "in the Steam overlay browser instead. Use the buttons below if it didn't open.", Theme.TextPrimary);
            sub.style.unityTextAlign = TextAnchor.MiddleCenter;
            box.Add(sub);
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
                CleanupWebView();
                _isVisible = false;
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
            else Show(Plugin.MOTD_URL);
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
        /// calls <see cref="Show"/>, which itself falls back to the Steam overlay
        /// when the native WebView isn't available on the platform.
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
        /// Called by links, the Go button, and the Back button.
        ///
        /// <paramref name="queueItemId"/> is non-zero ONLY when the caller is the
        /// queue-load path (see <see cref="Plugin.LoadCurrentOnWorldScreens"/>) —
        /// it gets injected into the page so videoEnded events can be bound to a
        /// specific item id, preventing stale "ended" messages from advancing the
        /// queue and stopping random browsing from triggering an advance.
        /// </summary>
        public static void NavigateTo(string url, bool addToHistory = true, long queueItemId = 0, int startOffsetSec = 0)
        {
            if (string.IsNullOrWhiteSpace(url)) return;

            // Any user-driven navigation breaks the queue-item binding: the page
            // they're going to is NOT the queue's current item (or if it happens
            // to be, the queue-load path will set this again on its own).
            _overlayQueueItemId = queueItemId;

            // A minimised browser stays that way. Only the shared queue navigates it then,
            // and coming up by itself would take the controls away in the middle of play.

            url = url.Trim();
            if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                url = "https://" + url;

            _url = url;
            if (_urlField != null)
            {
                _urlField.value = url;
                _lastUrlFieldValue = url;
            }

            UpdateBackButton();
            UpdateForwardButton();

            // WebView is the only renderer — let the real browser engine handle it.
            // (addToHistory is vestigial: WebView keeps its own back/forward history.)
            if (_useWebView && _webView != null)
            {
                EnsureWebViewVisible();
                string embedUrl = ConvertToEmbedUrl(url, startOffsetSec);
                _webView.LoadURL(embedUrl);
                Plugin.Log("WebView navigating to (t=" + startOffsetSec + "s): " + embedUrl);
                return;
            }

            // No native WebView available — fall back to the external browser.
            TryOpenSteamBrowser(url);
        }

        private static bool IsDirectVideoUrl(string url)
        {
            string lower = url.Split('?')[0].ToLowerInvariant();
            return lower.EndsWith(".mp4") || lower.EndsWith(".webm") || lower.EndsWith(".ogv")
                || lower.EndsWith(".mov") || lower.EndsWith(".avi")  || lower.EndsWith(".mkv");
        }


        private static void GoBack()
        {
            // Back/forward is a user-driven navigation — break the queue-item
            // binding so the destination page isn't treated as the queue's
            // active item just because it happens to share a URL with one.
            _overlayQueueItemId = 0;
            if (_useWebView && _webView != null)
            {
                _webView.EvaluateJS("window.__motdItemId=0;");
                _webView.GoBack();
                UpdateBackForwardButtons();
            }
        }

        private static void GoForward()
        {
            // See GoBack — same reasoning for clearing the queue-item binding.
            _overlayQueueItemId = 0;
            if (_useWebView && _webView != null)
            {
                _webView.EvaluateJS("window.__motdItemId=0;");
                _webView.GoForward();
                UpdateBackForwardButtons();
            }
        }

        /// <summary>
        /// Whether the overlay should auto-navigate when the world-screen URL changes.
        /// True when the user hasn't browsed away from the queue's current page.
        ///
        /// The reliable signal is <see cref="_overlayQueueItemId"/>: it's set when the
        /// queue-load path navigates the overlay (see Plugin.LoadCurrentOnWorldScreens)
        /// and cleared the moment the user does anything browsing-like — typing a URL,
        /// clicking a link (NavigateTo with queueItemId=0), GoBack/GoForward, or a
        /// WebView SPA navigation (navTo:). URL string comparison alone is unreliable
        /// because WebView's onLoaded rewrites <c>_url</c> to a post-redirect/canonical
        /// form that drifts from the raw <c>previousWorldUrl</c> the caller has.
        /// </summary>
        public static bool ShouldFollowWorldScreen(string previousWorldUrl)
        {
            // Bound to a queue item and untouched since — definitely follow.
            if (_overlayQueueItemId != 0) return true;
            // Not yet navigated, or sitting on the home/MOTD page — safe to follow.
            if (string.IsNullOrEmpty(_url)) return true;
            if (_url == _homeUrl) return true;
            if (_url == Plugin.MOTD_URL) return true;
            return false;
        }

        /// <summary>
        /// Update the URL bar from a WebView event, but skip if the user has edited
        /// the field since we last set it. Detection works by storing the last value
        /// we wrote and comparing — if the current field value differs, the user is
        /// mid-edit and we leave it alone.
        /// </summary>
        private static void SetUrlFieldIfNotEditing(string url)
        {
            if (_urlField == null || !_useWebView) return;
            // If the user has typed something different from what we last set, they're
            // editing — don't clobber. Otherwise (matches our last write, or first
            // update), it's safe to overwrite.
            if (_lastUrlFieldValue != null && _urlField.value != _lastUrlFieldValue)
                return;
            _urlField.value = url;
            _lastUrlFieldValue = url;
        }

        private static void UpdateBackButton()
        {
            if (_backBtn != null)
            {
                bool canBack = _useWebView && _webView != null && _webView.CanGoBack;
                Theme.SetOn(_backBtn, canBack);
            }
        }

        private static void UpdateForwardButton()
        {
            if (_fwdBtn != null)
            {
                bool canFwd = _useWebView && _webView != null && _webView.CanGoForward;
                Theme.SetOn(_fwdBtn, canFwd);
            }
        }

        // Called after WebView GoBack/GoForward — schedules a re-check after the
        // WebView has had a moment to update its own CanGoBack/CanGoForward state.
        private static void UpdateBackForwardButtons()
        {
            // Immediate update (may still read old state)
            UpdateBackButton();
            UpdateForwardButton();
            // Delayed re-check after WebView processes the navigation
            if (_webView != null)
                _webView.StartCoroutine(DelayedNavButtonUpdate());
        }

        private static System.Collections.IEnumerator DelayedNavButtonUpdate()
        {
            yield return new WaitForSeconds(0.4f);
            UpdateBackButton();
            UpdateForwardButton();
        }

        // ─── WebView ───────────────────────────────────────────────

        private static bool InitWebViewIfNeeded()
        {
            if (_webView != null) return true;
            if (!MOTDWebView.PreloadNativeDLL()) return false;

            // Create the VisualElement that will display the webview texture
            _webViewElement = new VisualElement();
            _webViewElement.name = "WebViewDisplay";
            _webViewElement.style.flexGrow = 1f;
            _webViewElement.style.display = DisplayStyle.None;
            // Texture is sized to match the element's aspect ratio (see GeometryChangedEvent
            // below), so a plain 100%/100% fill leaves no dead space and no stretch/squish.
            _webViewElement.style.backgroundSize = new BackgroundSize(new Length(100f, LengthUnit.Percent), new Length(100f, LengthUnit.Percent));
            // Flip Y: WebView2 bitmap is top-down, Unity texture row 0 is bottom
            _webViewElement.style.scale = new StyleScale(new Scale(new Vector3(1f, -1f, 1f)));

            // Mount the webview element inside the browser host (between the queue
            // panel and the settings panel).
            if (_browserHost != null)
            {
                _browserHost.Clear();
                _browserHost.Add(_webViewElement);
            }

            // Initial viewport — replaced by the GeometryChangedEvent below as soon as
            // the element is laid out, so the texture aspect matches the card.
            int wvWidth = 1920;
            int wvHeight = 1080;
            _lastWebViewWidth = wvWidth;
            _lastWebViewHeight = wvHeight;
            Plugin.Log("WebView initial viewport: " + wvWidth + "x" + wvHeight);

            // Resize the WebView texture whenever the display element's layout changes,
            // so the browser viewport always matches the card aspect ratio AND the
            // texture matches the element's actual on-screen pixel size. The old code
            // pinned the texture to 1080p reference and let UI Toolkit upscale it,
            // which looked fuzzy on 1440p / 4K displays and downscale-fuzzy on small
            // windowed panels. Reading the panel's scaledPixelsPerPoint converts the
            // panel-space rect into real screen pixels, giving (close to) 1:1 sampling.
            // Clamped to [720p, 2160p] so we don't waste GPU on extreme outliers.
            _webViewElement.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                if (_webView == null) return;
                float w = evt.newRect.width;
                float h = evt.newRect.height;
                if (w <= 1f || h <= 1f) return;

                float ppp = 1f;
                if (_webViewElement.panel != null)
                {
                    float p = _webViewElement.panel.scaledPixelsPerPoint;
                    if (p > 0.01f) ppp = p;
                }

                int targetH = Mathf.Clamp(Mathf.RoundToInt(h * ppp), 720, 2160);
                int targetW = Mathf.Clamp(Mathf.RoundToInt(w * ppp), 1280, 3840);

                if (Mathf.Abs(targetW - _lastWebViewWidth) < 16 && Mathf.Abs(targetH - _lastWebViewHeight) < 16)
                    return;
                _lastWebViewWidth = targetW;
                _lastWebViewHeight = targetH;
                _webView.SetSize(targetW, targetH);
            });

            _webView = MOTDWebView.Create(
                _webViewElement,
                wvWidth, wvHeight,
                onLoaded: url =>
                {
                    // Hook is already installed via AddScriptOnLoad below — this is a
                    // no-op fast path for clarity. EvaluateJS at OnLoaded still pushes
                    // the up-to-date volume value into __motdVol after every navigation.

                    Plugin.Log("WebView loaded: " + url);
                    _url = url;
                    SetUrlFieldIfNotEditing(url);
                    InjectAdBlockJS();
                    ApplyWebViewVolume();
                    // Bind the page to its queue item id (if any) BEFORE the media
                    // hook installs — the hook reads window.__motdItemId when it
                    // fires "ended". 0 means "not a queue item, ignore endings."
                    _webView?.EvaluateJS("window.__motdItemId=" + _overlayQueueItemId + ";");
                    InjectMediaHelperJS();
                    ApplyWebViewZoom();
                    UpdateBackForwardButtons();
                },
                onStarted: url =>
                {
                    Plugin.Log("WebView started: " + url);
                    _url = url;
                    SetUrlFieldIfNotEditing(url);
                    UpdateBackForwardButtons();
                },
                onError: err =>
                {
                    Plugin.LogError("WebView error: " + err);
                },
                onJS: msg =>
                {
                    if (msg.StartsWith("videoEnded:"))
                    {
                        if (long.TryParse(msg.Substring(11), out long endedId))
                            Plugin.VideoEnded(endedId);
                    }
                    else if (msg.StartsWith("navTo:"))
                    {
                        // SPA navigation reported from the in-page nav-tracker hook —
                        // see NavTrackerJS. The native plugin only fires onLoaded for
                        // full document loads, so without this the URL bar stayed
                        // stale while clicking around YouTube etc.
                        string newUrl = msg.Substring(6);
                        if (!string.IsNullOrEmpty(newUrl))
                        {
                            _url = newUrl;
                            // SPA navigation breaks the queue-item binding — the
                            // player just clicked away from whatever queue item
                            // they were on. Re-bind window.__motdItemId to 0 so
                            // an "ended" event on this new page can't be mistaken
                            // for the queue item ending.
                            _overlayQueueItemId = 0;
                            _webView?.EvaluateJS("window.__motdItemId=0;");
                            SetUrlFieldIfNotEditing(newUrl);
                            UpdateBackForwardButtons();
                        }
                    }
                }
            );

            // Install the volume hook BEFORE any page script can run. WebView2 honors
            // this for every future navigation, so we no longer race against the page's
            // own player setup — the engine default 1.0 never reaches the speakers.
            _webView?.AddScriptOnLoad(PersistentVolumeHookJS);
            // SPA URL tracker — see NavTrackerJS. Catches history.pushState etc. that
            // the native NavigationStarting/Completed events miss.
            _webView?.AddScriptOnLoad(NavTrackerJS);

            // Try to load any bundled extension (uBlock Origin) into the shared
            // profile. Profile-bound + idempotent, so this is a no-op on the
            // second/subsequent WebView spawn. Logs result via the message queue.
            if (_webView != null)
                MOTDWebView.TryLoadBundledExtensions(_webView);

            return _webView != null;
        }

        private static void EnsureWebViewVisible()
        {
            if (_webViewElement != null)
                _webViewElement.style.display = DisplayStyle.Flex;
        }

        private static void CleanupWebView()
        {
            _useWebView = false;
            if (_webView != null)
            {
                _webView.Cleanup();
                _webView = null;
            }
            if (_webViewElement != null)
            {
                _webViewElement.RemoveFromHierarchy();
                _webViewElement = null;
            }
        }

        // ─── URL Conversion (autoplay/fullscreen embeds) ────────────

        /// <summary>
        /// Converts YouTube, YouTube Music, Twitch, and Spotify URLs into
        /// embeddable autoplay/fullscreen variants for the WebView.
        /// Returns the original URL unchanged if no conversion applies.
        ///
        /// <paramref name="startOffsetSec"/>, when &gt; 0, appends a platform-
        /// appropriate seek param so a late-joining client jumps into the
        /// video where it's actually playing (mid-join sync). Ignored for
        /// platforms with no meaningful seek (Twitch live, Spotify).
        /// </summary>
        public static string ConvertToEmbedUrl(string url, int startOffsetSec = 0)
        {
            if (string.IsNullOrEmpty(url)) return url;
            string lower = url.ToLowerInvariant();

            // ── YouTube watch / short / live links ──
            string ytId = null;
            if (lower.Contains("youtube.com/watch"))
            {
                ytId = ExtractQueryParam(url, "v");
            }
            else if (lower.Contains("youtu.be/"))
            {
                try { ytId = new Uri(url).AbsolutePath.TrimStart('/').Split('?')[0].Split('/')[0]; } catch { }
            }
            else if (lower.Contains("youtube.com/shorts/"))
            {
                try
                {
                    int idx = lower.IndexOf("/shorts/") + 8;
                    ytId = url.Substring(idx).Split('?')[0].Split('/')[0];
                }
                catch { }
            }
            else if (lower.Contains("youtube.com/live/"))
            {
                try
                {
                    int idx = lower.IndexOf("/live/") + 6;
                    ytId = url.Substring(idx).Split('?')[0].Split('/')[0];
                }
                catch { }
            }
            // YouTube Music – music.youtube.com/watch?v=ID
            else if (lower.Contains("music.youtube.com/watch"))
            {
                ytId = ExtractQueryParam(url, "v");
            }

            if (!string.IsNullOrEmpty(ytId))
            {
                // Use the full watch page, NOT the /embed/ URL.
                // The embed player requires an iframe origin and returns error 153 when loaded
                // directly in WebView2. youtube.com/watch works natively in WebView2 (Edge).
                string baseUrl = "https://www.youtube.com/watch?v=" + ytId + "&autoplay=1";
                if (startOffsetSec > 0) baseUrl += "&t=" + startOffsetSec + "s";
                return baseUrl;
            }

            // ── Twitch channels and VODs ──
            if (lower.Contains("twitch.tv"))
            {
                try
                {
                    var uri = new Uri(url);
                    string path = uri.AbsolutePath.TrimStart('/');
                    if (path.StartsWith("videos/"))
                    {
                        string vodId = path.Substring(7).Split('/')[0].Split('?')[0];
                        string vodUrl = "https://player.twitch.tv/?video=" + vodId
                            + "&parent=localhost&autoplay=true&muted=false";
                        // Twitch VOD seek uses HhMmSs (the embed player accepts the same
                        // format as the watch page). Live channels (handled below) can't
                        // be seeked into — joining mid-stream gets the live edge.
                        if (startOffsetSec > 0)
                            vodUrl += "&time=" + FormatHhMmSs(startOffsetSec);
                        return vodUrl;
                    }
                    string channel = path.Split('/')[0];
                    if (!string.IsNullOrEmpty(channel)
                        && channel != "directory" && channel != "settings"
                        && channel != "downloads" && channel != "subscriptions")
                    {
                        return "https://player.twitch.tv/?channel=" + channel
                            + "&parent=localhost&autoplay=true&muted=false";
                    }
                }
                catch { }
            }

            // ── Spotify ──
            if (lower.Contains("open.spotify.com/"))
            {
                try
                {
                    var uri = new Uri(url);
                    string path = uri.AbsolutePath.TrimStart('/');
                    if (path.StartsWith("embed/")) return url;
                    if (path.StartsWith("track/") || path.StartsWith("album/")
                        || path.StartsWith("playlist/") || path.StartsWith("episode/")
                        || path.StartsWith("show/"))
                    {
                        return "https://open.spotify.com/embed/" + path;
                    }
                }
                catch { }
            }

            // ── Direct media files: HTML5 media-fragment seek (#t=Ns) ──
            // Works for <video>/<audio> the browser plays natively from a URL.
            if (startOffsetSec > 0 && (IsDirectVideoUrl(url)))
            {
                // Don't double-append if the caller already supplied a fragment.
                if (url.IndexOf('#') < 0) return url + "#t=" + startOffsetSec;
            }

            return url;
        }

        private static string FormatHhMmSs(int totalSec)
        {
            int h = totalSec / 3600;
            int m = (totalSec % 3600) / 60;
            int s = totalSec % 60;
            return h + "h" + m + "m" + s + "s";
        }

        private static string ExtractQueryParam(string url, string key)
        {
            int q = url.IndexOf('?');
            if (q < 0) return null;
            string queryStr = url.Substring(q + 1);
            string[] pairs = queryStr.Split('&');
            foreach (var pair in pairs)
            {
                int eq = pair.IndexOf('=');
                if (eq > 0 && pair.Substring(0, eq).Equals(key, StringComparison.OrdinalIgnoreCase))
                    return Uri.UnescapeDataString(pair.Substring(eq + 1));
            }
            return null;
        }

        // ─── Ad-Block & Volume JS Injection ─────────────────────────

        internal static readonly string AdBlockJS =
            "(function(){" +
            "if(window.__motdAdBlock)return;" +
            "window.__motdAdBlock=true;" +
            "var s=document.createElement('style');" +
            "s.textContent='" +
            ".ytp-ad-module,.ytp-ad-overlay-container,.video-ads," +
            ".ytd-promoted-sparkles-web-renderer,.ytd-display-ad-renderer," +
            ".ytd-companion-slot-renderer,.ytd-action-companion-ad-renderer," +
            ".ytd-in-feed-ad-layout-renderer,.ytp-ad-text,.ytp-ad-image," +
            "#player-ads,.ytd-merch-shelf-renderer,.ad-container,.ad-banner," +
            "[id^=google_ads],.adsbygoogle," +
            "[data-a-target=video-ad-countdown]," +
            "[data-test-selector=sad-overlay],.stream-display-ad," +
            ".ad-slot,[data-testid=ad-slot]" +
            "{display:none!important;visibility:hidden!important;height:0!important;}';" +
            "document.head.appendChild(s);" +
            "setInterval(function(){" +
            "var skip=document.querySelector('.ytp-ad-skip-button,.ytp-ad-skip-button-modern,.ytp-skip-ad-button');" +
            "if(skip)skip.click();" +
            "var v=document.querySelector('video');" +
            "if(v&&document.querySelector('.ad-showing')){v.currentTime=v.duration||9999;v.playbackRate=16;}" +
            "},300);" +
            "})();";

        public static float EffectiveVolume => _isMuted ? 0f : _globalVolume;

        /// <summary>
        /// The persistent hook script installed once at WebView creation (via
        /// AddScriptToExecuteOnDocumentCreated). It runs before any page JS on
        /// every navigation, so the engine's default 1.0 volume never reaches
        /// the audio output. <see cref="BuildVolumeJS"/> only pushes the value;
        /// the actual clamping is enforced by this hook.
        ///
        /// What it installs:
        ///   • A safe default for window.__motdVol (0) so videos can't play loud
        ///     before the first BuildVolumeJS arrives via EvaluateJS.
        ///   • A getter/setter override on HTMLMediaElement.prototype.volume that
        ///     snaps every write to __motdVol.
        ///   • A play() wrapper that sets the volume immediately before playback.
        ///   • A capture-phase loadstart listener for lazy-loaded players.
        ///   • A MutationObserver as a final safety net.
        /// </summary>
        /// <summary>
        /// SPA navigation tracker. The native WebView2 plugin only fires
        /// CallOnStarted/CallOnLoaded for full-document navigations, so URL changes
        /// driven by history.pushState/replaceState (YouTube video-to-video clicks,
        /// any modern SPA) never reach C# — the URL bar stays stale.
        ///
        /// This hook monkey-patches history.pushState/replaceState and listens for
        /// popstate + hashchange, posting "navTo:&lt;url&gt;" back to C# whenever the
        /// address actually changes. Installed via AddScriptOnLoad so it runs at
        /// document-start, before any page script can shim history itself.
        ///
        /// Guarded by window.__motdNavHook to stay idempotent across persistent
        /// documents (SPA pushState doesn't reload, so the same script wouldn't run
        /// twice — but full navigations get a fresh window and re-install cleanly).
        /// </summary>
        internal const string NavTrackerJS =
            "(function(){" +
            "if(window.__motdNavHook)return;" +
            "window.__motdNavHook=true;" +
            "var last=location.href;" +
            "function send(){" +
            "try{var h=location.href;if(h===last)return;last=h;" +
            "if(window.Unity&&typeof window.Unity.call==='function')" +
            "window.Unity.call('navTo:'+h);}catch(_e){}" +
            "}" +
            "try{var p=history.pushState;history.pushState=function(){" +
            "var r=p.apply(this,arguments);send();return r;};}catch(_e){}" +
            "try{var rp=history.replaceState;history.replaceState=function(){" +
            "var r=rp.apply(this,arguments);send();return r;};}catch(_e){}" +
            "window.addEventListener('popstate',send);" +
            "window.addEventListener('hashchange',send);" +
            // Light safety net for SPAs that route via a custom mechanism — 1Hz poll
            // is imperceptible cost. Real SPAs (YouTube, Twitch) use the history API
            // so this rarely fires, but cheap insurance.
            "setInterval(send,1000);" +
            "})();";

        internal const string PersistentVolumeHookJS =
            "(function(){" +
            "if(window.__motdVolHook)return;" +
            "window.__motdVolHook=true;" +
            // Default to silence until C# pushes a real value. Without this, the
            // setter override would let through the engine default of 1.0 because
            // __motdVol would be undefined.
            "if(window.__motdVol==null)window.__motdVol=0;" +
            "function apply(){try{document.querySelectorAll('video,audio').forEach(function(e){try{e.volume=window.__motdVol;}catch(_e){}});}catch(_e){}}" +
            "try{var p=HTMLMediaElement.prototype;var d=Object.getOwnPropertyDescriptor(p,'volume');" +
            "if(d&&d.set&&d.get){Object.defineProperty(p,'volume',{configurable:true," +
            "get:function(){return d.get.call(this);}," +
            "set:function(v){var o=window.__motdVol;d.set.call(this,(o!=null)?o:v);}});}}catch(_e){}" +
            "try{var op=HTMLMediaElement.prototype.play;HTMLMediaElement.prototype.play=function(){try{this.volume=window.__motdVol;}catch(_e){}return op.apply(this,arguments);};}catch(_e){}" +
            "try{document.addEventListener('loadstart',function(e){var t=e.target;if(t&&(t.tagName==='VIDEO'||t.tagName==='AUDIO')){try{t.volume=window.__motdVol;}catch(_e){}}},true);}catch(_e){}" +
            "try{new MutationObserver(apply).observe(document.body||document.documentElement,{childList:true,subtree:true});}catch(_e){}" +
            "})();";

        /// <summary>
        /// Push a volume value into the page AND install the clamping hooks if they
        /// aren't already in place. The hook setup is normally done once at WebView
        /// creation by <see cref="PersistentVolumeHookJS"/> — but if the native plugin
        /// is older than the C# mod (missing _CWebViewPlugin_AddScriptOnLoad), the
        /// persistent injection silently no-ops and this is the only thing keeping
        /// videos from playing at the engine default 1.0.
        ///
        /// The hook block is guarded by <c>window.__motdVolHook</c>, so it's idempotent
        /// — runs once per page, regardless of how many times BuildVolumeJS is invoked.
        /// </summary>
        internal static string BuildVolumeJS(float volume)
        {
            string volStr = volume.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            return
                "(function(){" +
                "window.__motdVol=" + volStr + ";" +
                "function apply(){try{document.querySelectorAll('video,audio').forEach(function(e){try{e.volume=window.__motdVol;}catch(_e){}});}catch(_e){}}" +
                "apply();" +
                "if(!window.__motdVolHook){" +
                "window.__motdVolHook=true;" +
                // Setter override: every volume write snaps to __motdVol. Without this,
                // a re-render or DOM swap (e.g. chat-notification UI churn that causes
                // YouTube to re-mount its player) lets a fresh element play at 1.0
                // until the next observer tick.
                "try{var p=HTMLMediaElement.prototype;var d=Object.getOwnPropertyDescriptor(p,'volume');" +
                "if(d&&d.set&&d.get){Object.defineProperty(p,'volume',{configurable:true," +
                "get:function(){return d.get.call(this);}," +
                "set:function(v){var o=window.__motdVol;d.set.call(this,(o!=null)?o:v);}});}}catch(_e){}" +
                "try{var op=HTMLMediaElement.prototype.play;HTMLMediaElement.prototype.play=function(){try{this.volume=window.__motdVol;}catch(_e){}return op.apply(this,arguments);};}catch(_e){}" +
                "try{document.addEventListener('loadstart',function(e){var t=e.target;if(t&&(t.tagName==='VIDEO'||t.tagName==='AUDIO')){try{t.volume=window.__motdVol;}catch(_e){}}},true);}catch(_e){}" +
                "try{new MutationObserver(apply).observe(document.body||document.documentElement,{childList:true,subtree:true});}catch(_e){}" +
                "}" +
                "})();";
        }

        private static void InjectAdBlockJS()
        {
            if (_webView == null) return;
            _webView.EvaluateJS(AdBlockJS);
        }

        /// <summary>
        /// Injected on every page load in the overlay WebView.
        /// Listens for the video 'ended' event (fires synchronously before the player
        /// can change src or navigate away) and notifies C# to advance the queue.
        /// A MutationObserver attaches the listener to video elements added after inject.
        /// (YouTube chrome is NOT hidden here — the user is browsing interactively.)
        ///
        /// The "ended" message includes window.__motdItemId so the server can validate
        /// it's still the active queue item before advancing. If __motdItemId is 0
        /// (random page the player navigated to), the hook silently drops the event
        /// — random browsing must not advance the shared queue.
        /// </summary>
        private static void InjectMediaHelperJS()
        {
            if (_webView == null) return;
            _webView.EvaluateJS(
                "(function(){" +
                "if(window.__motdMedia)return;" +
                "window.__motdMedia=true;" +
                // YouTube autoplay-next killer. The autoplay-toggle button in the
                // player chrome controls whether the next recommended video plays
                // when the current one ends. If it's ON, YouTube swaps the player
                // src to the next video within ~1s of 'ended' firing, and our
                // delayed notifyEnded check below incorrectly bails (it sees a
                // video "still playing" and assumes ad→main transition). Click
                // the toggle off as soon as we can find it; the preference then
                // persists via YouTube's PREF cookie, so we don't have to keep
                // watching.
                //
                // Selector + aria-label safety: YouTube periodically renames its
                // class names, so we verify the matched element's aria-label
                // mentions "autoplay" before clicking. Avoids us hitting an
                // unrelated button if .ytp-autonav-toggle-button gets reused for
                // something else in a future YT release.
                //
                // Observer auto-disconnects: once we've successfully toggled the
                // button, or after 30s (player chrome is loaded by then in every
                // case I've seen), we stop watching. Without this, we'd run a
                // querySelector on every DOM mutation forever — YouTube mutates
                // the DOM dozens of times per second during playback, so the
                // ambient cost is non-trivial.
                "var _ytObs=null,_ytKilled=false;" +
                "function killYtAutoplay(){" +
                "if(_ytKilled)return;" +
                "try{var t=document.querySelector('.ytp-autonav-toggle-button');" +
                "if(!t)return;" +
                "var label=(t.getAttribute('aria-label')||'').toLowerCase();" +
                "if(label.indexOf('autoplay')===-1)return;" + // wrong button — bail
                "if(t.getAttribute('aria-checked')==='true'){try{t.click();}catch(_e){}}" +
                "_ytKilled=true;" +
                "if(_ytObs){_ytObs.disconnect();_ytObs=null;}" +
                "}catch(_e){}" +
                "}" +
                "setTimeout(killYtAutoplay,800);" +
                "setTimeout(killYtAutoplay,2500);" +
                "setTimeout(killYtAutoplay,5000);" +
                "try{_ytObs=new MutationObserver(killYtAutoplay);" +
                "_ytObs.observe(document.body||document.documentElement,{childList:true,subtree:true});" +
                "setTimeout(function(){if(_ytObs){_ytObs.disconnect();_ytObs=null;}},30000);" +
                "}catch(_e){}" +
                "var _sent=false;" +
                "function notifyEnded(){" +
                "var id=window.__motdItemId||0;" +
                "if(id===0)return;" + // not a queue item — drop
                // Ad → main transition can fire 'ended' on the ad video; by the time
                // this delayed notify runs, the main video is already playing in the
                // same element. Recheck — but ONLY inside the main player container,
                // because hover-preview loops on YouTube's recommended-videos rail are
                // also <video> elements that report !paused && !ended, and the overlay
                // browse view shows those previews; checking them all would reset the
                // guard for legitimate end-of-video events.
                "var mp=document.querySelector('#movie_player, .html5-video-player');" +
                "if(mp){" +
                "var vids=mp.querySelectorAll('video');" +
                "for(var i=0;i<vids.length;i++){" +
                "var w=vids[i];" +
                "if(w&&!w.paused&&!w.ended&&w.currentTime>0.5&&isFinite(w.duration)&&w.currentTime<w.duration-1){" +
                "_sent=false;return;}}" +
                "}" +
                "if(window.Unity&&typeof window.Unity.call==='function')" +
                "window.Unity.call('videoEnded:'+id);" +
                "}" +
                // onEnded: guard against ads and duplicate signals
                "function onEnded(e){" +
                "var v=e.target;" +
                "if(!v||!isFinite(v.duration)||v.duration<=5)return;" +
                // AdBlock JS fast-forwards ads via playbackRate=16; surviving rate at
                // 'ended' time tells us this was an ad we sped past, not the queued video.
                "if(v.playbackRate>3)return;" +
                // Fallback: YouTube ad markers on the player container.
                "var p=v.closest&&v.closest('.html5-video-player');" +
                "if(p&&(p.classList.contains('ad-showing')||p.classList.contains('ad-interrupting')))return;" +
                "if(document.querySelector('.ad-showing'))return;" +
                "if(_sent)return;" +
                "_sent=true;" +
                "setTimeout(notifyEnded,1500);" +
                "}" +
                // Attach the ended listener once per element
                "function attach(v){" +
                "if(!v||v.__motdBound)return;" +
                "v.__motdBound=true;" +
                "v.addEventListener('ended',onEnded);" +
                "}" +
                // Attach to any video elements already in the DOM
                "document.querySelectorAll('video').forEach(attach);" +
                // Watch for video elements added later (async player init, SPA navigation)
                "new MutationObserver(function(){" +
                "document.querySelectorAll('video').forEach(attach);" +
                "}).observe(document.body||document.documentElement,{childList:true,subtree:true});" +
                "})();"
            );
        }

        private static void ApplyWebViewVolume()
        {
            if (_webView == null) return;
            float vol = _isMuted ? 0f : _globalVolume;
            _webView.EvaluateJS(BuildVolumeJS(vol));
        }

        private static void ApplyWorldScreenVolume()
        {
            float vol = _isMuted ? 0f : _globalVolume;
            MOTDWorldScreen.SetVolume(vol);
        }

        private static void ApplyAllVolumes()
        {
            ApplyWebViewVolume();
            ApplyWorldScreenVolume();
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

        private static void SetScreenCaptureFps(float fps)
        {
            _screenCaptureFps = Mathf.RoundToInt(fps);
            SettingsMoved?.Invoke();
            MOTDWorldScreen.ApplyCaptureFps(_screenCaptureFps);
        }

        private static void SetScreenResolutionScale(float scale)
        {
            _screenResolutionScale = scale;
            SettingsMoved?.Invoke();
            MOTDWorldScreen.ApplyResolutionScale(_screenResolutionScale);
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

            _webView?.SetVisible(!_isMinimized);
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
            if (_webView == null) return;
            string zStr = _zoomLevel.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            _webView.EvaluateJS("document.documentElement.style.zoom='" + zStr + "';");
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
                "The video screens at the rink.",
                () => !_screensDisabled, ToggleScreens);
            AddSliderRow(display, "Screen frame rate",
                "For the screens at the rink. Higher is smoother if your CPU keeps up, lower is steadier on weaker machines.",
                () => (_screenCaptureFps - 30f) / 110f, v => SetScreenCaptureFps(30f + v * 110f),   // 30 to 140
                () => _screenCaptureFps + " fps");
            AddSliderRow(display, "Screen resolution",
                "How sharp the screens at the rink are. Lower leaves the CPU more room to hold the frame rate.",
                () => (_screenResolutionScale - 0.4f) / 0.6f, v => SetScreenResolutionScale(0.4f + v * 0.6f),   // 0.4 to 1.0
                () => Mathf.RoundToInt(1080f * _screenResolutionScale) + "p");

            VisualElement sound = Theme.MakeSection(scroll, "Sound");
            AddSliderRow(sound, "Volume", "For the page and for the screens at the rink.",
                HeardVolume, SetVolume,
                () => Mathf.RoundToInt(HeardVolume() * 100f) + "%");
            AddSwitchRow(sound, "Mute", "No sound from either of them.", () => _isMuted, ToggleMute);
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
            _zoomLevel             = ClientConfig.Zoom;
            _screenCaptureFps      = ClientConfig.CaptureFps;
            _screenResolutionScale = ClientConfig.ScreenResolutionScale;
            _optedOut              = ClientConfig.OptedOut;
            _settingsLoaded        = true;
            Plugin.Log("MOTD settings loaded from ClientMOTD.json.");
        }

        /// <summary>True if the user has disabled the in-world screens locally.</summary>
        public static bool ScreensDisabled
        {
            get { EnsureSettingsLoaded(); return _screensDisabled; }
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
            ClientConfig.SaveSettings(_globalVolume, _isMuted, _screensDisabled, _zoomLevel,
                                      _screenCaptureFps, _screenResolutionScale);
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

            // Note the destination differs by platform. The inline WebView only works on
            // Windows, so other platforms fall back to the Steam overlay browser (handled
            // in ShowConfirmed).
            string destination = MOTDWebView.IsSupportedPlatform()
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
                if (_useWebView && _webView != null)
                    _webView.Reload();
                else if (!string.IsNullOrEmpty(_url))
                    NavigateTo(_url, addToHistory: false);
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

            // Browser host on the right — the WebView element is mounted here by
            // InitWebViewIfNeeded (or the "WebView unavailable" notice).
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

            addRow.Add(Theme.MakeButton("Use current", () =>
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
                AddQueueItemText(_queueNowPlayingBox, current.Username, current.Url, 34);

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
                    AddQueueItemText(info, (i + 1) + ". " + item.Username, item.Url, 28);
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
        /// Who queued something, and where it goes. Both come from another player, so markup
        /// in them is shown and not drawn.
        ///
        /// The address is cut by the character, to about one line. The CSS recipe for that
        /// (NoWrap + overflow:Hidden + textOverflow:Ellipsis) makes the label collapse to
        /// invisible in our Unity build; UI Toolkit's min-width:auto interacts badly with it.
        /// </summary>
        private static void AddQueueItemText(VisualElement parent, string who, string url, int maxChars)
        {
            Label name = Theme.MakeText(who, Theme.TextPrimary);
            Label address = Theme.MakeText(ShortUrl(url, maxChars), Theme.TextMuted);
            name.enableRichText = address.enableRichText = false;
            parent.Add(name);
            parent.Add(address);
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
            return s.Length <= max ? s : s.Substring(0, max - 1) + "…";
        }

        private static void BuildFooter(VisualElement card)
        {
            VisualElement footer = Theme.MakeFooter();
            footer.style.paddingTop = footer.style.paddingBottom = 12f;
            card.Add(footer);

            Button steam = Theme.MakeFooterButton("Steam browser", () =>
            {
                string url = _urlField != null ? _urlField.value.Trim() : _url;
                TryOpenSteamBrowser(url);
                if (!SteamManager.IsInitialized) OpenExternal(url);
            });
            steam.style.marginLeft = 0f;
            footer.Add(steam);

            footer.Add(Theme.MakeFooterButton("My browser", () =>
            {
                string url = _urlField != null ? _urlField.value.Trim() : _url;
                OpenExternal(url);
            }));

            // Rules-acknowledgement notice — any way of dismissing/leaving this MOTD
            // (Got it!, Close, opening an external browser) is treated as the player
            // acknowledging the server rules, so state it where they can't miss it.
            Label rules = Theme.MakeText("Closing this window means you agree to the server rules.", Theme.TextPrimary);
            rules.style.unityTextAlign = TextAnchor.MiddleRight;
            Theme.TakeShare(rules, 1f);
            rules.style.marginLeft = Theme.PAD;
            rules.style.marginRight = Theme.GAP;
            footer.Add(rules);

            footer.Add(Theme.MakeFooterButton("Got it!", Hide, primary: true));
        }

        private static void OpenExternal(string url)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(url)) url = _url;
                if (string.IsNullOrWhiteSpace(url)) return; // nothing to open
                if (!url.StartsWith("http")) url = "https://" + url;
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
    /// MOTDUI.Show internally falls back to the Steam overlay on non-Windows, so
    /// pressing it on Linux is safe: it never tries to load WebView.dll.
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

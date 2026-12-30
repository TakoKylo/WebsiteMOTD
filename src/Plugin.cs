using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// A single item in the shared world-screen queue.
    /// </summary>
    public class QueueItem
    {
        public ulong ClientId;
        public string Username;
        public string Url;
        public List<ulong> VoteSkippers = new List<ulong>();

        /// <summary>
        /// Monotonically increasing, server-assigned identifier. Stable for the
        /// lifetime of the item (assigned at add, never changes). Used as the
        /// dedupe key for client→server remove requests so they target a specific
        /// item even if its queue position has shifted in between.
        /// </summary>
        public long Id;
    }

    public class Plugin : IPuckPlugin
    {
        public static string MOD_NAME = "WebsiteMOTD";
        public static string MOD_VERSION = "1.5.0";

        private Harmony _harmony;

        /// <summary>
        /// The URL shown in the MOTD overlay when clients connect.
        /// On a dedicated server this is overwritten from ServerConfig
        /// at setup time; on clients the server pushes the value via
        /// the MOTD message and it's updated then.
        /// </summary>
        public static string MOTD_URL = "https://poncepuck.net/motd/";

        private static string MESSAGE_CHANNEL = "motd-webpage";
        private static string SCREEN_CHANNEL = "motd-screen";

        // ─── Queue State (server-authoritative, mirrored on clients) ───
        // Server holds the source of truth in _queue / _current.
        // Clients receive periodic broadcasts and cache the same list for UI display.
        private static readonly List<QueueItem> _queue = new List<QueueItem>();
        private static QueueItem _current;
        private static long _nextItemId;           // server-side monotonic source for QueueItem.Id

        // ─── Server-side queue limits (defensive against spam/DoS) ─────
        private const int MaxQueueLength = 50;          // total items across all players
        private const int MaxPerPlayer = 5;             // including the currently-playing one
        private const int MaxUrlLength = 2000;          // characters
        private const float AddCooldownSeconds = 1f;    // per-client add throttle

        // Per-client add cooldown timestamps (server-only). unscaledTimeAsDouble — *not*
        // float: after ~24-48 h of process uptime the float form loses sub-second
        // precision on long-running dedicated servers.
        private static readonly Dictionary<ulong, double> _lastAddTimeUT = new Dictionary<ulong, double>();

        // Per-client throttle for the cheaper non-add actions (vote/remove/veto/ended).
        // Without this a misbehaving client can spam vote toggles thousands of times
        // per second; each toggle triggers ServerBroadcastVoteUpdate → broadcasts to
        // every peer, which is a viable amplification DoS even with a single client.
        // Tighter window than AddCooldownSeconds because these are normal-flow actions
        // (a player clicking "skip" or removing items) — 4 per second per client is
        // plenty for real use, well below abuse rate.
        private const float ActionCooldownSeconds = 0.25f;
        private static readonly Dictionary<ulong, double> _lastActionTimeUT = new Dictionary<ulong, double>();

        /// <summary>
        /// Returns true if the client may perform a non-add queue action right now,
        /// updating the per-client timestamp. Returns false if the cooldown is active —
        /// caller should drop the message silently (no err: roundtrip, which would
        /// itself amplify a spam attempt).
        /// </summary>
        private static bool ServerAllowAction(ulong clientId)
        {
            double nowUT = Time.unscaledTimeAsDouble;
            if (_lastActionTimeUT.TryGetValue(clientId, out double lastUT)
                && nowUT - lastUT < ActionCooldownSeconds)
                return false;
            _lastActionTimeUT[clientId] = nowUT;
            return true;
        }

        // Server config flags received by clients (default: all enabled)
        private static bool _serverScreensEnabled = true;
        private static bool _serverQueueEnabled = true;
        // Guards the once-per-host-session load of ServerMOTD.json on a listen
        // host (see ApplyHostServerConfigOnce). Reset in Teardown so leaving and
        // re-hosting re-reads the file.
        private static bool _hostServerConfigApplied;

        // Browse-row buttons ("Name|URL" strings). On the server this is the
        // loaded ServerConfig list; on clients it's whatever the server synced via
        // the queue-state header. Defaults to YouTube + Twitch so the row is never
        // empty (pre-sync, or against an older server that doesn't send the list).
        private static List<string> _browseLinks = ServerConfig.DefaultBrowseLinks();

        /// <summary>
        /// Whether the server allows the queue system (readable by UI). The cinema's screen
        /// shows the queue, so there it is always on, whatever the server's settings say.
        /// </summary>
        public static bool IsQueueEnabled => _serverQueueEnabled || Cinema.IsOn;

        /// <summary>Browse-row buttons ("Name|URL", server-defined, synced). Never empty.</summary>
        public static IReadOnlyList<string> BrowseLinks =>
            (_browseLinks != null && _browseLinks.Count > 0)
                ? _browseLinks
                : ServerConfig.DefaultBrowseLinks();

        /// <summary>Read-only snapshot for the UI.</summary>
        public static IReadOnlyList<QueueItem> Queue => _queue;
        public static QueueItem Current => _current;

        /// <summary>Fires whenever the queue state changes (client or server).</summary>
        public static event Action OnQueueChanged;

        /// <summary>Something has become known about an item: how it is called, or how long it goes on.</summary>
        internal static void QueueHasNews() => OnQueueChanged?.Invoke();

        private static bool _isSetup = false;

        public bool OnEnable()
        {
            Log("Enabling v" + MOD_VERSION + "...");
            try
            {
                _harmony = new Harmony("WebsiteMOTD");
                _harmony.PatchAll();
                Log("Harmony patches applied.");

                Setup();
                Log("Enabled!");
                return true;
            }
            catch (Exception ex)
            {
                LogError("Failed to enable: " + ex);
                return false;
            }
        }

        public bool OnDisable()
        {
            try
            {
                Log("Disabling...");
                _harmony?.UnpatchSelf();
                Teardown();
                Log("Disabled!");
                return true;
            }
            catch (Exception ex)
            {
                LogError("Failed to disable: " + ex);
                return false;
            }
        }

        // ─── Setup / Teardown ────────────────────────────────────────

        // Set once when the network half of Setup has wired callbacks. Used as a
        // guard for the retry path so we don't double-register if Setup runs
        // again after NetworkManager becomes available.
        private static bool _networkSetupDone;

        // Spawned only when Setup runs while NetworkManager isn't available yet.
        // Polls each frame and finishes the network half once NM appears.
        private static MOTDSetupRetrier _setupRetrier;

        // Plugin instance pointer for the retrier — needed because Setup is
        // an instance method but the retrier is a separate MonoBehaviour.
        private static Plugin _activeInstance;

        // Server-only periodic work pump (drift heartbeat + per-item deadline
        // safety net). Lives as long as the plugin is enabled; self-checks
        // IsServer each Update so it's a no-op on pure clients.
        private static MOTDServerTicker _serverTicker;

        private void Setup()
        {
            _activeInstance = this;
            if (_isSetup) return;
            _isSetup = true;

            // Dedicated servers load + apply their config now. Listen-server hosts
            // defer this to ApplyHostServerConfigOnce() (fired when hosting starts)
            // so a pure client never creates a stray ServerMOTD.json. The role
            // isn't known yet for listen hosts at Setup() time anyway.
            if (IsDedicatedServer())
            {
                ServerConfig.Load();
                _serverScreensEnabled = ServerConfig.ScreensEnabled;
                _serverQueueEnabled   = ServerConfig.QueueEnabled;
                _browseLinks          = ServerConfig.BrowseLinks;
                MOTD_URL              = ServerConfig.MotdUrl;
            }
            else if (!IsHeadless())
            {
                // Evaluate the WebView crash-safety gate first: detects a prior-session
                // crash (safe-mode), checks the WebView2 runtime, and hooks clean-quit
                // sentinel clearing — before anything tries to spawn a WebView.
                WebViewGate.Initialize();

                // Load client config eagerly. Without this, screens spawned by
                // LoadCurrentOnWorldScreens (triggered by the MOTD/state message
                // on connect, before any user interaction) would ignore the saved
                // screens_disabled / volume / muted preferences until the user
                // first opens the overlay.
                MOTDUI.EnsureSettingsLoaded();
                // Ctrl+F2 toggles the overlay. Spawn the poller on clients only —
                // dedicated servers don't render UI. The poller itself is
                // cross-platform; on Linux pressing it brings up the queue without
                // touching the Windows-only WebView native plugin.
                MOTDUI.EnableHotkeys();

                // If OpenWorldPracticeMod is loaded, hand it a button that opens
                // MOTD from inside OWP's welcome panel. The OnMessageReceived
                // join path also suppresses the auto-overlay when this bridge
                // is present, so the user gets one welcome surface — OWP's —
                // with the MOTD entry point inside it. Idempotent + lazy: the
                // call no-ops cleanly when OWP isn't loaded.
                OWPUIBridge.TryRegisterWelcomeButton(() => MOTDUI.Show(MOTD_URL));
            }

            Cinema.Start();

            TrySetupNetwork();
        }

        /// <summary>
        /// Idempotent network-setup step. Registers connection callbacks and the
        /// initial messaging handler once NetworkManager is available. If NM is
        /// still null, spawns a one-shot poller that retries each frame — so a
        /// plugin enabled before Unity's network bootstrap completes still
        /// finishes wiring up on its own instead of staying half-initialized.
        /// </summary>
        internal static void TrySetupNetwork()
        {
            if (_networkSetupDone) return;
            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                EnsureSetupRetrier();
                return;
            }

            nm.OnClientConnectedCallback    += _activeInstance.OnClientConnected;
            nm.OnClientDisconnectCallback   += _activeInstance.OnClientDisconnected;

            if (nm.IsConnectedClient || nm.IsServer)
            {
                _activeInstance.InitializeMessaging();
                // Switched on in the middle of a game: the server greets only those who connect.
                if (!nm.IsServer) Cinema.AskWhatIsOn();
            }

            // Ticker drives the drift-heartbeat broadcast and the per-item
            // max-duration safety net. Cheap to keep running on clients (it
            // self-checks IsServer every Update and bails), so we spawn it
            // unconditionally to cover the listen-server case where the local
            // peer transitions into being the server after creating a lobby.
            EnsureServerTicker();

            _networkSetupDone = true;
            DestroySetupRetrier();
            Log("Network setup complete.");
        }

        private static void EnsureSetupRetrier()
        {
            if (_setupRetrier != null) return;
            try
            {
                var go = new GameObject("MOTD_SetupRetrier");
                go.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(go);
                _setupRetrier = go.AddComponent<MOTDSetupRetrier>();
                Log("NetworkManager not available yet — retrier spawned, will complete setup when it appears.");
            }
            catch (Exception ex) { LogError("EnsureSetupRetrier failed: " + ex.Message); }
        }

        private static void DestroySetupRetrier()
        {
            if (_setupRetrier == null) return;
            try { UnityEngine.Object.Destroy(_setupRetrier.gameObject); }
            catch (Exception ex) { LogError("DestroySetupRetrier failed: " + ex.Message); }
            _setupRetrier = null;
        }

        private static void EnsureServerTicker()
        {
            if (_serverTicker != null) return;
            try
            {
                var go = new GameObject("MOTD_ServerTicker");
                go.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(go);
                _serverTicker = go.AddComponent<MOTDServerTicker>();
            }
            catch (Exception ex) { LogError("EnsureServerTicker failed: " + ex.Message); }
        }

        private static void DestroyServerTicker()
        {
            if (_serverTicker == null) return;
            try { UnityEngine.Object.Destroy(_serverTicker.gameObject); }
            catch (Exception ex) { LogError("DestroyServerTicker failed: " + ex.Message); }
            _serverTicker = null;
        }

        private void Teardown()
        {
            // First, while the network and the queue are still there: a running cinema
            // goes back to hockey.
            Cinema.Stop();

            _isSetup = false;
            _networkSetupDone = false;
            _messagingInitialized = false;
            DestroySetupRetrier();
            DestroyServerTicker();
            _queue.Clear();
            _current = null;
            QueueSync.Reset();
            _nextItemId = 0;
            _lastAddTimeUT.Clear();
            _lastActionTimeUT.Clear();
            _serverScreensEnabled = true;
            _serverQueueEnabled = true;
            _hostServerConfigApplied = false;

            var nm = NetworkManager.Singleton;
            if (nm != null)
            {
                nm.OnClientConnectedCallback -= OnClientConnected;
                nm.OnClientDisconnectCallback -= OnClientDisconnected;

                try
                {
                    nm.CustomMessagingManager?.UnregisterNamedMessageHandler(MESSAGE_CHANNEL);
                    nm.CustomMessagingManager?.UnregisterNamedMessageHandler(SCREEN_CHANNEL);
                }
                catch { }
            }

            if (!IsHeadless())
            {
                MOTDUI.DisableHotkeys();
                MOTDUI.Hide();
                MOTDWorldScreen.DestroyScreens();
            }

            // Drop the reflective OWP bridge cache so a re-enable cycle re-resolves
            // it cleanly (defends against OWP being reloaded between sessions).
            TheatreVideoScreenBridge.ResetCachedState();
            OWPUIBridge.ResetCachedState();

            // Plugin disable is a clean shutdown of the WebView: clear the crash
            // sentinel + quit hook so it isn't mistaken for a crash, and let a
            // re-enable re-evaluate the gate from scratch.
            WebViewGate.OnPluginTeardown();

            OnQueueChanged?.Invoke();
        }

        // ─── Connection callbacks ────────────────────────────────────

        private void OnClientConnected(ulong clientId)
        {
            Log("Client " + clientId + " connected.");
            InitializeMessaging();

            var nm = NetworkManager.Singleton;

            // Let the local player know (once) if the in-game browser is off — e.g.
            // safe-mode after a crash or a missing WebView2 runtime — so the Steam
            // overlay fallback isn't a silent surprise.
            if (nm != null && clientId == nm.LocalClientId && !IsHeadless())
                WebViewGate.NotifyDisabledOnce(onConnect: true);

            if (nm != null && nm.IsServer)
            {
                // Listen host: pull in config/ServerMOTD.json before we tell any
                // client (including ourselves) what the config is. Must run first
                // so SendMOTDToClient reflects the loaded url/flags.
                ApplyHostServerConfigOnce();
                SendMOTDToClient(clientId);
                Cinema.ServerGreet(clientId);
                // Send current queue state to the newcomer
                ServerSendQueueState(clientId);
            }
        }

        /// <summary>
        /// Listen-server host: read config/ServerMOTD.json (created seeded with
        /// screens+queue ON on first host) and apply it to the live server flags +
        /// MOTD URL, so a locally-hosted lobby honours the same settings a
        /// dedicated server would. Dedicated servers already did this at Setup().
        /// Runs once per host session — Teardown resets the guard so a re-host
        /// re-reads the file (picking up edits made since).
        ///
        /// Driven from TWO places: <see cref="OnClientConnected"/> (so config is
        /// loaded before the first client is told about it) AND the per-frame
        /// server ticker (so a SOLO listen host still applies config even when its
        /// own connect event fired before our callback was registered, and no
        /// remote client ever joins to trigger it). Idempotent via the guard.
        /// </summary>
        internal static void ApplyHostServerConfigOnce()
        {
            if (_hostServerConfigApplied) return;
            if (IsDedicatedServer()) return; // handled in Setup()
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            _hostServerConfigApplied = true;

            // Reload (not Load) so edits between host sessions apply without a
            // full game restart.
            ServerConfig.Reload(hostDefaults: true);
            _serverScreensEnabled = ServerConfig.ScreensEnabled;
            _serverQueueEnabled   = ServerConfig.QueueEnabled;
            _browseLinks          = ServerConfig.BrowseLinks;
            if (!string.IsNullOrWhiteSpace(ServerConfig.MotdUrl))
                MOTD_URL = ServerConfig.MotdUrl;
            Cinema.Offer(ServerConfig.CinemaEnabled);
            Log("Listen host applied ServerMOTD.json (screens=" + _serverScreensEnabled
                + ", queue=" + _serverQueueEnabled
                + ", browse_links=" + (_browseLinks?.Count ?? 0)
                + ", motd_url=" + MOTD_URL + ").");

            // Any clients that connected before this ran got the default config;
            // push the freshly-loaded state so they catch up. No-op if we're solo.
            ServerBroadcastQueueState();
        }

        private void OnClientDisconnected(ulong clientId)
        {
            var nm = NetworkManager.Singleton;

            // SERVER: remove disconnected client's items and votes
            if (nm != null && nm.IsServer)
            {
                bool changed = false;

                // Drop their cooldown entries so a reconnected client doesn't
                // get blocked by their previous session's timestamps.
                _lastAddTimeUT.Remove(clientId);
                _lastActionTimeUT.Remove(clientId);
                Cinema.ServerForget(clientId);
                QueueSync.ServerForget(clientId);

                // Remove their queued items
                for (int i = _queue.Count - 1; i >= 0; i--)
                {
                    if (_queue[i].ClientId == clientId)
                    {
                        _queue.RemoveAt(i);
                        changed = true;
                    }
                }

                // Remove their vote from current
                if (_current != null && _current.VoteSkippers.Remove(clientId))
                    changed = true;

                // If current item belongs to the disconnected client, advance
                if (_current != null && _current.ClientId == clientId)
                {
                    Log("Current item owner (client " + clientId + ") disconnected, advancing.");
                    ServerPlayNext();
                    changed = true;
                }

                if (changed)
                {
                    ServerBroadcastQueueState();
                    ServerCheckVoteSkip();
                }
            }

            if (nm != null && clientId == nm.LocalClientId)
            {
                Log("Local client disconnected, cleaning up.");
                _messagingInitialized = false;
                _queue.Clear();
                _current = null;
                QueueSync.Reset();
                Cinema.Disconnected();
                OnQueueChanged?.Invoke();

                if (!IsHeadless())
                {
                    MOTDUI.Hide();
                    // Hands the OpenWorld theatre back to OWP's showcase video, too.
                    // Whatever was playing would go on in the menu.
                    MOTDWorldScreen.DestroyScreens();
                }
            }
        }

        // ─── Messaging ──────────────────────────────────────────────

        private static bool _messagingInitialized = false;

        private void InitializeMessaging()
        {
            if (_messagingInitialized) return;

            var nm = NetworkManager.Singleton;
            if (nm?.CustomMessagingManager == null)
            {
                LogError("Cannot initialize messaging: CustomMessagingManager is null.");
                return;
            }

            try { nm.CustomMessagingManager.UnregisterNamedMessageHandler(MESSAGE_CHANNEL); } catch { }
            try { nm.CustomMessagingManager.UnregisterNamedMessageHandler(SCREEN_CHANNEL); } catch { }

            nm.CustomMessagingManager.RegisterNamedMessageHandler(MESSAGE_CHANNEL, OnMessageReceived);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(SCREEN_CHANNEL, OnScreenMessage);
            _messagingInitialized = true;
            Log("Messaging initialized.");
        }

        /// <summary>SERVER → CLIENT: send the MOTD URL + server config flags.</summary>
        private void SendMOTDToClient(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (nm?.CustomMessagingManager == null) return;

            // Read from the cached statics rather than ServerConfig directly.
            // ServerConfig.Load() only runs on dedicated servers — on a listen-server
            // host its _data is the class default (screens_enabled=false, queue_enabled=false)
            // so reading from it would tell the host's own client "queue disabled" and
            // disable the queue feature on listen lobbies entirely.
            // Setup() seeds the statics from ServerConfig on dedicated; on listen
            // servers they keep the class-level true defaults.
            byte flags = 0;
            if (_serverScreensEnabled) flags |= 0x01;
            if (IsQueueEnabled)        flags |= 0x02;

            byte[] urlBytes = Encoding.UTF8.GetBytes(MOTD_URL);
            int size = sizeof(uint) + urlBytes.Length + 1;

            // uint length prefix (not ushort): the per-message ushort cap was
            // 65535 bytes, which is fine for a single URL but breaks once the
            // same framing is used by the queue-state channel where a full
            // queue easily exceeds 64 KiB. uint here matches the screen
            // channel framing so both ends stay consistent.
            using (var writer = new FastBufferWriter(size, Allocator.Temp))
            {
                writer.WriteValueSafe((uint)urlBytes.Length);
                writer.WriteBytesSafe(urlBytes);
                writer.WriteValueSafe(flags);

                nm.CustomMessagingManager.SendNamedMessage(
                    MESSAGE_CHANNEL, clientId, writer,
                    NetworkDelivery.ReliableFragmentedSequenced);
            }

            Log("Sent MOTD URL to client " + clientId + " (screens=" + _serverScreensEnabled + ", queue=" + _serverQueueEnabled + ").");
        }

        /// <summary>CLIENT: received the MOTD URL + server config from the server.</summary>
        private static void OnMessageReceived(ulong senderClientId, FastBufferReader reader)
        {
            try
            {
                reader.ReadValueSafe(out uint len);

                // Validate the length prefix against what actually arrived BEFORE
                // allocating. ReadBytesSafe would refuse an over-long read, but by
                // then the allocation has already happened — a 4-byte prefix of
                // 0xFFFFFFFF in an otherwise tiny packet asks for a 4 GiB array
                // and stalls or OOMs the process before any bounds check runs.
                int remaining = reader.Length - reader.Position;
                if (len > (uint)remaining)
                {
                    LogError("Ignoring malformed MOTD message from " + senderClientId
                        + ": claims " + len + " bytes but only " + remaining + " are present.");
                    return;
                }

                byte[] urlBytes = new byte[len];
                reader.ReadBytesSafe(ref urlBytes, (int)len);

                // Read server config flags (backwards-compatible: if missing, defaults to all-enabled)
                bool screensEnabled = true;
                bool queueEnabled = true;
                try
                {
                    reader.ReadValueSafe(out byte flags);
                    screensEnabled = (flags & 0x01) != 0;
                    queueEnabled   = (flags & 0x02) != 0;
                }
                catch { }

                // Apply server's config on the client side
                _serverScreensEnabled = screensEnabled;
                _serverQueueEnabled = queueEnabled;

                string url = Encoding.UTF8.GetString(urlBytes);
                Log("Received MOTD URL: " + url + " (screens=" + screensEnabled + ", queue=" + queueEnabled + ")");

                // Cache the server's URL so /web (no arg) opens the right page.
                if (!string.IsNullOrWhiteSpace(url))
                    MOTD_URL = url;

                if (!IsHeadless())
                {
                    // Suppress the auto-overlay when the player has opted out ("Deny &
                    // opt out" on the dialog) OR when OpenWorldPracticeMod is loaded — OWP's
                    // welcome panel pops on join and hosts a "MOTD" button (registered
                    // from Plugin.Setup via OWPUIBridge), so two stacked overlays would
                    // be redundant. Ctrl+F2 / chat /web / /motd still open the overlay
                    // normally — this only changes the unsolicited-on-join behaviour.
                    if (!MOTDUI.IsOptedOut && !OWPUIBridge.ApiPresent)
                        MOTDUI.Show(url);
                    // Always call LoadCurrentOnWorldScreens — it handles the
                    // server-enabled, theatre-claim, AND opt-out paths internally, so
                    // OpenWorld's TheatreVideoScreen still gets content when the server
                    // has level screens disabled, and opted-out clients get nothing.
                    LoadCurrentOnWorldScreens();
                }
            }
            catch (Exception ex)
            {
                LogError("Failed to process MOTD message: " + ex);
            }
        }

        // ─── Public Queue API (called from UI / chat commands) ─────

        /// <summary>Add a URL to the shared queue on behalf of the local player.</summary>
        public static void AddToQueue(string url)
        {
            // Surface a visible error when the queue is server-disabled — otherwise
            // /q chat commands and the queue-panel button would silently no-op. Chat
            // is the universal fallback since the panel itself is hidden when the
            // server has the queue off.
            if (!IsQueueEnabled)
            {
                if (!IsHeadless())
                {
                    LocalChat("The server has the queue disabled.");
                    MOTDUI.ShowQueueError("The server has the queue disabled.");
                }
                return;
            }
            if (string.IsNullOrWhiteSpace(url)) return;
            url = url.Trim();
            if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                url = "https://" + url;

            var nm = NetworkManager.Singleton;
            if (nm?.CustomMessagingManager == null) return;

            if (nm.IsServer)
            {
                ServerAddItem(nm.LocalClientId, GetLocalUsername(), url);
            }
            else
            {
                // Include the local username (base64 to avoid the '|' delimiter
                // colliding with usernames that contain it). The server still
                // prefers PlayerRegistry's view, but uses this as a fallback when
                // the player object hasn't been populated yet — without it, a
                // /q issued during the first frames after join would bake the
                // generic "Player <id>" fallback into the queue permanently.
                SendScreenMsg("add:" + B64(GetLocalUsername()) + "|" + url);
            }
        }

        /// <summary>
        /// Toggle vote-skip on the currently playing item. The current item's id is
        /// captured at click time and bundled in the message; the server validates
        /// the id still matches _current.Id when the message arrives, so a vote
        /// can't accidentally target a different item that advanced into "current"
        /// during the network round-trip.
        /// </summary>
        public static void ToggleVoteSkip()
        {
            if (_current == null) return;
            long targetId = _current.Id;

            var nm = NetworkManager.Singleton;
            if (nm?.CustomMessagingManager == null) return;

            if (nm.IsServer)
                ServerHandleVote(nm.LocalClientId, targetId);
            else
                SendScreenMsg("vote:" + targetId);
        }

        /// <summary>True if the local client queued the currently playing item.</summary>
        public static bool IsLocalOwnerOfCurrent()
        {
            if (_current == null) return false;
            var nm = NetworkManager.Singleton;
            if (nm == null) return false;
            return _current.ClientId == nm.LocalClientId;
        }

        /// <summary>
        /// Owner-only skip: the player who queued the current item can drop it
        /// without waiting on votes. No-op for non-owners. Item id captured at
        /// click time and validated server-side to prevent a stale veto from
        /// dropping a different item that advanced during the round-trip.
        /// </summary>
        public static void OwnerVetoCurrent()
        {
            if (_current == null) return;
            long targetId = _current.Id;

            var nm = NetworkManager.Singleton;
            if (nm?.CustomMessagingManager == null) return;
            if (!IsLocalOwnerOfCurrent()) return;

            if (nm.IsServer)
                ServerOwnerVeto(nm.LocalClientId, targetId);
            else
                SendScreenMsg("veto:" + targetId);
        }

        /// <summary>
        /// Admin-only force-skip: server admins (per Puck's AdminLevel) can
        /// advance the queue past any item without votes or owner consent.
        /// Same id-validation pattern as owner-veto so a stale fskip doesn't
        /// drop a different item that advanced during the round-trip.
        /// No-op when the local player isn't an admin — UI hides the button
        /// in that case too, but the server enforces independently.
        /// </summary>
        public static void AdminForceSkip()
        {
            if (_current == null) return;
            long targetId = _current.Id;

            var nm = NetworkManager.Singleton;
            if (nm?.CustomMessagingManager == null) return;
            if (!IsLocalClientAdmin()) return;

            if (nm.IsServer)
                ServerAdminForceSkip(nm.LocalClientId, targetId);
            else
                SendScreenMsg("fskip:" + targetId);
        }

        /// <summary>True if the local player has Puck admin (AdminLevel &gt; 0).</summary>
        public static bool IsLocalClientAdmin()
        {
            try
            {
                var nm = NetworkManager.Singleton;
                if (nm == null) return false;
                return IsClientAdmin(nm.LocalClientId);
            }
            catch { return false; }
        }

        /// <summary>
        /// Resolve a connected client's admin status via PlayerRegistry. The game has
        /// two kinds: IsServerAdmin for whoever is in the server's
        /// admin_steam_ids.json, and AdminLevel for Puck's own moderators. Both are
        /// server-authoritative and synced to all clients, so this returns the
        /// right answer on both sides.
        /// </summary>
        private static bool IsClientAdmin(ulong clientId)
        {
            try
            {
                // Listen-server host is implicit admin: if you're hosting the
                // lobby (IsHost = IsServer && IsClient), you already control
                // every server-authoritative action MOTD exposes. Making you
                // additionally edit admin_steam_ids.json to wield moderation
                // is friction without security. Dedicated servers are NOT
                // covered by this — IsHost is false there, no player exists
                // for the server's localClientId anyway, so it falls through
                // to the checks below (returns false on the null player).
                var nm = NetworkManager.Singleton;
                if (nm != null && nm.IsHost && clientId == nm.LocalClientId)
                    return true;

                var player = PlayerRegistry.GetPlayerByClientId(clientId);
                return player != null && (player.IsServerAdmin || player.AdminLevel > 0);
            }
            catch { return false; }
        }

        /// <summary>
        /// Remove one of your queued items by its server-assigned id (see
        /// <see cref="QueueItem.Id"/>). Id is stable across the item's lifetime,
        /// so this targets the right item even if the queue has shifted between
        /// when the UI rendered and when the request arrives.
        /// </summary>
        public static void RemoveFromQueue(long itemId)
        {
            var nm = NetworkManager.Singleton;
            if (nm?.CustomMessagingManager == null) return;

            if (nm.IsServer)
                ServerRemoveItem(nm.LocalClientId, itemId);
            else
                SendScreenMsg("remove:" + itemId);
        }

        public static bool HasLocalVotedSkip()
        {
            if (_current == null) return false;
            var nm = NetworkManager.Singleton;
            if (nm == null) return false;
            return _current.VoteSkippers.Contains(nm.LocalClientId);
        }

        public static int GetVoteSkipThreshold()
        {
            try
            {
                var nm = NetworkManager.Singleton;
                if (nm == null) return 1;
                // Majority of connected clients (server counts too). This runs on
                // clients too (for the vote-bar label, every queue-panel refresh), so
                // wrap it: some Netcode versions throw NotServerException reading
                // ConnectedClientsIds off-server, and an unguarded throw here would
                // bubble out of RefreshQueuePanel. The server stays authoritative on
                // the real threshold regardless of what the client label shows.
                int total = nm.ConnectedClientsIds.Count;
                return Mathf.Max(1, (total / 2) + 1);
            }
            catch { return 1; }
        }

        /// <summary>
        /// Server: the players have reported that an item is over, or, with a reason, that nobody
        /// can see it. See <see cref="QueueSync"/>.
        /// </summary>
        internal static void ServerSkip(long itemId, string why)
        {
            if (_current == null || _current.Id != itemId) return;
            Log("Item " + itemId + (why == null ? " is over." : " can't be shown (" + why + ")."));
            if (why != null)
                SendQueueError(_current.ClientId, (QueueTitles.Of(_current.Url) ?? _current.Url) + " was skipped: " + QueueSync.Explain(why) + ".");
            ServerPlayNext();
        }

        // ─── Screen message transport ───────────────────────────────

        internal static void SendScreenMsg(string msg)
        {
            var nm = NetworkManager.Singleton;
            if (nm?.CustomMessagingManager == null) return;

            byte[] msgBytes = Encoding.UTF8.GetBytes(msg);
            using (var writer = new FastBufferWriter(sizeof(uint) + msgBytes.Length, Allocator.Temp))
            {
                writer.WriteValueSafe((uint)msgBytes.Length);
                writer.WriteBytesSafe(msgBytes);
                // Fragmented, matching the server->client direction. Plain
                // ReliableSequenced caps a message at NonFragmentedMessageMaxSize,
                // which leaves roughly 1276 bytes once Netcode's own header, the
                // named-message hash and our length prefix are subtracted — so a
                // player queueing a long URL (~1240+ chars, and nothing clamps it
                // client-side) got an OverflowException thrown straight out of the
                // chat-command Harmony prefix instead of a queued video.
                nm.CustomMessagingManager.SendNamedMessage(
                    SCREEN_CHANNEL, NetworkManager.ServerClientId,
                    writer, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        internal static void BroadcastScreenMsg(string msg)
        {
            var nm = NetworkManager.Singleton;
            if (nm?.CustomMessagingManager == null || !nm.IsServer) return;

            byte[] msgBytes = Encoding.UTF8.GetBytes(msg);
            ulong localId = nm.LocalClientId;
            foreach (ulong clientId in nm.ConnectedClientsIds)
            {
                // Skip the local client — the host already has the source-of-truth
                // state and gets notified directly via OnQueueChanged. Sending
                // through Netcode just bounces back to ourselves, allocates a
                // FastBufferWriter for nothing, and the receive handler ignores
                // it anyway (the "state:" branch only runs on non-server clients).
                if (clientId == localId) continue;
                SendScreenMsgToInternal(clientId, msgBytes);
            }
        }

        internal static void SendScreenMsgTo(ulong clientId, string msg)
        {
            var nm = NetworkManager.Singleton;
            if (nm?.CustomMessagingManager == null) return;
            byte[] msgBytes = Encoding.UTF8.GetBytes(msg);
            SendScreenMsgToInternal(clientId, msgBytes);
        }

        private static void SendScreenMsgToInternal(ulong clientId, byte[] msgBytes)
        {
            var nm = NetworkManager.Singleton;
            if (nm?.CustomMessagingManager == null) return;

            // uint length prefix: a fully populated queue (MaxQueueLength items
            // × ~2 KB URLs, base64-bloated) easily exceeds 64 KiB. The old
            // ushort cast silently wrapped the length on the wire, leaving
            // receivers parsing a truncated state and silently diverging from
            // the server's authoritative view. uint avoids that ceiling.
            using (var writer = new FastBufferWriter(sizeof(uint) + msgBytes.Length, Allocator.Temp))
            {
                writer.WriteValueSafe((uint)msgBytes.Length);
                writer.WriteBytesSafe(msgBytes);
                nm.CustomMessagingManager.SendNamedMessage(
                    SCREEN_CHANNEL, clientId,
                    writer, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        private static void OnScreenMessage(ulong senderClientId, FastBufferReader reader)
        {
            try
            {
                reader.ReadValueSafe(out uint len);

                // Same guard as OnMessageReceived, and it matters more here: this
                // channel takes client->server traffic, so an unvalidated length
                // prefix lets any connected client drive a multi-gigabyte
                // allocation on the SERVER from a 4-byte payload, ahead of the
                // per-client action cooldown below.
                int remaining = reader.Length - reader.Position;
                if (len > (uint)remaining)
                {
                    LogError("Ignoring malformed screen message from " + senderClientId
                        + ": claims " + len + " bytes but only " + remaining + " are present.");
                    return;
                }

                byte[] msgBytes = new byte[len];
                reader.ReadBytesSafe(ref msgBytes, (int)len);
                string msg = Encoding.UTF8.GetString(msgBytes);

                var nm = NetworkManager.Singleton;
                if (nm == null) return;
                if (nm.IsServer)
                {
                    // Client → Server requests. The non-add actions go through a
                    // shared per-client cooldown so a misbehaving client can't burn
                    // server CPU + broadcast bandwidth toggling votes in a tight
                    // loop. Adds have their own (slower) cooldown checked in
                    // ServerAddItem so the URL-length / allowlist checks still get
                    // to surface their err: feedback to legitimate users.
                    if ((msg.StartsWith("vote:") || msg.StartsWith("veto:")
                         || msg.StartsWith("remove:") || msg.StartsWith("ended:")
                         || msg.StartsWith("fskip:")
                         || msg.StartsWith(Cinema.Prefix + "sit") || msg.StartsWith(Cinema.Prefix + "ask"))
                        && !ServerAllowAction(senderClientId))
                        return;

                    if (msg.StartsWith("add:"))
                    {
                        // Wire formats:
                        //   add:<url>                          (legacy)
                        //   add:<b64-username>|<url>           (current)
                        // PlayerRegistry is the source of truth for usernames,
                        // but on a freshly-joined client it can briefly return
                        // the "Player <id>" placeholder — in that window the
                        // client-provided name is the only good source.
                        string payload = msg.Substring(4);
                        int pipe = payload.IndexOf('|');
                        string clientProvidedName = null;
                        string url;
                        if (pipe > 0)
                        {
                            clientProvidedName = FromB64(payload.Substring(0, pipe));
                            url = payload.Substring(pipe + 1);
                        }
                        else
                        {
                            url = payload;
                        }
                        string username = GetPlayerName(senderClientId);
                        if ((string.IsNullOrEmpty(username)
                                || username == ("Player " + senderClientId))
                            && !string.IsNullOrEmpty(clientProvidedName))
                        {
                            // Cap to a sane length so a malicious client can't bloat
                            // the queue state with a huge "username".
                            username = clientProvidedName.Length > 32
                                ? clientProvidedName.Substring(0, 32)
                                : clientProvidedName;
                        }
                        ServerAddItem(senderClientId, username, url);
                    }
                    else if (msg.StartsWith("vote:"))
                    {
                        if (long.TryParse(msg.Substring(5), out long voteId))
                            ServerHandleVote(senderClientId, voteId);
                    }
                    else if (msg.StartsWith("veto:"))
                    {
                        if (long.TryParse(msg.Substring(5), out long vetoId))
                            ServerOwnerVeto(senderClientId, vetoId);
                    }
                    else if (msg.StartsWith("fskip:"))
                    {
                        if (long.TryParse(msg.Substring(6), out long fskipId))
                            ServerAdminForceSkip(senderClientId, fskipId);
                    }
                    else if (msg.StartsWith("remove:"))
                    {
                        if (long.TryParse(msg.Substring(7), out long itemId))
                            ServerRemoveItem(senderClientId, itemId);
                    }
                    else if (msg.StartsWith(Cinema.Prefix))
                    {
                        Cinema.FromClient(senderClientId, msg.Substring(Cinema.Prefix.Length));
                    }
                    else QueueSync.FromClient(senderClientId, msg);
                }
                else
                {
                    // Server → Client broadcasts
                    if (msg.StartsWith("state:"))
                    {
                        ParseQueueState(msg.Substring(6));
                        LoadCurrentOnWorldScreens();
                        OnQueueChanged?.Invoke();
                    }
                    else if (msg.StartsWith("tick:"))
                    {
                        // tick:<itemId>:<elapsedSec> — the clock of servers that have no
                        // better one, see QueueSync.
                        string body = msg.Substring(5);
                        int colon = body.IndexOf(':');
                        if (colon > 0
                            && long.TryParse(body.Substring(0, colon), out long tickId)
                            && int.TryParse(body.Substring(colon + 1), out int tickElapsedSec))
                        {
                            QueueSync.HearTick(tickId, tickElapsedSec);
                        }
                    }
                    else if (msg.StartsWith("votes:"))
                    {
                        // votes:<itemId>:<voterId,voterId,...> — apply vote delta
                        // in-place. Ignore if it targets a different item than what
                        // we have as current (stale, or we missed a state update —
                        // the next full state broadcast will reconcile).
                        string body = msg.Substring(6);
                        int colon = body.IndexOf(':');
                        if (colon >= 0
                            && long.TryParse(body.Substring(0, colon), out long voteItemId)
                            && _current != null && _current.Id == voteItemId)
                        {
                            _current.VoteSkippers.Clear();
                            string votersCsv = body.Substring(colon + 1);
                            if (!string.IsNullOrEmpty(votersCsv))
                            {
                                foreach (string v in votersCsv.Split(','))
                                    if (ulong.TryParse(v, out ulong voter))
                                        _current.VoteSkippers.Add(voter);
                            }
                            OnQueueChanged?.Invoke();
                        }
                    }
                    else if (msg.StartsWith("err:"))
                    {
                        string err = msg.Substring(4);
                        LocalChat(err);
                        MOTDUI.ShowQueueError(err);
                    }
                    else if (msg.StartsWith(Cinema.Prefix))
                    {
                        Cinema.FromServer(msg.Substring(Cinema.Prefix.Length));
                    }
                    else QueueSync.FromServer(msg);
                }
            }
            catch (Exception ex)
            {
                LogError("Screen message error: " + ex);
            }
        }

        // ─── Server-side queue logic ────────────────────────────────

        /// <summary>
        /// Surface a queue-rejection error to the client who tried the action.
        /// Short-circuits to local chat + UI for the host (where routing back through
        /// the messaging layer would land on the server branch and drop the err).
        /// </summary>
        private static void SendQueueError(ulong clientId, string msg)
        {
            Log("Queue error (client " + clientId + "): " + msg);
            var nm = NetworkManager.Singleton;
            if (nm != null && clientId == nm.LocalClientId)
            {
                LocalChat(msg);
                if (!IsHeadless()) MOTDUI.ShowQueueError(msg);
            }
            else
            {
                SendScreenMsgTo(clientId, "err:" + msg);
            }
        }

        private static int CountItemsByClient(ulong clientId)
        {
            int n = 0;
            if (_current != null && _current.ClientId == clientId) n++;
            foreach (var q in _queue) if (q.ClientId == clientId) n++;
            return n;
        }

        private static void ServerAddItem(ulong clientId, string username, string url)
        {
            // Source-of-truth for whether the queue is enabled is _serverQueueEnabled
            // (and the cinema); see SendMOTDToClient for why we don't read ServerConfig
            // directly here.
            if (!IsQueueEnabled)
            {
                SendQueueError(clientId, "The server has the queue disabled.");
                return;
            }
            if (string.IsNullOrWhiteSpace(url)) return;
            url = url.Trim();

            // URL length cap — defends against accidental paste of giant blobs and
            // intentional bloat that would balloon the state broadcast.
            if (url.Length > MaxUrlLength)
            {
                SendQueueError(clientId, "URL is too long (max " + MaxUrlLength + " characters).");
                return;
            }

            // Per-client add cooldown — light spam protection. Applied before the
            // (slightly more expensive) allowlist check so spammers get throttled
            // even when they're hammering with rejected URLs.
            double nowUT = Time.unscaledTimeAsDouble;
            if (_lastAddTimeUT.TryGetValue(clientId, out double lastUT)
                && nowUT - lastUT < AddCooldownSeconds)
            {
                SendQueueError(clientId, "You're adding too fast — wait a moment.");
                return;
            }

            if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                url = "https://" + url;

            // The allowlist still flows through ServerConfig — its class default already
            // contains youtube/twitch/etc., so listen servers get a sensible allowlist
            // without needing the file. Dedicated admins can override via JSON.
            if (!ServerConfig.IsQueueUrlAllowed(url))
            {
                string allowed = string.Join(", ", ServerConfig.QueueAllowedSites);
                SendQueueError(clientId, "Queue only accepts URLs from: " + allowed);
                return;
            }

            // Global queue cap.
            if (_queue.Count >= MaxQueueLength)
            {
                SendQueueError(clientId, "Queue is full (" + MaxQueueLength + " items max).");
                return;
            }

            // Per-player cap (counts the currently-playing item too — otherwise a
            // player could permanently park one of their videos as _current and still
            // queue MaxPerPlayer more).
            if (CountItemsByClient(clientId) >= MaxPerPlayer)
            {
                SendQueueError(clientId, "You already have " + MaxPerPlayer + " items in the queue.");
                return;
            }

            // All validation passed — commit the add and record the cooldown timestamp.
            _lastAddTimeUT[clientId] = nowUT;

            var item = new QueueItem
            {
                ClientId = clientId,
                Username = username ?? ("Player " + clientId),
                Url = url,
                Id = ++_nextItemId,
            };

            if (_current == null)
            {
                _current = item;
                QueueSync.ServerPuts(item.Id);
                Log("Now playing (id=" + item.Id + "): " + username + " → " + url);
                LoadCurrentOnWorldScreens();
            }
            else
            {
                _queue.Add(item);
                Log("Queued (id=" + item.Id + "): " + username + " → " + url + " (pos " + _queue.Count + ")");
            }

            ServerBroadcastQueueState();
        }

        private static void ServerHandleVote(ulong clientId, long targetItemId)
        {
            if (_current == null) return;
            // Stale: client clicked vote when item A was current, but item B is
            // now current. The user voted on what they saw, not what's playing now —
            // drop the vote rather than misapply it to a different item.
            if (_current.Id != targetItemId) return;

            if (_current.VoteSkippers.Contains(clientId))
                _current.VoteSkippers.Remove(clientId);
            else
                _current.VoteSkippers.Add(clientId);

            // Send only the vote delta — orders of magnitude smaller than a full
            // state broadcast. ServerCheckVoteSkip may still trigger a real
            // advance (which DOES broadcast full state), so the threshold UX
            // stays intact.
            ServerBroadcastVoteUpdate();
            ServerCheckVoteSkip();
        }

        /// <summary>
        /// Owner-only skip on the server side. Validates both that the sender is the
        /// owner of the current item AND that the item id matches what the client
        /// clicked on — guards against a stale veto skipping the wrong item.
        /// </summary>
        private static void ServerOwnerVeto(ulong clientId, long targetItemId)
        {
            if (_current == null) return;
            if (_current.Id != targetItemId) return;     // stale — drop
            if (_current.ClientId != clientId) return;   // not the owner — drop
            Log("Owner " + clientId + " vetoed their own queued item — advancing.");
            ServerPlayNext();
        }

        /// <summary>
        /// Admin-only force-skip on the server side. Bypasses both the owner check
        /// and the vote threshold. Validates that the sender is actually an admin
        /// (we don't trust the message itself — a non-admin client could send the
        /// fskip wire format and we'd refuse) and that the item id matches what
        /// the admin clicked on.
        /// </summary>
        private static void ServerAdminForceSkip(ulong clientId, long targetItemId)
        {
            if (_current == null) return;
            if (_current.Id != targetItemId) return;     // stale — drop
            if (!IsClientAdmin(clientId))
            {
                SendQueueError(clientId, "Force-skip requires admin.");
                return;
            }
            Log("Admin " + clientId + " force-skipped item " + targetItemId + " — advancing.");
            ServerPlayNext();
        }

        private static void ServerCheckVoteSkip()
        {
            if (_current == null) return;

            int needed = GetVoteSkipThreshold();
            if (_current.VoteSkippers.Count >= needed)
            {
                Log("Vote skip passed (" + _current.VoteSkippers.Count + "/" + needed + ").");
                ServerPlayNext();
            }
        }

        /// <summary>
        /// Remove a queued item by its server-assigned <see cref="QueueItem.Id"/>.
        /// Indexes can shift between client→server roundtrips (e.g. when another
        /// player's item plays out), so removing by index would race; the id-based
        /// lookup always targets the intended item.
        ///
        /// Authorization: the queued-item's owner may always remove it. Admins
        /// may also remove anyone's queued item (moderation, mirrors the
        /// existing admin force-skip for the currently-playing item). All other
        /// clients are silently ignored — the UI hides the button for them and
        /// the server enforces independently to keep the wire honest.
        /// </summary>
        private static void ServerRemoveItem(ulong clientId, long itemId)
        {
            for (int i = 0; i < _queue.Count; i++)
            {
                var item = _queue[i];
                if (item.Id != itemId) continue;
                bool isOwner = item.ClientId == clientId;
                bool isAdmin = IsClientAdmin(clientId);
                if (!isOwner && !isAdmin) return; // not authorized — silently drop
                _queue.RemoveAt(i);
                if (isAdmin && !isOwner)
                    Log("Admin " + clientId + " removed queued item " + itemId
                        + " (owner=" + item.ClientId + ").");
                ServerBroadcastQueueState();
                return;
            }
            // Item not found — already played out or removed; no-op.
        }

        private static void ServerPlayNext()
        {
            if (_queue.Count == 0)
            {
                _current = null;
                Log("Queue empty — falling back to MOTD URL.");
            }
            else
            {
                _current = _queue[0];
                _queue.RemoveAt(0);
                Log("Now playing (id=" + _current.Id + "): " + _current.Username + " → " + _current.Url);
            }
            QueueSync.ServerPuts(_current?.Id ?? 0);
            LoadCurrentOnWorldScreens();
            ServerBroadcastQueueState();
        }

        /// <summary>
        /// Server: the cinema has opened or closed. While it is open it brings the queue with it,
        /// so on a server without one the queue ends together with the cinema.
        /// </summary>
        internal static void CinemaTurned()
        {
            if (!IsQueueEnabled)
            {
                _queue.Clear();
                _current = null;
                QueueSync.ServerPuts(0);
            }
            LoadCurrentOnWorldScreens();
            ServerBroadcastQueueState();
        }

        /// <summary>
        /// Re-evaluate the local client's in-world screens/theatre. Public so the UI
        /// can apply an opt-out change immediately: opting out tears everything down,
        /// opening a site respawns it on the next call.
        /// <paramref name="overlayFollows"/>: false leaves the page in the browser overlay alone.
        /// </summary>
        internal static void RefreshWorldScreens(bool overlayFollows = true) => LoadCurrentOnWorldScreens(overlayFollows);

        private static void LoadCurrentOnWorldScreens(bool overlayFollows = true)
        {
            // Dedicated servers have no renderer — skip entirely
            if (IsHeadless()) return;
            if (_current == null || Cinema.IsOn) MOTDUI.NothingToWatch();

            // Opted-out players get no in-world web content at all —
            // no rink screens, no OpenWorld theatre claim, no queued videos. Tear down
            // anything already spawned and bail.
            // No in-world web content when the player opted out OR the WebView is
            // gated off (crash safe-mode / missing runtime / kill switch). Both tear
            // down anything already spawned — the theatre claim is released too, so a
            // safe-mode client hands OWP's screen back instead of leaving it black.
            // The same in the cinema for those who switched its screen off: its own
            // slides need no browser.
            if (MOTDUI.IsOptedOut || !WebViewGate.Allowed || Cinema.IsOn && !MOTDUI.CinemaScreensEnabled)
            {
                if (MOTDWorldScreen.IsActive) MOTDWorldScreen.DestroyScreens();
                return;
            }

            // The cinema has the one screen, and it shows the queue. With nothing queued it
            // has slides of its own, so the browser rests.
            if (Cinema.IsOn)
            {
                MOTDWorldScreen.EnterCinema();
                if (_current == null) ScreenPage.Rest();
                else LoadOnWorldScreens(_current.Url);
                return;
            }
            MOTDWorldScreen.LeaveCinema();

            // Theatre claim policy: ONLY hold the OpenWorld theatre while we
            // have actual queue content to display. The A/B level screens fall
            // back to showing the MOTD URL when nothing's queued — that's fine
            // for a passive background, but stealing the theatre to show an
            // idle MOTD page wrecks OWP's showcase experience (its default
            // video stops, the WorkingSpeakers prefab goes silent because no
            // VideoPlayer is producing audio samples).
            //
            // Transition into a queue item → claim. Transition out (queue
            // empties, last video ended) → release so OWP's StartDefaultVideo
            // path resumes. Re-claim happens automatically on the next add.
            //
            // The player's switch for cinema screens comes first. With it off the
            // theatre stays OWP's, while the video goes on at the rink.
            bool hasQueueContent = _current != null;
            bool forTheatre = hasQueueContent && MOTDUI.CinemaScreensEnabled;
            if (forTheatre)
                MOTDWorldScreen.EnsureTheatreClaim();
            else
                MOTDWorldScreen.ReleaseTheatreClaim(keepsPlaying: hasQueueContent && _serverScreensEnabled);

            bool hasTheatre = MOTDWorldScreen.HasTheatreScreen;

            if (_serverScreensEnabled)
            {
                // Normal path: spawn our own A/B screens. They handle both
                // the idle MOTD-URL and the active queue-item case.
                MOTDWorldScreen.SpawnScreens();
            }
            else if (hasQueueContent && MOTDUI.IsWatching)
            {
                // The one place to see it is the overlay.
                MOTDWorldScreen.EnsureDriver();
            }
            else if (forTheatre && (hasTheatre || TheatreVideoScreenBridge.ApiPresent))
            {
                // Server disabled level screens AND we have content to push.
                // Spawn the driver without them so:
                //   1. The page is there for the theatre.
                //   2. The driver's per-frame Update keeps polling the OWP
                //      bridge for a claim. OWP doesn't fire ClaimChanged on
                //      its FIRST attach when there's no surviving claim
                //      (see TheatreVideoScreen.AttachToFound), so the
                //      polling is the only signal we get that the screen
                //      became available.
                MOTDWorldScreen.EnsureDriver();
            }
            else
            {
                // No regular screens AND (no queue content OR no OWP) —
                // nothing to do; let OWP keep its showcase running. A film from the
                // cinema or the overlay, or from a theatre that has just been switched off,
                // has nowhere left to be shown, and would go on being heard.
                if (MOTDWorldScreen.IsActive) MOTDWorldScreen.DestroyScreens();
                return;
            }

            LoadOnWorldScreens(_current != null ? _current.Url : MOTD_URL, overlayFollows);
        }

        private static void LoadOnWorldScreens(string url, bool overlayFollows = true)
        {
            long worldItemId = _current != null ? _current.Id : 0;

            // Only reload if the URL actually changed — otherwise every queue
            // broadcast (e.g. vote toggles) would restart the current video. The
            // same video queued twice in a row is another item, and starts again.
            if (ScreenPage.Shows(url, worldItemId)) return;
            ScreenPage.Load(url, worldItemId);

            // Whoever has the browser open and isn't looking at something else gets to
            // see it there as well. Not in the cinema: the film is on the big screen
            // there, behind a curtain that is still shut.
            if (overlayFollows && _current != null && !Cinema.IsOn) MOTDUI.ScreensHaveNews();
        }

        private static void ServerBroadcastQueueState()
        {
            string serialized = SerializeQueueState();
            BroadcastScreenMsg("state:" + serialized);

            // The server is the source of truth — _queue/_current already reflect
            // what we just serialized. The old code re-parsed our own broadcast,
            // tearing down and rebuilding the same QueueItem objects with the same
            // data; pure waste. Just notify subscribers.
            OnQueueChanged?.Invoke();
        }

        internal static void ServerSendQueueState(ulong targetClient)
        {
            string serialized = SerializeQueueState();
            SendScreenMsgTo(targetClient, "state:" + serialized);
        }

        /// <summary>
        /// Every few seconds: how far on the current item is. The "tick:" is for players
        /// with an older version of the mod, see <see cref="QueueSync"/>.
        /// </summary>
        internal static void ServerSendTick()
        {
            if (_current == null) return;
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            BroadcastScreenMsg("tick:" + _current.Id + ":" + (int)QueueSync.ServerElapsed);
            QueueSync.ServerSendClock();
        }

        /// <summary>
        /// Server-side safety net: if the current item has been "playing" longer
        /// than ServerConfig.MaxItemSeconds, force-advance. Dedicated servers can't
        /// observe video ends themselves (no WebView, no graphics) so they depend
        /// on clients reporting "ended" — and if every client has disconnected or
        /// crashed, the queue would otherwise stall on that item forever. Set
        /// max_item_seconds to 0 in ServerMOTD.json to disable.
        /// </summary>
        internal static void ServerCheckItemDeadline()
        {
            if (_current == null) return;
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            int maxSec = ServerConfig.MaxItemSeconds;
            if (maxSec <= 0) return;
            if (QueueSync.ServerElapsed < maxSec) return;
            Log("Item " + _current.Id + " exceeded max duration (" + maxSec + "s) — auto-advancing.");
            ServerPlayNext();
        }

        /// <summary>
        /// Compact delta broadcast for the common vote-toggle case. The full
        /// state serializer would re-emit the entire queue (potentially ~100 KB
        /// with a long, max-URL queue) just to update one voter list; this
        /// sends only the affected item's id and the new voter set. Clients
        /// apply it in-place. Mid-join clients still get the full state via
        /// ServerSendQueueState — this is purely an optimization for the steady
        /// state.
        /// </summary>
        private static void ServerBroadcastVoteUpdate()
        {
            if (_current == null) return;
            var sb = new StringBuilder();
            sb.Append("votes:").Append(_current.Id).Append(':');
            for (int i = 0; i < _current.VoteSkippers.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(_current.VoteSkippers[i]);
            }
            BroadcastScreenMsg(sb.ToString());
            OnQueueChanged?.Invoke();
        }

        // ─── Queue state serialization ──────────────────────────────
        //
        // Format (line-delimited):
        //   sv|b64(motd_url)|flagsByte|b64(browse links)|QueueSync.Mark
        //   cur|clientId|username|url|voter1,voter2,...|id|elapsedSec
        //   qu|clientId|username|url|id
        //   qu|clientId|username|url|id
        //
        // The "sv" header carries the server's MOTD URL and config flags so the
        // world-screen sync path no longer races the MOTD-channel message at
        // connect time — a client receiving state first has everything it needs
        // to render the right URL with the right flags, without waiting on the
        // separate MOTD message to arrive.
        //
        // "cur" line omitted when nothing is playing.
        // URLs and usernames are base64-encoded to avoid delimiter collisions.
        // The id field ships in the broadcast so clients can send remove-by-id
        // requests that target a specific item even after the queue shifts. The
        // trailing elapsedSec lets late-joining clients seek into the video where
        // it is actually playing — older clients that don't know about the field
        // ignore it (Length-checked parse), so the wire stays backwards-compat.

        private static string SerializeQueueState()
        {
            var sb = new StringBuilder();

            // Header line: server config (MOTD url + flags). Always emitted so
            // both the initial state on join and every subsequent broadcast keep
            // clients aligned on the URL/flags without a separate message.
            byte flags = 0;
            if (_serverScreensEnabled) flags |= 0x01;
            if (IsQueueEnabled)        flags |= 0x02;
            // 4th field: b64(JSON) of the browse-row links. b64 keeps the inner
            // JSON's pipes/newlines from colliding with the line/field delimiters.
            string linksJson = JsonUtility.ToJson(new BrowseLinksWrapper { links = _browseLinks ?? new List<string>() });
            // 5th field: that this server has a clock which starts when the players are
            // ready. The elapsed time below is 0 until then.
            sb.Append("sv|").Append(B64(MOTD_URL ?? "")).Append('|').Append(flags)
              .Append('|').Append(B64(linksJson)).Append('|').Append(QueueSync.Mark).Append('\n');

            if (_current != null)
            {
                sb.Append("cur|").Append(_current.ClientId).Append('|')
                  .Append(B64(_current.Username)).Append('|')
                  .Append(B64(_current.Url)).Append('|');
                for (int i = 0; i < _current.VoteSkippers.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(_current.VoteSkippers[i]);
                }
                sb.Append('|').Append(_current.Id).Append('|').Append((int)QueueSync.ServerElapsed).Append('\n');
            }
            foreach (var item in _queue)
            {
                sb.Append("qu|").Append(item.ClientId).Append('|')
                  .Append(B64(item.Username)).Append('|')
                  .Append(B64(item.Url)).Append('|')
                  .Append(item.Id).Append('\n');
            }
            return sb.ToString();
        }

        private static void ParseQueueState(string data)
        {
            _queue.Clear();
            _current = null;
            if (string.IsNullOrEmpty(data)) return;
            bool hasClock = false;
            int elapsed = 0;

            foreach (string line in data.Split('\n'))
            {
                if (string.IsNullOrEmpty(line)) continue;
                string[] parts = line.Split('|');
                if (parts.Length < 2) continue;

                string kind = parts[0];

                // Server header — handled BEFORE the cur/qu shape check because
                // it has a different layout (parts[1] is a b64 URL, not a ulong
                // client id). Carries MOTD URL + screens/queue enable flags so
                // the world-screen path doesn't need the separate MOTD message.
                if (kind == "sv")
                {
                    if (parts.Length >= 3)
                    {
                        string svUrl = FromB64(parts[1]);
                        if (!string.IsNullOrWhiteSpace(svUrl)) MOTD_URL = svUrl;
                        if (byte.TryParse(parts[2], out byte svFlags))
                        {
                            _serverScreensEnabled = (svFlags & 0x01) != 0;
                            _serverQueueEnabled   = (svFlags & 0x02) != 0;
                        }
                        // 4th field (optional — absent from older servers): the
                        // server-defined browse links. Leave the defaults in place
                        // if it's missing or unparseable.
                        if (parts.Length >= 4)
                        {
                            try
                            {
                                string linksJson = FromB64(parts[3]);
                                if (!string.IsNullOrEmpty(linksJson))
                                {
                                    var wrap = JsonUtility.FromJson<BrowseLinksWrapper>(linksJson);
                                    if (wrap?.links != null && wrap.links.Count > 0)
                                        _browseLinks = wrap.links;
                                }
                            }
                            catch (Exception ex) { LogError("Parse browse_links failed: " + ex.Message); }
                        }
                        hasClock = parts.Length >= 5 && int.TryParse(parts[4], out int mark) && mark >= QueueSync.Mark;
                    }
                    continue;
                }

                if (parts.Length < 4) continue;
                if (!ulong.TryParse(parts[1], out ulong cid)) continue;
                string username = FromB64(parts[2]);
                string url = FromB64(parts[3]);

                if (kind == "cur")
                {
                    var item = new QueueItem
                    {
                        ClientId = cid,
                        Username = username,
                        Url = url
                    };
                    if (parts.Length >= 5 && !string.IsNullOrEmpty(parts[4]))
                    {
                        foreach (string v in parts[4].Split(','))
                            if (ulong.TryParse(v, out ulong voter))
                                item.VoteSkippers.Add(voter);
                    }
                    if (parts.Length >= 6 && long.TryParse(parts[5], out long id))
                        item.Id = id;
                    // Optional trailing field added later; older servers omit it
                    // and we just take it that the item begins now.
                    if (parts.Length >= 7 && int.TryParse(parts[6], out int elapsedSec))
                        elapsed = elapsedSec;
                    _current = item;
                }
                else if (kind == "qu")
                {
                    var item = new QueueItem
                    {
                        ClientId = cid,
                        Username = username,
                        Url = url
                    };
                    if (parts.Length >= 5 && long.TryParse(parts[4], out long id))
                        item.Id = id;
                    _queue.Add(item);
                }
            }
            QueueSync.HearState(hasClock, _current?.Id ?? 0, elapsed);
        }

        private static string B64(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(s));
        }

        private static string FromB64(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            try { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }
            catch { return s; }
        }

        // ─── Helpers ─────────────────────────────────────────────────

        /// <summary>
        /// Whether this process is a dedicated server, and so the one that loads
        /// ServerMOTD.json at startup. A machine with a graphics card runs one too,
        /// so "has no renderer" doesn't answer this: see <see cref="IsHeadless"/>.
        /// </summary>
        public static bool IsDedicatedServer() =>
            Application.isBatchMode || ApplicationManager.IsDedicatedGameServer;

        /// <summary>
        /// Whether there is no screen to show anything on. What every UI, WebView and
        /// world-screen path asks.
        /// </summary>
        public static bool IsHeadless() =>
            IsDedicatedServer()
            || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;

        public static void Log(string message)
        {
            Debug.Log("[" + MOD_NAME + "] " + message);
        }

        public static void LogError(string message)
        {
            Debug.LogError("[" + MOD_NAME + "] " + message);
        }

        /// <summary>Show a system message in the in-game chat UI.</summary>
        public static void LocalChat(string text)
        {
            try
            {
                var cm = PuckCompat.ChatManager;
                if (cm != null)
                {
                    ChatMessage chatMsg = new ChatMessage
                    {
                        SteamID = null,
                        Username = null,
                        Team = null,
                        // ChatMessage.Content is FixedString512Bytes (508 usable
                        // UTF-8 bytes); the implicit string conversion throws on
                        // overflow. Server-pushed err: strings are untrusted and
                        // could exceed that — clamp before assignment.
                        Content = ClampForChatContent("[MOTD] " + (text ?? "")),
                        Timestamp = TimeUtils.GetTimestamp(),
                        IsQuickChat = false,
                        IsTeamChat = false,
                        IsSystem = true
                    };
                    cm.AddChatMessage(chatMsg);
                    return;
                }
                Log("[LocalChat] There is no ChatManager");
            }
            catch (Exception ex)
            {
                LogError("[LocalChat] Error: " + ex);
            }

            Log(text);
        }

        // ChatMessage.Content fits 508 UTF-8 bytes; leave headroom for the ellipsis
        // we append on truncation. Truncates on a UTF-8 codepoint boundary so we
        // don't hand FixedString512Bytes a malformed continuation byte.
        private const int MaxChatBodyBytes = 500;
        private static string ClampForChatContent(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var bytes = Encoding.UTF8.GetBytes(s);
            if (bytes.Length <= MaxChatBodyBytes) return s;
            int cut = MaxChatBodyBytes;
            // Back up off any UTF-8 continuation byte (10xxxxxx) so we land on a
            // start byte; preserves codepoint integrity.
            while (cut > 0 && (bytes[cut] & 0xC0) == 0x80) cut--;
            return Encoding.UTF8.GetString(bytes, 0, cut) + "…";
        }

        public static string GetLocalUsername()
        {
            try
            {
                var nm = NetworkManager.Singleton;
                if (nm == null) return "Player";
                return GetPlayerName(nm.LocalClientId);
            }
            catch { return "Player"; }
        }

        public static string GetPlayerName(ulong clientId)
        {
            try
            {
                var player = PlayerRegistry.GetPlayerByClientId(clientId);
                if (player != null && !string.IsNullOrEmpty(player.Username))
                    return player.Username;
            }
            catch { }
            return "Player " + clientId;
        }
    }

    /// <summary>
    /// Asked by every patch below before it is applied. Harmony throws out of PatchAll when a
    /// game update has renamed the method a patch is on, and the whole plugin would then fail to
    /// enable, over something as small as the scoreboard opening behind the browser. This way only
    /// that patch is left out, and the log says which.
    /// </summary>
    internal static class MOTDPatchGuard
    {
        internal static bool HasMethod(Type type, string method)
        {
            try { if (AccessTools.Method(type, method) != null) return true; }
            catch (System.Reflection.AmbiguousMatchException) { }
            Plugin.LogError("This game build has no single " + type.Name + "." + method
                + ", so the patch on it is left out. Everything else works as usual.");
            return false;
        }
    }

    /// <summary>
    /// Keeps the mouse free and the player's controls off while the MOTD overlay is open.
    /// UIManager works both out again every frame from its own UIView list, so without this
    /// the player's stick/keys would feed through the page underneath.
    ///
    /// <see cref="OverlayDimView"/> is on that list and has the game reach the same answer by
    /// itself, and then there is nothing left to do here. This is for a game build in which
    /// that view could not be added.
    /// </summary>
    [HarmonyPatch(typeof(UIManager), "RefreshUIState")]
    public static class RefreshUIStatePatch
    {
        private static bool Prepare() => MOTDPatchGuard.HasMethod(typeof(UIManager), "RefreshUIState");

        public static void Postfix()
        {
            if (MOTDUI.IsAnyOverlayVisible) PuckCompat.BlockGameInput();
        }
    }

    // ─── Input gating while overlay is open ─────────────────────────
    //
    // The state above covers PlayerInput (movement, blade, dash, jump). Chat, scoreboard
    // and pause are bound to their own actions, so each is stopped at its handler with a
    // prefix that no-ops while the overlay is up. Pause is included so ESC closes the
    // overlay without also toggling the pause menu underneath.
    //
    // Chat is stopped where its text field opens, which every way of opening it goes
    // through: both chat keys, and a mod that opens it by itself.
    //
    // Letting go of the scoreboard key is not stopped. A scoreboard that was already up
    // when the overlay opened would otherwise stay up after it.

    [HarmonyPatch(typeof(UIChat), "StartInput")]
    public static class BlockChatPatch
    {
        private static bool Prepare() => MOTDPatchGuard.HasMethod(typeof(UIChat), "StartInput");

        public static bool Prefix() => !MOTDUI.IsAnyOverlayVisible;
    }

    [HarmonyPatch(typeof(UINavigator), "OnScoreboardActionStarted")]
    public static class BlockScoreboardPatch
    {
        private static bool Prepare() => MOTDPatchGuard.HasMethod(typeof(UINavigator), "OnScoreboardActionStarted");

        public static bool Prefix() => !MOTDUI.IsAnyOverlayVisible;
    }

    [HarmonyPatch(typeof(UINavigator), "OnPauseActionPerformed")]
    public static class BlockPausePatch
    {
        private static bool Prepare() => MOTDPatchGuard.HasMethod(typeof(UINavigator), "OnPauseActionPerformed");

        public static bool Prefix() => !MOTDUI.OwnsEscape;
    }

    /// <summary>
    /// Client-side chat command interceptor.
    /// /web, /motd, /browser   → open the URL in the browser overlay.
    /// /q, /queue               → add the URL to the shared screen queue.
    /// </summary>
    [HarmonyPatch(typeof(ChatManager), "Client_SendChatMessage")]
    public static class ChatCommandPatch
    {
        private static bool Prepare() => MOTDPatchGuard.HasMethod(typeof(ChatManager), "Client_SendChatMessage");

        public static bool Prefix(string content)
        {
            if (string.IsNullOrEmpty(content)) return true;
            string msg = content.Trim();
            if (!msg.StartsWith("/")) return true;

            string[] parts = msg.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
            string cmd = parts[0].ToLowerInvariant();
            string arg = parts.Length > 1 ? parts[1].Trim() : "";

            if (cmd == "/web" || cmd == "/motd" || cmd == "/browser")
            {
                // Sub-command: /motd webview [on|off|safe|fast|steam]  → toggle the native in-game
                // browser (crash kill switch). Anything else opens the page.
                string argLower = arg.ToLowerInvariant();
                if (argLower == "webview" || argLower.StartsWith("webview "))
                {
                    WebViewGate.HandleChatToggle(arg.Length > 7 ? arg.Substring(7).Trim() : "");
                    return false;
                }
                MOTDUI.Show(string.IsNullOrEmpty(arg) ? Plugin.MOTD_URL : arg);
                return false;
            }

            if (cmd == "/q" || cmd == "/queue")
            {
                if (string.IsNullOrEmpty(arg))
                {
                    // No arg: just open the queue UI so they can see / manage it.
                    MOTDUI.ShowQueue();
                }
                else
                {
                    Plugin.AddToQueue(arg);
                }
                return false;
            }

            if (cmd == "/fskip" || cmd == "/forceskip")
            {
                // Admin-only. Server enforces the admin check regardless of what
                // the client sends, so this is just a friendlier UX path than
                // hunting for the button. Surfaces a chat hint when used by a
                // non-admin or with nothing currently queued so they know why
                // nothing happened (silent no-ops on chat commands are confusing).
                if (!Plugin.IsLocalClientAdmin())
                {
                    Plugin.LocalChat("Force-skip requires admin.");
                    return false;
                }
                if (Plugin.Current == null)
                {
                    Plugin.LocalChat("Nothing is currently playing.");
                    return false;
                }
                Plugin.AdminForceSkip();
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// One-shot retrier: spawned by <see cref="Plugin.Setup"/> only when
    /// <c>NetworkManager.Singleton</c> isn't available yet at enable time.
    /// Polls every frame and calls <see cref="Plugin.TrySetupNetwork"/> until
    /// the network half of setup actually completes — then self-destructs.
    ///
    /// Without this, a plugin enabled before Unity's network bootstrap finished
    /// would stay half-initialized forever (the original code logged "deferring
    /// setup" but never retried).
    /// </summary>
    internal class MOTDSetupRetrier : MonoBehaviour
    {
        void Update()
        {
            try { Plugin.TrySetupNetwork(); }
            catch (Exception ex) { Plugin.LogError("SetupRetrier: " + ex.Message); }
        }
    }

    /// <summary>
    /// Server-side periodic pump:
    ///   • Per-frame: <see cref="QueueSync.ServerTick"/> — starts the clock of the current
    ///     item once the players have it, and goes on to the next one after it.
    ///   • Per-frame: <see cref="Plugin.ServerCheckItemDeadline"/> — force-advances
    ///     items that have outlived <c>max_item_seconds</c>. Defends against the
    ///     dedicated-server-has-no-WebView case where the server depends entirely
    ///     on clients reporting "ended" — if zero clients are connected (or all
    ///     are blocking the URL), the queue would otherwise stall forever.
    ///   • Every few seconds: <see cref="Plugin.ServerSendTick"/> — how far on it is, so
    ///     that players who have fallen behind notice.
    /// Self-checks <c>IsServer</c> each frame so it's a free no-op on pure clients.
    /// </summary>
    internal class MOTDServerTicker : MonoBehaviour
    {
        private double _nextTickUT;

        void Update()
        {
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;

                // Ensures a solo listen host reads ServerMOTD.json even if its own
                // connect event was missed. Idempotent — cheap early-return after
                // the first successful apply.
                Plugin.ApplyHostServerConfigOnce();

                QueueSync.ServerTick();
                Plugin.ServerCheckItemDeadline();

                double now = Time.unscaledTimeAsDouble;
                if (now >= _nextTickUT)
                {
                    _nextTickUT = now + 8.0;
                    Plugin.ServerSendTick();
                }
            }
            catch (Exception ex) { Plugin.LogError("ServerTicker: " + ex.Message); }
        }
    }
}

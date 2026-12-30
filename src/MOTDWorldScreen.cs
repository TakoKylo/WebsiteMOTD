using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace WebsiteMOTD
{
    /// <summary>
    /// The screens in the world that show the queue: one behind each goal, the one in Open World's
    /// theatre, and the one in the cinema, which takes the picture from here. They all show the one
    /// page in <see cref="ScreenPage"/>, and this object keeps that going.
    ///
    /// Its sound goes straight to the PC's speakers and not through the rink, so how loud it is where
    /// the player stands is worked out here too.
    /// </summary>
    public class MOTDWorldScreen : MonoBehaviour
    {
        // ─── Proximity audio ────────────────────────────────────────
        // WebView2 plays audio directly to the Windows mixer — we can't route it
        // through Unity's audio system. As a close approximation, we sample the
        // listener's distance to each screen every few frames and multiply the
        // global volume by a logarithmic attenuation curve. Two-screen contributions
        // are summed (clamped to 1) so the player hears both when standing between them.
        private const float ProxMinDistance = 5f;
        private const float ProxMaxDistance = 60f;
        // Speaker anchors mirror OWP's WorkingSpeaker AudioSource curve so
        // walking up to a speaker raises MOTD's volume on the same loudness
        // profile as the showcase audio that plays through the same speaker
        // when MOTD isn't claimed.  Values intentionally match
        // WorkingSpeakerAudio.{AUDIO_MIN_DISTANCE, AUDIO_MAX_DISTANCE}.
        private const float SpeakerProxMinDistance = 1.25f;
        private const float SpeakerProxMaxDistance = 25f;
        // Half the main-screen contribution per-speaker — matches the
        // 0.1 vs 0.2 AudioSource.volume split between speaker and screen.
        private const float SpeakerVolumeScale = 0.5f;
        private const int   ProxUpdateFrameInterval = 4;     // re-evaluate every N frames
        private const float ProxVolumeEpsilon = 0.02f;       // skip the call into the page for tiny deltas
        private static float _globalAudioMultiplier = 0.5f;  // from MOTDUI volume slider / mute
        private static float _positionalMultiplier = 1f;     // computed from listener distance
        private static AudioListener _cachedListener;        // resolved lazily, refreshed on miss

        // ─── The screens ────────────────────────────────────────────
        private static MOTDWorldScreen _driver;     // is there whenever the page is
        private static MeshRenderer _screenA, _screenB;

        // ─── OpenWorld "TheatreVideoScreen" claim ───────────────────
        // OpenWorldPracticeMod ships a screen prefab and exposes a TryClaim/Release
        // API plus a ClaimChanged event for cooperative ownership — see
        // TheatreVideoScreenBridge. While we hold the claim, the OWP mod stops its
        // showcase video and lets us drive the screen's material. We bind the page's
        // picture across _MainTex / _BaseMap / _EmissionMap so it lights up
        // regardless of shader pipeline (URP-Lit, Unlit, Standard, etc).
        //
        // Re-attach handling is event-driven: OWP destroys + recreates the screen
        // GameObject across open-world teardown/re-entry, so we subscribe to
        // ClaimChanged and re-bind to the fresh GameObject when it fires.
        private static GameObject _theatreScreen;
        private static Renderer _theatreRenderer;

        /// <summary>True if we currently hold the OpenWorld theatre screen claim.</summary>
        public static bool HasTheatreScreen => _theatreScreen != null && _theatreRenderer != null;

        /// <summary>
        /// True if there is anything of ours in the world or for it. Lets the opt-out path
        /// know whether there's anything to tear down.
        /// </summary>
        public static bool IsActive => _driver != null || _theatreScreen != null;

        // ─── The cinema ─────────────────────────────────────────────
        // The cinema mode (src\Cinema) has a screen of its own. It takes the picture
        // from here every frame and says how loud the film is where the player stands,
        // so while it is on there are no A/B screens, only the driver.
        private static bool _inCinema;

        /// <summary>Goes over to the cinema: the two screens at the goals go, the page behind them stays.</summary>
        public static void EnterCinema()
        {
            _inCinema = true;
            ReleaseTheatreClaim(keepsPlaying: true);
            TakeDownScreens();
            EnsureDriver();
        }

        /// <summary>Back from the cinema.</summary>
        public static void LeaveCinema()
        {
            if (!_inCinema) return;
            _inCinema = false;
            _positionalMultiplier = 1f;
        }

        // ─── OpenWorld's theatre ────────────────────────────────────

        /// <summary>
        /// Try to claim the OpenWorld theatre screen if it's available and we don't
        /// already hold it. Subscribes to the ClaimChanged event on first call so
        /// later teardown/re-attach events automatically re-bind the texture without
        /// per-frame polling. Safe and cheap to call repeatedly.
        /// </summary>
        public static GameObject EnsureTheatreClaim()
        {
            if (!MOTDUI.CinemaScreensEnabled || !TheatreVideoScreenBridge.ApiPresent) return null;

            // Subscribe first so we don't miss a ClaimChanged that fires between
            // TryClaim and the event hookup. The bridge's subscribe is idempotent
            // when called with the same handler.
            TheatreVideoScreenBridge.SubscribeClaimChanged(OnTheatreClaimChanged);

            // Drop stale cache if the screen prefab vanished (e.g. open-world torn
            // down). The ClaimChanged event will re-notify us when it returns.
            if (!TheatreVideoScreenBridge.IsAvailable)
            {
                if (_theatreScreen != null)
                {
                    _theatreScreen = null;
                    _theatreRenderer = null;
                }
                return null;
            }

            // Already claimed by us — nothing to do.
            if (_theatreScreen != null && TheatreVideoScreenBridge.IsClaimedByUs)
                return _theatreScreen;

            // Either we never claimed, or another mod displaced us — try (re)claim.
            GameObject go = TheatreVideoScreenBridge.TryClaim();
            if (go == null)
            {
                _theatreScreen = null;
                _theatreRenderer = null;
                return null;
            }

            BindToTheatreScreen(go);
            Plugin.Log("TheatreVideoScreen claimed.");
            return go;
        }

        /// <summary>
        /// Cache the screen GameObject + resolve its renderer. Centralised so the
        /// event-driven re-attach path and the initial-claim path stay in sync.
        ///
        /// Primary source is the bridge's GetScreenRenderer() (which mirrors OWP's
        /// own ScreenRenderer property — the renderer OWP chose internally and
        /// drives its VideoPlayer against). Fallback uses GetComponentsInChildren
        /// matching OWP's deepest-first ordering so we don't pick a different
        /// renderer in a multi-renderer prefab. The fallback also logs so we know
        /// if it's triggering in production.
        /// </summary>
        private static void BindToTheatreScreen(GameObject go)
        {
            _theatreScreen = go;
            _theatreRenderer = TheatreVideoScreenBridge.GetScreenRenderer();

            if (_theatreRenderer == null && go != null)
            {
                // OWP's SetupVideoPlayer assigns ScreenRenderer = allRenderers[0]
                // from GetComponentsInChildren<Renderer>(true). Mirror that pick
                // so we drive the same renderer OWP's VideoPlayer would have.
                var renderers = go.GetComponentsInChildren<Renderer>(true);
                if (renderers != null && renderers.Length > 0)
                {
                    _theatreRenderer = renderers[0];
                    Plugin.Log("Theatre renderer fell back to GetComponentsInChildren[0] — bridge.GetScreenRenderer() returned null.");
                }
            }

            if (go != null && _theatreRenderer == null)
                Plugin.LogError("TheatreVideoScreen claimed but no Renderer found on the screen GameObject.");
        }

        /// <summary>
        /// ClaimChanged callback from the OWP bridge. Three cases:
        ///   • newOwner == our id: we (still) own it — could be a fresh claim ACK or
        ///     a re-attach after open-world teardown. Re-bind to the (possibly new) GO.
        ///   • newOwner == null: screen released to default. If queue content is live,
        ///     try to retake; otherwise stay out.
        ///   • newOwner == something else: another mod claimed it. Drop our refs so we
        ///     don't stomp their content.
        /// </summary>
        private static void OnTheatreClaimChanged(string newOwner, GameObject screen)
        {
            if (newOwner == TheatreVideoScreenBridge.OwnerId)
            {
                BindToTheatreScreen(screen);
                // OWP fires ClaimChanged(us, Screen) both on re-attach AFTER a
                // detach (Screen is the fresh GameObject) AND on the detach
                // itself (Screen is null because OWP nulled it before
                // notifying — the claim survives so we still get called).
                // The log line needs to differentiate so a stale "re-attached"
                // doesn't fire when we're actually being told the screen is
                // gone — the polling reclaim in Update will re-bind when the
                // screen comes back.
                Plugin.Log(screen != null
                    ? "TheatreVideoScreen re-attached (we still own it) — re-bound to new GameObject."
                    : "TheatreVideoScreen detached (claim survives) — awaiting re-spawn.");
            }
            else if (string.IsNullOrEmpty(newOwner))
            {
                // Screen available & unclaimed. Retake if we're actively driving content.
                _theatreScreen = null;
                _theatreRenderer = null;
                if (_driver != null && Plugin.Current != null)
                    EnsureTheatreClaim();
            }
            else
            {
                Plugin.Log("TheatreVideoScreen taken by '" + newOwner + "' — releasing local refs.");
                _theatreScreen = null;
                _theatreRenderer = null;
            }
        }

        /// <summary>
        /// Release the theatre claim so OpenWorld can resume its own video.
        /// <paramref name="keepsPlaying"/>: the page has other screens to go on at, in the
        /// cinema or at the rink.
        /// </summary>
        public static void ReleaseTheatreClaim(bool keepsPlaying = false)
        {
            // Unsubscribe BEFORE Release so the bridge doesn't bounce our own
            // release back to OnTheatreClaimChanged and immediately re-claim.
            TheatreVideoScreenBridge.UnsubscribeClaimChanged();

            if (_theatreScreen == null && !TheatreVideoScreenBridge.IsClaimedByUs) return;

            // Nobody must hear our video beside OWP's.
            if (!keepsPlaying) ScreenPage.Rest();

            _theatreScreen = null;
            _theatreRenderer = null;
            TheatreVideoScreenBridge.Release();
        }

        /// <summary>
        /// Bind <paramref name="tex"/> to the standard texture slots on
        /// <paramref name="mat"/>. Sets all of _MainTex/_BaseMap/_EmissionMap that
        /// exist so the texture shows up regardless of shader pipeline (URP-Lit
        /// uses _BaseMap, built-in uses _MainTex, emissive shaders use _EmissionMap).
        ///
        /// Also applies a vertical flip via the texture transform: WebView2's bitmap
        /// is top-down (row 0 = top) but Unity texture sampling assumes bottom-up
        /// (row 0 = bottom). Our own world quads compensate via flipped mesh UVs
        /// (see <see cref="CreateQuadMesh"/>), but we can't modify the OWP screen's
        /// mesh — scale (1,-1) + offset (0,1) on the material does the same thing
        /// per-shader-property without touching the renderer's geometry.
        /// </summary>
        private static readonly Vector2 FlipScale = new Vector2(1f, -1f);
        private static readonly Vector2 FlipOffset = new Vector2(0f, 1f);

        private static void BindTextureToScreenMaterial(Material mat, Texture tex)
        {
            if (mat == null || tex == null) return;
            bool boundAny = false;
            boundAny |= BindSlot(mat, "_MainTex",     tex);
            boundAny |= BindSlot(mat, "_BaseMap",     tex);
            boundAny |= BindSlot(mat, "_EmissionMap", tex);

            // Fallback for shaders that name their main texture something else
            // (e.g. a custom theater-screen shader using "_Texture" or "_Albedo").
            // Material.mainTexture writes to whichever property the shader marks
            // as [MainTexture] (or the default _MainTex). Same for the scale/offset.
            if (!boundAny)
            {
                try
                {
                    if (mat.mainTexture != tex) mat.mainTexture = tex;
                    mat.mainTextureScale = FlipScale;
                    mat.mainTextureOffset = FlipOffset;
                }
                catch (Exception ex)
                {
                    Plugin.LogError("Theatre material mainTexture fallback failed: " + ex.Message);
                }
            }
        }

        private static bool BindSlot(Material mat, string prop, Texture tex)
        {
            if (!mat.HasProperty(prop)) return false;
            if (mat.GetTexture(prop) != tex)
                mat.SetTexture(prop, tex);
            // Set every frame — cheap matrix update, defends against the OWP mod
            // resetting material state (e.g., after a teardown/re-attach we may
            // get a fresh material with default 1,0 / 0,0 transform).
            mat.SetTextureScale(prop, FlipScale);
            mat.SetTextureOffset(prop, FlipOffset);
            return true;
        }

        // ─── Coming and going ───────────────────────────────────────

        /// <summary>
        /// The page, and what keeps it going. Enough for the theatre, the cinema and the browser
        /// overlay, which have no use for the screens at the rink.
        /// </summary>
        public static void EnsureDriver()
        {
            if (_driver != null) return;
            ScreenPage.Resize(ClientConfig.ScreenResolutionScale);
            ScreenPage.Open();
            if (!ScreenPage.IsOpen) return;     // the log says why

            var go = new GameObject("MOTD_WorldScreen_Driver");
            go.hideFlags = HideFlags.DontSave;
            DontDestroyOnLoad(go);
            _driver = go.AddComponent<MOTDWorldScreen>();

            // A listener from an earlier session may be gone
            _cachedListener = null;
            _positionalMultiplier = 1f;
            SetVolume(MOTDUI.EffectiveVolume);
        }

        public static void SpawnScreens()
        {
            if (_screenA != null) return;
            EnsureDriver();
            if (_driver == null) return;

            MeasureRink();
            FindGoalPositions(out Vector3 posA, out Quaternion rotA, out Vector3 posB, out Quaternion rotB);
            _screenA = CreateScreen("MOTD_WorldScreen_A", posA, rotA);
            _screenB = CreateScreen("MOTD_WorldScreen_B", posB, rotB);
            SetScreensVisible(!MOTDUI.ScreensDisabled);

            Plugin.Log("World screens spawned at " + posA + " and " + posB);
        }

        private static void TakeDownScreens()
        {
            foreach (var screen in new[] { _screenA, _screenB })
            {
                if (screen == null) continue;
                Destroy(screen.sharedMaterial);
                Destroy(screen.GetComponent<MeshFilter>().sharedMesh);
                Destroy(screen.gameObject);
            }
            _screenA = _screenB = null;
        }

        public static void DestroyScreens()
        {
            // Release the OpenWorld claim BEFORE destroying the page/screens
            // so the OpenWorld mod can swap back to its showcase video while its
            // GameObject is still alive.
            ReleaseTheatreClaim();
            TakeDownScreens();
            if (_driver != null) Destroy(_driver.gameObject);
            _driver = null;
            ScreenPage.Close();
            // The AudioListener may belong to a player/camera that gets destroyed on
            // scene change. Drop the reference so the next one is looked up.
            _cachedListener = null;
        }

        // ─── Goal Finding ───────────────────────────────────────────

        // CompetitiveAdjustments can stretch and shift the rink, on joining and
        // at any time after. It does that to the level as a whole.
        private const float RinkLookSeconds = 1f;
        private static Level _rink;
        private static Vector3 _rinkAt, _rinkSize = Vector3.one;
        private static float _nextRinkLookUT;

        /// <summary>Whether the rink is another size, or somewhere else, than the last time.</summary>
        private static bool MeasureRink()
        {
            if (!_rink) _rink = UnityEngine.Object.FindAnyObjectByType<Level>();
            Vector3 at = _rink ? _rink.transform.position : Vector3.zero;
            Vector3 size = _rink ? _rink.transform.lossyScale : Vector3.one;
            if (at == _rinkAt && size == _rinkSize) return false;
            _rinkAt = at;
            _rinkSize = size;
            return true;
        }

        /// <summary>Hangs the two screens up again when the goals are somewhere else.</summary>
        private static void FollowRink()
        {
            if (Time.unscaledTime < _nextRinkLookUT) return;
            _nextRinkLookUT = Time.unscaledTime + RinkLookSeconds;
            if (!MeasureRink()) return;
            FindGoalPositions(out Vector3 posA, out Quaternion rotA, out Vector3 posB, out Quaternion rotB);
            if (_screenA != null) HangUp(_screenA.transform, posA, rotA);
            if (_screenB != null) HangUp(_screenB.transform, posB, rotB);
        }

        /// <summary>
        /// Where a team's goal is. Only the rink's own count: MaxPractice puts copies of
        /// the rink with goals of their own far above and below it.
        /// </summary>
        private static Vector3? GoalOf(PlayerTeam team)
        {
            if (!_rink) return null;
            Vector3? found = null;
            float least = float.MaxValue;
            foreach (var goal in _rink.GetComponentsInChildren<Goal>())
            {
                float off = Mathf.Abs(goal.transform.position.y - _rinkAt.y);
                if (goal.Team != team || off >= least) continue;
                least = off;
                found = goal.transform.position;
            }
            return found;
        }

        private static void HangUp(Transform screen, Vector3 position, Quaternion rotation)
        {
            screen.SetPositionAndRotation(position, rotation);
            screen.localScale = Vector3.one * Mathf.Min(_rinkSize.x, _rinkSize.y);
        }

        private static void FindGoalPositions(out Vector3 posA, out Quaternion rotA,
                                               out Vector3 posB, out Quaternion rotB)
        {
            Vector3? redGoalPos = GoalOf(PlayerTeam.Red);
            Vector3? blueGoalPos = GoalOf(PlayerTeam.Blue);

            // By name, for a rink without the game's own goals
            var goals = redGoalPos.HasValue && blueGoalPos.HasValue
                ? Array.Empty<Collider>()
                : UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None);
            foreach (var col in goals)
            {
                string name = col.gameObject.name.ToLowerInvariant();
                string parentName = col.transform.parent != null
                    ? col.transform.parent.name.ToLowerInvariant() : "";
                string fullPath = (parentName + "/" + name);

                if (fullPath.Contains("goal") || name.Contains("goal"))
                {
                    Vector3 p = col.transform.position;
                    if (name.Contains("red") || parentName.Contains("red") ||
                        (name.Contains("goal") && !name.Contains("blue") && p.x < 0))
                    {
                        if (redGoalPos == null) redGoalPos = p;
                    }
                    else if (name.Contains("blue") || parentName.Contains("blue") ||
                             (name.Contains("goal") && p.x > 0))
                    {
                        if (blueGoalPos == null) blueGoalPos = p;
                    }
                }
            }

            if (redGoalPos.HasValue && blueGoalPos.HasValue)
            {
                Vector3 rg = redGoalPos.Value;
                Vector3 bg = blueGoalPos.Value;

                Vector3 center = (rg + bg) * 0.5f;
                Vector3 dirA = (rg - center).normalized;
                Vector3 dirB = (bg - center).normalized;

                // Behind the glass of the end boards, whatever size the rink has.
                float behind = 6f * Vector3.Scale(dirA, _rinkSize).magnitude;
                Vector3 up = Vector3.up * (5f * _rinkSize.y);
                posA = rg + dirA * behind + up;
                posB = bg + dirB * behind + up;

                rotA = Quaternion.LookRotation(-dirA, Vector3.up);
                rotB = Quaternion.LookRotation(-dirB, Vector3.up);
            }
            else
            {
                Plugin.Log("WorldScreen: Could not find goal objects, using fallback positions.");
                posA = new Vector3(0f, 6f, -35f);
                rotA = Quaternion.LookRotation(Vector3.forward, Vector3.up);
                posB = new Vector3(0f, 6f, 35f);
                rotB = Quaternion.LookRotation(Vector3.back, Vector3.up);
            }
        }

        // ─── The screens at the rink ────────────────────────────────

        private static MeshRenderer CreateScreen(string name, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.hideFlags = HideFlags.DontSave;
            DontDestroyOnLoad(go);
            HangUp(go.transform, position, rotation);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = CreateQuadMesh(10f, 5.625f);

            var mr = go.AddComponent<MeshRenderer>();
            Shader shader = Shader.Find("Unlit/Texture")
                         ?? Shader.Find("UI/Default")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Standard");
            mr.sharedMaterial = new Material(shader) { color = Color.white, mainTexture = Texture2D.blackTexture };
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        private static Mesh CreateQuadMesh(float width, float height)
        {
            float hw = width * 0.5f;
            float hh = height * 0.5f;

            var mesh = new Mesh();
            mesh.vertices = new[]
            {
                new Vector3(-hw, -hh, 0f),
                new Vector3( hw, -hh, 0f),
                new Vector3( hw,  hh, 0f),
                new Vector3(-hw,  hh, 0f),
            };
            mesh.uv = new[]
            {
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            return mesh;
        }

        public static void SetScreensVisible(bool visible)
        {
            if (_screenA != null) _screenA.enabled = visible;
            if (_screenB != null) _screenB.enabled = visible;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += OnlyFromTheFront;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnlyFromTheFront;

        /// <summary>
        /// The game has no shader for these that leaves out the back, where the picture is the wrong
        /// way round. And its cameras for choosing a position hang right behind them, looking at the
        /// ice: that back would be all there is to see.
        /// </summary>
        private static void OnlyFromTheFront(ScriptableRenderContext context, Camera camera)
        {
            Vector3 eye = camera.transform.position;
            LeaveOut(_screenA, eye);
            LeaveOut(_screenB, eye);
        }

        private static void LeaveOut(Renderer screen, Vector3 eye)
        {
            if (screen == null) return;
            bool behind = Vector3.Dot(eye - screen.transform.position, screen.transform.forward) <= 0f;
            if (screen.forceRenderingOff != behind) screen.forceRenderingOff = behind;
        }

        // ─── Per-frame update ───────────────────────────────────────

        // How often to retry the OpenWorld theatre claim when we don't currently
        // hold it. OWP's ClaimChanged event isn't fired on the *initial* theatre
        // spawn (per its contract — only on re-creations), so a player who joins
        // a regular hockey lobby and later enters open-world otherwise never gets
        // notified. Cheap reflective call; one probe per second is free.
        private const int TheatreReclaimFrameInterval = 60;

        void Update()
        {
            if (_driver != this) return;
            if (_screenA != null) FollowRink();

            // Late-spawn theatre catcher: if we don't currently hold the
            // OWP theatre claim (either OWP hasn't spawned it yet, or we
            // missed the ClaimChanged event), retry once a second.
            //
            // Gated on Plugin.Current — we only want the theatre while
            // we actually have queue content. Otherwise OWP's showcase
            // video and the WorkingSpeakers prefab should play normally,
            // not be silently overridden by an idle MOTD page.
            if (_theatreScreen == null
                && !_inCinema
                && Plugin.Current != null
                && TheatreVideoScreenBridge.ApiPresent
                && Time.frameCount % TheatreReclaimFrameInterval == 0)
            {
                EnsureTheatreClaim();
            }

            if (Time.frameCount % ProxUpdateFrameInterval == 0)
                UpdatePositionalVolume();

            ScreenPage.IsWatched = _inCinema || MOTDUI.SeesScreens || Sees(_screenA) || Sees(_screenB) || Sees(_theatreRenderer);
            ScreenPage.Tick();

            Texture picture = ScreenPage.Picture;
            if (picture == null) picture = Texture2D.blackTexture;
            Show(_screenA, picture);
            Show(_screenB, picture);
            // Set every frame, as OWP may give its screen a fresh material at any time. Theatre
            // screen runs regardless of server/client screens settings, that's
            // the whole point of the cooperation with OpenWorldPracticeMod.
            if (_theatreRenderer != null && _theatreRenderer.material != null)
                BindTextureToScreenMaterial(_theatreRenderer.material, picture);
        }

        /// <summary>Whether any camera has it in view.</summary>
        private static bool Sees(Renderer screen) => screen != null && screen.enabled && screen.isVisible;

        private static void Show(MeshRenderer screen, Texture picture)
        {
            if (screen != null && screen.sharedMaterial.mainTexture != picture) screen.sharedMaterial.mainTexture = picture;
        }

        void OnDestroy()
        {
            if (_driver != this) return;
            _driver = null;
            ScreenPage.Close();
        }

        // ─── How loud ───────────────────────────────────────────────

        /// <summary>
        /// Update the global (slider/mute) audio multiplier and re-apply.
        /// Positional attenuation is layered on top in <see cref="ApplyVolume"/>.
        /// </summary>
        public static void SetVolume(float volume)
        {
            _globalAudioMultiplier = Mathf.Clamp01(volume);
            ApplyVolume();
        }

        private static void ApplyVolume() => ScreenPage.SetVolume(Mathf.Clamp01(_globalAudioMultiplier * _positionalMultiplier));

        /// <summary>
        /// Logarithmic distance attenuation matching Unity's stock log rolloff —
        /// 1.0 within <see cref="ProxMinDistance"/>, falling to 0 at
        /// <see cref="ProxMaxDistance"/>. Returns 0 past max so out-of-range
        /// screens don't keep contributing.
        /// </summary>
        private static float LogAttenuate(float distance)
        {
            return LogAttenuate(distance, ProxMinDistance, ProxMaxDistance);
        }

        /// <summary>
        /// Same curve as <see cref="LogAttenuate(float)"/> but parameterised
        /// on min/max so the speaker anchors can use their own tighter
        /// falloff range without affecting the screen contributions.
        /// </summary>
        private static float LogAttenuate(float distance, float minDistance, float maxDistance)
        {
            if (distance <= minDistance) return 1f;
            if (distance >= maxDistance) return 0f;
            return Mathf.Log(maxDistance / distance) /
                   Mathf.Log(maxDistance / minDistance);
        }

        private static Transform GetListenerTransform()
        {
            // Puck spawns multiple BaseCamera instances (player, main menu, etc.), each
            // with its own AudioListener. Only one is enabled at a time — that's the
            // listener actually routing audio. FindFirstObjectByType returns whichever
            // Unity walks into first, which is usually the static main-menu listener
            // and never moves. We need to filter to enabled ones, and re-resolve when
            // the cached listener gets disabled (scene transition, camera swap).
            if (_cachedListener == null || !_cachedListener.isActiveAndEnabled)
            {
                _cachedListener = null;
                var all = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
                foreach (var l in all)
                {
                    if (l != null && l.isActiveAndEnabled)
                    {
                        _cachedListener = l;
                        break;
                    }
                }
                // Last-ditch fallback: any listener (even disabled) is better than nothing.
                if (_cachedListener == null && all.Length > 0)
                    _cachedListener = all[0];
            }
            if (_cachedListener != null) return _cachedListener.transform;
            var cam = Camera.main;
            return cam != null ? cam.transform : null;
        }

        /// <summary>
        /// Sample listener position and update <see cref="_positionalMultiplier"/>.
        /// Every active screen — the two arena screens AND the OWP theatre screen
        /// when we've claimed it — contributes an attenuation value; the sum is
        /// clamped to 1.0. Standing between any two of them gives full volume from
        /// both "speakers". Treating the theatre screen as just another source
        /// matches the audio feel of the arena screens and lets a player in the
        /// open-world hub hear queue audio without it staying at full volume from
        /// across the map.
        /// </summary>
        private static void UpdatePositionalVolume()
        {
            // In front of the overlay it doesn't matter where in the rink one is.
            if (MOTDUI.IsWatching)
            {
                SetPositionalVolume(1f);
                return;
            }
            if (_screenA == null && _screenB == null && _theatreScreen == null && !_inCinema) return;

            var listener = GetListenerTransform();
            if (listener == null) return;
            Vector3 lp = listener.position;

            if (_inCinema)
            {
                SetPositionalVolume(CinemaShow.Loudness(lp));
                return;
            }

            // As loud at centre ice of a large rink as at that of the usual one
            float stretched = Mathf.Max(1f, _rinkSize.x, _rinkSize.z);
            float attenA = _screenA != null
                ? LogAttenuate(Vector3.Distance(lp, _screenA.transform.position) / stretched) : 0f;
            float attenB = _screenB != null
                ? LogAttenuate(Vector3.Distance(lp, _screenB.transform.position) / stretched) : 0f;

            float attenT = _theatreScreen != null
                ? LogAttenuate(Vector3.Distance(lp, _theatreScreen.transform.position)) : 0f;

            // Working speakers contribute additively too — walking up to a
            // speaker raises the page's volume on the same loudness
            // profile the showcase audio uses through the same speaker
            // (tighter Speaker* distances, half-volume scale).  Sum-then-
            // clamp matches the existing multi-screen behaviour: being
            // surrounded by anchors saturates at full speaker contribution
            // rather than averaging down.
            // With the cinema screens off the speakers are OWP's alone, for its own video.
            float attenSpeakers = 0f;
            var speakerPositions = MOTDUI.CinemaScreensEnabled
                ? TheatreVideoScreenBridge.GetSpeakerPositions() : Array.Empty<Vector3>();
            for (int i = 0; i < speakerPositions.Length; i++)
            {
                attenSpeakers += SpeakerVolumeScale * LogAttenuate(
                    Vector3.Distance(lp, speakerPositions[i]),
                    SpeakerProxMinDistance,
                    SpeakerProxMaxDistance);
                if (attenSpeakers >= SpeakerVolumeScale) break;  // saturated at speaker max
            }

            SetPositionalVolume(Mathf.Clamp01(attenA + attenB + attenT + attenSpeakers));
        }

        private static void SetPositionalVolume(float volume)
        {
            // Tiny steps are not worth a call into the page, except the last one down to silence.
            bool silent = volume <= 0f && _positionalMultiplier > 0f;
            if (Mathf.Abs(volume - _positionalMultiplier) < ProxVolumeEpsilon && !silent) return;
            _positionalMultiplier = volume;
            ApplyVolume();
        }
    }
}

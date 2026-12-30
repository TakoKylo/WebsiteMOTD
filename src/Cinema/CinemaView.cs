using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace WebsiteMOTD
{
    /// <summary>
    /// What a player sees: the cinema in place of the rink for as long as it is on, and the rink back as it was
    /// after. Nothing of the level is destroyed for that, only hidden and silenced. The parts of the cinema that
    /// do something have a class each, and all of them come and go with this one.
    ///
    /// Servers often run CompetitiveAdjustments beside this, and it can make the rink larger. So the cinema isn't
    /// part of the level (see <see cref="CinemaShell"/>), and what that mod draws by itself is off as well.
    /// </summary>
    internal static class CinemaView
    {
        private static EventListener listener;
        private static Level level;
        private static Coroutine raising;
        private static bool wanted;
        private static GameObject palace, street, lobby, hall;

        private const float LookAgainSeconds = 0.5f, JustJoinedSeconds = 1f;
        private const float NoReach = 0.001f;
        /// <summary>
        /// What the game has joined into one mesh can't be made larger. CompetitiveAdjustments switches it off, and an
        /// object of this name draws it at the new size in every frame, whether it is hidden or not.
        /// </summary>
        private const string Redrawer = "CompAdjustProxyDrawer";

        private static readonly List<Renderer> hidden = new List<Renderer>(), renderers = new List<Renderer>();
        private static readonly List<AudioSource> silenced = new List<AudioSource>(), sources = new List<AudioSource>();
        private static readonly HashSet<Behaviour> off = new HashSet<Behaviour>();
        private static readonly Dictionary<Light, float> reaches = new Dictionary<Light, float>();
        private static readonly List<GameObject> putAway = new List<GameObject>();
        private static float nextLook, levelSince;
        private static readonly List<CrowdPosition> emptied = new List<CrowdPosition>();
        private static readonly List<Object> owned = new List<Object>();
        private static Scene scene;
        private static bool sawStreet, sawHall;      // see Drawing

        /// <summary>Whether the player is looking at the cinema.</summary>
        public static bool IsUp => palace;

        public static Transform Root => palace ? palace.transform : null;
        public static Level Level => level;

        /// <summary>The scene the level is in, whose light and sky belong to the cinema while it is up.</summary>
        public static bool SceneIsStill => scene.IsValid() && SceneManager.GetActiveScene() == scene;

        public static void Start()
        {
            if (listener != null) return;
            listener = new EventListener();
            listener.Subscribe<LevelSpawned>(message => { level = message.Level; levelSince = Time.unscaledTime; Refresh(); });
            listener.Subscribe<LevelDespawned>(message => { level = null; Refresh(); });
            listener.Subscribe<CrowdPositionSpawned>(message => { if (IsUp) CinemaRunner.NextFrame(SendCrowdHome); });
            level = Object.FindAnyObjectByType<Level>();
            Cinema.Changed += Refresh;
            CinemaRunner.Ticked += Tick;
            CinemaRunner.LateTicked += LateTick;
            CinemaHud.Start();
            Refresh();
        }

        public static void Stop()
        {
            if (listener == null) return;
            listener.Dispose();
            listener = null;
            level = null;
            Refresh();
            CinemaHud.Stop();
        }

        private static void Refresh()
        {
            bool want = Cinema.IsOn && level;
            if (want == wanted) return;
            wanted = want;
            if (want) raising = CinemaRunner.Run(Raise());
            else TakeDown();
        }

        // ---- up ----

        private static IEnumerator Raise()
        {
            CinemaHud.ShowTitleCard(Time.unscaledTime - levelSince < JustJoinedSeconds);
            CinemaShell.Use(typeof(CinemaView), level);
            // The queue is the cinema's now, for this player too.
            Plugin.RefreshWorldScreens();
            var watch = Stopwatch.StartNew();
            yield return null;
            yield return CinemaBundle.Load();
            long loaded = watch.ElapsedMilliseconds;
            scene = SceneManager.GetActiveScene();
            var made = CinemaBundle.Model ? Object.Instantiate(CinemaBundle.Model, Vector3.zero, Quaternion.identity) : MakePlain();
            SceneManager.MoveGameObjectToScene(made, level.gameObject.scene);
            made.name = "MOTD Cinema";
            palace = made;
            street = Part("Street");
            lobby = Part("Lobby");
            hall = Part("Hall");
            // A rope before the stairs, for where they lead into a wall
            var closed = lobby ? lobby.transform.Find("Closed") : null;
            if (closed) closed.gameObject.SetActive(!Cinema.HasLeftSide);
            PutRinkAway();
            SendCrowdHome();
            RenderPipelineManager.beginCameraRendering += Drawing;
            CinemaLight.Start();
            CinemaShow.Start();
            CinemaDoors.Start();
            CinemaBoards.Start();
            CinemaSound.Start();
            CinemaUsher.Start();
            CinemaProps.Start();
            CinemaCrumbs.Start();
            CinemaStaff.Start();
            CinemaPlay.Start();
            CinemaLook.Start();
            Plugin.Log("Cinema: up after " + watch.ElapsedMilliseconds + " ms, " + loaded + " of them to load it.");
            raising = null;
            CinemaHud.LiftTitleCard();
        }

        private static GameObject Part(string name)
        {
            var part = palace.transform.Find(name);
            return part ? part.gameObject : null;
        }

        /// <summary>Everything where the cinema is but the people. Other mods can add to it at any time.</summary>
        private static void PutRinkAway()
        {
            nextLook = Time.unscaledTime + LookAgainSeconds;
            CinemaShell.KeepClear();
            foreach (var one in CinemaShell.Around(level))
            {
                one.GetComponentsInChildren(true, renderers);
                foreach (var renderer in renderers) Hide(renderer);
                one.GetComponentsInChildren(true, sources);
                foreach (var source in sources)
                {
                    if (source.mute) continue;
                    source.mute = true;
                    silenced.Add(source);
                }
                foreach (var zone in one.GetComponentsInChildren<AudioReverbZone>(true)) SwitchOff(zone);
                // Its reflection probe has to stay on. Unity looks up only now and then which one a part mirrors, and
                // ice that is asked while there is none goes on mirroring the sky after. Players here mirror none,
                // see CinemaLight.
            }
            // The level's one live lamp stays, see CinemaLight. What was painted into its walls lights nobody.
            foreach (var light in Object.FindObjectsByType<Light>())
                if (!light.bakingOutput.isBaked && !light.transform.IsChildOf(palace.transform) && !(light.type == LightType.Directional && light.transform.IsChildOf(level.transform)) && !CinemaShell.IsSomebodys(light, level)) PutOut(light);
            // Nobody skates here, so nobody leaves a trail.
            foreach (var trail in Object.FindObjectsByType<TrailRenderer>()) Hide(trail);
            var redrawer = GameObject.Find(Redrawer);
            if (!redrawer) return;
            redrawer.SetActive(false);
            putAway.Add(redrawer);
        }

        private static void Hide(Renderer renderer)
        {
            if (renderer.forceRenderingOff) return;
            renderer.forceRenderingOff = true;
            hidden.Add(renderer);
        }

        /// <summary>
        /// A mod may switch its lamps on and off all the time, as OpenWorldPracticeMod does with its street lights, so
        /// their switches are left alone and it is their light that doesn't get anywhere.
        /// </summary>
        private static void PutOut(Light light)
        {
            if (light.type != LightType.Point && light.type != LightType.Spot)
            {
                SwitchOff(light);
                return;
            }
            if (light.range <= NoReach) return;
            reaches[light] = light.range;
            light.range = NoReach;
        }

        private static void SwitchOff(Behaviour part)
        {
            if (!part.enabled) return;
            part.enabled = false;
            off.Add(part);
        }

        /// <summary>The spectators in the stands belong to the crowd's manager, which counts by the places they sit at.</summary>
        private static void SendCrowdHome()
        {
            if (!IsUp || !level) return;
            foreach (var position in level.GetComponentsInChildren<CrowdPosition>(true))
            {
                if (!emptied.Contains(position)) emptied.Add(position);
                EventManager.Trigger(new CrowdPositionDespawned(position));
            }
        }

        // ---- and down ----

        private static void TakeDown()
        {
            CinemaRunner.Stop(raising);
            raising = null;
            RenderPipelineManager.beginCameraRendering -= Drawing;
            bool wasUp = IsUp;
            CinemaLook.Stop();
            CinemaPlay.Stop();
            CinemaHands.Stop();
            CinemaLitter.Stop();
            CinemaStaff.Stop();
            CinemaCrumbs.Stop();
            CinemaProps.Stop();
            CinemaUsher.Stop();
            CinemaSound.Stop();
            CinemaBoards.Stop();
            CinemaDoors.Stop();
            CinemaShow.Stop();
            CinemaLight.Stop();
            if (palace)
            {
                palace.SetActive(false);    // it is only gone at the end of the frame
                Object.Destroy(palace);
            }
            palace = street = lobby = hall = null;
            foreach (var renderer in hidden) if (renderer) renderer.forceRenderingOff = false;
            foreach (var source in silenced) if (source) source.mute = false;
            foreach (var part in off) if (part) part.enabled = true;
            foreach (var one in reaches) if (one.Key) one.Key.range = one.Value;
            foreach (var one in putAway) if (one) one.SetActive(true);
            foreach (var position in emptied) if (position && level) EventManager.Trigger(new CrowdPositionSpawned(position));
            foreach (var thing in owned) if (thing) Object.Destroy(thing);
            hidden.Clear();
            silenced.Clear();
            off.Clear();
            reaches.Clear();
            putAway.Clear();
            emptied.Clear();
            owned.Clear();
            CinemaShell.Leave(typeof(CinemaView));
            CinemaBundle.Unload();
            Plugin.RefreshWorldScreens();
            CinemaHud.DropTitleCard();
            if (wasUp) Plugin.Log("Cinema: down, the rink is back.");
        }

        // ---- every frame ----

        private static void Tick()
        {
            if (!IsUp) return;
            if (level && Time.unscaledTime >= nextLook) PutRinkAway();
            CinemaDoors.Tick();
            CinemaBoards.Tick();
            CinemaHands.Tick();
            CinemaPlay.Tick();
            CinemaLitter.Tick();
        }

        // After the browser's picture is in, players have moved and the camera is where it will be.
        private static void LateTick()
        {
            if (!IsUp) return;
            CinemaLook.LateTick();
            CinemaShow.LateTick();
            CinemaStaff.LateTick();
            CinemaLight.LateTick();
            CinemaHands.LateTick();
            CinemaPlay.LateTick();
            CinemaProps.LateTick();
            CinemaCrumbs.LateTick();
            CinemaSound.LateTick();
            ShowRooms();
        }

        /// <summary>
        /// Only what can be seen from where the camera is: the street through the glass of the entrance, and the
        /// hall from the lobby, where it shows in the gaps between its doors. An open door of the hall shows both.
        /// </summary>
        private static void ShowRooms()
        {
            bool open = CinemaDoors.HallOpen > 0f, toStreet = sawStreet || open || SeesStreet(CinemaLook.Eye), toHall = sawHall || open || SeesHall(CinemaLook.Eye);
            sawStreet = sawHall = false;
            if (!street || !lobby || !hall) return;
            Show(street, toStreet);
            Show(hall, toHall);
        }

        /// <summary>From the lobby, from the stairs, and from the lounge through its window, also from the balcony's door behind that.</summary>
        private static bool SeesStreet(Vector3 at) => at.z < CinemaPlan.LobbyTo + 1f || at.IsStairwell() || at.IsUpstairs() && at.z < 1.5f && Mathf.Abs(at.x - CinemaPlan.BalconyDoorX) < 3f;

        private static bool SeesHall(Vector3 at) => at.z > CinemaPlan.Doors;

        /// <summary>
        /// Where the last picture was really taken from: another mod may have a camera of its own, or move the
        /// player's after us.
        /// </summary>
        private static void Drawing(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || camera.targetTexture) return;
            var at = camera.transform.position;
            sawStreet |= SeesStreet(at);
            sawHall |= SeesHall(at);
        }

        private static void Show(GameObject part, bool on)
        {
            if (part.activeSelf != on) part.SetActive(on);
        }

        // ---- without the model ----

        /// <summary>
        /// What there is when the file with the model is missing: the floors and walls themselves, in plain colours,
        /// so that nobody walks into something they can't see.
        /// </summary>
        private static GameObject MakePlain()
        {
            var root = new GameObject();
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material Paint(Color color)
            {
                var material = new Material(lit) { color = color };
                owned.Add(material);
                return material;
            }
            var paints = new Dictionary<CinemaPlan.Kind, Material>
            {
                [CinemaPlan.Kind.Floor] = Paint(new Color(0.25f, 0.09f, 0.10f)), [CinemaPlan.Kind.Wall] = Paint(new Color(0.42f, 0.36f, 0.30f)),
                [CinemaPlan.Kind.Furniture] = Paint(new Color(0.45f, 0.08f, 0.10f)),
            };
            foreach (var solid in CinemaPlan.Solids())
            {
                if (solid.Kind == CinemaPlan.Kind.Unseen) continue;
                var part = GameObject.CreatePrimitive(solid.Round ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                Object.DestroyImmediate(part.GetComponent<Collider>());
                part.name = solid.Name;
                part.transform.SetParent(root.transform, false);
                part.transform.SetLocalPositionAndRotation(new Vector3(solid.X, solid.Y, solid.Z), Quaternion.Euler(solid.Pitch, solid.Yaw, 0f));
                part.transform.localScale = new Vector3(solid.SizeX, solid.Round ? solid.SizeY / 2f : solid.SizeY, solid.SizeZ);
                part.GetComponent<Renderer>().sharedMaterial = paints[solid.Kind];
            }
            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(screen.GetComponent<Collider>());
            screen.name = "Plain Screen";
            screen.transform.SetParent(root.transform, false);
            screen.transform.localPosition = new Vector3(0f, CinemaPlan.ScreenMiddle, CinemaPlan.StageEnd - 0.1f);
            screen.transform.localScale = new Vector3(CinemaPlan.ScreenWidth, CinemaPlan.ScreenHeight, 1f);
            var cloth = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            owned.Add(cloth);
            screen.GetComponent<Renderer>().sharedMaterial = cloth;
            Plugin.LocalChat("The files of the cinema are missing or damaged, so you see a plain one. Subscribing to the mod again gets them back.");
            return root;
        }
    }
}

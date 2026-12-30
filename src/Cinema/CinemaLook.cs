using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// Where the player looks. On the ice the mouse moves the stick, and the view rests on it. Here nobody has one:
    /// the mouse turns the view itself, all the way round, and the player goes where it points (see
    /// <see cref="Heading"/>). Taking a seat turns it to the picture, and close to that it narrows until the picture
    /// is as big as the player wants it.
    /// </summary>
    internal static class CinemaLook
    {
        private const float Steepest = 85f, SeatTurn = 130f;        // degrees up and down, and to both sides in a seat
        private const float SitSeconds = 0.8f, StandSeconds = 0.35f, PlaySeconds = 0.6f, LeaveSeconds = 0.45f;
        private const float PlayPitch = 14f;                        // how somebody at a machine holds their head
        private const float OnPicture = 18f, OffPicture = 48f;      // degrees away from it: all of its size, and none
        private const float NarrowSeconds = 1.1f, WidenSeconds = 0.5f;
        private const float SendAgainSeconds = 0.25f;
        /// <summary>From a seat the camera is as high as if one stood: nobody wants a helmet in the picture.</summary>
        private const float Lift = CinemaPlan.SeatSink - 0.03f;
        private const float FillLeast = 0.34f, FillMost = 1f, FillFirst = 0.66f, FillStep = 0.055f;

        private static readonly Vector3 Screen = new Vector3(0f, CinemaPlan.ScreenMiddle, CinemaPlan.ScreenZ);

        private static bool canTurn;            // this build of the game has what it takes
        private static PlayerBody body;
        private static float yaw, pitch;        // in degrees, 0 towards the screen and level

        private static BaseCamera current;
        private static BaseCamera held;         // the player's camera, and where on the body it belongs
        private static Vector3 home;
        private static int seat = -1;
        private static int game = -1;           // which machine they play at
        private static int played = -1;         // the same, as the mouse knows it
        private static Pose shown, from;        // the view in the last frame, and the one it glides away from
        private static float come = 1f, comeSeconds;    // how far it has come from there, and how long that takes
        private static bool comeTurning;        // not only the place, but also where it looks
        private static float gameView, near;    // the angle of the view at a machine, and how far it has got to that
        private static float narrow;            // how far it has closed in on the picture
        private static float fill = FillFirst;  // how much of the view the picture takes then, set with the wheel

        private static readonly Dictionary<BaseCamera, Pose> moved = new Dictionary<BaseCamera, Pose>();    // from where in the level

        /// <summary>Where the camera is, and which way it looks.</summary>
        public static Vector3 Eye => shown.position;
        public static Vector3 Ahead => shown.rotation * Vector3.forward;
        /// <summary>The camera of the player on this machine, while they have a body and nothing else shows. Null otherwise.</summary>
        public static Camera Lens => held ? held.UnityCamera : null;

        public static void Start()
        {
            LetGo();
            body = null;
            FindCamera();
            Remember();
            if (canTurn) Cinema.FollowView(true);
        }

        public static void Stop()
        {
            Cinema.FollowView(false);
            LetGo();
            foreach (var one in moved)
            {
                if (!one.Key) continue;
                one.Key.transform.SetLocalPositionAndRotation(one.Value.position, one.Value.rotation);
                one.Key.SetFieldOfView(SettingsManager.Fov);
            }
            moved.Clear();
            current = null;
            if (lastFree) PutFree(lastFree, freeHome.position, freeHome.rotation.eulerAngles);
            lastFree = null;
        }

        private static void FindCamera()
        {
            if (!current || !current.IsEnabled) current = CameraManager.GetActiveCamera();
        }

        private static void Remember()
        {
            if (current) shown = new Pose(current.transform.position, current.transform.rotation);
        }

        public static void LateTick()
        {
            FindCamera();
            var me = PlayerRegistry.LocalPlayer;
            if (current is PlayerCamera)
            {
                if (canTurn && me && me.PlayerBody && me.PlayerCamera == current) Place(me.PlayerBody);
                else LetGo();
            }
            else
            {
                LetGo();
                if (current is SpectatorCamera free) KeepInside(free);
                else if (current) LookAtHouse(current);
            }
            Remember();
            TurnHeads();
        }

        // ---- the mouse ----

        /// <summary>Right after the game has read the keys, and before it sends them.</summary>
        [HarmonyPatch(typeof(PlayerInput), "UpdateInputs")]
        private static class TurnPatch
        {
            private static bool Prepare() => canTurn = MOTDPatchGuard.HasMethod(typeof(PlayerInput), "UpdateInputs") && MOTDPatchGuard.HasMethod(typeof(PlayerInput), "UpdateLookAngle");
            private static void Postfix(PlayerInput __instance)
            {
                if (IsMine(__instance)) Turn(__instance);
            }
        }

        [HarmonyPatch(typeof(PlayerInput), "UpdateLookAngle")]
        private static class NoRestingPatch
        {
            private static bool Prepare() => MOTDPatchGuard.HasMethod(typeof(PlayerInput), "UpdateLookAngle");
            private static bool Prefix(PlayerInput __instance) => !canTurn || !IsMine(__instance);
        }

        private static bool IsMine(PlayerInput input) => CinemaView.IsUp && input.Player && input.Player.IsLocalPlayer && input.Player.PlayerBody;

        private static void Turn(PlayerInput input)
        {
            if (body != input.Player.PlayerBody)
            {
                body = input.Player.PlayerBody;
                yaw = body.transform.eulerAngles.y;
                // Up to the marquee from across the street, and level from the doors on
                pitch = -Mathf.Lerp(9f, -1.5f, (body.transform.position.z + 41f) / 7f);
            }
            bool sits = Cinema.LocalSeat >= 0;
            // From the booth one comes out by the curtain, and looks at what falls out of it.
            if (CinemaPlay.IsBooth(played) && !CinemaPlay.IsPlaying)
            {
                yaw = CinemaBooth.EntryYaw;
                pitch = 0f;
            }
            played = CinemaPlay.Mine;
            if (CinemaPlay.IsPlaying)
            {
                // The mouse is for the game.
                yaw = CinemaPlay.YawAt(CinemaPlay.Mine);
                pitch = PlayPitch;
            }
            else if (!GlobalStateManager.UIState.IsGameMouseInputBlocked && !MOTDUI.IsAnyOverlayVisible)
            {
                var mouse = InputManager.StickAction.ReadValue<Vector2>();
                float speed = SettingsManager.LookSensitivity / 2f;
                // Up close a push of the mouse goes as far across the picture as it does from afar.
                if (narrow > 0f && held) speed *= Mathf.Tan(held.UnityCamera.fieldOfView * Mathf.Deg2Rad / 2f) / Mathf.Tan(SettingsManager.Fov * Mathf.Deg2Rad / 2f);
                if (!float.IsNaN(mouse.x)) yaw += mouse.x * speed;
                if (!float.IsNaN(mouse.y)) pitch = Mathf.Clamp(pitch - mouse.y * speed, -Steepest, Steepest);
                if (seat >= 0 && InputManager.LookAction.WasPressedThisFrame()) FacePicture();
            }
            yaw = Mathf.DeltaAngle(0f, yaw);
            if (sits) yaw = Mathf.Clamp(yaw, -SeatTurn, SeatTurn);

            // To the server and the others it is as if the look key were held all the time. The body turns along,
            // but not in a seat: there it faces the screen, and only the head turns.
            input.TrackInput.ClientValue = false;
            input.LookInput.ClientValue = true;
            var head = CinemaPlay.IsBooth(played) ? CinemaBooth.Look() : new Vector2(pitch, sits ? yaw : 0f);
            input.LookAngleInput.ClientValue = VectorMath.Vector2Clamp(head, input.MinimumLookAngle, input.MaximumLookAngle);
            var heading = input.StickRaycastOriginAngleInput;
            heading.ClientValue = Heading.Pack(input, yaw);
            // The game sends this once when it changes, and it can get lost.
            if (Time.timeAsDouble - heading.LastSentTime > SendAgainSeconds) heading.LastSentValue = Vector2.one * 1000f;
        }

        // ---- the view ----

        /// <summary>
        /// The camera goes where the player's eyes are. The server puts a player into a seat, or on their feet, from
        /// one moment to the next, and the view glides there from where it was.
        /// </summary>
        private static void Place(PlayerBody mine)
        {
            if (held != current)
            {
                LetGo();
                held = current;
                home = held.transform.localPosition;
            }
            if (seat != Cinema.LocalSeat)
            {
                seat = Cinema.LocalSeat;
                if (seat >= 0) FacePicture();
                else GlideFromHere(StandSeconds, false);
                // But not from the hall to the street.
                if ((EyeOf(mine) - shown.position).sqrMagnitude > 64f) come = 1f;
            }
            if (game != CinemaPlay.Mine)
            {
                game = CinemaPlay.Mine;
                GlideFromHere(game >= 0 ? PlaySeconds : LeaveSeconds, true);
                if ((EyeOf(mine) - shown.position).sqrMagnitude > 64f) come = 1f;
            }
            if (seat >= 0) Zoom();

            var eye = EyeOf(mine);
            var view = Quaternion.Euler(pitch, yaw, 0f);
            if (game >= 0) CinemaPlay.View(out eye, out view, out gameView);
            if (come < 1f)
            {
                come = Mathf.MoveTowards(come, 1f, Time.unscaledDeltaTime / comeSeconds);
                float share = Mathf.SmoothStep(0f, 1f, come);
                eye = Vector3.Lerp(from.position, eye, share);
                if (comeTurning) view = Quaternion.Slerp(from.rotation, view, share);
            }
            held.transform.SetPositionAndRotation(eye, view);

            if (game >= 0 || near > 0f)
            {
                near = Mathf.MoveTowards(near, game >= 0 ? 1f : 0f, Time.unscaledDeltaTime / (game >= 0 ? PlaySeconds : LeaveSeconds));
                held.UnityCamera.fieldOfView = Mathf.Lerp(SettingsManager.Fov, gameView, Mathf.SmoothStep(0f, 1f, near));
                return;
            }
            float close = seat < 0 ? 0f : 1f - Mathf.InverseLerp(OnPicture, OffPicture, Vector3.Angle(view * Vector3.forward, Screen - eye));
            if (close <= 0f && narrow <= 0f) return;
            narrow = Mathf.MoveTowards(narrow, close, Time.unscaledDeltaTime / (close > narrow ? NarrowSeconds : WidenSeconds));
            float normal = SettingsManager.Fov;
            held.UnityCamera.fieldOfView = Mathf.Lerp(normal, Mathf.Min(normal, PictureView(held.UnityCamera)), Mathf.SmoothStep(0f, 1f, narrow));
        }

        private static Vector3 EyeOf(PlayerBody mine)
        {
            if (seat < 0) return mine.transform.position + Vector3.up * home.y;
            var at = CinemaPlan.Seats[seat];
            return new Vector3(at.X, at.Y - CinemaPlan.SeatSink + home.y + Lift, at.Z);
        }

        private static void GlideFromHere(float seconds, bool turning)
        {
            from = shown;
            come = 0f;
            comeSeconds = seconds;
            comeTurning = turning;
        }

        private static void FacePicture()
        {
            GlideFromHere(SitSeconds, true);
            var to = Screen - EyeOf(body);
            yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        }

        /// <summary>The angle that shows the picture as big as the player wants it, from where they sit.</summary>
        private static float PictureView(Camera camera)
        {
            float away = Vector3.Distance(camera.transform.position, Screen);
            float half = Mathf.Max(CinemaPlan.ScreenHeight / 2f, CinemaPlan.ScreenWidth / 2f / camera.aspect) / fill;
            return 2f * Mathf.Atan(half / away) * Mathf.Rad2Deg;
        }

        // The wheel turns the blade of a stick, and nobody has one here.
        private static void Zoom()
        {
            if (!InputUtils.IsGameplayInputAllowed() || MOTDUI.IsAnyOverlayVisible) return;
            int turned = (InputManager.BladeAngleUpAction.WasPerformedThisFrame() ? 1 : 0) - (InputManager.BladeAngleDownAction.WasPerformedThisFrame() ? 1 : 0);
            if (turned != 0) fill = Mathf.Clamp(fill + turned * FillStep, FillLeast, FillMost);
        }

        private static void LetGo()
        {
            if (held)
            {
                held.transform.localPosition = home;
                if (narrow > 0f || near > 0f) held.SetFieldOfView(SettingsManager.Fov);
            }
            held = null;
            narrow = near = 0f;
            seat = game = -1;
            come = 1f;
        }

        // ---- heads ----

        internal const float EyesUp = 1.8f;

        /// <summary>
        /// The game turns the heads of those who say where they look. The others, bots and players without the mod,
        /// look straight ahead, and in the hall at the film: everybody somewhere around the middle of the screen, and
        /// never quite still.
        /// </summary>
        private static void TurnHeads()
        {
            foreach (var one in PlayerRegistry.GetPlayerBodies())
            {
                if (!one || !one.Player || !one.PlayerMesh) continue;
                var input = one.Player.PlayerInput;
                if (!input) continue;
                if (input.LookInput.ServerValue || input.TrackInput.ServerValue)
                {
                    // Of everybody who was here before this player came, the game has the eyes at their feet, and they would look at the floor.
                    if (one.PlayerCamera && one.PlayerCamera.transform.localPosition == Vector3.zero) one.PlayerCamera.transform.localPosition = Vector3.up * EyesUp;
                    continue;
                }
                var at = one.transform.position + Vector3.up * 1.7f + one.transform.forward * 10f;
                if (one.transform.position.IsInHall())
                {
                    float own = one.Player.OwnerClientId % 97 * 7.3f, t = Time.time * 0.13f;
                    at = Screen + new Vector3((Mathf.PerlinNoise(own, t) - 0.5f) * 15f, (Mathf.PerlinNoise(t, own) - 0.5f) * 7f, 0f);
                }
                one.PlayerMesh.LookAt(at, Time.deltaTime * 0.35f);
            }
        }

        // ---- choosing a team ----

        /// <summary>The cameras that have a place of their own over the rink show the front of the house.</summary>
        private static void LookAtHouse(BaseCamera camera)
        {
            if (!moved.ContainsKey(camera)) moved[camera] = new Pose(camera.transform.localPosition, camera.transform.localRotation);
            float t = Time.unscaledTime;
            var from = new Vector3(2.4f * Mathf.Sin(t * 0.09f), CinemaPlan.Road + 1.9f + 0.25f * Mathf.Sin(t * 0.13f), -46.4f);
            var to = new Vector3(0.5f * Mathf.Sin(t * 0.07f + 1f), CinemaPlan.Deck + 5.6f, CinemaPlan.Facade);
            camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            camera.UnityCamera.fieldOfView = 68f;
        }

        // ---- looking on ----

        // Across the street, with all of the house in view
        private static readonly Vector3 FreeStart = new Vector3(0f, CinemaPlan.Road + 2.6f, -46.2f), FreeStartAngles = new Vector3(-12f, 0f, 0f);

        private static readonly FieldInfo FreeTarget = AccessTools.Field(typeof(SpectatorCamera), "position"), FreeSpeed = AccessTools.Field(typeof(SpectatorCamera), "positionVelocity");
        private static readonly FieldInfo[] FreePitch = { AccessTools.Field(typeof(SpectatorCamera), "pitch"), AccessTools.Field(typeof(SpectatorCamera), "targetPitch") },
            FreeYaw = { AccessTools.Field(typeof(SpectatorCamera), "yaw"), AccessTools.Field(typeof(SpectatorCamera), "targetYaw") };
        private static SpectatorCamera lastFree;
        private static Pose freeHome;
        private static Vector3 lastPlace;

        /// <summary>The game moves the free camera smoothly to where it thinks it should be, so that has to be told too.</summary>
        private static void PutFree(SpectatorCamera camera, Vector3 at, Vector3 angles)
        {
            angles = VectorMath.WrapEulerAngles(angles);
            camera.transform.SetPositionAndRotation(at, Quaternion.Euler(angles));
            FreeTarget?.SetValue(camera, at);
            FreeSpeed?.SetValue(camera, Vector3.zero);
            foreach (var field in FreePitch) field?.SetValue(camera, angles.x);
            foreach (var field in FreeYaw) field?.SetValue(camera, angles.y);
        }

        /// <summary>The free camera stays in the rooms, and goes from one to the next through the doors.</summary>
        private static void KeepInside(SpectatorCamera camera)
        {
            if (camera != lastFree)
            {
                lastFree = camera;
                freeHome = new Pose(camera.transform.position, camera.transform.rotation);
                lastPlace = FreeStart;
                PutFree(camera, FreeStart, FreeStartAngles);
            }
            var at = camera.transform.position;
            var allowed = Slide(lastPlace, at);
            lastPlace = allowed;
            if (allowed == at) return;
            camera.transform.position = allowed;
            if (FreeTarget != null) FreeTarget.SetValue(camera, Slide(allowed, (Vector3)FreeTarget.GetValue(camera)));
        }

        // As far as it goes, one direction after the other, so that it slides along walls, and around the box office.
        private static Vector3 Slide(Vector3 from, Vector3 to)
        {
            if (IsRoom(to)) return to;
            var middle = new Vector3(0f, to.y, CinemaPlan.BoxOfficeZ);
            var outwards = to - middle;
            if (outwards.magnitude < CinemaPlan.BoxOfficeRadius + Off)
            {
                outwards.x += to.x < 0f ? -0.03f : 0.03f;    // straight at its middle it goes round one side
                var round = middle + outwards.normalized * (CinemaPlan.BoxOfficeRadius + Off + 0.01f);
                if (IsRoom(round)) return round;
            }
            var at = from;
            for (int axis = 0; axis < 3; axis++)
            {
                var tried = at;
                tried[axis] = to[axis];
                if (IsRoom(tried)) at = tried;
            }
            return at;
        }

        private const float Off = CinemaPlan.CameraOff;

        private static bool IsRoom(Vector3 p) => CinemaPlan.IsRoom(p.x, p.y, p.z);
    }
}

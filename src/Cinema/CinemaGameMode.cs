using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace WebsiteMOTD
{
    public sealed class CinemaConfig : PublicGameModeConfig
    {
    }

    /// <summary>
    /// The cinema as one of the game's own modes, running on the server. There is nothing to win: everybody on a
    /// team starts in the street outside and is free to go in, find a seat and watch what the queue plays.
    ///
    /// It stays in warmup with the clock stopped. Nobody has a position to pick, so players go from choosing a
    /// team straight to the red carpet, and "select position" in the pause menu takes them back there.
    ///
    /// Nobody has a stick either, and the game takes a player without one for somebody who isn't there: it would
    /// leave their body standing when they go. So here every body is put up and taken away by this mode itself.
    /// </summary>
    public sealed class CinemaGameMode : PublicGameMode<CinemaConfig>
    {
        // The game writes a settings file for every mode that has none, and this one has nothing to set.
        private const string SettingsVariable = "PUCK_CINEMA_GAME_MODE_CONFIG";
        private const float FallenThrough = -4f, TooHigh = 40f;
        /// <summary>How far from a seat one can take it.</summary>
        internal const float SeatReach = 5f;

        /// <summary>Somebody who is in the cinema with a body.</summary>
        private sealed class Guest
        {
            public Walker Walker;
            public CinemaBot Bot;       // null for people
            public int Seat = -1;
            public bool Plays;          // at one of the machines, see CinemaPlay
            public Pose Held;           // where they are kept while they sit or play
            public bool LetGo;          // of the keys that got them here, so that the next push is meant
            public bool Rises;
            public bool IsHeld => Seat >= 0 || Plays;
        }

        private readonly Dictionary<Player, Guest> guests = new Dictionary<Player, Guest>();
        private EventListener listener;
        private int nextStart;

        internal static CinemaGameMode Running { get; private set; }

        public CinemaGameMode()
            : base("./cinema_game_mode_config.json", "--cinemaGameModeConfigPath", "--cinemaGameModeConfig", SettingsVariable)
        {
        }

        protected override bool CanCreateMatch => false;
        protected override bool CanLeaveWarmup => false;
        protected override bool HasWarmupPucks => false;
        protected override PlayerPropAllowance PlayerPropAllowance => PlayerPropAllowance.Never;
        protected override bool IsMusicPhase(GamePhase gamePhase) => false;

        // ---- lifecycle ----

        public override bool Initialize(Level level, ServerManager serverManager, GameManager gameManager, ChatManager chatManager, ReplayManager replayManager, VoteManager voteManager, AudioManager audioManager)
        {
            if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable(SettingsVariable))) System.Environment.SetEnvironmentVariable(SettingsVariable, "{}");
            if (!base.Initialize(level, serverManager, gameManager, chatManager, replayManager, voteManager, audioManager)) return false;
            GameManager.Server_StopTicking();
            return true;
        }

        // The first thing Initialize does that has the level, and still before anybody is let in.
        protected override void HandleConfigLoaded()
        {
            base.HandleConfigLoaded();
            Config.goalieCreaseProtection = false;
            Running = this;
            nextStart = 0;
            CinemaShell.Use(this, Level);
            PhysicsManager.OnBeforeSimulate += Walk;
            PhysicsManager.OnAfterSimulate += Tick;
            listener = new EventListener();
            listener.Subscribe<PlayerJumpInput>(message => { if (IsSitting(message.Player)) guests[message.Player].Rises = true; });
            Cinema.ServerTurn(true);
        }

        public override bool Dispose()
        {
            if (!IsInitialized) return false;
            Running = null;
            PhysicsManager.OnBeforeSimulate -= Walk;
            PhysicsManager.OnAfterSimulate -= Tick;
            listener.Dispose();
            listener = null;
            Passing.Stop();
            // The next mode wouldn't see these bodies without sticks, and would put up a second one for everybody. It may
            // be another mod's /mode that switches, so go by whether the server goes on. Once it has closed they are gone.
            bool goesOn = NetworkManager.Singleton && NetworkManager.Singleton.IsListening;
            if (goesOn)
                foreach (var player in guests.Keys.ToList()) TakeAway(player);
            guests.Clear();
            CinemaShell.Leave(this);
            CinemaSnacks.ServerStop();
            CinemaPlay.ServerStop();
            if (goesOn)
                foreach (var player in PlayerRegistry.GetPlayers())
                    if (player.IsSpectatorCameraSpawned) player.Server_SpawnSpectatorCamera(Vector3.zero, Quaternion.identity);
            Cinema.ServerTurn(false);
            return base.Dispose();
        }

        protected override void RegisterChatCommands()
        {
            base.RegisterChatCommands();
            ChatCommands.Add(new ChatCommand(new[] { "/sit" }, "", "Take the nearest free seat", (player, _) =>
            {
                string problem = SitNearby(player);
                if (problem != null) Server_SendErrorMessage(player, problem);
            }));
        }

        // ---- players coming and going ----

        protected override void PreparePlayerForGamePhase(Player player, GamePhase gamePhase)
        {
            player.Server_CancelDelayedGameState();
            LetIn(player);
        }

        private void LetIn(Player player)
        {
            if (PlayerUtils.IsPlayingTeam(player.Team))
            {
                if (player.Phase == PlayerPhase.Play) StartOutside(player);
                else player.Server_SetGameState(PlayerPhase.Play, null, PlayerRole.Attacker);
            }
            else if (player.Phase == PlayerPhase.Spectate) SpectateFromOutside(player);
        }

        protected override void HandlePlayerPhaseChanged(Player player, PlayerPhase oldPhase, PlayerPhase newPhase)
        {
            // The base starts players where their position is, and here they have none.
            if (newPhase == PlayerPhase.Play) StartOutside(player);
            else if (newPhase == PlayerPhase.Spectate) SpectateFromOutside(player);
            else
            {
                TakeAway(player);
                base.HandlePlayerPhaseChanged(player, oldPhase, newPhase);
            }
        }

        protected override void HandlePlayerTeamChangeRequested(Player player, PlayerTeam team)
        {
            // The team is the jersey and nothing else, so everybody goes straight in.
            if (PlayerUtils.IsPlayingTeam(team)) player.Server_SetGameState(PlayerPhase.Play, team, PlayerRole.Attacker);
            else base.HandlePlayerTeamChangeRequested(player, team);
        }

        protected override void HandlePlayerPositionSelectRequested(Player player)
        {
            if (PlayerUtils.IsPlayingTeam(player.Team)) LetIn(player);
        }

        protected override void HandlePlayerPositionClaimRequested(Player player, PlayerPosition position)
        {
        }

        protected override void HandlePlayerPositionChanged(Player player, PlayerPosition oldPlayerPosition, PlayerPosition newPlayerPosition)
        {
            // Only bots get one here: it is how the game brings them in.
            if (newPlayerPosition == null || !player.IsBot) return;
            LetIn(player);
        }

        protected override void HandlePlayerLeft(Player player)
        {
            TakeAway(player);
            CinemaSnacks.ServerForget(player);
            base.HandlePlayerLeft(player);
        }

        private void StartOutside(Player player)
        {
            TakeAway(player);
            if (player.SpectatorCamera && player.SpectatorCamera.NetworkObject.IsSpawned) player.SpectatorCamera.NetworkObject.Despawn();
            var start = FreeStart(player);
            player.Server_SpawnPlayerBody(new Vector3(start.X, start.Y, start.Z), Quaternion.identity, PlayerRole.Attacker);
            if (!player.PlayerBody) return;     // the game has said why
            var walker = new Walker(player);
            guests[player] = new Guest { Walker = walker, Bot = player.IsBot ? new CinemaBot(this, player, walker) : null };
        }

        /// <summary>The body with all that belongs to it, and the stick of somebody who comes from the ice.</summary>
        private void TakeAway(Player player)
        {
            bool sat = IsSitting(player);
            CinemaPlay.ServerEnd(player);
            guests.Remove(player);
            if (!player) return;
            if (player.PlayerBody || player.Stick) player.Server_DespawnCharacter();
            if (sat) Cinema.ServerTellSeat(player, -1);
        }

        /// <summary>From now on it counts where the player looks.</summary>
        internal void ViewLeads(Player player)
        {
            if (guests.TryGetValue(player, out var guest)) guest.Walker.StartFrom(guest.Walker.Yaw);
        }

        private CinemaPlan.Spot FreeStart(Player player)
        {
            var others = PlayerRegistry.GetPlayerBodies().Where(body => body && body.Player != player).Select(body => body.transform.position).ToList();
            for (int tries = 0; tries < CinemaPlan.Starts; tries++)
            {
                var spot = CinemaPlan.Start(tries);
                if (others.All(at => (at - new Vector3(spot.X, spot.Y, spot.Z)).sqrMagnitude > 1f)) return spot;
            }
            return CinemaPlan.Start(nextStart++ % CinemaPlan.Starts);
        }

        private void SpectateFromOutside(Player player)
        {
            TakeAway(player);
            player.Server_SpawnSpectatorCamera(new Vector3(0f, CinemaPlan.Road + 2.6f, -46.2f), Quaternion.identity);
        }

        // ---- seats ----

        internal bool IsTaken(int seat)
        {
            foreach (var one in guests.Values) if (one.Seat == seat) return true;
            return false;
        }

        internal bool IsSitting(Player player) => guests.TryGetValue(player, out var guest) && guest.Seat >= 0;

        /// <summary>Takes a seat for a player who is close to it. Null when it worked, and otherwise what to tell them.</summary>
        internal string Sit(Player player, int number)
        {
            var body = player.PlayerBody;
            if (!body || !guests.TryGetValue(player, out var guest) || guest.Plays || number < 0 || number >= CinemaPlan.Seats.Length) return "You can't sit down now";
            var seat = CinemaPlan.Seats[number];
            if (IsTaken(number)) return "This seat is taken";
            var here = body.transform.position;
            if ((here - new Vector3(seat.X, seat.Y, seat.Z)).magnitude > SeatReach || here.IsUpstairs() != CinemaPlan.IsBalcony(seat.Row)) return "That seat is too far away";
            guest.Seat = number;
            guest.LetGo = guest.Rises = false;
            // Facing the screen
            Hold(player, guest, new Pose(new Vector3(seat.X, seat.Y - CinemaPlan.SeatSink, seat.Z), Quaternion.identity));
            Cinema.ServerTellSeat(player, number);
            return null;
        }

        /// <summary>From now on they are here and nowhere else.</summary>
        private static void Hold(Player player, Guest guest, Pose at)
        {
            guest.Held = at;
            if (player.IsBot) player.PlayerInput.MoveInput.ServerValue = Vector2.zero;
            PutAt(player.PlayerBody, at);
            player.PlayerBody.Server_Freeze(RigidbodyConstraints.FreezeAll);
        }

        private static void PutAt(PlayerBody body, Pose at)
        {
            body.Rigidbody.linearVelocity = body.Rigidbody.angularVelocity = Vector3.zero;
            body.transform.SetPositionAndRotation(at.position, at.rotation);
            body.Rigidbody.position = at.position;
            body.Rigidbody.rotation = at.rotation;
        }

        /// <summary>
        /// Being frozen doesn't stop everything another mod can do to them: the dive of CompetitiveAdjustments would
        /// tip them forward, and further each time.
        /// </summary>
        private static void Keep(PlayerBody body, Pose at)
        {
            if ((body.Rigidbody.position - at.position).sqrMagnitude > 0.0001f || Quaternion.Angle(body.Rigidbody.rotation, at.rotation) > 0.2f) PutAt(body, at);
        }

        // ---- the machines ----

        /// <summary>Puts a player in front of a machine, to play. False if that can't be now.</summary>
        internal bool StandAt(Player player, Vector3 at, float yaw)
        {
            if (!player.PlayerBody || !guests.TryGetValue(player, out var guest) || guest.IsHeld) return false;
            guest.Plays = true;
            Hold(player, guest, new Pose(at, Quaternion.Euler(0f, yaw, 0f)));
            return true;
        }

        /// <summary>They have had enough of it, and go where they like again. to: where they are put for that, if they can't walk away from there.</summary>
        internal void StepBack(Player player, Pose? to = null)
        {
            if (!guests.TryGetValue(player, out var guest) || !guest.Plays) return;
            guest.Plays = false;
            guest.Held = to ?? guest.Held;
            if (player.PlayerBody)
            {
                if (to != null) PutAt(player.PlayerBody, guest.Held);
                player.PlayerBody.Server_Unfreeze();
            }
            guest.Walker.StartFrom(guest.Held.rotation.eulerAngles.y);
        }

        /// <summary>For a place where one can move a little, as in the photo booth.</summary>
        internal void Lean(Player player, Pose at)
        {
            if (!guests.TryGetValue(player, out var guest) || !guest.Plays || !player.PlayerBody) return;
            guest.Held = at;
            PutAt(player.PlayerBody, at);
        }

        // ---- standing up ----

        private string SitNearby(Player player)
        {
            var body = player.PlayerBody;
            if (!body) return "Join a team to take a seat";
            if (IsSitting(player)) return "You are sitting already. Move to stand up";
            var here = body.transform.position;
            int best = -1, row = here.Row();
            float least = float.MaxValue;
            for (int i = 0; i < CinemaPlan.Seats.Length; i++)
            {
                var seat = CinemaPlan.Seats[i];
                float away = (new Vector3(seat.X, seat.Y, seat.Z) - here).magnitude;
                if (away > SeatReach || here.IsUpstairs() != CinemaPlan.IsBalcony(seat.Row)) continue;
                // Rather a little further along the row than over the backs of the next one
                float cost = away + (seat.Row == row ? 0f : 2f);
                if (cost < least && !IsTaken(i)) { least = cost; best = i; }
            }
            return best < 0 ? "There is no free seat nearby" : Sit(player, best);
        }

        /// <summary>Up, and a step forward to where there is room.</summary>
        private void StandUp(Player player, Guest guest)
        {
            var body = player.PlayerBody;
            PutAt(body, new Pose(RoomInFrontOf(CinemaPlan.Seats[guest.Seat], body), Quaternion.identity));
            body.Server_Unfreeze();
            guest.Seat = -1;
            Cinema.ServerTellSeat(player, -1);
        }

        // Straight ahead, unless somebody is just passing there.
        private static Vector3 RoomInFrontOf(CinemaPlan.Seat seat, PlayerBody body)
        {
            var ahead = new Vector3(seat.X, seat.Y, CinemaPlan.WalkwayZ(seat.Row));
            var others = PlayerRegistry.GetPlayerBodies().Where(other => other && other != body).Select(other => other.transform.position).ToList();
            foreach (float aside in new[] { 0f, 0.6f, -0.6f, 1.2f, -1.2f, 1.8f, -1.8f })
            {
                var at = ahead + Vector3.right * aside;
                float wall = CinemaPlan.IsBalcony(seat.Row) ? CinemaPlan.BalconyHalf : CinemaPlan.ArchAt(at.z).Half;
                bool inRow = Mathf.Abs(at.x) < CinemaPlan.AisleX ? Mathf.Abs(seat.X) < CinemaPlan.AisleX : Mathf.Abs(at.x) < wall - 0.6f;
                if (inRow && others.All(other => (other - at).sqrMagnitude > 0.7f)) return at;
            }
            return ahead;
        }

        // ---- every step ----

        private int steps;

        private void Walk(float seconds)
        {
            foreach (var one in guests)
            {
                if (!one.Key || !one.Key.PlayerBody) continue;
                one.Value.Bot?.Step(seconds);
                if (!one.Value.IsHeld) one.Value.Walker.Step(seconds);
            }
        }

        private void Tick(float seconds)
        {
            if (++steps % 8 == 0) Passing.Tick();
            if (steps % 64 == 0)
            {
                CinemaShell.KeepClear();
                // Some mods give everybody a puck of their own, and here it would lie on the red carpet. One by one, as
                // OpenWorldPracticeMod keeps its own when all of them are to go.
                foreach (var puck in PuckRegistry.GetPucks().ToList()) EventManager.Trigger(new PuckDespawnRequested(puck));
            }
            Player gone = null, fallen = null;
            foreach (var one in guests)
            {
                Player player = one.Key;
                var guest = one.Value;
                if (!player || !player.PlayerBody) { gone = player; continue; }
                if (!guest.IsHeld)
                {
                    float y = player.PlayerBody.transform.position.y;
                    if (y < FallenThrough || y > TooHigh) fallen = player;
                    continue;
                }
                Keep(player.PlayerBody, guest.Held);
                if (guest.Plays) continue;
                bool pushes = player.PlayerInput.MoveInput.ServerValue.sqrMagnitude > 0.1f;
                if (!pushes) guest.LetGo = true;
                if (guest.Rises || pushes && guest.LetGo) StandUp(player, guest);
            }
            // One at a time: both change the list.
            if (gone is not null)
            {
                guests.Remove(gone);
                CinemaPlay.ServerEnd(gone);
            }
            if (!fallen) return;
            Plugin.Log("Cinema: a player fell out of the building at " + fallen.PlayerBody.transform.position + " and is back at the entrance.");
            StartOutside(fallen);
        }
    }

    /// <summary>
    /// Server: in the hall players go through each other. There is no room to get past somebody who stands in a row,
    /// and one could shut it for everybody. The same goes for the stairs. Out in the street and in the lobby they bump
    /// into each other as always.
    /// </summary>
    internal static class Passing
    {
        private const float Clear = 0.95f;      // nobody this close before they are solid again

        private static readonly int People = LayerMask.GetMask("Player");
        private static readonly System.Reflection.FieldInfo SoftMask = HarmonyLib.AccessTools.Field(typeof(SoftCollider), "layerMask");
        private static readonly HashSet<PlayerBody> passing = new HashSet<PlayerBody>();

        public static void Tick()
        {
            passing.RemoveWhere(body => !body);
            var all = PlayerRegistry.GetPlayerBodies();
            foreach (var body in all)
            {
                if (!body) continue;
                var at = body.transform.position;
                bool passes = at.IsInHall() || at.IsStairwell(), does = passing.Contains(body);
                if (does && !passes)
                    foreach (var other in all) passes |= other && other != body && (other.transform.position - at).sqrMagnitude < Clear * Clear;
                if (passes != does) Set(body, passes);
            }
        }

        public static void Stop()
        {
            foreach (var body in new List<PlayerBody>(passing)) if (body) Set(body, false);
            passing.Clear();
        }

        private static void Set(PlayerBody body, bool passes)
        {
            if (passes) passing.Add(body);
            else passing.Remove(body);
            foreach (var collider in body.GetComponents<Collider>())
                collider.excludeLayers = passes ? collider.excludeLayers | People : collider.excludeLayers & ~People;
            // Besides what is solid about them, players keep each other at a distance.
            if (SoftMask == null || !body.TryGetComponent<SoftCollider>(out var soft)) return;
            var mask = (LayerMask)SoftMask.GetValue(soft);
            SoftMask.SetValue(soft, (LayerMask)(passes ? mask & ~People : mask | People));
        }
    }
}

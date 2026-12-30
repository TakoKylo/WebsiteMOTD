using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// The cinema on this machine: whether there is one, whether it is on, and what server and clients tell each
    /// other about it. The messages go over the queue's own channel, where versions of this mod from before the
    /// cinema leave alone what they don't know.
    ///
    ///   server to clients:  cinema:on|protocol|how it sends positions (see CinemaWire)   cinema:off
    ///                       cinema:seat|number (yours, -1 when you stand up)
    ///   client to server:   cinema:hello|protocol   cinema:ask   cinema:sit|number
    ///                       cinema:view|1 (I go where I look, see Heading)   cinema:view|0 (my keys turn me)
    ///
    /// Those about food are in <see cref="CinemaSnacks"/>, those about the games in <see cref="CinemaPlay"/>.
    /// </summary>
    internal static class Cinema
    {
        public const string ModeName = "cinema";
        public const string Prefix = "cinema:";
        private const int Protocol = 2;
        private const int WithBalcony = 2;      // from here on there is a way up to the balcony, and more to play than the arcade
        private const float HintAfter = 8f;
        private const string HintColor = "#ffd27f";

        private static CinemaGameMode mode;

        /// <summary>Whether this server has the cinema to switch to.</summary>
        public static bool Offered => mode != null;

        /// <summary>Whether it is on. A client goes by what the server says.</summary>
        public static bool IsOn { get; private set; }

        /// <summary>Whether the server has the way up and the games on the left of the lobby. One with an older version of this mod still has walls there.</summary>
        public static bool HasLeftSide { get; private set; } = true;

        /// <summary>
        /// Server: how long after it is put on a film really starts. Until then the curtain shuts, the page
        /// loads, and the curtain opens.
        /// </summary>
        public static double CurtainSeconds => IsOn ? 3.0 : 0.0;

        /// <summary>The seat the local player is in, or -1.</summary>
        public static int LocalSeat { get; private set; } = -1;

        public static event Action Changed;

        // Server: who has a version of the mod with the cinema, and which, and since when the others have been without.
        private static readonly Dictionary<ulong, int> visitors = new Dictionary<ulong, int>();
        private static readonly HashSet<ulong> lookers = new HashSet<ulong>();      // those whose view leads
        private static readonly Dictionary<ulong, float> outside = new Dictionary<ulong, float>();
        private static readonly HashSet<ulong> hinted = new HashSet<ulong>();
        private static float nextLook;

        private static NetworkManager Net => NetworkManager.Singleton;

        public static void Start()
        {
            CinemaRunner.Create();
            CinemaRunner.Ticked += Tick;
            if (!Plugin.IsHeadless()) CinemaView.Start();
            Offer(ServerConfig.CinemaEnabled);
        }

        public static void Stop()
        {
            Offer(false);
            Turn(false);
            if (!Plugin.IsHeadless()) CinemaView.Stop();
            Changed = null;
            visitors.Clear();
            lookers.Clear();
            outside.Clear();
            hinted.Clear();
            CinemaRunner.Remove();
        }

        /// <summary>After the server's settings were read, which on a player's own server is long after the start.</summary>
        public static void Offer(bool offered)
        {
            if (offered == Offered) return;
            if (!offered)
            {
                mode = null;
                GameModes.Unregister(ModeName);
                return;
            }
            if (!GameModes.Supported)
            {
                Plugin.LogError("Cinema: this game build keeps its game modes some other way, so there is no cinema. Everything else works as usual.");
                return;
            }
            mode = new CinemaGameMode();
            GameModes.Register(ModeName, mode);
            ModeCommand.Add();
        }

        private static void Tick()
        {
            if (!Net || !Net.IsListening)
            {
                if (IsOn && CinemaGameMode.Running == null) Turn(false);
                visitors.Clear();
                lookers.Clear();
                outside.Clear();
                hinted.Clear();
                return;
            }
            if (Net.IsServer && IsOn && Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + 1f;
                HintToOthers();
                if (CinemaWire.HasChanged()) Plugin.BroadcastScreenMsg(Prefix + State());
            }
            if (!Net.IsServer) CinemaWire.Check();
            else if (IsOn)
            {
                CinemaPlay.ServerTick();
                // A toy that is thrown has to come down somewhere, also where nobody sees it.
                if (Plugin.IsHeadless()) CinemaLitter.Tick();
            }
        }

        private static void Turn(bool on)
        {
            if (!on)
            {
                LocalSeat = -1;
                HasLeftSide = true;
                CinemaWire.Stop();
                CinemaHands.Forget();
                CinemaLitter.Stop();
                CinemaPlay.Forget();
            }
            if (IsOn == on) return;
            IsOn = on;
            if (Changed == null) return;
            foreach (Action told in Changed.GetInvocationList())
            {
                // What goes wrong on the screen is no reason for the server not to switch.
                try { told(); }
                catch (Exception e) { Plugin.LogError("Cinema: " + e); }
            }
        }

        // ---- server ----

        public static void ServerTurn(bool on)
        {
            Turn(on);
            outside.Clear();
            hinted.Clear();
            Plugin.CinemaTurned();
            Plugin.BroadcastScreenMsg(Prefix + State());
        }

        private static string State() => IsOn ? "on|" + Protocol + "|" + CinemaWire.Say() : "off";

        /// <summary>To someone who has just connected.</summary>
        public static void ServerGreet(ulong client)
        {
            if (IsOn) Plugin.SendScreenMsgTo(client, Prefix + State());
        }

        public static void ServerForget(ulong client)
        {
            visitors.Remove(client);
            lookers.Remove(client);
            outside.Remove(client);
            hinted.Remove(client);
            CinemaPlay.ServerForget(client);
        }

        /// <summary>Everybody who can see the cinema, this machine's own player too.</summary>
        public static IEnumerable<ulong> Audience()
        {
            foreach (ulong client in visitors.Keys) yield return client;
            if (!Plugin.IsHeadless() && Net) yield return Net.LocalClientId;
        }

        /// <summary>Bots have the number of the server too, so its own player has to be asked for by name.</summary>
        public static Player PlayerOf(ulong client) => Net && client == Net.LocalClientId && !Plugin.IsHeadless() ? PlayerRegistry.LocalPlayer : PlayerRegistry.GetPlayerByClientId(client);

        public static void ServerTellSeat(Player player, int seat)
        {
            if (!player || player.IsBot) return;
            if (player.IsLocalPlayer) SeatChanged(seat);
            else if (visitors.ContainsKey(player.OwnerClientId)) Plugin.SendScreenMsgTo(player.OwnerClientId, Prefix + "seat|" + seat);
        }

        public static void FromClient(ulong sender, string message)
        {
            var parts = message.Split('|');
            if (parts[0] == "hello")
            {
                visitors[sender] = parts.Length > 1 && int.TryParse(parts[1], out int protocol) ? protocol : 1;
                if (!IsOn) return;
                CinemaSnacks.ServerGreet(sender);
                CinemaPlay.ServerGreet(sender);
            }
            else if (parts[0] == "ask")
            {
                ServerGreet(sender);
                if (IsOn) Plugin.ServerSendQueueState(sender);
            }
            else if (parts[0] == "sit" && parts.Length > 1 && int.TryParse(parts[1], out int seat)) ServerSit(sender, seat);
            else if (parts[0] == "view" && parts.Length > 1) ServerFollowView(sender, parts[1] == "1");
            else if (CinemaGameMode.Running != null && PlayerOf(sender) is { } player && player && !CinemaSnacks.FromClient(player, parts)) CinemaPlay.FromClient(player, parts);
        }

        /// <summary>To everybody who can see the cinema, on this machine too.</summary>
        public static void ServerTell(string message)
        {
            foreach (ulong client in visitors.Keys) Plugin.SendScreenMsgTo(client, Prefix + message);
            if (!Plugin.IsHeadless()) HearMyself(message);
        }

        public static void ServerTell(Player player, string message) => ServerTell(player.OwnerClientId, message);

        public static void ServerTell(ulong client, string message)
        {
            if (Net && client == Net.LocalClientId)
            {
                if (!Plugin.IsHeadless()) HearMyself(message);
            }
            else if (visitors.ContainsKey(client)) Plugin.SendScreenMsgTo(client, Prefix + message);
        }

        private static void HearMyself(string message)
        {
            // What goes wrong on the screen is no reason for the others not to hear of it.
            try { FromServer(message); }
            catch (Exception e) { Plugin.LogError("Cinema: " + e); }
        }

        /// <summary>Whether a player walks where they look. Bots have the number of the server, whose own player may be one.</summary>
        public static bool ViewLeads(Player player) => !player.IsBot && lookers.Contains(player.OwnerClientId);

        private static void ServerFollowView(ulong client, bool leads)
        {
            if (!leads) lookers.Remove(client);
            else if (lookers.Add(client))
            {
                var player = PlayerOf(client);
                if (player) CinemaGameMode.Running?.ViewLeads(player);
            }
        }

        private static void ServerSit(ulong client, int seat)
        {
            var player = PlayerOf(client);
            if (CinemaGameMode.Running == null || !player) return;
            string problem = CinemaGameMode.Running.Sit(player, seat);
            if (problem != null) GameModes.Chat.Server_SendErrorMessage(problem, client);
        }

        /// <summary>
        /// Without the mod, or with an old version, the cinema is an empty rink with invisible walls. One version has
        /// the cinema, but walls where the stairs to the balcony are.
        /// </summary>
        private static void HintToOthers()
        {
            foreach (var player in PlayerRegistry.GetPlayers())
            {
                ulong id = player.OwnerClientId;
                if (player.IsBot || player.IsReplay || player.IsLocalPlayer || hinted.Contains(id)) continue;
                if (visitors.TryGetValue(id, out int protocol))
                {
                    if (protocol >= WithBalcony || !player.PlayerBody || !(player.PlayerBody.transform.position + Vector3.up).IsStairwell()) continue;
                    hinted.Add(id);
                    GameModes.Chat.Server_SendChatMessage("These stairs go up to the balcony, but your version of <b>Website MOTD</b> is too old to show them. Restart the game to get the new one.", HintColor, id);
                    continue;
                }
                if (!outside.TryGetValue(id, out float since)) outside[id] = Time.unscaledTime;
                else if (Time.unscaledTime - since > HintAfter)
                {
                    hinted.Add(id);
                    GameModes.Chat.Server_SendChatMessage("You are in a cinema, but you can't see it. Get the mod <b>Website MOTD</b> from the Workshop, or update it, and join again.", HintColor, id);
                }
            }
        }

        // ---- client ----

        public static void FromServer(string message)
        {
            var parts = message.Split('|');
            switch (parts[0])
            {
                case "on":
                    HasLeftSide = parts.Length > 1 && int.TryParse(parts[1], out int protocol) && protocol >= WithBalcony;
                    Plugin.SendScreenMsg(Prefix + "hello|" + Protocol);
                    // Whatever the other mod makes of it, the cinema comes on.
                    try { if (parts.Length > 2) CinemaWire.Hear(parts[2]); }
                    catch (Exception e) { Plugin.LogError("Cinema: can't tell how positions are read: " + e); }
                    Turn(true);
                    break;
                case "off":
                    Turn(false);
                    break;
                case "seat" when parts.Length > 1 && int.TryParse(parts[1], out int seat):
                    SeatChanged(seat);
                    break;
                default:
                    if (IsOn && !CinemaHands.FromServer(parts)) CinemaPlay.FromServer(parts);
                    break;
            }
        }

        /// <summary>Something this player wants from the server.</summary>
        public static void Ask(string message)
        {
            if (!Net || !IsOn) return;
            if (Net.IsServer) FromClient(Net.LocalClientId, message);
            else Plugin.SendScreenMsg(Prefix + message);
        }

        /// <summary>For somebody who switches the mod on while they are on a server already.</summary>
        public static void AskWhatIsOn() => Plugin.SendScreenMsg(Prefix + "ask");

        public static void Disconnected()
        {
            if (CinemaGameMode.Running == null) Turn(false);
        }

        private static void SeatChanged(int seat) => LocalSeat = seat < CinemaPlan.Seats.Length ? seat : -1;

        public static void AskForSeat(int seat)
        {
            if (!Net || !IsOn) return;
            if (Net.IsServer) ServerSit(Net.LocalClientId, seat);
            else Plugin.SendScreenMsg(Prefix + "sit|" + seat);
        }

        /// <summary>From now on this player walks where they look, or with the keys as on the ice.</summary>
        public static void FollowView(bool leads)
        {
            if (!Net || !Net.IsListening) return;
            if (Net.IsServer) ServerFollowView(Net.LocalClientId, leads);
            else if (Net.IsConnectedClient) Plugin.SendScreenMsg(Prefix + "view|" + (leads ? 1 : 0));
        }
    }
}

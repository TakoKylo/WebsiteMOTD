using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// Adds game modes to the game's own list and swaps the running one. Nothing in here knows about the
    /// cinema: whatever a mod puts into <c>GameModeManager.gameModeMap</c> can be switched to, and other
    /// mods that do the same work side by side with this.
    /// </summary>
    internal static class GameModes
    {
        public const string Fallback = "public";

        // The managers keep their one instance private, and so is most of what is needed of the mode list.
        private static class Networked<T> where T : NetworkBehaviour
        {
            public static readonly FieldInfo Instance = AccessTools.Field(typeof(NetworkBehaviourSingleton<T>), "instance");
        }

        private static readonly FieldInfo MapField = AccessTools.Field(typeof(GameModeManager), "gameModeMap");
        private static readonly FieldInfo SelectedField = AccessTools.Field(typeof(GameModeManager), "selectedGameMode");
        private static readonly MethodInfo SelectMethod = AccessTools.Method(typeof(GameModeManager), "SelectGameMode");
        private static readonly MethodInfo DeselectMethod = AccessTools.Method(typeof(GameModeManager), "DeselectGameMode");
        private static readonly MethodInfo EnableMethod = AccessTools.Method(typeof(GameModeManager), "EnableSelectedGameMode");
        private static readonly MethodInfo DisableMethod = AccessTools.Method(typeof(GameModeManager), "DisableSelectedGameMode");

        /// <summary>False after a game update that moved any of it. Then there is no cinema, and everything else works on.</summary>
        public static bool Supported => MapField != null && SelectedField != null && SelectMethod != null && DeselectMethod != null && EnableMethod != null && DisableMethod != null
            && Networked<GameModeManager>.Instance != null && Networked<GameManager>.Instance != null && Networked<ServerManager>.Instance != null && Networked<ChatManager>.Instance != null && Networked<VoteManager>.Instance != null;

        private static GameModeManager Manager => (GameModeManager)Networked<GameModeManager>.Instance.GetValue(null);
        public static GameManager Game => (GameManager)Networked<GameManager>.Instance.GetValue(null);
        public static ServerManager Server => (ServerManager)Networked<ServerManager>.Instance.GetValue(null);
        public static ChatManager Chat => (ChatManager)Networked<ChatManager>.Instance.GetValue(null);
        public static VoteManager Votes => (VoteManager)Networked<VoteManager>.Instance.GetValue(null);

        private static readonly Dictionary<string, object> Ours = new Dictionary<string, object>();

        /// <summary>True while one mode is taking over from another, and the players stay.</summary>
        public static bool IsSwitching { get; private set; }

        private static IDictionary Map(GameModeManager manager) => (IDictionary)MapField.GetValue(manager);

        public static IEnumerable<string> Names => Manager ? Map(Manager).Keys.Cast<string>() : Enumerable.Empty<string>();

        public static object Selected => Manager ? SelectedField.GetValue(Manager) : null;

        public static string Current
        {
            get
            {
                var selected = Selected;
                if (selected == null) return null;
                foreach (DictionaryEntry entry in Map(Manager))
                    if (ReferenceEquals(entry.Value, selected)) return (string)entry.Key;
                return null;
            }
        }

        public static void Register(string name, object mode)
        {
            Ours[name] = mode;
            if (!Manager) return;   // it has yet to make its list; the patch below adds the mode then
            Map(Manager)[name] = mode;
            SelectIfConfigured(name);
        }

        public static void Unregister(string name)
        {
            Ours.Remove(name);
            if (!Manager) return;
            // There is nothing to switch to before a level is there. The mode must not stay selected then.
            if (Current == name && !(NetworkManager.Singleton && Switch(Fallback))) DeselectMethod.Invoke(Manager, null);
            Map(Manager).Remove(name);
        }

        /// <summary>The server may have looked for its configured mode before this mod was loaded, and not found it.</summary>
        private static void SelectIfConfigured(string name)
        {
            if (Current != null || !NetworkManager.Singleton || !NetworkManager.Singleton.IsServer) return;
            var server = Server;
            if (!server || server.ServerConfig?.gameMode != name) return;
            SelectMethod.Invoke(Manager, new object[] { name });
            if (Manager.Level) EnableMethod.Invoke(Manager, null);
        }

        /// <summary>
        /// Server: ends the running mode and starts another in the same session. Never call this from inside
        /// the running mode (a chat command, a vote): use <see cref="RequestSwitch"/>.
        /// </summary>
        public static bool Switch(string name)
        {
            var game = Game;
            var server = Server;
            if (!Manager || !game || !server || !NetworkManager.Singleton.IsServer || !Manager.Level || !Map(Manager).Contains(name)) return false;

            string previous = Current;
            // A vote belongs to the mode it was started in. One to start the game that passed after the change
            // would start it in the mode that is off by then.
            foreach (var vote in VoteRegistry.Votes.Select(vote => vote.Name.ToString()).Distinct().ToList()) Votes.Server_CancelVotes(vote);
            game.Server_StopSlowMotion();
            IsSwitching = true;
            try
            {
                DisableMethod.Invoke(Manager, null);
                // The next mode only sets itself up when the phase changes, and it also starts in warmup.
                game.Server_SetGameState(GamePhase.None, 0, 1, 0, 0, false);
                // The game reads the mode's name from here when it records a match.
                server.ServerConfig.gameMode = name;
                SelectMethod.Invoke(Manager, new object[] { name });
                EnableMethod.Invoke(Manager, null);
            }
            finally
            {
                IsSwitching = false;
            }
            Plugin.Log("Game mode changed from " + (previous ?? "none") + " to " + name + ".");
            return true;
        }

        /// <summary>Switches at the start of the next frame, once the running mode has finished what it is doing.</summary>
        public static void RequestSwitch(string name, Action done = null) => CinemaRunner.NextFrame(() =>
        {
            if (Switch(name)) done?.Invoke();
        });

        [HarmonyPatch(typeof(GameModeManager), "RegisterGameModes")]
        private static class AddOurModes
        {
            private static bool Prepare() => Supported && MOTDPatchGuard.HasMethod(typeof(GameModeManager), "RegisterGameModes");

            private static void Postfix(GameModeManager __instance)
            {
                foreach (var mode in Ours) Map(__instance)[mode.Key] = mode.Value;
            }
        }
    }
}

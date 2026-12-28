using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;

namespace WebsiteMOTD
{
    /// <summary>
    /// The parts of the game this mod can't simply call. Since B1572 the game's managers are no
    /// longer singletons that anyone can ask for, the DLL sits in a B&lt;build&gt; folder below the
    /// mod's own folder, and some of what the overlay needs from the UI is private.
    /// </summary>
    internal static class PuckCompat
    {
        private static readonly MethodInfo RefreshUIStateMethod =
            AccessTools.Method(typeof(UIManager), "RefreshUIState");
        private static readonly MethodInfo StopInputMethod =
            AccessTools.Method(typeof(UIChat), "StopInput");

        private static UIManager _uiManager;
        private static UIChat _uiChat;
        private static ChatManager _chatManager;

        // Compared with Unity's ==, so one that was destroyed is looked up again.

        public static UIManager UIManager =>
            _uiManager != null ? _uiManager : (_uiManager = Object.FindAnyObjectByType<UIManager>());

        public static UIChat UIChat =>
            _uiChat != null ? _uiChat : (_uiChat = Object.FindAnyObjectByType<UIChat>());

        public static ChatManager ChatManager =>
            _chatManager != null ? _chatManager : (_chatManager = Object.FindAnyObjectByType<ChatManager>());

        /// <summary>The root of the game's UI, or null while there is none.</summary>
        public static VisualElement RootVisualElement
        {
            get
            {
                var ui = UIManager;
                return ui != null ? ui.RootVisualElement : null;
            }
        }

        // ─── Input ──────────────────────────────────────────────────

        /// <summary>
        /// Free the mouse and keep the player's controls away from the game. The game works both out
        /// again every frame; <see cref="OverlayDimView"/> and the RefreshUIState patch keep them set.
        /// </summary>
        public static void BlockGameInput()
        {
            var state = GlobalStateManager.UIState;
            if (state.IsMouseRequired && state.IsGameInputBlocked) return;
            GlobalStateManager.UIState = state with { IsMouseRequired = true, IsGameInputBlocked = true };
        }

        /// <summary>
        /// Have the game work out again who needs the mouse, so that a menu which is still open keeps
        /// it. Without a UIManager (scene change, shutdown) nothing is touched: the next one starts over.
        /// </summary>
        public static void ReleaseGameInput()
        {
            var ui = UIManager;
            if (ui == null) return;
            if (RefreshUIStateMethod != null)
            {
                RefreshUIStateMethod.Invoke(ui, null);
                return;
            }
            GlobalStateManager.UIState = GlobalStateManager.UIState with { IsMouseRequired = false, IsGameInputBlocked = false };
        }

        /// <summary>Close the game's chat field if the player was typing in it.</summary>
        public static void StopChatInput()
        {
            var chat = UIChat;
            if (chat != null && chat.IsFocused) StopInputMethod?.Invoke(chat, null);
        }

        // ─── The mod's own files ────────────────────────────────────

        private static string _assemblyDir;
        private static string _modRootDir;

        /// <summary>The folder the DLL is in: Plugins\WebsiteMOTD\B1692, say.</summary>
        public static string AssemblyDir =>
            _assemblyDir ??= Path.GetDirectoryName(typeof(PuckCompat).Assembly.Location) ?? "";

        /// <summary>
        /// The mod's folder: the parent of a B&lt;build&gt; folder, otherwise the DLL's own. What every
        /// build shares, such as native\, is in here.
        /// </summary>
        public static string ModRootDir
        {
            get
            {
                if (_modRootDir == null)
                {
                    string parent = Regex.IsMatch(Path.GetFileName(AssemblyDir), @"^B\d+$", RegexOptions.IgnoreCase)
                        ? Path.GetDirectoryName(AssemblyDir)
                        : null;
                    _modRootDir = string.IsNullOrEmpty(parent) ? AssemblyDir : parent;
                }
                return _modRootDir;
            }
        }

        /// <summary>
        /// A file or folder shipped with the mod. One next to the DLL wins over the shared one, so a
        /// single build can bring its own.
        /// </summary>
        public static string ResolveModPath(params string[] parts)
        {
            string relative = Path.Combine(parts);
            string own = Path.Combine(AssemblyDir, relative);
            return File.Exists(own) || Directory.Exists(own) ? own : Path.Combine(ModRootDir, relative);
        }
    }
}

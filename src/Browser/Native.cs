using System;
using System.Runtime.InteropServices;

namespace WebsiteMOTD
{
    /// <summary>
    /// The calls into native\x64\MotdWeb.dll, which tools\browser makes. What they do is written there, in
    /// src\Exports.cpp. None of them waits for the browser: it has a thread of its own, and answers by messages.
    /// </summary>
    internal static class Native
    {
        public const string File = "MotdWeb.dll";
        private const string Dll = "MotdWeb";

        /// <summary>The version of <see cref="File"/> this code was written for.</summary>
        public const int Version = 2;

        public const int Starting = 0, Ready = 1, Failed = -1, Closed = -2;     // Motd_State

        /// <summary>A picture of the page, in a texture on the game's own graphics device.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct Frame
        {
            public int Set;         // counts up when the textures were made anew: what is known of the older ones is void
            public int Slot;        // which texture of the set
            public int Width, Height;
            public long Number, At;
            public IntPtr View;     // ID3D11ShaderResourceView
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Mouse
        {
            public int Kind;        // see below
            public int X, Y;        // pixels of the picture, from its top left
            public int Button;      // 0 left, 1 right, 2 middle
            public int Buttons;     // held down: 1 left, 2 right, 4 middle
            public int Clicks;
            public int Modifiers;   // 1 Alt, 2 Ctrl, 8 Shift
            public float WheelX, WheelY;    // pixels of the page, right and down
        }
        public const int Move = 0, Down = 1, Up = 2, Wheel = 3, Leave = 4;
        public const int Alt = 1, Ctrl = 2, Shift = 8;

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr LoadLibraryW(string path);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandleW(string module);
        [DllImport("kernel32", CharSet = CharSet.Ansi)] public static extern IntPtr GetProcAddress(IntPtr module, string name);

        [DllImport(Dll)] public static extern int Motd_Version();
        [DllImport(Dll, CharSet = CharSet.Unicode)] public static extern void Motd_Setup(string profile, string arguments, string extension, IntPtr gameTexture, int linear);
        [DllImport(Dll, CharSet = CharSet.Unicode)] public static extern void Motd_Serve(string url, string type, string headers, byte[] body, int length);
        [DllImport(Dll)] public static extern int Motd_Stop(int milliseconds);
        [DllImport(Dll)] public static extern uint Motd_LastFault();

        [DllImport(Dll)] public static extern void Motd_Safe(int safe);
        [DllImport(Dll)] public static extern int Motd_Open(int width, int height, float scale, int muted);
        [DllImport(Dll)] public static extern void Motd_Close(int page);
        [DllImport(Dll)] public static extern int Motd_State(int page);
        [DllImport(Dll, CharSet = CharSet.Unicode)] public static extern int Motd_Next(int page, [Out] char[] message, int capacity);

        [DllImport(Dll, CharSet = CharSet.Unicode)] public static extern void Motd_Go(int page, string url);
        [DllImport(Dll, CharSet = CharSet.Unicode)] public static extern void Motd_Run(int page, string script);
        [DllImport(Dll, CharSet = CharSet.Unicode)] public static extern void Motd_RunOnEveryPage(int page, string script);
        [DllImport(Dll)] public static extern void Motd_History(int page, int step);
        [DllImport(Dll)] public static extern void Motd_Size(int page, int width, int height, float scale);
        [DllImport(Dll)] public static extern void Motd_Show(int page, int visible);
        [DllImport(Dll)] public static extern void Motd_Mute(int page, int muted);

        [DllImport(Dll)] public static extern void Motd_Mouse(int page, ref Mouse input);
        [DllImport(Dll, CharSet = CharSet.Unicode)] public static extern void Motd_Key(int page, int down, int key, int modifiers, int repeat, string text);
        [DllImport(Dll, CharSet = CharSet.Unicode)] public static extern void Motd_Type(int page, string text);

        [DllImport(Dll)] public static extern void Motd_Sleep(int page, int asleep);
        [DllImport(Dll)] public static extern int Motd_Take(int page, out Frame frame);
        [DllImport(Dll)] public static extern int Motd_AsBytes(int page);
        [DllImport(Dll)] public static extern int Motd_Read(int page, IntPtr buffer, int capacity, long after, out int width, out int height, out long number);
        [DllImport(Dll)] public static extern long Motd_Arrived(int page);
        [DllImport(Dll)] public static extern void Motd_TakeSlowRoad(int page);
    }
}

using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace WebsiteMOTD
{
    /// <summary>
    /// What Windows wrote into its event log when a program crashed. The game's own log just stops then, and some
    /// crashes leave no report of Unity's behind either, but Windows names the module at fault for all of them.
    /// </summary>
    internal sealed class CrashRecord
    {
        /// <summary>When it happened, to the second. UTC.</summary>
        public DateTime At { get; private set; }

        /// <summary>The file it happened in, such as nvwgf2umx.dll.</summary>
        public string Module { get; private set; }

        private string version, code, offset;

        public override string ToString() => "0x" + code + " in " + Module + " " + version + " + 0x" + offset.TrimStart('0');

        /// <summary>The crash of the process that had this number and started at this time (UTC). Null if none is on record.</summary>
        public static CrashRecord Find(int pid, DateTime started)
        {
            string since = started.ToString("yyyy-MM-dd'T'HH:mm:ss'.000Z'", CultureInfo.InvariantCulture);
            IntPtr found = EvtQuery(IntPtr.Zero, "Application",
                "*[System[Provider[@Name='Application Error'] and EventID=1000 and TimeCreated[@SystemTime>='" + since + "']]]", OfChannel | NewestFirst);
            if (found == IntPtr.Zero) return null;
            try
            {
                var next = new IntPtr[1];
                while (EvtNext(found, 1, next, 1000, 0, out _))
                {
                    try
                    {
                        var crash = Read(next[0], pid, started);
                        if (crash != null) return crash;
                    }
                    finally { EvtClose(next[0]); }
                }
                return null;
            }
            finally { EvtClose(found); }
        }

        // The values have names only in newer versions of Windows, but their order has always been the same.
        private const int ModuleName = 3, ModuleVersion = 4, ExceptionCode = 6, FaultOffset = 7, ProcessId = 8, ProcessStart = 9;

        private static CrashRecord Read(IntPtr entry, int pid, DateTime started)
        {
            var buffer = new byte[64 * 1024];
            return EvtRender(IntPtr.Zero, entry, AsXml, buffer.Length, buffer, out int used, out _)
                ? Read(Encoding.Unicode.GetString(buffer, 0, used), pid, started) : null;
        }

        private static CrashRecord Read(string xml, int pid, DateTime started)
        {
            var time = Regex.Match(xml, "SystemTime=['\"]([0-9T:-]{19})");
            var values = Regex.Matches(xml, "<Data(?: [^>]*)?(?:/>|>([^<]*)</Data>)");
            if (!time.Success || values.Count <= ProcessStart) return null;
            string Value(int i) => values[i].Groups[1].Value;

            // Windows gives out the same number again before long, so the time has to fit too.
            if (Hex(Value(ProcessId)) != pid || Math.Abs((DateTime.FromFileTimeUtc(Hex(Value(ProcessStart))) - started).TotalSeconds) > 2) return null;
            return new CrashRecord
            {
                At = DateTime.ParseExact(time.Groups[1].Value, "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                Module = Value(ModuleName),
                version = Value(ModuleVersion),
                code = Value(ExceptionCode),
                offset = Value(FaultOffset),
            };
        }

        private static long Hex(string number) => Convert.ToInt64(number, 16);      // with or without 0x

        private const int OfChannel = 0x1, NewestFirst = 0x200, AsXml = 1;

        [DllImport("wevtapi", CharSet = CharSet.Unicode)] private static extern IntPtr EvtQuery(IntPtr session, string path, string query, int flags);
        [DllImport("wevtapi")] private static extern bool EvtNext(IntPtr results, int size, [Out] IntPtr[] entries, int timeout, int flags, out int returned);
        [DllImport("wevtapi")] private static extern bool EvtRender(IntPtr context, IntPtr entry, int flags, int size, [Out] byte[] buffer, out int used, out int properties);
        [DllImport("wevtapi")] private static extern bool EvtClose(IntPtr handle);
    }
}

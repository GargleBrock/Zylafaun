using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Zylafaun.Services.Infrastructure
{
    /// <summary>
    /// D607: the number of processor cores that test runs leave alone, so that the mouse and the
    /// user's own programs stay quick while tests run. Set in the Inspector; every test process
    /// (Tests/Zylafaun.Tests/TestRunLimit.cs) and the test runner outside the repository read it.
    /// <para>It has a file of its own, not a place in settings.json: every copy of the program
    /// writes that file whole, and one built before this setting would drop the number.</para>
    /// </summary>
    public static class CoresSetAside
    {
        /// <summary>The cores left to a test run however high the number is.</summary>
        private const int LeftAtLeast = 2;

        /// <summary>The number until the user sets another (D607 first amendment, the user's figure).</summary>
        private const int Default = 8;

        /// <summary>A file of a test's own, never the user's.</summary>
        internal static string? PathOverride;

        private static readonly Lazy<ulong[]> _cores = new(ReadCores);

        private static string FilePath => PathOverride ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Zylafaun", "cores-set-aside.txt");

        /// <summary>The computer's cores.</summary>
        public static int InComputer => _cores.Value.Length;

        /// <summary>The highest number that can be set.</summary>
        public static int Most => Math.Max(0, InComputer - LeftAtLeast);

        /// <summary>The number until the user sets another: eight, but on a small computer no more than half.</summary>
        public static int AtFirst => DefaultFor(InComputer);

        internal static int DefaultFor(int cores) => Math.Min(Math.Max(0, cores - LeftAtLeast), Math.Min(Default, cores / 2));

        /// <summary>The number set; null while the file cannot be read (another copy is writing it).</summary>
        public static int? Read()
        {
            try
            {
                if (!File.Exists(FilePath)) return AtFirst;
                return int.TryParse(File.ReadAllText(FilePath).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int number)
                    ? Math.Min(number, Most) : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        public static void Write(int number)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, Math.Clamp(number, 0, Most).ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// The logical processors left when that many cores are set aside, a bit for each. The first
        /// cores are the ones set aside: Windows does much of its own work, the mouse's too, on them.
        /// </summary>
        internal static ulong ProcessorsLeft(int setAside) => Left(_cores.Value, Math.Clamp(setAside, 0, Most));

        internal static ulong Left(IEnumerable<ulong> cores, int setAside)
            => cores.OrderBy(core => core & (~core + 1)).Skip(setAside).Aggregate(0ul, (all, core) => all | core);

        /// <summary>Keeps this process off the cores set aside.</summary>
        internal static void KeepThisProcessOff(int setAside)
        {
            using var self = Process.GetCurrentProcess();
            nint left = unchecked((nint)ProcessorsLeft(setAside));
            if (self.ProcessorAffinity != left) self.ProcessorAffinity = left;
        }

        // One entry for each core: the logical processors it has, a bit for each.
        private static ulong[] ReadCores()
        {
            uint bytes = 0;
            GetLogicalProcessorInformation(null, ref bytes);
            var entries = new Entry[bytes / (uint)Marshal.SizeOf<Entry>()];
            if (entries.Length == 0 || !GetLogicalProcessorInformation(entries, ref bytes))
                return Enumerable.Range(0, Math.Min(64, Environment.ProcessorCount)).Select(i => 1ul << i).ToArray();
            return entries.Where(e => e.Relation == 0).Select(e => (ulong)e.Processors).ToArray();   // 0: a core
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Entry { public nuint Processors; public int Relation; public ulong Detail1, Detail2; }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetLogicalProcessorInformation([Out] Entry[]? entries, ref uint bytes);
    }
}

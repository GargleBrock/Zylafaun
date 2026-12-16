using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace Zylafaun.Diagnostics
{
    internal static class StartupLogger
    {
        private static readonly object _lock = new();

        internal static string LogPath => Path.Combine(AppContext.BaseDirectory, "startup-log.txt");

        internal static void Log(string message)
        {
            try
            {
                lock (_lock)
                {
                    File.AppendAllText(LogPath, $"{DateTimeOffset.Now:O}  {message}{Environment.NewLine}", Encoding.UTF8);
                }
            }
            catch
            {
            }
        }

        [ModuleInitializer]
        internal static void Init()
        {
            Log("ModuleInitializer reached");
        }
    }
}

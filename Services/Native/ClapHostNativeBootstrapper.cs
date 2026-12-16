using System.Runtime.InteropServices;

namespace Zylafaun.Services.Native
{
    /// <summary>
    /// Loadability probe for ZyClapHost.dll, the native plugin-host DLL
    /// (ruling D238, ISS-077). Same pattern as
    /// <see cref="FluidsynthNativeBootstrapper"/>: probe with
    /// <see cref="NativeLibrary.TryLoad(string, System.Reflection.Assembly, DllImportSearchPath?, out System.IntPtr)"/>,
    /// which creates no finalizable managed object, so a missing DLL degrades to
    /// "feature unavailable" instead of a crash on the finalizer thread. Cached
    /// after first evaluation.
    /// </summary>
    internal static class ClapHostNativeBootstrapper
    {
        private static bool? _available;

        /// <summary>
        /// True when ZyClapHost.dll can actually be loaded from the application
        /// base directory (the csproj copies lib\ClapHost\ZyClapHost.dll beside
        /// the executable at build time). Check this before any call into
        /// <c>Zylafaun.Services.Playback.ClapPluginRenderer</c>.
        /// </summary>
        public static bool IsAvailable
        {
            get
            {
                if (_available.HasValue)
                    return _available.Value;
                try
                {
                    _available = NativeLibrary.TryLoad(
                        "ZyClapHost",
                        typeof(ClapHostNativeBootstrapper).Assembly,
                        null,
                        out _);
                }
                catch
                {
                    _available = false;
                }
                return _available.Value;
            }
        }
    }
}

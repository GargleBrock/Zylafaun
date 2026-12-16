using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Zylafaun.Services.Native
{
    internal static class FluidsynthNativeBootstrapper
    {
        private static bool _initialized;
        private static bool? _available;

        /// <summary>
        /// True when the native FluidSynth library can actually be loaded.
        ///
        /// <para>Constructing any NFluidsynth managed object (e.g.
        /// <c>NFluidsynth.Settings</c>) when the native DLL is missing is unsafe:
        /// the P/Invoke in the constructor throws <see cref="DllNotFoundException"/>
        /// <i>after</i> the managed object — with its native finalizer — has been
        /// partially constructed. That orphaned finalizer later re-attempts a
        /// native call (<c>delete_fluid_settings</c>) on the GC finalizer thread,
        /// where the exception is unobservable and crashes the whole process. We
        /// therefore probe loadability with <see cref="NativeLibrary"/> (which
        /// creates no finalizable managed objects) and skip all NFluidsynth use
        /// when it returns false. Cached after first evaluation.</para>
        /// </summary>
        public static bool IsAvailable
        {
            get
            {
                if (_available.HasValue)
                    return _available.Value;

                Initialize();
                _available = ProbeNativeLoad();
                return _available.Value;
            }
        }

        private static bool ProbeNativeLoad()
        {
            try
            {
                // Probe EXACTLY the way NFluidsynth's own [DllImport("fluidsynth")]
                // resolves: load the bare name "fluidsynth" in the NFluidsynth
                // assembly's context (its directory is the app/test base dir, where
                // the bundled fluidsynth.dll alias lives in a real deployment).
                //
                // Probing an explicit path like lib/FluidSynth/libfluidsynth-3.dll
                // instead is a FALSE POSITIVE: NFluidsynth looks up the name
                // "fluidsynth", not that file — so the test bin (which ships
                // libfluidsynth-3.dll but no fluidsynth.dll alias) would report
                // available, SoundfontPlayer would construct an NFluidsynth.Settings,
                // its constructor would throw DllNotFoundException, and the orphaned
                // finalizer would later crash the process. TryLoad creates no
                // finalizable managed object, so a failed probe is safe.
                return NativeLibrary.TryLoad("fluidsynth", typeof(NFluidsynth.Settings).Assembly, null, out _);
            }
            catch
            {
                return false;
            }
        }

        public static void Initialize()
        {
            if (_initialized)
                return;

            _initialized = true;

            var baseDir = AppContext.BaseDirectory;
            var fluidsynthDir = Path.Combine(baseDir, "lib", "FluidSynth");

            if (Directory.Exists(fluidsynthDir))
            {
                try
                {
                    // Make sure dependent DLLs (SDL3.dll, sndfile.dll, etc.) are discoverable.
                    NativeLibrary.SetDllImportResolver(typeof(FluidsynthNativeBootstrapper).Assembly, (name, assembly, path) =>
                    {
                        if (!string.Equals(name, "fluidsynth", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(name, "fluidsynth.dll", StringComparison.OrdinalIgnoreCase))
                            return IntPtr.Zero;

                        // First try the alias in baseDir (fluidsynth.dll)
                        var aliasPath = Path.Combine(baseDir, "fluidsynth.dll");
                        if (File.Exists(aliasPath) && NativeLibrary.TryLoad(aliasPath, out var aliasHandle))
                            return aliasHandle;

                        // Then try in lib/FluidSynth
                        var inLibPath = Path.Combine(fluidsynthDir, "libfluidsynth-3.dll");
                        if (File.Exists(inLibPath) && NativeLibrary.TryLoad(inLibPath, out var libHandle))
                            return libHandle;

                        return IntPtr.Zero;
                    });

                    // Preload dependency chain from lib/FluidSynth to ensure resolution even if CWD changes.
                    TryPreload(Path.Combine(fluidsynthDir, "SDL3.dll"));
                    TryPreload(Path.Combine(fluidsynthDir, "sndfile.dll"));
                    TryPreload(Path.Combine(fluidsynthDir, "libfluidsynth-3.dll"));
                    TryPreload(Path.Combine(baseDir, "fluidsynth.dll"));
                }
                catch
                {
                    // no-throw: if this fails, callers will handle missing FluidSynth.
                }
            }
        }

        private static void TryPreload(string path)
        {
            if (!File.Exists(path))
                return;

            NativeLibrary.TryLoad(path, out _);
        }
    }
}

using System;
using System.Runtime.InteropServices;
using NFluidsynth;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// Installs the modulator that makes MIDI polyphonic key pressure audible
    /// (ruling D136 and its first amendment).
    ///
    /// <para><b>Why this is needed at all.</b> FluidSynth receives poly key pressure
    /// and re-runs modulation on the voices sounding that key, but the SoundFont
    /// specification's default modulator list contains nothing sourced from poly
    /// pressure — only channel pressure. So without this, pressure is accepted and
    /// changes nothing. The modulator has to be constructed and installed by the host,
    /// and NFluidsynth 0.3.1 exposes no modulator API at all, which is why this class
    /// calls the native library directly through <see cref="Synth.Handle"/>.</para>
    ///
    /// <para><b>What it installs.</b> Source: poly key pressure, read as a general
    /// controller, linear, unipolar, positive. Destination: initial attenuation.
    /// Amount: +960 centibels. So pressure 0 contributes nothing and rising pressure
    /// makes the note quieter — a note carrying an aftertouch curve is struck at the
    /// composition's velocity ceiling and its curve pulls the level down from there.
    /// Unipolar is deliberate and was chosen on a measurement: a bipolar modulator
    /// reads an untouched key's resting value of 0 as 96 dB down, so every note that
    /// missed a message would be silent. With this one, a note that receives no
    /// pressure measures exactly 0.00 dB from where it would sound without any of
    /// this.</para>
    ///
    /// <para>A default modulator reaches only voices started after it is installed, so
    /// this runs once per stop's synthesizer at construction, before any note.</para>
    /// </summary>
    internal static class FluidSynthAftertouchModulator
    {
        // fluid_mod_src
        private const int FLUID_MOD_KEYPRESSURE = 10;

        // fluid_mod_flags: general controller | linear | unipolar | positive
        private const int FLUID_MOD_GC = 0;
        private const int FLUID_MOD_LINEAR = 0;
        private const int FLUID_MOD_UNIPOLAR = 0;
        private const int FLUID_MOD_POSITIVE = 0;
        private const int SourceFlags = FLUID_MOD_GC | FLUID_MOD_LINEAR | FLUID_MOD_UNIPOLAR | FLUID_MOD_POSITIVE;

        // fluid_gen_type: initialAttenuation
        private const int GEN_ATTENUATION = 48;

        // fluid_synth_add_mod: replace an identical modulator rather than stacking one.
        private const int FLUID_SYNTH_OVERWRITE = 0;

        private const int FLUID_MOD_NONE = 0;

        /// <summary>
        /// Put the poly-pressure modulator on one stop's synthesizer. Returns false
        /// (having logged) when the native library refuses it; the caller carries on,
        /// since the only consequence is that aftertouch curves do not sound.
        /// </summary>
        public static bool Install(Synth? synth, string stopName)
        {
            if (synth == null)
                return false;

            IntPtr mod = IntPtr.Zero;
            try
            {
                IntPtr handle = synth.Handle;
                if (handle == IntPtr.Zero)
                    return false;

                mod = new_fluid_mod();
                if (mod == IntPtr.Zero)
                {
                    TraceLogger.LogInspectorEvent("Playback", $"Aftertouch modulator could not be created for '{stopName}'; curves will not sound.");
                    return false;
                }

                fluid_mod_set_source1(mod, FLUID_MOD_KEYPRESSURE, SourceFlags);
                fluid_mod_set_source2(mod, FLUID_MOD_NONE, 0);
                fluid_mod_set_dest(mod, GEN_ATTENUATION);
                fluid_mod_set_amount(mod, AftertouchLevels.FullScaleCentibels);

                int rc = fluid_synth_add_default_mod(handle, mod, FLUID_SYNTH_OVERWRITE);
                if (rc != 0)
                {
                    TraceLogger.LogInspectorEvent("Playback", $"Aftertouch modulator rejected on '{stopName}' (code {rc}); curves will not sound.");
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Playback", $"Aftertouch modulator failed on '{stopName}': {ex.Message}");
                return false;
            }
            finally
            {
                if (mod != IntPtr.Zero)
                {
                    // add_default_mod copies the modulator, so this one is ours to free.
                    try { delete_fluid_mod(mod); } catch { }
                }
            }
        }

        private const string Lib = "fluidsynth";

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr new_fluid_mod();

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern void delete_fluid_mod(IntPtr mod);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern void fluid_mod_set_source1(IntPtr mod, int src, int flags);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern void fluid_mod_set_source2(IntPtr mod, int src, int flags);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern void fluid_mod_set_dest(IntPtr mod, int dst);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern void fluid_mod_set_amount(IntPtr mod, double amount);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern int fluid_synth_add_default_mod(IntPtr synth, IntPtr mod, int mode);
    }
}

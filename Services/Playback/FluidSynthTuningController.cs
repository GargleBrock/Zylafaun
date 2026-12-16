using System;
using NFluidsynth;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Tuning;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// Applies a <see cref="TuningTable"/> to a live FluidSynth synth through the
    /// MIDI Tuning Standard interface FluidSynth exposes.
    ///
    /// <para><b>How FluidSynth holds a tuning.</b> The synth keeps a set of tuning
    /// slots addressed by a bank number and a program number, both 0 to 127, and
    /// separate from the soundfont's own banks and programs. Loading a tuning and
    /// choosing one are two different calls: <c>ActivateKeyTuning</c> writes 128
    /// pitches into one slot, and <c>ActivateTuning</c> points a MIDI channel at that
    /// slot. This controller keeps every tuning in one slot
    /// (<see cref="TuningBank"/>/<see cref="TuningProgram"/>) and points all 16
    /// channels at it, because a tuning here is a property of the sounding result as a
    /// whole. Per-channel tunings would need one slot each and a decision about which
    /// channel gets which — that decision is not this thread's to make.</para>
    ///
    /// <para><b>Notes already sounding.</b> Both calls take an "apply" flag; passing
    /// true retunes voices that are already playing instead of leaving them at the old
    /// pitch until they are released. This controller passes true, so changing tuning
    /// during a held chord bends that chord into the new tuning.</para>
    ///
    /// <para>Shares the owning player's synth lock, so a tuning change serialises
    /// with NoteOn/NoteOff and with the audio-render callback — all of which touch the
    /// same native synth.</para>
    /// </summary>
    public sealed class FluidSynthTuningController : ITuningController
    {
        /// <summary>The tuning bank this controller writes to. Nothing else uses it.</summary>
        public const int TuningBank = 0;

        /// <summary>The tuning program within <see cref="TuningBank"/>.</summary>
        public const int TuningProgram = 0;

        // Every channel of the synthesizer: 48 (D281 fourth amendment).
        private const int MidiChannels = Midi.MidiChannelRouting.SoundingChannelCount;
        private const string LogCategory = "ScalaTuning";

        private readonly Synth _synth;
        private readonly object _synthLock;

        public FluidSynthTuningController(Synth synth, object synthLock)
        {
            _synth = synth ?? throw new ArgumentNullException(nameof(synth));
            _synthLock = synthLock ?? throw new ArgumentNullException(nameof(synthLock));
        }

        public void Apply(TuningTable table)
        {
            ArgumentNullException.ThrowIfNull(table);

            var pitches = table.ToPitchArray();

            lock (_synthLock)
            {
                try
                {
                    // Write the 128 pitches into the slot, then point every channel at
                    // it. The name is what FluidSynth reports back for the slot; it has
                    // no effect on the sound.
                    _synth.ActivateKeyTuning(TuningBank, TuningProgram, Shorten(table.Name), pitches, 0, pitches.Length, true);

                    for (int channel = 0; channel < MidiChannels; channel++)
                        _synth.ActivateTuning(channel, TuningBank, TuningProgram, true);

                    TraceLogger.LogInspectorEvent(LogCategory,
                        $"Applied '{table.Name}' to all {MidiChannels} channels (key 69 = {table.FrequencyHz(69):0.###} Hz).");
                }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent(LogCategory, $"Could not apply '{table.Name}': {ex.Message}");
                }
            }
        }

        public void Clear()
        {
            lock (_synthLock)
            {
                try
                {
                    for (int channel = 0; channel < MidiChannels; channel++)
                        _synth.DeactivateTuning(channel, true);

                    TraceLogger.LogInspectorEvent(LogCategory, "Cleared the tuning; all channels back to equal temperament.");
                }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent(LogCategory, $"Could not clear the tuning: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// FluidSynth stores a tuning name in a fixed-size buffer, so an over-long
        /// name is cut rather than risked.
        /// </summary>
        private static string Shorten(string name)
        {
            const int maxLength = 63;
            if (string.IsNullOrEmpty(name))
                return "Scala tuning";
            return name.Length <= maxLength ? name : name[..maxLength];
        }
    }
}

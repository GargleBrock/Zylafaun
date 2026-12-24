using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Midi;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// The two playback outputs, each on or off (ruling D281 item 1), and the rule
    /// for which pair a composition plays through. The pair saved with the
    /// composition holds, except while Kontakt is open and playable
    /// (<see cref="KontaktPresence"/>): then MIDI Out is on and Soundfont is off,
    /// until the user chooses otherwise in the Audio/MIDI dialog (D281 eleventh
    /// amendment). Kontakt's pair is never written into the composition, so opening
    /// a piece does not mark it unsaved, and without Kontakt it plays as it was saved.
    /// </summary>
    public readonly record struct PlaybackOutputs(bool Soundfont, bool MidiOut)
    {
        private static readonly PlaybackOutputs ThroughKontakt = new(Soundfont: false, MidiOut: true);

        // The open compositions whose pair the user chose in the dialog while Kontakt
        // was ready. UI thread only.
        private static readonly ConditionalWeakTable<Composition, object> ChosenByHand = new();

        /// <summary>
        /// The pair <paramref name="composition"/> plays through now. With no
        /// composition (asset mode) it is always the soundfont engine alone.
        /// </summary>
        public static PlaybackOutputs InEffect(Composition? composition)
        {
            if (composition == null) return new(Soundfont: true, MidiOut: false);
            return KontaktPresence.IsReady && !ChosenByHand.TryGetValue(composition, out _)
                ? ThroughKontakt
                : new(composition.SoundfontOutputEnabled, composition.MidiOutputEnabled);
        }

        /// <summary>
        /// The destinations music sounds through now, for playback and for the single notes
        /// sounded outside it alike (D585 first and second amendments), so the two cannot
        /// differ. Both outputs off is his "neither": no destination, silence. MIDI Out on
        /// with no device open has nowhere to go, and the Inspector log says so.
        /// </summary>
        public static List<IPlaybackNoteSink> SinksInEffect(Composition? composition, SoundfontPlayer? soundfont)
        {
            var sinks = new List<IPlaybackNoteSink>(2);
            var (soundfontOn, midiOn) = InEffect(composition);
            if (soundfontOn && soundfont != null) sinks.Add(soundfont);
            if (midiOn && MidiOutputService.Instance.IsOpen)
                sinks.Add(MidiOutputService.Instance);
            else if (midiOn)
                TraceLogger.LogInspectorEvent(
                    "MidiOut", "MIDI Out is on but no output device is open — pick one in Settings > Audio/MIDI");
            return sinks;
        }

        /// <summary>
        /// The user's own choice for <paramref name="composition"/>: saved with it,
        /// and holding against Kontakt's pair until Kontakt closes.
        /// </summary>
        public static void ChooseByHand(Composition composition, PlaybackOutputs chosen)
        {
            composition.SoundfontOutputEnabled = chosen.Soundfont;
            composition.MidiOutputEnabled = chosen.MidiOut;
            if (KontaktPresence.IsReady) ChosenByHand.AddOrUpdate(composition, true);
        }

        /// <summary>Called when Kontakt closes, so that its next opening acts on every composition again.</summary>
        internal static void ForgetChoicesMadeByHand() => ChosenByHand.Clear();
    }
}

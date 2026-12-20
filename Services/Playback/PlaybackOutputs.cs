using System.Runtime.CompilerServices;
using Zylafaun.Models;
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

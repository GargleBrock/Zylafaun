using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Midi;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// The three playback outputs, each on or off (ruling D281 item 1; the plugin since
    /// D611), and the rule for which a composition plays through. The three saved with the
    /// composition hold, except while Kontakt is open and playable
    /// (<see cref="KontaktPresence"/>): then MIDI Out is on and Soundfont is off,
    /// until the user chooses otherwise in the Audio/MIDI dialog (D281 eleventh
    /// amendment). Kontakt's pair is never written into the composition, so opening
    /// a piece does not mark it unsaved, and without Kontakt it plays as it was saved.
    /// The Plugin output is the composition's own at all times: Kontakt running as a
    /// program of its own does not change it.
    /// </summary>
    public readonly record struct PlaybackOutputs(bool Soundfont, bool MidiOut, bool Plugin = false)
    {
        // The open compositions whose outputs the user chose in the dialog while Kontakt
        // was ready. UI thread only.
        private static readonly ConditionalWeakTable<Composition, object> ChosenByHand = new();

        /// <summary>
        /// The outputs <paramref name="composition"/> plays through now. With no
        /// composition (asset mode) it is always the soundfont engine alone.
        /// </summary>
        public static PlaybackOutputs InEffect(Composition? composition)
        {
            if (composition == null) return new(Soundfont: true, MidiOut: false);
            return KontaktPresence.IsReady && !ChosenByHand.TryGetValue(composition, out _)
                ? new(Soundfont: false, MidiOut: true, Plugin: composition.PluginOutputEnabled)
                : new(composition.SoundfontOutputEnabled, composition.MidiOutputEnabled, composition.PluginOutputEnabled);
        }

        /// <summary>
        /// The destinations music sounds through now, for playback and for the single notes
        /// sounded outside it alike (D585 first and second amendments), so the two cannot
        /// differ. Every output off is his "neither": no destination, silence. MIDI Out on
        /// with no device open has nowhere to go, and the Inspector log says so. Plugin on
        /// loads the plugin when it is not loaded, which takes some seconds the first time,
        /// and has <paramref name="soundfont"/> add its sound (D611); with no plugin chosen,
        /// or one that cannot be loaded, the Inspector log says so.
        /// </summary>
        public static List<IPlaybackNoteSink> SinksInEffect(Composition? composition, SoundfontPlayer? soundfont)
        {
            var sinks = new List<IPlaybackNoteSink>(3);
            var (soundfontOn, midiOn, pluginOn) = InEffect(composition);
            if (soundfontOn && soundfont != null) sinks.Add(soundfont);
            if (midiOn && MidiOutputService.Instance.IsOpen)
                sinks.Add(MidiOutputService.Instance);
            else if (midiOn)
                TraceLogger.LogInspectorEvent(
                    "MidiOut", "MIDI Out is on but no output device is open — pick one in Settings > Audio/MIDI");
            if (pluginOn && PluginInstrumentOutput.Instance.SoundThrough(soundfont))
            {
                sinks.Add(PluginInstrumentOutput.Instance);
                SynfulOrchestraPlayback.GiveForSingleNotes(composition);
            }
            return sinks;
        }

        /// <summary>
        /// The user's own choice for <paramref name="composition"/>: saved with it,
        /// and holding against Kontakt's pair until Kontakt closes. Where only the Plugin
        /// output differs from what is in effect, only that is written: the Soundfont and
        /// MIDI Out in effect may be Kontakt's pair, which is never saved with a composition.
        /// </summary>
        public static void ChooseByHand(Composition composition, PlaybackOutputs chosen)
        {
            var inEffect = InEffect(composition);
            if (chosen.Soundfont == inEffect.Soundfont && chosen.MidiOut == inEffect.MidiOut)
            {
                composition.PluginOutputEnabled = chosen.Plugin;
                return;
            }
            composition.SoundfontOutputEnabled = chosen.Soundfont;
            composition.MidiOutputEnabled = chosen.MidiOut;
            composition.PluginOutputEnabled = chosen.Plugin;
            if (KontaktPresence.IsReady) ChosenByHand.AddOrUpdate(composition, true);
        }

        /// <summary>Called when Kontakt closes, so that its next opening acts on every composition again.</summary>
        internal static void ForgetChoicesMadeByHand() => ChosenByHand.Clear();
    }
}

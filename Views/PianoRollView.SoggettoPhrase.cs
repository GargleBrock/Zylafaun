using System;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Playback;

namespace Zylafaun.Views
{
    /// <summary>
    /// D508 twelfth amendment (2026-12-25, his "when I click on the representation of the score,
    /// have it play"): the phrase of the Cantus shown on a section's face in the Navigator, played
    /// on the outputs the piece is played on. The phrase and the piece never sound together.
    /// </summary>
    public partial class PianoRollView
    {
        private readonly SoggettoPhrasePlayer _phrasePlayer = new();
        private DispatcherTimer? _phraseFollower;
        private (SoggettoPhraseRecord Phrase, int Note)? _phraseNoteTold;

        /// <summary>
        /// D508 thirteenth amendment (2026-12-25, his "yes, mark the note that is sounding"): raised as
        /// each note of the phrase begins, with the note counted from 0, and with null in a rest and
        /// when the phrase ends.
        /// </summary>
        internal event Action<(SoggettoPhraseRecord Phrase, int Note)?>? PhraseNoteSounding;

        /// <summary>
        /// Plays the phrase, or ends it where it is the one sounding. The piece stops first if it
        /// is playing. During a MIDI recording nothing is played: that would end the recording.
        /// </summary>
        /// <param name="place">Where in the piece the section that shows it begins.</param>
        internal void PlayOrStopPhrase(SoggettoPhraseRecord phrase, ulong place)
        {
            bool sounding = _phrasePlayer.IsPlaying(phrase);
            StopPhrase();
            if (sounding) return;
            if (_takeActive)
            {
                TraceLogger.LogInspectorEvent("Navigator", "The phrase was not played: a MIDI recording is under way.");
                return;
            }
            if (_isRunning) StopPlayback();

            var sinks = PlaybackOutputs.SinksInEffect(_composition, SfPlayer);
            if (SfPlayer is { } engine && sinks.Contains(engine)) engine.Start();
            _phrasePlayer.Play(phrase, place, _composition, sinks,
                sinks.Contains(MidiOutputService.Instance) ? OutOfRangeNotePassing.ForOpenPorts() : null);
            _phraseFollower ??= new DispatcherTimer(System.TimeSpan.FromMilliseconds(15), DispatcherPriority.Render, (_, _) => TellPhraseNote(), Dispatcher);
            _phraseFollower.Start();
            TellPhraseNote();
            TraceLogger.LogInspectorEvent("Navigator",
                $"Phrase {phrase.Phrase} of the Cantus: {phrase.Notes.Count} notes at {SoggettoPhrasePlayer.TempoAt(_composition, place):0} crotchets a minute"
                + (sinks.Count == 0 ? ", not heard: no sound output is on." : "."));
        }

        /// <summary>Ends the phrase sounding; nothing where none is.</summary>
        internal void StopPhrase()
        {
            _phrasePlayer.Stop();
            TellPhraseNote();
        }

        private void TellPhraseNote()
        {
            var now = _phrasePlayer.Sounding;
            if (!_phrasePlayer.IsPlayingAny) _phraseFollower?.Stop();
            if (Equals(now, _phraseNoteTold)) return;
            _phraseNoteTold = now;
            PhraseNoteSounding?.Invoke(now);
        }

        /// <summary>For the tests: whether this phrase is sounding.</summary>
        internal bool IsPhrasePlaying(SoggettoPhraseRecord phrase) => _phrasePlayer.IsPlaying(phrase);
    }
}

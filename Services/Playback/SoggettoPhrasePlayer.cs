using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Midi;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// D508 twelfth amendment (2026-12-25, his "when I click on the representation of the score,
    /// have it play"): sounds a phrase of the Cantus, as a section of it recorded it, in its own
    /// note values. It has the tempo in force where the section begins, and the voice of the piece
    /// whose notes lie nearest to it in pitch, at that voice's loudness, so it sounds as the piece
    /// does. A voice's own phrase (fifteenth amendment) sounds with that voice. One phrase at a
    /// time. UI thread only; the notes are struck on the scheduler's.
    /// </summary>
    internal sealed class SoggettoPhrasePlayer
    {
        private const int VelocityWithoutAPiece = 80;
        private const double TempoWithoutAPiece = 120;

        private PlaybackNoteScheduler? _playing;
        private INotatedPhrase? _phrase;

        /// <summary>True from the first note of this phrase to the end of its last, or until it is stopped.</summary>
        public bool IsPlaying(INotatedPhrase phrase) => ReferenceEquals(_phrase, phrase) && IsPlayingAny;

        /// <summary>True while any phrase plays, its rests included.</summary>
        public bool IsPlayingAny => _playing is { Finished: false };

        /// <summary>The phrase playing, and which of its notes sounds now, counted from 0; null in a
        /// rest, and where no phrase plays.</summary>
        public (INotatedPhrase Phrase, int Note)? Sounding
        {
            get
            {
                if (_phrase is not { } phrase || _playing is not { Finished: false } playing) return null;
                ulong now = phrase.Notes.Min(n => n.Start) + (ulong)playing.CurrentTicks;
                for (int note = 0; note < phrase.Notes.Count; note++)
                    if (phrase.Notes[note] is var n && n.Start <= now && now < n.Start + n.Length) return (phrase, note);
                return null;
            }
        }

        /// <summary>Plays the phrase from its first note; one still sounding ends first.</summary>
        /// <param name="place">Where in the piece the section or the voice's phrase begins.</param>
        /// <param name="piece">The piece it belongs to; null for none.</param>
        /// <param name="sinks">The destinations in effect; with none it runs silently, as playback does.</param>
        /// <param name="passing">Finds the instrument of a note outside its own one's range; null passes none.</param>
        public void Play(INotatedPhrase phrase, ulong place, Composition? piece,
            IReadOnlyCollection<IPlaybackNoteSink> sinks, OutOfRangeNotePassing? passing = null)
        {
            Stop();
            var notes = NotesOf(phrase, piece, passing);
            if (notes.Length == 0) return;

            double tempo = TempoAt(piece, place), crotchet = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            var destinations = sinks.ToList();
            var synful = SynfulOrchestraPlayback.Take(destinations, notes, piece);
            var scheduler = new PlaybackNoteScheduler(destinations.ToArray(), notes, startNoteIndex: 0, startTicks: 0,
                endTick: notes.Max(n => n.End), baseMsPerTick: 60000.0 / (tempo * crotchet), baseTempoBpm: tempo,
                ticksPerQuarter: crotchet, tempoMap: null, tempoMapStepTicks: 1,
                velocityCeiling: piece?.VelocityCeiling ?? AftertouchLevels.DefaultVelocityCeiling);
            // A voice whose loudness is drawn as a mod wheel lane has it as the section begins.
            var wheels = piece == null || !sinks.Any(s => s is IExternalNoteSink)
                ? new List<PlaybackNoteScheduler.ModWheelLane>()
                : (from lane in ModWheelCurveSampler.CurvesByChannel(piece)
                    where notes.Any(n => n.MidiOutChannel == lane.Channel)
                    let value = ModWheelCurveSampler.ValueAt(piece, lane.Curve, place)
                    where value != null
                    select new PlaybackNoteScheduler.ModWheelLane(lane.Channel, 1, new[] { value.Value })).ToList();
            scheduler.SetModWheelLanes(wheels);
            synful?.Join(scheduler, wheels);
            (_playing, _phrase) = (scheduler, phrase);
            scheduler.Start();
        }

        /// <summary>Ends the phrase, its sounding note with it; nothing where none sounds.</summary>
        public void Stop()
        {
            _playing?.Stop();
            (_playing, _phrase) = (null, null);
        }

        /// <summary>The phrase's notes as they are struck, the first at 0.</summary>
        internal static PlaybackNoteScheduler.NoteEvent[] NotesOf(
            INotatedPhrase phrase, Composition? piece, OutOfRangeNotePassing? passing = null)
        {
            var notes = phrase.Notes.Where(n => n.Length > 0).OrderBy(n => n.Start).ToList();
            if (notes.Count == 0) return Array.Empty<PlaybackNoteScheduler.NoteEvent>();

            int own = 0, velocity = VelocityWithoutAPiece;
            ChannelMetadata? voice = null;
            var voiceOn = new Dictionary<int, ChannelMetadata>();
            if (piece != null)
            {
                var sounding = StaffMidiNumbers.SoundingChannels(piece);
                foreach (var (channel, on) in sounding)
                    if (piece.GetChannelMetadata(channel) is { ChannelKind: ChannelKind.MetricPitchSurface or ChannelKind.AmetricPitchSurface } pitched)
                        voiceOn.TryAdd(on, pitched);
                double middle = notes.Average(n => n.Pitch);
                var itsVoice = piece.Measures.SelectMany(m => m.GetAllEvents()).SoundingNotes()
                    .Where(n => sounding.TryGetValue(n.Channel, out int on) && voiceOn.ContainsKey(on))
                    .GroupBy(n => sounding[n.Channel])
                    .OrderBy(v => phrase.Channel is { } its && sounding.TryGetValue(its, out int itsOwn) && itsOwn == v.Key ? 0 : 1)
                    .ThenBy(v => Math.Abs(v.Average(n => n.MidiNoteNum) - middle)).ThenBy(v => v.Key)
                    .FirstOrDefault();
                if (itsVoice != null)
                {
                    own = itsVoice.Key;
                    voice = voiceOn[own];
                    velocity = Math.Clamp((int)Math.Round(itsVoice.Average(n => n.EffectiveVelocity)), 1, 127);
                }
            }

            ulong first = notes[0].Start;
            return notes.Select(n =>
            {
                int outside = passing?.ChannelFor(own, n.Pitch) ?? own;
                // A passed note takes the settings of the instrument that sounds it, as in playback.
                var settings = outside != own ? voiceOn.GetValueOrDefault(outside) ?? voice : voice;
                return new PlaybackNoteScheduler.NoteEvent(n.Pitch, own, velocity, (long)(n.Start - first), (long)(n.Start - first + n.Length),
                    aftertouch: settings?.Aftertouch, midiOutChannel: outside, expression: settings?.Expression);
            }).ToArray();
        }

        /// <summary>The tempo in force at <paramref name="place"/>, in crotchets a minute: the tempo
        /// curve's, as playback reads it, or the piece's set tempo where it has none.</summary>
        internal static double TempoAt(Composition? piece, ulong place)
        {
            if (piece == null) return TempoWithoutAPiece;
            double set = Math.Max(1, piece.Tempo);
            if (piece.GetFoundationChannel() is not { } foundation
                || !piece.TryGetFunctionCurve(foundation.ChannelIndex, Composition.TempoCurveName, out var curve)) return set;
            try
            {
                int measureHint = 0;
                var position = StartPositionExHelpers.FromTicks(piece, place, ref measureHint);
                return Math.Max(1, Composition.TempoBpmFromCurveY(Math.Clamp(curve.Evaluate(position), 0, 1)));
            }
            catch { return set; }   // a place the curve cannot read
        }
    }
}

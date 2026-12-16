using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// Ruling C124 (2026-11-08, the amanuensis): the changes the user made BY HAND
    /// to the given line in the score — a note of the cantus staff dragged up or
    /// down in the Notation tab — read back as changes to the given line, the
    /// same record the engine's own suggestion uses, so the run can continue with
    /// them. The cantus the run used is the reference; a note of the cantus
    /// channel whose pitch differs from the event sounding at its start is a
    /// change. Notes of the other staves are not read here (a change to one of
    /// the engine's own voices is a user pin, not yet built).
    /// </summary>
    /// <summary>Ruling C124 second amendment (2026-11-08): one composed voice as the
    /// score shows it — its index in the piece's voice list, its name, all its notes
    /// (a note split at bar lines read as one), and the spans the user changed by
    /// hand against the run's own notes: each note added, removed, or altered in
    /// pitch or length, from its start to its end. Spans empty = unchanged.</summary>
    public sealed record VoiceAsScored(
        int VoiceIndex, string VoiceName, IReadOnlyList<VoiceEvent> ScoreEvents,
        IReadOnlyList<(long Start, long End)> ChangedSpans);

    public static class GivenLineEdits
    {
        /// <summary>C124 second amendment: every composed voice as the score shows it,
        /// with what the user changed in it against the run's notes.</summary>
        public static IReadOnlyList<VoiceAsScored> ReadVoices(AssembledMultiPiece assembled, MultiVoicePiece piece)
        {
            var result = new List<VoiceAsScored>();
            if (assembled is null || piece is null) return result;
            for (int i = 0; i < piece.Voices.Count && i < assembled.VoiceChannelIndices.Count; i++)
            {
                var scored = ScoredNotes(assembled.Composition, assembled.VoiceChannelIndices[i]);
                var ran = piece.Voices[i].Events
                    .Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)).ToHashSet();
                var shown = scored.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)).ToHashSet();
                var spans = new List<(long, long)>();
                foreach (var e in scored)
                    if (!ran.Contains((e.StartChronons, e.LengthChronons, e.Pitch)))
                        spans.Add((e.StartChronons, e.StartChronons + e.LengthChronons));
                foreach (var e in piece.Voices[i].Events)
                    if (!shown.Contains((e.StartChronons, e.LengthChronons, e.Pitch)))
                        spans.Add((e.StartChronons, e.StartChronons + e.LengthChronons));
                result.Add(new VoiceAsScored(i, piece.Voices[i].Name, scored, spans));
            }
            return result;
        }

        /// <summary>A channel's notes in time order, the segments of a note tied across
        /// bar lines joined into one.</summary>
        internal static List<VoiceEvent> ScoredNotes(Composition composition, int channel)
        {
            var notes = composition.Measures
                .Select(m => m.GetChannelBar(channel))
                .Where(b => b != null)
                .SelectMany(b => b!.Events.OfType<ZyNote>())
                .Where(n => (n.MetricChronons ?? 0UL) > 0UL)
                .OrderBy(n => n.AbsoluteStartTime)
                .ToList();
            var events = new List<VoiceEvent>();
            foreach (var n in notes)
            {
                long start = (long)n.AbsoluteStartTime;
                long length = (long)n.MetricChronons!.Value;
                if (events.Count > 0 && (n.Tie & TieFlags.Left) == TieFlags.Left)
                {
                    var last = events[^1];
                    if (last.Pitch == n.MidiNoteNum && last.StartChronons + last.LengthChronons == start)
                    {
                        events[^1] = last with { LengthChronons = last.LengthChronons + length };
                        continue;
                    }
                }
                events.Add(new VoiceEvent(start, length, n.MidiNoteNum));
            }
            return events;
        }

        /// <summary>The user's changes to the cantus, in the line's order; empty
        /// when no note of the cantus staff differs from the line the run used,
        /// or when the piece carries no cantus channel.</summary>
        public static IReadOnlyList<CantusToneSuggestion> Read(
            AssembledMultiPiece assembled, IReadOnlyList<VoiceEvent> cantusUsed, string stuckVoiceName)
        {
            var changes = new List<CantusToneSuggestion>();
            if (assembled is null || cantusUsed is null || assembled.CfChannelIndex < 0) return changes;
            int channel = assembled.CfChannelIndex;
            var byStart = new Dictionary<long, ZyNote>();
            foreach (var measure in assembled.Composition.Measures)
            {
                var bar = measure.GetChannelBar(channel);
                if (bar is null) continue;
                foreach (var note in bar.Events.OfType<ZyNote>())
                {
                    long start = (long)note.AbsoluteStartTime;
                    // A note split at a bar line is several segments; the first
                    // (the attack) speaks for the chain.
                    if (!byStart.ContainsKey(start)) byStart[start] = note;
                }
            }
            for (int i = 0; i < cantusUsed.Count; i++)
            {
                var ev = cantusUsed[i];
                if (!byStart.TryGetValue(ev.StartChronons, out var note)) continue;
                if (note.MidiNoteNum == ev.Pitch) continue;
                changes.Add(new CantusToneSuggestion(
                    i + 1, ev.Pitch, note.MidiNoteNum, ev.StartChronons, stuckVoiceName, null));
            }
            return changes;
        }
    }
}

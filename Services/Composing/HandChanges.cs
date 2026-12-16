using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// Ruling C124 second amendment (2026-11-08, his "I can and did [change the alto] in
    /// the Piano Roll. However, after I've made the changes, it doesn't try to
    /// complete"): what he has changed BY HAND in the composed voices during one seed's
    /// run — per free slot, the voice's notes as the score last showed them and every
    /// span he changed. Every continuation carries them; the composer makes the given
    /// notes they touch his, the other voices written around them. Emptied with the seed.
    /// <para>Moved here from the Counterpoint Agent Studio's window class on 2026-12-05, unchanged,
    /// so that amanuensis mode can be driven with no window (ruling D78).</para>
    /// </summary>
    public sealed class HandChanges
    {
        private readonly Dictionary<int, (IReadOnlyList<VoiceEvent> Score, List<(long Start, long End)> Spans)> _voices = new();

        public void Clear() => _voices.Clear();

        public IReadOnlyList<UserVoiceNotes>? Notes
            => _voices.Count == 0 ? null
                : _voices.Select(kv => new UserVoiceNotes(kv.Key, kv.Value.Score, kv.Value.Spans.ToList())).ToList();

        /// <summary>Reads the score as it stands against the run's notes: the voices he
        /// changed now are added (or their spans grown); every voice already his is
        /// refreshed from the score (it shows his earlier notes back in place). Returns
        /// one line per voice changed now, and the earliest changed start.</summary>
        public (List<string> Lines, long? Earliest) Take(CounterpointAgentDeployment.DeploymentResult result)
        {
            var lines = new List<string>();
            long? earliest = null;
            if (result.Assembled is not { } assembled || result.Piece is not { } piece) return (lines, earliest);
            foreach (var voice in GivenLineEdits.ReadVoices(assembled, piece))
            {
                // The kept voices and user notes run parallel to the engine's free
                // slots, which the piece lists in order with the drone among them.
                int slot = voice.VoiceIndex - piece.Voices.Take(voice.VoiceIndex).Count(v => v.Name == "Drone");
                if (voice.ChangedSpans.Count > 0)
                {
                    var spans = _voices.TryGetValue(slot, out var had) ? had.Spans : new List<(long, long)>();
                    spans.AddRange(voice.ChangedSpans);
                    _voices[slot] = (voice.ScoreEvents, spans);
                    long first = voice.ChangedSpans.Min(s => s.Start);
                    earliest = earliest is long e ? Math.Min(e, first) : first;
                    lines.Add($"{voice.VoiceName}: {voice.ChangedSpans.Count} note(s) changed from bar "
                        + $"{first / (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1}");
                }
                else if (_voices.TryGetValue(slot, out var mine))
                {
                    _voices[slot] = (voice.ScoreEvents, mine.Spans);
                }
            }
            return (lines, earliest);
        }
    }
}

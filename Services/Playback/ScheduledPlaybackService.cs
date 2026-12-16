using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Zylafaun.Models;

namespace Zylafaun.Services.Playback
{
    public sealed class ScheduledPlaybackService
    {
        private readonly SoundfontPlayer _player;

        public ScheduledPlaybackService(SoundfontPlayer player)
        {
            _player = player ?? throw new ArgumentNullException(nameof(player));
        }

        public Task PlayNotesAsync(
            IEnumerable<ZyNote> notes,
            Composition composition,
            CancellationToken cancellationToken = default)
        {
            if (composition is null) throw new ArgumentNullException(nameof(composition));

            var merged = MergeTiedSegments(notes ?? Enumerable.Empty<ZyNote>());

            var scheduled = merged
                .Where(n => n.MetricChronons.HasValue && n.MetricChronons.Value > 0)
                .Select(n => PerformanceTimeConverter.FromZyNote(n, composition))
                .OrderBy(n => n.StartOffset);

            return _player.PlayScheduledAsync(scheduled, cancellationToken);
        }

        /// <summary>
        /// Plays workspace notes using chronon-based timing (no Composition required).
        /// Per-note velocity is the note's own EffectiveVelocity (D104).
        /// </summary>
        public Task PlayWorkspaceNotesAsync(
            IEnumerable<ZyNote> notes,
            int bpm = 120,
            CancellationToken cancellationToken = default)
        {
            var merged = MergeTiedSegments(notes ?? Enumerable.Empty<ZyNote>());

            var scheduled = merged
                .Where(n => n.MetricChronons.HasValue && n.MetricChronons.Value > 0)
                .Select(n => PerformanceTimeConverter.FromZyNoteChronon(n, bpm))
                .OrderBy(n => n.StartOffset);

            return _player.PlayScheduledAsync(scheduled, cancellationToken);
        }

        /// <param name="onNoteStart">Called with a note's index in the sequence just
        /// as it begins to sound; null for no reporting.</param>
        /// <param name="stopWhenDone">True (the default) ends any still-sounding notes
        /// when the sequence ends. Since D253 the audio device keeps running either
        /// way and the reverb tail always rings out; the flag only decides whether a
        /// leftover note is released at the end.</param>
        public Task PlayPitchSequenceAsync(
            IEnumerable<int> pitches,
            System.TimeSpan noteDuration,
            int channel = 0,
            int velocity = 80,
            CancellationToken cancellationToken = default,
            Action<int>? onNoteStart = null,
            bool stopWhenDone = true)
        {
            var scheduled = PerformanceTimeConverter.FromPitchSequence(pitches, noteDuration, channel, velocity);
            return _player.PlayScheduledAsync(scheduled, cancellationToken, onNoteStart, stopWhenDone);
        }

        public void Stop()
        {
            _player.Stop();
        }

        /// <summary>
        /// Silences every sounding note on all channels; the audio engine
        /// keeps running.
        /// </summary>
        public void AllNotesOff()
        {
            _player.AllNotesOff();
        }

        /// <summary>
        /// Merges contiguous tied note segments into single notes.
        /// A tie chain is a sequence of notes with the same pitch where the first has
        /// TieFlags.Right, intermediates have TieFlags.Both, and the last has TieFlags.Left.
        /// The merged note takes the AbsoluteStartTime of the first segment and the
        /// combined duration of all segments.
        /// </summary>
        /// <summary>
        /// Keeps only the notes of the soloed channels (D183). An EMPTY
        /// <paramref name="soloedChannels"/> is the ordinary condition — no solo is
        /// running — and the notes come back untouched, so this is safe to call on
        /// every playback build. A non-empty set silences every channel outside it.
        /// Takes the soloed set as an argument rather than reading a window, so a
        /// caller with no window can play a soloed subset.
        /// </summary>
        internal static IEnumerable<ZyNote> ApplyChannelSolo(
            IEnumerable<ZyNote> notes, IReadOnlySet<int>? soloedChannels)
        {
            if (notes is null) return Enumerable.Empty<ZyNote>();
            if (soloedChannels is null || soloedChannels.Count == 0) return notes;
            return notes.Where(n => soloedChannels.Contains(n.Channel));
        }

        internal static List<ZyNote> MergeTiedSegments(IEnumerable<ZyNote> notes)
        {
            // Tie chains live WITHIN one channel, so each channel's timeline is
            // walked independently. The previous walk required a chain's
            // continuation to be the IMMEDIATELY next element of the flat
            // multi-channel time sort — any other voice's note landing between
            // two segments broke the chain, so a piece-long drone re-struck at
            // every barline in a multi-voice piece (user report 2026-07-08; a
            // single-voice list has no interleaving, which is why tests passed).
            // A continuation must also be CONTIGUOUS — opening exactly where the
            // chain so far ends — so an unrelated same-pitch note later in the
            // channel can never be absorbed.
            var result = new List<ZyNote>();

            foreach (var channel in notes.Where(n => n != null).GroupBy(n => n.Channel))
            {
                var sorted = channel
                    .OrderBy(n => n.AbsoluteStartTime)
                    .ThenBy(n => n.MidiNoteNum)
                    .ToList();

                // A continuation is looked for among ALL notes of the channel that start
                // where the chain ends, not only the next one in the sort: a tied chord's
                // tones (D386, 2026-10-20), or two tied notes sounding together, put
                // several notes at the same start, and the old walk took only the
                // immediately next element and so broke such chains.
                var consumed = new HashSet<ZyNote>(ReferenceEqualityComparer.Instance);
                for (int i = 0; i < sorted.Count; i++)
                {
                    var note = sorted[i];
                    if (consumed.Contains(note)) continue;
                    var tie = note.Tie;

                    // If this note starts a tie chain (Right or Both), accumulate segments.
                    if ((tie & TieFlags.Right) != 0)
                    {
                        ulong totalDuration = note.MetricChronons ?? 0UL;
                        ulong chainEnd = note.AbsoluteStartTime + totalDuration;

                        bool open = true;
                        while (open)
                        {
                            open = false;
                            for (int j = i + 1; j < sorted.Count && sorted[j].AbsoluteStartTime <= chainEnd; j++)
                            {
                                var next = sorted[j];
                                if (consumed.Contains(next)) continue;
                                var nextTie = next.Tie;

                                // Same pitch, Left-tied, and contiguous with the chain.
                                if (next.MidiNoteNum == note.MidiNoteNum
                                    && (nextTie & TieFlags.Left) != 0
                                    && next.AbsoluteStartTime == chainEnd)
                                {
                                    consumed.Add(next);
                                    totalDuration += next.MetricChronons ?? 0UL;
                                    chainEnd = next.AbsoluteStartTime + (next.MetricChronons ?? 0UL);
                                    // A Right flag keeps the chain open; Left-only closes it.
                                    open = (nextTie & TieFlags.Right) != 0;
                                    break;
                                }
                            }
                        }

                        // Create merged note with combined duration.
                        var merged = (ZyNote)note.Clone();
                        merged.MetricChronons = totalDuration;
                        // The merged note is one sounding note: no tie marks.
                        merged.Tie = TieFlags.None;
                        result.Add(merged);
                    }
                    else
                    {
                        result.Add(note);
                    }
                }
            }

            return result;
        }
    }
}

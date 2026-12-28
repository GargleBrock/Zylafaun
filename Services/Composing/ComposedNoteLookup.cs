using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// D493: from a composed note event back to the composition note the assembler made
    /// of it. A counterpoint tree's note leaf keeps its <see cref="VoiceEvent"/>; a click
    /// on that leaf's sphere in the Navigator selects the note this finds.
    /// </summary>
    public static class ComposedNoteLookup
    {
        /// <summary>
        /// D515 first amendment: the note of the score a tree leaf stands for. A leaf made
        /// in this session keeps its <see cref="VoiceEvent"/> and is found by
        /// <see cref="NoteOf"/>. A leaf read back from a file keeps no link (D503); it is
        /// found by what it does keep — its voice (<see cref="CantusTrunk.VoiceOn"/>,
        /// whose name is its channel's name), its span (offsets summed from the root; the
        /// tree builder widens a note's leaf to cover the breath before it, so the note
        /// starts inside the span, not always at its start) and its name, the note's pitch
        /// as the builder writes it. The earliest such note wins, in the voice's channel
        /// before any other. Null when none is found.
        /// </summary>
        public static ZyNote? NoteOfTreeLeaf(Composition composition, DeepStructureNode root, DeepStructureNode leaf)
        {
            if (composition is null) throw new ArgumentNullException(nameof(composition));
            if (root is null || leaf is null) return null;

            var path = new List<DeepStructureNode>();
            bool Walk(DeepStructureNode at)
            {
                path.Add(at);
                if (ReferenceEquals(at, leaf)) return true;
                foreach (var child in at.Children)
                    if (Walk(child)) return true;
                path.RemoveAt(path.Count - 1);
                return false;
            }
            if (!Walk(root)) return null;
            var voice = CantusTrunk.VoiceOn(path);

            if (leaf.SourceNode is VoiceEvent ev)
            {
                var voiceEvents = voice?.Nodes
                    .Select(n => n.SourceNode).OfType<VoiceEvent>().ToList();
                return NoteOf(composition, ev, voiceEvents);
            }

            ulong start = 0;
            foreach (var step in path) start += step.Offset;
            ulong end = start + Math.Max(1UL, leaf.Length);

            int? channel = voice is null ? null : ChannelOf(composition, voice);

            return NotesOf(composition)
                .Where(n => n.AbsoluteStartTime >= start && n.AbsoluteStartTime < end
                            && string.Equals(TwoSidedTreeBuilder.PitchName(n.MidiNoteNum), leaf.Name, StringComparison.Ordinal))
                .OrderBy(n => channel == n.Channel ? 0 : 1)
                .ThenBy(n => n.AbsoluteStartTime)
                .FirstOrDefault();
        }

        /// <summary>
        /// The note <see cref="PieceAssembler"/> made from <paramref name="ev"/>: a note of
        /// the composition that starts where the event starts, at its pitch — the first
        /// piece when a bar line split it. Two voices in unison both have such a note, so
        /// when <paramref name="voice"/> — every event of the event's own voice — is given,
        /// the note in that voice's channel (<see cref="ChannelOf"/>) is chosen first; next,
        /// the note carrying the event's role and provenance. Null when the composition
        /// holds no such note (the note was moved or deleted since, or this is another piece).
        /// </summary>
        public static ZyNote? NoteOf(Composition composition, VoiceEvent ev, IReadOnlyCollection<VoiceEvent>? voice = null)
        {
            if (composition is null) throw new ArgumentNullException(nameof(composition));
            var notes = NotesOf(composition);
            int? channel = voice is { Count: > 0 } ? ChannelOf(notes, voice) : null;

            ulong start = (ulong)Math.Max(0L, ev.StartChronons);
            ZyNote? best = null;
            int bestScore = -1;
            foreach (var note in notes)
            {
                if (note.AbsoluteStartTime != start || note.MidiNoteNum != ev.Pitch) continue;
                int score = (channel == note.Channel ? 2 : 0)
                            + (note.Role == ev.Role && note.Provenance == ev.Provenance ? 1 : 0);
                if (score > bestScore) { best = note; bestScore = score; }
            }
            return best;
        }

        /// <summary>
        /// The channel a composed voice was written into: the channel holding a note at the
        /// start and pitch of the most of <paramref name="voice"/>'s events. Null when none
        /// of them is found.
        /// </summary>
        public static int? ChannelOf(Composition composition, IEnumerable<VoiceEvent> voice)
        {
            if (composition is null) throw new ArgumentNullException(nameof(composition));
            return ChannelOf(NotesOf(composition), voice);
        }

        /// <summary>The channel of a tree's voice, whose name is its channel's name; null when
        /// no channel has that name.</summary>
        internal static int? ChannelOf(Composition composition, TreeVoice voice)
        {
            foreach (var pair in composition.ChannelMetadata)
                if (string.Equals(pair.Value.Name, voice.Name, StringComparison.OrdinalIgnoreCase)) return pair.Key;
            return null;
        }

        internal static List<ZyNote> NotesOf(Composition composition) =>
            composition.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>().ToList();

        private static int? ChannelOf(List<ZyNote> notes, IEnumerable<VoiceEvent> voice)
        {
            var channelsAt = notes
                .GroupBy(n => (n.AbsoluteStartTime, n.MidiNoteNum))
                .ToDictionary(g => g.Key, g => g.Select(n => n.Channel).Distinct().ToList());
            var votes = new Dictionary<int, int>();
            foreach (var ev in voice)
            {
                if (!channelsAt.TryGetValue(((ulong)Math.Max(0L, ev.StartChronons), ev.Pitch), out var channels)) continue;
                foreach (int channel in channels)
                    votes[channel] = votes.GetValueOrDefault(channel) + 1;
            }
            return votes.Count == 0 ? null : votes.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).First().Key;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// D508 fifteenth amendment (2026-12-26, his "yes, show the voices' phrases in notation too"): the
    /// notes of one phrase of a voice, for its node's face in the Navigator.
    /// <para>They are read from the score, not from the tree: the tree's own notes have the rests
    /// before them taken in (D571), and the score is what the user hears and edits. A voice's
    /// phrases meet end to end, so every note of the voice starts in one phrase and no other. The
    /// notes of the soggetto are those the composer marked so as it wrote them (D124); a note a voice
    /// sings freely, or in an entry that was given up, has no such mark.</para>
    /// </summary>
    public static class VoicePhraseNotes
    {
        /// <summary>True for a phrase of a voice; false for a phrase of the Cantus's own line and for every other node.</summary>
        public static bool IsPhraseOfAVoice(DeepStructureNode node) => node.BranchIndex >= TwoSidedTreeBranches.ComposedSide
            && string.Equals(node.Role, CantusTrunk.PhraseRole, StringComparison.Ordinal);

        /// <summary>
        /// The notes <paramref name="node"/>'s voice sings in it; null where the node is not a voice's
        /// phrase, where the score has no such voice, and where it has no note there any more.
        /// </summary>
        /// <param name="root">The score's own tree.</param>
        public static VoicePhraseNotation? Of(Composition score, DeepStructureNode root, DeepStructureNode node)
        {
            if (Sung(score, root, node) is not { } sung) return null;
            var notes = sung.Notes;
            ulong first = (ulong)notes[0].StartChronons, end = notes.Max(n => (ulong)(n.StartChronons + n.LengthChronons));
            return new VoicePhraseNotation(node.Name, sung.Channel,
                notes.Select(n => new NotatedNote((ulong)n.StartChronons, (ulong)n.LengthChronons, n.Pitch)).ToList(), sung.Soggetto,
                score.Measures.Where(m => m.EndTime > first && m.StartTime < end)
                    .Select(m => (m.StartTime, m.Duration, MeterLookup.SharedTime(m))).ToList());
        }

        /// <summary>
        /// D508 sixteenth amendment (2026-12-26, his "correct the phrases that still say 'enters' with
        /// the soggetto"): what the notes of <paramref name="node"/> hold of the entries planned for its
        /// voice, in time order. The phrase's record names the entry planned in its section, also one
        /// that begins in the voice's next phrase and one that was planned without a tone of the
        /// soggetto; the notes say what is sung. Null where <see cref="Of"/> is null.
        /// </summary>
        public static IReadOnlyList<SoggettoEntry>? EntriesIn(Composition score, DeepStructureNode root, DeepStructureNode node)
        {
            if (Sung(score, root, node) is not { } sung) return null;
            var (voice, notes, passage) = (sung.Voice, sung.Notes, sung.Passage);
            // The voice's notes in this tree: a staff can hold the notes of another tree's voice too.
            ulong begins = passage + voice.Phrases[0].Start, ends = passage + voice.Phrases[^1].Start + voice.Phrases[^1].Node.Length;
            var all = sung.OfTheVoice.Where(n => (ulong)n.StartChronons >= begins && (ulong)n.StartChronons < ends).ToList();
            int here = all.FindIndex(n => n.StartChronons == notes[0].StartChronons), after = here + notes.Count;
            var entryOf = EntriesOf(all);
            var entries = new List<SoggettoEntry>();
            if (sung.SoggettoIsUnmarked)
                entries.Add(new SoggettoEntry((ulong)notes[sung.Soggetto.Min()].StartChronons - passage, sung.Soggetto.Count, node.PhraseRecord!.EntryIntervalSemitones));
            for (int i = here; i < after;)
            {
                if (entryOf[i] is not { } entry) { i++; continue; }
                int first = i, end = i + 1;
                while (first > 0 && entryOf[first - 1] == entry) first--;
                while (end < all.Count && entryOf[end] == entry) end++;
                var stated = Enumerable.Range(first, end - first).Where(n => IsSoggetto(all[n])).ToList();
                int inThisPhrase = stated.Count(n => n >= here && n < after);
                bool begunBefore = stated.Count > 0 && stated[0] < here;
                var state = Enumerable.Range(first, end - first).Select(n => CounterpointNoteRole.Read(all[n].Role)?.Entry?.State).FirstOrDefault(s => s is not null);
                // One sung in another phrase altogether is told of there, and one planned without a
                // tone of the soggetto left no trace of it: the voice is free.
                if (inThisPhrase > 0 || stated.Count == 0 && first >= here && state is ImitationEntryState.Abandoned or ImitationEntryState.Unrealized)
                {
                    int start = Math.Max(first, here);
                    ulong at = (ulong)all[start].StartChronons - passage;
                    entries.Add(new SoggettoEntry(at, inThisPhrase,
                        IntervalOf(root, voice, entry.Point, stated.Count > 0 && state == ImitationEntryState.Realized ? all[stated[0]].Pitch : null,
                            (ulong)all[first].StartChronons - passage),
                        GivenUp: state == ImitationEntryState.Abandoned,
                        NotAllAtPlannedPitch: state == ImitationEntryState.Unrealized,
                        BeganIn: !begunBefore ? null : voice.Phrases.Last(p => passage + p.Start <= (ulong)all[stated[0]].StartChronons).Node.Name));
                }
                i = end;
            }
            return entries.OrderBy(e => e.Start).ToList();
        }

        /// <summary>
        /// The entry each note belongs to, by the number of its section and its place among the entries
        /// there; null for a note of none. A statement can begin half a bar before its entry's marks do:
        /// a note of the soggetto without them, just before others of the same soggetto, belongs to their
        /// entry. One from before the entries were marked belongs to an entry without a number.
        /// </summary>
        private static (int Point, int Ordinal)?[] EntriesOf(List<VoiceEvent> notes)
        {
            var entries = new (int Point, int Ordinal)?[notes.Count];
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                var role = CounterpointNoteRole.Read(notes[i].Role);
                entries[i] = role?.Entry is { } tag ? (tag.Point, tag.Ordinal)
                    : !IsSoggetto(notes[i]) ? null
                    : i + 1 < notes.Count && IsSoggetto(notes[i + 1]) && CounterpointNoteRole.Read(notes[i + 1].Role)!.Value.FigureIndex == role!.Value.FigureIndex
                        ? entries[i + 1] : (0, 0);
            }
            return entries;
        }

        private static bool IsSoggetto(VoiceEvent note) => CounterpointNoteRole.Read(note.Role)?.Figure == FigureKind.Soggetto;

        /// <summary>How far an entry's first note stands from the soggetto's as first stated, in
        /// semitones: by the notes where every planned one was written at its planned pitch, else as
        /// its record has it; null where neither says.</summary>
        private static int? IntervalOf(DeepStructureNode root, TreeVoice voice, int section, int? firstOfAll, ulong start)
        {
            if (firstOfAll is int pitch && CantusTrunk.Of(root)?.PlanSections?.FirstOrDefault(s => s.Number == section)?.SoggettoPitches is { Count: > 0 } soggetto)
                return pitch - soggetto[0];
            return voice.Phrases.Select(p => p.Node.PhraseRecord).FirstOrDefault(r => r is { EntersWithSoggetto: true, EntryStart: { } planned }
                && r.Section == section && start >= planned && start < planned + ChrononTime.CHRONONS_PER_WHOLE_NOTE)?.EntryIntervalSemitones;
        }

        /// <summary>A phrase as it is sung.</summary>
        /// <param name="OfTheVoice">Every note of the voice's staff.</param>
        /// <param name="Notes">The phrase's own notes, one at least.</param>
        /// <param name="Soggetto">Which of <paramref name="Notes"/> are the soggetto, counted from 0.</param>
        /// <param name="SoggettoIsUnmarked">True where they are known by their pitches alone.</param>
        /// <param name="Passage">Where the tree's time begins in the score.</param>
        private sealed record SungPhrase(TreeVoice Voice, int Channel, List<VoiceEvent> OfTheVoice, List<VoiceEvent> Notes,
            HashSet<int> Soggetto, bool SoggettoIsUnmarked, ulong Passage);

        private static SungPhrase? Sung(Composition score, DeepStructureNode root, DeepStructureNode node)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            if (root is null || node is null || !IsPhraseOfAVoice(node)) return null;
            foreach (var voice in CantusTrunk.VoicesOf(root))
                foreach (var phrase in voice.Phrases)
                {
                    if (!ReferenceEquals(phrase.Node, node)) continue;
                    // The times of a tree made for a passage are counted from the passage's start.
                    ulong passage = root.Generator?.PassageStart ?? 0;
                    if (StaffOf(score, root, voice, passage) is not var (channel, all)) return null;

                    ulong from = passage + phrase.Start, to = from + phrase.Node.Length;
                    var notes = all.Where(n => (ulong)n.StartChronons >= from && (ulong)n.StartChronons < to).ToList();
                    if (notes.Count == 0) return null;
                    var soggetto = Enumerable.Range(0, notes.Count).Where(i => IsSoggetto(notes[i])).ToHashSet();
                    bool marked = soggetto.Count > 0;
                    if (!marked) soggetto = UnmarkedStatement(root, node.PhraseRecord, passage, notes);
                    return new SungPhrase(voice, channel, all, notes, soggetto, !marked && soggetto.Count > 0, passage);
                }
            return null;
        }

        /// <summary>
        /// The opening of some pieces is written apart from the rest, and its notes carry no marks.
        /// Where the phrase's record says the voice enters with the soggetto, and the notes from there
        /// on have no mark of an entry, they are the soggetto if they follow it from its first note to
        /// its last at the interval recorded, each at most a semitone off (a sharp or a flat).
        /// </summary>
        private static HashSet<int> UnmarkedStatement(DeepStructureNode root, VoicePhraseRecord? record, ulong passage, List<VoiceEvent> notes)
        {
            var none = new HashSet<int>();
            if (record is not { EntersWithSoggetto: true, EntryDropped: false, EntryStart: { } entry, EntryIntervalSemitones: { } interval }
                || CantusTrunk.Of(root)?.PlanSections?.FirstOrDefault(s => s.Number == record.Section)?.SoggettoPitches is not { Count: > 0 } soggetto) return none;
            int first = notes.FindIndex(n => (ulong)n.StartChronons >= passage + entry);
            if (first < 0 || first + soggetto.Count > notes.Count) return none;
            for (int i = 0; i < soggetto.Count; i++)
                if (CounterpointNoteRole.Read(notes[first + i].Role)?.Entry is not null || Math.Abs(notes[first + i].Pitch - soggetto[i] - interval) > 1) return none;
            return Enumerable.Range(first, soggetto.Count).ToHashSet();
        }

        /// <summary>
        /// The staff the voice is sung on, with its notes: the staff of the voice's name (its phrases
        /// are named after it, D581), or, where none has that name now, or more than one has, the one
        /// with the most of the notes the voice was made with. A piece from before the passage was
        /// recorded may have been made anywhere in the score: there the staff has to have most of them.
        /// </summary>
        private static (int Channel, List<VoiceEvent> Notes)? StaffOf(Composition score, DeepStructureNode root, TreeVoice voice, ulong passage)
        {
            var made = new List<(ulong From, ulong To, string Pitch)>();
            foreach (var phrase in voice.Phrases)
                foreach (var note in phrase.Node.Children.Where(c => c.Children.Count == 0))
                {
                    ulong at = passage + phrase.Start + note.Offset;
                    made.Add((at, at + Math.Max(1UL, note.Length), note.Name));
                }

            var staves = score.Measures.SelectMany(m => m.GetAllEvents()).SoundingNotes().GroupBy(n => n.Channel)
                .Select(staff => (Channel: staff.Key, Notes: Sounding(staff),
                    Named: string.Equals(VoiceBranchNames.StaffName(score, staff.Key), voice.Name, StringComparison.OrdinalIgnoreCase)))
                .Select(staff => (staff.Channel, staff.Notes, staff.Named, Kept: KeptOf(made, staff.Notes)))
                .OrderByDescending(staff => staff.Named).ThenByDescending(staff => staff.Kept).ThenBy(staff => staff.Channel)
                .ToList();
            if (staves.Count == 0) return null;
            var best = staves[0];
            bool sure = best.Named && root.Generator is not null;
            return sure || best.Kept * 2 > made.Count ? (best.Channel, best.Notes) : null;
        }

        /// <summary>How many of the notes a voice was made with stand in these. The tree's note has
        /// the rest before it taken in, so the score's note starts within it.</summary>
        private static int KeptOf(List<(ulong From, ulong To, string Pitch)> made, List<VoiceEvent> notes)
        {
            int kept = 0, next = 0;
            foreach (var (from, to, pitch) in made)
            {
                while (next < notes.Count && (ulong)notes[next].StartChronons < from) next++;
                for (int i = next; i < notes.Count && (ulong)notes[i].StartChronons < to; i++)
                    if (string.Equals(TwoSidedTreeBuilder.PitchName(notes[i].Pitch), pitch, StringComparison.Ordinal)) { kept++; break; }
            }
            return kept;
        }

        /// <summary>A staff's notes in time order, the parts of a tied note as one.</summary>
        private static List<VoiceEvent> Sounding(IEnumerable<ZyNote> staff) => CounterpointAssetAdapter.MergeTiedChains(staff
            .Where(n => n.MetricChronons is > 0)
            .Select(n => ((long)n.AbsoluteStartTime, (long)n.MetricChronons!.Value, n.MidiNoteNum, n.Tie & TieFlags.Both, n.Role, n.Provenance))
            .ToList());
    }
}

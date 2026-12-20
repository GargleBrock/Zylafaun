using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// D508 third and fourth amendments (2026-11-15): writes onto a composed piece's tree
    /// what the engine used in writing it — the plan on the CANTUS, the voices' parent (D597;
    /// on the root until then, when the voices grew from the root), one
    /// <see cref="PlanSectionRecord"/> per section, and on each voice's PHRASE node that
    /// voice's own <see cref="VoicePhraseRecord"/> (his principle: information used in
    /// constructing a child node belongs in the parent node). Reads the plans the composer
    /// already holds; writes the tree's fields and nothing else.
    /// <para>Not yet recorded, because the search does not report it per voice: whether a
    /// planned entry or a planned close was dropped. The two fields stay false.</para>
    /// </summary>
    public static class GenerationRecordWriter
    {
        /// <param name="root">The tree, as <see cref="TwoSidedTreeBuilder"/> built it.</param>
        /// <param name="phrases">The plan's sections in time order, as chronon spans.</param>
        /// <param name="given">The given line the plans were made on (their given-note
        /// indexes count into it).</param>
        /// <param name="slotOfVoice">Each composed voice's name (as its branch
        /// is named) to its free-slot number in the plans.</param>
        public static void Record(
            DeepStructureNode root,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            IReadOnlyList<VoiceEvent> given,
            IReadOnlyList<ImitationPlanEntry>? imitation,
            IReadOnlyList<CadencePlanEntry>? cadences,
            IReadOnlyDictionary<string, int> slotOfVoice,
            bool givenStatesSubjectFirst)
        {
            if (root is null || phrases is null || phrases.Count == 0) return;

            // ── The Cantus, which every voice grows from: the plan ──
            var sections = new List<PlanSectionRecord>(phrases.Count);
            var firstStatementPitch = new int?[phrases.Count];
            for (int k = 0; k < phrases.Count; k++)
            {
                var record = new PlanSectionRecord
                {
                    Number = k + 1,
                    Start = phrases[k].Start,
                    Length = phrases[k].End - phrases[k].Start,
                    GivenMelodyStatesSubjectFirst = givenStatesSubjectFirst,
                    SubjectSource = "the given line's notes at the head of the section",
                };
                var point = imitation?.FirstOrDefault(p => p.Phrase == k);
                if (point is not null && point.Entries.Count > 0)
                {
                    // The subject as first stated: the given line's own notes where it
                    // states it first, else the earliest entry's statement tones.
                    var earliest = point.Entries.OrderBy(e => e.EntryGivenIndex).First();
                    var tones = earliest.Pins
                        .OrderBy(p => p.GivenIndex).ThenBy(p => p.AttackOrdinal < 0 ? int.MaxValue : p.AttackOrdinal)
                        .ToList();
                    if (givenStatesSubjectFirst && point.FirstGivenIndex >= 0 && point.FirstGivenIndex < given.Count)
                    {
                        int count = Math.Max(1, tones.Count);
                        for (int g = point.FirstGivenIndex; g < given.Count && record.SubjectPitches.Count < count
                             && (ulong)given[g].StartChronons < phrases[k].End; g++)
                            record.SubjectPitches.Add(given[g].Pitch);
                    }
                    else
                        record.SubjectPitches.AddRange(tones.Select(p => p.Pitch));
                    if (record.SubjectPitches.Count > 0) firstStatementPitch[k] = record.SubjectPitches[0];
                }
                var cadence = cadences?.FirstOrDefault(c => c.Phrase == k);
                if (cadence is not null) record.ClosingTone = cadence.ClosingTone;
                else
                {
                    foreach (var e in given)
                        if ((ulong)Math.Max(0L, e.StartChronons) >= phrases[k].Start
                            && (ulong)Math.Max(0L, e.StartChronons) < phrases[k].End)
                            record.ClosingTone = e.Pitch;   // the last one in the section stands
                }
                sections.Add(record);
            }
            (CantusTrunk.Of(root) ?? root).PlanSections = sections;

            // ── Each voice's phrase nodes: that voice's own part ──
            foreach (var voice in CantusTrunk.VoicesOf(root))
            {
                if (voice.BranchIndex < TwoSidedTreeBranches.ComposedSide) continue;
                // The Cantus itself, sounding: nothing was planned for it, so it has no part
                // to record.
                if (voice.Role == VoiceBranchNames.CantusVoice) continue;
                if (!slotOfVoice.TryGetValue(voice.Name ?? string.Empty, out int slot)) slot = -1;
                foreach (var phrase in voice.Children)
                {
                    // The phrase's section: the one its first note starts in.
                    if (phrase.Children.FirstOrDefault(c => c.SourceNode is VoiceEvent)?.SourceNode is not VoiceEvent first)
                        continue;
                    ulong at = (ulong)Math.Max(0L, first.StartChronons);
                    int k = -1;
                    for (int i = 0; i < phrases.Count; i++)
                        if (at >= phrases[i].Start && at < phrases[i].End) { k = i; break; }
                    if (k < 0) continue;

                    var record = new VoicePhraseRecord { Section = k + 1 };
                    var entry = slot < 0 ? null
                        : imitation?.FirstOrDefault(p => p.Phrase == k)?.Entries.FirstOrDefault(e => e.Slot == slot);
                    if (entry is not null)
                    {
                        record.EntersWithSubject = true;
                        if (entry.EntryGivenIndex >= 0 && entry.EntryGivenIndex < given.Count)
                            record.EntryStart = (ulong)Math.Max(0L, given[entry.EntryGivenIndex].StartChronons);
                        var firstTone = entry.Pins
                            .OrderBy(p => p.GivenIndex).ThenBy(p => p.AttackOrdinal < 0 ? int.MaxValue : p.AttackOrdinal)
                            .Select(p => (int?)p.Pitch).FirstOrDefault();
                        if (firstTone is int tone && firstStatementPitch[k] is int subjectStart)
                            record.EntryIntervalSemitones = tone - subjectStart;
                    }
                    var part = slot < 0 ? null
                        : cadences?.FirstOrDefault(c => c.Phrase == k)?.Voices.FirstOrDefault(v => v.Slot == slot);
                    if (part is not null) record.PartInClose = part.Role.ToString();
                    phrase.PhraseRecord = record;
                }
            }
        }
    }
}

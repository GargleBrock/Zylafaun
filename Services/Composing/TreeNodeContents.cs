using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Zylafaun.Models;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// D508 (his words 2026-11-15, on a node of a stored generative tree: "What I want to do
    /// is see the contents of the node"): what one node of a Navigator tree holds, as plain
    /// text — its name and role, the voice it belongs to, its level above the root, and how
    /// many branches grow from it (second amendment, 2026-11-15: his "the only useful thing
    /// is the single line, which gives the number of branches ... We do not need the note
    /// data"; the start, end, length, branch list and notes the box first showed are gone).
    /// Reads the tree; changes nothing. What he asked for in their place — the node's
    /// relationship to the given melody and its imitation content — is not recorded in a
    /// tree yet and is not shown.
    /// </summary>
    public static class TreeNodeContents
    {

        public static string Describe(DeepStructureNode root, DeepStructureNode node, Composition? composition)
        {
            if (root is null) throw new ArgumentNullException(nameof(root));
            if (node is null) throw new ArgumentNullException(nameof(node));

            var path = PathTo(root, node) ?? new List<DeepStructureNode> { node };

            // The voice this node belongs to (D597). A tree of one voice has none: its phrases
            // grow from the root itself (D582).
            var voice = CantusTrunk.VoiceOn(path) is { } found && found.BranchIndex != 0 ? found : null;

            var text = new StringBuilder();
            text.AppendLine($"Name: {(string.IsNullOrWhiteSpace(node.Name) ? "(none)" : node.Name)}");
            if (!string.IsNullOrWhiteSpace(node.Role)) text.AppendLine($"Role: {node.Role}");
            if (voice is not null && !ReferenceEquals(voice.OwnNode, node)) text.AppendLine($"Voice: {voice.Name}");
            text.AppendLine($"Level: {path.Count - 1} above the root");
            // D508 second amendment (2026-11-15): below the four lines above, only the
            // count of branches; no start, end or length, no list of the branches, no notes.
            text.AppendLine($"Number of branches: {node.Children.Count}");

            // D508 third and fourth amendments: what the engine used, written out from
            // the node's named fields — the plan on the Cantus, each section's line on the
            // section too (D597), a voice's own part on its phrase node.
            // Tenth amendment, and D597's first: the mode on the root; on the Cantus, above the
            // plan, each voice with its role, range and place, the order they were composed in
            // and the preferences of the top, the inner and the bottom voices.
            if (node.PieceMode is { } mode)
            {
                text.AppendLine();
                text.AppendLine($"Mode: {mode.Mode}, final {mode.Final}");
            }
            if (node.Voices is { Count: > 0 } records)
            {
                text.AppendLine();
                text.AppendLine("The voices made from it:");
                foreach (var record in records.OrderBy(r => r.RangeAndPlace?.NumberFromTheTop ?? int.MaxValue))
                    text.AppendLine($"  {record.Name}: {record.Role}"
                        + (record.RangeAndPlace is { } its
                            ? $"; range {PitchName(its.LowestPitch)} to {PitchName(its.HighestPitch)}; {PlaceOf(root, its)}"
                            : ""));
            }
            if (node.VoicesInTheOrderComposed is { Count: > 0 } order)
            {
                text.AppendLine();
                text.AppendLine("The order the voices were composed in:");
                for (int i = 0; i < order.Count; i++)
                    text.AppendLine($"  {i + 1}. {NamesOf(root, order[i])}{(order[i].Count > 1 ? ", together" : "")}");
            }
            if (node.VoicePreferences is { Count: > 0 } preferences)
                foreach (var set in preferences)
                {
                    text.AppendLine();
                    text.AppendLine($"Preferences for {VoicesIn(set.Place)}:");
                    text.AppendLine($"  Note lengths, as multiples of the usual share: {LengthsOf(set)}");
                    text.AppendLine($"  Moves by price, the most preferred first: {MovesOf(set)}");
                }
            if (node.VoiceRangeAndPlace is { } own)
            {
                text.AppendLine();
                text.AppendLine($"Range: {PitchName(own.LowestPitch)} to {PitchName(own.HighestPitch)}");
                text.AppendLine($"Place: {PlaceOf(root, own)}");
                if (CantusTrunk.Of(root)?.VoicePreferences is { Count: > 0 })
                    text.AppendLine($"Composed by the Cantus's preferences for {VoicesIn(own.Place)}");
            }
            if (node.PlanSections is { Count: > 0 } plan)
            {
                text.AppendLine();
                text.AppendLine($"The plan every voice was written from: {plan.Count} sections");
                foreach (var s in plan)
                    text.AppendLine($"  Section {s.Number}: {SectionLine(s)}");
            }
            if (CantusTrunk.SectionNumberOf(root, node) is > 0 and var number)
            {
                text.AppendLine();
                if (CantusTrunk.Of(root)?.PlanSections?.FirstOrDefault(s => s.Number == number) is { } section)
                    text.AppendLine(SectionLine(section));
                // Where the phrases stand on the section, they are its branches, counted above.
                int phrases = CantusTrunk.MadeWith(root, node).Count;
                if (phrases != node.Children.Count) text.AppendLine($"Phrases made from it: {phrases}");
            }
            if (node.PhraseRecord is { } part)
            {
                text.AppendLine();
                text.AppendLine($"Made from section {part.Section} of the Cantus");
                string entry = (part.EntryStart is ulong at ? $" at {Place(at)}" : "")
                    + (part.EntryIntervalSemitones is int by ? $", {IntervalName(by)} the first statement" : "");
                // D508 seventh amendment: an entry or a close that was given up says so on its
                // own line. Eighth amendment: so does one written with some of its planned notes
                // not at their planned pitch.
                text.AppendLine(!part.EntersWithSubject
                    ? "Free in this phrase: no entry with the subject was planned for this voice"
                    : part.EntryDropped
                        ? $"An entry with the subject was planned{entry}; it was given up, and the voice is free there"
                        : part.EntryNotAllAtPlannedPitch
                            ? $"Enters with the subject{entry}; some of its planned notes were not written at their planned pitch"
                            : $"Enters with the subject{entry}");
                int planned = part.CloseNotesPlanned, written = part.CloseNotesAtPlannedPitch;
                text.AppendLine(part.PartInClose is not { } close ? "Part in the close: none planned"
                    : planned > 0 && written == 0
                        ? $"Part in the close: {close} was planned; none of its notes was written"
                        : written < planned
                            ? $"Part in the close: {close}; {written} of its {planned} planned notes "
                              + (written == 1 ? "was written at its planned pitch" : "were written at their planned pitch")
                            : $"Part in the close: {close}");
            }
            return text.ToString().TrimEnd();
        }

        /// <summary>"the top voice", "the inner voices", "the bottom voice".</summary>
        private static string VoicesIn(VoicePlace place) => place switch
        {
            VoicePlace.Top => "the top voice",
            VoicePlace.Bottom => "the bottom voice",
            _ => "the inner voices",
        };

        /// <summary>The names of the voices with the numbers <paramref name="branches"/>, as they
        /// are named now: "Alto and Tenor".</summary>
        private static string NamesOf(DeepStructureNode root, IReadOnlyList<int> branches)
        {
            var names = branches.Select(b => CantusTrunk.VoicesOf(root).FirstOrDefault(v => v.BranchIndex == b)?.Name
                                             ?? $"Branch {b}").ToList();
            return names.Count < 2 ? string.Concat(names) : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];
        }

        /// <summary>A voice's place in words: "the top voice", "the bottom voice", or for one
        /// between them "an inner voice, just above the Tenor" (the next composed voice below it).</summary>
        private static string PlaceOf(DeepStructureNode root, VoiceRangeAndPlaceRecord own)
        {
            if (own.Place != VoicePlace.Inner) return VoicesIn(own.Place);
            var below = CantusTrunk.VoicesOf(root)
                .FirstOrDefault(v => v.RangeAndPlace?.NumberFromTheTop == own.NumberFromTheTop + 1);
            return "an inner voice" + (below is null ? "" : $", just above the {below.Name}")
                   + $", number {own.NumberFromTheTop} from the top";
        }

        /// <summary>Each note length with its factor, the largest first: "crotchet 3.12, minim 0.83".</summary>
        private static string LengthsOf(VoicePreferencesRecord set) => string.Join(", ", new (string Length, double Factor)[]
            {
                ("crotchet", set.CrotchetFactor), ("minim", set.MinimFactor), ("dotted minim", set.DottedMinimFactor),
                ("semibreve", set.SemibreveFactor), ("dotted semibreve", set.DottedSemibreveFactor), ("breve", set.BreveFactor),
            }.OrderByDescending(l => l.Factor).Select(l => $"{l.Length} {l.Factor.ToString("0.##", CultureInfo.InvariantCulture)}"));

        /// <summary>Each kind of move with its price, the lowest first: "step −200, third −150".</summary>
        private static string MovesOf(VoicePreferencesRecord set) => string.Join(", ", new (string Move, double Price)[]
            {
                ("same note", set.SameNotePrice), ("step", set.StepPrice), ("third", set.ThirdPrice), ("larger leap", set.LargerLeapPrice),
            }.OrderBy(m => m.Price).Select(m => $"{m.Move} {m.Price.ToString("0.##", CultureInfo.InvariantCulture)}"));

        /// <summary>One section of the plan in words: where it stands, where its subject came
        /// from, what it closes on.</summary>
        private static string SectionLine(PlanSectionRecord s) =>
            $"{Place(s.Start)} to {Place(s.Start + s.Length)}; "
            // D508 fifth amendment: the subject's notes are not written out, since this node
            // cannot regenerate them; only where it came from.
            + (s.SubjectPitches.Count > 0
                ? $"subject from {s.SubjectSource}"
                  + (s.GivenMelodyStatesSubjectFirst ? " (the given melody states it first)" : "")
                : "no subject planned")
            + $"; closes on {PitchName(s.ClosingTone)}";

        /// <summary>"bar 7 beat 3": bars of four crotchets counted from the piece's start.</summary>
        private static string Place(ulong time)
        {
            ulong bar = ChrononTime.CHRONONS_PER_WHOLE_NOTE, crotchet = bar / 4;
            double beat = (time % bar) / (double)crotchet + 1;
            return $"bar {time / bar + 1}" + (time % bar == 0 ? "" : $" beat {beat:0.##}");
        }

        private static readonly string[] PitchNames = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };

        /// <summary>A MIDI pitch as a letter and octave, middle C = C4.</summary>
        private static string PitchName(int pitch) => PitchNames[((pitch % 12) + 12) % 12] + (pitch / 12 - 1);

        /// <summary>An interval in semitones as words: "a fifth above", "an octave below", "at the pitch of".</summary>
        private static string IntervalName(int semitones)
        {
            if (semitones == 0) return "at the pitch of";
            int size = Math.Abs(semitones);
            string[] names = { "a unison", "a minor second", "a major second", "a minor third", "a major third", "a fourth",
                "a tritone", "a fifth", "a minor sixth", "a major sixth", "a minor seventh", "a major seventh" };
            string name = size % 12 == 0 ? (size == 12 ? "an octave" : $"{size / 12} octaves")
                : size < 12 ? names[size] : $"{names[size % 12]} and {(size / 12 == 1 ? "an octave" : $"{size / 12} octaves")}";
            return $"{name} {(semitones > 0 ? "above" : "below")}";
        }

        /// <summary>The nodes from the root to <paramref name="node"/>, both included; null when it is not in the tree.</summary>
        private static List<DeepStructureNode>? PathTo(DeepStructureNode root, DeepStructureNode node)
        {
            var path = new List<DeepStructureNode>();
            bool Walk(DeepStructureNode at)
            {
                path.Add(at);
                if (ReferenceEquals(at, node)) return true;
                foreach (var child in at.Children)
                    if (Walk(child)) return true;
                path.RemoveAt(path.Count - 1);
                return false;
            }
            return Walk(root) ? path : null;
        }

    }
}

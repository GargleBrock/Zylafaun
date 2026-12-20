using System;
using System.Collections.Generic;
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

            // The voice: the branch this node stands in (the node itself when it is one), a
            // branch of the Cantus or of the root (D597). A tree of one voice has none: its
            // phrases grow from the root itself (D582).
            var voice = CantusTrunk.VoiceOn(path) is { } branch && branch.BranchIndex != 0 ? branch : null;

            var text = new StringBuilder();
            text.AppendLine($"Name: {(string.IsNullOrWhiteSpace(node.Name) ? "(none)" : node.Name)}");
            if (!string.IsNullOrWhiteSpace(node.Role)) text.AppendLine($"Role: {node.Role}");
            if (voice is not null && !ReferenceEquals(voice, node)) text.AppendLine($"Voice: {voice.Name}");
            text.AppendLine($"Level: {path.Count - 1} above the root");
            // D508 second amendment (2026-11-15): below the four lines above, only the
            // count of branches; no start, end or length, no list of the branches, no notes.
            text.AppendLine($"Number of branches: {node.Children.Count}");

            // D508 third and fourth amendments: what the engine used, written out from
            // the node's named fields — the plan on the Cantus, each section's line on the
            // section too (D597), a voice's own part on its phrase node.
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
                text.AppendLine($"Phrases made from it: {CantusTrunk.MadeWith(root, node).Count}");
            }
            if (node.PhraseRecord is { } part)
            {
                text.AppendLine();
                text.AppendLine($"Made from section {part.Section} of the Cantus");
                text.AppendLine(part.EntersWithSubject
                    ? "Enters with the subject"
                      + (part.EntryStart is ulong at ? $" at {Place(at)}" : "")
                      + (part.EntryIntervalSemitones is int by ? $", {IntervalName(by)} the first statement" : "")
                    : "Free in this phrase: no entry with the subject was planned for this voice");
                text.AppendLine(part.PartInClose is { } close
                    ? $"Part in the close: {close}" : "Part in the close: none planned");
                if (part.EntryDropped) text.AppendLine("The search dropped the planned entry");
                if (part.CloseDropped) text.AppendLine("The search dropped the planned close");
            }
            return text.ToString().TrimEnd();
        }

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

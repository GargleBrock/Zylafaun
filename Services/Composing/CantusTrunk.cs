using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// D597 (2026-12-20, his report: "the Cantus is generated first, and it becomes the source
    /// material for the voices. This relationship is not shown in the tree ... its influence is
    /// really from the root up"): in a generated piece's tree the Cantus is the TRUNK. It stands
    /// directly on the root, on the root's own plane (branch number 0); the sections the piece
    /// was cut into stand on it; and every voice generated from it is a lateral branch of it.
    /// Toward the surface, so:
    /// <code>
    ///   voices' branches (+1, +2, …)      a fixed voice of the score (a child of the root)
    ///          sections of the Cantus
    ///               the Cantus
    ///                the root
    /// </code>
    /// This class is the one place that knows that shape: which node is the trunk, which nodes
    /// are its sections, which are the voices' branches, and which phrases were made from which
    /// section. A tree without a trunk (the Sketch's, a chant's, a piece saved before this
    /// ruling) has its voices on the root, and everything here answers for it too.
    /// </summary>
    public static class CantusTrunk
    {
        /// <summary>The trunk's role.</summary>
        public const string Role = "Cantus, the source of the voices";

        /// <summary>The role of one section the Cantus was cut into.</summary>
        public const string SectionRole = "Section of the Cantus";

        /// <summary>The role of a phrase, of the Cantus or of a voice.</summary>
        private const string PhraseRole = "Phrase";

        /// <summary>The Cantus's node, or null where the tree has none.</summary>
        public static DeepStructureNode? Of(DeepStructureNode? root)
            => root?.Children.FirstOrDefault(c => c.BranchIndex == root.BranchIndex
                                                  && string.Equals(c.Role, Role, StringComparison.Ordinal));

        /// <summary>Every voice's branch: those growing from the Cantus, then the root's other
        /// children; without a trunk, the root's children.</summary>
        public static IEnumerable<DeepStructureNode> VoicesOf(DeepStructureNode? root)
        {
            if (root is null) return Enumerable.Empty<DeepStructureNode>();
            var trunk = Of(root);
            return trunk is null
                ? root.Children
                : trunk.Children.Where(c => c.BranchIndex != trunk.BranchIndex)
                    .Concat(root.Children.Where(c => !ReferenceEquals(c, trunk)));
        }

        /// <summary>The voice's branch that the last node of <paramref name="pathFromRoot"/> (the
        /// root first) stands in, the branch's own node included; null for the root, the Cantus
        /// and what stands on the Cantus itself.</summary>
        public static DeepStructureNode? VoiceOn(IReadOnlyList<DeepStructureNode> pathFromRoot)
        {
            if (pathFromRoot.Count < 2) return null;
            var trunk = Of(pathFromRoot[0]);
            if (!ReferenceEquals(pathFromRoot[1], trunk)) return pathFromRoot[1];
            return pathFromRoot.Count >= 3 && pathFromRoot[2].BranchIndex != trunk!.BranchIndex ? pathFromRoot[2] : null;
        }

        /// <summary>
        /// The sections of the Cantus in time order, with where each starts counted from the
        /// root: the sections the piece was cut into, or, where the piece was not cut (a cantus
        /// firmus keeps its own phrases), the Cantus's own phrases. Section n of the plan is the
        /// n-th of them.
        /// </summary>
        public static IReadOnlyList<(DeepStructureNode Node, ulong Start)> SectionsOf(DeepStructureNode? root)
        {
            var trunk = Of(root);
            if (trunk is null) return Array.Empty<(DeepStructureNode, ulong)>();
            var sections = new List<(DeepStructureNode Node, ulong Start)>();
            var phrases = new List<(DeepStructureNode Node, ulong Start)>();
            void Walk(DeepStructureNode node, ulong start)
            {
                foreach (var child in node.Children)
                {
                    if (child.BranchIndex != trunk!.BranchIndex) continue;
                    ulong at = start + child.Offset;
                    if (string.Equals(child.Role, SectionRole, StringComparison.Ordinal)) sections.Add((child, at));
                    else if (string.Equals(child.Role, PhraseRole, StringComparison.Ordinal)) phrases.Add((child, at));
                    else Walk(child, at);
                }
            }
            Walk(trunk, root!.Offset + trunk.Offset);
            return (sections.Count > 0 ? sections : phrases).OrderBy(s => s.Start).ToList();
        }

        /// <summary>The number of the section <paramref name="node"/> is, from 1; 0 when it is none.</summary>
        public static int SectionNumberOf(DeepStructureNode? root, DeepStructureNode? node)
        {
            if (node is null) return 0;
            var sections = SectionsOf(root);
            for (int i = 0; i < sections.Count; i++)
                if (ReferenceEquals(sections[i].Node, node)) return i + 1;
            return 0;
        }

        /// <summary>
        /// The nodes joined to <paramref name="node"/> by what was made from what: for a section
        /// of the Cantus, the phrase (or phrases) each voice made from it; for such a phrase, its
        /// section. Empty for every other node, and for a fixed voice's phrase, which was not
        /// made from the Cantus. A phrase's section is the one its record names; a phrase with
        /// no record (a piece whose Cantus kept its own phrases) belongs to the section its
        /// middle falls in.
        /// </summary>
        public static IReadOnlyList<DeepStructureNode> MadeWith(DeepStructureNode? root, DeepStructureNode? node)
        {
            var none = Array.Empty<DeepStructureNode>();
            if (root is null || node is null || Of(root) is not { } trunk) return none;
            bool onTheTrunksLine = node.BranchIndex == trunk.BranchIndex;
            if (!onTheTrunksLine && !string.Equals(node.Role, PhraseRole, StringComparison.Ordinal)) return none;
            var sections = SectionsOf(root);
            if (sections.Count == 0) return none;

            ulong trunkStart = root.Offset + trunk.Offset;
            int chosen = onTheTrunksLine ? SectionNumberOf(root, node) : 0;
            if (onTheTrunksLine && chosen == 0) return none;

            var found = new List<DeepStructureNode>();
            foreach (var voice in trunk.Children)
            {
                if (voice.BranchIndex == trunk.BranchIndex) continue;
                foreach (var phrase in voice.Children)
                {
                    int section = SectionOfPhrase(phrase, trunkStart + voice.Offset + phrase.Offset, sections);
                    if (section == 0) continue;
                    if (onTheTrunksLine) { if (section == chosen) found.Add(phrase); }
                    else if (ReferenceEquals(phrase, node)) return new[] { sections[section - 1].Node };
                }
            }
            return found;
        }

        private static int SectionOfPhrase(
            DeepStructureNode phrase, ulong phraseStart, IReadOnlyList<(DeepStructureNode Node, ulong Start)> sections)
        {
            if (!string.Equals(phrase.Role, PhraseRole, StringComparison.Ordinal)) return 0;
            if (phrase.PhraseRecord is { } record)
                return record.Section >= 1 && record.Section <= sections.Count ? record.Section : 0;
            ulong middle = phraseStart + phrase.Length / 2;
            for (int i = 0; i < sections.Count; i++)
                if (middle >= sections[i].Start && middle < sections[i].Start + sections[i].Node.Length) return i + 1;
            return 0;
        }

        /// <summary>How many levels the Cantus's own line has above the Cantus: 1 where only its
        /// sections stand on it, more where it keeps its own units, phrases and words.</summary>
        public static int OwnLevelsAbove(DeepStructureNode trunk)
        {
            int levels = 0;
            foreach (var child in trunk.Children)
                if (child.BranchIndex == trunk.BranchIndex)
                    levels = Math.Max(levels, 1 + OwnLevelsAbove(child));
            return levels;
        }
    }
}

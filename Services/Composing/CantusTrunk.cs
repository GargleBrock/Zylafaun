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
    /// directly on the root, on the root's own plane (branch number 0), and the sections the piece
    /// was cut into stand on it. Its first amendment (2026-12-23): each voice's phrase stands on
    /// the section it was made from, so that everything planned for the phrase is held between it
    /// and the root, and no link crosses the tree. Toward the surface, so:
    /// <code>
    ///   the phrase each voice made from the section      a fixed voice of the score
    ///          (branch numbers +1, +2, …)                 (a child of the root)
    ///               sections of the Cantus
    ///                    the Cantus, which holds what each voice keeps for the whole piece
    ///                     the root
    /// </code>
    /// This class is the one place that knows that shape: which node is the trunk, which nodes
    /// are its sections, which are the voices, and which phrases were made from which section. A
    /// piece saved between those two dates has a node for each voice on the Cantus, with the
    /// voice's phrases on it; a tree without a trunk (the Sketch's, a chant's, a piece saved
    /// before 2026-12-20) has its voices on the root. Everything here answers for them too.
    /// </summary>
    public static class CantusTrunk
    {
        /// <summary>The trunk's role.</summary>
        public const string Role = "Cantus, the source of the voices";

        /// <summary>The role of one section the Cantus was cut into.</summary>
        public const string SectionRole = "Section of the Cantus";

        /// <summary>The role of a phrase, of the Cantus or of a voice.</summary>
        internal const string PhraseRole = "Phrase";

        /// <summary>The Cantus's node, or null where the tree has none.</summary>
        public static DeepStructureNode? Of(DeepStructureNode? root)
            => root?.Children.FirstOrDefault(c => c.BranchIndex == root.BranchIndex
                                                  && string.Equals(c.Role, Role, StringComparison.Ordinal));

        /// <summary>Every voice of the tree: those made from the Cantus, in the order they were
        /// put on it, then the root's other children; without a trunk, the root's children.</summary>
        public static IReadOnlyList<TreeVoice> VoicesOf(DeepStructureNode? root)
        {
            var voices = new List<TreeVoice>();
            if (root is null) return voices;
            var trunk = Of(root);
            if (trunk is not null)
            {
                var sections = SectionsOf(root);
                ulong trunkStart = root.Offset + trunk.Offset;
                if (trunk.Voices is { } records)
                {
                    // The phrases stand on the sections, or on the Cantus itself where it has none.
                    var standsOn = sections.Count > 0
                        ? sections.Select((s, i) => (s.Node, s.Start, Section: i + 1)).ToList()
                        : new List<(DeepStructureNode Node, ulong Start, int Section)> { (trunk, trunkStart, 0) };
                    var phrasesOf = standsOn
                        .SelectMany(s => s.Node.Children.Where(c => c.BranchIndex != trunk.BranchIndex)
                            .Select(c => new TreeVoice.Phrase(c, s.Start + c.Offset, s.Section)))
                        .ToLookup(p => p.Node.BranchIndex);
                    foreach (var record in records)
                        voices.Add(new TreeVoice(record, phrasesOf[record.BranchIndex].OrderBy(p => p.Start).ToList()));
                }
                else
                {
                    foreach (var own in trunk.Children.Where(c => c.BranchIndex != trunk.BranchIndex))
                        voices.Add(WithItsOwnNode(own, trunkStart + own.Offset, sections, fromTheCantus: true));
                }
            }
            foreach (var own in root.Children)
                if (!ReferenceEquals(own, trunk))
                    voices.Add(WithItsOwnNode(own, root.Offset + own.Offset,
                        Array.Empty<(DeepStructureNode, ulong)>(), fromTheCantus: false));
            return voices;
        }

        private static TreeVoice WithItsOwnNode(DeepStructureNode own, ulong start,
            IReadOnlyList<(DeepStructureNode Node, ulong Start)> sections, bool fromTheCantus) =>
            new(own, start, fromTheCantus, own.Children
                .Select(c => new TreeVoice.Phrase(c, start + c.Offset,
                    fromTheCantus ? SectionOfPhrase(c, start + c.Offset, sections) : 0))
                .ToList());

        /// <summary>The voice that the last node of <paramref name="pathFromRoot"/> (the root
        /// first) belongs to, the voice's own node included; null for the root, the Cantus and
        /// what stands on the Cantus's own line.</summary>
        public static TreeVoice? VoiceOn(IReadOnlyList<DeepStructureNode> pathFromRoot)
        {
            if (pathFromRoot.Count < 2) return null;
            var root = pathFromRoot[0];
            var trunk = Of(root);
            if (!ReferenceEquals(pathFromRoot[1], trunk))
                return VoicesOf(root).FirstOrDefault(v => ReferenceEquals(v.OwnNode, pathFromRoot[1]));
            var ofAVoice = pathFromRoot.Skip(2).FirstOrDefault(n => n.BranchIndex != trunk!.BranchIndex);
            return ofAVoice is null ? null
                : VoicesOf(root).FirstOrDefault(v => v.IsMadeFromTheCantus && v.BranchIndex == ofAVoice.BranchIndex);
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
        /// made from the Cantus.
        /// </summary>
        public static IReadOnlyList<DeepStructureNode> MadeWith(DeepStructureNode? root, DeepStructureNode? node)
        {
            var none = Array.Empty<DeepStructureNode>();
            if (root is null || node is null || Of(root) is not { } trunk) return none;
            var sections = SectionsOf(root);
            if (sections.Count == 0) return none;
            var phrases = VoicesOf(root).Where(v => v.IsMadeFromTheCantus)
                .SelectMany(v => v.Phrases).Where(p => p.Section > 0);

            if (node.BranchIndex != trunk.BranchIndex)
                return phrases.Where(p => ReferenceEquals(p.Node, node))
                    .Select(p => sections[p.Section - 1].Node).Take(1).ToList();
            int chosen = SectionNumberOf(root, node);
            return chosen == 0 ? none : phrases.Where(p => p.Section == chosen).Select(p => p.Node).ToList();
        }

        /// <summary>The section a phrase standing on its voice's own node was made from: the one
        /// its record names, or, where it has none (a piece whose Cantus kept its own phrases),
        /// the one its middle falls in.</summary>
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

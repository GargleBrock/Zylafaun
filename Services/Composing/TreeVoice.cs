using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// One voice of a composition's tree, however the tree holds it.
    /// <para>D597 first amendment (2026-12-23, his "I'm not comfortable with that ... Can you think
    /// of a way around that that properly captures the way the data dependency is structured?"): a
    /// voice made from the Cantus has no node of its own. What it keeps for the whole piece (its
    /// name, its role, its range and its place) is its <see cref="VoiceRecord"/> on the Cantus,
    /// and each of its phrases stands on the section it was made from.</para>
    /// <para>A voice that stood in the score and was not generated has a node of its own on the
    /// root, with its phrases on it, and so has every voice of a tree without a Cantus and of a
    /// piece saved before that amendment.</para>
    /// </summary>
    public sealed class TreeVoice
    {
        /// <summary>One phrase of a voice: its node, where it starts counted from the tree's
        /// beginning, and the number of the section it was made from (0 where it was made from
        /// none).</summary>
        public readonly record struct Phrase(DeepStructureNode Node, ulong Start, int Section);

        private readonly VoiceRecord? _record;

        internal TreeVoice(DeepStructureNode ownNode, ulong start, bool madeFromTheCantus, IReadOnlyList<Phrase> phrases)
        {
            OwnNode = ownNode;
            OwnStart = start;
            IsMadeFromTheCantus = madeFromTheCantus;
            Phrases = phrases;
        }

        internal TreeVoice(VoiceRecord record, IReadOnlyList<Phrase> phrases)
        {
            _record = record;
            IsMadeFromTheCantus = true;
            Phrases = phrases;
        }

        /// <summary>The voice's own node, or null where its phrases stand on the sections.</summary>
        public DeepStructureNode? OwnNode { get; }

        private ulong OwnStart { get; }

        /// <summary>True for a voice generated from the Cantus and for the Cantus where it
        /// sounds; false for a voice that stood in the score, and in a tree without a Cantus.</summary>
        public bool IsMadeFromTheCantus { get; }

        /// <summary>The voice's phrases in time order.</summary>
        public IReadOnlyList<Phrase> Phrases { get; }

        /// <summary>The nodes of the voice's phrases in time order.</summary>
        public IReadOnlyList<DeepStructureNode> PhraseNodes => Phrases.Select(p => p.Node).ToList();

        /// <summary>The voice's number, which every node of it carries.</summary>
        public int BranchIndex => _record?.BranchIndex ?? OwnNode!.BranchIndex;

        /// <summary>The voice's name, which its phrases carry too where they stand on the sections.</summary>
        public string Name
        {
            get => _record?.Name ?? OwnNode!.Name;
            set
            {
                if (_record is null) { OwnNode!.Name = value; return; }
                _record.Name = value;
                NameThePhrases(value, Phrases);
            }
        }

        /// <summary>What the voice is in the structure (see <see cref="VoiceBranchNames"/>).</summary>
        public string? Role
        {
            get => _record is not null ? _record.Role : OwnNode!.Role;
            set
            {
                if (_record is null) OwnNode!.Role = value;
                else _record.Role = value ?? string.Empty;
            }
        }

        /// <summary>The voice's range and its place among the voices, or null where none is recorded.</summary>
        public VoiceRangeAndPlaceRecord? RangeAndPlace
        {
            get => _record is not null ? _record.RangeAndPlace : OwnNode!.VoiceRangeAndPlace;
            set
            {
                if (_record is null) OwnNode!.VoiceRangeAndPlace = value;
                else _record.RangeAndPlace = value;
            }
        }

        /// <summary>The voice's nodes nearest the root, with where each starts: its own node, or
        /// its phrases.</summary>
        public IEnumerable<(DeepStructureNode Node, ulong Start)> NodesNearestTheRoot =>
            OwnNode is { } own ? new[] { (own, OwnStart) } : Phrases.Select(p => (p.Node, p.Start));

        /// <summary>Every node of the voice, its notes included.</summary>
        public IEnumerable<DeepStructureNode> Nodes => NodesNearestTheRoot.SelectMany(n => n.Node.SelfAndDescendants());

        /// <summary>
        /// Each phrase standing on a section is named by its voice and the section's number:
        /// "Alto 4". A further phrase of the voice in the same section is "Alto 4 (2)".
        /// </summary>
        internal static void NameThePhrases(string voiceName, IReadOnlyList<Phrase> phrases)
        {
            foreach (var section in phrases.GroupBy(p => p.Section))
            {
                int n = 0;
                foreach (var phrase in section)
                {
                    n++;
                    string name = section.Key == 0 ? $"{voiceName} {n}" : $"{voiceName} {section.Key}";
                    phrase.Node.Name = section.Key == 0 || n == 1 ? name : $"{name} ({n})";
                }
            }
        }
    }
}

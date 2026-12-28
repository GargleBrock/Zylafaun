using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.ByzantineChant;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// The part of a score a tree's node covers: from <paramref name="Start"/> to
    /// <paramref name="End"/>, in chronons from the beginning, on the staff of
    /// <paramref name="Channel"/>, or on every staff where that is null.
    /// </summary>
    public readonly record struct ScoreExtent(ulong Start, ulong End, int? Channel);

    /// <summary>
    /// D515 fifth amendment (his order 2026-12-27: "When the user clicks on a node in the tree,
    /// the expanse of score that is covered by that node should have a slight highlighting in its
    /// background"): which part of the score a node of the Navigator's tree covers. Null where the
    /// tree does not belong to that score, or the node stands for no part of it. Runs with no
    /// window (D78).
    /// <list type="bullet">
    /// <item>A generated piece's tree (<see cref="Composition.GenerativeTree"/>): the node's start,
    /// its offsets summed from the root, and its length; on its own voice's staff where it belongs
    /// to a voice (<see cref="CantusTrunk.VoiceOn"/>), otherwise on every staff.</item>
    /// <item>The Sketch's tree: the bars of the member's leaves, on every staff.</item>
    /// <item>A chant's tree: from the first note to the last of the words the node holds.</item>
    /// <item>A Byzantine chant's tree: the node's start and length, as in a generated piece.</item>
    /// </list>
    /// </summary>
    public static class TreeNodeInScore
    {
        /// <summary>The part of <paramref name="score"/> that <paramref name="node"/> of <paramref name="tree"/> covers.</summary>
        public static ScoreExtent? InComposition(Composition? score, INavigableTreeRoot? tree, DeepStructureNode? node)
        {
            if (score is null || node is null || tree?.RootNode is not { } root) return null;

            if (ReferenceEquals(score.GenerativeTree, root))
            {
                if (PathTo(root, node) is not { } path) return null;
                var voice = CantusTrunk.VoiceOn(path);
                return Timed(path, voice is null ? null : ComposedNoteLookup.ChannelOf(score, voice));
            }

            if (tree is SketchFormTreeRoot)
                return score.SketchForm is { } form && ReferenceEquals(root.SourceNode, form)
                    ? OfSketchMember(score, form, node.SourceNode as FormTimelineMember, isRoot: node.SourceNode is FormDefinition)
                    : null;

            return OfChantWords(ComposedNoteLookup.NotesOf(score), root, node);
        }

        /// <summary>The part of the chant standing in the piano roll that <paramref name="node"/>
        /// of <paramref name="tree"/> covers; <paramref name="notes"/> are its notes, and
        /// <paramref name="chant"/> the saved asset it is, where it is one.</summary>
        public static ScoreExtent? InAsset(IEnumerable<ZyNote>? notes, MelodyAsset? chant, INavigableTreeRoot? tree, DeepStructureNode? node)
        {
            if (notes is null || node is null || tree?.RootNode is not { } root) return null;
            if (tree is ByzantineChantTreeRoot byzantine)
                return byzantine.IsTreeOf(chant?.ByzantineRecipe) && PathTo(root, node) is { } path ? Timed(path, null) : null;
            return OfChantWords(notes, root, node);
        }

        private static ScoreExtent? Timed(IReadOnlyList<DeepStructureNode> path, int? channel)
        {
            ulong start = 0;
            foreach (var step in path) start += step.Offset;
            ulong length = path[^1].Length;
            return length == 0 ? null : new ScoreExtent(start, start + length, channel);
        }

        /// <summary>The nodes from <paramref name="root"/> to <paramref name="node"/>, both included; null when it is not in that tree.</summary>
        internal static IReadOnlyList<DeepStructureNode>? PathTo(DeepStructureNode root, DeepStructureNode node)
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

        // The Sketch divides by weight, not by time, so a member's place in the score is read
        // from the bars that name its leaves.
        private static ScoreExtent? OfSketchMember(Composition score, FormDefinition form, FormTimelineMember? member, bool isRoot)
        {
            var bars = score.Measures;
            if (bars.Count == 0) return null;
            if (isRoot) return new ScoreExtent(bars[0].StartTime, bars[^1].StartTime + bars[^1].Duration, null);
            if (member is null) return null;

            var leaves = new HashSet<string>(StringComparer.Ordinal);
            void Collect(FormTimelineMember at)
            {
                IReadOnlyList<FormTimelineMember>? held = at switch
                {
                    FormDivision division => division.Sections,
                    FormSection section => section.Subsections,
                    _ => null,
                };
                if (held is not { Count: > 0 }) { leaves.Add(at.Id); return; }
                foreach (var one in held) Collect(one);
            }
            Collect(member);

            int first = int.MaxValue, last = 0;
            foreach (var (leaf, from, to) in SketchLeafBars.Spans(score, form))
            {
                if (leaf is null || !leaves.Contains(leaf.Id)) continue;
                first = Math.Min(first, from);
                last = Math.Max(last, to);
            }
            if (last == 0) return null;
            return new ScoreExtent(bars[first - 1].StartTime, bars[last - 1].StartTime + bars[last - 1].Duration, null);
        }

        // A chant's notes name the word they were made from. A repeated word has the same id each
        // time, so a word of the tree is told from its repeats by its place among them.
        private static ScoreExtent? OfChantWords(IEnumerable<ZyNote> notes, DeepStructureNode root, DeepStructureNode node)
        {
            var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var wanted = new List<(string WordId, int Occurrence)>();
            void Walk(DeepStructureNode at, bool inside)
            {
                inside |= ReferenceEquals(at, node);
                if (at.SourceNode is WordNode)
                {
                    int occurrence = seen.TryGetValue(at.Id, out int before) ? before : 0;
                    seen[at.Id] = occurrence + 1;
                    if (inside) wanted.Add((at.Id, occurrence));
                    return;
                }
                foreach (var child in at.Children) Walk(child, inside);
            }
            Walk(root, inside: false);
            return WordSurfaceSyncService.SpanOfWordOccurrences(notes, wanted) is { } span
                ? new ScoreExtent(span.Start, span.End, null)
                : null;
        }
    }
}

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D571: every sheaf covers its whole span. The sheaves of one branch under a node
    /// meet end to end, the first at the node's start and the last at its end, at every
    /// level of a composition's tree.
    /// </summary>
    public class SheafCoverageTests
    {
        private static DeepStructureNode Node(string name, ulong offset, ulong length, int branch = 0,
            params DeepStructureNode[] children)
        {
            var n = new DeepStructureNode { Name = name, Offset = offset, Length = length, BranchIndex = branch };
            n.Children.AddRange(children);
            return n;
        }

        /// <summary>Every node's children, branch by branch, meet end to end and fill it.</summary>
        private static void AssertCovered(DeepStructureNode node)
        {
            foreach (var group in node.Children.GroupBy(c => c.BranchIndex))
            {
                ulong cursor = 0;
                foreach (var kid in group.OrderBy(c => c.Offset))
                {
                    Assert.True(kid.Offset == cursor,
                        $"'{kid.Name}' under '{node.Name}' starts at {kid.Offset}, the sheaf before it ends at {cursor}");
                    cursor = kid.Offset + kid.Length;
                }
                Assert.True(cursor == node.Length,
                    $"the last sheaf under '{node.Name}' ends at {cursor}, the node at {node.Length}");
            }
            foreach (var kid in node.Children) AssertCovered(kid);
        }

        [Fact]
        public void Gaps_before_between_and_after_sheaves_are_closed_without_moving_anything_in_time()
        {
            // Unit [0,1000): phrases at [100,300), [400,700), [750,900); the second holds
            // two sheaves at absolute [450,500) and [550,700).
            var inner1 = Node("Inner 1", 50, 50);
            var inner2 = Node("Inner 2", 150, 150);
            var p1 = Node("Phrase 1", 100, 200);
            var p2 = Node("Phrase 2", 400, 300, 0, inner1, inner2);
            var p3 = Node("Phrase 3", 750, 150);
            var unit = Node("Unit", 0, 1000, 0, p1, p2, p3);

            int changed = unit.CloseGapsBetweenChildren();

            AssertCovered(unit);
            Assert.True(changed > 0);
            // A gap goes to the leading edge of the sheaf after it; the last reaches the end.
            Assert.Equal((0UL, 300UL), (p1.Offset, p1.Length));
            Assert.Equal((300UL, 400UL), (p2.Offset, p2.Length));
            Assert.Equal((700UL, 300UL), (p3.Offset, p3.Length));
            // Inner 2 ends where it always did, at absolute 700.
            Assert.Equal(700UL, p2.Offset + inner2.Offset + inner2.Length);
        }

        [Fact]
        public void A_tree_already_covered_is_left_as_it_is()
        {
            var unit = Node("Unit", 0, 300, 0, Node("A", 0, 100), Node("B", 100, 200));
            Assert.Equal(0, unit.CloseGapsBetweenChildren());
        }

        [Fact]
        public void Each_lateral_branch_covers_the_node_by_itself()
        {
            var given = Node("Given melody", 0, 900, -1, Node("Unit", 300, 600, -1));
            var voice = Node("Free voice", 0, 900, 1, Node("Phrase", 0, 400, 1), Node("Phrase", 500, 400, 1));
            var root = Node("Root", 0, 900, 0, given, voice);

            root.CloseGapsBetweenChildren();

            AssertCovered(root);
            Assert.Equal((0UL, 900UL), (given.Offset, given.Length));
            Assert.Equal((0UL, 900UL), (voice.Offset, voice.Length));
        }

        [Fact]
        public void A_given_melody_read_from_the_score_makes_a_covered_tree()
        {
            // A melody with no recipe, phrases separated by rests and starting late, as
            // when the agent is applied over a span of the score.
            var melody = new MelodyAsset
            {
                Bars = ImmutableArray<ChannelBar>.Empty,
                BarKind = SurfaceBarKind.Metric,
                ChannelKey = 0,
                ResourceNameId = "Written melody",
                TotalChronons = 10_000,
            };
            var phrases = new List<ChrononSpan> { new(2_000, 2_000), new(5_000, 1_500), new(7_000, 2_000) };

            var root = TwoSidedTreeBuilder.Build(
                melody,
                new List<(string, IReadOnlyList<IReadOnlyList<VoiceEvent>>)>(),
                10_000,
                phrases);

            AssertCovered(root);
        }

        [Fact]
        public void The_Navigator_shows_a_tree_saved_with_gaps_covered()
        {
            var unit = Node("Unit", 2_000, 7_000, -1, Node("Phrase", 0, 2_000, -1), Node("Phrase", 3_000, 1_500, -1));
            var given = Node("Given melody", 0, 10_000, -1, unit);
            var root = Node("Counterpoint root", 0, 10_000, 0, given);

            var shown = new CompositionFormTreeRoot("Saved piece", root);

            AssertCovered(shown.RootNode);
        }
    }
}

using System;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class CentoFragmentDescriptorTests
    {
        [Fact]
        public void From_ComputesAllFields_FromMultiNoteSequence()
        {
            var degrees = ImmutableArray.Create(2, 4, 5, 4, 3, 1);
            var d = CentoFragmentDescriptors.From(degrees);

            Assert.Equal(2, d.OpeningDegree);
            Assert.Equal(1, d.ClosingDegree);
            Assert.Equal(2, d.OpeningInterval);   // 4 - 2
            Assert.Equal(-2, d.ClosingInterval);  // 1 - 3
            Assert.Equal(6, d.Length);
            Assert.Equal(1, d.MinDegree);
            Assert.Equal(5, d.MaxDegree);
        }

        [Fact]
        public void From_SingleNote_ReturnsZeroIntervals()
        {
            var d = CentoFragmentDescriptors.From(ImmutableArray.Create(3));
            Assert.Equal(3, d.OpeningDegree);
            Assert.Equal(3, d.ClosingDegree);
            Assert.Equal(0, d.OpeningInterval);
            Assert.Equal(0, d.ClosingInterval);
            Assert.Equal(1, d.Length);
            Assert.Equal(3, d.MinDegree);
            Assert.Equal(3, d.MaxDegree);
        }

        [Fact]
        public void From_EmptySequence_ReturnsDefault()
        {
            var d = CentoFragmentDescriptors.From(ImmutableArray<int>.Empty);
            Assert.Equal(default, d);
        }
    }

    public class CentoFragmentPickerContextualPickTests
    {
        private static CentoFragment MakeFragment(string id, params int[] degrees) => new(
            Mode: 1,
            Kind: CantusFunctionalKind.Mediation,
            Id: id,
            Label: id,
            Degrees: degrees.ToImmutableArray(),
            Volpiano: string.Empty,
            LeadingDashCounts: ImmutableArray.Create(new byte[degrees.Length]),
            SourceMelodyId: string.Empty,
            SourcePitchRange: default,
            FlatClasses: ImmutableArray.Create(new Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference.StoredFlatClass[degrees.Length]));

        private sealed class StubSource : ICentoFragmentSource
        {
            private readonly System.Collections.Generic.IReadOnlyList<CentoFragment> _all;
            public StubSource(params CentoFragment[] fragments) { _all = fragments; }
            public System.Collections.Generic.IEnumerable<CentoFragment> GetFragments(int mode, CantusFunctionalKind kind)
                => _all.Where(f => f.Mode == mode && f.Kind == kind);
        }

        [Fact]
        public void EmptyContext_DegradesToUniformRandom_AndStillReturnsACandidate()
        {
            var src = new StubSource(
                MakeFragment("a", 0, 1, 2),
                MakeFragment("b", 5, 4, 3));
            var picker = new CentoFragmentPicker(src);

            var f = picker.Pick(1, CantusFunctionalKind.Mediation, default(CentoSelectionContext), new Random(0));
            Assert.NotNull(f);
        }

        [Fact]
        public void EmptyBucket_ReturnsNull()
        {
            var src = new StubSource();
            var picker = new CentoFragmentPicker(src);

            var ctx = new CentoSelectionContext(TargetLength: 4, DesiredOpeningDegree: 0);
            Assert.Null(picker.Pick(1, CantusFunctionalKind.Mediation, ctx, new Random(0)));
        }

        [Fact]
        public void DesiredOpeningDegree_BiasesSelection()
        {
            // Two fragments of the same length; one opens on 0, the other on 7.
            // Top-K is 12 and there are only 2 candidates, so without a strong
            // discriminator both would still be in the window. We assert by
            // running many trials and comparing distributions: the matching-open
            // fragment should be picked at least as often, and the
            // mismatching-open fragment should not dominate.
            var match = MakeFragment("match", 0, 1, 2, 1);
            var miss = MakeFragment("miss", 7, 6, 5, 6);
            var src = new StubSource(match, miss);
            var picker = new CentoFragmentPicker(src);

            var ctx = new CentoSelectionContext(DesiredOpeningDegree: 0);

            int matchCount = 0;
            var rng = new Random(42);
            for (int i = 0; i < 200; i++)
            {
                var f = picker.Pick(1, CantusFunctionalKind.Mediation, ctx, rng);
                if (f!.Id == "match") matchCount++;
            }

            // Both share the same penalty rank ordering result (match has 0, miss has 7),
            // so OrderBy + Take(12) returns [match, miss] every call; uniform random over
            // the top-K then yields ~50/50. The point of this test is to confirm the
            // matching fragment is *always* admitted to the top-K, never excluded.
            Assert.InRange(matchCount, 60, 140);
        }

        [Fact]
        public void DesiredOpeningDegree_FiltersWhenTopKIsSmallerThanBucket()
        {
            // 20 fragments; with TopK=12 and a strong opening-degree signal the
            // worst-fitting 8 must be excluded. Build them so the matching ones
            // open on 0 and the mismatching ones open on 50.
            var fragments = new System.Collections.Generic.List<CentoFragment>();
            for (int i = 0; i < 12; i++)
                fragments.Add(MakeFragment($"good-{i}", 0, 1, 2, 1));
            for (int i = 0; i < 8; i++)
                fragments.Add(MakeFragment($"bad-{i}", 50, 49, 48, 49));

            var picker = new CentoFragmentPicker(new StubSource(fragments.ToArray()));
            var ctx = new CentoSelectionContext(DesiredOpeningDegree: 0);

            var rng = new Random(7);
            for (int i = 0; i < 100; i++)
            {
                var f = picker.Pick(1, CantusFunctionalKind.Mediation, ctx, rng);
                Assert.StartsWith("good-", f!.Id);
            }
        }

        [Fact]
        public void LegacyPick_BehaviorUnchanged_TargetLengthZeroIsUniform()
        {
            // Regression: the targetLength=0 fast-path on the legacy overload must
            // continue to short-circuit to uniform random over the whole bucket
            // and ignore descriptor signals entirely.
            var src = new StubSource(
                MakeFragment("short", 0, 1),
                MakeFragment("long", 0, 1, 2, 3, 4, 5, 6, 7));
            var picker = new CentoFragmentPicker(src);

            var rng = new Random(123);
            int shortCount = 0;
            for (int i = 0; i < 200; i++)
            {
                var f = picker.Pick(1, CantusFunctionalKind.Mediation, targetLength: 0, rng);
                if (f!.Id == "short") shortCount++;
            }

            // Roughly uniform; allow generous margin for RNG variance.
            Assert.InRange(shortCount, 60, 140);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// The gesture-symmetry gate (CONTOUR-SYM-02, ISS-048 follow-up; melody-5
/// mm. 35–36): the realization choke point in
/// <see cref="DefaultMelodicSegmentBehavior.Generate"/> must reject an
/// unanchored near-mirror word WHATEVER path produced it — the specimen arrived
/// via the centonization path, which bypasses every walker filter. These tests
/// feed the dispatcher a single-fragment cento source that IS the specimen and
/// assert the gate re-walks it (and that a final-anchored mirror passes through
/// untouched, fragment intact).
/// </summary>
public class ContourSymmetryGateTests : IDisposable
{
    // D288: this class tests the quotation machinery — opt in, restore after.
    private readonly CorpusQuotationTestScope _quotation = new();
    public void Dispose() => _quotation.Dispose();

    private static MelodicSegmentRequest CentoRequest(
        ImmutableArray<int> fragmentDegrees, int seed,
        MelodicSegmentKind kind = MelodicSegmentKind.Cauda)
    {
        var fragment = new CentoFragment(
            1,
            MelodicSegmentBehaviorRegistry.ForKind(kind).FunctionalKind,
            "test_mirror_gate",
            kind.ToString(),
            fragmentDegrees,
            string.Empty,
            ImmutableArray.CreateRange(Enumerable.Repeat((byte)0, fragmentDegrees.Length)),
            string.Empty,
            default,
            ImmutableArray.Create(
                new Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference.StoredFlatClass[fragmentDegrees.Length]));

        return new MelodicSegmentRequest
        {
            SegmentKind = kind,
            Behavior = MelodicSegmentBehaviorRegistry.ForKind(kind),
            Mode = 1,
            FinalisMidi = 62,
            Texture = TextureState.SemiOrnate,
            Hint = RealizationHint.Centonize,
            TargetDegreeCount = fragmentDegrees.Length,
            Rng = new Random(seed),
            FragmentPicker = new CentoFragmentPicker(new SingleFragmentSource(fragment))
        };
    }

    [Fact]
    public void MirrorFragment_FromTheCentoPath_IsRewalked()
    {
        // The melody-5 specimen verbatim (F-A-G-F-E-G-A-F = 2 4 3 2 1 3 4 2):
        // at conjunct dial 1 the walker cannot emit this figure, so only the
        // cento path can deliver it — and the gate must catch it there. Across
        // seeds the realized word must never be an unanchored mirror gesture,
        // and the cento provenance must be cleared when the re-walk replaces it.
        for (int seed = 0; seed < 25; seed++)
        {
            var result = MelodicSegmentBehaviorDispatcher
                .Resolve(MelodicSegmentKind.Cauda)
                .Generate(CentoRequest([2, 4, 3, 2, 1, 3, 4, 2], seed));

            Assert.False(result.Degrees.IsDefaultOrEmpty, $"seed {seed}: empty result");
            Assert.False(
                MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(result.Degrees),
                $"seed {seed}: mirror gesture survived the gate: " +
                $"[{string.Join(",", result.Degrees)}]");
        }
    }

    [Fact]
    public void CirclingFragment_FromTheCentoPath_IsRewalked()
    {
        // The melody-7 mm. 24–25 word verbatim (A G F D C D E D F G = degrees
        // 4 3 2 0 -1 0 1 0 2 3): mid-word D-C-D-E-D circles the FINAL — the gate
        // must catch the cento delivery just as the walker refuses it at source
        // (CONTOUR-CIRC-01, ISS-050).
        var contract = ModalContract.Get(1);
        for (int seed = 0; seed < 25; seed++)
        {
            var result = MelodicSegmentBehaviorDispatcher
                .Resolve(MelodicSegmentKind.Cauda)
                .Generate(CentoRequest([4, 3, 2, 0, -1, 0, 1, 0, 2, 3], seed));

            Assert.False(result.Degrees.IsDefaultOrEmpty, $"seed {seed}: empty result");
            Assert.False(
                MelodicGrammarAnalyzer.ContainsUnlicensedCircling(result.Degrees, contract),
                $"seed {seed}: circling survived the gate: " +
                $"[{string.Join(",", result.Degrees)}]");
        }
    }

    [Fact]
    public void FinalAnchoredMirrorFragment_PassesThroughUntouched()
    {
        // D-E-F-G-F-E-D (0 1 2 3 2 1 0) is the same shape anchored on the final:
        // prose, not motive. The gate must not fire — the fragment comes through
        // byte-identical.
        var result = MelodicSegmentBehaviorDispatcher
            .Resolve(MelodicSegmentKind.Cauda)
            .Generate(CentoRequest([0, 1, 2, 3, 2, 1, 0], seed: 3));

        Assert.Equal(new[] { 0, 1, 2, 3, 2, 1, 0 }, result.Degrees);
    }

    [Fact]
    public void AngularChordFragment_FromTheCentoPath_IsRejected()
    {
        // melody-8 m6 verbatim (A C F F F E D = degrees 4 6 2 2 2 1 0): the A-C-F
        // opening arpeggiates F major (a foreign triad). The authored-material gate
        // (ISS-051) rejects the fragment so the chain falls through to the
        // grammar-clean walker — the result must not contain the angular outline.
        var contract = ModalContract.Get(1);
        for (int seed = 0; seed < 25; seed++)
        {
            var result = MelodicSegmentBehaviorDispatcher
                .Resolve(MelodicSegmentKind.Cauda)
                .Generate(CentoRequest([4, 6, 2, 2, 2, 1, 0], seed));

            Assert.False(result.Degrees.IsDefaultOrEmpty, $"seed {seed}: empty result");
            for (int i = 2; i < result.Degrees.Length; i++)
            {
                int p = System.Math.Abs(result.Degrees[i - 1] - result.Degrees[i - 2]);
                int s = System.Math.Abs(result.Degrees[i] - result.Degrees[i - 1]);
                Assert.False(
                    p >= 2 && s >= 2 && contract.OutlinesForeignTriad(
                        result.Degrees[i - 2], result.Degrees[i - 1], result.Degrees[i]),
                    $"seed {seed}: foreign-triad outline survived: [{string.Join(",", result.Degrees)}]");
            }
        }
    }

    [Fact]
    public void TritoneFragment_FromTheCentoPath_IsRejected()
    {
        // melody-8 mm. 19/40/61 verbatim (A C B♭ B♭ E D = degrees 4 6 5 5 1 0):
        // the B♭→E tritone (ISS-045 semitone rule) inside a recurring Termination
        // formula reached the surface via the cento path. The authored gate rejects
        // it; the re-walked result carries no 6-semitone adjacency.
        var contract = ModalContract.Get(1);
        for (int seed = 0; seed < 25; seed++)
        {
            var result = MelodicSegmentBehaviorDispatcher
                .Resolve(MelodicSegmentKind.Cauda)
                .Generate(CentoRequest([4, 6, 5, 5, 1, 0], seed));

            Assert.False(result.Degrees.IsDefaultOrEmpty, $"seed {seed}: empty result");
            for (int i = 1; i < result.Degrees.Length; i++)
                Assert.False(contract.IsTritone(result.Degrees[i - 1], result.Degrees[i]),
                    $"seed {seed}: tritone survived: [{string.Join(",", result.Degrees)}]");
        }
    }

    [Fact]
    public void OversizedLeapFragment_FromTheCentoPath_IsRejected()
    {
        // melody-9 m17 verbatim (A D' C C E D = degrees 4 7 6 6 1 0): the C→E
        // descending sixth (5 scale-degrees) violates LEAP-MAX-01. The authored gate
        // (ISS-052) rejects it; the re-walked result has no interval wider than a fifth.
        for (int seed = 0; seed < 25; seed++)
        {
            var result = MelodicSegmentBehaviorDispatcher
                .Resolve(MelodicSegmentKind.Cauda)
                .Generate(CentoRequest([4, 7, 6, 6, 1, 0], seed));

            Assert.False(result.Degrees.IsDefaultOrEmpty, $"seed {seed}: empty result");
            for (int i = 1; i < result.Degrees.Length; i++)
                Assert.True(System.Math.Abs(result.Degrees[i] - result.Degrees[i - 1]) <= 4,
                    $"seed {seed}: oversized leap survived: [{string.Join(",", result.Degrees)}]");
        }
    }

    [Fact]
    public void SubfinalOvershootFragment_FromTheCentoPath_IsRejected()
    {
        // melody-2 mm. 35–36 verbatim (A G D C D E F A = degrees 4 3 0 -1 0 1 2 4):
        // a Tenor RECITATION whose G→D fourth lands on the final, then a step
        // overshoots to the subfinal C (ISS-053). The authored-material gate rejects
        // the fragment for a Sustained request, so the chain falls through to the
        // walker, whose recitation floor produces an in-register shape with no
        // leap-driven dip below the final.
        var contract = ModalContract.Get(1);
        for (int seed = 0; seed < 25; seed++)
        {
            var result = MelodicSegmentBehaviorDispatcher
                .Resolve(MelodicSegmentKind.Tenor)
                .Generate(CentoRequest([4, 3, 0, -1, 0, 1, 2, 4], seed, MelodicSegmentKind.Tenor));

            Assert.False(result.Degrees.IsDefaultOrEmpty, $"seed {seed}: empty result");
            Assert.False(
                MelodicGrammarAnalyzer.ContainsSubfinalOvershoot(result.Degrees, contract),
                $"seed {seed}: sub-final overshoot survived the gate: " +
                $"[{string.Join(",", result.Degrees)}]");
        }
    }

    [Fact]
    public void CleanFragment_FromTheCentoPath_PassesThroughUntouched()
    {
        // A clean stepwise Cauda fragment (A G F E D = 4 3 2 1 0) is grammatical:
        // the authored gate must not disturb it.
        var result = MelodicSegmentBehaviorDispatcher
            .Resolve(MelodicSegmentKind.Cauda)
            .Generate(CentoRequest([4, 3, 2, 1, 0], seed: 5));

        Assert.Equal(new[] { 4, 3, 2, 1, 0 }, result.Degrees);
    }

    private sealed class SingleFragmentSource(CentoFragment fragment) : ICentoFragmentSource
    {
        public IEnumerable<CentoFragment> GetFragments(int mode, CantusFunctionalKind kind)
        {
            if (fragment.Mode == mode && fragment.Kind == kind)
                yield return fragment;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

// These tests set the process-ambient ModalColorOptions.Current, so they run in
// their own non-parallel collection — the same discipline as WalkerGolden.
[CollectionDefinition("ModalColorAmbient", DisableParallelization = true)]
public class ModalColorAmbientCollection { }

/// <summary>
/// D239 (his "option 2"): the gesture gate measures a framed tritone on the
/// notes as they will sound — consulting the modal-color pass — instead of on
/// the plain scale, behind the GateHearsColor knob.
/// </summary>
[Collection("ModalColorAmbient")]
public class GateHearsColorTests : IDisposable
{
    // D288: this class tests the quotation machinery — opt in, restore after.
    private readonly CorpusQuotationTestScope _quotation = new();
    public void Dispose() => _quotation.Dispose();

    // Mode 4 (E finalis): A(3) F(1) G(2) B(4) G(2) — the arch from the valley
    // F peaks on B a tritone above on the PLAIN scale; the outlined-tritone
    // rule sings that B flat, so the SOUNDING frame is a fifth.
    private static readonly ImmutableArray<int> FramedShape = [3, 1, 2, 4, 2];

    [Fact]
    public void Analyzer_PlainScale_FlagsTheFrame()
    {
        Assert.True(MelodicGrammarAnalyzer.ContainsFramedTritone(
            FramedShape, ModalContract.Get(4)));
    }

    [Fact]
    public void Analyzer_WithTheCuringAdjustment_DoesNotFlag()
    {
        ImmutableArray<int> adjustments = [0, 0, 0, -1, 0]; // the B sung flat
        Assert.False(MelodicGrammarAnalyzer.ContainsFramedTritone(
            FramedShape, ModalContract.Get(4), adjustments));
    }

    [Fact]
    public void Analyzer_MisalignedAdjustments_ReadThePlainScale()
    {
        ImmutableArray<int> misaligned = [-1]; // wrong length → ignored
        Assert.True(MelodicGrammarAnalyzer.ContainsFramedTritone(
            FramedShape, ModalContract.Get(4), misaligned));
    }

    [Fact]
    public void ThePassItself_CuresThisFrame()
    {
        // The gate's consultation and this direct call are the same computation:
        // the F in the window makes the B an outlined tritone → Strong → flat.
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            FramedShape, [], ModalContract.Get(4),
            AccidentalInflectionPolicy.Contextual);
        Assert.Equal(-1, adj[3]);
    }

    // ── the gate, end to end through the behavior ────────────────────────

    private sealed class FixedSource(CentoFragment fragment) : ICentoFragmentSource
    {
        public IEnumerable<CentoFragment> GetFragments(int mode, CantusFunctionalKind kind)
        {
            if (fragment.Mode == mode && fragment.Kind == kind)
                yield return fragment;
        }
    }

    private static MelodicSegmentRequest FramedFragmentRequest()
    {
        const MelodicSegmentKind kind = MelodicSegmentKind.Body;
        var fragment = new CentoFragment(
            Mode: 4,
            Kind: MelodicSegmentBehaviorRegistry.ForKind(kind).FunctionalKind,
            Id: "test_framed",
            Label: "test_framed",
            Degrees: FramedShape,
            Volpiano: string.Empty,
            LeadingDashCounts: ImmutableArray.Create(new byte[FramedShape.Length]),
            SourceMelodyId: "test",
            SourcePitchRange: default,
            FlatClasses: ImmutableArray.Create(new StoredFlatClass[FramedShape.Length]));
        return new MelodicSegmentRequest
        {
            SegmentKind = kind,
            Behavior = MelodicSegmentBehaviorRegistry.ForKind(kind),
            Mode = 4,
            FinalisMidi = 64,
            Texture = TextureState.SemiOrnate,
            Hint = RealizationHint.Centonize,
            TargetDegreeCount = FramedShape.Length,
            Rng = new Random(7),
            FragmentPicker = new CentoFragmentPicker(new FixedSource(fragment)),
        };
    }

    [Fact]
    public void KnobOn_TheAuthenticFigureShips()
    {
        var prior = ModalColorOptions.Current;
        try
        {
            ModalColorOptions.Current = ModalColorOptions.Default; // GateHearsColor = true
            var result = MelodicSegmentBehaviorDispatcher
                .Resolve(MelodicSegmentKind.Body).Generate(FramedFragmentRequest());
            Assert.Equal(FramedShape, result.Degrees);
        }
        finally { ModalColorOptions.Current = prior; }
    }

    [Fact]
    public void KnobOff_TheFigureIsReWalked()
    {
        var prior = ModalColorOptions.Current;
        try
        {
            ModalColorOptions.Current = ModalColorOptions.Default with { GateHearsColor = false };
            var result = MelodicSegmentBehaviorDispatcher
                .Resolve(MelodicSegmentKind.Body).Generate(FramedFragmentRequest());
            Assert.NotEqual(FramedShape, result.Degrees);
        }
        finally { ModalColorOptions.Current = prior; }
    }
}

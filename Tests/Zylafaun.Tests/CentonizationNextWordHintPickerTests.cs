using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Stage 6c (forward-lookahead): coverage that when
/// <see cref="ChantWordProjector.NextWordOpeningHint"/> is the only contextual
/// signal (no previous tail, no end anchor), the centonization path routes
/// through the descriptor-aware <see cref="CentoFragmentPicker"/> overload and
/// selection is measurably influenced by the hint via
/// <see cref="CentoSelectionContext.DesiredClosingDegree"/>.
/// </summary>
public class CentonizationNextWordHintPickerTests : System.IDisposable
{
    // D288: this class tests the quotation machinery — opt in, restore after.
    private readonly CorpusQuotationTestScope _quotation = new();
    public void Dispose() => _quotation.Dispose();

    private sealed class TwoFragmentSource : ICentoFragmentSource
    {
        public System.Collections.Generic.IEnumerable<CentoFragment> GetFragments(int mode, CantusFunctionalKind kind)
        {
            // Two equal-length fragments differing only in their closing degree
            // (last note). With NextWordOpeningHint -> DesiredClosingDegree the
            // contextual picker should prefer the fragment whose closing is
            // closest to the hinted degree.
            yield return MakeFragment("close-0", mode, kind, 2, 1, 2, 0);
            yield return MakeFragment("close-4", mode, kind, 2, 3, 2, 4);
        }

        private static CentoFragment MakeFragment(string id, int mode, CantusFunctionalKind kind, params int[] degrees) => new(
            Mode: mode,
            Kind: kind,
            Id: id,
            Label: id,
            Degrees: degrees.ToImmutableArray(),
            Volpiano: string.Empty,
            LeadingDashCounts: ImmutableArray.Create(new byte[degrees.Length]),
            SourceMelodyId: string.Empty,
            SourcePitchRange: default,
            FlatClasses: ImmutableArray.Create(new Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference.StoredFlatClass[degrees.Length]));
    }

    [Fact]
    public void NextWordOpeningHint_DrivesContextualPickerOverload_AndSelectsCloserClosing()
    {
        // Word 1 = centonizing Tenor (Initium would also work — Tenor is fine).
        // Word 2 = Tenor, whose category-default PreferredOpeningAnchor is
        // Tenor. In mode 1, Tenor degree = 4. So word 1's
        // NextWordOpeningHint resolves to 4 and becomes its
        // DesiredClosingDegree in the picker context. Of the two seeded
        // fragments, "close-4" ends on 4 and "close-0" ends on 0; the
        // contextual picker should consistently prefer "close-4".
        Assert.Equal(MelodicAnchor.Tenor,
            MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Tenor).PreferredOpeningAnchor);
        Assert.Equal(4, ModalContract.Get(1).TenorDegree);

        var picker = new CentoFragmentPicker(new TwoFragmentSource());

        var w1 = new ChantWordProjector
        {
            SegmentKind = MelodicSegmentKind.Tenor,
            Texture = TextureState.SemiOrnate,
            Hint = RealizationHint.Centonize,
            Mode = 1,
            FinalisMidi = 62,
            TargetDegreeCount = 4,
            FragmentPicker = picker,
            Rng = new System.Random(101)
        };
        var w2 = new ChantWordProjector
        {
            SegmentKind = MelodicSegmentKind.Tenor,
            Texture = TextureState.SemiOrnate,
            Hint = RealizationHint.Stochastic,
            Mode = 1,
            FinalisMidi = 62,
            Rng = new System.Random(102)
        };

        ChantPhraseOrchestrator.ProjectPhrase(new[] { w1, w2 }, mode: 1);

        // Sanity: the hint really did flow through to word 1.
        Assert.Equal(4, w1.NextWordOpeningHint);

        // Word 1 produced one of the two seeded fragments — and the one that
        // closes on 4, matching the resolved hint.
        Assert.NotNull(w1.Output);
        var degrees = w1.Output!.Degrees;
        Assert.Equal(4, degrees[^1]);
        Assert.True(
            degrees.SequenceEqual(new[] { 2, 3, 2, 4 }),
            $"Expected fragment 'close-4' (closes on hinted degree 4); got [{string.Join(",", degrees)}]");
    }

    [Fact]
    public void NextWordOpeningHint_Null_KeepsLegacyLengthOnlyOverload()
    {
        // When the next word's anchor is None (RespondCorpus is body-default
        // None), word 1's NextWordOpeningHint stays null. With no
        // PreviousTailDegree either (word 1 is the first word of the phrase),
        // the dispatch must take the legacy length-only overload, not the
        // contextual one. We can't directly observe overload routing from
        // outside, but we can verify the precondition that drives it: the
        // hint is null.
        Assert.Equal(MelodicAnchor.None,
            MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Body).PreferredOpeningAnchor);

        var picker = new CentoFragmentPicker(new TwoFragmentSource());

        var w1 = new ChantWordProjector
        {
            SegmentKind = MelodicSegmentKind.Tenor,
            Texture = TextureState.SemiOrnate,
            Hint = RealizationHint.Centonize,
            Mode = 1,
            FinalisMidi = 62,
            TargetDegreeCount = 4,
            FragmentPicker = picker,
            Rng = new System.Random(201)
        };
        var w2 = new ChantWordProjector
        {
            SegmentKind = MelodicSegmentKind.Body,
            Texture = TextureState.SemiOrnate,
            Hint = RealizationHint.Stochastic,
            Mode = 1,
            FinalisMidi = 62,
            Rng = new System.Random(202)
        };

        ChantPhraseOrchestrator.ProjectPhrase(new[] { w1, w2 }, mode: 1);

        Assert.Null(w1.PreviousTailDegree);
        Assert.Null(w1.NextWordOpeningHint);
        Assert.NotNull(w1.Output);
    }
}

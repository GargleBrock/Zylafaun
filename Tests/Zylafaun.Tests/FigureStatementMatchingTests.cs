using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C32 Phase B: the shared statement matcher (contour at any diatonic
/// transposition + rhythm at a uniform factor of 1 or 2) and the
/// body-saturation analyzer (the §12 body definition: each phrase minus its
/// first 4 and last 2 given notes; statements never span a voice's own rest).
/// </summary>
public class FigureStatementMatchingTests
{
    private static readonly long W = checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly long H = checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE) / 2;

    private static readonly int[] Dorian = { 0, 2, 4, 5, 7, 9, 11 };

    /// <summary>A figure with contour +1,+1,-1 (D E F E shape) on minims.</summary>
    private static MelodicFigure Fig() => new(
        "test", FigureKind.Soggetto, Phrase: 0,
        DegreeContour: new[] { 1, 1, -1 },
        CanonicalDurations: new[] { H, H, H, H },
        FirstGivenIndex: 0);

    private static List<(int Pitch, long Duration)> Seq(params (int P, long D)[] t)
        => t.Select(x => (x.P, x.D)).ToList();

    [Fact]
    public void ACompleteStatement_AtTheDiatonicTransposition_Matches()
    {
        // A B C B — the same contour a fourth higher on the Dorian scale.
        var seq = Seq((69, H), (71, H), (72, H), (71, H));
        Assert.Equal(4, FigureStatementMatcher.MatchedPrefixEndingAtLast(seq, Fig(), Dorian));
    }

    [Fact]
    public void AugmentedRhythm_MatchesAtTheUniformFactorOfTwo()
    {
        var seq = Seq((62, W), (64, W), (65, W), (64, W));
        Assert.Equal(4, FigureStatementMatcher.MatchedPrefixEndingAtLast(seq, Fig(), Dorian));
    }

    [Fact]
    public void AMixedFactor_DoesNotMatch()
    {
        // Three minims then a semibreve: no single factor covers all four.
        var seq = Seq((62, H), (64, H), (65, H), (64, W));
        Assert.Equal(0, FigureStatementMatcher.MatchedPrefixEndingAtLast(seq, Fig(), Dorian));
    }

    [Fact]
    public void APartialPrefix_ReportsItsLength()
    {
        // D E on minims: the first two tones of the figure only.
        var seq = Seq((62, H), (64, H));
        Assert.Equal(2, FigureStatementMatcher.MatchedPrefixEndingAtLast(seq, Fig(), Dorian));
    }

    [Fact]
    public void AWrongContour_DoesNotMatch()
    {
        // A descending step: no suffix of it states any prefix of the
        // figure, whose contour OPENS ascending (+1).
        var seq = Seq((62, H), (60, H));
        Assert.Equal(0, FigureStatementMatcher.MatchedPrefixEndingAtLast(seq, Fig(), Dorian));
    }

    [Fact]
    public void ASuffix_MayStateAPrefix_AtItsOwnTransposition()
    {
        // D E F G: the whole fails (+1,+1,+1 vs +1,+1,−1) but the LAST THREE
        // tones (E F G) state the figure's opening three-tone shape a degree
        // higher — the matcher reports that prefix.
        var seq = Seq((62, H), (64, H), (65, H), (67, H));
        Assert.Equal(3, FigureStatementMatcher.MatchedPrefixEndingAtLast(seq, Fig(), Dorian));
    }

    [Fact]
    public void AChromaticStep_IsNotADegreeStep()
    {
        // D to E-flat is one semitone but no Dorian degree step of +1 from D
        // lands there — out-of-scale tones match nothing.
        var seq = Seq((62, H), (63, H));
        Assert.Equal(0, FigureStatementMatcher.MatchedPrefixEndingAtLast(seq, Fig(), Dorian));
    }

    // ── The analyzer ─────────────────────────────────────────────────────────

    private static ModeContext DorianMode() => new(
        Finalis: 62,
        PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11),
        AllowFicta: true);

    /// <summary>A 12-given-note single-phrase cantus of semibreves, so the
    /// body zone is given notes 5..10 (first 4 and last 2 excluded).</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) Cantus12()
    {
        var cf = new List<VoiceEvent>();
        for (int i = 0; i < 12; i++)
            cf.Add(new VoiceEvent(i * W, W, 62));
        return (cf, new List<(ulong, ulong)> { (0UL, (ulong)(12 * W)) });
    }

    [Fact]
    public void TheAnalyzer_CountsBodyTonesInsideCompletedStatements()
    {
        var (cf, phrases) = Cantus12();
        var vocab = new FigureVocabulary(new[] { Fig() }, HeadFigureIndex: 0);

        // One voice: four body tones stating the figure (starting inside the
        // body zone at 5W), then two free tones; all contiguous.
        var voice = new List<VoiceEvent>
        {
            new(5 * W, H, 62), new(5 * W + H, H, 64), new(6 * W, H, 65), new(6 * W + H, H, 64),
            new(7 * W, H, 69), new(7 * W + H, H, 67),
        };
        var report = FigureStatementAnalyzer.Measure(
            new[] { (IReadOnlyList<VoiceEvent>)voice }, vocab, cf, phrases, DorianMode());

        Assert.Equal(1, report.CompletedStatements);
        Assert.Equal(6, report.BodyTones);
        Assert.Equal(4, report.CoveredBodyTones);
    }

    [Fact]
    public void AStatement_NeverSpansTheVoicesOwnRest()
    {
        var (cf, phrases) = Cantus12();
        var vocab = new FigureVocabulary(new[] { Fig() }, HeadFigureIndex: 0);

        // The same four tones, but a rest splits them 2 + 2: no statement.
        var voice = new List<VoiceEvent>
        {
            new(5 * W, H, 62), new(5 * W + H, H, 64),
            new(6 * W + H, H, 65), new(7 * W, H, 64),
        };
        var report = FigureStatementAnalyzer.Measure(
            new[] { (IReadOnlyList<VoiceEvent>)voice }, vocab, cf, phrases, DorianMode());

        Assert.Equal(0, report.CompletedStatements);
        Assert.Equal(0, report.CoveredBodyTones);
    }

    [Fact]
    public void TonesOutsideTheBodyZone_AreNotCounted()
    {
        var (cf, phrases) = Cantus12();
        var vocab = new FigureVocabulary(new[] { Fig() }, HeadFigureIndex: 0);

        // A statement in the ENTRY zone (starting at 0): completed, but its
        // tones lie outside the body and cover nothing there.
        var voice = new List<VoiceEvent>
        {
            new(0, H, 62), new(H, H, 64), new(W, H, 65), new(W + H, H, 64),
        };
        var report = FigureStatementAnalyzer.Measure(
            new[] { (IReadOnlyList<VoiceEvent>)voice }, vocab, cf, phrases, DorianMode());

        Assert.Equal(1, report.CompletedStatements);
        Assert.Equal(0, report.BodyTones);
        Assert.Equal(0, report.CoveredBodyTones);
    }
}

using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Tests for the detect-only FUNCTIONAL-conformance analyzer (ISS-040,
/// 2026-06-10): does a realized word implement its semantics — Opening
/// establishes the reciting tone, recitation recites on it, Preparatio doesn't
/// steal the termination's cadence. Mode 1 throughout (final D = 0, tenor A = 4).
/// </summary>
public class FunctionalConformanceAnalyzerTests
{
    private static ModalContract Mode1 => ModalContract.Get(1);

    [Fact]
    public void Opening_ThatNeverEstablishesTheTenor_IsFlagged()
    {
        // The melody-1 m1 case verbatim: C→D — two notes, ends on the final,
        // the reciting tone never established.
        var findings = FunctionalConformanceAnalyzer.Analyze(
            [-1, 0], MelodicSegmentKind.Initium, Mode1);

        Assert.Contains(findings, f => f.RuleId == "FUNC-OPEN-01");
    }

    [Fact]
    public void Opening_ThatSoundsTheTenor_IsClean()
    {
        // The canonical intonation: final→tenor.
        var findings = FunctionalConformanceAnalyzer.Analyze(
            [0, 4], MelodicSegmentKind.Initium, Mode1);

        Assert.DoesNotContain(findings, f => f.RuleId == "FUNC-OPEN-01");
    }

    [Fact]
    public void Opening_ThatEndsAStepBelowTheTenor_IsClean()
    {
        // Handing off within a step of the reciting tone counts as established
        // (the recitation's first step completes it).
        var findings = FunctionalConformanceAnalyzer.Analyze(
            [-1, 0, 2, 3], MelodicSegmentKind.Initium, Mode1);

        Assert.DoesNotContain(findings, f => f.RuleId == "FUNC-OPEN-01");
    }

    [Fact]
    public void Recitation_MostlyOffTheTenor_IsFlagged()
    {
        // The melody-1 m1 Tenor word verbatim: ten notes, the tenor sounded
        // only twice (20% < the 30% floor) — travel, not recitation.
        var findings = FunctionalConformanceAnalyzer.Analyze(
            [0, 2, 1, 2, 3, 5, 4, 3, 4, 5], MelodicSegmentKind.Tenor, Mode1);

        Assert.Contains(findings, f => f.RuleId == "FUNC-TEN-01");
    }

    [Fact]
    public void Recitation_HoveringOnTheTenor_IsClean()
    {
        // Undulating recitation: 4 of 8 notes on the tenor.
        var findings = FunctionalConformanceAnalyzer.Analyze(
            [4, 5, 4, 3, 4, 5, 4, 3], MelodicSegmentKind.Tenor, Mode1);

        Assert.DoesNotContain(findings, f => f.RuleId == "FUNC-TEN-01");
    }

    [Fact]
    public void Recitation_OvershootingBelowTheFinal_IsFlaggedAsFuncFloor01()
    {
        // ISS-053 (melody-2 mm. 35–36): the Tenor recitation A-G-D-C-D-E-F-A
        // (4,3,0,-1,0,1,2,4) — the G→D fourth lands on the final, then a step
        // overshoots to the subfinal C. Out of the recitation register.
        var findings = FunctionalConformanceAnalyzer.Analyze(
            [4, 3, 0, -1, 0, 1, 2, 4], MelodicSegmentKind.Tenor, Mode1);

        Assert.Contains(findings, f =>
            f.RuleId == "FUNC-FLOOR-01" && f.Severity == GrammarSeverity.Review);
    }

    [Fact]
    public void Recitation_StepwiseDipToSubfinal_IsNotFlaggedAsFuncFloor01()
    {
        // A recitation that touches the subfinal by STEP (no leap) is the idiomatic
        // cadential inflection, not an overshoot — the leap gate keeps it clean.
        var findings = FunctionalConformanceAnalyzer.Analyze(
            [4, 3, 2, 1, 0, -1, 0, 4], MelodicSegmentKind.Tenor, Mode1);

        Assert.DoesNotContain(findings, f => f.RuleId == "FUNC-FLOOR-01");
    }

    [Fact]
    public void Preparatio_EndingOnTheFinal_IsFlagged()
    {
        // The melody-2 m20 side observation: a Preparatio cadencing on the
        // final mid-phrase steals the termination's landing.
        var findings = FunctionalConformanceAnalyzer.Analyze(
            [4, 3, 4, 0], MelodicSegmentKind.Preparatio, Mode1);

        Assert.Contains(findings, f => f.RuleId == "FUNC-PREP-01");
    }

    [Fact]
    public void Preparatio_EndingOffTheFinal_IsClean()
    {
        var findings = FunctionalConformanceAnalyzer.Analyze(
            [4, 3, 2], MelodicSegmentKind.Preparatio, Mode1);

        Assert.DoesNotContain(findings, f => f.RuleId == "FUNC-PREP-01");
    }

    [Fact]
    public void AllFindings_AreReviewSeverity_DetectOnly()
    {
        // This layer is pure visibility — nothing it reports is enforced yet.
        var flagged = FunctionalConformanceAnalyzer.Analyze(
                [-1, 0], MelodicSegmentKind.Initium, Mode1)
            .Concat(FunctionalConformanceAnalyzer.Analyze(
                [0, 1, 2, 1, 0, 1, 2, 1], MelodicSegmentKind.Tenor, Mode1))
            .Concat(FunctionalConformanceAnalyzer.Analyze(
                [4, 3, 0], MelodicSegmentKind.Preparatio, Mode1));

        Assert.NotEmpty(flagged);
        Assert.All(flagged, f => Assert.Equal(GrammarSeverity.Review, f.Severity));
    }

    [Fact]
    public void MirrorGestureWord_IsFlaggedAsContourSym02()
    {
        // The melody-5 mm. 35–36 specimen verbatim: a Cauda F-A-G-F-E-G-A-F
        // (degrees 2 4 3 2 1 3 4 2) — the gesture-scale near-mirror. The rule is
        // kind-independent (a property of the whole word), surfaced through this
        // word-scoped channel.
        var findings = FunctionalConformanceAnalyzer.Analyze(
            [2, 4, 3, 2, 1, 3, 4, 2], MelodicSegmentKind.Cauda, Mode1);

        Assert.Contains(findings, f =>
            f.RuleId == "CONTOUR-SYM-02" && f.Severity == GrammarSeverity.Review);
    }

    [Fact]
    public void FinalAnchoredArchWord_IsNotFlaggedAsContourSym02()
    {
        // D-E-F-G-F-E-D asserts the final at its endpoints: prose, not motive.
        var findings = FunctionalConformanceAnalyzer.Analyze(
            [0, 1, 2, 3, 2, 1, 0], MelodicSegmentKind.Cauda, Mode1);

        Assert.DoesNotContain(findings, f => f.RuleId == "CONTOUR-SYM-02");
    }
}

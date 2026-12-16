using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;

namespace Zylafaun.Tests;

/// <summary>
/// Tests for the detect-only PHRASE-conformance layer (ISS-044 step 1,
/// 2026-06-11): the mode-aware resolution of the phrase-type registry's
/// symbolic pitch bands, and the analyzer that judges a realized phrase
/// against its declared tripartite contract (entry / behavior / exit).
/// </summary>
public class PhraseConformanceAnalyzerTests
{
    private static ModalContract Mode(int m) => ModalContract.Get(m);

    // ── PhrasePitchWindowResolver ───────────────────────────────────────────

    [Theory]
    // Tenor band: literal in the tenor-at-4 authentic modes, shifted to the
    // contract's actual reciting tone elsewhere (mode 3 tenor = 5 because B♮
    // is avoided; plagal tenors are degree 2 or 3).
    [InlineData(4, 5, 1, 4, 5)]
    [InlineData(4, 5, 2, 2, 3)]
    [InlineData(4, 5, 3, 5, 6)]
    [InlineData(4, 5, 8, 3, 4)]
    // UpperAmbitus: ceiling-relative (authentic ceiling 7 reproduces 6..8;
    // plagal ceiling 4 homes the band to the plagal top).
    [InlineData(6, 8, 1, 6, 8)]
    [InlineData(6, 8, 2, 3, 5)]
    // ModalAmbitus: the contract's actual range.
    [InlineData(-1, 8, 1, -1, 8)]
    [InlineData(-1, 8, 2, -3, 5)]
    [InlineData(-1, 8, 5, 0, 8)]
    // SubFinalis: clipped where the mode permits no subfinal (mode 5's floor
    // IS the final).
    [InlineData(-1, 0, 1, -1, 0)]
    [InlineData(-1, 0, 5, 0, 0)]
    // Confinalis (mediant is degree 2 in every mode) and NonFinalis.
    [InlineData(2, 3, 1, 2, 3)]
    [InlineData(1, 8, 8, 1, 5)]
    // Finalis and custom windows (DeepIntonation's −1..1) pass through.
    [InlineData(0, 0, 1, 0, 0)]
    [InlineData(-1, 1, 2, -1, 1)]
    public void Resolver_MapsSymbolicBandsToTheModesActualDegrees(
        int bandMin, int bandMax, int mode, int expectedMin, int expectedMax)
    {
        var resolved = PhrasePitchWindowResolver.Resolve(
            new PitchConstraint(bandMin, bandMax), Mode(mode));

        Assert.Equal(new PitchConstraint(expectedMin, expectedMax), resolved);
    }

    // ── PhraseConformanceAnalyzer ───────────────────────────────────────────

    [Fact]
    public void DeepIntonation_TheMelody4Specimen_FailsEntryExitAndApex()
    {
        // The ISS-044 specimen verbatim (melody-4 unit-0 first phrase, mode 1):
        // F G F A | A C B♭ A A A F G F E. A phrase declared "open from below
        // the finalis, Ascent, exit on the tenor" opened on the mediant (2),
        // peaked on C (6, above the tenor+1 ceiling), and cadenced on E (1).
        var findings = PhraseConformanceAnalyzer.Analyze(
            [2, 3, 2, 4, 4, 6, 5, 4, 4, 4, 2, 3, 2, 1],
            PhraseTypeKind.DeepIntonation, Mode(1));

        Assert.Contains(findings, f => f.RuleId == "FUNC-PHR-ENTRY-01");
        Assert.Contains(findings, f => f.RuleId == "FUNC-PHR-EXIT-01");
        Assert.Contains(findings, f => f.RuleId == "FUNC-PHR-APEX-01");
        // The ascent itself did arrive (the tenor A is sounded), so the
        // behavior check stays silent — the failure is entry/exit/register.
        Assert.DoesNotContain(findings, f => f.RuleId == "FUNC-PHR-ASC-01");
    }

    [Fact]
    public void DeepIntonation_HonoringItsContract_IsClean()
    {
        // Opens at the final dipping below it, climbs, recites, exits on the tenor.
        var findings = PhraseConformanceAnalyzer.Analyze(
            [0, -1, 0, 2, 3, 4, 5, 4],
            PhraseTypeKind.DeepIntonation, Mode(1));

        Assert.Empty(findings);
    }

    [Fact]
    public void AscentPhrase_WhoseClimbNeverArrives_IsFlagged()
    {
        // Entry is honored but the tenor is never sounded: the journey failed.
        var findings = PhraseConformanceAnalyzer.Analyze(
            [0, 1, 2, 3, 2, 3],
            PhraseTypeKind.DeepIntonation, Mode(1));

        Assert.Contains(findings, f => f.RuleId == "FUNC-PHR-ASC-01");
    }

    [Fact]
    public void RecitationPhrase_ThatTravelsInsteadOfReciting_IsFlagged()
    {
        // A StableRecitation (Tenor entry, Recitation, NonFinalis exit) that
        // sounds the tenor in 1/10 notes — below the 20% phrase floor.
        var findings = PhraseConformanceAnalyzer.Analyze(
            [4, 2, 1, 2, 3, 2, 1, 2, 3, 2],
            PhraseTypeKind.StableRecitation, Mode(1));

        Assert.Contains(findings, f => f.RuleId == "FUNC-PHR-REC-01");
    }

    [Fact]
    public void RecitationPhrase_HoveringOnTheTenor_IsClean()
    {
        var findings = PhraseConformanceAnalyzer.Analyze(
            [4, 5, 4, 4, 3, 4],
            PhraseTypeKind.StableRecitation, Mode(1));

        Assert.Empty(findings);
    }

    [Fact]
    public void DescentPhrase_ThatClimbsAboveItsOpening_IsFlagged()
    {
        // Exclamatory declares Descent from the upper ambitus; climbing two
        // degrees above the opening before falling contradicts the contour.
        var findings = PhraseConformanceAnalyzer.Analyze(
            [6, 7, 8, 6, 5, 4],
            PhraseTypeKind.Exclamatory, Mode(1));

        Assert.Contains(findings, f => f.RuleId == "FUNC-PHR-DESC-01");
    }

    [Fact]
    public void DescentPhrase_FallingFromItsOpening_IsClean()
    {
        var findings = PhraseConformanceAnalyzer.Analyze(
            [7, 6, 5, 4, 5, 4],
            PhraseTypeKind.Exclamatory, Mode(1));

        Assert.Empty(findings);
    }

    [Fact]
    public void PlagalMode_TenorWindowsResolveToTheActualRecitingTone()
    {
        // Mode 2 (Hypodorian): the reciting tone is F = degree 2, NOT the
        // literal registry band 4..5. A DirectRecitation reciting on F must be
        // clean — consuming the band unresolved would flag every plagal phrase.
        var findings = PhraseConformanceAnalyzer.Analyze(
            [2, 3, 2, 2, 1, 2],
            PhraseTypeKind.DirectRecitation, Mode(2));

        Assert.Empty(findings);
    }

    [Fact]
    public void RegisterOwningPhraseType_HasNoApexCeiling()
    {
        // Climactic owns the high register: no FUNC-PHR-APEX-01 at the top of
        // the ambitus (and Virtuosic behavior carries no contour check).
        var findings = PhraseConformanceAnalyzer.Analyze(
            [6, 7, 8],
            PhraseTypeKind.Climactic, Mode(1));

        Assert.Empty(findings);
    }

    [Fact]
    public void ModalAmbitusEntry_CarriesNoEntryCheck_ButTheExitStillBinds()
    {
        // Cadential: entry ModalAmbitus (unconstrained), exit Finalis. Landing
        // off the final is the only finding.
        var findings = PhraseConformanceAnalyzer.Analyze(
            [5, 4, 3, 2, 1],
            PhraseTypeKind.Cadential, Mode(1));

        Assert.DoesNotContain(findings, f => f.RuleId == "FUNC-PHR-ENTRY-01");
        Assert.Contains(findings, f => f.RuleId == "FUNC-PHR-EXIT-01");
    }

    [Fact]
    public void AllFindings_AreReviewSeverity_DetectOnly()
    {
        // This layer is pure visibility — nothing it reports is enforced yet.
        var flagged = PhraseConformanceAnalyzer.Analyze(
                [2, 3, 2, 4, 4, 6, 5, 4, 4, 4, 2, 3, 2, 1],
                PhraseTypeKind.DeepIntonation, Mode(1))
            .Concat(PhraseConformanceAnalyzer.Analyze(
                [4, 2, 1, 2, 3, 2, 1, 2, 3, 2],
                PhraseTypeKind.StableRecitation, Mode(1)));

        Assert.NotEmpty(flagged);
        Assert.All(flagged, f => Assert.Equal(GrammarSeverity.Review, f.Severity));
    }
}

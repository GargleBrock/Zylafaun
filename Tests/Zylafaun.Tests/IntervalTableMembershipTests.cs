using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// The N1 consonance tables (DIATONIC_MODALITY_STYLE_SETTINGS, integrated
/// 2026-07-27): the Enchiriadis and Franconian sonority tables as treatment-
/// grammar variants beside the medieval one. Classification memberships are
/// [TREATISE] content — these tests pin them.
/// </summary>
public class IntervalTableMembershipTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static CandidateContext Ctx(int cf, int candidate) => new(
        CfPitch: cf, CandidatePitch: candidate,
        PrevCfPitch: null, PrevFreePitch: null,
        FreeIsUpper: true, IsFirst: false, IsLast: false, IsPenultimate: false,
        Mode: new ModeContext(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true));

    // ── Enchiriadis: {unison, 4th, 5th, octave} only ─────────────────────────

    [Theory]
    [InlineData(0, ConsonanceClass.PerfectConsonance)]   // unison
    [InlineData(5, ConsonanceClass.PerfectConsonance)]   // perfect fourth
    [InlineData(7, ConsonanceClass.PerfectConsonance)]   // perfect fifth
    [InlineData(12, ConsonanceClass.PerfectConsonance)]  // octave
    [InlineData(17, ConsonanceClass.PerfectConsonance)]  // compound fourth
    [InlineData(3, ConsonanceClass.Dissonance)]          // minor third — NOT consonant here
    [InlineData(4, ConsonanceClass.Dissonance)]          // major third
    [InlineData(8, ConsonanceClass.Dissonance)]          // minor sixth
    [InlineData(9, ConsonanceClass.Dissonance)]          // major sixth
    [InlineData(2, ConsonanceClass.Dissonance)]          // second
    [InlineData(6, ConsonanceClass.Dissonance)]          // tritone
    [InlineData(11, ConsonanceClass.Dissonance)]         // seventh
    public void Enchiriadis_SanctionsOnlyTheFourSimultaneities(int interval, ConsonanceClass expected)
        => Assert.Equal(expected, IntervalTables.Enchiriadis.Classify(interval));

    // ── Franconian: sixths are discords, thirds imperfect, fourth a concord ──

    [Theory]
    [InlineData(0, ConsonanceClass.PerfectConsonance)]
    [InlineData(5, ConsonanceClass.PerfectConsonance)]
    [InlineData(7, ConsonanceClass.PerfectConsonance)]
    [InlineData(12, ConsonanceClass.PerfectConsonance)]
    [InlineData(3, ConsonanceClass.ImperfectConsonance)]
    [InlineData(4, ConsonanceClass.ImperfectConsonance)]
    [InlineData(16, ConsonanceClass.ImperfectConsonance)] // compound major third (tenth)
    [InlineData(8, ConsonanceClass.Dissonance)]           // minor sixth — a perfect discord (Franco)
    [InlineData(9, ConsonanceClass.Dissonance)]           // major sixth — an imperfect discord (Franco)
    [InlineData(2, ConsonanceClass.Dissonance)]
    [InlineData(6, ConsonanceClass.Dissonance)]
    [InlineData(11, ConsonanceClass.Dissonance)]
    public void Franconian_GradesSixthsAsDiscords(int interval, ConsonanceClass expected)
        => Assert.Equal(expected, IntervalTables.Franconian.Classify(interval));

    // ── Registry & drawer participation ──────────────────────────────────────

    [Fact]
    public void TheGrammarParser_ReadsEitherTableByName()
    {
        // The type matters twice: ModalRuleset routes AnalyzeCharges through a
        // type check, and the refinement drawer's row enablement does the same.
        var enchiriadis = DissonanceMethods.Resolve(GrammarParser.Id, IntervalTables.Enchiriadis.Id);
        var franconian = DissonanceMethods.Resolve(GrammarParser.Id, IntervalTables.Franconian.Id);
        Assert.Same(IntervalTables.Enchiriadis, Assert.IsType<GrammarParser>(enchiriadis).Table);
        Assert.Same(IntervalTables.Franconian, Assert.IsType<GrammarParser>(franconian).Table);
        Assert.Equal(GrammarParser.Id, enchiriadis.MethodId);
        Assert.Equal(GrammarParser.Id, franconian.MethodId);
    }

    [Fact]
    public void RegistryDefault_IsStillTheSpeciesTable()
        => Assert.IsType<SimpleLookup>(DissonanceMethods.Default);

    [Fact]
    public void MethodIds_AreUniqueAcrossTheRegistry()
    {
        var ids = DissonanceMethods.All.Select(j => j.MethodId).ToList();
        Assert.Equal(ids.Count, ids.Distinct(System.StringComparer.Ordinal).Count());
    }

    // ── The table governs the grammar's dissonance question ─────────────────

    [Fact]
    public void ThirdAgainstTheCantus_CleanUnderMedieval_ChargedUnderEnchiriadis()
    {
        // A strong-position major third, entered from nowhere (no previous
        // pair): imperfect consonance under the medieval table — no treatment
        // charge; a dissonance under Enchiriadis — the master rule bills it.
        var ctx = Ctx(cf: 62, candidate: 66);

        var medieval = new GrammarParser(IntervalTables.Medieval).AnalyzeCharges(in ctx);
        var enchiriadis = new GrammarParser(IntervalTables.Enchiriadis).AnalyzeCharges(in ctx);

        Assert.Empty(medieval);
        Assert.Contains(enchiriadis, c => c.RuleId == ModalRuleKeys.UnlicensedDissonance);
    }

    [Fact]
    public void SixthAgainstTheCantus_CleanUnderMedieval_ChargedUnderFranconian()
    {
        var ctx = Ctx(cf: 62, candidate: 71); // major sixth

        var medieval = new GrammarParser(IntervalTables.Medieval).AnalyzeCharges(in ctx);
        var franconian = new GrammarParser(IntervalTables.Franconian).AnalyzeCharges(in ctx);

        Assert.Empty(medieval);
        Assert.Contains(franconian, c => c.RuleId == ModalRuleKeys.UnlicensedDissonance);
    }
}

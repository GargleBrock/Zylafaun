using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// Dissonance judgment is a swappable module of the style agent (ISS-088): the
/// idiom consults its configured IDissonanceMethod, never a hardcoded table. These
/// tests pin the species table's content and prove the plug point changes scoring.
/// </summary>
public class DissonanceMethodTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static CandidateContext MidSpanContext(int cfPitch, int candidatePitch) => new(
        CfPitch: cfPitch,
        CandidatePitch: candidatePitch,
        PrevCfPitch: null,
        PrevFreePitch: null,
        FreeIsUpper: true,
        IsFirst: false,
        IsLast: false,
        IsPenultimate: false,
        Mode: DDorian());

    // ── The species table's content (the strict two-voice stance) ───────────

    [Theory]
    [InlineData(0, ConsonanceClass.PerfectConsonance)]   // unison
    [InlineData(7, ConsonanceClass.PerfectConsonance)]   // perfect 5th
    [InlineData(12, ConsonanceClass.PerfectConsonance)]  // octave
    [InlineData(19, ConsonanceClass.PerfectConsonance)]  // 12th reduces to a 5th
    [InlineData(3, ConsonanceClass.ImperfectConsonance)] // minor 3rd
    [InlineData(4, ConsonanceClass.ImperfectConsonance)] // major 3rd
    [InlineData(8, ConsonanceClass.ImperfectConsonance)] // minor 6th
    [InlineData(9, ConsonanceClass.ImperfectConsonance)] // major 6th
    [InlineData(16, ConsonanceClass.ImperfectConsonance)] // 10th reduces to a 3rd
    [InlineData(1, ConsonanceClass.Dissonance)]          // minor 2nd
    [InlineData(2, ConsonanceClass.Dissonance)]          // major 2nd
    [InlineData(5, ConsonanceClass.Dissonance)]          // perfect 4th — dissonant in this stance
    [InlineData(6, ConsonanceClass.Dissonance)]          // tritone
    [InlineData(10, ConsonanceClass.Dissonance)]         // minor 7th
    [InlineData(11, ConsonanceClass.Dissonance)]         // major 7th
    public void SpeciesTable_ClassifiesByIntervalClass(int semitones, ConsonanceClass expected)
    {
        Assert.Equal(expected, IntervalTables.Renaissance.Classify(semitones));
    }

    [Fact]
    public void ModalRuleset_ClassifyInterval_DelegatesToTheTable()
    {
        for (int i = 0; i <= 24; i++)
            Assert.Equal(IntervalTables.Renaissance.Classify(i), ModalRuleset.ClassifyInterval(i));
    }

    // ── The plug point ───────────────────────────────────────────────────────

    /// <summary>A judge that hears every vertical as imperfectly consonant.</summary>
    private sealed class EverythingConsonantMethod : IDissonanceMethod
    {
        public string MethodId => "test-everything-consonant";
        public string Name => "Everything consonant (test)";
        public ConsonanceClass Classify(in CandidateContext context) => ConsonanceClass.ImperfectConsonance;
    }

    [Fact]
    public void DefaultMethod_ChargesAMidSpanSecond_PluggedMethodDoesNot()
    {
        // D over E: a major second — dissonant under the species table.
        var ctx = MidSpanContext(cfPitch: 64, candidatePitch: 62);
        var weights = RuleWeights.AllMax();

        var strict = new ModalRuleset().Score(in ctx, weights);
        Assert.Contains(strict.Violations, v => v.RuleId == ModalRuleKeys.ConsonantDownbeat);

        var permissive = new ModalRuleset(new EverythingConsonantMethod()).Score(in ctx, weights);
        Assert.DoesNotContain(permissive.Violations, v => v.RuleId == ModalRuleKeys.ConsonantDownbeat);
    }

    [Fact]
    public void PluggedMethod_AlsoGovernsTheBoundaryPerfectionRules()
    {
        // First onset on a major third: fine as consonance, but NOT perfect —
        // under the permissive judge (imperfect everywhere) BeginPerfect still fires,
        // proving the boundary rules consult the same judge's classification.
        var ctx = MidSpanContext(cfPitch: 62, candidatePitch: 66) with { IsFirst = true };
        var strict = new ModalRuleset().Score(in ctx, RuleWeights.AllMax());
        var permissive = new ModalRuleset(new EverythingConsonantMethod()).Score(in ctx, RuleWeights.AllMax());

        Assert.Contains(strict.Violations, v => v.RuleId == ModalRuleKeys.BeginPerfect);
        Assert.Contains(permissive.Violations, v => v.RuleId == ModalRuleKeys.BeginPerfect);

        // And a first-onset fifth: perfect under the table, so no charge strictly —
        // but the permissive judge calls it imperfect, so it IS charged there.
        var fifth = MidSpanContext(cfPitch: 62, candidatePitch: 69) with { IsFirst = true };
        Assert.DoesNotContain(new ModalRuleset().Score(in fifth, RuleWeights.AllMax()).Violations,
            v => v.RuleId == ModalRuleKeys.BeginPerfect);
        Assert.Contains(new ModalRuleset(new EverythingConsonantMethod()).Score(in fifth, RuleWeights.AllMax()).Violations,
            v => v.RuleId == ModalRuleKeys.BeginPerfect);
    }

    // ── The registry the agent configuration reads ──────────────────────────

    [Fact]
    public void Registry_ResolvesTheSpeciesTableById_AndDefaultsToIt()
    {
        Assert.Same(DissonanceMethods.Default, DissonanceMethods.All[0]);
        Assert.Equal(SimpleLookup.Id, DissonanceMethods.Default.MethodId);
        Assert.NotNull(DissonanceMethods.ById(SimpleLookup.Id));
        Assert.Null(DissonanceMethods.ById("no-such-judge"));
        Assert.Equal(DissonanceMethods.All.Count, DissonanceMethods.All.Select(j => j.MethodId).Distinct().Count());
    }
}

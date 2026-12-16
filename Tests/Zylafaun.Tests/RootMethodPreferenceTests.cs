using System;
using Xunit;
using Zylafaun.Services.Analysis.Harmony;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D101 (2026-08-04): the analyzer's SELECTED ROOT follows the
/// profile's root-method preference — the Hindemith (harmonic) finder by
/// default, the stacked-thirds machinery or the old fewest-foreign-tones
/// arbitration by choice. The measure-52 report is the pinned case: the
/// sounding set C3-D4-E5 rooted on E (with an interpolated G) under the old
/// arbitration; Hindemith roots it on C by the C-E major third.
/// </summary>
public class RootMethodPreferenceTests
{
    private static readonly int[] M52 = { 48, 62, 76 }; // C3 D4 E5

    private static HarmonicAnalyzer AnalyzeUnder(RootMethodPreference method, int[] midi)
    {
        HarmonicAnalysisService.EnsureInitialized();
        var key = HarmonicAnalysisService.CreateKey(ToneName.D, Accidental.Natural, Symbol.Dorian);
        var previous = HarmonicAnalyzer.SelectedRootMethod;
        try
        {
            HarmonicAnalyzer.SelectedRootMethod = method;
            // Analyze(int[], SpellingContext) uses the ambient engine state —
            // no per-call profile swap — so the directly-set method holds.
            return HarmonicAnalysisService.Analyze(midi, SpellingContext.FromKey(key));
        }
        finally
        {
            HarmonicAnalyzer.SelectedRootMethod = previous;
        }
    }

    private static int RootPc(HarmonicAnalyzer an)
        => ((an.Notes[an.ChordRootIdx].m_pitch.Midi % 12) + 12) % 12;

    [Fact]
    public void TheProfileDefault_IsHindemith()
    {
        Assert.Equal(RootMethodPreference.Hindemith,
            new DissonanceProfile().PreferredRootMethod);
        // A profile saved before the field existed carries no such property in
        // its JSON and must load with the Hindemith default too — the default
        // initializer is that guarantee.
    }

    [Fact]
    public void M52_RootsOnC_UnderTheHindemithDefault()
    {
        var an = AnalyzeUnder(RootMethodPreference.Hindemith, M52);
        Assert.Equal(0, RootPc(an)); // C — the C-E major third asserts it
        Assert.Equal(RootMethodUsed.Hindemith, TotalAnalysisRecord.RootMethodOf(an));
    }

    [Fact]
    public void M52_RootsOnE_UnderStackedThirds_AndUnderTheOldArbitration()
    {
        Assert.Equal(4, RootPc(AnalyzeUnder(RootMethodPreference.StackedThirds, M52)));
        // FewestForeignTones is the pre-D101 arbitration, which picked the
        // E-rooted stack for this set (the readout he reported).
        Assert.Equal(4, RootPc(AnalyzeUnder(RootMethodPreference.FewestForeignTones, M52)));
    }

    [Fact]
    public void AnInterval_KeepsItsOwnRootRule_UnderEveryPreference()
    {
        // The minor second roots on its UPPER tone by the interval rule the
        // analyzer has always applied — the D101 preference is chords-only.
        foreach (var method in new[]
                 {
                     RootMethodPreference.Hindemith,
                     RootMethodPreference.StackedThirds,
                     RootMethodPreference.FewestForeignTones,
                 })
        {
            var an = AnalyzeUnder(method, new[] { 60, 61 });
            Assert.Equal(61, an.Notes[an.ChordRootIdx].m_pitch.Midi);
        }
    }

    [Fact]
    public void TheResonance_FollowsTheSelectedRoot()
    {
        // Same tones, different root, different Resonance; the Turbulence sum
        // is root-independent and must not move.
        var hindemith = AnalyzeUnder(RootMethodPreference.Hindemith, M52);
        var thirds = AnalyzeUnder(RootMethodPreference.StackedThirds, M52);
        Assert.Equal(thirds.Turbulence, hindemith.Turbulence, 10);
        Assert.NotEqual(thirds.Resonance, hindemith.Resonance);
    }
}

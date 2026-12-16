using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// The medieval sonority table under the treatment grammar (ruling 2026-07-08,
/// FLORID_ORGANUM_CALLER_DESIGN §3.3): the fourth is a perfect consonance in the
/// sustained-tenor vocabulary, the temporal grammar is inherited unchanged, and
/// the deployment policy pairs the sustained-tenor styles with florid species.
/// </summary>
public class MedievalSonorityTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    [Fact]
    public void Fourth_PerfectUnderMedieval_DissonantUnderSpeciesTable()
    {
        Assert.Equal(ConsonanceClass.PerfectConsonance,
            IntervalTables.Medieval.Classify(5));
        Assert.Equal(ConsonanceClass.Dissonance,
            IntervalTables.Renaissance.Classify(5));

        // The rest of the medieval table: 5th/unison perfect, 3rds/6ths
        // imperfect, 2nds/tritone/7ths dissonant.
        Assert.Equal(ConsonanceClass.PerfectConsonance, IntervalTables.Medieval.Classify(7));
        Assert.Equal(ConsonanceClass.PerfectConsonance, IntervalTables.Medieval.Classify(12));
        Assert.Equal(ConsonanceClass.ImperfectConsonance, IntervalTables.Medieval.Classify(4));
        Assert.Equal(ConsonanceClass.ImperfectConsonance, IntervalTables.Medieval.Classify(9));
        Assert.Equal(ConsonanceClass.Dissonance, IntervalTables.Medieval.Classify(6));
        Assert.Equal(ConsonanceClass.Dissonance, IntervalTables.Medieval.Classify(10));
    }

    [Fact]
    public void TheGrammarParser_ReadsTheMedievalTableByName()
    {
        // Ruling C149 (2026-11-20): the method and its interval table are named
        // separately; the GrammarParser reads whichever table is named.
        var method = DissonanceMethods.Resolve(GrammarParser.Id, IntervalTables.Medieval.Id);
        var parser = Assert.IsType<GrammarParser>(method);
        Assert.Same(IntervalTables.Medieval, parser.Table);
        // In the list of methods the name is the GrammarParser's (the drawer's
        // row gating relies on this).
        Assert.IsType<GrammarParser>(DissonanceMethods.ById(GrammarParser.Id));
        // All registered ids stay unique.
        var ids = DissonanceMethods.All.Select(j => j.MethodId).ToList();
        Assert.Equal(ids.Count, ids.Distinct(System.StringComparer.Ordinal).Count());
    }

    [Fact]
    public void StrongPositionFourth_StrainsRenaissance_CleanMedieval()
    {
        // A fourth above the tenor, held from the previous onset, on a strong
        // position mid-phrase: the Renaissance grammar hears a dissonant strike
        // (and a dissonant preparation); the medieval grammar hears a perfect
        // consonance — no charge at all.
        var ctx = new CandidateContext(
            CfPitch: 62, CandidatePitch: 67,
            PrevCfPitch: 62, PrevFreePitch: 67,
            FreeIsUpper: true,
            IsFirst: false, IsLast: false, IsPenultimate: false,
            Mode: DDorian(),
            IsStrongPosition: true,
            PrevPrevFreePitch: 67);

        var renaissance = new ModalRuleset(new GrammarParser(IntervalTables.Renaissance))
            .Score(in ctx, RuleWeights.None);
        var medieval = new ModalRuleset(new GrammarParser(IntervalTables.Medieval))
            .Score(in ctx, RuleWeights.None);

        Assert.True(renaissance.TotalPenalty > 0,
            "the Renaissance grammar must charge a held fourth struck on a strong position");
        Assert.Equal(0, medieval.TotalPenalty);
    }

    [Fact]
    public void FloridPolicy_MapsSustainedTenorStylesOnly()
    {
        Assert.Equal(SpeciesLevel.Florid, FloridStylePolicy.SpeciesFor("Aquitanian polyphony"));
        Assert.Equal(SpeciesLevel.Florid, FloridStylePolicy.SpeciesFor("Notre Dame polyphony"));
        Assert.Equal(SpeciesLevel.OneToOne, FloridStylePolicy.SpeciesFor("Late Renaissance polyphony"));
        Assert.Equal(SpeciesLevel.OneToOne, FloridStylePolicy.SpeciesFor(null));
    }

    [Fact]
    public void FloridPolicy_LabelsExistInTheStyleCatalog()
    {
        // The policy's labels are duplicated by value from the Views-side style
        // catalog (Services cannot reference Views); this pin fails if the
        // catalog renames either style.
        var labels = Zylafaun.Views.Controls.StyleTimeline.DiatonicModalityStyleCatalog.All
            .Select(s => s.Label)
            .ToHashSet(System.StringComparer.Ordinal);
        Assert.Contains("Aquitanian polyphony", labels);
        Assert.Contains("Notre Dame polyphony", labels);
    }
}

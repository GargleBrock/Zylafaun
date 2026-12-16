using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D443 twenty-first amendment (his "1, build it" 2026-12-12): the registral breath's second
/// half. A rising breath's apex word climbs to its crest and does not pass it; a settling breath
/// holds the walked words under a height; the Registral Bias moves each phrase's highest note in
/// generated antiphons; a Bias of 0, or the Walker's "Registral crest reach" at 0, sets nothing.
/// Mode 1: final D, reciting tone A = degree 4.
/// </summary>
[Collection("WalkerGolden")]
public class RegistralCrestTests
{
    private static PhraseRealizationContract RecitationFinalToTenor() =>
        new(PhraseTypeKind.Intonation, PhraseBehavior.Recitation,
            PitchConstraint.Finalis, PitchConstraint.Tenor, PhraseWordPosition.Interior);

    private static IEnumerable<int[]> BodyWords(RegistralBreathDrive breath, int seeds)
    {
        var contract = RecitationFinalToTenor();
        for (int seed = 0; seed < seeds; seed++)
            yield return StochasticWordGenerator.Generate(
                mode: 1, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                obligationState: null, targetDegreeCount: 4, new Random(seed),
                phraseContract: contract, registralBreath: breath).ToArray();
    }

    [Fact]
    public void A_drive_that_carries_a_crest_is_not_neutral_and_a_dial_gives_none()
    {
        Assert.False((RegistralBreathDrive.Neutral with { CrestDegree = 6 }).IsNeutral);
        Assert.False((RegistralBreathDrive.Neutral with { CrestCeiling = 4 }).IsNeutral);
        var fromDial = RegistralBreathDrive.FromDial(new Dial(1.0, 0.5));
        Assert.Null(fromDial.CrestDegree);
        Assert.Null(fromDial.CrestCeiling);
        Assert.True(RegistralBreathDrive.FromDial(new Dial(1.0, 0.0)).IsNeutral);
    }

    [Fact]
    public void The_span_is_the_antiphons_and_a_fraction_of_a_step_is_taken_by_chance()
    {
        Assert.Equal(new[] { 2, 3, 2, 2, 4, 2, 2, 2 }, Enumerable.Range(1, 8).Select(RegistralCrest.SpanFor).ToArray());
        var rng = new Random(7);
        Assert.Equal(0, RegistralCrest.WholeSteps(0.0, rng));
        Assert.Equal(0, RegistralCrest.WholeSteps(-1.0, rng));
        Assert.Equal(2, RegistralCrest.WholeSteps(2.0, rng));
        int ones = Enumerable.Range(0, 4000).Count(_ => RegistralCrest.WholeSteps(0.25, rng) == 1);
        Assert.InRange(ones, 850, 1150);                       // a quarter of the time
        Assert.All(Enumerable.Range(0, 200), _ => Assert.InRange(RegistralCrest.WholeSteps(1.5, rng), 1, 2));
    }

    [Fact]
    public void An_apex_word_climbs_to_its_crest_and_never_passes_it()
    {
        // The crest two steps above the reciting tone (degree 6, the c above a).
        var rising = new RegistralBreathDrive(1.0, 0, null) { CrestDegree = 6 };
        var words = BodyWords(rising, 400).ToList();
        // A word whose own first or last note already stands at the crest or above it is left as
        // it is; every other word is held under the crest.
        Assert.All(words.Where(w => w[0] < 6 && w[^1] < 6),
            w => Assert.True(w.Max() <= 6, $"a word passed its crest: {string.Join(" ", w)}"));
        Assert.True(words.Count(w => w[0] < 6 && w[^1] < 6) > 350);
        int sounded = words.Count(w => w.Max() == 6);
        // Without the crest a four-note ordinary word hardly ever stands that high.
        int plain = BodyWords(new RegistralBreathDrive(1.0, 0, null), 400).Count(w => w.Max() >= 6);
        // Measured: 188 of 400 sound a crest two steps above the reciting tone (the others keep
        // the try that came nearest, as an opening word does).
        Assert.True(sounded > 140, $"only {sounded} of 400 apex words sounded their crest");
        Assert.True(sounded > 3 * plain, $"with the crest {sounded}, without it {plain}");
        // The word takes the notes the climb and the return need, and no more than the cap.
        Assert.All(words, w => Assert.InRange(w.Length, 1, Math.Max(4, WalkerParameters.Default.Gravity.RegistralCrestWordMaxNotes)));
        Assert.Contains(words, w => w.Length > 4);
    }

    [Fact]
    public void A_settling_breath_holds_the_walked_word_under_its_height()
    {
        var plain = BodyWords(new RegistralBreathDrive(-1.0, 0, null), 600).SelectMany(w => w).ToList();
        var held = BodyWords(new RegistralBreathDrive(-1.0, 0, null) { CrestCeiling = 4 }, 600).SelectMany(w => w).ToList();
        double above(List<int> notes) => notes.Count(d => d > 4) / (double)notes.Count;
        Assert.True(above(held) < above(plain) / 2 || above(plain) == 0,
            $"notes above the reciting tone: held {above(held):P1}, not held {above(plain):P1}");
    }

    private static (double MeanTop, int Notes, int[][] Antiphons) PhraseTops(int mode, double bias, int seeds, double? reach = null, double weight = 1.0)
    {
        int tenor = ModalContract.Get(mode).TenorDegree;
        double sum = 0; int phrases = 0, notes = 0;
        var all = new List<int[]>();
        for (int seed = 1; seed <= seeds; seed++)
        {
            var vm = new StructuralTimelineViewModel();
            var root = vm.ChantSuiteRoot;
            root.WordMaker = ChantWordMaker.Walker;
            root.ArsisThesisDials = root.ArsisThesisDials.With(ObligationDimension.Registral, new Dial(weight, bias));
            if (reach is double r)
                root.WalkerParameters = root.WalkerParameters with { Gravity = root.WalkerParameters.Gravity with { RegistralCrestReach = r } };
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode };
            root.Children.Add(unit);
            vm.FinishTree(unit, new Random(seed * 31 + mode));
            root.NodeSeed = seed * 7919 + mode;
            var u = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009))
                .First(x => x.Genre == ChantLevelKind.Antiphon && !x.IsReprise);
            all.Add(u.Words.Where(x => !x.IsRest && !x.Schematic.Degrees.IsDefaultOrEmpty)
                .SelectMany(x => x.Schematic.Degrees).ToArray());
            var starts = (u.PhraseStartIndices ?? Array.Empty<int>()).Where(s => s >= 0 && s < u.Words.Count).Distinct().OrderBy(s => s).ToList();
            if (starts.Count == 0 || starts[0] != 0) starts.Insert(0, 0);
            for (int p = 0; p < starts.Count; p++)
            {
                int end = p + 1 < starts.Count ? starts[p + 1] : u.Words.Count;
                var d = u.Words.Skip(starts[p]).Take(end - starts[p])
                    .Where(x => !x.IsRest && !x.Schematic.Degrees.IsDefaultOrEmpty)
                    .SelectMany(x => x.Schematic.Degrees).ToArray();
                if (d.Length < 3) continue;
                sum += d.Max() - tenor; phrases++; notes += d.Length;
            }
        }
        return (sum / Math.Max(1, phrases), notes, all.ToArray());
    }

    [Fact]
    public void In_generated_antiphons_the_Bias_moves_each_phrases_highest_note()
    {
        // Mode 7, 120 antiphons, the same seeds at each Bias (measured over 240: -1 gives 0.53
        // steps above the reciting tone, 0 gives 0.89, +1 gives 1.54).
        var settling = PhraseTops(7, -1.0, 120);
        var none = PhraseTops(7, 0.0, 120);
        var rising = PhraseTops(7, 1.0, 120);
        Assert.True(rising.MeanTop > none.MeanTop + 0.3, $"rising {rising.MeanTop:0.00}, none {none.MeanTop:0.00}");
        Assert.True(settling.MeanTop < none.MeanTop - 0.15, $"settling {settling.MeanTop:0.00}, none {none.MeanTop:0.00}");
        // The apex words take the notes their climb needs; a settling breath adds none.
        Assert.True(rising.Notes > none.Notes);
        Assert.InRange(settling.Notes, none.Notes * 0.98, none.Notes * 1.02);
    }

    [Fact]
    public void A_Bias_of_0_sets_nothing_whatever_the_Weight()
    {
        // The seam: with the Bias at 0 the antiphons are the same note for note at the Weight
        // 1 (the start, since the twentieth amendment) and at the Weight 0.
        var atOne = PhraseTops(1, 0.0, 25, weight: 1.0).Antiphons;
        var atZero = PhraseTops(1, 0.0, 25, weight: 0.0).Antiphons;
        Assert.Equal(atZero.Length, atOne.Length);
        for (int i = 0; i < atOne.Length; i++) Assert.Equal(atZero[i], atOne[i]);
    }

    [Fact]
    public void With_the_reach_at_0_the_Bias_neither_lifts_nor_holds()
    {
        var withCrest = PhraseTops(7, 1.0, 60);
        var withoutCrest = PhraseTops(7, 1.0, 60, reach: 0.0);
        var none = PhraseTops(7, 0.0, 60);
        // No apex word is lengthened, and the phrase tops stay near the Bias 0's.
        Assert.InRange(withoutCrest.Notes, none.Notes * 0.98, none.Notes * 1.02);
        Assert.True(withCrest.MeanTop > withoutCrest.MeanTop + 0.3,
            $"with the crest {withCrest.MeanTop:0.00}, with the reach at 0 {withoutCrest.MeanTop:0.00}");
        Assert.InRange(withoutCrest.MeanTop - none.MeanTop, -0.25, 0.25);
    }
}

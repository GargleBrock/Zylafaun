using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C204 thirtieth amendment (2026-12-31, his "yes, count Gesualdo's own cadence formulas and give
/// them to his style"): an inner voice rises to the goal as often as in his madrigals, and the
/// other voices sing his own formulas, at all three kinds of cadence. No other style has any of it.
/// </summary>
public class GesualdoCadenceFormulaTests
{
    private readonly ITestOutputHelper _output;
    public GesualdoCadenceFormulaTests(ITestOutputHelper output) => _output = output;

    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private const long M = W / 2;

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    private static FreeVoiceSlotSpec[] FourVoices()
    {
        FreeVoiceSlotSpec Voice(string name, bool above, int lo, int hi) => new(name, Above: above, StackIndex: 1,
            new Ambitus(lo, hi), SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));
        return new[] { Voice("Soprano", true, 60, 79), Voice("Alto", true, 55, 74), Voice("Tenor", true, 48, 67), Voice("Bass", false, 40, 60) };
    }

    private static readonly CadenceExperiments His = GesualdoProfiles.Cadence.ExperimentSwitches() with { CadenceFormulaShare = 1 };

    /// <summary>A silent frame of two phrases of four bars, each closing on <paramref name="goal"/>, its cadences
    /// planned with these values and then given formulas.</summary>
    private static (IReadOnlyList<CadencePlanEntry> Cadences, IReadOnlyList<CadencePlanEntry> WithFormulas, CadenceFormulaPlanner.Tally Tally) Plan(
        int goal, CadenceExperiments values, long seed, IReadOnlyCollection<int>? withoutAFormula = null)
    {
        var cf = new List<VoiceEvent>();
        var spans = new List<(ulong, ulong)>();
        for (int p = 0; p < 2; p++)
        {
            long at = p * 4 * W;
            foreach (int pitch in new[] { goal, goal, goal + 2, goal }) cf.Add(new(at + (cf.Count % 4) * W, W, pitch));
            spans.Add(((ulong)at, (ulong)(at + 4 * W)));
        }
        var cadences = CadencePlanner.Plan(cf, spans, FourVoices(), DDorian(), CadencePlannerOptions.PracticeDefault,
            seed: seed, cantusSounds: false, experiments: values);
        var (with, tally) = CadenceFormulaPlanner.Plan(cadences, cf, spans, FourVoices(), DDorian(),
            new CadenceFormulaPlanner.Options(1, values.CadenceFormulaLibraries!, values.CadenceFormulaThirdRaisedShare,
                Fitting: values.CadenceFormulaFitting, PhrasesWithoutAFormula: withoutAFormula), null, null, seed);
        return (cadences, with, tally);
    }

    private static int Above(int pitch, int goal) => (((pitch - goal) % 12) + 12) % 12;

    // ── The values ───────────────────────────────────────────────────────────

    [Fact]
    public void GesualdoAloneHasFormulasOfHisOwn_AndAnInnerVoiceThatRisesAtAShare()
    {
        foreach (var entry in new StyleLibrary().Index.Where(e => e.HasSettings && !e.HoldsStyles))
        {
            if (StyleSettingsPresets.ShippedFor(entry.Name)?.CadenceProfile is not { } cadence) continue;
            bool his = entry.Name == StyleLibrary.Gesualdo;
            var values = cadence.ExperimentSwitches();
            Assert.Equal(his, values.OwnCadenceFormulas);
            Assert.Equal(his, cadence.FormulaFitting is not null);
            Assert.Equal(his, cadence.InnerVoiceRisesToTheGoalShare > 0);
            Assert.Equal(his, cadence.LowerInnerVoiceRisesShare > 0);
            Assert.Equal(his, cadence.CadenceFormulaShare > 0);
        }
        Assert.Same(GesualdoCadenceFormulas.Libraries, GesualdoProfiles.Cadence.FormulaLibraries);
    }

    [Fact]
    public void HisLibraries_HoldEveryKindOfCadence_ForFourVoicesAndForThree_EachFormulaWithItsArrangements()
    {
        foreach (var kind in Enum.GetValues<CadenceFormulaKind>())
            foreach (var voices in new[] { CadenceFormulaVoices.AllFour, CadenceFormulaVoices.ThreeThroughout })
            {
                var library = Assert.Single(GesualdoCadenceFormulas.Libraries, l => l.Kind == kind && l.Voices == voices);
                int others = voices == CadenceFormulaVoices.AllFour ? 2 : 1;
                Assert.All(library.Formulas, f =>
                {
                    Assert.Equal(1, f.Lowest.Arrival);
                    Assert.Contains(f.Lowest.Under, kind == CadenceFormulaKind.LowestVoiceFallsASemitone ? new[] { 2 } : new[] { 2, 5 });
                    Assert.Equal(others, f.Others.Count);
                    Assert.NotEmpty(f.Arrangements);
                });
            }
    }

    // ── The voice that rises ─────────────────────────────────────────────────

    [Theory]
    [InlineData(0.0, 1)]
    [InlineData(1.0, 2)]
    public void AtItsShare_AnInnerVoiceRisesToTheGoal_AndTheTopVoiceStandsOnANoteOfTheChord(double lowerShare, int slot)
    {
        var top = new HashSet<int>();
        for (long seed = 1; seed <= 40; seed++)
        {
            var (cadences, _, _) = Plan(62, His with { InnerVoiceRisesToTheGoalShare = 1, LowerInnerVoiceRisesShare = lowerShare }, seed);
            var entry = cadences.Single(e => e.Phrase == 0);
            var rising = entry.Voices.Single(v => v.Role == CadenceRole.Cantizans);
            Assert.Equal(slot, rising.Slot);
            int goal = rising.Pins.Last(p => p.ClosingTone).Pitch;
            Assert.Equal(0, Above(goal, 62));
            Assert.InRange(goal, FourVoices()[slot].Window.Lowest, FourVoices()[slot].Window.Highest);
            if (entry.Voices.FirstOrDefault(v => v.Slot == 0) is { } highest)
                top.Add(Above(highest.Pins.Last(p => p.ClosingTone).Pitch, goal));
        }
        Assert.Subset(new HashSet<int> { 0, 3, 4, 7 }, top);
        Assert.True(top.Count >= 3, "the top voice stood on " + string.Join(", ", top));
    }

    [Fact]
    public void WithTheShareAtNought_TheTopVoiceRises_AndItsPartIsDrawnAtTheShareInBetween()
    {
        int inner = 0;
        for (long seed = 1; seed <= 200; seed++)
        {
            int Rises(double share) => Plan(62, His with { InnerVoiceRisesToTheGoalShare = share }, seed).Cadences
                .Single(e => e.Phrase == 0).Voices.Single(v => v.Role == CadenceRole.Cantizans).Slot;
            Assert.Equal(0, Rises(0));
            if (Rises(0.5) != 0) inner++;
        }
        Assert.InRange(inner, 75, 125);
    }

    // ── The formulas ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData(62, CadenceFormulaKind.RisesFromASharpenedNote)]
    [InlineData(60, CadenceFormulaKind.RisesASemitoneOfTheScale)]
    [InlineData(64, CadenceFormulaKind.LowestVoiceFallsASemitone)]
    public void EachKindOfCadence_TakesAFormulaOfItsOwnLibrary_WherePalestrinasHaveOneForTheFirstKindAlone(int goal, CadenceFormulaKind kind)
    {
        var library = GesualdoCadenceFormulas.Libraries.Single(l => l.Kind == kind && l.Voices == CadenceFormulaVoices.AllFour);
        int planned = 0, palestrinas = 0;
        var told = new List<string>();
        CadenceFormulaPlanner.ProbeFormulaPlanned = told.Add;
        try
        {
            for (long seed = 1; seed <= 40; seed++)
            {
                var (_, with, tally) = Plan(goal, His, seed);
                planned += tally.Planned;
                Assert.Equal(tally.Planned, tally.ByKind![(int)kind]);
                Assert.Equal(0, tally.RisingVoiceMoved);
                var voices = FourVoices();
                foreach (var part in with.Single(e => e.Phrase == 0).Voices)
                    Assert.All(part.Pins, p => Assert.InRange(p.Pitch, voices[part.Slot].Window.Lowest, voices[part.Slot].Window.Highest));
            }
            string Name(CadenceFormula f) => $"{f.Lowest.Under}>{f.Lowest.Arrival}" + string.Concat(f.Others.Select(l => $" {l.Under}>{(l.Held ? l.Under : l.Arrival)}"));
            var names = library.Formulas.Select(Name).ToHashSet();
            Assert.All(told, t => Assert.Contains(t.Split(' ', 3)[2], names));
            CadenceFormulaPlanner.ProbeFormulaPlanned = null;
            for (long seed = 1; seed <= 40; seed++)
                palestrinas += Plan(goal, His with { CadenceFormulaLibraries = PalestrinaCadenceFormulas.Libraries, CadenceFormulaFitting = null }, seed).Tally.Planned;
        }
        finally { CadenceFormulaPlanner.ProbeFormulaPlanned = null; }
        Assert.True(planned >= 30, $"a formula at {planned} of 40 cadences");
        Assert.Equal(kind == CadenceFormulaKind.RisesFromASharpenedNote, palestrinas > 0);
    }

    /// <summary>An inner voice that goes from the second to the goal strikes the second with the bar, against the
    /// held note, and keeps it to the arrival.</summary>
    [Fact]
    public void TheVoiceThatStepsDownToTheGoal_HasItsTwoNotesFixed()
    {
        int found = 0;
        for (long seed = 1; seed <= 120; seed++)
        {
            var entry = Plan(62, His, seed).WithFormulas.Single(e => e.Phrase == 0);
            foreach (var part in entry.Voices.Where(v => v is { Role: CadenceRole.StepClose, Yielding: true } && v.Slot != 3))
            {
                found++;
                Assert.Equal(new[] { (2, 2, false), (3, 0, true) }, part.Pins.Where(p => p.GivenIndex >= 2).Select(p => (p.GivenIndex, Above(p.Pitch, 62), p.ClosingTone)));
                Assert.All(part.Shapes.Where(s => s.GivenIndex >= 2), s => Assert.Equal(GivenNoteRhythm.SingleNote, s.Shape));
                Assert.Null(part.RequiredTones);
            }
        }
        Assert.True(found > 0, "no inner voice was planned to step down to the goal");
    }

    [Fact]
    public void APhraseTheSearchCouldNotGoOnFrom_IsPlannedWithoutAFormula()
    {
        for (long seed = 1; seed <= 20; seed++)
        {
            var (cadences, with, tally) = Plan(62, His, seed, withoutAFormula: new[] { 0 });
            Assert.Equal(0, tally.Planned);
            Assert.Equal(cadences, with);
        }
    }

    // ── A fourth held over the arrival, in the finished music ────────────────

    private static ScoreNote[] Line(params (long Length, int Pitch)[] notes)
    {
        long at = 0;
        return notes.Select(n => { var note = new ScoreNote(at, n.Length, n.Pitch); at += n.Length; return note; }).ToArray();
    }

    /// <summary>A cadence on C (the scale's own semitone) and one on E (a whole tone, the lowest voice falling a semitone).</summary>
    public static IEnumerable<object[]> OtherKinds() => new[]
    {
        new object[] { new[] { Line((W, 72), (W, 71), (2 * W, 72)), Line((W, 67), (W, 65), (W, 64)), Line((W, 55), (W, 53), (W, 55)), Line((W, 48), (W, 50), (W, 48)) } },
        new object[] { new[] { Line((W, 76), (W, 74), (2 * W, 76)), Line((W, 71), (W, 69), (W, 67)), Line((W, 59), (W, 57), (W, 59)), Line((W, 52), (W, 53), (W, 52)) } },
    };

    [Theory]
    [MemberData(nameof(OtherKinds))]
    public void AFourthFallingToTheThird_IsFoundAtEveryKindOfCadence_OnlyWhereTheStyleHasItsOwnFormulas(ScoreNote[][] voices)
    {
        Assert.Empty(HeldNotesAtCadences.Find(voices, DDorian()));
        Assert.Contains(new HeldNotePlace(1, 1, 2 * W, HeldNoteKind.FourthFallsToTheThird), HeldNotesAtCadences.Find(voices, DDorian(), everyKind: true));
    }

    /// <summary>The rise of a semitone alone is no cadence: the lowest voice must come to the goal as at one.</summary>
    [Fact]
    public void WhereTheLowestVoiceDoesNotCloseOnTheGoal_NoPlaceIsFound()
    {
        var voices = new[] { Line((W, 72), (W, 71), (2 * W, 72)), Line((W, 67), (W, 65), (W, 64)), Line((W, 55), (W, 55), (W, 55)), Line((W, 48), (2 * W, 48)) };
        Assert.Empty(HeldNotesAtCadences.Find(voices, DDorian(), everyKind: true));
    }

    // ── Finished pieces ──────────────────────────────────────────────────────

    [Fact]
    public void InFinishedPieces_TheFormulasArePlanned_AndAnInnerVoiceRisesOftenerThanTheTop()
    {
        var agent = CounterpointStyleAgentDefinition.CreateNew("Gesualdo cadence formula test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) }) with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(StyleLibrary.Gesualdo)!.DissonanceMethodId,
            StyleLabel = StyleLibrary.Gesualdo,
            StyleYear = 1600,
            UsesStylePresets = true,
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            var pieces = SideBySide.Compose(new[] { 101L, 103L, 104L, 105L }, seed =>
            {
                CadenceFormulaPlanner.Tally? tally = null;
                MultiVoiceComposer.ProbeCadenceFormulas = t => tally = t;
                try
                {
                    var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                        agent, seed, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                        Commissioner: new GregorianCantusFirmusCommissioner(),
                        TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                    return (Seed: seed, result.Success, Tally: tally);
                }
                finally { MultiVoiceComposer.ProbeCadenceFormulas = null; }
            });
            Assert.All(pieces, p => Assert.True(p.Success && p.Tally is { Planned: > 0 }, $"seed {p.Seed}: finished {p.Success}, formulas {p.Tally?.Planned}"));
            var places = Enumerable.Range(0, 3).Select(i => pieces.Sum(p => p.Tally!.ByPlace[i])).ToList();
            _output.WriteLine($"rising voice highest {places[0]}, between {places[1]}, below {places[2]}; kinds {string.Join("/", Enumerable.Range(0, 3).Select(k => pieces.Sum(p => p.Tally!.ByKind![k])))}");
            Assert.True(places[1] + places[2] > places[0]);
        }
        finally { CounterpointPlanSettings.Current = planBefore; }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Suspensions;

namespace Zylafaun.Tests;

/// <summary>
/// The suspension figure planner (ruling C105, stage one): where it places the planned
/// two-voice suspensions, which voices it gives them, and what it keeps clear of.
/// </summary>
public class SuspensionFigurePlannerTests
{
    private const long U = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static List<VoiceEvent> Given(int count) =>
        Enumerable.Range(0, count).Select(i => new VoiceEvent(i * U, U, 62)).ToList();

    private static IReadOnlyList<(ulong, ulong)> OnePhrase(int count) =>
        new List<(ulong, ulong)> { (0UL, (ulong)(count * U)) };

    private static FreeVoiceSlotSpec Slot(string name, int lo, int hi, bool florid = true) =>
        new(name, Above: true, StackIndex: 1, new Ambitus(lo, hi),
            florid ? SpeciesLevel.Florid : SpeciesLevel.OneToOne,
            florid ? new StyleFloridShapeChooser((string?)null) : null);

    private static IReadOnlyList<FreeVoiceSlotSpec> FourVoices() => new[]
    {
        Slot("top", 67, 81), Slot("alto", 60, 74), Slot("tenor", 53, 67), Slot("bass", 43, 57),
    };

    private static IReadOnlyList<SuspensionFigurePlan> Plan(
        IReadOnlyList<VoiceEvent> given, IReadOnlyList<FreeVoiceSlotSpec> slots, long seed,
        IReadOnlyList<CadencePlanEntry>? cadences = null) =>
        SuspensionFigurePlanner.Plan(given, OnePhrase(given.Count), slots, Array.Empty<double>(),
            cadences, null, null, SuspensionFigurePlannerOptions.PracticeDefault, seed);

    [Fact]
    public void SameSeed_SamePlan_OtherSeed_OtherPlan()
    {
        var given = Given(80);
        var a = Plan(given, FourVoices(), 7);
        var b = Plan(given, FourVoices(), 7);
        var c = Plan(given, FourVoices(), 8);
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void AFigureIsPlannedOnlyWhereSomePitchesFitTheStandingNotes()
    {
        // Ruling C105 first amendment. Bars 10 to 19 hold standing notes on C, C#, D, Eb
        // and F# at once: no tone of the white-key scale is consonant with all five, so
        // no striking tone exists there and no figure strikes in those bars. A standing
        // D alone leaves every place open.
        var given = Given(40);
        var scale = new[] { 0, 2, 4, 5, 7, 9, 11 };
        IReadOnlyList<SuspensionFigurePlan> With(IReadOnlyList<VoiceEvent> standing) =>
            SuspensionFigurePlanner.Plan(given, OnePhrase(given.Count), FourVoices(), Array.Empty<double>(),
                null, null, null, SuspensionFigurePlannerOptions.PracticeDefault, seed: 7,
                standingVoices: new[] { standing }, scalePitchClasses: scale);

        var open = With(new List<VoiceEvent> { new(0, 40 * U, 62) });
        Assert.Contains(open, p => p.GivenIndex is >= 10 and < 20);

        var cluster = new[] { 60, 61, 62, 63, 66 }.Select(p => new VoiceEvent(10 * U, 10 * U, p)).ToList();
        var closed = With(cluster);
        Assert.NotEmpty(closed);
        Assert.DoesNotContain(closed, p => p.GivenIndex is >= 10 and < 20);
    }

    [Fact]
    public void StrikerMotion_IsDrawnAtTheCorpusRate_AndSameSeedSameDraw()
    {
        // Ruling C113: each figure draws what its striker does at the resolution from
        // the corpus's counts for suspensions struck on the line — hold 87.7%, step 7.6%,
        // leap 4.8% — deterministically.
        var given = Given(400);
        var plans = new List<SuspensionFigurePlan>();
        for (long seed = 1; seed <= 40; seed++) plans.AddRange(Plan(given, FourVoices(), seed));
        Assert.True(plans.Count >= 1000, $"only {plans.Count} figures planned");
        double hold = plans.Count(p => p.StrikerAtResolution == StrikerMotion.Hold) / (double)plans.Count;
        double step = plans.Count(p => p.StrikerAtResolution == StrikerMotion.Step) / (double)plans.Count;
        double leap = plans.Count(p => p.StrikerAtResolution == StrikerMotion.Leap) / (double)plans.Count;
        Assert.InRange(hold, 0.83, 0.92);
        Assert.InRange(step, 0.04, 0.11);
        Assert.InRange(leap, 0.02, 0.08);
        Assert.Equal(Plan(given, FourVoices(), 7).Select(p => p.StrikerAtResolution),
            Plan(given, FourVoices(), 7).Select(p => p.StrikerAtResolution));
        // A table of its own governs the draw; the corpus's is the default.
        var holdOnly = SuspensionFigureTables.For(4) with
        {
            StrikerAtResolution = new[] { (StrikerMotion.Hold, 1.0) },
        };
        var held = SuspensionFigurePlanner.Plan(given, OnePhrase(given.Count), FourVoices(), Array.Empty<double>(),
            null, null, null, SuspensionFigurePlannerOptions.PracticeDefault, 3, holdOnly);
        Assert.NotEmpty(held);
        Assert.All(held, p => Assert.Equal(StrikerMotion.Hold, p.StrikerAtResolution));
    }

    [Fact]
    public void Figures_KeepToTheirPlaces_AndOneRolePerVoicePerGivenNote()
    {
        var given = Given(200);
        var plans = Plan(given, FourVoices(), 12345);
        Assert.NotEmpty(plans);
        var roles = new HashSet<(int Slot, int Given)>();
        foreach (var f in plans)
        {
            Assert.InRange(f.GivenIndex, 1, given.Count - 2);   // a preparation before, not the phrase's close
            Assert.NotEqual(f.HeldSlot, f.StrikerSlot);
            Assert.Equal(f.HeldSlot < f.StrikerSlot, f.HeldAbove); // the slots are listed top to bottom
            Assert.True(roles.Add((f.HeldSlot, f.GivenIndex - 1)));
            Assert.True(roles.Add((f.HeldSlot, f.GivenIndex)));
            Assert.True(roles.Add((f.StrikerSlot, f.GivenIndex)));
        }
    }

    [Fact]
    public void Rate_IsNearTheCorpus_WhereNothingElseIsPlanned()
    {
        // Four free voices, 400 semibreves, nothing else planned: the drawn gaps place
        // about the corpus's rate (the four-voice gap table's mean is 3.5 semibreves).
        var plans = Plan(Given(400), FourVoices(), 99);
        Assert.InRange(plans.Count, 80, 145);
    }

    [Fact]
    public void Figures_AvoidAPlannedVoicesGivenNotes_AndSpeciesVoices()
    {
        var given = Given(120);
        var slots = new[]
        {
            Slot("top", 67, 81), Slot("alto", 60, 74), Slot("tenor", 53, 67, florid: false), Slot("bass", 43, 57),
        };
        var pins = Enumerable.Range(0, given.Count).Select(g => new PlannedPitch(g, 0, 70)).ToList();
        var cadence = new CadencePlanEntry(0, CadenceGrade.Full, 62,
            new[] { new CadenceVoicePlan(0, CadenceRole.Cantizans, CadenceDevice.None, Array.Empty<PlannedShape>(), pins) });
        var plans = Plan(given, slots, 3, new[] { cadence });
        Assert.NotEmpty(plans);
        Assert.DoesNotContain(plans, f => f.HeldSlot == 0 || f.StrikerSlot == 0);   // every given note of the top pinned
        Assert.DoesNotContain(plans, f => f.HeldSlot == 2 || f.StrikerSlot == 2);   // the tenor is not florid
    }

    [Fact]
    public void Tables_CoverTheVoiceCounts()
    {
        for (int n = 2; n <= 8; n++)
        {
            var t = SuspensionFigureTables.For(n);
            Assert.NotEmpty(t.Gaps);
            Assert.NotEmpty(t.Pairs);
            Assert.All(t.Pairs, p => Assert.True(p.HeldRank < n && p.StrikerRank < n && p.HeldRank != p.StrikerRank));
        }
    }

    // ── Ruling C140 sixth amendment: the agent's list "When a Figure Does Not Fit" ──

    private static readonly int[] WhiteKeys = { 0, 2, 4, 5, 7, 9, 11 };

    private static IReadOnlyList<SuspensionFigurePlan> WithList(
        IReadOnlyList<VoiceEvent> given, IReadOnlyList<VoiceEvent> standing, long seed,
        IReadOnlyList<FigureMisfitOption>? order, FigureMisfitTally tally) =>
        SuspensionFigurePlanner.Plan(given, OnePhrase(given.Count), FourVoices(), Array.Empty<double>(),
            null, null, null, SuspensionFigurePlannerOptions.PracticeDefault, seed,
            standingVoices: new[] { standing }, scalePitchClasses: WhiteKeys,
            misfitOrder: order, tally: tally);

    private static List<VoiceEvent> Cluster(int fromBar, int bars) =>
        new[] { 60, 61, 62, 63, 66 }.Select(p => new VoiceEvent(fromBar * U, bars * U, p)).ToList();

    [Fact]
    public void LeaveItOutFirst_TheMisfitIsLeftOutThere_AndCounted()
    {
        var given = Given(40);
        var tally = new FigureMisfitTally();
        var plans = WithList(given, Cluster(10, 10), 7, new[] { FigureMisfitOption.ForgoFigure }, tally);
        Assert.NotEmpty(plans);
        Assert.DoesNotContain(plans, p => p.GivenIndex is >= 10 and < 20);
        Assert.True(tally.LeftOut >= 1, "a figure drawn into the closed bars is left out");
        Assert.Equal(plans.Count, tally.FitAsDrawn);
        Assert.Equal(tally.LeftOut, tally.Misfits);
    }

    [Fact]
    public void StopAndAskFirst_ThePlaceIsMarkedForTheUser_AndTheFigureLeftOut()
    {
        // The amanuensis mode is not built: the place is marked and nothing is written there.
        var given = Given(40);
        var tally = new FigureMisfitTally();
        var plans = WithList(given, Cluster(10, 10), 7,
            new[] { FigureMisfitOption.AskInAmanuensisMode, FigureMisfitOption.ForgoFigure }, tally);
        Assert.NotEmpty(tally.AwaitingUser);
        Assert.All(tally.AwaitingUser, g => Assert.InRange(g, 10, 19));
        Assert.Equal(tally.AwaitingUser.Count, tally.AwaitingUser.Distinct().Count());
        Assert.DoesNotContain(plans, p => p.GivenIndex is >= 10 and < 20);
        Assert.Equal(0, tally.LeftOut);
    }

    [Fact]
    public void EachOptionOfTheList_SettlesSomeMisfits_AndTheCountsAddUp()
    {
        // A standing line moving by semibreve through the white keys, drawn from a seed:
        // some drawn figures fit, some do not, and each option, put first with "leave it
        // out" after it, settles some of the misfits its own way.
        var given = Given(60);
        var rng = new Random(11);
        var standing = Enumerable.Range(0, 120)
            .Select(i => new VoiceEvent(i * U / 2, U / 2, 57 + WhiteKeys[rng.Next(WhiteKeys.Length)])).ToList();
        foreach (var option in new[] { FigureMisfitOption.MoveFigure, FigureMisfitOption.OtherVoicePair,
                     FigureMisfitOption.ShortenStrikingNote, FigureMisfitOption.SubstituteFigure })
        {
            var total = new FigureMisfitTally();
            for (long seed = 1; seed <= 30; seed++)
            {
                var tally = new FigureMisfitTally();
                var plans = WithList(given, standing, seed, new[] { option, FigureMisfitOption.ForgoFigure }, tally);
                Assert.Equal(plans.Count, tally.FitAsDrawn + tally.Moved + tally.OtherPair + tally.Shortened + tally.Substituted);
                Assert.Equal(plans.OrderBy(p => p.GivenIndex).Select(p => p.GivenIndex), plans.Select(p => p.GivenIndex));
                total.FitAsDrawn += tally.FitAsDrawn; total.Moved += tally.Moved; total.OtherPair += tally.OtherPair;
                total.Shortened += tally.Shortened; total.Substituted += tally.Substituted; total.LeftOut += tally.LeftOut;
            }
            int settledByOption = option switch
            {
                FigureMisfitOption.MoveFigure => total.Moved,
                FigureMisfitOption.OtherVoicePair => total.OtherPair,
                FigureMisfitOption.ShortenStrikingNote => total.Shortened,
                _ => total.Substituted,
            };
            Assert.True(settledByOption > 0, $"{option} settled no misfit ({total.LeftOut} left out)");
            Assert.Equal(total.Moved + total.OtherPair + total.Shortened + total.Substituted, settledByOption);
        }
    }

    [Fact]
    public void WithNoListGiven_ThePlannerIsAsItStood()
    {
        // No list: a misfit takes the next voice pair, then the next place; nothing is
        // left out and the tally records only the figures placed.
        var given = Given(40);
        var tally = new FigureMisfitTally();
        var plans = WithList(given, Cluster(10, 10), 7, null, tally);
        var untallied = SuspensionFigurePlanner.Plan(given, OnePhrase(given.Count), FourVoices(), Array.Empty<double>(),
            null, null, null, SuspensionFigurePlannerOptions.PracticeDefault, 7,
            standingVoices: new[] { (IReadOnlyList<VoiceEvent>)Cluster(10, 10) }, scalePitchClasses: WhiteKeys);
        Assert.Equal(untallied, plans);
        Assert.Equal(0, tally.Misfits);
        Assert.Equal(plans.Count, tally.FitAsDrawn);
    }
}

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.Form;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>Ruling C111 (2026-11-04): a cadence inside a point is moved clear
/// of the soggetto tone stated at its arrival; where it cannot move, the
/// stating voice ends its statement before the arrival.</summary>
public class InnerCadenceFittingTests
{
    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    private static readonly FormPlannerOptions Spanning =
        FormPlannerOptions.PracticeDefault with { CorpusPointSpans = true };

    /// <summary>A drawn form whose point <c>P</c> holds several stretches, the
    /// second at least three semibreves (so its first boundary can move later).</summary>
    private static (FormPlan Plan, int P) SpanningPlan(Func<IReadOnlyList<FormCadenceSpan>, bool>? wanted = null)
    {
        int[] first = { 62, 64, 62, 60, 62, 64, 65, 64, 62 };
        int[] second = { 65, 64, 62, 64, 65, 67, 65, 64, 62 };
        var cf = new List<VoiceEvent>();
        for (int i = 0; i < first.Length; i++) cf.Add(new VoiceEvent(i * W, W, first[i]));
        for (int i = 0; i < second.Length; i++) cf.Add(new VoiceEvent((9 + i) * W, W, second[i]));
        var phrases = new List<(ulong, ulong)> { (0UL, (ulong)(9 * W)), ((ulong)(9 * W), (ulong)(18 * W)) };
        var vocab = FigureVocabularyPlanner.Plan(cf, phrases, DDorian(), FigureVocabularyOptions.PracticeDefault, 5);
        wanted ??= sp => sp.Count > 1 && sp[1].Semibreves >= 3;
        for (long seed = 1; seed <= 200; seed++)
        {
            var plan = FormPlanner.Plan(4, cf, vocab, DDorian(), Spanning, seed, voiceCount: 4)!;
            for (int p = 0; p < plan.Points.Count; p++)
                if (plan.Points[p].Spans is { } sp && wanted(sp)) return (plan, p);
        }
        throw new InvalidOperationException("no drawn form holds the wanted point");
    }

    private static int FirstPhraseOf(FormPlan plan, int p) =>
        Array.IndexOf(FormPlanScaffoldEmitter.PointOfPhrase(plan), p);

    [Fact]
    public void MoveBoundary_KeepsThePointsLengthEveryNoteAndEveryClose_AndShiftsOnePhraseEnd()
    {
        var (plan, p) = SpanningPlan();
        var (events, phrases) = FormPlanScaffoldEmitter.Emit(plan, DDorian());
        var moved = InnerCadenceFitting.MoveBoundary(plan, DDorian(), p, 0, +1);
        Assert.NotNull(moved);
        var (mp, me, mph) = moved!.Value;
        Assert.Equal(plan.Points[p].LengthChronons, mp.Points[p].LengthChronons);
        Assert.Equal(plan.Points[p].Spans![0].Semibreves + 1, mp.Points[p].Spans![0].Semibreves);
        Assert.Equal(plan.Points[p].Spans![1].Semibreves - 1, mp.Points[p].Spans![1].Semibreves);
        Assert.Equal(events.Count, me.Count);
        Assert.Equal(phrases.Count, mph.Count);
        Assert.Equal(phrases[^1].End, mph[^1].End);
        int q = FirstPhraseOf(plan, p);
        for (int i = 0; i < phrases.Count; i++)
        {
            // the one boundary moved a semibreve later; every other phrase edge stays
            Assert.Equal(i == q ? phrases[i].End + (ulong)W : phrases[i].End, mph[i].End);
            // each phrase still closes on the same tone
            Assert.Equal(events.Last(e => (ulong)e.StartChronons < phrases[i].End).Pitch,
                me.Last(e => (ulong)e.StartChronons < mph[i].End).Pitch);
        }
        // the same move back restores the drawn plan
        var back = InnerCadenceFitting.MoveBoundary(mp, DDorian(), p, 0, -1)!.Value;
        Assert.Equal(plan.Points[p].Spans!.Select(s => s.Semibreves), back.Plan.Points[p].Spans!.Select(s => s.Semibreves));
        Assert.Equal(phrases, back.Phrases);
    }

    [Fact]
    public void MoveBoundary_RefusesAStretchUnderTwo_AndAFirstStretchThatCannotHoldItsSoggetto()
    {
        // The next stretch at the minimum: it cannot give up a semibreve.
        var (plan2, p2) = SpanningPlan(sp => sp.Count > 1 && sp[1].Semibreves == 2);
        Assert.Null(InnerCadenceFitting.MoveBoundary(plan2, DDorian(), p2, 0, +1));
        // The first stretch cannot shrink under its soggetto figure plus a close,
        // nor under two semibreves.
        var (plan, p) = SpanningPlan();
        int firstLen = plan.Points[p].Spans![0].Semibreves;
        Assert.Null(InnerCadenceFitting.MoveBoundary(plan, DDorian(), p, 0, -(firstLen - 1)));
        long figure = plan.Points[p].Soggetto.CanonicalDurations.Sum();
        int floor = (int)((figure + W - 1) / W) + 1;
        Assert.Null(InnerCadenceFitting.MoveBoundary(plan, DDorian(), p, 0, -(firstLen - floor + 1)));
        // No boundary after the last stretch; a zero move is no move.
        Assert.Null(InnerCadenceFitting.MoveBoundary(plan, DDorian(), p, plan.Points[p].Spans!.Count - 1, +1));
        Assert.Null(InnerCadenceFitting.MoveBoundary(plan, DDorian(), p, 0, 0));
    }

    /// <summary>A planner of record for the tests: every phrase's cadence is
    /// made by slot 0 closing on D at the phrase's last note; one voice (slot 1)
    /// states a soggetto tone of the given pitch at the drawn arrival note of
    /// phrase <paramref name="q"/>, wherever that note now falls.</summary>
    private static InnerCadenceFitting.PlanAll Planner(int arrivalGiven, int pitch)
        => (cf, phrases) =>
        {
            var lastOf = InnerCadenceFitting.LastGivenOf(cf, phrases);
            var cadences = new List<CadencePlanEntry>();
            for (int i = 0; i < phrases.Count; i++)
                cadences.Add(new CadencePlanEntry(i, CadenceGrade.Full, 62, new[]
                {
                    new CadenceVoicePlan(0, CadenceRole.StepClose, CadenceDevice.None,
                        Array.Empty<PlannedShape>(), new[] { new PlannedPitch(lastOf[i], -1, 62, ClosingTone: true) }),
                }));
            var imitation = new List<ImitationPlanEntry>
            {
                new(0, 0, new[]
                {
                    new ImitationEntry(1, false, Array.Empty<BreathTone>(), Math.Max(0, arrivalGiven - 2),
                        Array.Empty<PlannedShape>(),
                        new[] { new PlannedPitch(arrivalGiven, 0, pitch, StatementTone: true) }),
                }),
            };
            return (cadences, imitation);
        };

    [Fact]
    public void Fit_MovesAClashingCadenceOneSemibreve_AndCountsIt()
    {
        var (plan, p) = SpanningPlan();
        var (events, phrases) = FormPlanScaffoldEmitter.Emit(plan, DDorian());
        int q = FirstPhraseOf(plan, p);
        int arrival = InnerCadenceFitting.LastGivenOf(events, phrases)[q];
        // E against the close's D: a second — the cadence clashes where drawn.
        var fitted = InnerCadenceFitting.Fit(plan, DDorian(), 7, events, phrases, Planner(arrival, 64));
        Assert.Equal(1, fitted.Summary.Clashing);
        Assert.Equal(1, fitted.Summary.MovedOne);
        Assert.Equal(0, fitted.Summary.Unmoved);
        Assert.NotSame(plan, fitted.Plan);
        // The boundary moved exactly one semibreve, one way or the other.
        ulong moved = fitted.Phrases[q].End;
        Assert.True(moved == phrases[q].End + (ulong)W || moved == phrases[q].End - (ulong)W);
        Assert.Equal(phrases[^1].End, fitted.Phrases[^1].End);
        Assert.Equal(events.Count, fitted.Events.Count);
        // The same seed moves the same way.
        var again = InnerCadenceFitting.Fit(plan, DDorian(), 7, events, phrases, Planner(arrival, 64));
        Assert.Equal(fitted.Phrases, again.Phrases);
    }

    [Fact]
    public void Fit_LeavesThePlanAlone_WhenNoCadenceClashes()
    {
        var (plan, p) = SpanningPlan();
        var (events, phrases) = FormPlanScaffoldEmitter.Emit(plan, DDorian());
        int q = FirstPhraseOf(plan, p);
        int arrival = InnerCadenceFitting.LastGivenOf(events, phrases)[q];
        // A against the close's D: a fifth — nothing to do.
        var fitted = InnerCadenceFitting.Fit(plan, DDorian(), 7, events, phrases, Planner(arrival, 69));
        Assert.Equal(0, fitted.Summary.Clashing);
        Assert.Same(plan, fitted.Plan);
        Assert.Same(events, fitted.Events);
        Assert.Equal(phrases, fitted.Phrases);
    }

    [Fact]
    public void EndStatements_CutsTheClashingVoiceBeforeTheArrival_ButNotAStatementBeginningThere()
    {
        // One point of two stretches of five semibreves; the first closes on D at given 4.
        var cf = Enumerable.Range(0, 10).Select(i => new VoiceEvent(i * W, W, 62)).ToList();
        var phrases = new List<(ulong Start, ulong End)> { (0UL, (ulong)(5 * W)), ((ulong)(5 * W), (ulong)(10 * W)) };
        var layout = new ImitationPointLayout(new[] { 0, 0 }, new[] { 3 }, new SoggettoImitationDesign?[] { null });
        var cadences = new List<CadencePlanEntry>
        {
            new(0, CadenceGrade.Weakened, 62, new[]
            {
                new CadenceVoicePlan(0, CadenceRole.StepClose, CadenceDevice.None,
                    Array.Empty<PlannedShape>(), new[] { new PlannedPitch(4, -1, 62, ClosingTone: true) }),
            }),
        };
        PlannedPitch St(int g, int pitch) => new(g, 0, pitch, StatementTone: true);
        var imitation = new List<ImitationPlanEntry>
        {
            new(0, 0, new[]
            {
                // slot 2 states through given notes 2-5; its tone at the arrival (4) is E, a second
                new ImitationEntry(2, false, Array.Empty<BreathTone>(), 2,
                    new[] { new PlannedShape(2, GivenNoteRhythm.SingleNote), new PlannedShape(4, GivenNoteRhythm.TwoNotes), new PlannedShape(5, GivenNoteRhythm.TwoNotes) },
                    new[] { St(2, 62), St(3, 64), St(4, 64), St(5, 62) }),
                // slot 3 enters ON the arrival with E: a statement cannot end before it begins
                new ImitationEntry(3, false, Array.Empty<BreathTone>(), 4,
                    Array.Empty<PlannedShape>(), new[] { St(4, 64), St(5, 65) }),
                // slot 1 states A at the arrival: a fifth, no clash
                new ImitationEntry(1, false, Array.Empty<BreathTone>(), 3,
                    Array.Empty<PlannedShape>(), new[] { St(3, 67), St(4, 69) }),
            }),
        };
        var result = InnerCadenceFitting.EndStatementsAtClashingCloses(
            cadences, imitation, cf, phrases, layout, out int ended, out int left);
        Assert.Equal(1, ended);
        Assert.Equal(1, left);
        var cut = result.Single().Entries.Single(e => e.Slot == 2);
        Assert.Equal(new[] { 2, 3 }, cut.Pins.Select(x => x.GivenIndex));
        Assert.Equal(new[] { 2 }, cut.Shapes.Select(x => x.GivenIndex));
        Assert.Same(imitation[0].Entries[1], result.Single().Entries.Single(e => e.Slot == 3));
        Assert.Same(imitation[0].Entries[2], result.Single().Entries.Single(e => e.Slot == 1));

        // Nothing clashing: the very same list comes back.
        var calm = new List<ImitationPlanEntry> { new(0, 0, new[] { imitation[0].Entries[2] }) };
        Assert.Same(calm, InnerCadenceFitting.EndStatementsAtClashingCloses(cadences, calm, cf, phrases, layout, out _, out _));
    }
}

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Texture;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C182 (2026-12-12, his "yes, build it on a switch"; an experiment, 0 as shipped): a
/// full stop at a share of the section ends inside a piece. The plan's line holds it (a
/// closing note two bars long, then one silent bar); the cadence closes fully; no voice
/// carries a tone across the silent bar; every voice sings the closing note as one note, the
/// voices outside the cadence a tone of the arrival's triad; the next section begins with its
/// own entries.
/// </summary>
public class FullStopTests
{
    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static readonly ModeContext Dorian =
        new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    private static FreeVoiceSlotSpec Florid(string name, bool above, int stack, int low, int high) =>
        new(name, Above: above, StackIndex: stack, new Ambitus(low, high),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static List<FreeVoiceSlotSpec> FourVoices() => new()
    {
        Florid("Free voice 2 (above)", true, 2, 60, 77),
        Florid("Free voice 1 (above)", true, 1, 53, 69),
        Florid("Cantus voice", true, 0, 48, 65),
        Florid("Free voice 1 (below)", false, 1, 41, 57),
    };

    /// <summary>Minims by step between D and A, 100 bars: a note on D, F or A reached by
    /// step stands within every 4 to 12 bars, so every section's cut passes.</summary>
    private static List<VoiceEvent> Melody()
    {
        var notes = new List<VoiceEvent>();
        long at = 0;
        int[] turn = { 62, 64, 65, 67, 69, 67, 65, 64 };
        for (int i = 0; i < 25; i++)
            foreach (int p in turn) { notes.Add(new VoiceEvent(at, W / 2, p)); at += W / 2; }
        notes.Add(new VoiceEvent(at, W, 62));
        return notes;
    }

    // ── The plan's line ──────────────────────────────────────────────────────

    [Fact]
    public void AtAShareOfOne_TheLineHoldsFullStops_AClosingNoteOfTwoBarsThenASilentBar()
    {
        var plain = ChantLedPlanBuilder.BuildBars(Melody(), Dorian, strict: true);
        var plan = ChantLedPlanBuilder.BuildBars(Melody(), Dorian, strict: true, fullStopShare: 1);
        var line = plan.Events.OrderBy(e => e.StartChronons).ToList();
        var stops = ChantLedPlanBuilder.FullStopPhrases(line, plan.Phrases);

        Assert.NotEmpty(stops);
        Assert.Contains("FULL STOP", plan.Report);
        // As many sections as before, tiling the piece as before.
        Assert.Equal(plain.Phrases.Count, plan.Phrases.Count);
        Assert.Equal(0UL, plan.Phrases[0].Start);
        for (int k = 1; k < plan.Phrases.Count; k++) Assert.Equal(plan.Phrases[k - 1].End, plan.Phrases[k].Start);
        Assert.Equal(plain.Phrases[^1].End, plan.Phrases[^1].End);
        // Never the last section, never two in a row.
        Assert.DoesNotContain(plan.Phrases.Count - 1, stops);
        foreach (int p in stops) Assert.DoesNotContain(p + 1, stops);

        foreach (int p in stops)
        {
            var notes = line.Where(e => (ulong)e.StartChronons >= plan.Phrases[p].Start && (ulong)e.StartChronons < plan.Phrases[p].End).ToList();
            var close = notes[^1];
            // The closing note: two bars, begun on a bar line, the cadence's tone.
            Assert.Equal(2 * W, close.LengthChronons);
            Assert.Equal(0, close.StartChronons % W);
            Assert.Equal(plan.Plan.Points[p].CadenceTone, close.Pitch);
            // Then one bar with no note of the line, inside this section's span.
            long silentFrom = close.StartChronons + close.LengthChronons;
            Assert.Equal((ulong)(silentFrom + W), plan.Phrases[p].End);
            Assert.DoesNotContain(line, e => e.StartChronons >= silentFrom && e.StartChronons < silentFrom + W);
            Assert.Contains(line, e => e.StartChronons == silentFrom + W);
            // The cadence stands on the final, its fifth or its fourth.
            Assert.Contains(((close.Pitch - Dorian.Finalis) % 12 + 12) % 12, new[] { 0, 7, 5 });
        }
        // Every other note of the line is one whole bar.
        Assert.All(line.Where(e => e.LengthChronons != 2 * W), e => Assert.Equal(W, e.LengthChronons));
    }

    [Fact]
    public void AtAShareOfNought_TheLineIsAsBefore_AndTheSameMelodyGivesTheSamePlan()
    {
        var plain = ChantLedPlanBuilder.BuildBars(Melody(), Dorian, strict: true);
        var none = ChantLedPlanBuilder.BuildBars(Melody(), Dorian, strict: true, fullStopShare: 0);
        Assert.Equal(plain.Events, none.Events);
        Assert.Equal(plain.Phrases, none.Phrases);
        Assert.Empty(ChantLedPlanBuilder.FullStopPhrases(plain.Events, plain.Phrases));

        var a = ChantLedPlanBuilder.BuildBars(Melody(), Dorian, strict: true, fullStopShare: 0.4);
        var b = ChantLedPlanBuilder.BuildBars(Melody(), Dorian, strict: true, fullStopShare: 0.4);
        Assert.Equal(a.Events, b.Events);
        Assert.Equal(a.Phrases, b.Phrases);
        // Fewer at a smaller share than at a share of one.
        var all = ChantLedPlanBuilder.BuildBars(Melody(), Dorian, strict: true, fullStopShare: 1);
        Assert.True(ChantLedPlanBuilder.FullStopPhrases(a.Events, a.Phrases).Count
            <= ChantLedPlanBuilder.FullStopPhrases(all.Events, all.Phrases).Count);
    }

    // ── A line with one full stop, made by hand ─────────────────────────────

    /// <summary>Six whole bars and a closing note of two bars on A, one silent bar, then
    /// eight whole bars.</summary>
    private static (List<VoiceEvent> Line, List<(ulong Start, ulong End)> Phrases) LineWithAFullStop()
    {
        var line = new List<VoiceEvent>();
        int[] first = { 62, 64, 65, 62, 62, 62 };
        for (int b = 0; b < first.Length; b++) line.Add(new VoiceEvent(b * W, W, first[b]));
        line.Add(new VoiceEvent(6 * W, 2 * W, 69));
        int[] second = { 69, 67, 65, 62, 62, 62, 64, 62 };
        for (int b = 0; b < second.Length; b++) line.Add(new VoiceEvent((9 + b) * W, W, second[b]));
        var phrases = new List<(ulong, ulong)> { (0UL, (ulong)(9 * W)), ((ulong)(9 * W), (ulong)(17 * W)) };
        return (line, phrases);
    }

    [Fact]
    public void TheLineSaysWhereItsFullStopsAre()
    {
        var (line, phrases) = LineWithAFullStop();
        Assert.True(ChantDivisions.EndsWithAFullStop(line[6], line[7]));
        Assert.False(ChantDivisions.EndsWithAFullStop(line[5], line[6]));
        Assert.Equal(new[] { 0 }, ChantDivisions.FullStopPhrases(line, phrases));
        // A closing note of one bar before a silent bar is a breath, no full stop.
        var breath = line.ToList();
        breath[6] = breath[6] with { LengthChronons = W };
        Assert.Empty(ChantDivisions.FullStopPhrases(breath, phrases));
    }

    [Fact]
    public void TheCadencePlannerClosesAFullStopFully_WhateverDegreeItStandsOn()
    {
        var (line, phrases) = LineWithAFullStop();
        var slots = FourVoices();
        var asBefore = CadencePlanner.Plan(line, phrases, slots, Dorian, CadencePlannerOptions.PracticeDefault, seed: 7, cantusSounds: false);
        var stopped = CadencePlanner.Plan(line, phrases, slots, Dorian, CadencePlannerOptions.PracticeDefault, seed: 7, cantusSounds: false,
            fullStopPhrases: new HashSet<int> { 0 });
        // The close on A (the fifth) is not full as the planner stands; at a full stop it is.
        Assert.Equal(CadenceGrade.Weakened, asBefore.First(e => e.Phrase == 0).Grade);
        Assert.Equal(CadenceGrade.Full, stopped.First(e => e.Phrase == 0).Grade);
    }

    [Fact]
    public void AtAFullStop_NoVoiceCarriesItsToneAcross_NoVoiceIsPlannedOut_AndNothingIsEvaded()
    {
        var (line, phrases) = LineWithAFullStop();
        var slots = FourVoices();
        var cadences = CadencePlanner.Plan(line, phrases, slots, Dorian, CadencePlannerOptions.PracticeDefault, seed: 7, cantusSounds: false,
            fullStopPhrases: new HashSet<int> { 0 });
        for (long seed = 1; seed <= 24; seed++)
        {
            var seam = SeamPlanner.Plan(line, phrases, slots, cadences, null,
                SeamPlannerOptions.PracticeDefault with { RestRate = 1.0, FullStops = true }, seed).Single();
            Assert.Empty(seam.Bridges);
            Assert.Empty(seam.RestingSlots);
            Assert.Null(seam.Evasion);
        }
        // Without the technique's word the same line is read as a breath: a voice rests.
        Assert.Contains(Enumerable.Range(1, 24), seed => SeamPlanner.Plan(line, phrases, slots, cadences, null,
            SeamPlannerOptions.PracticeDefault with { RestRate = 1.0 }, seed).Single().RestingSlots.Count > 0);
    }

    [Fact]
    public void EveryVoiceSingsTheClosingNoteAsOneNote_TheOthersATriadTone()
    {
        var (line, phrases) = LineWithAFullStop();
        var slots = FourVoices();
        int last = 6;
        // The cadence's two voices: the rising voice (slot 0) with its sharpened note and
        // arrival, the lowest (slot 3) leaping to its arrival; each arrival bar two notes.
        var cadence = new CadencePlanEntry(0, CadenceGrade.Full, 69, new[]
        {
            new CadenceVoicePlan(0, CadenceRole.Cantizans, CadenceDevice.None,
                new[] { new PlannedShape(last, GivenNoteRhythm.TwoNotes) },
                new[] { new PlannedPitch(last - 1, -1, 68), new PlannedPitch(last, 0, 69, ClosingTone: true), new PlannedPitch(last, 1, 71) }),
            new CadenceVoicePlan(3, CadenceRole.Basizans, CadenceDevice.None,
                new[] { new PlannedShape(last, GivenNoteRhythm.TwoNotes) },
                new[] { new PlannedPitch(last - 1, -1, 52), new PlannedPitch(last, 0, 45, ClosingTone: true) }),
        });
        var (plans, tally) = FullStopPlanner.Plan(new[] { cadence }, line, phrases, slots);

        Assert.Equal(new FullStopPlanner.Tally(FullStops: 1, CadenceVoices: 2, OtherVoices: 2, TonesTakenAway: 1, VoicesResting: 0, NoCadencePlan: 0, OtherVoicesGivenATone: 2), tally);
        var entry = Assert.Single(plans);
        Assert.Equal(4, entry.Voices.Count);
        foreach (var vp in entry.Voices)
        {
            // One note the closing note's whole length, its one tone there struck first.
            Assert.Equal(GivenNoteRhythm.SingleNote, vp.Shapes.Single(s => s.GivenIndex == last).Shape);
            var tone = vp.Pins.Single(pin => pin.GivenIndex == last);
            Assert.Equal(0, tone.AttackOrdinal);
            Assert.True(tone.ClosingTone);
        }
        // The cadence's own voices keep their arrival and what they sing before it.
        Assert.Equal(69, entry.Voices[0].Pins.Single(pin => pin.GivenIndex == last).Pitch);
        Assert.Contains(entry.Voices[0].Pins, pin => pin.GivenIndex == last - 1 && pin.Pitch == 68);
        Assert.Equal(45, entry.Voices[1].Pins.Single(pin => pin.GivenIndex == last).Pitch);
        // The higher of the other two tries the major third (C sharp) first, then fifths and
        // arrival tones; the lower the fifth (E) first and never the third. All above the
        // lowest arrival, or the arrival tone itself.
        var higher = entry.Voices.Single(vp => vp.Slot == 1);
        var lower = entry.Voices.Single(vp => vp.Slot == 2);
        Assert.Equal(CadenceRole.Altizans, higher.Role);
        Assert.True(higher.Binding);
        Assert.True(lower.Binding);
        var higherTone = higher.Pins.Single(pin => pin.GivenIndex == last);
        var lowerTone = lower.Pins.Single(pin => pin.GivenIndex == last);
        Assert.Equal(1, higherTone.Pitch % 12);
        Assert.Equal(4, lowerTone.Pitch % 12);
        Assert.NotNull(higherTone.Fallbacks);
        Assert.Contains(higherTone.Fallbacks!, t => t % 12 == 4);
        Assert.Contains(higherTone.Fallbacks!, t => t % 12 == 9);
        Assert.All(lowerTone.Fallbacks!.Prepend(lowerTone.Pitch), t => Assert.Contains(t % 12, new[] { 4, 9 }));
        foreach (var tone in new[] { higherTone, lowerTone })
            Assert.All(tone.Fallbacks!.Prepend(tone.Pitch), t => Assert.True(t > 45 || t % 12 == 9));
    }

    [Fact]
    public void ALineWithNoFullStopLeavesThePlansAsTheyAre()
    {
        var (line, phrases) = LineWithAFullStop();
        line[6] = line[6] with { LengthChronons = W };
        var plans = new[] { new CadencePlanEntry(0, CadenceGrade.Full, 69, Array.Empty<CadenceVoicePlan>()) };
        var (same, tally) = FullStopPlanner.Plan(plans, line, phrases, FourVoices());
        Assert.Same(plans, same);
        Assert.Equal(0, tally.FullStops);
    }

    [Fact]
    public void AfterAFullStop_TheSectionTakesAPoint_AndItsLaterVoicesAreSilentUntilTheyEnter()
    {
        var (line, phrases) = LineWithAFullStop();
        var slots = FourVoices();
        var options = ImitationPlannerOptions.PracticeDefault;
        // Eight bars after the stop: a point either way; shorten the section to six bars.
        var shorter = line.Take(line.Count - 2).ToList();
        var shorterPhrases = new List<(ulong, ulong)> { phrases[0], (phrases[1].Start, (ulong)(15 * W)) };
        var without = ImitationPlanner.Plan(shorter, shorterPhrases, slots, Dorian, options, seed: 3, cantusSounds: false);
        var with = ImitationPlanner.Plan(shorter, shorterPhrases, slots, Dorian, options with { PointsAfterFullStops = true }, seed: 3, cantusSounds: false);
        Assert.DoesNotContain(without, point => point.Phrase == 1);
        var point = Assert.Single(with, pt => pt.Phrase == 1);
        // No voice states anything in the silent bar, and a voice entering after the first
        // rests from the section's first bar (the whole delay), as at a piece's opening.
        Assert.All(point.Entries, e => Assert.Empty(e.BreathTones));
        Assert.All(point.Entries, e => Assert.True(e.Pins.All(pin => pin.GivenIndex >= point.FirstGivenIndex)));
        Assert.All(point.Entries.Where(e => e.EntryGivenIndex > point.FirstGivenIndex), e => Assert.Equal(-1, e.RestMinims));
    }

    [Fact]
    public void TheSwitchIsOffAsShipped_InEveryMode_AndReachesThePlanners()
    {
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
            Assert.Equal(0, ByLengthPitchTogetherWritingSettings.ShippedFor(mode).FullStopAtSectionEndShare);
        Assert.False(ImitationPlannerOptions.PracticeDefault.PointsAfterFullStops);
        Assert.False(SeamPlannerOptions.PracticeDefault.FullStops);

        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Full stop test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
            with
            {
                PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
            };
        var settings = ByLengthPitchTogetherWritingSettings.For(PolyphonyMode.Dorian, ModeAmbitus.Authentic);
        Assert.False(ByLengthPitchTogetherWriting.AgentUnder(agent, settings).PlanSettings!.Imitation.PointsAfterFullStops);
        Assert.True(ByLengthPitchTogetherWriting.AgentUnder(agent, settings with { FullStopAtSectionEndShare = 0.1 })
            .PlanSettings!.Imitation.PointsAfterFullStops);
    }
}

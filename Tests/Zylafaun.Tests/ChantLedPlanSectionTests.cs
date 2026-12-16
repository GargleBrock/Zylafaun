using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C154 second amendment (2026-12-12, a correction): in the plan cut from the given
/// melody, a section in which no note of 4 to 12 bars on passes the cadence test takes the
/// note nearest seven bars on and closes on the mode's final; it no longer runs to the
/// melody's last note.
/// </summary>
public class ChantLedPlanSectionTests
{
    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static readonly ModeContext Dorian =
        new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    /// <summary>Notes of one length laid end to end from <paramref name="at"/>.</summary>
    private static void Add(List<VoiceEvent> notes, ref long at, long length, params int[] pitches)
    {
        foreach (int p in pitches) { notes.Add(new VoiceEvent(at, length, p)); at += length; }
    }

    /// <summary>16 bars of minims by step that pass the strict test often, then
    /// <paramref name="barsWithNoCadenceNote"/> bars of E and G in turn (neither is a note
    /// the mode closes on, and they are a third apart), then 8 bars by step down to D.</summary>
    private static List<VoiceEvent> MelodyWithAStretchOfNoCadenceNote(int barsWithNoCadenceNote, long stretchNoteLength)
    {
        var notes = new List<VoiceEvent>();
        long at = 0;
        for (int i = 0; i < 4; i++) Add(notes, ref at, W / 2, 62, 64, 65, 67, 69, 67, 65, 64);
        int count = (int)(barsWithNoCadenceNote * W / stretchNoteLength);
        for (int i = 0; i < count; i++) Add(notes, ref at, stretchNoteLength, i % 2 == 0 ? 64 : 67);
        Add(notes, ref at, W / 2, 65, 67, 69, 71, 72, 71, 69, 67, 65, 67, 69, 67, 65, 64, 65, 64);
        Add(notes, ref at, W, 62);
        return notes;
    }

    private static List<double> SectionBars(IReadOnlyList<(ulong Start, ulong End)> phrases) =>
        phrases.Select(p => (p.End - p.Start) / (double)W).ToList();

    [Fact]
    public void ASectionWithNoNoteThatPassesTheTestTakesTheNoteNearestSevenBars_AndClosesOnTheFinal()
    {
        var melody = MelodyWithAStretchOfNoCadenceNote(40, W / 2);
        var plan = ChantLedPlanBuilder.BuildFree(melody, Dorian, strict: true);
        var bars = SectionBars(plan.Phrases);

        // No section runs on: every one is 12 bars or shorter.
        Assert.All(bars, b => Assert.InRange(b, 2.0, 12.0));
        // The sections tile the melody.
        Assert.Equal(0UL, plan.Phrases[0].Start);
        for (int k = 1; k < plan.Phrases.Count; k++) Assert.Equal(plan.Phrases[k - 1].End, plan.Phrases[k].Start);
        Assert.Equal((ulong)(melody[^1].StartChronons + melody[^1].LengthChronons), plan.Phrases[^1].End);
        // The sections that lie wholly inside the stretch are seven bars long (the note
        // nearest seven bars on), counted as failed, and close on the mode's final.
        var inside = Enumerable.Range(0, plan.Phrases.Count)
            .Where(k => plan.Phrases[k].Start >= (ulong)(16 * W) && plan.Phrases[k].End <= (ulong)(56 * W)).ToList();
        Assert.True(inside.Count >= 4);
        foreach (int k in inside)
        {
            Assert.Equal(7.0, bars[k]);
            Assert.Equal(Dorian.Finalis, plan.Plan.Points[k].CadenceTone);
        }
        Assert.Contains("without a usable cadence note", plan.Report);
        Assert.DoesNotContain(" 0 without a usable cadence note", plan.Report);
    }

    [Fact]
    public void BeforeTheCorrection_ThatSectionRanToTheMelodysEnd()
    {
        var melody = MelodyWithAStretchOfNoCadenceNote(40, W / 2);
        ChantLedPlanBuilder.ProbeSectionMayRunToTheMelodysEnd = true;
        try
        {
            var bars = SectionBars(ChantLedPlanBuilder.BuildFree(melody, Dorian, strict: true).Phrases);
            Assert.True(bars[^1] > 40, $"the last section is {bars[^1]} bars");
        }
        finally { ChantLedPlanBuilder.ProbeSectionMayRunToTheMelodysEnd = false; }
    }

    [Fact]
    public void WhereTheFourToTwelveBarsHoldNoNoteOfAMinim_TheCutFallsOnAShorterNote()
    {
        // The stretch in crotchets: no note of it lasts a minim.
        var melody = MelodyWithAStretchOfNoCadenceNote(40, W / 4);
        var bars = SectionBars(ChantLedPlanBuilder.BuildFree(melody, Dorian, strict: true).Phrases);
        Assert.All(bars, b => Assert.InRange(b, 2.0, 12.0));
    }

    [Fact]
    public void AMelodyWhoseSectionsAllPassIsCutAsBefore()
    {
        // Minims by step between D and A throughout: a note on D, F or A reached by step
        // stands within every 4 to 12 bars.
        var melody = new List<VoiceEvent>();
        long at = 0;
        for (int i = 0; i < 12; i++) Add(melody, ref at, W / 2, 62, 64, 65, 67, 69, 67, 65, 64);
        Add(melody, ref at, W, 62);
        var now = ChantLedPlanBuilder.BuildBars(melody, Dorian, strict: true);
        ChantLedPlanBuilder.ProbeSectionMayRunToTheMelodysEnd = true;
        try
        {
            var before = ChantLedPlanBuilder.BuildBars(melody, Dorian, strict: true);
            Assert.Equal(before.Phrases, now.Phrases);
            Assert.Equal(before.Plan.Points.Select(p => p.CadenceTone), now.Plan.Points.Select(p => p.CadenceTone));
            Assert.Equal(before.Events, now.Events);
        }
        finally { ChantLedPlanBuilder.ProbeSectionMayRunToTheMelodysEnd = false; }
        Assert.True(now.Plan.Points.Count >= 5);
    }

    [Fact]
    public void OnTheEvenBarClock_NoSectionIsLongerThanThirteenBars()
    {
        var melody = MelodyWithAStretchOfNoCadenceNote(40, W / 2);
        var even = ChantLedPlanBuilder.BuildBars(melody, Dorian, strict: true);
        Assert.All(SectionBars(even.Phrases), b => Assert.InRange(b, 2.0, 13.0));
        Assert.True(even.Plan.Points.Count >= 8);
    }
}

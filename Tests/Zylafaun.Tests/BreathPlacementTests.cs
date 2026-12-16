using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D462 (his words 2026-11-07: "should a timed breath that falls within a word or two of a
/// cadence move onto the cadence itself? Yes. And they must fall only after a note that is long
/// compared to its two or three immediate predecessors. And we're not using a timer ... It's
/// actually breath time ... It's the time span which will have to be estimated"): breath marks
/// due at a breath time in seconds, falling only after a long note, moved onto a cadence within
/// a word or two.
/// </summary>
public class BreathPlacementTests
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
    private const ulong E = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
    private const ulong S = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;

    /// <summary>A stretch of eighths, four to a word; <paramref name="quarters"/> become quarters, <paramref name="cadences"/> carry a cadence mark.</summary>
    private static (List<TimedPitchEntry> Entries, int[] WordOf, bool[] Cadence) Eighths(int count, int[] quarters, int[]? cadences = null)
    {
        var entries = new List<TimedPitchEntry>();
        var wordOf = new int[count];
        var cadence = new bool[count];
        ulong t = 0;
        for (int i = 0; i < count; i++)
        {
            ulong len = quarters.Contains(i) ? Q : E;
            entries.Add(new TimedPitchEntry(60 + i % 5, t, len, 0.0, 0));
            t += len;
            wordOf[i] = i / 4;
            cadence[i] = cadences?.Contains(i) == true;
        }
        return (entries, wordOf, cadence);
    }

    private static int[] BreathsAfter(List<TimedPitchEntry> placed)
    {
        var after = new List<int>();
        int note = -1;
        foreach (var e in placed)
        {
            if (e.IsRest) after.Add(note);
            else note++;
        }
        return after.ToArray();
    }

    /// <summary>A time the scenarios below were written in — seconds at 72 crotchets a minute,
    /// the fixed tempo before D479 — as seconds at the crotchet reference in force: the same span
    /// of notes, so each scenario places its breaths after the same notes at any reference.</summary>
    private static double At72(double seconds) => seconds * 72.0 / ChantTempo.QuartersPerMinute;

    [Fact]
    public void TheBreathTime_IsSecondsAtTheCrotchetReference()
    {
        // D479: reckoned at the crotchet reference (400 ms at start), no longer a fixed 72 a minute.
        Assert.Equal(ChantTempo.CrotchetMilliseconds / 1000.0, BreathPlacement.Seconds(Q), 9);
        Assert.Equal(12.0, BreathPlacement.Seconds(BreathPlacement.Chronons(12.0)), 6);
        Assert.Equal(12000.0 / ChantTempo.CrotchetMilliseconds, BreathPlacement.Chronons(12.0) / (double)Q, 6);
    }

    [Fact]
    public void ABreath_FallsOnlyAfterANoteLongerThanTheTwoBeforeIt_ASixteenthOutOfIt()
    {
        // Due at 4 s at 72 a minute (the tenth eighth); the first long note after it ends word 2.
        var (entries, wordOf, cadence) = Eighths(40, quarters: new[] { 11 });
        var placed = BreathPlacement.Place(entries, wordOf, cadence, At72(4.0), At72(10.0), At72(2.0));
        Assert.Equal(new[] { 11 }, BreathsAfter(placed));

        int i = placed.FindIndex(e => e.IsRest);
        Assert.Equal(Q - S, placed[i - 1].ChrononDuration);
        Assert.Equal(S, placed[i].ChrononDuration);
        Assert.Equal(placed[i - 1].ChrononStart + placed[i - 1].ChrononDuration, placed[i].ChrononStart);
        // No time moves.
        Assert.Equal(entries.Sum(e => (double)e.ChrononDuration), placed.Sum(e => (double)e.ChrononDuration));
    }

    [Fact]
    public void AnEighthsBreath_IsTakenOnlyFromANoteThatKeepsADottedEighth()
    {
        // D468: the Phrase Subordinate row sets the mark's length. A quarter cannot give up an
        // eighth and keep a dotted eighth, so with an eighth's breath it is not a place for one;
        // a dotted quarter is.
        var (entries, wordOf, cadence) = Eighths(40, quarters: new[] { 11 });
        Assert.Empty(BreathsAfter(BreathPlacement.Place(entries, wordOf, cadence, At72(4.0), At72(10.0), At72(2.0), E)));

        entries[11] = entries[11] with { ChrononDuration = Q + E };
        for (int i = 12; i < entries.Count; i++)
            entries[i] = entries[i] with { ChrononStart = entries[i].ChrononStart + E };
        var placed = BreathPlacement.Place(entries, wordOf, cadence, At72(4.0), At72(10.0), At72(2.0), E);
        Assert.Equal(new[] { 11 }, BreathsAfter(placed));
        int r = placed.FindIndex(e => e.IsRest);
        Assert.Equal(E, placed[r].ChrononDuration);
        Assert.Equal(Q, placed[r - 1].ChrononDuration);
        Assert.Equal(entries.Sum(e => (double)e.ChrononDuration), placed.Sum(e => (double)e.ChrononDuration));
    }

    [Fact]
    public void WithNoLongNote_NoBreathFalls()
    {
        var (entries, wordOf, cadence) = Eighths(40, quarters: Array.Empty<int>());
        Assert.Empty(BreathsAfter(BreathPlacement.Place(entries, wordOf, cadence, At72(4.0), At72(10.0), At72(2.0))));

        // A quarter after a quarter is not long against the note before it.
        (entries, wordOf, cadence) = Eighths(40, quarters: new[] { 10, 11 });
        Assert.Equal(new[] { 10 }, BreathsAfter(BreathPlacement.Place(entries, wordOf, cadence, At72(4.0), At72(10.0), At72(2.0))));
    }

    [Fact]
    public void AJoinBetweenWords_IsTakenBeforeALongNoteInsideAWord_WithinTheCeiling()
    {
        var (entries, wordOf, cadence) = Eighths(40, quarters: new[] { 9, 15 });
        Assert.Equal(new[] { 15 }, BreathsAfter(BreathPlacement.Place(entries, wordOf, cadence, At72(4.0), At72(10.0), At72(2.0))));

        // With no long note at a join before the ceiling, the breath falls inside the word.
        (entries, wordOf, cadence) = Eighths(40, quarters: new[] { 9, 31 });
        Assert.Equal(new[] { 9, 31 }, BreathsAfter(BreathPlacement.Place(entries, wordOf, cadence, At72(4.0), At72(10.0), At72(2.0))));
    }

    [Fact]
    public void ADueBreath_MovesOntoACadenceWithinTwoWords()
    {
        // It would fall after note 11 (word 2); a long note with a cadence mark ends word 3.
        var (entries, wordOf, cadence) = Eighths(40, quarters: new[] { 11, 15 }, cadences: new[] { 15 });
        Assert.Equal(new[] { 15 }, BreathsAfter(BreathPlacement.Place(entries, wordOf, cadence, At72(4.0), At72(10.0), At72(2.0))));

        // Three words away it does not move.
        (entries, wordOf, cadence) = Eighths(40, quarters: new[] { 11, 23 }, cadences: new[] { 23 });
        Assert.Equal(11, BreathsAfter(BreathPlacement.Place(entries, wordOf, cadence, At72(4.0), At72(10.0), At72(2.0)))[0]);

        // Nor past the ceiling.
        (entries, wordOf, cadence) = Eighths(40, quarters: new[] { 11, 15 }, cadences: new[] { 15 });
        Assert.Equal(11, BreathsAfter(BreathPlacement.Place(entries, wordOf, cadence, At72(4.0), At72(6.0), At72(2.0)))[0]);
    }

    [Fact]
    public void ADueBreath_WithinTwoWordsOfTheRestThatEndsTheStretch_IsLeftToTheRest()
    {
        // Sixteen eighths, then a rest: the breath would fall after note 7 (word 1), two words
        // before the stretch's end, so the rest breathes.
        var (entries, wordOf, cadence) = Eighths(16, quarters: new[] { 7 });
        var withRest = entries.Append(new TimedPitchEntry(TimedPitchEntry.RestPitch,
            entries[^1].ChrononStart + entries[^1].ChrononDuration, E, 0.0, 0)).ToList();
        var placed = BreathPlacement.Place(withRest, wordOf.Append(-1).ToArray(), cadence.Append(false).ToArray(), At72(2.0), At72(10.0), At72(1.0));
        Assert.Equal(withRest.Count, placed.Count);
    }

    [Fact]
    public void InALongMelisma_ABreathIsNotLeftToARestFarPastTheCeiling()
    {
        // One word of sixty eighths (25 s at 72 a minute) ending at a rest; its only long note lies past the
        // ceiling. The rest is in the same word but far off in time, so the breath is taken.
        var (entries, _, cadence) = Eighths(60, quarters: new[] { 20 });
        var wordOf = new int[60];
        var withRest = entries.Append(new TimedPitchEntry(TimedPitchEntry.RestPitch,
            entries[^1].ChrononStart + entries[^1].ChrononDuration, E, 0.0, 0)).ToList();
        var placed = BreathPlacement.Place(withRest, wordOf.Append(-1).ToArray(), cadence.Append(false).ToArray(), At72(4.0), At72(6.0), At72(2.0));
        Assert.Equal(new[] { 20, 59 }, BreathsAfter(placed));
    }

    [Fact]
    public void ARestEndsTheStretch_AndTheBreathTimeStartsAgainAfterIt()
    {
        // Eight eighths, a rest, then forty eighths: the time before the rest does not count.
        var (a, wa, ca) = Eighths(8, quarters: Array.Empty<int>());
        var (b, wb, cb) = Eighths(40, quarters: new[] { 11 });
        var entries = a.Append(new TimedPitchEntry(TimedPitchEntry.RestPitch, 0, E, 0.0, 0)).Concat(b).ToList();
        var wordOf = wa.Append(-1).Concat(wb.Select(w => w + 10)).ToArray();
        var cadence = ca.Append(false).Concat(cb).ToArray();
        var placed = BreathPlacement.Place(entries, wordOf, cadence, At72(4.0), At72(10.0), At72(2.0));
        // The first rest is the given one, after note 7; the breath follows the second stretch's note 11.
        Assert.Equal(new[] { 7, 8 + 11 }, BreathsAfter(placed));
    }

    [Fact]
    public void InGeneratedChant_EveryBreathMarkFollowsALongNote()
    {
        var saved = PseudoMetricRhythmAllocator.Parameters;
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.PlaygroundDefault with
        {
            PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 1.0,
        };
        try
        {
            int breaths = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                var root = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile, NodeSeed = seed };
                var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
                var phrase = new PhraseNode(PhraseComponentKind.Intonation);
                foreach (var k in new[] { MelodicSegmentKind.Initium, MelodicSegmentKind.Tenor, MelodicSegmentKind.Body,
                             MelodicSegmentKind.Body, MelodicSegmentKind.Cauda, MelodicSegmentKind.Body, MelodicSegmentKind.Tenor,
                             MelodicSegmentKind.Body, MelodicSegmentKind.Body, MelodicSegmentKind.Cauda, MelodicSegmentKind.Body,
                             MelodicSegmentKind.Body, MelodicSegmentKind.Termination })
                    phrase.Children.Add(new WordNode(k));
                unit.Children.Add(phrase);
                root.Children.Add(unit);
                var units = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed));
                foreach (var output in ChantMelodyGenerator.ProcessAndEmitAll(units, RhythmApproach.PseudoMetric, "b"))
                {
                    // The line with tied pieces joined: lengths, a rest as -1.
                    var line = new List<(bool IsRest, ulong Len)>();
                    bool tie = false;
                    foreach (var ev in output.Events.OrderBy(e => e.AbsoluteStartTime))
                    {
                        if (ev is ZyNote n)
                        {
                            if (tie && line.Count > 0) line[^1] = (false, line[^1].Len + (n.MetricChronons ?? 0));
                            else line.Add((false, n.MetricChronons ?? 0));
                            tie = n.TiedRight;
                        }
                        else if (ev is ZyRest r)
                        {
                            // A rest cut by a bar line is one rest.
                            if (line.Count > 0 && line[^1].IsRest) line[^1] = (true, line[^1].Len + (r.MetricChronons ?? 0));
                            else line.Add((true, r.MetricChronons ?? 0));
                            tie = false;
                        }
                    }
                    for (int i = 0; i < line.Count; i++)
                    {
                        if (!line[i].IsRest || line[i].Len != S) continue;
                        breaths++;
                        Assert.True(i >= 3 && !line[i - 1].IsRest && !line[i - 2].IsRest && !line[i - 3].IsRest,
                            "a breath mark follows a note with two notes before it");
                        ulong written = line[i - 1].Len + S;
                        Assert.True(written >= Q, "the note before a breath is a quarter or more");
                        Assert.True(written > line[i - 2].Len && written > line[i - 3].Len,
                            "the note before a breath is longer than each of the two before it");
                        Assert.True(i + 1 < line.Count && !line[i + 1].IsRest, $"a note follows a breath mark: at {i} of {line.Count}, after it {(i + 1 < line.Count ? (line[i + 1].IsRest ? "a rest of " : "a note of ") + (line[i + 1].Len / (double)E) + " eighths" : "the end")}");
                    }
                }
            }
            Assert.True(breaths > 0, "no breath mark in twelve long phrases");
        }
        finally { PseudoMetricRhythmAllocator.Parameters = saved; }
    }

    [Fact]
    public void ATargetOfNothing_PlacesNoBreath()
    {
        var (entries, wordOf, cadence) = Eighths(40, quarters: new[] { 11 });
        Assert.Equal(entries, BreathPlacement.Place(entries, wordOf, cadence, 0.0, At72(10.0), At72(2.0)));
    }
}

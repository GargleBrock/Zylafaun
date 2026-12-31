using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C180 fourth amendment (2026-12-08, an experiment on a switch): in the plan cut from
/// the given melody, each cadence's tone drawn among the tones whose chord holds the melody's
/// note at the cut, fitted to Palestrina's shares for the mode.
/// </summary>
public class CadenceDegreeDrawTests
{
    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static readonly ModeContext Dorian =
        new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    private static int Degree(int tone) => LineEndingClosePlanner.DegreeIndex(tone, Dorian.Finalis);

    [Fact]
    public void TheTonesACadenceMayStandOnAreTheNoteAndTheRootsOfTheChordsThatHoldIt()
    {
        // D: itself, and G (D is its fifth) in the octave nearest the final; B below it has
        // no perfect fifth in the mode.
        Assert.Equal(new[] { 62, 67 }, CadenceDegreeDraw.Candidates(62, Dorian));
        // The high D: the same G, not the G a fifth under it.
        Assert.Equal(new[] { 74, 67 }, CadenceDegreeDraw.Candidates(74, Dorian));
        // A: itself, F (A is its third), D (A is its fifth).
        Assert.Equal(new[] { 69, 65, 62 }, CadenceDegreeDraw.Candidates(69, Dorian));
        // F: itself, and D (F is its third); B flat below it is not in the mode.
        Assert.Equal(new[] { 65, 62 }, CadenceDegreeDraw.Candidates(65, Dorian));
    }

    [Fact]
    public void TheDrawIsFittedToTheSharesAsFarAsTheNotesAllow()
    {
        // 300 cuts: the melody on D at 170, on F at 75, on A at 55.
        var cuts = Enumerable.Repeat(62, 170).Concat(Enumerable.Repeat(65, 75)).Concat(Enumerable.Repeat(69, 55)).ToList();
        var drawn = CadenceDegreeDraw.Draw(cuts, Dorian, CadenceDegreeDraw.Dorian, seed: 5);
        Assert.Equal(300, drawn.Count);
        for (int i = 0; i < cuts.Count; i++)
            Assert.Contains(drawn[i], CadenceDegreeDraw.Candidates(cuts[i], Dorian));

        var byDegree = drawn.GroupBy(Degree).ToDictionary(g => g.Key, g => g.Count());
        // The fifth stands only under a melody note on the fifth (55 cuts), and his share
        // of it is larger than that: nearly every such note keeps the fifth.
        Assert.InRange(byDegree.GetValueOrDefault(4), 48, 55);
        // The fourth and the third at about his shares of the degrees that can be reached.
        Assert.InRange(byDegree.GetValueOrDefault(3), 8, 45);
        Assert.InRange(byDegree.GetValueOrDefault(2), 6, 45);
        // No degree outside the three chords of each note.
        Assert.Equal(0, byDegree.GetValueOrDefault(1) + byDegree.GetValueOrDefault(5) + byDegree.GetValueOrDefault(6));
        // The final takes the rest, and no longer every cadence under a D or an F.
        Assert.InRange(byDegree.GetValueOrDefault(0), 150, 235);
    }

    [Fact]
    public void ACutThatTakesNoDrawIsLeft_AndTheSameArgumentsGiveTheSameDraw()
    {
        var cuts = new[] { 62, -1, 69, 65, -1, 62 };
        var first = CadenceDegreeDraw.Draw(cuts, Dorian, CadenceDegreeDraw.Dorian, seed: 9);
        Assert.Equal(-1, first[1]);
        Assert.Equal(-1, first[4]);
        Assert.Equal(first, CadenceDegreeDraw.Draw(cuts, Dorian, CadenceDegreeDraw.Dorian, seed: 9));
        Assert.All(CadenceDegreeDraw.Draw(cuts, Dorian, new double[3], seed: 9), tone => Assert.Equal(-1, tone));
    }

    [Fact]
    public void APlagalModeReadsItsAuthenticModesShares_AndEveryTableIsOfSevenDegrees()
    {
        Assert.Same(CadenceDegreeDraw.Dorian, CadenceDegreeDraw.DegreesFor("Hypodorian"));
        Assert.Same(CadenceDegreeDraw.Mixolydian, CadenceDegreeDraw.DegreesFor("Mixolydian"));
        Assert.Same(CadenceDegreeDraw.AllModes, CadenceDegreeDraw.DegreesFor(""));
        foreach (var table in new[] { CadenceDegreeDraw.Dorian, CadenceDegreeDraw.Phrygian, CadenceDegreeDraw.Lydian,
                     CadenceDegreeDraw.Mixolydian, CadenceDegreeDraw.Aeolian, CadenceDegreeDraw.Ionian, CadenceDegreeDraw.AllModes })
        {
            Assert.Equal(7, table.Length);
            Assert.InRange(table.Sum(), 99.0, 101.0);
        }
    }

    /// <summary>A melody of minims moving by step between D4 and D5, 200 notes: every note
    /// on D, F or A is reached by step.</summary>
    private static List<VoiceEvent> Melody()
    {
        int[] scale = { 62, 64, 65, 67, 69, 71, 72, 74 };
        var notes = new List<VoiceEvent>();
        int at = 0;
        uint state = 12345;
        for (int i = 0; i < 200; i++)
        {
            notes.Add(new VoiceEvent(i * (W / 2), W / 2, scale[at]));
            state = state * 1664525u + 1013904223u;
            int step = (state >> 16) % 3 == 0 ? -1 : 1;
            if (at + step < 0 || at + step >= scale.Length) step = -step;
            at += step;
        }
        notes[^1] = notes[^1] with { Pitch = 62 };
        notes[^2] = notes[^2] with { Pitch = 64 };
        return notes;
    }

    [Fact]
    public void WithTheShares_TheSectionsEndWhereTheyDid_AndOnlyTheCadencesInsideThePieceMove()
    {
        var melody = Melody();
        var plain = ChantLedPlanBuilder.BuildBars(melody, Dorian, strict: true);
        var drawn = ChantLedPlanBuilder.BuildBars(melody, Dorian, strict: true, cadenceDegreeShares: CadenceDegreeDraw.Dorian);

        Assert.True(plain.Plan.Points.Count >= 8);
        Assert.Equal(plain.Phrases, drawn.Phrases);
        Assert.Equal(plain.Plan.Points.Count, drawn.Plan.Points.Count);
        Assert.Equal(plain.Plan.Points[^1].CadenceTone, drawn.Plan.Points[^1].CadenceTone);
        int moved = 0;
        for (int k = 0; k < plain.Plan.Points.Count - 1; k++)
        {
            int note = plain.Plan.Points[k].CadenceTone, tone = drawn.Plan.Points[k].CadenceTone;
            Assert.Contains(tone, CadenceDegreeDraw.Candidates(note, Dorian));
            if (tone != note) moved++;
            // The frame's last bar of the section carries the cadence's tone.
            var lastBar = drawn.Events.Last(e => (ulong)e.StartChronons < drawn.Phrases[k].End);
            Assert.Equal(tone, lastBar.Pitch);
        }
        Assert.True(moved > 0);
        // The same melody gives the same plan.
        var again = ChantLedPlanBuilder.BuildBars(melody, Dorian, strict: true, cadenceDegreeShares: CadenceDegreeDraw.Dorian);
        Assert.Equal(drawn.Plan.Points.Select(p => p.CadenceTone), again.Plan.Points.Select(p => p.CadenceTone));
    }

    [Fact]
    public void TheSwitchIsOnAsShipped_InEveryMode()
    {
        // Ruling C222 (2026-12-31), the fitting of all Palestrina's values together: on (it was off).
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
            Assert.True(ByLengthPitchTogetherWritingSettings.ShippedFor(mode).CadenceDegreeDrawnByMode);
    }
}

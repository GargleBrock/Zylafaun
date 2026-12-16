using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C160 (2026-11-30): the table of completable notes. Each test makes a table for a
/// small case whose answer can be worked out by hand.
/// </summary>
public class CompletableNoteTableTests
{
    private const long Whole = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private const long Crotchet = Whole / 4;

    private static readonly int[][] Lengths =
    {
        new[] { 1, 2, 3, 4, 6, 8 }, new[] { 1 }, new[] { 1, 2, 3, 4 }, new[] { 1 },
    };

    private static CompletableNoteTable Table(int bars, IEnumerable<(int Bar, int Pitch)> standingSemibreves, params int[][] voices)
    {
        int count = bars * 4;
        var notes = standingSemibreves
            .Select(n => new CompletableNoteTable.StandingNote(n.Bar * Whole, (n.Bar + 1) * Whole, n.Pitch)).ToList();
        return CompletableNoteTable.Build(new CompletableNoteTable.Input
        {
            Start = 0, Crotchet = Crotchet,
            PlaceInBar = Enumerable.Range(0, count).Select(k => k % 4).ToArray(),
            NoHoldInto = new bool[count],
            Standing = notes.Count > 0
                ? new List<IReadOnlyList<CompletableNoteTable.StandingNote>> { notes }
                : new List<IReadOnlyList<CompletableNoteTable.StandingNote>>(),
            Pitches = voices,
            Free = voices.Select(_ => Enumerable.Repeat(true, count).ToArray()).ToArray(),
            LengthsByPlace = Lengths,
        });
    }

    [Fact]
    public void AVoiceWithConsonantNotesInReach_CanBeCompleted()
    {
        // The standing line: C4 then D4, a semibreve each. The voice: the white keys G4 to G5.
        var table = Table(2, new[] { (0, 60), (1, 62) }, new[] { 67, 69, 71, 72, 74, 76, 77, 79 });
        Assert.Equal(0, table.FewestFromTheStart);
        Assert.Empty(table.PlacesWithoutANote());
    }

    [Fact]
    public void WhereNoNoteIsConsonant_TheTableCountsAndNamesThePlaces()
    {
        // The voice has D5 alone. Against C4 (bar 1) it is a ninth; against F4 (bar 2) a sixth.
        var table = Table(2, new[] { (0, 60), (1, 65) }, new[] { 74 });
        Assert.Equal(4, table.FewestFromTheStart);
        var places = table.PlacesWithoutANote();
        Assert.Equal(new[] { 0, 1, 2, 3 }, places.Select(p => p.Crotchet).ToArray());
        Assert.All(places, p => Assert.Equal(0, p.Voice));
    }

    [Fact]
    public void ANoteThatLeadsOnlyIntoParallelFifths_LeavesACrotchetWithoutANote()
    {
        // The standing line: C3 then D3. The voice has G4 and A4. In bar 2 only A4 stands over D3
        // (G4 is a fourth over the lowest note). G4 held the whole of bar 1 could go on only to
        // A4 with the standing line moving C3 to D3: a fifth to a fifth, refused. G4 for a minim
        // can go to A4 on the bar's middle while C3 holds, and A4 held on into bar 2.
        var table = Table(2, new[] { (0, 48), (1, 50) }, new[] { 67, 69 });
        var allowed = new List<(int Pitch, int Crotchets, int Fewest)>();
        table.NotesTheTableAllows(0, 0, -1, table.NoneState(1), allowed);
        Assert.True(allowed.Single(a => a.Pitch == 67 && a.Crotchets == 4).Fewest > 0);
        Assert.Equal(0, allowed.Single(a => a.Pitch == 67 && a.Crotchets == 2).Fewest);
        Assert.Equal(0, allowed.Single(a => a.Pitch == 69 && a.Crotchets == 8).Fewest);
        Assert.Equal(0, table.FewestFromTheStart);
    }

    [Fact]
    public void TwoVoicesTogether_TheLowerVoiceMakesTheUpperVoicesFourthConsonant()
    {
        // The standing line holds C4 for two bars. The upper voice has F4 alone: a fourth over
        // C4, dissonant while C4 is the lowest note. With a lower voice that can sing F3 or A3
        // under them the fourth stands; without one it does not.
        var alone = Table(2, new[] { (0, 60), (1, 60) }, new[] { 65 });
        Assert.Equal(8, alone.FewestFromTheStart);
        var together = Table(2, new[] { (0, 60), (1, 60) }, new[] { 65 }, new[] { 53, 57 });
        Assert.Equal(0, together.FewestFromTheStart);
        // The state after the upper voice has struck F4 for the whole bar and the lower voice
        // F3 for the whole bar: both can be completed.
        Assert.Equal(0, together.FewestFrom(1, 0, together.StateOf(0, 65, 3), together.StateOf(1, 53, 3)));
    }

    [Fact]
    public void AStandingPassingCrotchet_MayBeDissonantUnderAHeldNote()
    {
        // The standing line: C4 a dotted minim, D4 a crotchet on the bar's fourth crotchet, E4
        // a semibreve. D4 is off the minim grid, reached and left by step upward: a passing
        // note. The voice has G4 alone: a fifth over C4, then a fourth over D4 (dissonant with
        // the lowest note, licensed as passing), then a third over E4.
        var notes = new List<CompletableNoteTable.StandingNote>
        {
            new(0, 3 * Crotchet, 60), new(3 * Crotchet, Whole, 62), new(Whole, 2 * Whole, 64),
        };
        var table = CompletableNoteTable.Build(new CompletableNoteTable.Input
        {
            Start = 0, Crotchet = Crotchet,
            PlaceInBar = Enumerable.Range(0, 8).Select(k => k % 4).ToArray(),
            NoHoldInto = new bool[8],
            Standing = new List<IReadOnlyList<CompletableNoteTable.StandingNote>> { notes },
            Pitches = new[] { new[] { 67 } },
            Free = new[] { Enumerable.Repeat(true, 8).ToArray() },
            LengthsByPlace = Lengths,
        });
        Assert.Equal(0, table.FewestFromTheStart);
        var allowed = new List<(int Pitch, int Crotchets, int Fewest)>();
        table.NotesTheTableAllows(0, 0, -1, table.NoneState(1), allowed);
        Assert.Contains(allowed, a => a.Pitch == 67 && a.Crotchets == 8 && a.Fewest == 0);
    }
}

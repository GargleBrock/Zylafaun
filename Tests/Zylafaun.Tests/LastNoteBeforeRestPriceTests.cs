using System.Collections.Generic;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Other = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.JointVoiceSearchEngine.Other;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C178 (2026-12-07, an experiment on a switch): the price on the note a voice ends on
/// before a rest of whole bars, in bits of a table fitted to Palestrina's movements.
/// </summary>
public class LastNoteBeforeRestPriceTests
{
    private const int D3 = 50, E3 = 52, F3 = 53, A3 = 57, B3 = 59, C4 = 60, Cs4 = 61, D4 = 62, E4 = 64, F4 = 65, A4 = 69;

    private static Other Voice(int pitch, int? prev, bool attacks) =>
        new(pitch, prev, null, 0, true, 1, true, attacks);

    // Degrees 10 to 16 bits, moves 100 to 108 (top), 200 to 208 (inner), 300 to 308 (lowest),
    // the sixth 1,000, the close -5,000: every term can be read from the sum.
    private static readonly LastNoteBeforeRestTable Table = new(
        new double[] { 10, 11, 12, 13, 14, 15, 16 },
        new[]
        {
            new double[] { 100, 101, 102, 103, 104, 105, 106, 107, 108 },
            new double[] { 200, 201, 202, 203, 204, 205, 206, 207, 208 },
            new double[] { 300, 301, 302, 303, 304, 305, 306, 307, 308 },
        },
        SixthOverLowestBits: 1000,
        CloseBits: -5000);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 1)]
    [InlineData(1, 1)]      // the Phrygian second
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    [InlineData(6, 3)]      // the tritone, counted with the fourth
    [InlineData(7, 4)]
    [InlineData(9, 5)]
    [InlineData(10, 6)]
    [InlineData(-1, 6)]     // the leading note under the final
    [InlineData(-5, 4)]     // the fifth, an octave lower
    [InlineData(19, 4)]
    public void TheDegreeIsReadAboveTheFinalInAnyOctave(int semitones, int degree)
        => Assert.Equal(degree, LastNoteBeforeRestTable.DegreeIndex(semitones));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 1)]
    [InlineData(-1, 2)]
    [InlineData(4, 3)]
    [InlineData(-3, 4)]
    [InlineData(7, 5)]
    [InlineData(-5, 6)]
    [InlineData(12, 7)]
    [InlineData(-8, 8)]
    public void TheMoveIsReadByItsSizeAndDirection(int semitones, int move)
        => Assert.Equal(move, LastNoteBeforeRestTable.MoveIndex(semitones));

    [Fact]
    public void TheLastNotePaysItsDegreeAndItsMove()
    {
        // The top voice steps down from E4 onto D4, the final, over a bass on D3.
        var others = new List<Other> { Voice(D3, D3, false) };
        Assert.Equal(10 + 102, JointVoiceSearchEngine.OwnLastNoteBits(Table, 0, D3, D4, E4, others));
        // The lowest voice leaps up a fourth onto A3, the fifth, under a D4.
        Assert.Equal(14 + 305, JointVoiceSearchEngine.OwnLastNoteBits(Table, 2, D3, A3, E3, new List<Other> { Voice(D4, D4, false) }));
    }

    [Fact]
    public void AVoiceWithNoNoteBeforePaysItsDegreeOnly()
        => Assert.Equal(12, JointVoiceSearchEngine.OwnLastNoteBits(Table, 1, D3, F4, null, new List<Other>()));

    [Fact]
    public void ASixthOverTheLowestNotePays()
    {
        // An inner voice steps up onto D4 over a bass on F3: a sixth over the lowest note.
        var others = new List<Other> { Voice(F3, F3, false), Voice(A4, A4, false) };
        Assert.Equal(10 + 201 + 1000, JointVoiceSearchEngine.OwnLastNoteBits(Table, 1, D3, D4, C4, others));
        // Over a bass on D3 the same note is an octave over the lowest: no such price.
        Assert.Equal(10 + 201, JointVoiceSearchEngine.OwnLastNoteBits(Table, 1, D3, D4, C4, new List<Other> { Voice(D3, D3, false) }));
    }

    [Fact]
    public void ACloseWithAnotherVoiceIsPreferred()
    {
        // The voice steps down E4 to D4 while another rises C sharp 4 to D4 at that moment.
        var closing = new List<Other> { Voice(D4, Cs4, true) };
        Assert.Equal(10 + 102 - 5000, JointVoiceSearchEngine.OwnLastNoteBits(Table, 0, D3, D4, E4, closing));
        // The other voice an octave lower closes as well.
        Assert.Equal(10 + 102 - 5000, JointVoiceSearchEngine.OwnLastNoteBits(Table, 0, D3, D4, E4, new List<Other> { Voice(D3, 49, true) }));
    }

    [Fact]
    public void NoClose_WhereTheOtherVoiceHoldsOrComesFromTheSameSideOrByLeap()
    {
        Assert.False(JointVoiceSearchEngine.MakeAClose(D4, E4, Voice(D4, Cs4, false)));     // it holds its note
        Assert.False(JointVoiceSearchEngine.MakeAClose(D4, E4, Voice(D4, E4, true)));       // both step down
        Assert.False(JointVoiceSearchEngine.MakeAClose(D4, E4, Voice(D4, A3, true)));       // it leaps
        Assert.False(JointVoiceSearchEngine.MakeAClose(D4, A4, Voice(D4, Cs4, true)));      // the voice itself leaps
        Assert.False(JointVoiceSearchEngine.MakeAClose(D4, E4, Voice(F4, E4, true)));       // another pitch name
        Assert.False(JointVoiceSearchEngine.MakeAClose(D4, null, Voice(D4, Cs4, true)));    // no note before
        Assert.True(JointVoiceSearchEngine.MakeAClose(D4, Cs4, Voice(D4, E4, true)));       // rising against a falling voice
    }

    [Fact]
    public void TheLastNoteButOnePaysTheBestLastNoteItCanGoOnTo()
    {
        var dorian = new ModeContext(D3, System.Collections.Immutable.ImmutableArray.Create(2, 4, 5, 7, 9, 11, 0));
        // From E4 in the top voice: staying on E (degree 2, the same note) costs 11 + 100,
        // stepping down to D 10 + 102, stepping up to F 12 + 101: the least is 111.
        Assert.Equal(111, JointVoiceSearchEngine.BestLastNoteBitsFrom(Table, 0, dorian, E4));
        // Where the step down is the cheap move, the best ending from E4 is the final.
        var stepDown = Table with
        {
            ApproachBits = new[]
            {
                new double[] { 100, 101, 0, 103, 104, 105, 106, 107, 108 },
                Table.ApproachBits[1], Table.ApproachBits[2],
            },
        };
        Assert.Equal(10, JointVoiceSearchEngine.BestLastNoteBitsFrom(stepDown, 0, dorian, E4));
        // From F4 the step down reaches E, degree 2: 11.
        Assert.Equal(11, JointVoiceSearchEngine.BestLastNoteBitsFrom(stepDown, 0, dorian, F4));
        // Only tones of the mode are counted: from G4 the step down reaches F (degree 3: 12),
        // not F sharp.
        Assert.Equal(12, JointVoiceSearchEngine.BestLastNoteBitsFrom(stepDown, 0, dorian, 67));
    }

    [Fact]
    public void AVoiceIsReadyToClose_AStepFromTheOtherVoicesArrivalOnTheOtherSide()
    {
        // The other voice falls E4 to D4: a voice on C4 or C sharp 4 (any octave) can rise onto D.
        Assert.True(JointVoiceSearchEngine.ReadyToClose(C4, E4, D4));
        Assert.True(JointVoiceSearchEngine.ReadyToClose(Cs4, E4, D4));
        Assert.True(JointVoiceSearchEngine.ReadyToClose(C4 - 12, E4, D4));
        Assert.False(JointVoiceSearchEngine.ReadyToClose(E4, E4, D4));      // the same side
        Assert.False(JointVoiceSearchEngine.ReadyToClose(B3, E4, D4));      // a third under it
        // The other voice rises C4 to D4: a voice on E4 can fall onto D.
        Assert.True(JointVoiceSearchEngine.ReadyToClose(E4, C4, D4));
        Assert.False(JointVoiceSearchEngine.ReadyToClose(C4, C4, D4));
        // The other voice leaps or holds: no close to prepare.
        Assert.False(JointVoiceSearchEngine.ReadyToClose(C4, A4, D4));
        Assert.False(JointVoiceSearchEngine.ReadyToClose(C4, D4, D4));
    }

    [Fact]
    public void AnotherVoicePaysForGoingASixthUnderAVoicesLastNote_AndIsPreferredForClosingWithIt()
    {
        // The alto's last note D4 begins now; it came down from E4.
        var last = Voice(D4, E4, true);
        // The bass takes F3 under everything: the alto's D4 stands a sixth over it.
        Assert.Equal(1000, JointVoiceSearchEngine.BitsOnAnothersLastNote(Table, F3, F3, last, new List<Other> { last }));
        // Not where a lower note already sounds.
        Assert.Equal(0, JointVoiceSearchEngine.BitsOnAnothersLastNote(Table, F3, F3, last, new List<Other> { last, Voice(D3, D3, false) }));
        // The tenor rises C4 to D4 against it: the close.
        Assert.Equal(-5000, JointVoiceSearchEngine.BitsOnAnothersLastNote(Table, D4, C4, last, new List<Other> { last, Voice(D3, D3, false) }));
    }

    [Fact]
    public void EachModeReadsItsOwnDegrees_APlagalModeItsAuthenticModes()
    {
        Assert.Same(LastNoteBeforeRestFit.Phrygian, LastNoteBeforeRestFit.For("Phrygian").DegreeBits);
        Assert.Same(LastNoteBeforeRestFit.Phrygian, LastNoteBeforeRestFit.For("Hypophrygian").DegreeBits);
        Assert.Same(LastNoteBeforeRestFit.Ionian, LastNoteBeforeRestFit.For("Hypoionian").DegreeBits);
        Assert.Same(LastNoteBeforeRestFit.AllModes, LastNoteBeforeRestFit.For("").DegreeBits);
        var table = LastNoteBeforeRestFit.For("Dorian");
        Assert.Equal(7, table.DegreeBits.Length);
        Assert.Equal(3, table.ApproachBits.Length);
        Assert.All(table.ApproachBits, row => Assert.Equal(9, row.Length));
        // The note before the last: a crotchet, a minim, a dotted minim, a semibreve; the
        // long note is the one made likelier.
        Assert.Equal(4, table.NoteBeforeLastLengthFactors!.Length);
        Assert.True(table.NoteBeforeLastLengthFactors[3] > 1 && table.NoteBeforeLastLengthFactors[0] < 1);
    }

    [Fact]
    public void ThePriceIsOffAsShipped_AndReachesTheSearchWithItsModesTableWhenSet()
    {
        var shipped = ByLengthPitchTogetherWritingSettings.For(PolyphonyMode.Phrygian, ModeAmbitus.Plagal);
        Assert.Equal(0, shipped.LastNoteBeforeARestPricePerBit);
        using (ByLengthPitchTogetherWriting.PutInForce(shipped))
        {
            Assert.Equal(0, JointVoiceSearchEngine.ProbeLastNotePricePerBit);
            Assert.Null(JointVoiceSearchEngine.ProbeLastNoteTable);
        }
        using (ByLengthPitchTogetherWriting.PutInForce(shipped with { LastNoteBeforeARestPricePerBit = 250 }))
        {
            Assert.Equal(250, JointVoiceSearchEngine.ProbeLastNotePricePerBit);
            Assert.Same(LastNoteBeforeRestFit.Phrygian, JointVoiceSearchEngine.ProbeLastNoteTable!.DegreeBits);
        }
        Assert.Equal(0, JointVoiceSearchEngine.ProbeLastNotePricePerBit);
        Assert.Null(JointVoiceSearchEngine.ProbeLastNoteTable);
    }
}

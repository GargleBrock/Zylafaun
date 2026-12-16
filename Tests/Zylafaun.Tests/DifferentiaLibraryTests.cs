using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Tests;

public class DifferentiaLibraryTests
{
    // ─────────────────────── GetById ───────────────────────

    [Theory]
    [InlineData("I.a", 1, "A4")]
    [InlineData("II.f", 2, "F4")]
    [InlineData("III.E", 3, "E4")]
    [InlineData("IV.g", 4, "G4")]
    [InlineData("V.a", 5, "A3")]
    [InlineData("VI.f", 6, "F4")]
    [InlineData("VII.d", 7, "D4")]
    [InlineData("VIII.c", 8, "C5")]
    public void GetById_ReturnsExpectedEntry(string id, int mode, string ending)
    {
        var entry = DifferentiaLibrary.GetById(id);

        Assert.NotNull(entry);
        Assert.Equal(id, entry!.Id);
        Assert.Equal(mode, entry.Mode);
        Assert.Equal(ending, entry.EndingPitch);
    }

    [Fact]
    public void GetById_UnknownId_ReturnsNull()
    {
        Assert.Null(DifferentiaLibrary.GetById("nope"));
    }

    // ───────────────── degree ↔ pitch round-trip ─────────────────

    [Theory]
    [InlineData(1, "D4")] // Dorian finalis
    [InlineData(2, "D4")]
    [InlineData(3, "E4")] // Phrygian finalis
    [InlineData(4, "E4")]
    [InlineData(5, "F3")] // Lydian finalis
    [InlineData(6, "F4")]
    [InlineData(7, "G3")] // Mixolydian finalis
    [InlineData(8, "G4")]
    public void DegreeToPitchName_FinalisIsModeFinalis(int mode, string expected)
    {
        Assert.Equal(expected, DifferentiaLibrary.DegreeToPitchName(0, mode));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void DegreeToPitchName_RoundTripsThroughOrdinal(int mode)
    {
        // Round-trip every degree from -3..+10 so both negative and
        // multi-octave spans are covered.
        string? finalisName = DifferentiaLibrary.DegreeToPitchName(0, mode);
        Assert.NotNull(finalisName);
        int finalisOrdinal = DifferentiaLibrary.PitchNameToOrdinal(finalisName!);
        Assert.True(finalisOrdinal >= 0);

        for (int degree = -3; degree <= 10; degree++)
        {
            string? name = DifferentiaLibrary.DegreeToPitchName(degree, mode);
            Assert.NotNull(name);

            int ordinal = DifferentiaLibrary.PitchNameToOrdinal(name!);
            Assert.Equal(degree, ordinal - finalisOrdinal);
        }
    }

    [Theory]
    [InlineData("D4", "D4")]
    [InlineData("A3", "A3")]
    [InlineData("C5", "C5")]
    [InlineData("Bb4", "B4")]    // accidental ignored at diatonic ordinal level
    [InlineData("F#3", "F3")]
    public void PitchNameToOrdinal_AcceptsAccidentals(string input, string equivalentDiatonic)
    {
        int a = DifferentiaLibrary.PitchNameToOrdinal(input);
        int b = DifferentiaLibrary.PitchNameToOrdinal(equivalentDiatonic);
        Assert.True(a >= 0);
        Assert.Equal(b, a);
    }

    [Theory]
    [InlineData("")]
    [InlineData("H4")]
    [InlineData("X")]
    [InlineData(null)]
    public void PitchNameToOrdinal_RejectsGarbage(string? input)
    {
        Assert.Equal(-1, DifferentiaLibrary.PitchNameToOrdinal(input));
    }

    // ─────────────────── SelectForConjunction ───────────────────

    [Theory]
    // Mode I antiphon openings — closest Dorian ending should win.
    [InlineData(1, "A4", "I.a")]
    [InlineData(1, "G4", "I.g")]
    [InlineData(1, "F4", "I.f")]
    [InlineData(1, "E4", "I.e")]
    [InlineData(1, "D4", "I.D")]
    // Mode III openings around the Phrygian ambitus.
    [InlineData(3, "A4", "III.a")]
    [InlineData(3, "E4", "III.E")]
    // Mode VII (corrected Mixolydian, finalis G3) — endings cluster A3..D4.
    [InlineData(7, "A3", "VII.a")]
    [InlineData(7, "D4", "VII.d")]
    // Mode VIII openings around the Hypomixolydian ambitus.
    [InlineData(8, "C5", "VIII.c")]
    [InlineData(8, "G4", "VIII.G")]
    public void SelectForConjunction_PicksClosestEnding(
        int mode, string opening, string expectedId)
    {
        var entry = DifferentiaLibrary.SelectForConjunction(mode, opening);

        Assert.NotNull(entry);
        Assert.Equal(expectedId, entry!.Id);
        Assert.Equal(mode, entry.Mode);
    }

    [Fact]
    public void SelectForConjunction_UnknownMode_ReturnsNull()
    {
        Assert.Null(DifferentiaLibrary.SelectForConjunction(99, "D4"));
    }

    [Fact]
    public void SelectForConjunction_UnparseableOpening_ReturnsNull()
    {
        Assert.Null(DifferentiaLibrary.SelectForConjunction(1, "???"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void SelectForConjunction_AlwaysReturnsEntryOfRequestedMode(int mode)
    {
        // Sweep a wide opening range and confirm the selector never
        // returns an entry from another mode.
        foreach (string opening in new[] { "C3", "D4", "E4", "F4", "G4", "A4", "B4", "C5", "D5" })
        {
            var entry = DifferentiaLibrary.SelectForConjunction(mode, opening);
            Assert.NotNull(entry);
            Assert.Equal(mode, entry!.Mode);
        }
    }
}

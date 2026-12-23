using Xunit;
using Zylafaun.Services.Analysis.Harmony;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// His order of 2026-12-22 ("show the chord name and inversion name on the chord cursor card"),
/// and the part of D101's first amendment built that day on a switch that is off: the chord's
/// name read from the row of the selected root (D598 second amendment).
/// </summary>
public class ChordNameAndInversionTests
{
    private static HarmonicAnalyzer Analyze(params int[] pitches)
    {
        HarmonicAnalysisService.EnsureInitialized();
        return HarmonicAnalysisService.Analyze(pitches, HarmonicAnalysisToGrandStaff.FlatChromaticSpelling(pitches));
    }

    [Theory]
    [InlineData(new[] { 60, 64, 67 }, "root position")]          // C E G
    [InlineData(new[] { 64, 67, 72 }, "first inversion")]        // E G C
    [InlineData(new[] { 67, 72, 76 }, "second inversion")]       // G C E
    [InlineData(new[] { 60, 64, 67, 70 }, "root position")]      // C E G Bb
    [InlineData(new[] { 58, 60, 64, 67 }, "third inversion")]    // Bb C E G
    [InlineData(new[] { 52, 60, 64, 67 }, "first inversion")]    // E lowest, C doubled above
    public void TheInversionIsNamedFromTheLowestSoundingNote(int[] pitches, string expected)
        => Assert.Equal(expected, HarmonicAnalysisReadouts.InversionName(Analyze(pitches)));

    [Theory]
    [InlineData(new[] { 60, 67 })]      // a fifth
    [InlineData(new[] { 64, 72 })]      // a sixth
    [InlineData(new[] { 60, 72 })]      // the octave
    public void AnIntervalHasNoInversionName(int[] pitches)
        => Assert.Equal(string.Empty, HarmonicAnalysisReadouts.InversionName(Analyze(pitches)));

    /// <summary>D101 second amendment, his rule and his three confirmed readings: the sounding
    /// note names in the order of the stacked-thirds row give the stacked-thirds reading (root
    /// and name); any other order gives the Hindemith root with the name built on it.</summary>
    [Theory]
    [InlineData(new[] { 59, 62, 65, 69 }, 11, "Half Diminished Seventh")]       // B D F A
    [InlineData(new[] { 47, 62, 65, 81 }, 11, "Half Diminished Seventh")]       // B2 D4 F4 A5: the spacing does not matter
    [InlineData(new[] { 59, 62, 65, 69, 71 }, 11, "Half Diminished Seventh")]   // B D F A B: a doubled note counts once, at its lowest place
    [InlineData(new[] { 62, 65, 69, 71 }, 2, "Minor Thirteenth")]               // D F A B
    [InlineData(new[] { 65, 69, 71, 74 }, 2, "Minor Thirteenth")]               // F A B D
    [InlineData(new[] { 57, 60, 64, 67 }, 9, "Minor Seventh")]                  // A C E G
    [InlineData(new[] { 60, 64, 67, 69 }, 0, "Major Thirteenth")]               // C E G A
    [InlineData(new[] { 64, 72, 74 }, 0, "Major ninth")]                        // E C D: check 263, measure 14 beat 4
    public void TheOrderOfTheNotesChoosesTheReading(int[] pitches, int rootPitchClass, string name)
    {
        var an = Analyze(pitches);
        Assert.Equal(rootPitchClass, an.RootMidiValue % 12);
        Assert.Equal(name, an.ChordName);
    }

    /// <summary>The session's choice with the amendment: the tension still reads the Hindemith
    /// root, so the rule changes no tension value (the counterpoint search reads tension).</summary>
    [Theory]
    [InlineData(new[] { 59, 62, 65, 69 })]
    [InlineData(new[] { 57, 60, 64, 67 })]
    [InlineData(new[] { 60, 64, 67, 69 })]
    [InlineData(new[] { 64, 72, 74 })]
    [InlineData(new[] { 56, 59, 62, 65, 69 })]
    public void TheRuleChangesNoTensionValue(int[] pitches)
    {
        bool before = HarmonicAnalyzer.NoteOrderChoosesTheReading;
        try
        {
            HarmonicAnalyzer.NoteOrderChoosesTheReading = true;
            double with = Analyze(pitches).TotalTension;
            HarmonicAnalyzer.NoteOrderChoosesTheReading = false;
            Assert.Equal(Analyze(pitches).TotalTension, with);
        }
        finally { HarmonicAnalyzer.NoteOrderChoosesTheReading = before; }
    }

    [Fact]
    public void TheRuleIsOn()
        => Assert.True(HarmonicAnalyzer.NoteOrderChoosesTheReading);
}

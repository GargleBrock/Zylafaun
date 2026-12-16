using System;
using Xunit;
using Zylafaun.Services.Tuning;

namespace Zylafaun.Tests;

/// <summary>
/// Reading the two Scala file formats: the scale file (.scl), which states the
/// intervals, and the keyboard mapping file (.kbm), which states which key sounds
/// which degree and what frequency anchors the result.
/// </summary>
public class ScalaScaleParsingTests
{
    private const string QuarterCommaMeantone = """
        ! meanquar.scl
        !
        1/4-comma meantone scale. Pietro Aaron's temperament (1523)
         12
        !
         76.04900
         193.15686
         310.26471
         386.31371
         503.42157
         579.47057
         696.57843
         772.62742
         889.73529
         1006.84314
         1082.89214
         2/1
        """;

    [Fact]
    public void ReadsTheDescription_TheCount_AndEveryDegree()
    {
        var scale = ScalaScale.ParseText(QuarterCommaMeantone);

        Assert.Equal("1/4-comma meantone scale. Pietro Aaron's temperament (1523)", scale.Description);
        Assert.Equal(12, scale.DegreeCount);
        Assert.Equal(76.049, scale.CentsForDegree(1), 6);
        Assert.Equal(1200.0, scale.PeriodCents, 9);
    }

    [Fact]
    public void DegreeZero_IsTheImplicitUnison_AndIsNotAFileLine()
    {
        var scale = ScalaScale.ParseText(QuarterCommaMeantone);

        Assert.Equal(0.0, scale.CentsForDegree(0));
        // 12 file lines, and degree 12 is the last of them — not a 13th line.
        Assert.Equal(12, scale.Degrees.Count);
        Assert.Equal(1200.0, scale.CentsForDegree(12), 9);
        Assert.Throws<ArgumentOutOfRangeException>(() => scale.CentsForDegree(13));
    }

    [Fact]
    public void APeriodMakesItCents_AndItsAbsenceMakesItARatio()
    {
        // The format's rule, and the one that silently ruins a tuning if got wrong:
        // "2" is the ratio 2/1, an octave; "2.0" is two cents.
        var asRatio = ScalaScale.ParseText("test\n1\n2\n");
        Assert.Equal(1200.0, asRatio.CentsForDegree(1), 9);
        Assert.True(asRatio.Degrees[0].IsRatio);

        var asCents = ScalaScale.ParseText("test\n1\n2.0\n");
        Assert.Equal(2.0, asCents.CentsForDegree(1), 9);
        Assert.False(asCents.Degrees[0].IsRatio);
    }

    [Fact]
    public void RatiosBecomeCents_AndKeepTheirWrittenForm()
    {
        var scale = ScalaScale.ParseText("just intervals\n3\n9/8\n5/4\n3/2\n");

        Assert.Equal(203.910, scale.CentsForDegree(1), 3);
        Assert.Equal(386.314, scale.CentsForDegree(2), 3);
        Assert.Equal(701.955, scale.CentsForDegree(3), 3);
        Assert.Equal(5, scale.Degrees[1].RatioNumerator);
        Assert.Equal(4, scale.Degrees[1].RatioDenominator);
        Assert.Equal("5/4", scale.Degrees[1].SourceText);
    }

    [Fact]
    public void CommentsAreSkipped_AndTrailingTextOnAValueLineIsIgnored()
    {
        var scale = ScalaScale.ParseText("""
            ! a comment before the description does not become the description
            with comments
            ! and one before the count
            2
            ! and one among the pitches
             700.0   this trailing prose is not part of the value
             2/1     the octave
            """);

        Assert.Equal("with comments", scale.Description);
        Assert.Equal(2, scale.DegreeCount);
        Assert.Equal(700.0, scale.CentsForDegree(1), 9);
        Assert.Equal(1200.0, scale.CentsForDegree(2), 9);
    }

    [Fact]
    public void ABlankDescriptionLineIsTheDescription_NotSomethingToSkipPast()
    {
        // A blank line is not a comment. If it were skipped, the count would be read
        // as the description and the first pitch as the count.
        var scale = ScalaScale.ParseText("!name.scl\n\n1\n2/1\n");

        Assert.Equal(string.Empty, scale.Description);
        Assert.Equal(1, scale.DegreeCount);
        Assert.Equal(1200.0, scale.CentsForDegree(1), 9);
    }

    [Fact]
    public void ANoteCountOfZeroIsAScaleOfOnePitch()
    {
        var scale = ScalaScale.ParseText("trivial\n0\n");

        Assert.Equal(0, scale.DegreeCount);
        Assert.Equal(0.0, scale.PeriodCents);
    }

    [Theory]
    [InlineData("desc\nnot a number\n", "note count")]
    [InlineData("desc\n3\n100.0\n200.0\n", "declares 3")]
    [InlineData("desc\n1\n3/0\n", "greater than zero")]
    [InlineData("desc\n1\n-3/2\n", "greater than zero")]
    [InlineData("desc\n1\nnonsense\n", "neither a cents value nor a ratio")]
    public void AMalformedFileSaysWhatIsWrongWithIt(string text, string expectedFragment)
    {
        var error = Assert.Throws<ScalaFormatException>(() => ScalaScale.ParseText(text, @"C:\scales\broken.scl"));

        Assert.Contains(expectedFragment, error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("broken.scl", error.Message);
    }

    [Fact]
    public void AnEmptyFileIsRejected()
    {
        Assert.Throws<ScalaFormatException>(() => ScalaScale.ParseText(string.Empty));
    }
}

public class ScalaKeyboardMappingParsingTests
{
    private const string TwelveKeyMapping = """
        ! 12-key mapping
        !
        ! Size of map:
        12
        ! First MIDI note to retune:
        0
        ! Last MIDI note to retune:
        127
        ! Middle note:
        60
        ! Reference note:
        69
        ! Reference frequency:
        440.0
        ! Formal octave degree:
        12
        ! Mapping:
        0
        1
        2
        3
        4
        5
        6
        7
        8
        9
        10
        11
        """;

    [Fact]
    public void ReadsAllSevenHeaderValuesAndThePattern()
    {
        var mapping = ScalaKeyboardMapping.ParseText(TwelveKeyMapping);

        Assert.Equal(12, mapping.MapSize);
        Assert.Equal(0, mapping.FirstMidiNote);
        Assert.Equal(127, mapping.LastMidiNote);
        Assert.Equal(60, mapping.MiddleNote);
        Assert.Equal(69, mapping.ReferenceNote);
        Assert.Equal(440.0, mapping.ReferenceFrequencyHz, 9);
        Assert.Equal(12, mapping.FormalOctaveDegree);
        Assert.Equal(12, mapping.Entries.Count);
        Assert.Equal(0, mapping.Entries[0]);
        Assert.Equal(11, mapping.Entries[11]);
        Assert.False(mapping.IsLinearMapping);
    }

    [Fact]
    public void AnXEntryIsAKeyThatSoundsNothing()
    {
        var mapping = ScalaKeyboardMapping.ParseText("7\n0\n127\n60\n69\n440.0\n7\n0\nx\n1\nX\n2\n3\n4\n");

        Assert.Equal(7, mapping.MapSize);
        Assert.Equal(0, mapping.Entries[0]);
        Assert.Null(mapping.Entries[1]);
        Assert.Equal(1, mapping.Entries[2]);
        Assert.Null(mapping.Entries[3]);   // upper case x reads the same
        Assert.Equal(4, mapping.Entries[6]);
    }

    [Fact]
    public void TrailingUnmappedKeysMayBeLeftOutOfTheFile()
    {
        // The format allows a file to stop early; the keys it never mentions are
        // unmapped, not an error.
        var mapping = ScalaKeyboardMapping.ParseText("5\n0\n127\n60\n69\n440.0\n5\n0\n1\n");

        Assert.Equal(5, mapping.Entries.Count);
        Assert.Equal(0, mapping.Entries[0]);
        Assert.Equal(1, mapping.Entries[1]);
        Assert.Null(mapping.Entries[2]);
        Assert.Null(mapping.Entries[4]);
    }

    [Fact]
    public void ASizeOfZeroIsTheLinearMapping_AndCarriesNoPatternLines()
    {
        var mapping = ScalaKeyboardMapping.ParseText("0\n0\n127\n60\n69\n440.0\n0\n");

        Assert.True(mapping.IsLinearMapping);
        Assert.Empty(mapping.Entries);

        // It gains its size from the scale it is used with, not from the file.
        var resolved = mapping.ResolveAgainst(ScalaScale.EqualDivisionsOfTheOctave(19));
        Assert.False(resolved.IsLinearMapping);
        Assert.Equal(19, resolved.MapSize);
        Assert.Equal(19, resolved.FormalOctaveDegree);
        Assert.Equal(0, resolved.Entries[0]);
        Assert.Equal(18, resolved.Entries[18]);
    }

    [Fact]
    public void TheDefaultMappingIsLinearFromKey60WithKey69At440()
    {
        var mapping = ScalaKeyboardMapping.Linear();

        Assert.True(mapping.IsLinearMapping);
        Assert.Equal(60, mapping.MiddleNote);
        Assert.Equal(69, mapping.ReferenceNote);
        Assert.Equal(440.0, mapping.ReferenceFrequencyHz, 9);
        Assert.Equal(0, mapping.FirstMidiNote);
        Assert.Equal(127, mapping.LastMidiNote);
    }

    [Theory]
    [InlineData("12\n0\n127\n60\n69\n440.0\n", "formal octave degree")]
    [InlineData("12\n0\n127\n60\n69\n", "reference frequency")]
    [InlineData("12\n0\n127\n60\n69\nnot-a-frequency\n12\n", "reference frequency")]
    [InlineData("12\n0\n127\n60\n69\n0.0\n12\n", "positive number of Hz")]
    [InlineData("2\n0\n127\n60\n69\n440.0\n2\nq\n", "neither a scale degree")]
    public void AMalformedMappingSaysWhatIsWrongWithIt(string text, string expectedFragment)
    {
        var error = Assert.Throws<ScalaFormatException>(() => ScalaKeyboardMapping.ParseText(text, @"C:\maps\broken.kbm"));

        Assert.Contains(expectedFragment, error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("broken.kbm", error.Message);
    }
}

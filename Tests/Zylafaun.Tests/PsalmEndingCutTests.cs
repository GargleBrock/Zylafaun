using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

namespace Zylafaun.Tests;

/// <summary>D517 second amendment (2026-12-01): an antiphon's psalm-tone ending is cut off
/// whether or not its text says "euouae".</summary>
public class PsalmEndingCutTests
{
    // Mode 8: final G (g), reciting tone C (k). Seven notes of antiphon, then the ending C C B C A G.
    private const string DoubleBar = "1---g--h--k--h--g--h--g---4---k--k--j--k--h--g---3";
    private const string SingleBar = "1---g--h--k--h--g--h--g---3---k--k--j--k--h--g---4";

    private static CantusChantRecord Record(string volpiano, string text, string genre = "A")
        => new("x", "CD", "", "S-1", "001r", null, "Feast", "V", genre, "", "8", 8, false, "", "G1",
            text, text, "", volpiano, CantusChantDegrees.Compute("x", 8, false, genre, volpiano));

    [Theory]
    [InlineData("Dominus | euouae")]
    [InlineData("Dominus | ~Laudate")]
    [InlineData("Dominus | Laudate")]
    [InlineData("Dominus")]
    public void An_antiphons_notes_after_its_last_double_bar_are_cut_off_whatever_the_text_says(string text)
    {
        var cut = ConjunctiveClosureMeasurementService.WithoutEuouae(Record(DoubleBar, text));
        Assert.NotNull(cut);
        Assert.Equal(7, cut!.DegreesFromFinal.Length);
        Assert.Equal(0, cut.DegreesFromFinal[^1]);
        Assert.DoesNotContain('4', cut.Volpiano);
    }

    [Theory]
    [InlineData("Dominus | euouae", 7)]
    [InlineData("Dominus | ~Laudate", 7)]
    [InlineData("Dominus | Laudate", 7)]
    [InlineData("Dominus", 13)] // the text says nothing more: the single bar is a division inside the antiphon
    public void With_no_double_bar_between_notes_a_single_bar_ends_the_antiphon_only_when_the_text_says_something_follows(string text, int notes)
    {
        var cut = ConjunctiveClosureMeasurementService.WithoutEuouae(Record(SingleBar, text));
        Assert.NotNull(cut);
        Assert.Equal(notes, cut!.DegreesFromFinal.Length);
    }

    [Fact]
    public void The_last_of_two_double_bars_is_where_the_antiphon_is_cut()
    {
        var cut = ConjunctiveClosureMeasurementService.WithoutEuouae(
            Record("1---g--h--g---4---h--k--h---4---k--k--j--k--h--g---3", "Dominus | ~Laudate"));
        Assert.Equal(6, cut!.DegreesFromFinal.Length);
    }

    [Fact]
    public void A_record_of_another_genre_is_read_as_before()
    {
        // a double bar there divides respond and verse: kept whole unless the text says euouae
        Assert.Equal(13, ConjunctiveClosureMeasurementService.WithoutEuouae(Record(DoubleBar, "Dominus | ~Laudate", "R"))!.DegreesFromFinal.Length);
        Assert.Equal(13, ConjunctiveClosureMeasurementService.WithoutEuouae(Record(DoubleBar, "Dominus", "R"))!.DegreesFromFinal.Length);
        Assert.Equal(7, ConjunctiveClosureMeasurementService.WithoutEuouae(Record(DoubleBar, "Dominus | euouae", "R"))!.DegreesFromFinal.Length);
        Assert.Null(ConjunctiveClosureMeasurementService.WithoutEuouae(Record(SingleBar, "Dominus | euouae", "R")));
    }

    [Fact]
    public void With_no_bar_between_notes_the_euouae_cannot_be_told_apart_and_other_texts_keep_the_record_whole()
    {
        const string noBar = "1---g--h--k--h--g--h--g---3";
        Assert.Null(ConjunctiveClosureMeasurementService.WithoutEuouae(Record(noBar, "Dominus | euouae")));
        Assert.Equal(7, ConjunctiveClosureMeasurementService.WithoutEuouae(Record(noBar, "Dominus | ~Laudate"))!.DegreesFromFinal.Length);
        Assert.Equal(7, ConjunctiveClosureMeasurementService.WithoutEuouae(Record(noBar, "Dominus"))!.DegreesFromFinal.Length);
    }

    [Fact]
    public void The_text_names_what_follows_by_the_euouae_a_psalm_cue_or_a_stroke()
    {
        Assert.True(ConjunctiveClosureMeasurementService.TextNamesWhatFollows(Record(DoubleBar, "Dominus | euouae")));
        Assert.True(ConjunctiveClosureMeasurementService.TextNamesWhatFollows(Record(DoubleBar, "Dominus ~Laudate")));
        Assert.True(ConjunctiveClosureMeasurementService.TextNamesWhatFollows(Record(DoubleBar, "Dominus | Laudate")));
        Assert.False(ConjunctiveClosureMeasurementService.TextNamesWhatFollows(Record(DoubleBar, "Dominus")));
    }

    /// <summary>The folder's antiphons as every shipped table reads them (skipped when the folder
    /// is absent): next to none still holds a double bar between notes (a record with two of
    /// them keeps the first), and the antiphons whose text names the psalm are among them.
    /// Before this amendment 1,711 were read with the notes after a double bar still on.</summary>
    [Fact]
    public void Next_to_no_antiphon_of_the_folder_is_read_with_notes_after_a_double_bar()
    {
        var corpus = CantusDatabaseCorpusFolder.TryLoad();
        if (corpus is null) return;
        var read = WordRegisterMeasurement.Antiphons(corpus).ToList();
        int stillBarred = read.Count(r => ConjunctiveClosureMeasurementService.LastSectionBar(r.Volpiano) >= 0);
        Assert.True(stillBarred < 10, $"{stillBarred} antiphons are still read with a double bar between notes");
        int namingThePsalm = read.Count(r => !ConjunctiveClosureMeasurementService.TextCarriesEuouae(r)
            && (r.TextManuscript ?? "").Contains('~') && r.DegreesFromFinal.Length >= 3 && r.DegreesFromFinal[^1] == 0);
        Assert.True(namingThePsalm > 2000, $"{namingThePsalm} antiphons whose text names the psalm end on the final");
    }
}

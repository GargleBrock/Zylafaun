using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;

namespace Zylafaun.Tests;

/// <summary>
/// D465 first amendment (his "yes" of 2026-11-08 to Step 1 of the ISS-253 plan): the corpus
/// syllable reader takes the melody parser's own walk. The span map it had read stopped at a
/// clef written "1..", at the first interior barline and at a flat sign standing between a
/// dash run and its note.
/// </summary>
public class CorpusSyllableTokenizerTests
{
    private static CantusChantRecord Record(string volpiano, int notes) =>
        new("t", "CI", "", "", "", null, "", "", "H", "", "1", 1, false, "", "", "", "", "", volpiano,
            ImmutableArray.CreateRange(Enumerable.Repeat(0, notes)));

    private static string Groups(CantusChantRecord r)
        => string.Join(" | ", CorpusSyllableTokenizer.SyllablesOf(r).Select(s => string.Join(",", s)));

    [Fact]
    public void A_hymn_clef_written_with_dots_is_read()
        => Assert.Equal("0,1 | 2,3 | 4", Groups(Record("1..--f-g--h-j---k", 5)));

    [Fact]
    public void An_interior_barline_does_not_end_the_reading()
        => Assert.Equal("0 | 1 | 2 | 3", Groups(Record("1---f--g---3---h--j", 4)));

    [Fact]
    public void A_dash_run_before_a_flat_sign_still_begins_a_syllable()
        => Assert.Equal("0 | 1", Groups(Record("1---g--ij", 2)));

    [Fact]
    public void A_record_whose_notes_the_walk_does_not_cover_gives_no_syllables()
        => Assert.Empty(CorpusSyllableTokenizer.SyllablesOf(Record("1---f--g", 5)));

    [Fact]
    public void Every_catalogue_melody_is_divided_over_all_its_notes_and_the_dotted_clef_hymn_into_syllables()
    {
        var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
        if (corpus is null) return;
        var catalogue = CantusChantCorpus.FromCatalogue(corpus);
        foreach (var r in catalogue.Records.Where(r => r.HasMelody))
        {
            var syllables = CorpusSyllableTokenizer.SyllablesOf(r);
            Assert.Equal(Enumerable.Range(0, r.DegreesFromFinal.Length), syllables.SelectMany(s => s));
        }
        // msta223 begins "1..--": the map read it as one 82-note syllable.
        var hymn = catalogue.Records.Single(r => r.ChantId == "msta223");
        Assert.True(CorpusSyllableTokenizer.SyllablesOf(hymn).Count > 20);
    }
}

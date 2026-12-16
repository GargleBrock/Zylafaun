using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests;

/// <summary>
/// D295 first amendment (his "1b, repair it", 2026-11-30): in the Cantus transcriptions the
/// digit 7 (77, 777) marks where the manuscript's staff line, page or column ends (the Cantus
/// Database's Volpiano Protocols), not a division of the melody. Between notes it ends no word
/// and no syllable: the dashes around it say where the word ends. It ends the reach of an
/// in-line flat; since D575 (2026-12-12) it is the only thing between notes that does. The other
/// marks (the bar lines 3 and 4, and 0-6) still end a word, as D295 has it.
/// </summary>
public class StaffLineEndTests
{
    [Fact]
    public void A_staff_line_end_inside_a_word_ends_neither_the_word_nor_the_syllable()
    {
        // "ve-ni-et" written d | cd | d with the line ending after the first syllable.
        const string raw = "1---f--g---e--fE---d7--cd--d---";
        Assert.Equal(new[] { 0, 0, 1, 1, 1, 2, 2, 2, 2 }, CantusMelodyParser.WordIndexPerNote(raw));
        Assert.Equal(new[] { 0, 1, 2, 3, 3, 4, 5, 5, 6 }, CantusMelodyParser.SyllableIndexPerNote(raw));
        // Inside a melisma (one dash or none): the notes stay one neume group of one syllable.
        Assert.Equal(new[] { 0, 0, 0, 0, 0 }, CantusMelodyParser.SyllableIndexPerNote("1---gh7-kl7m"));
        // Page and column ends alike.
        Assert.Equal(new[] { 0, 0, 0 }, CantusMelodyParser.WordIndexPerNote("1---d77--c777--d"));
    }

    [Fact]
    public void Dashes_on_both_sides_of_a_staff_line_end_add_up()
    {
        // "---7--": five dashes, a word boundary; "-7-": two, a syllable boundary.
        Assert.Equal(new[] { 0, 1 }, CantusMelodyParser.WordIndexPerNote("1---d---7--e"));
        Assert.Equal(new[] { 0, 0 }, CantusMelodyParser.WordIndexPerNote("1---d-7-e"));
        Assert.Equal(new[] { 0, 1 }, CantusMelodyParser.SyllableIndexPerNote("1---d-7-e"));
        Assert.Equal(5, CantusMelodyParser.PitchCharSpans("1---d---7--e")[1].LeadingDashes);
    }

    [Fact]
    public void The_bar_lines_still_end_a_word()
    {
        Assert.Equal(new[] { 0, 1 }, CantusMelodyParser.WordIndexPerNote("1---d4--e"));
        Assert.Equal(new[] { 0, 1 }, CantusMelodyParser.WordIndexPerNote("1---d3--e"));
    }

    [Fact]
    public void A_staff_line_end_changes_no_note_and_no_flat()
    {
        const string with = "1---h--ij--j7--j---h";
        const string without = "1---h--ij--j--j---h";
        Assert.Equal(CantusMelodyParser.PitchIndices(without), CantusMelodyParser.PitchIndices(with));
        // The written flat reaches the B's of its own line only; on the new line the B is natural.
        Assert.Equal(new[] { 1, 2 }, CantusMelodyParser.FlattedNoteIndices(with));
        Assert.Equal(new[] { 1, 2, 3 }, CantusMelodyParser.FlattedNoteIndices(without));
        // A signature flat (beside the clef) is not touched by it.
        Assert.Equal(new[] { 0, 1 }, CantusMelodyParser.FlattedNoteIndices("1i---j7--j"));
    }

    [Fact]
    public void The_note_after_a_staff_line_end_carries_the_mark_in_its_lead()
    {
        const string raw = "1---d7--c";
        var spans = CantusMelodyParser.PitchCharSpans(raw);
        Assert.Equal(2, spans.Length);
        Assert.Equal(raw.IndexOf('7'), spans[1].CharStart);
        Assert.Equal(2, spans[1].LeadingDashes);
        // With no dashes after it, the mark alone is the lead.
        var tight = CantusMelodyParser.PitchCharSpans("1---d7c");
        Assert.Equal(5, tight[1].CharStart);
        Assert.Equal(0, tight[1].LeadingDashes);
    }
}

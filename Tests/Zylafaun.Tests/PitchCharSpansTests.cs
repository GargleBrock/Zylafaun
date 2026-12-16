using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Analysis;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests;

/// <summary>
/// D465 third amendment (his "yes" of 2026-11-08 to Step 3 of the ISS-253 plan): one walk
/// only. Where each note stands in the original Volpiano string is read from the melody
/// parser's own walk (<see cref="CantusMelodyParser.PitchCharSpans"/>), which replaced the
/// span map's second walk.
/// </summary>
public class PitchCharSpansTests
{
    private static string Glyphs(string raw)
        => new(CantusMelodyParser.PitchCharSpans(raw).Select(s => raw[s.CharEnd - 1]).ToArray());

    [Fact]
    public void A_plain_entry_points_at_its_pitch_characters()
    {
        const string raw = "1--def-gha--jkl";
        var map = CantusMelodyParser.PitchCharSpans(raw);
        Assert.Equal("defghajkl", Glyphs(raw));
        // The clef's dashes belong to no note: the first note starts at its glyph.
        Assert.Equal(new VolpianoPitchCharSpan(3, 4, 0), map[0]);
        // "-g": one dash; "--j": two, and the span begins at the first of them.
        Assert.Equal(new VolpianoPitchCharSpan(6, 8, 1), map[3]);
        Assert.Equal(new VolpianoPitchCharSpan(10, 13, 2), map[6]);
    }

    [Fact]
    public void An_interior_barline_does_not_end_the_map_and_counts_as_a_word_break()
    {
        const string raw = "1--def6ghj";
        var map = CantusMelodyParser.PitchCharSpans(raw);
        Assert.Equal("defghj", Glyphs(raw));
        Assert.Equal(new VolpianoPitchCharSpan(6, 8, 3), map[3]);   // the mark stands in the span
    }

    [Fact]
    public void A_dotted_clef_is_read_and_a_flat_sign_does_not_break_the_dash_run()
    {
        const string raw = "1..--f---ij";
        var map = CantusMelodyParser.PitchCharSpans(raw);
        Assert.Equal("fj", Glyphs(raw));
        Assert.Equal(new VolpianoPitchCharSpan(5, 6, 0), map[0]);
        Assert.Equal(new VolpianoPitchCharSpan(6, 11, 3), map[1]);   // "---ij": the slice keeps the flat
    }

    [Fact]
    public void Low_pitch_digits_are_notes_and_a_label_ends_the_map()
    {
        Assert.Equal("89def", Glyphs("1--89def"));
        Assert.Equal("def", Glyphs("1--def Mode 1"));
        Assert.Equal("defgha", Glyphs("1--def-gha---6 Mode 1"));
        Assert.Empty(CantusMelodyParser.PitchCharSpans(""));
    }

    [Fact]
    public void Leading_spaces_and_a_double_dot_keep_their_places()
    {
        const string raw = "  1--d..e";
        var map = CantusMelodyParser.PitchCharSpans(raw);
        Assert.Equal("de", Glyphs(raw));
        Assert.Equal(new VolpianoPitchCharSpan(6, 9, 1), map[1]);   // ".." reads as one dash
    }

    [Fact]
    public void Every_corpus_string_maps_every_note_in_order()
    {
        var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
        if (corpus is null) return;
        var raws = corpus.Melodies.Select(m => m.Raw).ToList();
        var folder = CantusDatabaseCorpusFolder.TryLoad();
        if (folder is not null) raws.AddRange(folder.Records.Select(r => r.Volpiano));
        foreach (var raw in raws.Where(r => !string.IsNullOrWhiteSpace(r)))
        {
            var map = CantusMelodyParser.PitchCharSpans(raw);
            var pitches = CantusPitchExtractor.ExpandToPitchIndices(raw);
            Assert.Equal(pitches.Count, map.Length);
            var syllables = CantusMelodyParser.SyllableIndexPerNote(raw);
            for (int i = 0; i < map.Length; i++)
            {
                Assert.True(VolpianoParser.MapPitch(raw[map[i].CharEnd - 1]).HasValue, raw);
                Assert.True(map[i].CharStart < map[i].CharEnd, raw);
                if (i > 0)
                {
                    Assert.True(map[i].CharStart >= map[i - 1].CharEnd, raw);
                    // The map's dash counts and the walk's syllables agree.
                    Assert.Equal(map[i].LeadingDashes >= 2, syllables[i] != syllables[i - 1]);
                }
            }
        }
    }
}

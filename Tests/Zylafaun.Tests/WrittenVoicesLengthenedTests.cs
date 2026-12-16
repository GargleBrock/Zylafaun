using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C164 (2026-12-01, an experiment on the style value "Written voices lengthened by
/// under note by note", 1 as shipped): the search hears the melody at a fraction of its
/// lengths and the finished piece is multiplied back, so the melody keeps its lengths and
/// every written note is that many times as long.
/// </summary>
public class WrittenVoicesLengthenedTests
{
    private const long Crotchet = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;

    private static VoiceEvent Note(long startCrotchets, long lengthCrotchets, int pitch)
        => new(startCrotchets * Crotchet, lengthCrotchets * Crotchet, pitch);

    [Fact]
    public void The_style_value_is_one_as_shipped()
        => Assert.Equal(1, new TextureProfile().WrittenVoicesLengthenedByUnderNoteByNote);

    [Fact]
    public void At_one_the_melody_and_the_piece_are_left_as_they_are()
    {
        var melody = new[] { Note(0, 1, 62), Note(1, 2, 64) };
        Assert.Same(melody, ByLengthPitchTogetherWriting.DividedBy(melody, 1));
        var piece = Piece(melody, new[] { Note(0, 4, 69) });
        Assert.Same(piece, ByLengthPitchTogetherWriting.MultipliedBy(piece, 1));
        // Outside a composition under the value nothing is multiplied.
        Assert.Same(piece, ByLengthPitchTogetherWriting.AtTheMelodysOwnLengths(piece));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void The_search_hears_the_melody_divided_and_the_page_shows_it_at_its_own_lengths(int times)
    {
        var melody = new[] { Note(0, 1, 62), Note(1, 2, 64), Note(4, 1, 65) };
        var heard = ByLengthPitchTogetherWriting.DividedBy(melody, times)!;
        Assert.Equal(melody.Select(e => e.StartChronons / times), heard.Select(e => e.StartChronons));
        Assert.Equal(melody.Select(e => e.LengthChronons / times), heard.Select(e => e.LengthChronons));
        Assert.Equal(melody.Select(e => e.Pitch), heard.Select(e => e.Pitch));

        // The search writes the technique's own lengths against the divided melody: a crotchet
        // and a minim here.
        var written = new[] { Note(0, 1, 69), Note(1, 2, 67) };
        var onThePage = ByLengthPitchTogetherWriting.MultipliedBy(Piece(heard, written), times);

        // The melody stands at its own lengths again ...
        Assert.Equal(melody.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)),
            onThePage.CantusFirmus.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)));
        // ... and each written note is that many times as long as the technique wrote it.
        Assert.Equal(new[] { 1L * times * Crotchet, 2L * times * Crotchet },
            onThePage.Voices[0].Events.Select(e => e.LengthChronons));
        Assert.Equal(new[] { 0L, 1L * times * Crotchet }, onThePage.Voices[0].Events.Select(e => e.StartChronons));
        Assert.Equal(onThePage.Voices[0].Events, onThePage.Voices[0].Phrases[0]);
        // The structure tree is multiplied with the notes.
        Assert.Equal((ulong)(8 * Crotchet * times), onThePage.StructureTree.Length);
        Assert.Equal((ulong)(4 * Crotchet * times), onThePage.StructureTree.Children[1].Offset);
    }

    [Fact]
    public void A_melody_whose_notes_cannot_be_divided_is_refused()
    {
        var melody = new[] { new VoiceEvent(0, 3, 62), new VoiceEvent(3, 4, 64) };
        Assert.Null(ByLengthPitchTogetherWriting.DividedBy(melody, 2));
    }

    private static MultiVoicePiece Piece(IReadOnlyList<VoiceEvent> cantus, IReadOnlyList<VoiceEvent> written)
    {
        var tree = new DeepStructureNode { Offset = 0, Length = (ulong)(8 * Crotchet) };
        tree.Children.Add(new DeepStructureNode { Offset = 0, Length = (ulong)(4 * Crotchet) });
        tree.Children.Add(new DeepStructureNode { Offset = (ulong)(4 * Crotchet), Length = (ulong)(4 * Crotchet) });
        return new MultiVoicePiece(
            cantus,
            new[] { new ComposedVoice("Free voice 1 (above)", true, 1, written, new[] { written }, new List<RuleViolation>()) },
            default, tree, new List<InterVoiceStrain>());
    }
}

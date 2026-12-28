using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C186 (2026-12-13; his finding in measure 20 of an Audit: "something like G, G-flat, G
/// ... These should always be F# to G"): how the notes of an Audit's whole piece that stand
/// outside the mode are written. Letters: 0 = C … 6 = B.
/// </summary>
public class AlteredNoteSpellingTests
{
    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly long H = checked((long)ChrononTime.CHRONONS_PER_HALF_NOTE);

    private static readonly ModeContext Dorian = new(62, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11));
    private static readonly ModeContext DorianOnG = new(67, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 10));

    private static List<VoiceEvent> Line(params (long Start, long Length, int Pitch)[] notes)
        => notes.Select(n => new VoiceEvent(n.Start, n.Length, n.Pitch)).ToList();

    /// <summary>The names the notes of each voice are written with, from the Audit's own assembly, as its saved file holds them.</summary>
    private static List<(int Letter, int Sign)>[] WrittenNames(ModeContext mode, params List<VoiceEvent>[] voices)
    {
        var piece = new MultiVoicePiece(
            new List<VoiceEvent>(),
            voices.Select((v, i) => new ComposedVoice($"Free voice {i + 1} (above)", true, i + 1, v,
                new List<IReadOnlyList<VoiceEvent>>(), new List<RuleViolation>())).ToList(),
            mode, new DeepStructureNode(), new List<InterVoiceStrain>());
        var assembled = PieceAssembler.Assemble(piece, "spelling");
        Zylafaun.Services.Editing.NotatedValueFill.FillAndSpellByKey(assembled.Composition);
        return assembled.VoiceChannelIndices
            .Select(c => assembled.Composition.Measures
                .SelectMany(m => m.GetChannelBar(c)!.Events.OfType<ZyNote>())
                .OrderBy(n => n.AbsoluteStartTime)
                .Select(n => (n.Notated.Letter, n.Notated.AccidentalSemitones)).ToList())
            .ToArray();
    }

    /// <summary>Measure 20 of his Audit (seed 22): G, F sharp, G over A and C. The F sharp is the
    /// root of the chord, and the chord's root was named a flat.</summary>
    [Fact]
    public void ALeadingNoteThatIsItsChordsRoot_IsASharp()
    {
        var names = WrittenNames(Dorian,
            Line((0, H, 79), (H, H, 78), (W, W, 79)),
            Line((0, W, 69), (W, W, 62)),
            Line((0, H, 60), (H, H, 57), (W, W, 55)),
            Line((0, W, 57), (W, W, 55)));
        Assert.Equal(new[] { (4, 0), (3, 1), (4, 0) }, names[0]);
    }

    [Theory]
    [InlineData(61, 62, 0, 1)]   // C sharp to D
    [InlineData(66, 67, 3, 1)]   // F sharp to G
    [InlineData(68, 69, 4, 1)]   // G sharp to A
    [InlineData(70, 69, 6, -1)]  // B flat to A
    [InlineData(63, 62, 2, -1)]  // E flat to D
    [InlineData(66, 64, 3, 1)]   // F sharp going down to E is an F sharp still
    [InlineData(63, 64, 1, 1)]   // a note rising a half step to E is a D sharp
    [InlineData(70, 71, 5, 1)]   // and to B, an A sharp
    public void ANoteOutsideTheMode_IsNamedByItsPlaceInIt_WithNoChordToNameIt(int pitch, int next, int letter, int sign)
    {
        var names = WrittenNames(Dorian, Line((0, W, pitch), (W, W, next)));
        Assert.Equal((letter, sign), names[0][0]);
    }

    /// <summary>Ruling C204 ninth amendment (2026-12-25): C minor, then C major, and G minor, then G major, in
    /// one voice. The lowered note rises a half step to the other form of the same note, and is a flat: a
    /// major third above it sounds a note of the triad (G over E flat, D over B flat).</summary>
    [Theory]
    [InlineData(63, 64, 67, 60, 2)]   // E flat, E over C and G
    [InlineData(70, 71, 74, 67, 6)]   // B flat, B over G and D
    public void TheThirdOfAMinorTriadThatBecomesMajor_IsAFlat(int lowered, int natural, int fifth, int root, int letter)
    {
        var names = WrittenNames(Dorian, Line((0, W, fifth), (W, W, fifth)), Line((0, W, lowered), (W, W, natural)), Line((0, W, root), (W, W, root)));
        Assert.Equal(new[] { (letter, -1), (letter, 0) }, names[1]);
    }

    /// <summary>Ruling C204 ninth amendment: in a mode that holds B flat beside B, the third of F sharp major is
    /// an A sharp; the B flat between two A's over D and F sharp stays a B flat.</summary>
    [Fact]
    public void WhereTheModeHoldsBFlatBesideB_TheThirdOfFSharpMajorIsAnASharp()
    {
        var both = new ModeContext(62, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 10, 11), true, ImmutableArray.Create(10));
        var names = WrittenNames(both, Line((0, W, 73)), Line((0, W, 70)), Line((0, W, 66)), Line((0, W, 54)));
        Assert.Equal(new[] { (5, 1) }, names[1]);
        var neighbour = WrittenNames(both, Line((0, H, 69), (H, H, 70), (W, W, 69)), Line((0, 2 * W, 66)), Line((0, 2 * W, 62)), Line((0, 2 * W, 50)));
        Assert.Equal(new[] { (5, 0), (6, -1), (5, 0) }, neighbour[0]);
    }

    /// <summary>The same amendment: B flat, D, F and E flat, G, B flat have a B flat in every mode, even where the
    /// voice rises from it to B; the triad on B flat had an A sharp in the mode on E.</summary>
    [Theory]
    [InlineData(58, 65, 62)]   // B flat major
    [InlineData(51, 67, 63)]   // E flat major
    public void TheBFlatOfAFlatTriad_IsABFlat_InTheModeOnEToo(int bass, int upper, int inner)
    {
        foreach (var mode in new[] { new ModeContext(64, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11)), new ModeContext(64, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 10, 11), true, ImmutableArray.Create(10)) })
        {
            var names = WrittenNames(mode, Line((0, W, 70), (W, W, 71)), Line((0, W, upper), (W, W, 67)), Line((0, W, inner), (W, W, 62)), Line((0, W, bass), (W, W, 55)));
            Assert.Equal(new[] { (6, -1), (6, 0) }, names[0]);
        }
    }

    /// <summary>The same amendment: a note held over a bar line into another triad has the name it was struck
    /// with (the A flat of F minor, held into E major).</summary>
    [Fact]
    public void ANoteHeldIntoAnotherTriad_KeepsTheNameItWasStruckWith()
    {
        var names = WrittenNames(Dorian, Line((0, 2 * W, 68)), Line((0, W, 72), (W, W, 71)), Line((0, W, 65), (W, W, 64)));
        Assert.Equal(new[] { (5, -1), (5, -1) }, names[0]);
    }

    /// <summary>Ruling C204 seventeenth amendment (2026-12-27): E minor, C sharp major, D minor. E rises to an E sharp, held
    /// over the bar line, and the F of D minor after it is an F. Where the mode holds one flat, the third of F sharp major
    /// is an A sharp.</summary>
    [Fact]
    public void TheThirdOfCSharpMajor_IsAnESharp()
    {
        var names = WrittenNames(Dorian, Line((0, W, 71), (W, 2 * W, 73), (3 * W, W, 74)), Line((0, W, 67), (W, 2 * W, 68), (3 * W, W, 69)), Line((0, W, 64), (W, 2 * W, 65), (3 * W, W, 65)));
        Assert.Equal(new[] { (6, 0), (0, 1), (0, 1), (1, 0) }, names[0]);
        Assert.Equal(new[] { (4, 0), (4, 1), (4, 1), (5, 0) }, names[1]);
        Assert.Equal(new[] { (2, 0), (2, 1), (2, 1), (3, 0) }, names[2]);
        var oneFlat = WrittenNames(DorianOnG, Line((0, W, 73), (W, W, 74)), Line((0, W, 70), (W, W, 70)), Line((0, W, 66), (W, W, 67)));
        Assert.Equal(new[] { (5, 1), (6, -1) }, oneFlat[1]);
        // F and A flat with no C; E and G sharp with no B.
        Assert.Equal((5, -1), WrittenNames(Dorian, Line((0, W, 68), (W, W, 67)), Line((0, W, 53), (W, W, 52)))[0][0]);
        Assert.Equal((4, 1), WrittenNames(Dorian, Line((0, W, 68), (W, W, 69)), Line((0, W, 52), (W, W, 53)))[0][0]);
        // F over C sharp alone is an F.
        Assert.Equal((3, 0), WrittenNames(Dorian, Line((0, W, 65)), Line((0, W, 61)), Line((0, W, 57)))[0][0]);
    }

    /// <summary>The rise is read past a repetition of the note, and not across a rest.</summary>
    [Fact]
    public void TheRiseIsReadPastARepetition_NotAcrossARest()
    {
        Assert.Equal(new[] { (1, 1), (1, 1), (2, 0) },
            WrittenNames(Dorian, Line((0, H, 63), (H, H, 63), (W, W, 64)))[0]);
        Assert.Equal(new[] { (2, -1), (2, 0) },
            WrittenNames(Dorian, Line((0, H, 63), (W, W, 64)))[0]);
    }

    /// <summary>A note tied over a bar line has one name on both sides of it.</summary>
    [Fact]
    public void ANoteTiedOverABarLine_KeepsOneName()
    {
        var names = WrittenNames(Dorian, Line((0, H, 67), (H, W, 66), (W + H, H, 67)));
        Assert.Equal(new[] { (4, 0), (3, 1), (3, 1), (4, 0) }, names[0]);
    }

    /// <summary>Beside one flat Palestrina writes F sharp, C sharp and G sharp, never A flat.</summary>
    [Fact]
    public void BesideOneFlat_TheNoteUnderAIsAGSharp()
    {
        var names = WrittenNames(DorianOnG,
            Line((0, W, 66), (W, W, 67), (2 * W, W, 61), (3 * W, W, 62), (4 * W, W, 68), (5 * W, W, 69),
                 (6 * W, W, 63), (7 * W, W, 62), (8 * W, W, 71), (9 * W, W, 72)));
        Assert.Equal(new[] { (3, 1), (0, 1), (4, 1), (2, -1), (6, 0) },
            names[0].Where((_, i) => i % 2 == 0));
    }

    /// <summary>Ruling C204: B, F sharp, D sharp, B held and followed by a rest (the full stop of a
    /// Gesualdo piece in the mode on E, measures 25 and 26). The third of the triad is D sharp, not
    /// E flat; an E flat that is no third over a sounding note stays a flat.</summary>
    [Fact]
    public void AMajorThirdOverASoundingNote_IsASharp()
    {
        var phrygian = new ModeContext(64, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11));
        var names = WrittenNames(phrygian,
            Line((0, W, 71)),
            Line((0, W, 63)),
            Line((0, W, 54)),
            Line((0, W, 47)));
        Assert.Equal(new[] { (1, 1) }, names[1]);   // D sharp
        Assert.Equal(new[] { (3, 1) }, names[2]);   // F sharp
        // E flat over G and C: a flat, as before.
        var flat = WrittenNames(Dorian, Line((0, W, 63)), Line((0, W, 55)), Line((0, W, 48)));
        Assert.Equal(new[] { (2, -1) }, flat[0]);
    }

    [Fact]
    public void ANoteSpelledByHand_IsLeftAlone()
    {
        var piece = new MultiVoicePiece(new List<VoiceEvent>(),
            new List<ComposedVoice>
            {
                new("Free voice 1 (above)", true, 1, Line((0, W, 66), (W, W, 67)),
                    new List<IReadOnlyList<VoiceEvent>>(), new List<RuleViolation>()),
            },
            Dorian, new DeepStructureNode(), new List<InterVoiceStrain>());
        var assembled = PieceAssembler.Assemble(piece, "by hand");
        int channel = assembled.VoiceChannelIndices[0];
        var note = assembled.Composition.Measures[0].GetChannelBar(channel)!.Events.OfType<ZyNote>().First();
        note.Accidental = Accidental.Flat;
        note.IsSpellingManual = true;
        Assert.Equal(0, AlteredNoteSpelling.Spell(assembled.Composition, new[] { channel }, Dorian));
        Assert.Equal((4, -1), (note.Notated.Letter, note.Notated.AccidentalSemitones));
    }
}

using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Tests;

/// <summary>Ruling C204 second amendment (2026-12-24): quavers written into a finished piece. The
/// end of a note is sung as one, two or four quavers that lead by step to the next note; every
/// composed note keeps its place and its pitch.</summary>
public class QuaverWritingTests
{
    private static readonly long Semibreve = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static readonly long Crotchet = Semibreve / 4, Quaver = Semibreve / 8, Minim = Semibreve / 2;
    private static readonly int[] Plain = { 0, 2, 4, 5, 7, 9, 11 };
    private const int C4 = 60, D4 = 62, E4 = 64, F4 = 65, G4 = 67;

    private static VoiceEvent Note(long start, long length, int pitch) => new(start, length, pitch);

    private static List<(long Start, long Length, int Pitch)> Written(QuaverShares shares, IReadOnlyList<VoiceEvent> line,
        params IReadOnlyList<VoiceEvent>[] sounding)
    {
        var (voices, _) = QuaverWriting.Write(new[] { line }, sounding, Plain, shares, 7, Semibreve);
        return voices[0].Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)).ToList();
    }

    private static QuaverShares Only(double one = 0, double two = 0, double four = 0, double repeated = 0, double dissonant = 1)
        => new(one, two, four, repeated, dissonant);

    [Fact]
    public void ACrotchetBeforeAThird_IsSungAsTwoQuavers_TheSecondTheNoteBetween()
    {
        var line = new[] { Note(0, Crotchet, C4), Note(Crotchet, Minim, E4) };
        Assert.Equal(new[] { (0L, Quaver, C4), (Quaver, Quaver, D4), (Crotchet, Minim, E4) }, Written(Only(two: 1), line));
    }

    [Fact]
    public void AMinimBeforeAThird_BecomesADottedCrotchetAndAQuaver()
    {
        var line = new[] { Note(0, Minim, C4), Note(Minim, Minim, E4) };
        Assert.Equal(new[] { (0L, 3 * Quaver, C4), (3 * Quaver, Quaver, D4), (Minim, Minim, E4) }, Written(Only(one: 1), line));
    }

    [Fact]
    public void AMinimBeforeAFifth_IsSungAsFourQuaversByStep_ItsOwnPitchFirst()
    {
        var line = new[] { Note(0, Minim, C4), Note(Minim, Minim, G4) };
        Assert.Equal(new[] { (0L, Quaver, C4), (Quaver, Quaver, D4), (2 * Quaver, Quaver, E4), (3 * Quaver, Quaver, F4), (Minim, Minim, G4) },
            Written(Only(four: 1), line));
    }

    [Fact]
    public void BeforeAStepDown_TheSecondNoteIsSungAQuaverEarly_AndBeforeAStepUpNoSingleQuaverIsWritten()
    {
        var down = new[] { Note(0, Minim, D4), Note(Minim, Minim, C4) };
        Assert.Equal(new[] { (0L, 3 * Quaver, D4), (3 * Quaver, Quaver, C4), (Minim, Minim, C4) }, Written(Only(one: 1), down));
        var up = new[] { Note(0, Minim, C4), Note(Minim, Minim, D4) };
        Assert.Equal(up.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)), Written(Only(one: 1), up));
    }

    [Fact]
    public void ACrotchetThatTakesNoOtherQuavers_MayBeSungAsTwoQuaversOnItsOwnPitch()
    {
        // A fourth apart: no group of two leads there by step.
        var line = new[] { Note(0, Crotchet, C4), Note(Crotchet, Minim, F4) };
        Assert.Equal(new[] { (0L, Quaver, C4), (Quaver, Quaver, C4), (Crotchet, Minim, F4) }, Written(Only(two: 1, repeated: 1), line));
    }

    [Fact]
    public void AQuaverDissonantWithAHeldNote_IsWrittenOnlyAtItsOwnShare()
    {
        var line = new[] { Note(0, Crotchet, C4), Note(Crotchet, Minim, E4) };
        var held = new[] { Note(0, Semibreve, C4 - 12) };   // the D between is a ninth over it
        Assert.Equal(line.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)), Written(Only(two: 1, dissonant: 0), line, held));
        Assert.Equal(3, Written(Only(two: 1, dissonant: 1), line, held).Count);
    }

    /// <summary>Ruling C204 twelfth amendment: while another voice holds a note outside the mode for a crotchet or
    /// longer no quavers are written.</summary>
    [Fact]
    public void OverANoteOutsideTheMode_NoQuaversAreWritten()
    {
        var third = new[] { Note(0, Crotchet, C4), Note(Crotchet, Minim, E4) };
        var fourth = new[] { Note(0, Crotchet, C4), Note(Crotchet, Minim, F4) };   // sung as two quavers on C
        const int F3 = 53, A3 = 57, ASharp3 = 58;
        foreach (var (line, shares) in new[] { (third, Only(two: 1)), (fourth, Only(repeated: 1)) })
        {
            Assert.Equal(3, Written(shares, line, new[] { Note(0, Semibreve, A3) }).Count);
            Assert.Equal(2, Written(shares, line, new[] { Note(0, Semibreve, ASharp3) }).Count);
            Assert.Equal(2, Written(shares, line, new[] { Note(0, Crotchet, ASharp3), Note(Crotchet, Minim, A3) }).Count);
            // One that begins with the second note, and one shorter than a crotchet, are no hindrance.
            Assert.Equal(3, Written(shares, line, new[] { Note(0, Crotchet, A3), Note(Crotchet, Minim, ASharp3) }).Count);
            Assert.Equal(3, Written(shares, line, new[] { Note(0, Quaver, ASharp3), Note(Quaver, Quaver, F3) }).Count);
        }
    }

    [Fact]
    public void FifthsInOneDirectionWithAnotherVoice_AreRefused()
    {
        var line = new[] { Note(0, Crotchet, E4), Note(Crotchet, Minim, G4) };
        // The other voice moves A to B flat as this one would move E to F: two fifths.
        var fifths = new[] { Note(0, Quaver, 57), Note(Quaver, Quaver, 58), Note(Crotchet, Minim, 60) };
        Assert.Equal(line.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)), Written(Only(two: 1), line, fifths));
        // A to D: a fifth, then a third. Admitted.
        var third = new[] { Note(0, Quaver, 57), Note(Quaver, Quaver, 62), Note(Crotchet, Minim, 60) };
        Assert.Equal(3, Written(Only(two: 1), line, third).Count);
        // The other voice above: B to C over E to F, two fifths again. Missed until 2026-12-25.
        var above = new[] { Note(0, Quaver, 71), Note(Quaver, Quaver, 72), Note(Crotchet, Minim, 76) };
        Assert.Equal(line.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)), Written(Only(two: 1), line, above));
    }

    /// <summary>Ruling C204 fourth amendment: where runs are written, a group makes no run of its own, and
    /// the notes of a run are left as they are.</summary>
    [Fact]
    public void BesideRuns_AGroupStaysUnderThreeQuickNotes_AndTheRunStays()
    {
        var line = new[] { Note(0, Crotchet, C4), Note(Crotchet, Crotchet, E4), Note(Minim, Minim, G4) };
        IReadOnlyList<VoiceEvent> With(List<WrittenRun>? runs, params VoiceEvent[] notes)
            => QuaverWriting.Write(new[] { notes }, System.Array.Empty<IReadOnlyList<VoiceEvent>>(), Plain, Only(two: 1), 7, Semibreve, runs: runs).Voices[0];
        Assert.Equal(5, With(null, line).Count);                 // two crotchets, four quavers in a row
        Assert.Equal(4, With(new List<WrittenRun>(), line).Count);   // one of them only
        // A crotchet that belongs to a run (as in a section to be halved) is not divided.
        var run = new WrittenRun(0, 0, Crotchet, RunShape.Read("3 quavers: up, up"), 0);
        Assert.Equal(2, With(new List<WrittenRun> { run }, line[0], Note(Crotchet, Minim, E4)).Count);
    }

    [Fact]
    public void LeftAsComposed_ASemibreve_ANoteOfACadence_ANoteOutsideTheMode_ANoteBeforeARest()
    {
        var all = Only(one: 1, two: 1, four: 1, repeated: 1);
        var semibreve = new[] { Note(0, Semibreve, C4), Note(Semibreve, Minim, E4) };
        Assert.Equal(2, Written(all, semibreve).Count);
        var cadence = new[] { new VoiceEvent(0, Minim, C4, CounterpointNoteRole.Make(cadence: (CadenceRole)0)), Note(Minim, Minim, E4) };
        Assert.Equal(2, Written(all, cadence).Count);
        var outside = new[] { Note(0, Minim, C4 + 1), Note(Minim, Minim, E4) };
        Assert.Equal(2, Written(all, outside).Count);
        var beforeARest = new[] { Note(0, Minim, C4), Note(Semibreve, Minim, E4) };
        Assert.Equal(2, Written(all, beforeARest).Count);
    }

    [Fact]
    public void EveryComposedNoteKeepsItsPlaceAndPitch_AndTheLineHasNoGapAndNoOverlap()
    {
        int[] pitches = { C4, E4, D4, D4, F4, G4, E4, C4, D4, G4, F4, E4, C4 };
        long[] lengths = { Crotchet, Minim, Crotchet, Minim, 3 * Crotchet, Crotchet, Crotchet, Minim, Minim, Crotchet, Crotchet, Minim, Semibreve };
        var line = new List<VoiceEvent>(); long at = 0;
        for (int i = 0; i < pitches.Length; i++) { line.Add(Note(at, lengths[i], pitches[i])); at += lengths[i]; }
        var written = Written(Only(one: 1, two: 1, four: 1, repeated: 1), line);
        Assert.True(written.Count > line.Count);
        foreach (var e in line) Assert.Contains(written, w => w.Start == e.StartChronons && w.Pitch == e.Pitch);
        for (int i = 0; i + 1 < written.Count; i++) Assert.Equal(written[i + 1].Start, written[i].Start + written[i].Length);
        Assert.Equal(at, written[^1].Start + written[^1].Length);
        Assert.All(written, w => Assert.Contains(((w.Pitch % 12) + 12) % 12, Plain));
    }

    /// <summary>His report of 2026-12-24 on the piece Dorian seed 3: "a number of figures in this
    /// pattern: G A G A G, or G G A G A". Rare in his madrigals; refused.</summary>
    [Fact]
    public void FourNotesInARowThatGoBackAndForth_AreNotWritten_AlsoAcrossTwoGroups()
    {
        // The same note again and again: each crotchet takes the note beside it, and the minim a group of four.
        var line = new[] { Note(0, Crotchet, G4), Note(Crotchet, Crotchet, G4), Note(2 * Crotchet, Crotchet, G4), Note(3 * Crotchet, Crotchet, G4),
            Note(Semibreve, Minim, G4), Note(Semibreve + Minim, Minim, G4), Note(2 * Semibreve, Semibreve, G4) };
        for (long seed = 1; seed <= 40; seed++)
        {
            var (voices, tally) = QuaverWriting.Write(new[] { line }, System.Array.Empty<IReadOnlyList<VoiceEvent>>(), Plain, Only(two: 1, four: 1), seed, Semibreve);
            Assert.True(tally.Groups > 0);
            var pitches = voices[0].Select(e => e.Pitch).ToList();
            for (int i = 0; i + 3 < pitches.Count; i++)
                Assert.False(pitches[i] != pitches[i + 1] && pitches[i] == pitches[i + 2] && pitches[i + 1] == pitches[i + 3],
                    $"seed {seed}: {string.Join(" ", pitches)}");
        }
    }

    /// <summary>His order of 2026-12-25 on the figure A, B, A, F: a group makes no neighbour of a note that is then left
    /// by a leap; where the voice goes on by step, or rests, the neighbour is written.</summary>
    [Fact]
    public void ANeighbourOfANoteThatIsThenLeftByALeap_IsNotWritten()
    {
        List<int> Sung(params VoiceEvent[] line) => Written(Only(two: 1), line).Select(n => n.Pitch).ToList();
        var first = Note(0, Crotchet, G4); var second = Note(Crotchet, Semibreve, G4);
        Assert.Equal(new[] { G4, G4, D4 }, Sung(first, second, Note(5 * Crotchet, Minim, D4)));
        foreach (var next in new[] { Note(5 * Crotchet, Minim, F4), Note(6 * Crotchet, Minim, D4) })   // by step; a leap after a rest
        {
            var sung = Sung(first, second, next);
            Assert.Equal(4, sung.Count);
            Assert.Contains(sung[1], new[] { F4, 69 });
        }
    }

    [Fact]
    public void InASectionToBeHalved_GroupsAreWrittenAtTheirOwnRate_AndNoCrotchetIsDividedOnItsOwnPitch()
    {
        var third = new[] { Note(0, Crotchet, C4), Note(Crotchet, Minim, E4) };
        var fourth = new[] { Note(0, Crotchet, C4), Note(Crotchet, Minim, F4) };
        var whole = new[] { (0L, 4 * Semibreve) };
        IReadOnlyList<VoiceEvent> Halved(IReadOnlyList<VoiceEvent> line, double rate, QuaverShares shares)
            => QuaverWriting.Write(new[] { line }, System.Array.Empty<IReadOnlyList<VoiceEvent>>(), Plain, shares, 7, Semibreve, whole, whole, rate).Voices[0];
        // The group is written at rate 1; not at rate 0.
        Assert.Equal(3, Halved(third, 1, new QuaverShares(0, 1, 0, 0, 1)).Count);
        Assert.Equal(2, Halved(third, 0, new QuaverShares(0, 1, 0, 0, 1)).Count);
        // A crotchet before a fourth takes no group; on its own pitch it is not divided there.
        Assert.Equal(2, Halved(fourth, 1, new QuaverShares(0, 1, 0, 1, 1)).Count);
    }

    [Fact]
    public void WithNoQuickSection_OrNoShare_NothingIsWritten()
    {
        var line = new[] { Note(0, Crotchet, C4), Note(Crotchet, Minim, E4) };
        var plain = line.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)).ToList();
        var (voices, _) = QuaverWriting.Write(new[] { line }, System.Array.Empty<IReadOnlyList<VoiceEvent>>(), Plain, new QuaverShares(1, 1, 1, 1, 1), 7, Semibreve,
            quick: System.Array.Empty<(long Start, long End)>());
        Assert.Equal(plain, voices[0].Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)));
        Assert.Equal(plain, Written(new QuaverShares(0, 0, 0, 0, 1), line));
        Assert.False(default(QuaverShares).Any);
    }
}

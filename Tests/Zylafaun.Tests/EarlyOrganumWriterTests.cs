using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// Early organum against the worked examples of Musica enchiriadis, chapters 13 to 18, read from
/// the diagrams and the transcriptions in Rob C. Wegman's edition (pages 16, 18 and 21 to 23).
/// Pitches are written as the treatise has them: C D E F G A B from C3, then c d from C4; A, is A2.
/// </summary>
public class EarlyOrganumWriterTests
{
    private static readonly Dictionary<string, int> Sounds = new(StringComparer.Ordinal)
    {
        ["A,"] = 45, ["C"] = 48, ["D"] = 50, ["E"] = 52, ["F"] = 53, ["G"] = 55, ["A"] = 57, ["B"] = 59,
        ["c"] = 60, ["d"] = 62,
    };

    private static int[] Notes(string line) => line.Split(' ').Select(n => Sounds[n]).ToArray();

    private static string Names(IEnumerable<int?> notes) => string.Join(' ',
        notes.Select(n => n is int p ? Sounds.FirstOrDefault(s => s.Value == p).Key ?? p.ToString() : "-"));

    private static string Fourth(string chant, bool closes = true, int moved = 0) => Names(
        EarlyOrganumWriter.Write(Notes(chant).Select(p => p + moved).ToArray(), OrganumInterval.Fourth, moved, closes)
            .Select(n => n - moved));

    [Theory]
    // Chapter 17: Rex caeli Domine maris undisoni.
    [InlineData("C D E F G G A A G F D E", "C C C C D D E E D C D E")]
    // Chapters 13 and 18: Tu patris sempiternus es filius, on D.
    [InlineData("D F G G G G G A F E D", "A, C D D D D D E C C D")]
    // Chapter 18, the fourth transposition, on G.
    [InlineData("G B c c c c c d B A G", "G G G G G G G A G G G")]
    // Chapter 18, the third transposition, on F: "does not allow any organal response".
    [InlineData("F A B B B B B c A G F", "- - - - - - - - - - -")]
    public void AtTheFourth_IsTheTreatisesOwnExample(string chant, string organum) =>
        Assert.Equal(organum, Fourth(chant));

    [Fact]
    public void AtTheFourth_ALineOfTwoParts_ChangesItsBoundaryBetweenThem()
    {
        // Chapter 18: Te humiles famuli | modulis venerando piis. The first part ends high and
        // does not end the line; its boundary is G. The second ends on E; its boundary is C.
        Assert.Equal("G G G G G G G", Fourth("G G A B c c B", closes: false));
        Assert.Equal("G G E D E D C D E", Fourth("G B A G A G F D E"));
    }

    [Theory]
    // Ends on G, whose boundary is G; the notes before the F under it have the boundary C.
    [InlineData("F G A c A G F G A c B A G", "C D E G E D C G A G G G G")]
    // Comes up to its end from under the boundary: the last two notes are in unison.
    [InlineData("G A c A G F G", "D E G E D F G")]
    public void AtTheFourth_APartThatGoesUnderItsBoundary_ChangesIt(string chant, string organum) =>
        Assert.Equal(organum, Fourth(chant));

    [Fact]
    public void AtTheFourth_TheSecondTransposition_DiffersFromThePrintInOneNote()
    {
        // Chapter 18, on E. The print has F under B, on "es": the tritone the chapter forbids.
        // The writer sings the tetrardus G there, as under every other B of the examples.
        const string print = "E D E E E E E F D C E";
        string written = Fourth("E G A A A A A B G F E");
        Assert.Equal("E D E E E E E G D C E", written);
        Assert.Equal(1, print.Split(' ').Zip(written.Split(' ')).Count(p => p.First != p.Second));
    }

    [Theory]
    // In crotchets: a second only under the one note by which the chant passes from C to E or back.
    [InlineData("C D E G F E D C", 1, "C C C D C C C C")]
    // The same notes twice as long: no second is held.
    [InlineData("C D E G F E D C", 2, "C D C D C C D C")]
    // The chant turns back on D, repeats it, or leaps to it or from it: unison.
    [InlineData("C D C F D D G D F C D D E C", 1, "C D C C D D D D C C D D C C")]
    public void ASecond_IsSungOnlyWhileTheChantPasses(string chant, int crotchets, string organum)
    {
        long length = crotchets * (long)(Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);
        int[] notes = Notes(chant);
        Assert.Equal(organum, Names(EarlyOrganumWriter.Write(notes, OrganumInterval.Fourth, 0,
            lengths: Enumerable.Repeat(length, notes.Length).ToList())));
    }

    [Theory]
    [InlineData(12)] // the octave the chant generator writes in
    [InlineData(7)]  // on A, a fifth higher
    [InlineData(-5)]
    public void AtTheFourth_IsTheSame_WhereverTheChantStands(int moved) =>
        Assert.Equal("C C C C D D E E D C D E", Fourth("C D E F G G A A G F D E", moved: moved));

    [Fact]
    public void AtTheFourth_NeverSoundsATritone_NorCrossesTheChant()
    {
        // Every phrase of five notes on the treatise's sounds from A2 to e.
        int[] sounds = { 45, 48, 50, 52, 53, 55, 57, 59, 60, 62, 64 };
        foreach (var phrase in Phrases(sounds, 5))
        {
            var organal = EarlyOrganumWriter.Write(phrase, OrganumInterval.Fourth, 0);
            for (int i = 0; i < phrase.Length; i++)
            {
                if (organal[i] is not int sung) continue;
                Assert.InRange(phrase[i] - sung, 0, 5);
                if (phrase[i] - sung is not (1 or 2)) continue;
                // A second: the added voice stays, and the chant moves through it in one direction.
                Assert.InRange(i, 1, phrase.Length - 2);
                Assert.Equal((sung, sung), (organal[i - 1], organal[i + 1]));
                Assert.True((phrase[i - 1] < phrase[i]) == (phrase[i] < phrase[i + 1]) && phrase[i - 1] != phrase[i]);
            }
            if (organal[^1] is int last) Assert.Equal(phrase[^1], last);
        }
    }

    [Fact]
    public void ABreathOfTheChant_EndsAPart_AndAShorterRestDoesNot()
    {
        long crotchet = (long)(Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);
        var chant = new List<VoiceEvent>
        {
            new(0, crotchet, 50), new(crotchet + crotchet / 2, crotchet, 52),         // a quaver rest before it
            new(crotchet * 4, crotchet, 53), new(crotchet * 5, crotchet, 50),         // more than a crotchet before it
        };
        Assert.Equal(new[] { 2, 2 }, EarlyOrganumWriter.Parts(chant).Select(p => p.Count));
        Assert.Empty(EarlyOrganumWriter.Parts(new List<VoiceEvent>()));
    }

    private static IEnumerable<int[]> Phrases(int[] sounds, int length)
    {
        int all = (int)Math.Pow(sounds.Length, length);
        for (int n = 0; n < all; n++)
        {
            var phrase = new int[length];
            for (int i = 0, rest = n; i < length; i++, rest /= sounds.Length) phrase[i] = sounds[rest % sounds.Length];
            yield return phrase;
        }
    }

    [Fact]
    public void AtTheFifth_IsParallelThroughout()
    {
        int[] chant = Notes("F E F A G G F E F F");
        Assert.Equal(chant.Select(p => (int?)(p - 7)), EarlyOrganumWriter.Write(chant, OrganumInterval.Fifth, 0));
    }

    [Fact]
    public void Composite_DoublesTheAddedVoiceAndTheChantAtTheOctave()
    {
        // Chapter 14: the added voice an octave higher, the chant, the added voice, the chant an octave lower.
        var chant = Notes("D F G E D").Select((p, i) => new VoiceEvent(i * 100, 100, p)).ToList();
        var organal = EarlyOrganumWriter.Write(chant.Select(n => n.Pitch).ToArray(), OrganumInterval.Fourth, 0);
        int[] Voice(bool above, int place) =>
            EarlyOrganumWriter.Voice(chant, organal, above, place).Select(n => n.Pitch).ToArray();

        Assert.Equal(organal.Select(o => o!.Value), Voice(above: false, place: 1));
        Assert.Equal(chant.Select(n => n.Pitch - 12), Voice(above: false, place: 2));
        Assert.Equal(organal.Select(o => o!.Value + 12), Voice(above: true, place: 1));
        Assert.Equal(chant.Select(n => n.Pitch + 12), Voice(above: true, place: 2));
    }

    [Theory]
    [InlineData(62, 0, 12)]   // Dorian on D4
    [InlineData(64, 0, 12)]   // Phrygian on E4
    [InlineData(65, 0, 12)]   // Lydian on F4
    [InlineData(67, 0, 12)]   // Mixolydian on G4
    [InlineData(69, 0, 19)]   // Aeolian on A4, read as D
    [InlineData(67, 5, 17)]   // the scale of D on G4, one flat
    public void TheChantIsReadInTheTreatisesRegister(int finalis, int scaleOn, int expected)
    {
        var mode = new ModeContext(finalis,
            ImmutableArray.CreateRange(new[] { 0, 2, 4, 5, 7, 9, 11 }.Select(s => (s + scaleOn) % 12)));
        Assert.Equal(expected, EarlyOrganumWriter.SemitonesAboveTheTreatise(finalis, mode));
    }
}

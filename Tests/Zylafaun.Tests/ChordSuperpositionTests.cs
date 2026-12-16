using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Chords;

namespace Zylafaun.Tests;

/// <summary>
/// Superposition by thirds (his principle and his worked examples, 2026-08-14). The
/// examples he gave are the specification, so they are the tests: everything else here
/// follows from them.
/// </summary>
public class ChordSuperpositionTests
{
    private const int MiddleC = 60;

    private static int[] Pitches(int root, params TriadQuality[] presses)
        => ChordSuperposition.BuildPitches(root, presses).ToArray();

    /// <summary>One press gives a triad of that quality on the selected note.</summary>
    [Theory]
    [InlineData(TriadQuality.Major, 60, 64, 67)]        // C E G
    [InlineData(TriadQuality.Minor, 60, 63, 67)]        // C Eb G
    [InlineData(TriadQuality.Augmented, 60, 64, 68)]    // C E G#
    [InlineData(TriadQuality.Diminished, 60, 63, 66)]   // C Eb Gb
    public void OnePressBuildsATriad(TriadQuality quality, int a, int b, int c)
        => Assert.Equal(new[] { a, b, c }, Pitches(MiddleC, quality));

    /// <summary>
    /// HIS THREE EXAMPLES, verbatim from 2026-08-14. The first is the one that pins the
    /// rule down: the G of the first chord does NOT survive — pressing plus again roots a
    /// major triad on E, and that triad's third (G#) takes the fifth's place. Taking the
    /// union of the two chords instead would give C E G G# B, which is not what he said.
    /// </summary>
    [Fact]
    public void HisWorkedExamples()
    {
        // plus, plus -> C E G# B
        Assert.Equal(new[] { 60, 64, 68, 71 }, Pitches(MiddleC, TriadQuality.Major, TriadQuality.Major));

        // plus, minus -> C E G B
        Assert.Equal(new[] { 60, 64, 67, 71 }, Pitches(MiddleC, TriadQuality.Major, TriadQuality.Minor));

        // plus, divide -> C E G Bb
        Assert.Equal(new[] { 60, 64, 67, 70 }, Pitches(MiddleC, TriadQuality.Major, TriadQuality.Diminished));
    }

    /// <summary>
    /// Each press after the first adds exactly one note, so the stack counts run
    /// triad, seventh, ninth, eleventh — his "and of course we can build 9th chords,
    /// 11th chords, etc."
    /// </summary>
    [Fact]
    public void EachPressAfterTheFirstAddsOneNote()
    {
        Assert.Equal(3, Pitches(MiddleC, TriadQuality.Major).Length);
        Assert.Equal(4, Pitches(MiddleC, TriadQuality.Major, TriadQuality.Minor).Length);
        Assert.Equal(5, Pitches(MiddleC, TriadQuality.Major, TriadQuality.Minor, TriadQuality.Major).Length);
        Assert.Equal(6, Pitches(MiddleC, TriadQuality.Major, TriadQuality.Minor, TriadQuality.Major, TriadQuality.Minor).Length);
    }

    /// <summary>
    /// Every press roots its triad on the THIRD of the previous chord, so the interval
    /// from each note to the next is that press's own third interval.
    /// </summary>
    [Fact]
    public void EveryPressStacksOnThePreviousChordsThird()
    {
        // major, minor, minor: thirds of 4, 3, 3 above each new root, so
        // C(60) E(64) G(67) Bb(70) D(74) — a dominant ninth.
        Assert.Equal(
            new[] { 60, 64, 67, 70, 74 },
            Pitches(MiddleC, TriadQuality.Major, TriadQuality.Minor, TriadQuality.Minor));

        // Making the third press MAJOR raises that seventh to B, giving C E G B D,
        // a major ninth. The one press is the whole difference between the two chords.
        Assert.Equal(
            new[] { 60, 64, 67, 71, 74 },
            Pitches(MiddleC, TriadQuality.Major, TriadQuality.Minor, TriadQuality.Major));
    }

    [Fact]
    public void NoPressesGivesTheRootAloneAndBuildRefusesIt()
    {
        Assert.Equal(new[] { MiddleC }, ChordSuperposition.BuildPitches(MiddleC, new TriadQuality[0]).ToArray());
        Assert.Null(ChordSuperposition.Build(MiddleC, new TriadQuality[0]));
    }

    [Fact]
    public void BuildProducesAChordRootedOnTheSelectedNoteInRootPosition()
    {
        var chord = ChordSuperposition.Build(MiddleC, new[] { TriadQuality.Major, TriadQuality.Minor }, velocity: 96);

        Assert.NotNull(chord);
        Assert.Equal(MiddleC, chord!.RootMidiNoteNum);
        Assert.Equal(0, chord.Inversion);
        Assert.True(chord.IsInRootPosition);
        Assert.Equal(new[] { 60, 64, 67, 71 }, chord.Notes.Select(n => n.MidiNoteNum).ToArray());
        Assert.All(chord.Notes, n => Assert.Equal(96, n.Velocity));
    }

    /// <summary>
    /// A stack past twelve notes is refused whole rather than handed back with its top
    /// notes missing. Thirteen presses would be a fourteen-note stack.
    /// </summary>
    [Fact]
    public void BuildRefusesAStackPastTheTwelveNoteCap()
    {
        var many = Enumerable.Repeat(TriadQuality.Major, 13).ToArray();
        Assert.Null(ChordSuperposition.Build(MiddleC, many));
    }

    /// <summary>
    /// Each degree is spelled on its own, not the chord as a whole: the letters come from
    /// the stack of thirds, so only the tone that is actually altered takes an accidental.
    /// His examples are the check — C E G♯ has ONE sharp on the G, and C E G B♭ ONE flat
    /// on the B, with everything else natural.
    /// </summary>
    [Fact]
    public void EachDegreeIsSpelledOnItsOwn()
    {
        var augmented = ChordSuperposition.Build(MiddleC, new[] { TriadQuality.Augmented })!;
        Assert.Equal(
            new[] { Accidental.Natural, Accidental.Natural, Accidental.Sharp },   // C E G#
            augmented.Notes.Select(n => n.Accidental).ToArray());

        var dominantSeventh = ChordSuperposition.Build(MiddleC, new[] { TriadQuality.Major, TriadQuality.Diminished })!;
        Assert.Equal(
            new[] { Accidental.Natural, Accidental.Natural, Accidental.Natural, Accidental.Flat }, // C E G Bb
            dominantSeventh.Notes.Select(n => n.Accidental).ToArray());

        var plain = ChordSuperposition.Build(MiddleC, new[] { TriadQuality.Major, TriadQuality.Minor })!;
        Assert.All(plain.Notes, n => Assert.Equal(Accidental.Natural, n.Accidental));  // C E G B
    }

    /// <summary>
    /// The KEY spells the root, and nothing else — the tones above it follow from the
    /// stack. So the same pitch as a root reads as C♯ in a sharp key and D♭ in a flat one,
    /// and the chord above it is spelled to match.
    /// </summary>
    [Fact]
    public void TheKeySpellsTheRoot()
    {
        var inD = ChordSuperposition.Build(61, new[] { TriadQuality.Major }, key: new KeySignature(2, "Major"))!;
        Assert.Equal(Accidental.Sharp, inD.Notes[0].Accidental);       // C#

        var inAFlat = ChordSuperposition.Build(61, new[] { TriadQuality.Major }, key: new KeySignature(8, "Major"))!;
        Assert.Equal(Accidental.Flat, inAFlat.Notes[0].Accidental);    // Db

        // Both are the same three pitches — only the spelling differs.
        Assert.Equal(
            inD.Notes.Select(n => n.MidiNoteNum).ToArray(),
            inAFlat.Notes.Select(n => n.MidiNoteNum).ToArray());
    }

    /// <summary>
    /// Inversion takes the lowest note up an octave, which puts the next chord member in
    /// the bass — the table he sent: root position C E G, first inversion E G C, second
    /// inversion G C E.
    /// </summary>
    [Fact]
    public void InversionPutsTheNextChordMemberInTheBass()
    {
        var triad = Pitches(MiddleC, TriadQuality.Major);              // C E G

        Assert.Equal(new[] { 60, 64, 67 }, ChordSuperposition.Invert(triad, 0).ToArray());
        Assert.Equal(new[] { 64, 67, 72 }, ChordSuperposition.Invert(triad, 1).ToArray()); // E G C
        Assert.Equal(new[] { 67, 72, 76 }, ChordSuperposition.Invert(triad, 2).ToArray()); // G C E

        // A seventh chord has the third inversion the table gives it: Cmaj7/B is B C E G.
        var seventh = Pitches(MiddleC, TriadQuality.Major, TriadQuality.Minor);  // C E G B
        Assert.Equal(new[] { 71, 72, 76, 79 }, ChordSuperposition.Invert(seventh, 3).ToArray());
    }
}

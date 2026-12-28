using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Views;
using Zylafaun.Views.Help;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C50 ninth amendment (his order 2026-12-28: "The cadence markers should explain what's happening in the
/// two beats before the cadence chord, the cadence chord, and the beat after the cadence chord").
/// </summary>
public class CadencePassageTests
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    /// <summary>Four staves, each note given as (its beat from 0, its crotchets, its pitch); the cadence arrives at beat 4.</summary>
    private static (Composition Piece, CompositionCadence Cadence) Piece(NoteCadenceKind kind, int goal, bool evaded, bool rises, params (int Beat, int Beats, int Pitch)[][] voices)
    {
        var c = new Composition(surfaceChannelCount: voices.Length, initialMeasureCount: 3);
        c.Idioms[0].Idiom = IdiomDefaults.Create(ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), IdiomOrigin.UserSpecified("test"), Syntax.DiatonicModalTempered);
        for (int v = 0; v < voices.Length; v++)
        {
            c.GetChannelMetadata(v + 1)!.Name = new[] { "Soprano", "Alto", "Tenor", "Bass" }[v];
            foreach (var (beat, beats, pitch) in voices[v])
                NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, (ulong)beat * Q, pitch, new MetricLength(4 / beats), 90, v + 1);
        }
        foreach (var n in Notes(c)) n.Notated = Spelled(n);
        return (c, new CompositionCadence(4 * Q, 2, new NoteCadenceRecord(1, NoteCadencePlace.Arrival, kind, rises, false, true, evaded, false, false, goal, 0,
            NoteCadenceVoicePart.ReachesTheGoal, 0, false, 0)));

        // The black keys are sharps here.
        static NotatedValue Spelled(ZyNote n)
        {
            n.Accidental = n.MidiNoteNum % 12 is 1 or 3 or 6 or 8 or 10 ? Accidental.Sharp : Accidental.Natural;
            return default;
        }
    }

    private static System.Collections.Generic.IEnumerable<ZyNote> Notes(Composition c) => c.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>();

    private static string[] Told((Composition Piece, CompositionCadence Cadence) at)
        => CadencePassageWords.Lines(at.Piece, at.Cadence).Select(l => (l.Heading ? "" : "  ") + GlossaryLinkedText.WithoutLinks(l.Text)).ToArray();

    /// <summary>E major, A major, F major: G sharp and C sharp leave the mode.</summary>
    [Fact]
    public void An_authentic_cadence_is_told_in_three_parts()
        => Assert.Equal(new[]
        {
            "The two beats before: E major (measure 1, beats 3 and 4)",
            "  Soprano: G sharp, the half step below the goal note A, outside the mode",
            "The cadence chord: A major (measure 2, beat 1, held 2 beats)",
            "  Soprano: rises a half step, G sharp to A, the goal note",
            "  Alto: rises a whole step, B to C sharp, the third, outside the mode",
            "  Tenor: holds E, the fifth",
            "  Bass: falls a fifth, E to A, the goal note",
            "The beat after: F major (measure 2, beat 3)",
            "  Alto: falls a half step, C sharp to C",
            "  Tenor: rests",
            "  Bass: falls a third, A to F",
        }, Told(Piece(NoteCadenceKind.LowestFromTheFifth, 9, false, true,
            new[] { (2, 2, 68), (4, 4, 69) }, new[] { (2, 2, 71), (4, 2, 73), (6, 2, 72) }, new[] { (2, 4, 64) }, new[] { (2, 2, 52), (4, 2, 45), (6, 2, 41) })));

    /// <summary>His occasion: piece 72, measure 17. The bass goes to C, not to the goal note E.</summary>
    [Fact]
    public void An_evaded_cadence_says_what_it_lacks()
        => Assert.Equal(new[]
        {
            "The two beats before: G major (measure 1, beats 3 and 4)",
            "  Soprano: D, the whole step below the goal note E",
            "The cadence chord: C major, no fifth (measure 2, beat 1)",
            "  Evaded: the lowest voice, the Bass, has C, not E",
            "  It makes an authentic cadence on C instead",
            "  Soprano: rises a whole step, D to E, the goal note, here the third",
            "  Alto: rises a half step, B to C, the root",
            "  Tenor: rises a fourth, G to C, the root",
            "  Bass: falls a fifth, G to C, the root",
            "The beat after: F major, A lowest (measure 2, beat 2)",
            "  Soprano: rises a half step, E to F",
            "  Alto: falls a fifth, C to F",
            "  Bass: falls a third, C to A",
        }, Told(Piece(NoteCadenceKind.LowestGoesElsewhere, 4, true, true,
            new[] { (2, 2, 62), (4, 1, 64), (5, 1, 65) }, new[] { (2, 2, 59), (4, 1, 60), (5, 1, 53) }, new[] { (2, 2, 55), (4, 2, 60) }, new[] { (2, 2, 55), (4, 1, 48), (5, 1, 45) })));

    /// <summary>C50 tenth amendment: his alteration of that chord (2026-12-28). The Alto sings G, not C; the Tenor's
    /// C is two notes.</summary>
    [Fact]
    public void The_same_cadence_with_his_fifth_in_the_chord()
        => Assert.Equal(new[]
        {
            "The two beats before: G major (measure 1, beats 3 and 4)",
            "  Soprano: D, the whole step below the goal note E",
            "The cadence chord: C major (measure 2, beat 1)",
            "  Evaded: the lowest voice, the Bass, has C, not E",
            "  It makes an authentic cadence on C instead; no voice rises by step to C",
            "  Soprano: rises a whole step, D to E, the goal note, here the third",
            "  Alto: falls a third, B to G, the fifth",
            "  Tenor: rises a fourth, G to C, the root",
            "  Bass: falls a fifth, G to C, the root",
            "The beat after: F major, A lowest (measure 2, beat 2)",
            "  Soprano: rises a half step, E to F",
            "  Alto: falls a whole step, G to F",
            "  Tenor: repeats C",
            "  Bass: falls a third, C to A",
        }, Told(Piece(NoteCadenceKind.LowestGoesElsewhere, 4, true, true,
            new[] { (2, 2, 62), (4, 1, 64), (5, 1, 65) }, new[] { (2, 2, 59), (4, 1, 55), (5, 1, 53) }, new[] { (2, 2, 55), (4, 1, 60), (5, 1, 60) }, new[] { (2, 2, 55), (4, 1, 48), (5, 1, 45) })));

    /// <summary>C50 tenth amendment: the cadence's name is read from the notes, so an edit changes it.</summary>
    [Fact]
    public void The_name_of_a_cadence_follows_an_edit()
    {
        var (piece, cadence) = Piece(NoteCadenceKind.LowestFromTheFifth, 0, false, true,
            new[] { (2, 2, 71), (4, 4, 72) }, new[] { (2, 2, 62), (4, 4, 64) }, new[] { (2, 2, 55), (4, 4, 48) });
        foreach (var n in Notes(piece).Where(n => n.AbsoluteStartTime == 4 * Q))
            n.Annotation = new NoteAnnotationRecord(n.MidiNoteNum, 0, 0, NoteBindingKind.FreeDraw, 255, -1, 0, 0, new System.Collections.Generic.List<NoteChargeEntry>(), cadence.Cadence);
        string Name() => GlossaryLinkedText.WithoutLinks(EventPropertiesDialog.CadenceLines(CompositionCadences.Read(piece).Single())[0]);
        void Change(int from, int to) { var note = Notes(piece).First(n => n.MidiNoteNum == from); note.MidiNoteNum = to; note.AlteredByUser = true; }

        Assert.Equal("Authentic cadence on C, measure 2", Name());
        Change(55, 50); Assert.Equal("Stepwise cadence (clausula vera) on C, measure 2", Name());
        Change(50, 49); Assert.Equal("Phrygian cadence on C, measure 2", Name());
        Change(48, 45); Assert.Equal("Evaded cadence, directed to C, measure 2", Name());
        Change(45, 48); Change(49, 55); Change(71, 67);
        Assert.Equal("No voice rises by step to C", EventPropertiesDialog.CadenceLines(CompositionCadences.Read(piece).Single())[^1]);
    }

    [Fact]
    public void A_suspension_is_told_with_the_note_it_falls_to_and_a_rest_of_all_voices_after_the_chord()
    {
        var at = Piece(NoteCadenceKind.LowestFromTheFifth, 0, false, true,
            new[] { (1, 2, 72), (3, 1, 71), (4, 2, 72) }, new[] { (4, 2, 67) }, new[] { (2, 2, 62), (4, 2, 64) }, new[] { (2, 2, 55), (4, 2, 48) });
        foreach (var n in Notes(at.Piece).Where(n => n.MidiNoteNum == 72 && n.AbsoluteStartTime < 4 * Q)) n.Role = CounterpointNoteRole.Make(DissonanceRole.Suspension43);
        at.Cadence = at.Cadence with { Suspension = new CadenceSuspension(1, "4-3") };
        Assert.Equal(new[]
        {
            "The two beats before: G major (measure 1, beats 3 and 4)",
            "  Soprano: C, held over, is a 4-3 suspension and falls to B, the half step below the goal note C",
            "  Alto: rests",
            "The cadence chord: C major (measure 2, beat 1, held 2 beats)",
            "  Soprano: rises a half step, B to C, the goal note",
            "  Alto: enters on G, the fifth",
            "  Tenor: rises a whole step, D to E, the third",
            "  Bass: falls a fifth, G to C, the goal note",
            "The beat after: every voice rests (measure 2, beat 3)",
        }, Told(at));
    }

    /// <summary>A chord without its third, held to the end of the piece; and a composition with no notes there.</summary>
    [Fact]
    public void A_last_chord_without_a_third_ends_the_piece()
    {
        var told = Told(Piece(NoteCadenceKind.LowestStepsDownAWholeTone, 4, false, false,
            new[] { (2, 2, 69), (4, 4, 71), (8, 4, 71) }, new[] { (2, 2, 54), (4, 4, 52), (8, 4, 52) }));
        Assert.Contains("The cadence chord: E and B, no third (measure 2, beat 1, held 8 beats)", told);
        Assert.Equal("The beat after: the piece has ended", told[^1]);
        Assert.Empty(CadencePassageWords.Lines(null, new CompositionCadence(0, 1, Piece(NoteCadenceKind.NotCompleted, 0, false, false).Cadence.Cadence)));
    }
}

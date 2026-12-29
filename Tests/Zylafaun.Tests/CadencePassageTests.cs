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

    /// <summary>E major, A major, F major: G sharp and C sharp leave the mode. Twelfth amendment: summaries, no
    /// voice's moves.</summary>
    [Fact]
    public void An_authentic_cadence_is_told_in_three_parts()
        => Assert.Equal(new[]
        {
            "The two beats before: E major (measure 1, beats 3 and 4)",
            "  Its root, E, is a fifth above the goal note A",
            "  Step below the goal note A: G sharp, a half step, in the Soprano, outside the mode",
            "The cadence chord: A major (measure 2, beat 1, held 2 beats)",
            "  On the first beat of the measure, the strongest",
            "  Top voice: the Alto, on C sharp, the third",
            "  The Tenor holds over; the others strike it",
            "  Outside the mode: C sharp (Alto)",
            "The beat after: F major (measure 2, beat 3)",
            "  The Tenor rests; the others sing on",
        }, Told(Piece(NoteCadenceKind.LowestFromTheFifth, 9, false, true,
            new[] { (2, 2, 68), (4, 4, 69) }, new[] { (2, 2, 71), (4, 2, 73), (6, 2, 72) }, new[] { (2, 4, 64) }, new[] { (2, 2, 52), (4, 2, 45), (6, 2, 41) })));

    /// <summary>His occasion: piece 72, measure 17. The bass goes to C, not to the goal note E.</summary>
    [Fact]
    public void An_evaded_cadence_says_what_it_lacks()
        => Assert.Equal(new[]
        {
            "The two beats before: G major (measure 1, beats 3 and 4)",
            "  Its root, G, is a minor third above the goal note E",
            "  Step below the goal note E: D, a whole step, in the Soprano",
            "The cadence chord: C major, no fifth (measure 2, beat 1)",
            "  Evaded: the lowest voice, the Bass, has C, not E",
            "  It makes an authentic cadence on C instead",
            "  On the first beat of the measure, the strongest",
            "  Top voice: the Soprano, on E, the goal note, here the third",
            "  All four voices strike it",
            "The beat after: F major, A lowest (measure 2, beat 2)",
            "  Every voice sings on",
        }, Told(Piece(NoteCadenceKind.LowestGoesElsewhere, 4, true, true,
            new[] { (2, 2, 62), (4, 1, 64), (5, 1, 65) }, new[] { (2, 2, 59), (4, 1, 60), (5, 1, 53) }, new[] { (2, 2, 55), (4, 2, 60) }, new[] { (2, 2, 55), (4, 1, 48), (5, 1, 45) })));

    /// <summary>C50 tenth amendment: his alteration of that chord (2026-12-28). The Alto sings G, not C; the Tenor's
    /// C is two notes.</summary>
    [Fact]
    public void The_same_cadence_with_his_fifth_in_the_chord()
        => Assert.Equal(new[]
        {
            "The two beats before: G major (measure 1, beats 3 and 4)",
            "  Its root, G, is a minor third above the goal note E",
            "  Step below the goal note E: D, a whole step, in the Soprano",
            "The cadence chord: C major (measure 2, beat 1)",
            "  Evaded: the lowest voice, the Bass, has C, not E",
            "  It makes an authentic cadence on C instead; no voice rises by step to C",
            "  On the first beat of the measure, the strongest",
            "  Top voice: the Soprano, on E, the goal note, here the third",
            "  All four voices strike it",
            "The beat after: F major, A lowest (measure 2, beat 2)",
            "  Every voice sings on",
        }, Told(Piece(NoteCadenceKind.LowestGoesElsewhere, 4, true, true,
            new[] { (2, 2, 62), (4, 1, 64), (5, 1, 65) }, new[] { (2, 2, 59), (4, 1, 55), (5, 1, 53) }, new[] { (2, 2, 55), (4, 1, 60), (5, 1, 60) }, new[] { (2, 2, 55), (4, 1, 48), (5, 1, 45) })));

    /// <summary>The lowest voice steps down a half step to the goal while the top voice rises a whole step to it.</summary>
    [Fact]
    public void A_Phrygian_cadence_tells_the_step_from_below_and_the_step_from_above()
        => Assert.Equal(new[]
        {
            "The two beats before: D minor, F lowest (measure 1, beats 3 and 4)",
            "  Its root, D, is a whole step below the goal note E",
            "  Step below the goal note E: D, a whole step, in the Soprano",
            "  Step above the goal note E: F, a half step, in the Tenor",
            "The cadence chord: E and B, no third (measure 2, beat 1, held 2 beats)",
            "  On the first beat of the measure, the strongest",
            "  Top voice: the Soprano, on E, the goal note",
            "  All three voices strike it",
            "The beat after: every voice rests (measure 2, beat 3)",
        }, Told(Piece(NoteCadenceKind.LowestStepsDownASemitone, 4, false, true,
            new[] { (2, 2, 62), (4, 2, 64) }, new[] { (2, 2, 57), (4, 2, 59) }, new[] { (2, 2, 53), (4, 2, 52) })));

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
        var read = CompositionCadences.Read(piece).Single();
        Assert.Equal("No voice rises by step to C", EventPropertiesDialog.CadenceLines(read)[^1]);
        // Said once: the part before the chord does not say it again.
        Assert.DoesNotContain(CadencePassageWords.Lines(piece, read), l => l.Text.StartsWith("No voice has the step"));
    }

    /// <summary>The suspension that prepares the cadence stands in the lines above the parts; in the chord before, the
    /// held note counts as the note it falls to. Another dissonance of a beat or longer is told.</summary>
    [Fact]
    public void A_suspension_counts_as_the_note_it_falls_to_and_all_voices_rest_after_the_chord()
    {
        var at = Piece(NoteCadenceKind.LowestFromTheFifth, 0, false, true,
            new[] { (1, 2, 72), (3, 1, 71), (4, 2, 72) }, new[] { (4, 2, 67) }, new[] { (2, 2, 62), (4, 2, 64) }, new[] { (2, 2, 55), (4, 2, 48) });
        foreach (var n in Notes(at.Piece).Where(n => n.MidiNoteNum == 72 && n.AbsoluteStartTime < 4 * Q)) n.Role = CounterpointNoteRole.Make(DissonanceRole.Suspension43);
        at.Cadence = at.Cadence with { Suspension = new CadenceSuspension(1, "4-3") };
        Assert.Equal(new[]
        {
            "The two beats before: G major (measure 1, beats 3 and 4)",
            "  Its root, G, is a fifth above the goal note C",
            "  Step below the goal note C: B, a half step, in the Soprano",
            "The cadence chord: C major (measure 2, beat 1, held 2 beats)",
            "  On the first beat of the measure, the strongest",
            "  Top voice: the Soprano, on C, the goal note",
            "  All four voices strike it",
            "The beat after: every voice rests (measure 2, beat 3)",
        }, Told(at));

        foreach (var n in Notes(at.Piece).Where(n => n.MidiNoteNum == 62)) n.Role = CounterpointNoteRole.Make(DissonanceRole.PassingTone);
        Assert.Contains("  Dissonance: D in the Tenor, a passing tone", Told(at));
    }

    /// <summary>C50 thirteenth amendment (his "not only for the user, but for the system"): the qualities are values
    /// a caller with no window reads. The same notes, the cadence's chord taken at three places of the measure.</summary>
    [Fact]
    public void The_qualities_are_values_the_system_reads()
    {
        // F major, then C major from beat 3 of measure 1; the Bass comes to C from its fourth.
        var at = Piece(NoteCadenceKind.LowestFromTheFourth, 0, false, false,
            new[] { (0, 2, 69), (2, 1, 67), (3, 1, 67), (4, 2, 67) }, new[] { (0, 4, 60), (4, 2, 64) },
            new[] { (0, 2, 53), (2, 1, 48), (3, 1, 48), (4, 2, 48) });
        var q = CadenceQualities.Read(at.Piece, at.Cadence with { Arrival = 2 * Q })!;
        Assert.Equal(CadenceBeatStrength.StrongBeat, q.Beat);
        Assert.Equal((5, true, "F"), (q.ChordBefore!.RootAboveGoal, q.ChordBefore.HoldsTheGoalNote, q.ChordBefore.Chord.RootName));
        Assert.Empty(q.StepsToTheGoal);
        Assert.Equal(("Soprano", 67), (q.TopVoice!.Voice, q.TopVoice.Note.Pitch));
        Assert.Equal(new[] { "Soprano", "Tenor" }, q.VoicesThatStrike);
        Assert.Equal(new[] { "Alto" }, q.VoicesThatHoldOver);
        Assert.Equal(CadenceLack.Nothing, q.Lacks);
        var told = Told((at.Piece, at.Cadence with { Arrival = 2 * Q }));
        Assert.Contains("  Its root, F, is a fourth above the goal note C; C sounds in it already", told);
        Assert.Contains("  On beat 3 of 4, a strong beat", told);

        Assert.Equal(CadenceBeatStrength.WeakBeat, CadenceQualities.Read(at.Piece, at.Cadence with { Arrival = 3 * Q })!.Beat);
        Assert.Contains("  On beat 4 of 4, a weak beat", Told((at.Piece, at.Cadence with { Arrival = 3 * Q })));
        Assert.Equal(CadenceBeatStrength.FirstBeatOfTheMeasure, CadenceQualities.Read(at.Piece, at.Cadence)!.Beat);

        Assert.Equal(new[] { CadenceBeatStrength.FirstBeatOfTheMeasure, CadenceBeatStrength.WeakBeat, CadenceBeatStrength.WeakBeat },
            new[] { 1, 2, 3 }.Select(b => CadenceQualities.StrengthOf(b, 3)));
        Assert.Equal(CadenceBeatStrength.StrongBeat, CadenceQualities.StrengthOf(4, 6));
        Assert.Equal(CadenceBeatStrength.StrongBeat, CadenceQualities.StrengthOf(7, 9));
        Assert.Equal(CadenceBeatStrength.WeakBeat, CadenceQualities.StrengthOf(2, 2));
        // An evaded cadence: what it lacks and what it makes instead, as values.
        var e = Piece(NoteCadenceKind.LowestGoesElsewhere, 4, true, true,
            new[] { (2, 2, 62), (4, 1, 64) }, new[] { (2, 2, 59), (4, 1, 55) }, new[] { (2, 2, 55), (4, 1, 60) }, new[] { (2, 2, 55), (4, 1, 48) });
        var evaded = CadenceQualities.Read(e.Piece, e.Cadence)!;
        Assert.Equal(CadenceLack.LowestVoiceHasAnotherNote, evaded.Lacks);
        Assert.Equal((NoteCadenceKind.LowestFromTheFifth, 48, false), (evaded.MadeInstead!.Kind, evaded.MadeInstead.On.Pitch, evaded.MadeInstead.AVoiceRisesByStep));
        Assert.Equal(("Soprano", true, false), (evaded.StepsToTheGoal.Single().Voice, evaded.StepsToTheGoal.Single().FromBelow, evaded.StepsToTheGoal.Single().HalfStep));
    }

    /// <summary>A chord without its third, held to the end of the piece; and a composition with no notes there.</summary>
    [Fact]
    public void A_last_chord_without_a_third_ends_the_piece()
    {
        var told = Told(Piece(NoteCadenceKind.LowestStepsDownAWholeTone, 4, false, false,
            new[] { (2, 2, 69), (4, 4, 71), (8, 4, 71) }, new[] { (2, 2, 54), (4, 4, 52), (8, 4, 52) }));
        Assert.Contains("The cadence chord: E and B, no third (measure 2, beat 1, held 8 beats)", told);
        Assert.Contains("  Step above the goal note E: F sharp, a whole step, in the Alto, outside the mode", told);
        // The lines above the parts say that no voice rises by step; it is not said twice.
        Assert.DoesNotContain(told, l => l.Contains("No voice has the step"));
        Assert.Equal("The beat after: the piece has ended", told[^1]);
        Assert.Empty(CadencePassageWords.Lines(null, new CompositionCadence(0, 1, Piece(NoteCadenceKind.NotCompleted, 0, false, false).Cadence.Cadence)));
    }
}

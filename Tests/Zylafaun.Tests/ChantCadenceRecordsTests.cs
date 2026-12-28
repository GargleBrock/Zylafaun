using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C50 eleventh amendment (2026-12-28; of piece 296: "There is no cadence marker in the
/// annotations lane either"): the cadences of the chant in Early organum and Drone, an occursus
/// where an added voice meets the chant in unison, a clausula where the chant closes alone.
/// </summary>
public class ChantCadenceRecordsTests
{
    private const long Q = (long)ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    private static VoiceEvent Note(long start, long length, int pitch) => new(start * Q, length * Q, pitch);

    private static ComposedVoice Voice(string name, params VoiceEvent[] notes) =>
        new(name, Above: false, StackIndex: 1, notes, new[] { (IReadOnlyList<VoiceEvent>)notes }, Array.Empty<RuleViolation>());

    // F E D, a crotchet's rest; G A, a minim's rest; E D.
    private static readonly VoiceEvent[] Chant =
    {
        Note(0, 1, 65), Note(1, 1, 64), Note(2, 1, 62), Note(4, 1, 67), Note(5, 1, 69), Note(8, 1, 64), Note(9, 3, 62),
    };

    // Meets the chant on the first D and on the last; a fourth below it on the A.
    private static readonly VoiceEvent[] Added =
    {
        Note(0, 1, 60), Note(1, 1, 60), Note(2, 1, 62), Note(4, 1, 62), Note(5, 1, 64), Note(8, 1, 60), Note(9, 3, 62),
    };

    [Fact]
    public void EveryBreathOfTheChantEndsACadence_AnOccursusWhereTheVoicesMeet_AClausulaWhereTheyDoNot()
    {
        var (chant, voices) = ChantCadenceRecords.Write(Chant, new[] { Voice("Organal voice", Added) }, final: 62);

        foreach (var line in new[] { chant, voices.Single().Events })
        {
            var arrivals = line.Where(n => n.Annotation?.Cadence?.Place == NoteCadencePlace.Arrival).ToList();
            Assert.Equal(new[] { 2 * Q, 5 * Q, 9 * Q }, arrivals.Select(n => n.StartChronons));
            var told = arrivals.Select(n => n.Annotation!.Cadence!).ToList();
            Assert.Equal(new[] { NoteCadenceKind.Occursus, NoteCadenceKind.Clausula, NoteCadenceKind.Occursus }, told.Select(c => c.Kind));
            // The first stands inside a phrase, the second at a phrase's end, the third at the piece's.
            Assert.Equal(new[] { false, true, true }, told.Select(c => c.Full));
            Assert.Equal(new[] { false, false, true }, told.Select(c => c.EndsThePiece));
            Assert.Equal(new[] { 2, 9, 2 }, told.Select(c => c.GoalPitchClass));
            Assert.Equal(new[] { 0, 7, 0 }, told.Select(c => c.GoalAboveFinal));
            // The note before each arrival is told as the last before it.
            Assert.Equal(new[] { 1 * Q, 4 * Q, 8 * Q },
                line.Where(n => n.Annotation?.Cadence?.Place == NoteCadencePlace.LastBeforeArrival).Select(n => n.StartChronons));
        }
        Assert.All(chant.Where(n => n.Annotation is not null), n => Assert.Equal(NoteBindingKind.Chant, n.Annotation!.Binding));
        Assert.All(voices.Single().Events.Where(n => n.Annotation is not null), n => Assert.Equal(NoteBindingKind.StylesRule, n.Annotation!.Binding));
        // What each voice does: the chant falls to D and rises to A; the added voice rises to D.
        Assert.Equal(new[] { NoteCadenceVoicePart.FallsByStep, NoteCadenceVoicePart.RisesByStep, NoteCadenceVoicePart.FallsByStep }, PartsOf(chant));
        Assert.Equal(new[] { NoteCadenceVoicePart.RisesByStep, NoteCadenceVoicePart.StrikesAnotherNote, NoteCadenceVoicePart.RisesByStep }, PartsOf(voices.Single().Events));
        // No note is changed.
        Assert.Equal(Chant, chant.Select(n => n with { Annotation = null }));
        Assert.Equal(Added, voices.Single().Events.Select(n => n with { Annotation = null }));

        static IEnumerable<NoteCadenceVoicePart> PartsOf(IReadOnlyList<VoiceEvent> line) =>
            line.Where(n => n.Annotation?.Cadence?.Place == NoteCadencePlace.Arrival).Select(n => n.Annotation!.Cadence!.VoicePart);
    }

    [Fact]
    public void OverADrone_EveryCadenceIsAClausula_ThoughTheDroneSoundsTheSameTone_AndTheDroneIsLeftAsItIs()
    {
        var drone = Voice("Drone", Note(0, 3, 62), Note(4, 2, 62), Note(8, 4, 62));
        var (chant, voices) = ChantCadenceRecords.Write(Chant, new[] { drone }, final: 62);
        Assert.Same(drone, voices.Single());
        Assert.Equal(3, chant.Count(n => n.Annotation?.Cadence is { Place: NoteCadencePlace.Arrival, Kind: NoteCadenceKind.Clausula }));
    }

    // ── in the score, as its notes stand (C50 tenth amendment) ──────────────

    private static Composition Score()
    {
        var (chant, voices) = ChantCadenceRecords.Write(Chant, new[] { Voice("Organal voice", Added) }, final: 62);
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 3);
        foreach (var (channel, line) in new[] { (1, (IReadOnlyList<VoiceEvent>)chant), (2, voices.Single().Events) })
        {
            foreach (var n in line)
                NotePlacement.PlaceNote(score.Measures.ToList(), score.ChannelCount, (ulong)n.StartChronons, n.Pitch,
                    new MetricLength(n.LengthChronons == Q ? 4 : 2, n.LengthChronons == Q ? 0 : 1), 90, channel);
            foreach (var placed in NotesOf(score, channel))
                placed.Annotation = line.Single(n => n.StartChronons == (long)placed.AbsoluteStartTime).Annotation;
        }
        return score;
    }

    private static List<ZyNote> NotesOf(Composition score, int channel) =>
        score.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>().Where(n => n.Channel == channel).OrderBy(n => n.AbsoluteStartTime).ToList();

    [Fact]
    public void TheSquaresAreNamedByTheSamePlainRule_AndNotByTheLowestVoicesMotion()
    {
        var found = CompositionCadences.Read(Score());
        Assert.Equal(new[] { NoteCadenceKind.Occursus, NoteCadenceKind.Clausula, NoteCadenceKind.Occursus }, found.Select(c => c.Cadence.Kind));
        Assert.All(found, c => Assert.False(c.Cadence.Evaded));
        Assert.Equal(new[] { "[Occursus](glossary:occursus) on D, measure 1", "Inside a [phrase](glossary:phrase)", "D is the mode's [final](glossary:final-finalis)" },
            EventPropertiesDialog.CadenceLines(found[0]));
        Assert.Equal(new[] { "[Clausula](glossary:clausula-clausula-vera) on A, measure 2", "Inside the piece, at the end of a [phrase](glossary:phrase)",
                "A is a fifth above the mode's [final](glossary:final-finalis), D" },
            EventPropertiesDialog.CadenceLines(found[1]));
        Assert.Equal("The piece's last cadence", EventPropertiesDialog.CadenceLines(found[2])[1]);
    }

    [Fact]
    public void AnEditChangesTheName_AndTheGoalNoteWithTheChant()
    {
        var score = Score();
        // The added voice no longer meets the chant on the first D; it does on the A, now a G.
        NotesOf(score, 2)[2].MidiNoteNum = 57;
        NotesOf(score, 1)[4].MidiNoteNum = 67;
        NotesOf(score, 2)[4].MidiNoteNum = 67;
        var found = CompositionCadences.Read(score);
        Assert.Equal(new[] { NoteCadenceKind.Clausula, NoteCadenceKind.Occursus, NoteCadenceKind.Occursus }, found.Select(c => c.Cadence.Kind));
        Assert.Equal((7, 5), (found[1].Cadence.GoalPitchClass, found[1].Cadence.GoalAboveFinal));
    }
}

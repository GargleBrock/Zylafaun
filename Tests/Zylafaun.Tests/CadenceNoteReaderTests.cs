using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Services.Serialization;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// C50 fifth amendment (his order 2026-12-15): a note's annotations say whether it belongs to a
/// cadence's approach or to its final event, and which kind of cadence it is, read from the
/// notes as finally written. Four voices over a silent given line of four bars; the goal D is
/// reached at bar 4.
/// </summary>
public class CadenceNoteReaderTests
{
    private const long Bar = 480;

    private static readonly NoteAnnotationRecord Bare = new(0, 0, 0, NoteBindingKind.FreeDraw, 255, -1, 0, 0, new List<NoteChargeEntry>());

    private static VoiceEvent Note(double bar, double bars, int pitch, DissonanceRole dissonance = DissonanceRole.None)
        => new((long)(bar * Bar), (long)(bars * Bar), pitch, CounterpointNoteRole.Make(dissonance), default, Bare);

    private static SolvedVoice Voice(string name, params VoiceEvent[] notes)
        => new(new FreeVoiceSlotSpec(name, Above: true, StackIndex: 1, new Ambitus(36, 90)), notes, new List<RuleViolation>());

    /// <summary>The soprano rises C sharp to D, the bass moves as asked, the alto strikes the
    /// fifth, the tenor holds G over the arrival and falls to F.</summary>
    private static List<SolvedVoice> Read(int bassBefore, int bassAt, CadenceGrade grade = CadenceGrade.Full,
        bool suspended = false, int sopranoBefore = 73, int altoBefore = 64, int altoAt = 69)
    {
        var given = Enumerable.Range(0, 5).Select(i => new VoiceEvent(i * Bar, Bar, 62)).ToList();
        var plan = new CadencePlanEntry(0, grade, 62, new[]
        {
            new CadenceVoicePlan(0, CadenceRole.Cantizans, CadenceDevice.None, new List<PlannedShape>(),
                new[] { new PlannedPitch(2, -1, 73), new PlannedPitch(3, 0, 74, ClosingTone: true) }),
            new CadenceVoicePlan(3, CadenceRole.Basizans, CadenceDevice.None, new List<PlannedShape>(),
                new[] { new PlannedPitch(3, 0, 50, ClosingTone: true) }),
        });
        var slots = Enumerable.Range(0, 4).Select(i => new FreeVoiceSlotSpec("v" + i, true, i + 1, new Ambitus(36, 90))).ToList();
        var request = new JointVoiceSearchRequest(
            new List<FixedVoiceSpec> { new("Frame", given, JudgePairwise: false, Sounding: false) }, slots,
            new List<(ulong, ulong)> { (0UL, (ulong)(4 * Bar)), ((ulong)(4 * Bar), (ulong)(5 * Bar)) },
            new ModeContext(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true),
            RuleWeights.None, Seed: 1, CadencePlans: new[] { plan }, CaptureAnnotations: true);
        return CadenceNoteReader.Complete(new List<SolvedVoice>
        {
            Voice("Soprano", Note(0, 1, 72), Note(1, 1, 69),
                Note(2, 0.5, 74, suspended ? DissonanceRole.Suspension43 : DissonanceRole.None), Note(2.5, 0.5, sopranoBefore), Note(3, 1, 74), Note(4, 1, 76)),
            Voice("Alto", Note(0, 3, altoBefore), Note(3, 1, altoAt)),
            Voice("Tenor", Note(0, 2, 60), Note(2, 1.5, 55), Note(3.5, 0.5, 53)),
            Voice("Bass", Note(0, 2, 53), Note(2, 1, bassBefore), Note(3, 1, bassAt)),
        }, request);
    }

    private static NoteAnnotationRecord Of(List<SolvedVoice> voices, int voice, double bar)
        => voices[voice].Events.Single(e => e.StartChronons == (long)(bar * Bar)).Annotation!;

    [Fact]
    public void Each_note_says_where_in_the_cadence_it_stands()
    {
        var read = Read(bassBefore: 57, bassAt: 50);
        Assert.Null(Of(read, 0, 0).Cadence);                                        // long before it
        Assert.Equal(NoteCadencePlace.Approach, Of(read, 0, 2).Cadence!.Place);
        Assert.Equal(2, Of(read, 0, 2).Cadence!.NotesBeforeArrival);
        Assert.Equal(NoteCadencePlace.LastBeforeArrival, Of(read, 0, 2.5).Cadence!.Place);
        Assert.Equal(NoteCadencePlace.Arrival, Of(read, 0, 3).Cadence!.Place);
        Assert.Equal(NoteCadencePlace.HeldOverArrival, Of(read, 2, 2).Cadence!.Place);
        Assert.Equal(NoteCadencePlace.AfterArrival, Of(read, 2, 3.5).Cadence!.Place);
        Assert.Null(Of(read, 0, 4).Cadence);                                        // the next phrase
    }

    [Fact]
    public void Each_voice_says_what_it_does_at_the_arrival()
    {
        var read = Read(bassBefore: 57, bassAt: 50);
        Assert.Equal(NoteCadenceVoicePart.RisesByStep, Of(read, 0, 3).Cadence!.VoicePart);
        Assert.Equal(NoteCadenceVoicePart.StrikesAnotherNote, Of(read, 1, 3).Cadence!.VoicePart);
        Assert.Equal(7, Of(read, 1, 3).Cadence!.ArrivalAboveGoal);
        Assert.Equal(NoteCadenceVoicePart.HoldsOver, Of(read, 2, 2).Cadence!.VoicePart);
        Assert.Equal("holds a fourth above D over the arrival",
            EventPropertiesDialog.CadenceVoicePartText(Of(read, 2, 2).Cadence!, "D"));
    }

    [Theory]
    [InlineData(57, 50, "authentic cadence")]                        // A falls a fifth to D
    [InlineData(45, 50, "authentic cadence")]                        // A rises a fourth to D
    [InlineData(55, 50, "plagal cadence")]                           // G falls a fourth to D
    [InlineData(52, 50, "stepwise cadence (clausula vera)")]
    [InlineData(51, 50, "Phrygian cadence")]
    [InlineData(45, 46, "evaded cadence")]                           // A rises to B flat
    public void The_kind_of_cadence_is_read_from_the_lowest_voice(int before, int at, string expected)
        => Assert.Equal(expected, EventPropertiesDialog.CadenceKindText(Of(Read(before, at), 0, 3).Cadence!));

    /// <summary>The alto falls E to D and the bass rises A to the same D: the bass is the lowest.</summary>
    [Fact]
    public void Where_two_voices_share_the_lowest_note_the_one_from_below_is_the_lowest_voice()
        => Assert.Equal("authentic cadence", EventPropertiesDialog.CadenceKindText(
            Of(Read(45, 50, altoBefore: 52, altoAt: 50), 0, 3).Cadence!));

    [Fact]
    public void A_suspension_and_a_missing_rising_step_are_told()
    {
        Assert.Equal("authentic cadence, with a suspension",
            EventPropertiesDialog.CadenceKindText(Of(Read(57, 50, suspended: true), 3, 3).Cadence!));
        Assert.Equal("authentic cadence, no voice rising by step",
            EventPropertiesDialog.CadenceKindText(Of(Read(57, 50, sopranoBefore: 76), 3, 3).Cadence!));
    }

    [Fact]
    public void The_place_in_the_mode_and_over_the_lowest_voice_is_told()
    {
        var read = Read(57, 50);
        Assert.Equal((1, 7, 19), (Of(read, 1, 3).Phrase, Of(read, 1, 3).AboveFinal, Of(read, 1, 3).AboveLowestVoice));
        Assert.Equal(-1, Of(read, 3, 3).AboveLowestVoice);
        Assert.Equal(2, Of(read, 0, 4).Phrase);
        Assert.Equal(-3, Of(read, 0, 4).AboveLowestVoice);
    }

    [Fact]
    public void The_cadence_is_kept_in_the_composition_file()
    {
        var record = Of(Read(57, 50), 0, 3);
        var note = new ZyNote(startTime: 0, duration: 480, pitch: 74, velocity: 80, channel: 1, sourceKind: EventSourceKind.Generated)
        { MetricChronons = 480, Annotation = record };
        string json = System.Text.Json.JsonSerializer.Serialize(CompositionMapper.ToDto(note).NoteAnnotation);
        var dto = CompositionMapper.ToDto(note);
        dto.NoteAnnotation = System.Text.Json.JsonSerializer.Deserialize<Zylafaun.Services.Serialization.Dtos.NoteAnnotationDto>(json);
        Assert.Equal(record, Assert.IsType<ZyNote>(CompositionMapper.FromDto(dto)).Annotation);
    }
}

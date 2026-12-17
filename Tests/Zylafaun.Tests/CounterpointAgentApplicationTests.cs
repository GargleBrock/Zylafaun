using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// C126 step 3 (2026-11-09): the counterpoint agent applied over a span of a score — its mode
/// from the score's idiom, its melody and standing material from the span, its voices written
/// into new channels over the span.
/// </summary>
public class CounterpointAgentApplicationTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    /// <summary>A 4/4 score of <paramref name="bars"/> bars with two surface channels.</summary>
    private static Composition Score(int bars) => new(surfaceChannelCount: 2, initialMeasureCount: bars);

    /// <summary>The n-th surface channel's index, in score order (the indices are the key manager's, not 0 and 1).</summary>
    private static int Ch(Composition score, int n) => score.GetSurfaceChannelsByScoreOrder().ElementAt(n).ChannelIndex;

    private static void NameTheMode(Composition score, string modeSymbol, int? tonicMidi)
    {
        var record = score.Idioms[0];
        record.Name = "Modal";
        record.Idiom = IdiomDefaults.DefaultCMajorLike();
        record.StyleName = "Late Renaissance polyphony";
        var attribute = new ZyAttribute { Name = "Mode", AttributeType = AttributeType.Idiomatic };
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = modeSymbol });
        if (tonicMidi is int t)
            attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Tonic, ValueType = "int64", Value = t.ToString() });
        record.Attributes.TryAdd(attribute);
    }

    /// <summary>Whole notes on <paramref name="channel"/> from <paramref name="firstBar"/> (1-based), one per bar.</summary>
    private static void PutWholeNotes(Composition score, int channel, int firstBar, params int[] pitches)
    {
        for (int i = 0; i < pitches.Length; i++)
        {
            var measure = score.GetMeasure(firstBar + i)!;
            var bar = measure.GetChannelBar(channel)!;
            var note = new ZyNote(0UL, W, pitches[i], velocity: 90, channel: channel, sourceKind: EventSourceKind.User)
            {
                AbsoluteStartTime = measure.StartTime,
                MetricChronons = W,
                MeasureNumber = measure.MeasureNumber,
            };
            bar.AddEvent(note, score);
        }
    }

    private static CounterpointStyleAgentDefinition Agent(SubjectSourceApproach source) =>
        CounterpointStyleAgentDefinition.CreateNew(
            "Span test agent",
            new List<TextureUnitEntry> { new("organum-a", 1.0, FreeVoicesAbove: 1, FreeVoicesBelow: 0) })
        with
        {
            StyleLabel = "Late Renaissance polyphony",
            StyleYear = 1570,
            RealizationManner = "StyleApproximation",
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { SubjectSource = source },
        };

    private static IReadOnlyList<ZyNote> NotesOn(Composition score, int channel) => score.Measures
        .Select(m => m.GetChannelBar(channel))
        .Where(b => b is not null)
        .SelectMany(b => b!.Events.OfType<ZyNote>())
        .OrderBy(n => n.AbsoluteStartTime)
        .ToList();

    [Fact]
    public void TheModeIsReadFromTheIdiomsModeAndTonic()
    {
        var score = Score(4);
        NameTheMode(score, "Hypodorian", 67); // G Hypodorian
        var mode = CounterpointModeReader.ModeOver(score, new ChrononSpan(0, W), out _);
        Assert.NotNull(mode);
        Assert.Equal(PolyphonyMode.Dorian, mode!.Mode);
        Assert.Equal(ModeAmbitus.Plagal, mode.Ambitus);
        Assert.Equal(7, mode.Key.TonicPitchClass);
    }

    [Fact]
    public void WithoutATonic_TheModesOwnFinalStands()
    {
        var score = Score(4);
        NameTheMode(score, "Phrygian", null);
        var mode = CounterpointModeReader.ModeOver(score, new ChrononSpan(0, W), out _);
        Assert.Equal(4, mode!.Key.TonicPitchClass); // E
    }

    [Theory]
    [InlineData("Hypolydian", PolyphonyMode.Lydian, ModeAmbitus.Plagal)]
    [InlineData("Mixolydian", PolyphonyMode.Mixolydian, ModeAmbitus.Authentic)]
    // Ruling C170 (2026-12-04): Aeolian and Ionian, each authentic and plagal.
    [InlineData("Aeolian", PolyphonyMode.Aeolian, ModeAmbitus.Authentic)]
    [InlineData("Hypoaeolian", PolyphonyMode.Aeolian, ModeAmbitus.Plagal)]
    [InlineData("Ionian", PolyphonyMode.Ionian, ModeAmbitus.Authentic)]
    [InlineData("Hypoionian", PolyphonyMode.Ionian, ModeAmbitus.Plagal)]
    public void TheFullModeNamesAreRead(string symbol, PolyphonyMode expectedMode, ModeAmbitus expectedAmbitus)
    {
        var score = Score(4);
        NameTheMode(score, symbol, null);
        var mode = CounterpointModeReader.ModeOver(score, new ChrononSpan(0, W), out _);
        Assert.Equal(expectedMode, mode!.Mode);
        Assert.Equal(expectedAmbitus, mode.Ambitus);
    }

    [Theory]
    [InlineData("Aeolian", null, 9, "A Aeolian (authentic)")]         // its untransposed final, A
    [InlineData("Hypoionian", null, 0, "C Hypoionian (plagal)")]      // C
    [InlineData("Aeolian", 62, 2, "D Aeolian (authentic)")]           // on D, one flat
    [InlineData("Ionian", 65, 5, "F Ionian (authentic)")]             // on F, one flat
    public void AeolianAndIonian_TakeTheirOwnFinalOrTheTonicNamed(string symbol, int? tonicMidi, int finalPc, string laneName)
    {
        var score = Score(4);
        NameTheMode(score, symbol, tonicMidi);
        var mode = CounterpointModeReader.ModeOver(score, new ChrononSpan(0, W), out _);
        Assert.Equal(finalPc, mode!.Key.TonicPitchClass);
        Assert.Equal(laneName, mode.LaneName);
    }

    [Theory]
    [InlineData("Locrian")]
    [InlineData("Hypolocrian")]
    [InlineData("4")]             // a number is no mode's name
    [InlineData("Dorian_Plagal")] // the D477 suffixed form, withdrawn by its first amendment
    public void AModeTheAgentDoesNotWrite_IsRefusedWithAReason(string symbol)
    {
        var score = Score(4);
        NameTheMode(score, symbol, null);
        Assert.Null(CounterpointModeReader.ModeOver(score, new ChrononSpan(0, W), out string why));
        Assert.Contains(symbol, why);
    }

    [Fact]
    public void AScoreWithNoModeWritesNothing()
    {
        var score = Score(8);
        PutWholeNotes(score, Ch(score, 0), 1, 62, 64, 65, 62);
        var outcome = CounterpointAgentApplication.Apply(
            score, new ChrononSpan(0, 8 * W), Agent(SubjectSourceApproach.CantusFirmus), seed: 1);
        Assert.False(outcome.Success);
        Assert.Contains("No mode is given", outcome.Message);
        Assert.Equal(2, score.GetSurfaceChannelsByScoreOrder().Count());
    }

    [Fact]
    public void PhrasesEndAtRestsOfAMinimOrMore()
    {
        var melody = new List<VoiceEvent>
        {
            new(0, (long)W, 62), new((long)W, (long)W, 64),            // phrase 1, bars 1-2
            new((long)(3 * W), (long)W, 65), new((long)(4 * W), (long)W, 62), // a bar's rest, phrase 2
        };
        var phrases = CounterpointAgentApplication.PhrasesByRests(melody, 5 * W);
        Assert.Equal(2, phrases.Count);
        Assert.Equal(new ChrononSpan(0, 2 * W), phrases[0]);
        Assert.Equal(new ChrononSpan(3 * W, 2 * W), phrases[1]);
    }

    [Fact]
    public void CantusFirmus_TheSpansMelodyIsTheCantus_AndAVoiceIsWrittenIntoANewChannel()
    {
        // Bars 1-2 and 11-12 empty; the melody in bars 3-10 on channel 0 (two phrases,
        // a bar's rest between); the agent applied over bars 3-10 writes one voice above.
        var score = Score(12);
        NameTheMode(score, "Dorian", 62);
        PutWholeNotes(score, Ch(score, 0), 3, 62, 65, 64, 62);
        PutWholeNotes(score, Ch(score, 0), 8, 65, 67, 64, 62);
        var channelsBefore = score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
        var melodyBefore = NotesOn(score, Ch(score, 0)).Select(n => (n.AbsoluteStartTime, n.MidiNoteNum)).ToList();

        var span = new ChrononSpan(2 * W, 8 * W);
        var outcome = CounterpointAgentApplication.Apply(
            score, span, Agent(SubjectSourceApproach.CantusFirmus), seed: 7);

        Assert.True(outcome.Success, outcome.Message);
        Assert.Equal("D Dorian (authentic)", outcome.Mode!.LaneName);
        var written = Assert.Single(outcome.ChannelsWritten!);
        Assert.DoesNotContain(written, channelsBefore);
        // The melody's channel is untouched.
        Assert.Equal(melodyBefore, NotesOn(score, Ch(score, 0)).Select(n => (n.AbsoluteStartTime, n.MidiNoteNum)).ToList());
        // The new voice sounds only inside the span, and sounds there.
        var voice = NotesOn(score, written);
        Assert.NotEmpty(voice);
        Assert.All(voice, n => Assert.InRange(n.AbsoluteStartTime, span.Start, span.Start + span.Duration - 1));
        // Every bar of the new channel is tiled (notes and rests), the bars outside the span by rests alone.
        foreach (var measure in score.Measures)
        {
            var bar = measure.GetChannelBar(written)!;
            ulong covered = (ulong)bar.Events.Where(e => e is not ZyArtifact).Sum(e => (long)(e.MetricChronons ?? 0UL));
            Assert.Equal(measure.Duration, covered);
        }
        Assert.Empty(NotesOn(score, written).Where(n => n.AbsoluteStartTime < span.Start));
    }

    [Fact]
    public void StandingMaterialOnAnotherChannel_IsHeardAndLeftAlone()
    {
        var score = Score(10);
        NameTheMode(score, "Dorian", 62);
        PutWholeNotes(score, Ch(score, 0), 1, 62, 64, 65, 67, 69, 67, 64, 62);      // the melody, closing by step
        // A bass line below, standing — consonant with the melody bar by bar (octave, tenth,
        // octave, fifth, tenth, fifth, twelfth, octave); a dissonant pair of given voices
        // leaves no room for a third (measured 2026-11-09).
        PutWholeNotes(score, Ch(score, 1), 1, 50, 48, 53, 48, 53, 48, 45, 50);
        var standingBefore = NotesOn(score, Ch(score, 1)).Select(n => (n.AbsoluteStartTime, n.MidiNoteNum)).ToList();

        var outcome = CounterpointAgentApplication.Apply(
            score, new ChrononSpan(0, 8 * W), Agent(SubjectSourceApproach.CantusFirmus), seed: 3, melodyChannel: Ch(score, 0));

        Assert.True(outcome.Success, outcome.Message);
        Assert.Equal(standingBefore, NotesOn(score, Ch(score, 1)).Select(n => (n.AbsoluteStartTime, n.MidiNoteNum)).ToList());
        Assert.Equal(3, score.GetSurfaceChannelsByScoreOrder().Count());
    }

    [Fact]
    public void TheMarkedSpan_GivesTheSpan_OnlyWithBothEndsMarked()
    {
        var marked = new Zylafaun.Models.Spans.MarkedSpan("test");
        Assert.Null(CounterpointAgentApplication.SpanOf(marked, out string none));
        Assert.Contains("No span is marked", none);
        marked.SetStart(4 * W);
        Assert.Null(CounterpointAgentApplication.SpanOf(marked, out string half));
        Assert.Contains("Only one end", half);
        marked.SetEnd(W);                                    // marked right to left
        var span = CounterpointAgentApplication.SpanOf(marked, out string why);
        Assert.Equal(new ChrononSpan(W, 3 * W), span);
        Assert.Equal("", why);
    }

    // C126 tenth amendment: seeds tried at the same time. The seed that is found, applied
    // alone, writes the same voices the trial's search wrote.
    [Fact]
    public void SeedsTriedAtTheSameTime_TheSeedFound_ComposesTheSamePieceAlone()
    {
        var score = Score(10);
        NameTheMode(score, "Dorian", 62);
        PutWholeNotes(score, Ch(score, 0), 1, 62, 64, 65, 67, 69, 67, 64, 62);
        var span = new ChrononSpan(0, 8 * W);
        var prepared = CounterpointAgentApplication.Prepare(score, span, Agent(SubjectSourceApproach.CantusFirmus), seed: 3);

        var trial = CounterpointAgentApplication.TryOtherSeeds(
            prepared.Request!, afterSeed: 3, System.TimeSpan.FromSeconds(60), workers: 4);
        Assert.NotNull(trial.Result);
        Assert.True(trial.Seed > 3);
        Assert.InRange(trial.SeedsStarted, 1, 1000);

        var alone = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), prepared.Request! with { Seed = trial.Seed });
        Assert.True(alone.Success, alone.Message);
        Assert.Equal(
            trial.Result!.Piece!.Voices.Select(v => string.Join(",", v.Events.Select(e => e.Pitch))),
            alone.Piece!.Voices.Select(v => string.Join(",", v.Events.Select(e => e.Pitch))));
    }

    [Fact]
    public void SeedsTriedAtTheSameTime_StopWhenTheTimeIsSpent()
    {
        var score = Score(10);
        NameTheMode(score, "Dorian", 62);
        PutWholeNotes(score, Ch(score, 0), 1, 62, 64, 65, 67, 69, 67, 64, 62);
        var prepared = CounterpointAgentApplication.Prepare(
            score, new ChrononSpan(0, 8 * W), Agent(SubjectSourceApproach.CantusFirmus), seed: 3);

        var clock = System.Diagnostics.Stopwatch.StartNew();
        var trial = CounterpointAgentApplication.TryOtherSeeds(
            prepared.Request!, afterSeed: 3, System.TimeSpan.Zero, workers: 4);
        Assert.Null(trial.Result);
        Assert.Equal(0, trial.SeedsStarted);
        Assert.True(clock.Elapsed < System.TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Prepare_ChangesNothing_AndPlaceWritesWhatTheDeploymentComposed()
    {
        var score = Score(10);
        NameTheMode(score, "Dorian", 62);
        PutWholeNotes(score, Ch(score, 0), 1, 62, 64, 65, 67, 69, 67, 64, 62);
        var span = new ChrononSpan(0, 8 * W);
        int channelsBefore = score.GetSurfaceChannelsByScoreOrder().Count();

        var prepared = CounterpointAgentApplication.Prepare(score, span, Agent(SubjectSourceApproach.CantusFirmus), seed: 3);
        Assert.NotNull(prepared.Request);
        Assert.Equal(Ch(score, 0), prepared.MelodyChannel);
        Assert.Equal(channelsBefore, score.GetSurfaceChannelsByScoreOrder().Count());

        var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), prepared.Request!);
        var outcome = CounterpointAgentApplication.Place(score, span, prepared, result);
        Assert.True(outcome.Success, outcome.Message);
        Assert.Equal(channelsBefore + outcome.ChannelsWritten!.Count, score.GetSurfaceChannelsByScoreOrder().Count());
    }

    [Fact]
    public void TheChannelsWithNotesInTheSpan_AreListedInScoreOrder()
    {
        var score = Score(10);
        PutWholeNotes(score, Ch(score, 0), 1, 62, 64, 65);
        Assert.Equal(new[] { Ch(score, 0) }, CounterpointAgentApplication.ChannelsWithNotesIn(score, new ChrononSpan(0, 4 * W)));
        PutWholeNotes(score, Ch(score, 1), 6, 50, 48);
        // The second channel's notes lie in bars 6-7: outside a span of bars 1-4, inside one of bars 1-8.
        Assert.Equal(new[] { Ch(score, 0) }, CounterpointAgentApplication.ChannelsWithNotesIn(score, new ChrononSpan(0, 4 * W)));
        Assert.Equal(new[] { Ch(score, 0), Ch(score, 1) }, CounterpointAgentApplication.ChannelsWithNotesIn(score, new ChrononSpan(0, 8 * W)));
        Assert.Empty(CounterpointAgentApplication.ChannelsWithNotesIn(score, new ChrononSpan(8 * W, 2 * W)));
    }

    private static readonly int[] DorianMelody =
        { 62, 64, 65, 67, 69, 67, 65, 64, 62, 60, 62, 65, 64, 67, 69, 70, 69, 67, 65, 64, 62 };

    /// <summary>C126 second amendment, repair (b): under Chant paraphrase the voice composed in
    /// the cantus's place is written into the score with the free voices.</summary>
    [Fact]
    public void ChantParaphrase_TheComposedCantusVoiceIsWrittenToo()
    {
        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 23);
        NameTheMode(score, "Dorian", 62);
        PutWholeNotes(score, Ch(score, 0), 1, DorianMelody);

        var outcome = CounterpointAgentApplication.Apply(
            score, new ChrononSpan(0, 21 * W), Agent(SubjectSourceApproach.ChantParaphrase), seed: 1);

        Assert.True(outcome.Success, outcome.Message);
        // One free voice above and the composed cantus voice.
        Assert.Equal(2, outcome.ChannelsWritten!.Count);
        Assert.All(outcome.ChannelsWritten!, c => Assert.NotEmpty(NotesOn(score, c)));
        // C126 third amendment: the span's melody stays where it was, unchanged.
        Assert.Equal(DorianMelody, NotesOn(score, Ch(score, 0)).Select(n => n.MidiNoteNum).ToArray());
    }

    /// <summary>C126 fourth amendment: at a dead end Place writes nothing; the amanuensis
    /// choice writes the music the search composed before it stopped.</summary>
    [Fact]
    public void AtADeadEnd_TheAmanuensisChoiceWritesTheMusicBeforeIt()
    {
        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 23);
        NameTheMode(score, "Dorian", 62);
        PutWholeNotes(score, Ch(score, 0), 1, DorianMelody);
        var span = new ChrononSpan(0, 21 * W);
        int before = score.GetSurfaceChannelsByScoreOrder().Count();

        // Seed 9 finds no way through against the sounding melody (measured 2026-11-11, last point stretched).
        var prepared = CounterpointAgentApplication.Prepare(score, span, Agent(SubjectSourceApproach.ChantParaphrase), seed: 9);
        var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), prepared.Request!);
        Assert.False(result.Success);
        Assert.NotNull(result.DeadEnd);
        Assert.False(CounterpointAgentApplication.Place(score, span, prepared, result).Success);
        Assert.Equal(before, score.GetSurfaceChannelsByScoreOrder().Count());

        var outcome = CounterpointAgentApplication.PlaceIncomplete(score, span, prepared, result);
        Assert.True(outcome.Success, outcome.Message);
        Assert.NotEmpty(outcome.ChannelsWritten!);
        Assert.Equal(DorianMelody, NotesOn(score, Ch(score, 0)).Select(n => n.MidiNoteNum).ToArray());
    }

    /// <summary>C126 fifth amendment: the amanuensis over a span — the working piece shows
    /// the standing material, and the search continues from the kept music of a dead end
    /// with the standing material still heard (a stretch, the whole span, or a dead end;
    /// never an engine fault).</summary>
    [Fact]
    public void AmanuensisOverASpan_ShowsTheStandingMaterial_AndContinuesFromTheKeptMusic()
    {
        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 23);
        NameTheMode(score, "Dorian", 62);
        PutWholeNotes(score, Ch(score, 0), 1, DorianMelody);
        var span = new ChrononSpan(0, 21 * W);
        var prepared = CounterpointAgentApplication.Prepare(score, span, Agent(SubjectSourceApproach.ChantParaphrase), seed: 9);
        var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), prepared.Request!);
        Assert.NotNull(result.DeadEnd);
        Assert.NotNull(result.Assembled);

        int before = result.Assembled!.Composition.GetSurfaceChannelsByScoreOrder().Count();
        CounterpointAgentApplication.ShowStandingMaterialIn(result.Assembled, prepared);
        Assert.Equal(before + 1, result.Assembled.Composition.GetSurfaceChannelsByScoreOrder().Count());
        CounterpointAgentApplication.ShowStandingMaterialIn(result.Assembled, prepared);   // once only
        Assert.Equal(before + 1, result.Assembled.Composition.GetSurfaceChannelsByScoreOrder().Count());

        // A change at bar 3: back up a bar, write the changed bar and two more, stop.
        var dead = result.DeadEnd!;
        var keep = new Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.ContinueAfterChange(
            dead.KeptVoices ?? System.Array.Empty<Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.KeptVoice?>(),
            (long)(2 * W), dead.SeamPlansDropped,
            PreviewBars: 2, BackUp: true, ApprovedUntilChronons: 0, UserNotes: null);
        var again = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(),
            prepared.Request! with { ContinueAfterChange = keep });
        Assert.True(again.Success || again.DeadEnd is not null, again.Message);
    }

    /// <summary>C126 sixth amendment: a standing note the USER changes in the working piece
    /// is carried into his score and into what the search hears.</summary>
    [Fact]
    public void AStandingNoteTheUserChanges_ReachesHisScoreAndTheSearch()
    {
        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 23);
        NameTheMode(score, "Dorian", 62);
        PutWholeNotes(score, Ch(score, 0), 1, DorianMelody);
        var span = new ChrononSpan(0, 21 * W);
        var prepared = CounterpointAgentApplication.Prepare(score, span, Agent(SubjectSourceApproach.ChantParaphrase), seed: 9);
        var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), prepared.Request!);
        CounterpointAgentApplication.ShowStandingMaterialIn(result.Assembled!, prepared);

        // Nothing changed: nothing taken.
        var (same, none, _) = CounterpointAgentApplication.TakeStandingEdits(score, span, result.Assembled!, prepared);
        Assert.Null(none);
        Assert.Same(prepared, same);

        // He raises the standing melody's third note (bar 3, F) to G in the working piece.
        var working = result.Assembled!.Composition;
        int shown = working.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex)
            .Single(c => (working.GetChannelMetadata(c)?.Name ?? "").Contains("(standing"));
        var third = NotesOn(working, shown).Single(n => n.AbsoluteStartTime == 2 * W);
        Assert.Equal(65, third.MidiNoteNum);
        third.MidiNoteNum = 67;

        var (after, earliest, lines) = CounterpointAgentApplication.TakeStandingEdits(score, span, result.Assembled!, prepared);
        Assert.Equal((long)(2 * W), earliest);
        Assert.Single(lines);
        Assert.Equal(67, after.Request!.StandingMaterial![0].Events.Single(e => e.StartChronons == (long)(2 * W)).Pitch);
        var expected = DorianMelody.ToArray();
        expected[2] = 67;
        Assert.Equal(expected, NotesOn(score, Ch(score, 0)).Select(n => n.MidiNoteNum).ToArray());
        Assert.Equal(21, after.Request.StandingMaterial[0].Events.Count);
    }

    /// <summary>C126 sixth amendment: a changed tone of the melody sounding as the cantus is
    /// carried into his score by its interval.</summary>
    [Fact]
    public void AChangedCantusTone_IsCarriedIntoHisScore()
    {
        var score = Score(10);
        PutWholeNotes(score, Ch(score, 0), 3, 62, 65, 64, 62);
        var span = new ChrononSpan(2 * W, 4 * W);
        CounterpointAgentApplication.CarryMelodyChange(score, span, Ch(score, 0),
            new CantusToneSuggestion(2, 53, 55, (long)W, "", null));     // an octave lower in the working line
        Assert.Equal(new[] { 62, 67, 64, 62 }, NotesOn(score, Ch(score, 0)).Select(n => n.MidiNoteNum).ToArray());
    }

    /// <summary>C126 seventh amendment, his clarification: filling the melody channel writes
    /// over ARTIFACTS only — a note or a rest already there is never changed.</summary>
    [Fact]
    public void FillingArtifacts_ChangesNothingButArtifacts()
    {
        var score = Score(10);
        int ch = Ch(score, 0);
        PutWholeNotes(score, ch, 1, 62, 64, 65, 67);                 // bars 1-4: his notes
        var bar5 = score.GetMeasure(5)!;
        var rest = new ZyRest
        {
            StartTime = 0, MetricChronons = W, Channel = ch,
            MeasureNumber = 5, AbsoluteStartTime = bar5.StartTime, SourceKind = EventSourceKind.User,
        };
        bar5.GetChannelBar(ch)!.AddEvent(rest, score);                // bar 5: his rest
        // Offered: a note in every bar 3-8, and one straddling bars 8-9 past the range's end.
        var offered = Enumerable.Range(2, 6).Select(b => new VoiceEvent((long)((ulong)b * W), (long)W, 70 + b))
            .Append(new VoiceEvent((long)(7 * W + W / 2), (long)W, 90)).ToList();

        var placed = PieceAssembler.FillArtifacts(score, ch, offered, 0, 8 * W);

        // Only the notes lying wholly in undefined time went in: bars 6, 7 and 8.
        Assert.Equal(new long[] { (long)(5 * W), (long)(6 * W), (long)(7 * W) }, placed.Select(e => e.StartChronons).ToArray());
        Assert.Equal(new[] { 62, 64, 65, 67, 75, 76, 77 }, NotesOn(score, ch).Select(n => n.MidiNoteNum).ToArray());
        Assert.Same(rest, Assert.Single(bar5.GetChannelBar(ch)!.Events.Where(e => e is not ZyArtifact)));
        // Inside the range no undefined time is left; outside it (bars 9-10) it is untouched.
        foreach (var m in score.Measures.Take(8))
            Assert.Empty(m.GetChannelBar(ch)!.Events.OfType<ZyArtifact>());
        foreach (var m in score.Measures.Skip(8))
            Assert.Single(m.GetChannelBar(ch)!.Events.OfType<ZyArtifact>());
    }

    private static Composition EmptyDorianScore(int bars)
    {
        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: bars);
        NameTheMode(score, "Dorian", 62);
        return score;
    }

    /// <summary>C126 ninth amendment (2026-11-12): the notes written over a span that stand
    /// outside the mode are spelled as the style's altered tones — F sharp, C sharp and
    /// G sharp as sharps, B flat and E flat as flats — not every one as a flat.</summary>
    [Fact]
    public void AlteredNotesOverASpan_AreSpelledSharpOrFlatByTheirDegree()
    {
        var score = EmptyDorianScore(6);
        int ch = Ch(score, 0);
        PutWholeNotes(score, ch, 1, 66, 61, 68, 70, 63, 65);   // F#, C#, G#, Bb, Eb, F
        int spelled = CounterpointAgentApplication.SpellAlteredNotes(
            score, new[] { ch }, new ChrononSpan(0, 6 * W), CounterpointModeReader.ModeOver(score, new ChrononSpan(0, W), out _)!);
        Assert.Equal(5, spelled);
        var notes = NotesOn(score, ch);
        // Letters: 0 = C … 6 = B.
        Assert.Equal(new[] { (3, 1), (0, 1), (4, 1), (6, -1), (2, -1) },
            notes.Take(5).Select(n => (n.Notated.Letter, n.Notated.AccidentalSemitones)).ToArray());
    }

    /// <summary>C126 eighth amendment (2026-11-12): a melody asset that is the source of the
    /// subjects is recast into the score's mode degree for degree, so no subject tone stands
    /// outside the mode.</summary>
    [Fact]
    public void AMelodyAssetsSubjects_AreRecastIntoTheScoresMode()
    {
        var chant = new GregorianCantusFirmusCommissioner().Commission(
            CounterpointRequest.DefaultModalHome, ContrapuntalCapabilities.ModalTwoVoice, 7);
        if (chant is null) return; // no local store — self-skip (CI-safe)

        // The D Dorian chant read into E Phrygian and into G Mixolydian: every tone in the mode.
        foreach (var (symbol, tonic) in new[] { ("Phrygian", 64), ("Mixolydian", 67), ("Dorian", 62) })
        {
            var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            NameTheMode(score, symbol, tonic);
            var mode = CounterpointModeReader.ModeOver(score, new ChrononSpan(0, W), out _)!;
            var context = CounterpointRequest.ModeContextOf(mode);
            var (events, _, _) = CounterpointAgentApplication.SoggettoSourceOf(chant, mode);
            Assert.NotEmpty(events);
            Assert.All(events, e => Assert.True(context.IsInMode(e.Pitch), $"{symbol}: {e.Pitch} is outside the mode"));
        }
    }

    /// <summary>C126 second amendment: a melody asset named as the source of the soggetti —
    /// the span may be empty, a channel with notes stands unchanged and is not the melody,
    /// and the asset is moved to the final of the score's mode.</summary>
    [Fact]
    public void AMelodyAsset_IsTheSourceOfTheSoggetti()
    {
        var chant = new GregorianCantusFirmusCommissioner().Commission(
            CounterpointRequest.DefaultModalHome, ContrapuntalCapabilities.ModalTwoVoice, 7);
        if (chant is null) return; // no local store — self-skip (CI-safe)

        var gDorian = EmptyDorianScore(2);
        gDorian.Idioms[0].Attributes.First().Atoms.First(a => a.Symbol == ZySymbol.Tonic).Value = "67";
        var mode = CounterpointModeReader.ModeOver(gDorian, new ChrononSpan(0, W), out _)!;
        var (events, phrases, moved) = CounterpointAgentApplication.SoggettoSourceOf(chant, mode);
        Assert.NotEmpty(events);
        Assert.NotEmpty(phrases);
        Assert.Equal(5, moved);                                       // D up to G

        // An empty span of 30 bars in D Dorian: written from the asset alone.
        Composition? written = null;
        CounterpointAgentApplication.Outcome? outcome = null;
        for (long seed = 1; seed <= 8 && outcome is not { Success: true }; seed++)
        {
            written = new Composition(surfaceChannelCount: 1, initialMeasureCount: 32);
            NameTheMode(written, "Dorian", 62);
            PutWholeNotes(written, Ch(written, 0), 31, 62);           // a note outside the span
            outcome = CounterpointAgentApplication.Apply(written, new ChrononSpan(0, 30 * W),
                Agent(SubjectSourceApproach.ChantParaphrase), seed, soggettoAsset: chant);
        }
        Assert.True(outcome!.Success, outcome.Message);
        Assert.Equal(2, outcome.ChannelsWritten!.Count);              // the cantus voice and one free voice
        Assert.Single(NotesOn(written!, Ch(written!, 0)));            // his channel as it was

        // Under Cantus firmus the asset is not used: an empty span has no melody.
        var none = CounterpointAgentApplication.Prepare(
            EmptyDorianScore(12),
            new ChrononSpan(0, 8 * W), Agent(SubjectSourceApproach.CantusFirmus), seed: 1, soggettoAsset: chant);
        Assert.Null(none.Request);

        // A channel with notes in the span stands: it is not the melody.
        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 23);
        NameTheMode(score, "Dorian", 62);
        PutWholeNotes(score, Ch(score, 0), 1, DorianMelody);
        var prepared = CounterpointAgentApplication.Prepare(score, new ChrononSpan(0, 21 * W),
            Agent(SubjectSourceApproach.ChantParaphrase), seed: 1, soggettoAsset: chant);
        Assert.NotNull(prepared.Request);
        Assert.Null(prepared.MelodyChannel);
        Assert.Single(prepared.Request!.StandingMaterial!);
        Assert.Equal(chant.ResourceNameId, prepared.Request.GivenMelody!.ResourceNameId);
    }

    /// <summary>Repair (d): a span longer than the melody standing in it is no longer refused
    /// by the form tree ("Phrase runs do not reach TotalChronons").</summary>
    [Theory]
    [InlineData(SubjectSourceApproach.ChantParaphrase)]
    [InlineData(SubjectSourceApproach.CantusFirmus)]
    public void ASpanLongerThanItsMelody_IsWritten(SubjectSourceApproach source)
    {
        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 38);
        NameTheMode(score, "Dorian", 62);
        PutWholeNotes(score, Ch(score, 0), 1, DorianMelody);

        var outcome = CounterpointAgentApplication.Apply(
            score, new ChrononSpan(0, 36 * W), Agent(source), seed: 7);

        Assert.True(outcome.Success, outcome.Message);
        Assert.NotEmpty(outcome.ChannelsWritten!);

        // C126 seventh amendment: the music reaches the span's last bar, and the melody's
        // channel holds no undefined time inside the span (notes or rests throughout).
        var all = score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex)
            .SelectMany(c => NotesOn(score, c)).ToList();
        if (source == SubjectSourceApproach.ChantParaphrase)
            Assert.Contains(all, n => n.AbsoluteStartTime + (n.MetricChronons ?? 0UL) > 35 * W);
        foreach (var measure in score.Measures.Take(36))
            Assert.Empty(measure.GetChannelBar(Ch(score, 0))!.Events.OfType<ZyArtifact>());
        Assert.Equal(DorianMelody, NotesOn(score, Ch(score, 0)).Take(21).Select(n => n.MidiNoteNum).ToArray());
        if (source == SubjectSourceApproach.ChantParaphrase)
            Assert.True(NotesOn(score, Ch(score, 0)).Count > 21, "the melody's channel was filled past the melody's end");
    }
}

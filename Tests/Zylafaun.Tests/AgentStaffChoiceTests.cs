using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D560 (2026-12-01: the counterpoint agent writes the voices it composes into given
/// staves chosen for them and makes no channel) and its first point, his "1" (2026-12-04):
/// he chooses, in the Apply box, one staff for each voice the agent generates.
/// </summary>
public class AgentStaffChoiceTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static int Ch(Composition score, int n) => score.GetSurfaceChannelsByScoreOrder().ElementAt(n).ChannelIndex;

    private static void NameTheMode(Composition score)
    {
        var record = score.Idioms[0];
        record.Name = "Modal";
        record.Idiom = IdiomDefaults.DefaultCMajorLike();
        record.StyleName = "Palestrina";
        var attribute = new ZyAttribute { Name = "Mode", AttributeType = AttributeType.Idiomatic };
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Dorian" });
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Tonic, ValueType = "int64", Value = "62" });
        record.Attributes.TryAdd(attribute);
    }

    private static ZyNote Note(Composition score, int channel, ulong at, ulong length, int pitch, TieFlags tie = TieFlags.None)
    {
        var measure = score.Measures.Last(m => m.StartTime <= at);
        var note = new ZyNote(at - measure.StartTime, length, pitch, velocity: 90, channel: channel, sourceKind: EventSourceKind.User)
        {
            AbsoluteStartTime = at,
            MetricChronons = length,
            MeasureNumber = measure.MeasureNumber,
        };
        note.Tie = tie;
        measure.GetChannelBar(channel)!.AddEvent(note, score);
        return note;
    }

    private static void PutWholeNotes(Composition score, int channel, int firstBar, params int[] pitches)
    {
        for (int i = 0; i < pitches.Length; i++)
            Note(score, channel, (ulong)(firstBar - 1 + i) * W, W, pitches[i]);
    }

    private static CounterpointStyleAgentDefinition Agent(
        SoggettoSourceApproach source, int above = 1, int below = 0,
        WritingTechnique technique = WritingTechnique.ByRhythmFigureFirst) =>
        CounterpointStyleAgentDefinition.CreateNew(
            "Staff test agent",
            new List<TextureUnitEntry> { new("organum-a", 1.0, FreeVoicesAbove: above, FreeVoicesBelow: below) })
        with
        {
            StyleLabel = "Palestrina",
            StyleYear = 1570,
            RealizationManner = "StyleApproximation",
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with
            {
                SoggettoSource = source,
                WritingTechnique = technique,
            },
        };

    private static List<(ulong At, int Pitch)> NotesOn(Composition score, int channel) => score.Measures
        .Select(m => m.GetChannelBar(channel))
        .Where(b => b is not null)
        .SelectMany(b => b!.Events.OfType<ZyNote>())
        .OrderBy(n => n.AbsoluteStartTime)
        .Select(n => (n.AbsoluteStartTime, n.MidiNoteNum))
        .ToList();

    /// <summary>Every event of the staff outside [from, to): its kind, start and length. The
    /// key-signature marker is left out: the agent puts its mode on every staff (D408 ninth
    /// amendment), at bar 1 where the score stands in no key.</summary>
    private static List<(string Kind, ulong At, ulong Length)> EventsOutside(Composition score, int channel, ulong from, ulong to)
        => score.Measures
            .SelectMany(m => m.GetChannelBar(channel)!.Events.Where(e => e is not ZyKeySignature)
                .Select(e => (e, At: m.StartTime + e.StartTime)))
            .Where(x => x.At + (x.e.MetricChronons ?? 0UL) <= from || x.At >= to)
            .Select(x => (x.e.GetType().Name, x.At, x.e.MetricChronons ?? 0UL))
            .OrderBy(x => x.At)
            .ToList();

    [Fact]
    public void TheVoicesAnAgentGenerates_AreListedHighestFirst()
    {
        Assert.Equal(
            new[] { "Free voice 2 (above)", "Free voice 1 (above)", "Free voice 1 (below)" },
            CounterpointAgentApplication.GeneratedVoicesOf(Agent(SoggettoSourceApproach.CantusFirmus, 2, 1)).Select(v => v.Name));
        // Under a Soggetto source other than Cantus firmus a voice is composed in the melody's place.
        Assert.Equal(
            new[] { "Free voice 1 (above)", "Cantus voice", "Free voice 1 (below)" },
            CounterpointAgentApplication.GeneratedVoicesOf(Agent(SoggettoSourceApproach.ChantParaphrase, 1, 1)).Select(v => v.Name));
        // Under By length pitch together the melody sounds as it stands (C168): no such voice.
        Assert.Equal(
            new[] { "Free voice 1 (above)", "Free voice 1 (below)", "Free voice 2 (below)" },
            CounterpointAgentApplication.GeneratedVoicesOf(Agent(SoggettoSourceApproach.ChantParaphrase, 1, 2,
                WritingTechnique.ByLengthPitchTogether)).Select(v => v.Name));
    }

    [Theory]
    [InlineData(SoggettoSourceApproach.CantusFirmus)]
    [InlineData(SoggettoSourceApproach.ChantParaphrase)]
    public void TheVoicesListed_AreTheVoicesTheAgentComposes(SoggettoSourceApproach source)
    {
        var score = new Composition(surfaceChannelCount: 3, initialMeasureCount: 12);
        NameTheMode(score);
        PutWholeNotes(score, Ch(score, 0), 3, 62, 65, 64, 62);
        PutWholeNotes(score, Ch(score, 0), 8, 65, 67, 64, 62);
        var agent = Agent(source);
        var prepared = CounterpointAgentApplication.Prepare(score, new ChrononSpan(2 * W, 8 * W), agent, seed: 7);
        var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), prepared.Request!);
        Assert.True(result.Success, result.Message);

        var listed = CounterpointAgentApplication.GeneratedVoicesOf(agent);
        Assert.All(result.Piece!.Voices, v => Assert.Single(listed, l => l.Is(v)));
        Assert.Equal(result.Piece.Voices.Count, listed.Count(l => !l.IsCantusVoice));
        Assert.Equal(source != SoggettoSourceApproach.CantusFirmus, listed.Any(l => l.IsCantusVoice));
    }

    [Fact]
    public void TheStavesOffered_SayWhichHoldNotesInTheSpan_AndTheListsStartOnTheEmptyOnesFromTheTop()
    {
        var score = new Composition(surfaceChannelCount: 4, initialMeasureCount: 6);
        Note(score, Ch(score, 0), 0, W, 62);            // before the span
        Note(score, Ch(score, 1), 2 * W, W, 64);        // held into the span, which starts mid-bar
        Note(score, Ch(score, 3), 3 * W, W, 65);        // inside it
        var staves = CounterpointAgentApplication.StavesOf(score, new ChrononSpan(2 * W + W / 2, 2 * W));

        Assert.Equal(new[] { 1, 2, 3, 4 }, staves.Select(s => s.Position));
        Assert.Equal(new[] { false, true, false, true }, staves.Select(s => s.HoldsNotesInSpan));
        Assert.EndsWith("(notes in the span)", staves[1].Label);
        Assert.StartsWith("1. ", staves[0].Label);

        var voices = CounterpointAgentApplication.GeneratedVoicesOf(Agent(SoggettoSourceApproach.CantusFirmus, 2, 1));
        Assert.Equal(new int?[] { Ch(score, 0), Ch(score, 2), null },
            CounterpointAgentApplication.DefaultStaves(voices, staves));
    }

    [Fact]
    public void AVoiceIsWrittenIntoTheStaffChosen_OverTheSpanOnly_AndNoStaffIsMade()
    {
        var score = new Composition(surfaceChannelCount: 3, initialMeasureCount: 12);
        NameTheMode(score);
        PutWholeNotes(score, Ch(score, 0), 3, 62, 65, 64, 62);
        PutWholeNotes(score, Ch(score, 0), 8, 65, 67, 64, 62);
        int chosen = Ch(score, 2);
        Note(score, chosen, 0, W, 74);                  // his notes outside the span stay
        Note(score, chosen, 11 * W, W, 69);
        var span = new ChrononSpan(2 * W, 8 * W);
        ulong end = span.Start + span.Duration;
        var outsideBefore = EventsOutside(score, chosen, span.Start, end);
        var melodyBefore = NotesOn(score, Ch(score, 0));
        var otherBefore = NotesOn(score, Ch(score, 1));
        var agent = Agent(SoggettoSourceApproach.CantusFirmus);
        var staves = CounterpointAgentApplication.GeneratedVoicesOf(agent)
            .Select(v => new CounterpointAgentApplication.VoiceStaff(v, chosen)).ToList();

        var outcome = CounterpointAgentApplication.Apply(score, span, agent, seed: 7, voiceStaves: staves);

        Assert.True(outcome.Success, outcome.Message);
        Assert.Equal(3, score.GetSurfaceChannelsByScoreOrder().Count());
        Assert.Equal(new[] { chosen }, outcome.ChannelsWritten);
        var inside = NotesOn(score, chosen).Where(n => n.At >= span.Start && n.At < end).ToList();
        Assert.NotEmpty(inside);
        Assert.Equal(outsideBefore, EventsOutside(score, chosen, span.Start, end));
        Assert.Equal(melodyBefore, NotesOn(score, Ch(score, 0)));
        Assert.Equal(otherBefore, NotesOn(score, Ch(score, 1)));
        // D408 ninth amendment: the score stood in no key, so every staff takes the mode at bar 1.
        Assert.All(score.GetSurfaceChannelsByScoreOrder(), c => Assert.Equal(
            new ChantModeSignature(1, 0, ChantMode.Dorian, ModeAmbitus.Authentic),
            score.ChannelKeySignatureAt(c.ChannelIndex, 0)?.Signature));
        // Inside the span the staff is tiled by the voice's notes and rests.
        foreach (var measure in score.Measures.Where(m => m.StartTime >= span.Start && m.StartTime < end))
        {
            var bar = measure.GetChannelBar(chosen)!;
            Assert.DoesNotContain(bar.Events, e => e is ZyArtifact);
            Assert.Equal(measure.Duration, (ulong)bar.Events.Sum(e => (long)(e.MetricChronons ?? 0UL)));
        }
    }

    /// <summary>Every event of every staff: its staff, kind, start, length and pitch. Within a
    /// bar the events are read by start and then by kind: a marker and another event starting
    /// together (the mode's key marker at bar 1, D408 ninth amendment) stand in either order
    /// in the bar's list, and a restore from the undo history may turn them round.</summary>
    private static List<string> AllEvents(Composition score) => score.GetSurfaceChannelsByScoreOrder()
        .SelectMany(c => score.Measures.SelectMany(m => m.GetChannelBar(c.ChannelIndex)!.Events
            .OrderBy(e => e.StartTime).ThenBy(e => e.GetType().Name, System.StringComparer.Ordinal)
            .Select(e => $"{c.ChannelIndex}|{e.GetType().Name}|{m.StartTime + e.StartTime}|{e.MetricChronons}|{(e as ZyNote)?.MidiNoteNum}")))
        .ToList();

    /// <summary>
    /// His report 2026-12-05: "undo does not work to remove the agent application's changes
    /// to the score." The write is one step of the undo history: an undo puts back every
    /// staff as it stood (his note the voice was written over included) and the generative
    /// tree; a redo puts the generated voice back.
    /// </summary>
    [Fact]
    public void TheWriteIsOneUndoStep_UndoPutsTheScoreBack_AndRedoTheGeneratedVoice()
    {
        Zylafaun.Services.UndoRedoManager.Instance.Clear();
        Zylafaun.Services.Editing.EditHistory.Reset();
        var score = new Composition(surfaceChannelCount: 3, initialMeasureCount: 12);
        NameTheMode(score);
        PutWholeNotes(score, Ch(score, 0), 3, 62, 65, 64, 62);
        PutWholeNotes(score, Ch(score, 0), 8, 65, 67, 64, 62);
        int chosen = Ch(score, 2);
        Note(score, chosen, 4 * W, W, 74);              // his note inside the span, written over
        var span = new ChrononSpan(2 * W, 8 * W);
        var agent = Agent(SoggettoSourceApproach.CantusFirmus);
        var staves = CounterpointAgentApplication.GeneratedVoicesOf(agent)
            .Select(v => new CounterpointAgentApplication.VoiceStaff(v, chosen)).ToList();
        var before = AllEvents(score);
        var treeBefore = score.GenerativeTree;

        var prepared = CounterpointAgentApplication.Prepare(score, span, agent, seed: 7, voiceStaves: staves);
        var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), prepared.Request!);
        int redraws = 0;
        var outcome = CounterpointAgentApplication.PlaceRecorded(
            score, span, prepared, result, incomplete: false, "Apply the counterpoint agent", () => redraws++);

        Assert.True(outcome.Success, outcome.Message);
        var after = AllEvents(score);
        Assert.NotEqual(before, after);
        Assert.NotSame(treeBefore, score.GenerativeTree);
        var treeAfter = score.GenerativeTree;
        Assert.True(Zylafaun.Services.UndoRedoManager.Instance.CanUndo);

        Zylafaun.Services.UndoRedoManager.Instance.Undo();
        Assert.Equal(before, AllEvents(score));
        Assert.Same(treeBefore, score.GenerativeTree);
        Assert.Equal(1, redraws);

        Zylafaun.Services.UndoRedoManager.Instance.Redo();
        Assert.Equal(after, AllEvents(score));
        Assert.Same(treeAfter, score.GenerativeTree);
        Assert.Equal(2, redraws);

        Zylafaun.Services.UndoRedoManager.Instance.Clear();
        Zylafaun.Services.Editing.EditHistory.Reset();
    }

    [Fact]
    public void AStaffWithNotesInTheSpan_ChosenForAVoice_IsNotHeard_AndIsWrittenOver()
    {
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 12);
        NameTheMode(score);
        PutWholeNotes(score, Ch(score, 0), 3, 62, 65, 64, 62);
        PutWholeNotes(score, Ch(score, 0), 8, 65, 67, 64, 62);
        int chosen = Ch(score, 1);
        PutWholeNotes(score, chosen, 1, 50);                  // outside the span
        PutWholeNotes(score, chosen, 3, 61, 63, 61, 63);      // inside: a line no voice could stand against
        var span = new ChrononSpan(2 * W, 8 * W);
        var agent = Agent(SoggettoSourceApproach.CantusFirmus);
        var staves = CounterpointAgentApplication.GeneratedVoicesOf(agent)
            .Select(v => new CounterpointAgentApplication.VoiceStaff(v, chosen)).ToList();

        var prepared = CounterpointAgentApplication.Prepare(score, span, agent, seed: 7, voiceStaves: staves);
        Assert.NotNull(prepared.Request);
        Assert.Null(prepared.Request!.StandingMaterial);
        Assert.Equal(Ch(score, 0), prepared.MelodyChannel);

        var outcome = CounterpointAgentApplication.Place(score, span, prepared,
            CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), prepared.Request));
        Assert.True(outcome.Success, outcome.Message);
        var after = score.Measures
            .SelectMany(m => m.GetChannelBar(chosen)!.Events.OfType<ZyNote>())
            .ToList();
        var his = Assert.Single(after, n => n.SourceKind == EventSourceKind.User);
        Assert.Equal((0UL, 50), (his.AbsoluteStartTime, his.MidiNoteNum));
        Assert.Contains(after, n => n.AbsoluteStartTime >= span.Start);
    }

    [Fact]
    public void TheStavesMustBeOneForEachVoice_EachItsOwn()
    {
        var score = new Composition(surfaceChannelCount: 3, initialMeasureCount: 4);
        var agent = Agent(SoggettoSourceApproach.CantusFirmus, 2, 0);
        var voices = CounterpointAgentApplication.GeneratedVoicesOf(agent);

        Assert.Contains("No staff was chosen for the voice 'Free voice 1 (above)'",
            CounterpointAgentApplication.StavesProblem(score, agent,
                new[] { new CounterpointAgentApplication.VoiceStaff(voices[0], Ch(score, 1)) }));
        Assert.Contains("the same staff",
            CounterpointAgentApplication.StavesProblem(score, agent,
                voices.Select(v => new CounterpointAgentApplication.VoiceStaff(v, Ch(score, 1))).ToList()));
        Assert.Contains("no longer in the score",
            CounterpointAgentApplication.StavesProblem(score, agent,
                voices.Select((v, i) => new CounterpointAgentApplication.VoiceStaff(v, 900 + i)).ToList()));
        Assert.Null(CounterpointAgentApplication.StavesProblem(score, agent,
            voices.Select((v, i) => new CounterpointAgentApplication.VoiceStaff(v, Ch(score, i))).ToList()));
    }

    [Fact]
    public void WritingOverTheSpan_TrimsWhatCrossesItsEdges_AndTheTiesAgreeWithWhatIsLeft()
    {
        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4);
        int ch = Ch(score, 0);
        var a = Note(score, ch, 0, W, 60);                                      // bar 1, untouched
        var c = Note(score, ch, W, W / 2, 64, TieFlags.Right);                  // ends where the span starts, tied into it
        Note(score, ch, W + W / 2, W / 2, 64, TieFlags.Left);                   // inside: goes
        Note(score, ch, 2 * W, W, 65, TieFlags.Right);                          // crosses the span's end, tied on
        var dTail = Note(score, ch, 3 * W, W / 2, 65, TieFlags.Left);
        ulong start = W + W / 2, end = 2 * W + W / 2;

        PieceAssembler.WriteOverSpan(score, ch,
            new[] { new VoiceEvent(StartChronons: (long)start, LengthChronons: (long)(3 * W / 4), Pitch: 67) },
            start, end);

        var notes = score.Measures
            .SelectMany(m => m.GetChannelBar(ch)!.Events.OfType<ZyNote>())
            .OrderBy(n => n.AbsoluteStartTime)
            .ToList();
        Assert.Equal(TieFlags.None, a.Tie);
        Assert.Equal(TieFlags.None, c.Tie);                                     // its continuation is gone
        var written = notes.Where(n => n.MidiNoteNum == 67).ToList();
        Assert.Equal(new[] { start, 2 * W }, written.Select(n => n.AbsoluteStartTime));
        Assert.Equal(TieFlags.Right, written[0].Tie);
        Assert.Equal(TieFlags.Left, written[1].Tie);
        var remainder = Assert.Single(notes, n => n.MidiNoteNum == 65 && n.AbsoluteStartTime == end);
        Assert.Equal(W / 2, remainder.MetricChronons);
        Assert.Equal(TieFlags.Right, remainder.Tie);                            // still tied into bar 4
        Assert.Equal(TieFlags.Left, dTail.Tie);
        Assert.DoesNotContain(notes, n => n.MidiNoteNum == 64 && n.AbsoluteStartTime == start);
        // The stretch the voice leaves is rest.
        var bar3 = score.GetMeasure(3)!.GetChannelBar(ch)!;
        Assert.Contains(bar3.Events, e => e is ZyRest && e.StartTime == W / 4 && e.MetricChronons == W / 4);
    }

    [Fact]
    public void TheApplyBox_ListsAStaffForEachVoice_AndApplyWaitsForAStaffOfItsOwnForEach()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            var score = new Composition(surfaceChannelCount: 3, initialMeasureCount: 6);
            Note(score, Ch(score, 0), 2 * W, W, 62);
            var span = new ChrononSpan(2 * W, 2 * W);
            var two = Agent(SoggettoSourceApproach.CantusFirmus, 2, 0);
            var four = Agent(SoggettoSourceApproach.CantusFirmus, 2, 2) with { Name = "Four voices" };
            var box = new ApplyCounterpointAgentDialog(new[] { two, four }, new string[0], score, span);
            box.SetChoices(0, "5", 0);

            Assert.Equal(new[] { "Free voice 2 (above)", "Free voice 1 (above)" }, box.VoicesListed.Select(v => v.Name));
            Assert.Equal(2, box.StaffLists.Count);
            // The lists start on the staves without notes in the span, from the top.
            Assert.Equal(new[] { 1, 2 }, box.StaffLists.Select(l => l.SelectedIndex));
            Assert.True(box.ApplyEnabled);
            Assert.Equal("", box.StavesNoteText);

            box.StaffLists[1].SelectedIndex = 1;
            Assert.False(box.ApplyEnabled);
            Assert.Contains("same staff", box.StavesNoteText);

            // A staff with notes in the span: said, and asked about at Apply.
            box.StaffLists[1].SelectedIndex = 0;
            Assert.True(box.ApplyEnabled);
            Assert.Contains("has notes in the span", box.StavesNoteText);
            string? asked = null;
            Assert.False(box.TryAccept(askWriteOver: q => { asked = q; return SaveClearChoice.Cancel; }));
            Assert.Contains("written over them", asked);
            Assert.Null(box.VoiceStaves);
            Assert.True(box.TryAccept(askWriteOver: _ => SaveClearChoice.ClearWithoutSave));
            Assert.Equal(new[] { Ch(score, 1), Ch(score, 0) }, box.VoiceStaves!.Select(v => v.Channel));

            // An agent with more voices than the score has staves: Apply waits.
            box.SetChoices(1, "5", 0);
            Assert.Equal(4, box.StaffLists.Count);
            Assert.False(box.ApplyEnabled);
            Assert.Contains("Add Surface Channel", box.StavesNoteText);
            box.Close();
        });
    }

    /// <summary>
    /// A probe, not a test of anything: with APPLY_BOX_PICTURE set to a file path it opens the
    /// Apply box off screen over a five-staff score whose third staff holds the melody, for an
    /// agent generating three voices, and writes a picture of it to that path. Without the
    /// variable it does nothing.
    /// </summary>
    [Fact]
    public void Writes_a_picture_of_the_Apply_box()
    {
        string? path = System.Environment.GetEnvironmentVariable("APPLY_BOX_PICTURE");
        if (string.IsNullOrWhiteSpace(path)) return;
        TestApplication.RunOnApplicationThread(() =>
        {
            var score = new Composition(surfaceChannelCount: 5, initialMeasureCount: 6);
            string[] names = { "Superius", "Altus", "Tenor", "Bassus", "Quintus" };
            var order = score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
            for (int i = 0; i < order.Count; i++) score.GetChannelMetadata(order[i])!.Name = names[i];
            Note(score, order[2], 2 * W, W, 62);
            var agent = Agent(SoggettoSourceApproach.CantusFirmus, 2, 1, WritingTechnique.ByLengthPitchTogether)
                with { Name = "Palestrina, by length pitch together" };
            var box = new ApplyCounterpointAgentDialog(new[] { agent }, new string[0], score, new ChrononSpan(2 * W, 2 * W))
            {
                Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = System.Windows.WindowStartupLocation.Manual,
            };
            box.Show();
            try
            {
                Pump();
                if (System.Environment.GetEnvironmentVariable("APPLY_BOX_SAME_STAFF") is { Length: > 0 })
                    box.StaffLists[1].SelectedIndex = box.StaffLists[0].SelectedIndex;
                // C172: the box as it stands once voices have been generated from it.
                if (System.Environment.GetEnvironmentVariable("APPLY_BOX_AFTER_APPLY") is { Length: > 0 })
                {
                    box.Run = _ => System.Threading.Tasks.Task.FromResult<CounterpointAgentApplication.Outcome?>(
                        new CounterpointAgentApplication.Outcome(true, ""));
                    box.PressApplyAsync().GetAwaiter().GetResult();
                }
                Pump();
                var root = (System.Windows.FrameworkElement)box.Content;
                const double scale = 2;
                var picture = new System.Windows.Media.Imaging.RenderTargetBitmap(
                    (int)System.Math.Ceiling(root.ActualWidth * scale), (int)System.Math.Ceiling(root.ActualHeight * scale),
                    96 * scale, 96 * scale, System.Windows.Media.PixelFormats.Pbgra32);
                var drawing = new System.Windows.Media.DrawingVisual();
                using (var context = drawing.RenderOpen())
                {
                    var whole = new System.Windows.Rect(0, 0, root.ActualWidth, root.ActualHeight);
                    context.DrawRectangle(System.Windows.Media.Brushes.Black, null, whole);
                    context.DrawRectangle(new System.Windows.Media.VisualBrush(root)
                        { Stretch = System.Windows.Media.Stretch.None }, null, whole);
                }
                picture.Render(drawing);
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(picture));
                using var file = System.IO.File.Create(path);
                encoder.Save(file);
            }
            finally
            {
                box.Close();
            }
        });
    }

    private static void Pump()
    {
        for (int i = 0; i < 6; i++)
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.ApplicationIdle, new System.Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }
    }

    // ── Ruling C172 (2026-12-05): the Apply box stays open, and applying again takes the
    //    voices generated last out of the score first. ──

    private static void EmptyTheUndoHistory()
    {
        Zylafaun.Services.UndoRedoManager.Instance.Clear();
        Zylafaun.Services.Editing.EditHistory.Reset();
    }

    /// <summary>A three-staff score with a melody on its top staff over the span, and one of
    /// his own notes inside the span on its bottom staff.</summary>
    private static (Composition Score, ChrononSpan Span, int Bottom) ScoreToApplyOver()
    {
        var score = new Composition(surfaceChannelCount: 3, initialMeasureCount: 12);
        NameTheMode(score);
        PutWholeNotes(score, Ch(score, 0), 3, 62, 65, 64, 62);
        PutWholeNotes(score, Ch(score, 0), 8, 65, 67, 64, 62);
        int bottom = Ch(score, 2);
        Note(score, bottom, 4 * W, W, 74);
        return (score, new ChrononSpan(2 * W, 8 * W), bottom);
    }

    /// <summary>The agent applied and recorded, as the Studio's run does it.</summary>
    private static CounterpointAgentApplication.Outcome Generate(
        Composition score, ChrononSpan span, CounterpointStyleAgentDefinition agent, long seed,
        IReadOnlyList<CounterpointAgentApplication.VoiceStaff> staves, System.Action? redraw = null)
    {
        var prepared = CounterpointAgentApplication.Prepare(score, span, agent, seed, voiceStaves: staves);
        Assert.NotNull(prepared.Request);
        var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), prepared.Request!);
        return CounterpointAgentApplication.PlaceRecorded(
            score, span, prepared, result, incomplete: false, $"Apply the counterpoint agent (seed {seed})", redraw);
    }

    [Fact]
    public void AppliedAgain_TheVoicesGeneratedLastAreTakenOut_AndTheNewOnesAreTheOnlyUndoStep()
    {
        EmptyTheUndoHistory();
        var (score, span, bottom) = ScoreToApplyOver();
        var agent = Agent(SoggettoSourceApproach.CantusFirmus);
        var staves = CounterpointAgentApplication.GeneratedVoicesOf(agent)
            .Select(v => new CounterpointAgentApplication.VoiceStaff(v, bottom)).ToList();
        var before = AllEvents(score);
        var history = Zylafaun.Services.UndoRedoManager.Instance;

        int redraws = 0;
        var first = Generate(score, span, agent, 7, staves, () => redraws++);
        Assert.True(first.Success, first.Message);
        Assert.NotNull(first.Recorded);
        var afterFirst = AllEvents(score);
        Assert.True(CounterpointAgentApplication.StandsAsGenerated(first.Recorded!));

        // Taken out: every staff as before (his note the voice went over included), the roll
        // drawn again, and the step no longer the next undo.
        Assert.True(CounterpointAgentApplication.TakeOut(first.Recorded!));
        Assert.Equal(before, AllEvents(score));
        Assert.Equal(1, redraws);
        Assert.False(history.CanUndo);

        // The agent applied in its place generated nothing: put back, and one undo takes it out.
        CounterpointAgentApplication.PutBack(first.Recorded!);
        Assert.Equal(afterFirst, AllEvents(score));
        Assert.True(history.CanUndo);

        // Applied again with another seed: one step in the history, back to the score as he had it.
        Assert.True(CounterpointAgentApplication.TakeOut(first.Recorded!));
        var second = Generate(score, span, agent, 8, staves);
        Assert.True(second.Success, second.Message);
        var afterSecond = AllEvents(score);
        history.Undo();
        Assert.Equal(before, AllEvents(score));
        Assert.False(history.CanUndo);
        history.Redo();
        Assert.Equal(afterSecond, AllEvents(score));

        EmptyTheUndoHistory();
    }

    [Fact]
    public void TheVoicesAreNotTakenOut_AfterHeChangesTheScore_OrWhenTheyCameFromAmanuensisMode()
    {
        EmptyTheUndoHistory();
        var (score, span, bottom) = ScoreToApplyOver();
        var agent = Agent(SoggettoSourceApproach.CantusFirmus);
        var staves = CounterpointAgentApplication.GeneratedVoicesOf(agent)
            .Select(v => new CounterpointAgentApplication.VoiceStaff(v, bottom)).ToList();
        var applied = Generate(score, span, agent, 7, staves).Recorded!;

        // Amanuensis mode: the music may hold notes he changed or entered.
        applied.HoldsHandWork = true;
        var generated = AllEvents(score);
        Assert.False(CounterpointAgentApplication.TakeOut(applied));
        Assert.Equal(generated, AllEvents(score));
        applied.HoldsHandWork = false;

        // He changes a note on another staff: the score no longer stands as the agent left it.
        var melodyNote = score.Measures.SelectMany(m => m.GetChannelBar(Ch(score, 0))!.Events.OfType<ZyNote>()).First();
        melodyNote.MidiNoteNum += 2;
        var changed = AllEvents(score);
        Assert.False(CounterpointAgentApplication.StandsAsGenerated(applied));
        Assert.False(CounterpointAgentApplication.TakeOut(applied));
        Assert.Equal(changed, AllEvents(score));

        EmptyTheUndoHistory();
    }

    [Fact]
    public void PutBack_RecordsTheApplicationAgain_WhenTheHistoryWasEmptiedMeanwhile()
    {
        EmptyTheUndoHistory();
        var (score, span, bottom) = ScoreToApplyOver();
        var agent = Agent(SoggettoSourceApproach.CantusFirmus);
        var staves = CounterpointAgentApplication.GeneratedVoicesOf(agent)
            .Select(v => new CounterpointAgentApplication.VoiceStaff(v, bottom)).ToList();
        var before = AllEvents(score);
        var applied = Generate(score, span, agent, 7, staves).Recorded!;
        var generated = AllEvents(score);
        var history = Zylafaun.Services.UndoRedoManager.Instance;

        Assert.True(CounterpointAgentApplication.TakeOut(applied));
        // Amanuensis mode's working piece becomes the document being edited: the history is emptied.
        Zylafaun.Services.Editing.EditHistory.EnterDocument(new object());
        Assert.False(history.CanRedo);

        CounterpointAgentApplication.PutBack(applied);
        Assert.Equal(generated, AllEvents(score));
        Assert.True(history.CanUndo);
        history.Undo();
        Assert.Equal(before, AllEvents(score));

        EmptyTheUndoHistory();
    }

    /// <summary>D583 fifth amendment: the agent chosen puts its saved seed in the Seed box.</summary>
    [Fact]
    public void TheApplyBox_FillsInTheSeedTheAgentWasSavedWith()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            var seeded = Agent(SoggettoSourceApproach.CantusFirmus) with { Name = "Seeded", Seed = 4711 };
            var other = Agent(SoggettoSourceApproach.CantusFirmus) with { Name = "Other", Seed = 12 };
            var none = Agent(SoggettoSourceApproach.CantusFirmus) with { Name = "None" };
            ApplyCounterpointAgentDialog Open(params CounterpointStyleAgentDefinition[] agents) =>
                new(agents, new string[0]);

            var box = Open(seeded, other, none);
            Assert.Equal("4711", box.SeedBoxText);
            box.ChooseAgent(1);
            Assert.Equal("12", box.SeedBoxText);
            box.ChooseAgent(2);                       // none of its own: the other agent's goes
            Assert.Equal("", box.SeedBoxText);
            box.SetChoices(2, "99", 0);
            box.ChooseAgent(0);
            Assert.Equal("4711", box.SeedBoxText);
            box.SetChoices(0, "99", 0);
            box.ChooseAgent(2);                       // what he typed stays
            Assert.Equal("99", box.SeedBoxText);

            // Applied with a seed he typed: the next box keeps it while the agent is the same.
            box.SetChoices(0, "55", 0);
            Assert.True(box.TryAccept());
            Assert.Equal(55L, box.Seed);
            box.Close();
            box = Open(seeded, other);
            Assert.Equal("55", box.SeedBoxText);
            box.Close();
            // Saved again since, with another seed: the new seed is filled in.
            box = Open(seeded with { Seed = 8 }, other);
            Assert.Equal("8", box.SeedBoxText);
            box.Close();
        });
    }

    [Fact]
    public void TheApplyBox_StaysUsableAfterApply_WithOnlyAgentSeedCancelAndApply()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            EmptyTheUndoHistory();
            var (score, span, _) = ScoreToApplyOver();
            var one = Agent(SoggettoSourceApproach.CantusFirmus);
            var two = Agent(SoggettoSourceApproach.CantusFirmus, 1, 1) with { Name = "Two voices" };
            var box = new ApplyCounterpointAgentDialog(new[] { one, two }, new string[0], score, span);
            box.SetChoices(0, "7", 0);
            var before = AllEvents(score);
            var history = Zylafaun.Services.UndoRedoManager.Instance;

            bool generate = false;
            bool usableWhileWorking = true;
            bool closed = false;
            box.Closed += (_, _) => closed = true;
            int runs = 0;
            box.Run = b =>
            {
                runs++;
                usableWhileWorking = b.AgentListEnabled || b.SeedBoxEnabled || b.SoggettiListEnabled
                    || b.CancelEnabled || b.ApplyEnabled || b.StaffLists.Any(l => l.IsEnabled);
                var outcome = generate ? Generate(score, span, b.Agent!, b.Seed, b.VoiceStaves!) : null;
                return System.Threading.Tasks.Task.FromResult(outcome is { Success: true } ? outcome : null);
            };
            void Press() => box.PressApplyAsync().GetAwaiter().GetResult();
            void AllUsable()
            {
                Assert.True(box.AgentListEnabled);
                Assert.True(box.SeedBoxEnabled);
                Assert.True(box.SoggettiListEnabled);
                Assert.True(box.CancelEnabled);
                Assert.True(box.ApplyEnabled);
                Assert.All(box.StaffLists, l => Assert.True(l.IsEnabled));
            }
            void OnlyAgentSeedCancelAndApply()
            {
                Assert.True(box.AgentListEnabled);
                Assert.True(box.SeedBoxEnabled);
                Assert.True(box.CancelEnabled);
                Assert.True(box.ApplyEnabled);
                Assert.False(box.SoggettiListEnabled);
                Assert.All(box.StaffLists, l => Assert.False(l.IsEnabled));
            }

            // Before anything is generated, and after a press that generated nothing: everything.
            AllUsable();
            Press();
            Assert.Equal(1, runs);
            Assert.False(usableWhileWorking);
            Assert.Equal(before, AllEvents(score));
            AllUsable();

            // Voices generated: the box is still open, and only the four can be used.
            generate = true;
            Press();
            Assert.False(closed);
            Assert.NotEqual(before, AllEvents(score));
            OnlyAgentSeedCancelAndApply();

            // Another seed: the voices generated last are taken out first, so the history
            // holds one step and one undo gives the score as he had it.
            box.SetChoices(0, "8", 0);
            Press();
            var second = AllEvents(score);
            OnlyAgentSeedCancelAndApply();
            history.Undo();
            Assert.Equal(before, AllEvents(score));
            Assert.False(history.CanUndo);
            history.Redo();
            Assert.Equal(second, AllEvents(score));

            // A press that generates nothing: the voices taken out are put back.
            generate = false;
            box.SetChoices(0, "9", 0);
            Press();
            Assert.Equal(second, AllEvents(score));
            Assert.True(history.CanUndo);
            OnlyAgentSeedCancelAndApply();

            // An agent that generates other voices: each needs a staff, so the lists can be
            // changed again; back on the agent applied they cannot.
            box.SetChoices(1, "9", 0);
            Assert.False(box.SoggettiListEnabled);
            Assert.All(box.StaffLists, l => Assert.True(l.IsEnabled));
            box.SetChoices(0, "9", 0);
            Assert.All(box.StaffLists, l => Assert.False(l.IsEnabled));

            box.Close();
            EmptyTheUndoHistory();
        });
    }

    /// <summary>
    /// D583 seventh amendment (2026-12-25, his words: "we need to temporarily store each tree,
    /// and then, when the user is finished generating candidates we provide a list of the
    /// generated candidates for the user to choose from"): every version generated from the box
    /// is kept as a candidate; the one chosen in the Candidates list stands in the score, with
    /// its own tree; one undo still gives the score as it was before any of them.
    /// </summary>
    [Fact]
    public void TheApplyBox_KeepsEveryVersionAsACandidate_AndTheOneChosenStandsInTheScoreWithItsTree()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            EmptyTheUndoHistory();
            var (score, span, _) = ScoreToApplyOver();
            var one = Agent(SoggettoSourceApproach.CantusFirmus);
            var box = new ApplyCounterpointAgentDialog(new[] { one }, new string[0], score, span);
            var before = AllEvents(score);
            var history = Zylafaun.Services.UndoRedoManager.Instance;
            box.Run = b =>
            {
                var outcome = Generate(score, span, b.Agent!, b.Seed, b.VoiceStaves!);
                return System.Threading.Tasks.Task.FromResult(outcome is { Success: true } ? outcome : null);
            };
            void Press() => box.PressApplyAsync().GetAwaiter().GetResult();

            Assert.False(box.CandidatesShown);
            var versions = new List<(List<string> Events, DeepStructureNode? Tree)>();
            foreach (string seed in new[] { "7", "8", "9" })
            {
                box.SetChoices(0, seed, 0);
                Press();
                versions.Add((AllEvents(score), score.GenerativeTree));
            }
            Assert.True(box.CandidatesShown);
            Assert.Equal(3, box.CandidateLabels.Count);
            Assert.StartsWith("1. Seed 7, ", box.CandidateLabels[0]);
            Assert.StartsWith("3. Seed 9, ", box.CandidateLabels[2]);
            Assert.Equal(2, box.CandidateChosenIndex);          // the last generated stands in the score
            Assert.Equal(3, versions.Select(v => v.Tree).Distinct().Count());   // each has a tree of its own

            // The first candidate chosen: its notes and its tree stand in the score.
            box.ChooseCandidate(0);
            Assert.Equal(versions[0].Events, AllEvents(score));
            Assert.Same(versions[0].Tree, score.GenerativeTree);
            Assert.Equal(7, score.GenerativeTree!.Generator!.Seed);
            box.ChooseCandidate(1);
            Assert.Equal(versions[1].Events, AllEvents(score));
            Assert.Same(versions[1].Tree, score.GenerativeTree);
            Assert.Equal(8, score.GenerativeTree!.Generator!.Seed);

            // One undo gives the score as it stood before any candidate; redo, the one chosen.
            history.Undo();
            Assert.Equal(before, AllEvents(score));
            history.Redo();
            Assert.Equal(versions[1].Events, AllEvents(score));

            // Another seed after a choice: it joins the list, and the earlier ones can still be chosen.
            box.SetChoices(0, "10", 0);
            Press();
            Assert.Equal(4, box.CandidateLabels.Count);
            Assert.Equal(3, box.CandidateChosenIndex);
            box.ChooseCandidate(2);
            Assert.Equal(versions[2].Events, AllEvents(score));
            Assert.Equal(9, score.GenerativeTree!.Generator!.Seed);

            box.Close();
            Assert.Equal(versions[2].Events, AllEvents(score));     // the one chosen stays
            EmptyTheUndoHistory();
        });
    }

    /// <summary>
    /// D583 eighth amendment (2026-12-25, his "yes, build that command"): "Generate this passage
    /// again" marks the passage the piece holds and opens the box set for the piece's own agent:
    /// that agent chosen, its seed in the Seed box, each voice on the staff it was written on,
    /// though that staff now holds notes.
    /// </summary>
    [Fact]
    public void GenerateThisPassageAgain_SetsTheBoxForThePiecesOwnAgent_ItsSeedAndItsStaves()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            EmptyTheUndoHistory();
            var (score, span, _) = ScoreToApplyOver();
            var agent = Agent(SoggettoSourceApproach.CantusFirmus);
            int middle = Ch(score, 1);
            var staves = CounterpointAgentApplication.GeneratedVoicesOf(agent)
                .Select(v => new CounterpointAgentApplication.VoiceStaff(v, middle)).ToList();
            Assert.True(Generate(score, span, agent, 7, staves).Success);

            // The piece holds the passage and the staff.
            Assert.Equal(span, CounterpointAgentApplication.StoredPassageOf(score));
            Assert.Equal(new[] { middle }, score.GenerativeTree!.Generator!.StavesWritten);

            var saved = Agent(SoggettoSourceApproach.CantusFirmus) with { Name = "A saved agent", Seed = 99 };
            var box = new ApplyCounterpointAgentDialog(new[] { saved }, new string[0], score, span);
            box.ChooseAgent(1);
            // Every staff has notes in the span now, so a saved agent's voice has no staff chosen.
            Assert.Equal(-1, box.StaffLists[0].SelectedIndex);

            Assert.True(box.ChooseThePiecesOwnAgent());
            Assert.Equal("7", box.SeedBoxText);
            Assert.Equal(1, box.StaffLists[0].SelectedIndex);     // the middle staff, second from the top
            Assert.True(box.ApplyEnabled);
            box.Close();

            // A piece no agent generated: no passage, and the box has nothing of its own to choose.
            var (plain, plainSpan, _) = ScoreToApplyOver();
            Assert.Null(CounterpointAgentApplication.StoredPassageOf(plain));
            var other = new ApplyCounterpointAgentDialog(new[] { saved }, new string[0], plain, plainSpan);
            Assert.False(other.ChooseThePiecesOwnAgent());
            other.Close();
            EmptyTheUndoHistory();
        });
    }

    /// <summary>
    /// His report 2026-12-05: he opened a file he had saved with voices generated into its
    /// empty staves; the staff lists stood blank and Apply greyed, and the line under them
    /// did not say why. The line now says that every staff has notes in the span; a staff
    /// chosen in each list makes Apply usable.
    /// </summary>
    [Fact]
    public void WhereEveryStaffHasNotesInTheSpan_TheListsAreBlank_AndTheLineSaysWhy()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            var (score, span, bottom) = ScoreToApplyOver();
            Note(score, Ch(score, 1), 4 * W, W, 67);        // the middle staff too: no staff is free
            var agent = Agent(SoggettoSourceApproach.CantusFirmus);
            var box = new ApplyCounterpointAgentDialog(new[] { agent }, new string[0], score, span);

            Assert.All(box.StaffLists, l => Assert.Equal(-1, l.SelectedIndex));
            Assert.False(box.ApplyEnabled);
            Assert.Contains("Every staff of the score has notes in the span", box.StavesNoteText);

            box.StaffLists[0].SelectedIndex = 2;
            Assert.True(box.ApplyEnabled);
            Assert.Contains("has notes in the span", box.StavesNoteText);
            box.Close();
        });
    }

    /// <summary>
    /// Ruling C172 first amendment (his words 2026-12-05: "Place the Melody in its proper
    /// place and just have its drop list say that it's the fixed melody, and have it
    /// disabled with that"): the melody has a row of its own among the voices' rows, under
    /// the voices generated above it and over those generated below it; its list cannot be
    /// used and reads "The fixed melody", then the melody's staff where it can be told.
    /// An agent that generates a voice in the melody's place has no such row.
    /// </summary>
    [Fact]
    public void TheMelodyHasARowOfItsOwn_InItsPlaceAmongTheVoices_ItsListDisabled()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            // The melody on the top staff, the middle staff empty, a note of his on the bottom staff.
            var (score, span, _) = ScoreToApplyOver();
            var twoAboveOneBelow = Agent(SoggettoSourceApproach.CantusFirmus, 2, 1);
            var voiceInTheMelodysPlace = Agent(SoggettoSourceApproach.ChantParaphrase, 1, 1) with { Name = "Paraphrase" };
            var box = new ApplyCounterpointAgentDialog(
                new[] { twoAboveOneBelow, voiceInTheMelodysPlace }, new string[0], score, span);

            Assert.Equal(new[] { "Free voice 2 (above)", "Free voice 1 (above)", "Free voice 1 (below)" },
                box.VoicesListed.Select(v => v.Name));
            Assert.Equal(new[] { 0, 1, 3 }, box.StaffLists.Select(l => System.Windows.Controls.Grid.GetRow(l)));
            Assert.Equal(2, box.MelodyRowIndex);
            Assert.False(box.MelodyRowEnabled);
            // Two staves not chosen for a voice have notes in the span: Apply will ask which is the melody.
            Assert.Equal("The fixed melody, asked at Apply", box.MelodyRowText);

            // The bottom staff chosen for a voice: one staff is left with notes, the melody's.
            box.StaffLists[2].SelectedIndex = 2;
            Assert.Equal("The fixed melody, staff 1", box.MelodyRowText);
            // The melody's staff chosen for a voice too: no melody is left in the span.
            box.StaffLists[0].SelectedIndex = 0;
            Assert.Equal("The fixed melody, none in the span", box.MelodyRowText);

            // An agent that generates a voice in the melody's place: that voice's row stands there.
            box.SetChoices(1, "", 0);
            Assert.Equal(new[] { "Free voice 1 (above)", "Cantus voice", "Free voice 1 (below)" },
                box.VoicesListed.Select(v => v.Name));
            Assert.Null(box.MelodyRowText);
            Assert.Equal(-1, box.MelodyRowIndex);
            Assert.Equal(new[] { 0, 1, 2 }, box.StaffLists.Select(l => System.Windows.Controls.Grid.GetRow(l)));
            box.Close();
        });
    }

    [Fact]
    public void AppliedAgain_AStaffHeAnsweredForIsNotAskedAboutAgain_UntilHeChangesTheScore()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            EmptyTheUndoHistory();
            var (score, span, bottom) = ScoreToApplyOver();
            var agent = Agent(SoggettoSourceApproach.CantusFirmus);
            var box = new ApplyCounterpointAgentDialog(new[] { agent }, new string[0], score, span);
            box.SetChoices(0, "7", 0);
            box.StaffLists[0].SelectedIndex = 2;            // the staff holding his note in the span
            box.Run = b => System.Threading.Tasks.Task.FromResult<CounterpointAgentApplication.Outcome?>(
                Generate(score, span, b.Agent!, b.Seed, b.VoiceStaves!));
            int asked = 0;
            SaveClearChoice WriteOver(string question) { asked++; return SaveClearChoice.ClearWithoutSave; }
            void Press() => box.PressApplyAsync(askWriteOver: WriteOver).GetAwaiter().GetResult();

            Press();
            Assert.Equal(1, asked);

            // Another seed: his note is back under the question he has answered; not asked again.
            box.SetChoices(0, "8", 0);
            Press();
            Assert.Equal(1, asked);

            // He changes a generated note: the voices stay, and Apply asks before going over them.
            var generated = score.Measures
                .SelectMany(m => m.GetChannelBar(bottom)!.Events.OfType<ZyNote>())
                .First(n => n.AbsoluteStartTime >= span.Start);
            generated.MidiNoteNum += 1;
            box.SetChoices(0, "9", 0);
            Press();
            Assert.Equal(2, asked);
            // His change is one undo away: the application before it was not taken out.
            Zylafaun.Services.UndoRedoManager.Instance.Undo();
            Assert.Contains(score.Measures.SelectMany(m => m.GetChannelBar(bottom)!.Events.OfType<ZyNote>()),
                n => n.EventId == generated.EventId && n.MidiNoteNum == generated.MidiNoteNum);

            box.Close();
            EmptyTheUndoHistory();
        });
    }
}

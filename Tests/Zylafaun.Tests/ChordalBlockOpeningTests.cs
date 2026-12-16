using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Texture;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C169 first amendment (2026-12-05, his answer "3" to C169's question: "the use of
/// blocks should be at the discretion of the user. When a melody opens a phrase in long, even
/// notes, notify the user of that option with a checkbox for whether or not to continue to
/// have that choice"). Applied to a span, an agent writing By length pitch together asks, for
/// each phrase the melody standing there opens in long even notes, whether a chordal block with
/// the melody takes the place of the point of imitation; a checkbox turns the choice off.
/// </summary>
public class ChordalBlockOpeningTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static readonly long Crotchet = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);
    private const string MelodyName = "Gia fu chi tenor (block openings test)";

    /// <summary>Palestrina's tenor of the Benedictus of Missa Gia fu chi m'ebbe cara at its own
    /// lengths: it opens on three D whole notes, and the phrase the technique cuts from measure 12,
    /// beat 3 opens on five half notes (G sharp, A, E, E, E); its block begins on measure 13.</summary>
    internal static List<VoiceEvent> GiaFuChiTenor()
    {
        (int Start, int Length, int Pitch)[] notes =
        {
            (0, 4, 62), (4, 4, 62), (8, 4, 62), (18, 2, 60), (20, 2, 60), (22, 2, 60), (24, 1, 62), (25, 1, 64),
            (26, 1, 65), (27, 1, 64), (28, 1, 62), (29, 1, 60), (30, 1, 59), (31, 1, 57), (32, 2, 55), (34, 4, 57),
            (38, 2, 56), (40, 2, 57), (42, 2, 64), (44, 2, 64), (46, 2, 64), (48, 1, 65), (49, 1, 67), (50, 1, 69),
            (51, 1, 67), (52, 1, 65), (53, 1, 64), (54, 1, 62), (55, 1, 60), (56, 4, 62), (60, 3, 67), (63, 1, 65),
            (64, 2, 64), (66, 4, 62), (70, 2, 61), (72, 8, 62),
        };
        return notes.Select(n => new VoiceEvent(n.Start * Crotchet, n.Length * Crotchet, n.Pitch)).ToList();
    }

    /// <summary>The tenor from measure 3 of a D Dorian score of 24 measures; the span is its 20 measures.</summary>
    private static Composition Score() => SpanTechniqueTrial.ScoreWith(24, "Dorian", 62, 3, GiaFuChiTenor(), null, MelodyName);

    private static readonly ChrononSpan Span = new(2 * W, 20 * W);

    private static int MelodyStaff(Composition score) => score.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;

    internal static CounterpointStyleAgentDefinition Agent() =>
        CounterpointStyleAgentDefinition.CreateNew(
            "Block openings test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!.DissonanceMethodId,
            StyleLabel = StyleSettingsPresets.LateRenaissancePolyphony,
            StyleYear = 1570,
            UsesStylePresets = true,
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };

    /// <summary>The question's hooks for one test: the setting as given, the answers from
    /// <paramref name="answer"/> for this test's melody (another test's composition may reach
    /// the hooks while they are set: it is answered "the point of imitation" and not recorded),
    /// the switch's saving caught. Put back on Dispose.</summary>
    private sealed class Hooks : IDisposable
    {
        private readonly Func<ChordalBlockOpeningQuestion, ChordalBlockOpeningAnswer>? _asker = ChordalBlockOpeningOffer.Asker;
        private readonly Func<bool>? _offer = ChordalBlockOpeningOffer.OfferSettingOverride;
        private readonly Action<bool>? _save = ChordalBlockOpeningOffer.SaveSettingOverride;
        public List<ChordalBlockOpeningQuestion> Asked { get; } = new();
        public List<bool> Saved { get; } = new();

        public Hooks(bool offer, Func<ChordalBlockOpeningQuestion, ChordalBlockOpeningAnswer> answer)
        {
            ChordalBlockOpeningOffer.OfferSettingOverride = () => offer;
            ChordalBlockOpeningOffer.SaveSettingOverride = value => { lock (Saved) Saved.Add(value); };
            ChordalBlockOpeningOffer.Asker = question =>
            {
                if (question.MelodyName != MelodyName) return new ChordalBlockOpeningAnswer(false, true);
                lock (Asked) Asked.Add(question);
                return answer(question);
            };
        }

        public void Dispose()
        {
            ChordalBlockOpeningOffer.Asker = _asker;
            ChordalBlockOpeningOffer.OfferSettingOverride = _offer;
            ChordalBlockOpeningOffer.SaveSettingOverride = _save;
        }
    }

    private static CounterpointAgentApplication.Preparation Prepare(Composition score)
        => CounterpointAgentApplication.Prepare(score, Span, Agent(), seed: 1, melodyChannel: MelodyStaff(score));

    [Fact]
    public void TheTenorOpensTwoPhrasesInLongEvenNotes_ThreeWholeNotesAndFiveHalfNotes()
    {
        using var hooks = new Hooks(offer: false, _ => new ChordalBlockOpeningAnswer(false, true));
        var prepared = Prepare(Score());
        Assert.NotNull(prepared.Request);
        var openings = ByLengthPitchTogetherWriting.PhraseOpeningsOf(prepared.Request!);
        Assert.Equal(2, openings.Count);
        var (first, firstOnThePage, firstBlock) = openings[0];
        Assert.Equal((3, (long)W, 3), (first.Notes, first.NoteLength, first.Measures));
        Assert.Equal((0L, 0L), (firstOnThePage, firstBlock));
        var (second, secondOnThePage, secondBlock) = openings[1];
        Assert.Equal((5, (long)W / 2, 2), (second.Notes, second.NoteLength, second.Measures));
        Assert.Equal((19 * (long)W / 2, 10 * (long)W), (secondOnThePage, secondBlock));
    }

    [Fact]
    public void HeIsAskedAtEachOpening_ByItsPlaceInTheScore_AndHisChoicesTravelWithTheRequest()
    {
        using var hooks = new Hooks(offer: true, q => new ChordalBlockOpeningAnswer(Block: q.Number == 1, KeepOffering: true));
        var prepared = Prepare(Score());
        Assert.NotNull(prepared.Request);
        Assert.Equal(2, hooks.Asked.Count);
        var (first, second) = (hooks.Asked[0], hooks.Asked[1]);
        Assert.Equal(("measure 3, beat 1", 3, "whole note", 3, "measure 3", 1, 2),
            (first.PlaceInTheScore, first.Notes, first.NoteName, first.Measures, first.BlockFrom, first.Number, first.Of));
        Assert.Equal(("measure 12, beat 3", 5, "half note", 2, "measure 13", 2, 2),
            (second.PlaceInTheScore, second.Notes, second.NoteName, second.Measures, second.BlockFrom, second.Number, second.Of));
        // The melody is in chant note lengths: the search's time is the page's.
        Assert.Equal(new[] { 0L }, prepared.Request!.ChordalBlockOpenings);
        Assert.Empty(hooks.Saved);
    }

    [Fact]
    public void WithTheBoxUnticked_HisClickHolds_TheChoiceIsTurnedOff_AndNoLaterOpeningIsAsked()
    {
        using var hooks = new Hooks(offer: true, _ => new ChordalBlockOpeningAnswer(Block: true, KeepOffering: false));
        var prepared = Prepare(Score());
        Assert.Single(hooks.Asked);
        Assert.Equal(new[] { false }, hooks.Saved);
        Assert.Equal(new[] { 0L }, prepared.Request!.ChordalBlockOpenings);
    }

    /// <summary>
    /// Ruling C172 (the Apply box kept open: "doing it again with the same settings but
    /// another seed or agent"): the choices made at one application are handed in at the next
    /// and stand, nothing asked; they do not stand for a melody whose openings are others.
    /// </summary>
    [Fact]
    public void AppliedAgainWithTheChoicesMadeBefore_NothingIsAsked_AndTheSameChoicesTravel()
    {
        using var hooks = new Hooks(offer: true, q => new ChordalBlockOpeningAnswer(Block: q.Number == 2, KeepOffering: true));
        var score = Score();
        var first = Prepare(score);
        Assert.Equal(2, hooks.Asked.Count);
        Assert.Equal(new[] { false, true }, first.BlockOpeningAnswers!.Select(a => a.Block));

        var again = CounterpointAgentApplication.Prepare(score, Span, Agent(), seed: 2, melodyChannel: MelodyStaff(score),
            blockOpeningsAnswered: first.BlockOpeningAnswers);
        Assert.Equal(2, hooks.Asked.Count);
        Assert.Equal(first.Request!.ChordalBlockOpenings, again.Request!.ChordalBlockOpenings);
        Assert.Equal(first.BlockOpeningAnswers, again.BlockOpeningAnswers);

        // Choices that name other openings than the melody has: he is asked.
        var other = CounterpointAgentApplication.Prepare(score, Span, Agent(), seed: 2, melodyChannel: MelodyStaff(score),
            blockOpeningsAnswered: new[] { new ChordalBlockOpeningChoice(0, true) });
        Assert.Equal(4, hooks.Asked.Count);
        Assert.Equal(new[] { false, true }, other.BlockOpeningAnswers!.Select(a => a.Block));
    }

    [Fact]
    public void WithTheBoxUnticked_TheOpeningsNotAskedAreKeptAsThePointOfImitation()
    {
        using var hooks = new Hooks(offer: true, _ => new ChordalBlockOpeningAnswer(Block: true, KeepOffering: false));
        var prepared = Prepare(Score());
        Assert.Single(hooks.Asked);
        Assert.Equal(new[] { true, false }, prepared.BlockOpeningAnswers!.Select(a => a.Block));
    }

    [Fact]
    public void WithTheSettingOff_NothingIsAsked_AndEveryOpeningTakesThePointOfImitation()
    {
        using var hooks = new Hooks(offer: false, _ => new ChordalBlockOpeningAnswer(true, true));
        var prepared = Prepare(Score());
        Assert.Empty(hooks.Asked);
        Assert.Null(prepared.Request!.ChordalBlockOpenings);
    }

    [Fact]
    public void TheBoxNamesThePhrasesPlace_TheNotes_TheBlocksMeasures_AndWhereTheChoiceIsTurnedOnAgain()
    {
        string text = ChordalBlockOpeningOffer.QuestionText(
            new ChordalBlockOpeningQuestion("Tenor", "measure 12, beat 3", 5, "half note", 2, "measure 13", 2, 2));
        Assert.Contains("'Tenor' opens a phrase at measure 12, beat 3 of the score in 5 half notes (phrase 2 of 2 so opened).", text);
        Assert.Contains("from measure 13, for 2 measures", text);
        Assert.Contains("the menu Settings, item Other, section Notifications", text);
        Assert.Equal(new[] { "A chordal block with the melody here", "The point of imitation here" }, ChordalBlockOpeningOffer.Choices);
    }

    [Fact]
    public void TheSettingIsOnByDefault()
        => Assert.True(new Zylafaun.Services.Settings.SharedSettings().OfferChordalBlockAtPhraseOpenings);

    /// <summary>The attacks inside measures [<paramref name="from"/>, <paramref name="to"/>) of
    /// the score (1-based) on a staff, the continuation of a tie not counted.</summary>
    private static HashSet<ulong> Attacks(Composition score, int channel, int from, int to)
        => score.Measures.Select(m => m.GetChannelBar(channel)).Where(b => b is not null)
            .SelectMany(b => b!.Events.OfType<ZyNote>())
            .Where(n => !n.TiedLeft && n.AbsoluteStartTime >= (ulong)(from - 1) * W && n.AbsoluteStartTime < (ulong)(to - 1) * W)
            .Select(n => n.AbsoluteStartTime).ToHashSet();

    [Fact]
    public void AtAChosenOpening_EveryGeneratedVoiceStrikesWithTheMelody_AndNowhereElse()
    {
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            CounterpointAgentApplication.Outcome Apply(bool blocks, out Composition score)
            {
                using var hooks = new Hooks(offer: true, _ => new ChordalBlockOpeningAnswer(blocks, true));
                score = Score();
                return CounterpointAgentApplication.Apply(score, Span, Agent(), seed: 1, melodyChannel: MelodyStaff(score),
                    timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(120), _ => false), captureAnnotations: false);
            }
            var outcome = Apply(blocks: true, out var withBlocks);
            Assert.True(outcome.Success, outcome.Message);
            int melody = MelodyStaff(withBlocks);
            foreach (var (from, to) in new[] { (3, 6), (13, 15) })
            {
                var struck = Attacks(withBlocks, melody, from, to);
                Assert.NotEmpty(struck);
                foreach (int channel in outcome.ChannelsWritten!)
                    Assert.Equal(struck.OrderBy(t => t), Attacks(withBlocks, channel, from, to).OrderBy(t => t));
            }
            // The point of imitation there instead: the voices do not all strike with the melody.
            var without = Apply(blocks: false, out var withPoints);
            Assert.True(without.Success, without.Message);
            var melodyAt13 = Attacks(withPoints, MelodyStaff(withPoints), 13, 15);
            Assert.False(without.ChannelsWritten!.All(c => Attacks(withPoints, c, 13, 15).SetEquals(melodyAt13)));
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>
    /// A probe, not a test of anything: with BLOCK_OPENING_BOX_PICTURE set to a file path it
    /// builds the question's box (the house choice box, as MainWindow shows it) for the Gia fu
    /// chi tenor's second opening, shows it off screen, and writes a picture of it to that
    /// path. Without the variable it does nothing.
    /// </summary>
    [Fact]
    public void Writes_a_picture_of_the_question_box()
    {
        string? path = Environment.GetEnvironmentVariable("BLOCK_OPENING_BOX_PICTURE");
        if (string.IsNullOrWhiteSpace(path)) return;
        TestApplication.RunOnApplicationThread(() =>
        {
            var question = new ChordalBlockOpeningQuestion("Tenor", "measure 12, beat 3", 5, "half note", 2, "measure 13", 2, 2);
            var box = Zylafaun.Views.Dialogs.MessageBoxLite.BuildChoicesWithCheck(
                ChordalBlockOpeningOffer.QuestionText(question), ChordalBlockOpeningOffer.Caption,
                ChordalBlockOpeningOffer.Choices, ChordalBlockOpeningOffer.CheckText, true, out _,
                ChordalBlockOpeningOffer.CloseText);
            box.Left = -4000;
            box.Top = -4000;
            box.ShowActivated = false;
            box.ShowInTaskbar = false;
            box.WindowStartupLocation = System.Windows.WindowStartupLocation.Manual;
            box.Show();
            try
            {
                Pump();
                var root = (System.Windows.FrameworkElement)box.Content;
                const double scale = 2;
                var picture = new System.Windows.Media.Imaging.RenderTargetBitmap(
                    (int)Math.Ceiling(root.ActualWidth * scale), (int)Math.Ceiling(root.ActualHeight * scale),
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
                System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }
    }

    // ── The planner (Texture/ChordalBlockPlanning.cs) ──

    private static FreeVoiceSlotSpec Slot(string name, bool above, int stack, int low, int high) =>
        new(name, Above: above, StackIndex: stack, new Ambitus(low, high),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static FreeVoiceSlotSpec[] ThreeSlots() => new[]
    {
        Slot("Free voice 1 (above)", true, 1, 64, 79),
        Slot("Free voice 2 (above)", true, 2, 69, 84),
        Slot("Free voice 1 (below)", false, 1, 43, 60),
    };

    /// <summary>Two phrases of eight whole-measure given notes each, abutting.</summary>
    private static (List<VoiceEvent> Given, List<(ulong, ulong)> Phrases) TwoPhrases()
    {
        var given = Enumerable.Range(0, 16).Select(i => new VoiceEvent(i * (long)W, (long)W, 62)).ToList();
        return (given, new List<(ulong, ulong)> { (0, 8 * W), (8 * W, 16 * W) });
    }

    [Fact]
    public void TheBlockAtAnOpening_StandsWithTheStylesBlocksOff_InTheMelodysRhythm_FromThePhrasesFirstMeasure()
    {
        var (given, phrases) = TwoPhrases();
        long w = (long)W;
        // The melody: half notes over measures 9 and 10, a whole note on measure 11.
        var struck = new List<long> { 8 * w, 8 * w + w / 2, 9 * w, 9 * w + w / 2, 10 * w };
        var blocks = ChordalBlockPlanner.Plan(given, phrases, ThreeSlots(), null, null, null, null,
            ChordalBlockPlannerOptions.PracticeDefault, seed: 5, struck,
            new[] { new ChordalBlockAtOpening(Phrase: 1, FirstGivenIndex: 8, GivenNotes: 3) });
        var block = Assert.Single(blocks);
        Assert.Equal((1, 8), (block.Phrase, block.FirstGivenIndex));
        Assert.Equal(new[] { GivenNoteRhythm.TwoNotes, GivenNoteRhythm.TwoNotes, GivenNoteRhythm.SingleNote }, block.Shapes);
        var outcome = Assert.Single(ChordalBlockPlanner.LastOpenings!);
        Assert.Equal((3, (string?)null), (outcome.Placed, outcome.NotPlaced));
        // The same plan without the opening: no block at all (the style's blocks are off).
        Assert.Empty(ChordalBlockPlanner.Plan(given, phrases, ThreeSlots(), null, null, null, null,
            ChordalBlockPlannerOptions.PracticeDefault, seed: 5, struck));
        Assert.Null(ChordalBlockPlanner.LastOpenings);
    }

    [Fact]
    public void TheBlockAtAnOpening_StopsAtTheFirstMeasureTheMelodyStrikesOffItsAttacks_AndUnderABreveIsNotPlaced()
    {
        var (given, phrases) = TwoPhrases();
        long w = (long)W;
        // A crotchet on the second beat of measure 10 ends the block there: one measure is left.
        var struck = new List<long> { 8 * w, 9 * w, 9 * w + w / 4 };
        var blocks = ChordalBlockPlanner.Plan(given, phrases, ThreeSlots(), null, null, null, null,
            ChordalBlockPlannerOptions.PracticeDefault, seed: 5, struck,
            new[] { new ChordalBlockAtOpening(Phrase: 1, FirstGivenIndex: 8, GivenNotes: 3) });
        Assert.Empty(blocks);
        var outcome = Assert.Single(ChordalBlockPlanner.LastOpenings!);
        Assert.Equal(0, outcome.Placed);
        Assert.Contains("struck off the block's attacks", outcome.NotPlaced);
    }

    [Fact]
    public void TheBlockAtAnOpening_NeverTakesThePhrasesLastMeasure()
    {
        var (given, phrases) = TwoPhrases();
        long w = (long)W;
        var struck = Enumerable.Range(8, 8).Select(i => i * w).ToList();
        var blocks = ChordalBlockPlanner.Plan(given, phrases, ThreeSlots(), null, null, null, null,
            ChordalBlockPlannerOptions.PracticeDefault, seed: 5, struck,
            new[] { new ChordalBlockAtOpening(Phrase: 1, FirstGivenIndex: 8, GivenNotes: 8) });
        var block = Assert.Single(blocks);
        Assert.Equal(7, block.Shapes.Count);
        Assert.Contains("last measure", ChordalBlockPlanner.LastOpenings![0].NotPlaced);
    }

    [Fact]
    public void ThePlannersOwnBlocks_AreAsBefore_WhereNoOpeningIsChosen()
    {
        var (given, phrases) = TwoPhrases();
        var on = ChordalBlockPlannerOptions.PracticeDefault with { PlanBlocks = true };
        var before = ChordalBlockPlanner.Plan(given, phrases, ThreeSlots(), null, null, null, null, on, seed: 11);
        var again = ChordalBlockPlanner.Plan(given, phrases, ThreeSlots(), null, null, null, null, on, seed: 11,
            null, Array.Empty<ChordalBlockAtOpening>());
        Assert.Equal(before.Select(b => (b.FirstGivenIndex, string.Join(",", b.Shapes))),
            again.Select(b => (b.FirstGivenIndex, string.Join(",", b.Shapes))));
    }
}

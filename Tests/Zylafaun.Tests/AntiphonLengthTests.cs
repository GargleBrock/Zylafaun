using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling C215 (his order 2026-12-28, "make the Msrs box work for single antiphons first"): an
    /// antiphon of the number of measures asked for, and the message box where none is that short.
    /// </summary>
    public class AntiphonLengthTests
    {
        private const ulong Bar = 96;

        private static ChantSuiteNode Suite(int mode, int antiphons = 1)
        {
            var suite = new ChantSuiteNode { ArsisThesisDials = ArsisThesisControls.Starting, WordMaker = ChantWordMaker.Profile };
            for (int i = 0; i < antiphons; i++) suite.Children.Add(new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode });
            suite.FramingMode = mode;
            suite.PropagateMode(mode);
            return suite;
        }

        private static ChantGenerationRecipe Recipe(ChantSuiteNode suite, int seed = 1)
            => ChantGenerationRecipeService.Build(suite, seed, RhythmApproach.PseudoMetric, "System", "x", null, null, 4, 4);

        /// <summary>The notes of each measure: where in it, how long, which pitch.</summary>
        private static List<string> ByBar(MelodyAsset a)
            => a.Bars.Select(b => string.Join(" ", b.Events.OfType<ZyNote>().OrderBy(n => n.StartTime)
                .Select(n => $"{n.StartTime}/{n.MetricChronons}/{n.MidiNoteNum}"))).ToList();

        // ── Which measures are taken ─────────────────────────────────────────

        [Theory]
        [InlineData(MeasuresTaken.FromTheFirst, 5, 0)]
        [InlineData(MeasuresTaken.FromTheLast, 0, 5)]
        [InlineData(MeasuresTaken.FromBothEnds, 3, 2)]   // an odd number: the front has the extra one
        public void The_measures_come_from_the_end_asked_for(MeasuresTaken taken, int front, int back)
        {
            var selection = MeasureSelection.Of(new WantedMeasures(5, taken), 9, Bar)!;
            Assert.Equal((front, back), selection.Parts);
            var kept = Enumerable.Range(0, 9).Where(m => selection.PlaceOf((ulong)m * Bar) is not null).ToList();
            Assert.Equal(Enumerable.Range(0, front).Concat(Enumerable.Range(9 - back, back)), kept);
            // They stand one after another, with no measure between them empty.
            Assert.Equal(Enumerable.Range(0, 5).Select(m => (ulong)m * Bar), kept.Select(m => selection.PlaceOf((ulong)m * Bar)!.Value));
        }

        [Fact]
        public void Nothing_is_cut_where_nothing_need_be()
        {
            Assert.Null(MeasureSelection.Of((WantedMeasures?)null, 9, Bar));
            Assert.Null(MeasureSelection.Of(new WantedMeasures(5), 9, Bar));
            Assert.Null(MeasureSelection.Of(new WantedMeasures(9, MeasuresTaken.FromTheFirst), 9, Bar));
            Assert.Null(MeasureSelection.Of(new WantedMeasures(12, MeasuresTaken.FromTheLast), 9, Bar));
            // Two antiphons: the saved length belongs to a suite of one.
            var two = Suite(1, antiphons: 2);
            two.WantedMeasures = new WantedMeasures(2, MeasuresTaken.FromTheFirst);
            Assert.Null(MeasureSelection.Of(two, 9, Bar));
        }

        [Fact]
        public void Only_a_note_held_across_a_cut_is_shortened_and_only_to_the_bar_line()
        {
            var selection = MeasureSelection.Of(new WantedMeasures(2, MeasuresTaken.FromBothEnds), 4, Bar)!;
            var note = new ZyNote();
            // The first ends inside measure 1, the second is held over into measure 2, the third
            // stands in the middle, the fourth comes in from measure 3, the last is measure 4's own.
            var taken = selection.Notes([(0, 48, note), (48, 96, note), (150, 90, note), (240, 72, note), (312, 72, note)]);
            Assert.Equal([(0UL, 48UL), (48, 48), (96, 24), (120, 72)], taken.Select(n => (n.AbsStart, n.Duration)));
            Assert.Equal(96UL, selection.PlaceOfEnd(96));   // an end on the bar line belongs to the measure before it
            Assert.Null(selection.PlaceOfEnd(200));
            Assert.Equal(192UL, selection.PlaceOfEnd(384));
        }

        // ── The search ───────────────────────────────────────────────────────

        [Theory]
        [InlineData(1, 12)]
        [InlineData(4, 20)]
        [InlineData(8, 7)]
        public void An_antiphon_of_the_wanted_length_is_found_and_its_seed_gives_it_again(int mode, int wanted)
        {
            var recipe = Recipe(Suite(mode));
            var found = AntiphonLength.Find(recipe, wanted, 4711);
            Assert.NotNull(found.Seed);
            Assert.Equal(found.Seed, AntiphonLength.Find(recipe, wanted, 4711).Seed);

            var one = AntiphonLength.Make(recipe, found.Seed!.Value)!;
            Assert.Equal(wanted, one.Bars.Length);
            Assert.Equal(ByBar(one), ByBar(AntiphonLength.Make(recipe, found.Seed.Value)!));
            // The last measure holds a note: the piece does not end in an empty one.
            Assert.NotEmpty(one.Bars[^1].Events.OfType<ZyNote>());
        }

        [Fact]
        public void Where_none_is_that_short_the_longer_lengths_found_can_be_had()
        {
            var recipe = Recipe(Suite(1));
            var found = AntiphonLength.Find(recipe, 1, 4711);
            Assert.Null(found.Seed);
            Assert.True(found.Shortest > 1);
            Assert.Equal(found.Longer.OrderBy(l => l), found.Longer);
            foreach (int length in found.Longer.Take(3))
                Assert.Equal(length, AntiphonLength.Make(recipe, found.SeedOfLength[length])!.Bars.Length);
        }

        /// <summary>The search counts an antiphon's words without laying it out; the count must be
        /// the layout's own.</summary>
        [Theory]
        [InlineData(1, false)]
        [InlineData(5, false)]
        [InlineData(3, true)]   // "Vary mode between units" on: the unit draws its own mode
        public void The_words_counted_are_the_words_laid_out(int mode, bool varyMode)
        {
            for (int seed = 100; seed < 120; seed++)
            {
                var suite = Suite(mode);
                suite.VaryModeBetweenUnits = varyMode;
                AntiphonLength.DrawAgain(new StructuralTimelineViewModel(), suite, seed);
                Assert.Equal(suite.Children[0].Children.Sum(phrase => phrase.Children.Count), AntiphonLength.WordsOf(seed, mode));
            }
        }

        [Fact]
        public void A_length_is_given_to_one_unlocked_antiphon_in_a_rhythm_written_in_measures()
        {
            Assert.True(AntiphonLength.CanBeGiven(Suite(1), RhythmApproach.PseudoMetric));
            Assert.False(AntiphonLength.CanBeGiven(Suite(1), RhythmApproach.Solesmes));
            Assert.False(AntiphonLength.CanBeGiven(Suite(1, antiphons: 2), RhythmApproach.PseudoMetric));
            Assert.False(AntiphonLength.CanBeGiven(null, RhythmApproach.PseudoMetric));

            var locked = Suite(1);
            AntiphonLength.DrawAgain(new StructuralTimelineViewModel(), locked, 5);
            locked.Children[0].Children[0].Children[0].IsLocked = true;
            Assert.False(AntiphonLength.CanBeGiven(locked, RhythmApproach.PseudoMetric));
        }

        // ── The saved record ─────────────────────────────────────────────────

        [Theory]
        [InlineData(MeasuresTaken.FromTheFirst)]
        [InlineData(MeasuresTaken.FromTheLast)]
        [InlineData(MeasuresTaken.FromBothEnds)]
        public void The_saved_record_gives_the_same_measures_and_their_phrases_can_be_read(MeasuresTaken taken)
        {
            var recipe = Recipe(Suite(1));
            var found = AntiphonLength.Find(recipe, 9, 4711);
            int seed = found.Seed!.Value;
            var whole = ByBar(AntiphonLength.Make(recipe, seed)!);

            var suite = Suite(1);
            suite.WantedMeasures = new WantedMeasures(4, taken);
            AntiphonLength.DrawAgain(new StructuralTimelineViewModel(), suite, seed);
            var saved = System.Text.Json.JsonSerializer.Deserialize<ChantGenerationRecipe>(
                System.Text.Json.JsonSerializer.Serialize(Recipe(suite, seed)))!;
            Assert.Equal(new WantedMeasures(4, taken), saved.WantedMeasures);

            var piece = HeadlessChantAssetPipeline.Generate(saved, seed, "x")!;
            var parts = MeasureSelection.Of(saved.WantedMeasures, 9, Bar)!.Parts;
            var expected = whole.Take(parts.FromTheFirst).Concat(whole.TakeLast(parts.FromTheLast)).ToList();
            var got = ByBar(piece);
            Assert.Equal(4, got.Count);
            // Every pitch and place is the whole antiphon's; a note tied over a cut has lost its tie only.
            Assert.Equal(expected, got);

            // The counterpoint side reads a melody's phrases from the same record.
            Assert.NotEmpty(PhraseSpanExtractor.Extract(piece));
        }

        // ── The Form drawer ──────────────────────────────────────────────────

        /// <summary>A form with one antiphon laid out, and what the studio window does when that
        /// has happened: it has the form give the antiphon its length.</summary>
        private static void WithForm(Action<ChantFormControl, ChantSuiteNode, Func<int?>, TextBox> body, int mode = 1)
            => OnStaThread(() =>
            {
                var form = new ChantFormControl { SelectedRhythmApproach = RhythmApproach.PseudoMetric };
                var suite = form.StructuralTimeline.TimelineViewModel!.ChantSuiteRoot;
                suite.Children.Add(new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode });
                suite.FramingMode = mode;
                suite.PropagateMode(mode);
                form.StructuralTimeline.TimelineViewModel!.Seed = 4711;
                body(form, suite, () => form.GiveAntiphonItsLength(() => Recipe(suite, form.StructuralTimeline.TimelineViewModel!.Seed)),
                    (TextBox)form.FindName("LengthValueTextBox"));
            });

        private static MelodyAsset Piece(ChantFormControl form, ChantSuiteNode suite)
        {
            int seed = form.StructuralTimeline.TimelineViewModel!.Seed;
            return HeadlessChantAssetPipeline.Generate(Recipe(suite, seed), seed, "x")!;
        }

        [Fact]
        public void The_Msrs_box_gives_the_antiphon_its_length()
            => WithForm((form, suite, give, box) =>
            {
                form.AskForLength = _ => throw new InvalidOperationException("Nothing is to be asked.");
                Assert.Null(give());               // an empty box changes nothing
                Assert.Empty(suite.Children[0].Children);

                box.Text = "12";
                int seed = Assert.IsType<int>(give());
                Assert.Equal(seed, form.StructuralTimeline.TimelineViewModel!.Seed);
                Assert.Equal(new WantedMeasures(12), suite.WantedMeasures);
                Assert.Equal(12, Piece(form, suite).Bars.Length);
            });

        [Fact]
        public void Each_choice_of_the_message_box_does_what_it_says()
            => WithForm((form, suite, give, box) =>
            {
                AntiphonLengthsFound? asked = null;
                foreach (var taken in new[] { MeasuresTaken.All, MeasuresTaken.FromTheFirst, MeasuresTaken.FromTheLast })
                {
                    form.StructuralTimeline.TimelineViewModel!.Seed = 4711;
                    box.Text = "1";
                    form.AskForLength = found => { asked = found; return (found.Longer[0], taken); };
                    Assert.NotNull(give());
                    Assert.Equal(1, asked!.Wanted);
                    int length = taken == MeasuresTaken.All ? asked.Longer[0] : 1;
                    Assert.Equal(length, Piece(form, suite).Bars.Length);
                    Assert.Equal(length.ToString(), box.Text);
                }

                // Cancel: the antiphon stays as it was laid out, and is whole.
                var vm = form.StructuralTimeline.TimelineViewModel!;
                AntiphonLength.DrawAgain(vm, suite, 77);
                var words = suite.Children[0].Children.SelectMany(p => p.Children).ToList();
                box.Text = "1";
                form.AskForLength = _ => null;
                Assert.Null(give());
                Assert.Equal(77, vm.Seed);
                Assert.Null(suite.WantedMeasures);
                Assert.Equal(words, suite.Children[0].Children.SelectMany(p => p.Children));
            });

        [Fact]
        public void The_message_box_offers_both_ends_only_where_there_are_two_measures_to_fill()
        {
            Assert.Equal([MeasuresTaken.FromTheFirst, MeasuresTaken.FromTheLast],
                ChantFormControl.LengthChoices(1, 3).Select(c => c.Taken));
            Assert.Equal([MeasuresTaken.FromTheFirst, MeasuresTaken.FromTheLast, MeasuresTaken.FromBothEnds],
                ChantFormControl.LengthChoices(3, 5).Select(c => c.Taken));
        }

        /// <summary>Until 2026-12-28 the button cleared the units and, with automatic completion off,
        /// put nothing back.</summary>
        [Fact]
        public void Generate_All_keeps_the_units_and_asks_before_it_draws_over_a_layout()
            => WithForm((form, suite, _, _) =>
            {
                var vm = form.StructuralTimeline.TimelineViewModel!;
                var button = (Button)form.FindName("GenerateAllButton");
                var unit = suite.Children[0];
                AntiphonLength.DrawAgain(vm, suite, 77);
                var words = unit.Children.SelectMany(p => p.Children).ToList();

                int asked = 0;
                form.AskToDrawAgain = () => { asked++; return false; };
                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.Equal(1, asked);
                Assert.Equal(words, unit.Children.SelectMany(p => p.Children));

                form.AskToDrawAgain = () => { asked++; return true; };
                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.Equal(2, asked);
                Assert.Same(unit, Assert.Single(suite.Children));
                Assert.NotEmpty(unit.Children);
                Assert.DoesNotContain(unit.Children.SelectMany(p => p.Children), words.Contains);
            });

        /// <summary>The rows of the box, each on one line and none cut off. With LENGTH_BOX_PICTURE
        /// set, a picture of it is written there.</summary>
        [Fact]
        public void The_message_box_shows_its_choices_whole()
            => OnStaThread(() =>
            {
                var box = MessageBoxLite.BuildChoicesWithList("No antiphon of 3 measures was found. The shortest has 5.", "Msrs",
                    "Make an antiphon of", ["5", "6", "7", "8", "9", "10", "11", "12", "13", "14", "15", "16"], "measures",
                    ChantFormControl.LengthChoices(23, 24).Select(c => c.Text).ToList(), out var list);
                try
                {
                    new WindowInteropHelper(box).EnsureHandle();
                    box.ApplyTemplate();
                    var frame = (FrameworkElement)VisualTreeHelper.GetChild(box, 0);
                    // A quarter of his screens' width (D427), narrower than most.
                    const double width = 427;
                    void LayOut()
                    {
                        frame.Measure(new Size(width, double.PositiveInfinity));
                        frame.Arrange(new Rect(0, 0, width, frame.DesiredSize.Height));
                        frame.UpdateLayout();
                    }
                    LayOut();
                    Assert.Equal("5", list.SelectedItem);
                    foreach (var row in box.ChoiceButtonsPanel.Children.OfType<FrameworkElement>())
                    {
                        row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                        Assert.True(row.DesiredSize.Width <= box.ChoiceButtonsPanel.ActualWidth,
                            $"a row of {row.DesiredSize.Width:0} in a box {box.ChoiceButtonsPanel.ActualWidth:0} wide");
                    }
                    if (Environment.GetEnvironmentVariable("LENGTH_BOX_PICTURE") is { Length: > 0 } path)
                    {
                        LayOut();
                        var picture = new RenderTargetBitmap((int)(width * 2), (int)(frame.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
                        picture.Render(frame);
                        var png = new PngBitmapEncoder();
                        png.Frames.Add(BitmapFrame.Create(picture));
                        using var file = File.Create(path);
                        png.Save(file);
                    }
                }
                finally { box.Close(); }
            });

        private static void OnStaThread(Action body)
        {
            Exception? error = null;
            var thread = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}

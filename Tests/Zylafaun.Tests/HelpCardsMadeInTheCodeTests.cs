using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.FileDialogs;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Palettes;
using Zylafaun.Services.Styles;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Resources.Rhythms;
using Zylafaun.Models.Sketch;
using Zylafaun.Views;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Controls.ContrapuntalStyleSelector;
using Zylafaun.Views.Controls.Palettes;
using Zylafaun.Views.Controls.UniversalTimeline;
using Zylafaun.Views.Dialogs;
using Zylafaun.Views.Help;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The windows whose help cards the code gives to their controls (D595 second amendment,
    /// 2026-12-27, his order "repair all the remaining help cards in one pass"): every such
    /// card has its words, they stand in a help page, and the card can be edited.
    /// </summary>
    public class HelpCardsMadeInTheCodeTests
    {
        private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

        /// <summary>Every card of every window and control whose cards the code makes, by window.</summary>
        internal static List<(string Window, FrameworkElement Of)> EveryCard()
        {
            var cards = new List<(string, FrameworkElement)>();
            void Add(string window, params DependencyObject[] roots)
            {
                foreach (var root in roots)
                    foreach (var element in Within(root).Prepend(root).OfType<FrameworkElement>().Distinct())
                        if (!string.IsNullOrWhiteSpace(HelpCard.GetText(element))) cards.Add((window, element));
            }

            // The "?" at the top of the window belongs to its template, not to its content.
            void AddWithQuestionMark(string window, DialogLiteWindow dialog)
            {
                Add(window, dialog);
                dialog.ApplyTemplate();
                cards.Add((window + ", the ?", (FrameworkElement)dialog.Template.FindName("HelpButton", dialog)));
            }

            var title = new TextBox();
            Call(typeof(CompositionDialog), null, "SetFrozenTip", title, "Title");
            Add("Composition Initialization, fixed lanes", title);

            Add("Experimental settings", new ExperimentalSettingsEditorControl());
            Add("Figure window", new FigureWindow());
            Add("Profile settings", new ProfileSettingsEditorControl());
            Add("Order list", new PriorityOrderList());
            Add("Add bars, a section", new AddBarsDialog(5, "Exposition"));
            Add("Add bars, the whole piece", new AddBarsDialog(5));
            Add("Harmonic Flow Analysis", new HarmonicCogencyWindow(new Composition(surfaceChannelCount: 2, initialMeasureCount: 1)));
            AddWithQuestionMark("New Span", new NewSpanDialog());
            Add("Span box", new SpanEditBox("Fred", 2, 3, isPlayReversed: true));
            AddWithQuestionMark("Sequence name", new SpanSequenceNameDialog("Old name"));
            foreach (var mode in Enum.GetValues<PseudoMetricMode>()) Add($"Rhythm Tuning, {mode}", new RhythmTuningDialog(mode));
            foreach (var kind in Enum.GetValues<HouseFileDialogKind>())
            {
                var files = new HouseFileDialog(kind) { Filter = "All Files|*.*", InitialDirectory = Path.GetTempPath(), FolderMemory = new RecentFoldersStore(Path.Combine(Path.GetTempPath(), "no-such-folder")) };
                files.Prepare();
                Add($"File window, {kind}", files);
            }

            var textures = new ContrapuntalTexturePanel();
            Add("Textures", textures);
            Call(typeof(ContrapuntalTexturePanel), textures, "AddFuxSpeciesRow", true, 1, null);
            Add("Textures, a voice's species", (DependencyObject)textures.FindName("DetailFuxSpeciesRows"));
            textures.LoadTextureSection(new[] { new TextureUnitEntry("organum-a", 1.0) });
            var timeline = (UniversalTimelineControl)textures.FindName("TextureTimeline");
            Add("Texture on the timeline", (DependencyObject)Call(typeof(UniversalTimelineControl), timeline, "MakeChip", timeline.Units[0])!);
            textures.RollUpPalette();
            cards.Add(("Textures, rolled up", (FrameworkElement)textures.FindName("FrameBorder")));

            var context = new PaletteVisualContext { ButtonHeight = 36 };
            Add("Palette buttons",
                PaletteButtonVisualRegistry.CreateVisual(AssetAttributes.Make(SystemTraditionalRhythms.All.First(r => r.ResourceNameId == "Habanera")), context)!,
                PaletteButtonVisualRegistry.CreateVisual(AssetAttributes.Make(SystemRhythmCells.ByName("Gallop")!), context)!,
                PaletteButtonVisualRegistry.CreateVisual(new Models.Sketch.ZyAttribute { Name = "An attribute" }, context)!,
                PaletteButtonVisualRegistry.CreateVisual(new Models.Sketch.ZyAttribute
                {
                    Name = "With a value", PrimarySymbol = ZySymbol.Tempo, ValueType = "int64", Value = "3",
                }, context)!);

            var lane = new VelocityAftertouchLane();
            object unit = Call(typeof(VelocityAftertouchLane), lane, "BuildVolumeUnit", new ChannelViewInfo { ChannelIndex = 1 })!;
            Add("Velocity lane, level", (DependencyObject)unit.GetType().GetField("Container", Hidden)!.GetValue(unit)!);

            Add("MIDI voices", new ImportedVoicesDialog(new[]
            {
                new ImportedVoice(1, "Flauto 1", 1, "Flauto 1", null, "Flute", 120, 62, 86, true, Program: 73),
                new ImportedVoice(2, "French Horn", 2, "2", null, "French Horn", 80, 55, 79, false, new VoiceInstrument("Corno", 4, 0), 60, NamedFromSound: true),
                new ImportedVoice(3, "Voice 3", 10, null, null, null, 40, 36, 42, false),
            }, "Symphony.mid"));
            var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
            var none = Array.Empty<ImportedKey>();
            Add("MIDI keys", new ImportedKeyChoiceDialog(c, new[]
            {
                new ImportedKeyChoice(1, "Corno 1", none, none, 100, 80, 90, true),
                new ImportedKeyChoice(2, "Corno 2", none, none, 100, 95, 90, false),
            }));

            var studio = new RhythmStudioWindow();
            foreach (object op in (IEnumerable)typeof(RhythmStudioWindow).GetField("PipelineOps", Hidden)!.GetValue(null)!)
                Call(typeof(RhythmStudioWindow), studio, "AddStepRow", op);
            var line = (IList)typeof(RhythmStudioWindow).GetField("_cellularLine", Hidden)!.GetValue(studio)!;
            object placed = Activator.CreateInstance(line.GetType().GetGenericArguments()[0], nonPublic: true)!;
            placed.GetType().GetProperty("Cell")!.SetValue(placed, SystemRhythmCells.ByName("Gallop"));
            placed.GetType().GetProperty("UnitDenominator")!.SetValue(placed, 8);
            line.Add(placed);
            Add("Rhythm Studio", studio, (DependencyObject)Call(typeof(RhythmStudioWindow), studio, "BuildPlacedPlate", 0, null)!);

            var rows = new MotivicToneRowView();
            Add("Motivic tone row", rows);
            foreach (bool backward in new[] { false, true })
                foreach (bool inverted in new[] { false, true })
                    Add($"Dropped row {backward} {inverted}", (DependencyObject)Call(typeof(MotivicToneRowView), rows, "CreateRowButton",
                        Enumerable.Range(60, 12).ToList(), backward, inverted)!);
            var motif = new DroppedSpanCopy(new RowMarker(RowMarkerKind.Span, 0, 2, "a"), ImmutableArray.Create(60, 61, 62), false, true, false);
            Add("Motif, gray", (DependencyObject)Call(typeof(MotivicToneRowView), rows, "CreateSpanButton", motif, Brushes.Red)!);
            var spans = (IList)typeof(MotivicToneRowView).GetField("_spanSequences", Hidden)!.GetValue(rows)!;
            Type record = spans.GetType().GetGenericArguments()[0];
            foreach (bool full in new[] { false, true })
            {
                object span = Activator.CreateInstance(record, full ? "Fred" : "")!;
                void Set(string name, object? value) => record.GetProperty(name)!.SetValue(span, value);
                Set("Letter", full ? "B" : "");
                Set("IsClosed", full);
                Set("IsPlayReversed", full);
                Set("Transposition", full ? 3 : 0);
                Set("Composition", full ? _12ToneCompositionSet.All[0] : null);
                spans.Add(span);
                if (full) ((List<Button>)record.GetProperty("Buttons")!.GetValue(span)!).Add((Button)Call(typeof(MotivicToneRowView), rows, "CreateRowButton", new List<int> { 60 }, false, false)!);
                Add($"Span, {(full ? "complete" : "unfinished")}", (DependencyObject)Call(typeof(MotivicToneRowView), rows, "CreateSpanHead", span)!);
            }
            return cards;
        }

        private static object? Call(Type type, object? on, string method, params object?[] with) =>
            type.GetMethods(Hidden).Single(m => m.Name == method && m.GetParameters().Length == with.Length).Invoke(on, with);

        private static IEnumerable<DependencyObject> Within(DependencyObject parent)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
            {
                yield return child;
                foreach (var further in Within(child)) yield return further;
            }
        }

        /// <summary>The cards a click in a running window opens, which <see cref="EveryCard"/>
        /// does not reach: their words must stand in a page.</summary>
        private static readonly string[] OpenedByAClick = { "LaneRangeScale", "LaneLevel", "VelocityRangeScale", "Contrafactum" };

        [Fact]
        public void EveryCardHasItsWords_FromAPage_AndCanBeEdited()
        {
            string pages = Path.Combine(AppContext.BaseDirectory, "Help", "Content");
            var written = Directory.EnumerateFiles(pages, "*-cards.md")
                .Where(p => Path.GetFileName(p) != EventPropertiesDialog.CardPage)   // EventAnnotationsCardTests has that one
                .SelectMany(p => StyleValueMeanings.Load(p).Entries.Select(e => (Page: Path.GetFileName(p), Key: e.Key, Words: e.Value.Text)))
                .ToList();
            Assert.True(written.Count > 120, $"{written.Count} entries found");

            var problems = new List<string>();
            var shown = new HashSet<string>(StringComparer.Ordinal);
            TestApplication.RunOnApplicationThread(() =>
            {
                foreach (var (window, of) in EveryCard())
                {
                    string card = $"{window}, “{HelpCard.GetTitle(of)}”";
                    if (!HelpCard.IsEditable(of)) problems.Add($"{card} cannot be edited");
                    if (NameLeftInBraces.IsMatch(HelpCard.GetText(of))) problems.Add($"{card} shows a name in braces: {HelpCard.GetText(of)}");
                    if (HelpCard.GetParts(of) is not { } makeParts) continue;   // written in XAML
                    foreach (var part in makeParts())
                    {
                        if (part.Words.Trim().Length == 0) problems.Add($"{card} has a part the page has no words for");
                        shown.Add(part.Words);
                    }
                }
            });

            string code = string.Join("\n", new[] { "Views", "ViewModels" }
                .SelectMany(f => Directory.EnumerateFiles(Path.Combine(ProjectFolder(), f), "*.cs", SearchOption.AllDirectories)).Select(File.ReadAllText));
            // A page entry nothing uses: no card here shows its words, and the code of the windows names it nowhere.
            problems.AddRange(written.Where(e => !shown.Contains(e.Words) && !code.Contains($"\"{e.Key}\"", StringComparison.Ordinal))
                .Select(e => $"{e.Page}: no card shows the words under {e.Key}"));
            problems.AddRange(OpenedByAClick.Where(key => written.All(e => e.Key != key)).Select(key => $"No page has words under {key}"));
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        /// <summary>The way of an edit on a card that shows a value of its window: the editor
        /// holds the value's name in braces, Save puts the words into the page, and the card
        /// shows them with the value in its place. The card and its editor are drawn to
        /// pictures: HELP_CARD_PICTURES, a folder.</summary>
        [Fact]
        public void AnEditOfACardWithAValueInIt_KeepsTheValuesName_AndTheCardShowsTheValue()
        {
            string folder = Path.Combine(Path.GetTempPath(), $"help-cards-{Guid.NewGuid():N}");
            string content = Path.Combine(folder, "Help", "Content"), beside = Path.Combine(folder, "beside");
            Directory.CreateDirectory(content);
            Directory.CreateDirectory(beside);
            foreach (string to in new[] { content, beside })
                File.Copy(Path.Combine(AppContext.BaseDirectory, "Help", "Content", "add-bars-cards.md"), Path.Combine(to, "add-bars-cards.md"));
            string pictures = Environment.GetEnvironmentVariable("HELP_CARD_PICTURES") ?? "";
            try
            {
                TestApplication.RunOnApplicationThread(() =>
                {
                    string? rootBefore = HelpCardSource.SourceRootOverride;
                    HelpCardSource.SourceRootOverride = folder;
                    HelpPageCardWords.PagesFolderInTests = beside;
                    try
                    {
                        var of = (TextBox)new AddBarsDialog(5, "Exposition").FindName("BeginningBox");
                        Assert.StartsWith("How many new, empty bars go in before the first bar of Exposition, the section", HelpCard.GetText(of));
                        var card = new HelpCardWindow(HelpCard.GetTitle(of), HelpCard.GetText(of), "", "")
                        {
                            MakeParts = HelpCard.GetParts(of), CanEdit = true, Left = -4000, Top = -4000, ShowActivated = false,
                            WindowStartupLocation = WindowStartupLocation.Manual,
                        };
                        card.Show();
                        try
                        {
                            card.UpdateLayout();
                            Draw(card, pictures, "card-with-a-value.png");
                            card.OpenEditor();
                            card.UpdateLayout();
                            Draw(card, pictures, "editor-with-a-value.png");
                            var box = card.PartsEditPanel.Children.OfType<TextBox>().Single();
                            Assert.Contains("the first bar of {section}, the section", box.Text);
                            Assert.Contains("{section}", (string)box.ToolTip);
                            box.Text = "New bars before {section} begins.";
                            card.SaveEditButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                            Assert.False(card.IsEditing);
                        }
                        finally
                        {
                            card.CloseOnce();
                        }
                        foreach (string page in new[] { content, beside })
                            Assert.Equal("New bars before {section} begins.", StyleValueMeanings.Load(Path.Combine(page, "add-bars-cards.md")).Entries["BeginningOfTheSection"].Text);
                        Assert.Equal("New bars before Exposition begins.", HelpCardPart.Text(HelpCard.GetParts(of)!()));
                    }
                    finally
                    {
                        HelpPageCardWords.PagesFolderInTests = null;
                        HelpCardSource.SourceRootOverride = rootBefore;
                    }
                });
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        private static void Draw(Window window, string folder, string name)
        {
            if (folder.Length == 0) return;
            Directory.CreateDirectory(folder);
            var content = (FrameworkElement)window.Content;
            var picture = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(content.ActualWidth * 1.5 + 40), (int)(content.ActualHeight * 1.5 + 40),
                144, 144, PixelFormats.Pbgra32);
            picture.Render(content);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(picture));
            using var file = File.Create(Path.Combine(folder, name));
            png.Save(file);
        }

        private static readonly Regex NameLeftInBraces = new(@"\{[^{}\n]+\}", RegexOptions.CultureInvariant);

        /// <summary>The project's folder, two above this file's own.</summary>
        private static string ProjectFolder([CallerFilePath] string thisFile = "") =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", ".."));

        /// <summary>Writes every card to a text file: HELP_CARDS_OUT.</summary>

        [Fact]
        public void Writes_every_card_to_a_file()
        {
            string? path = Environment.GetEnvironmentVariable("HELP_CARDS_OUT");
            if (string.IsNullOrWhiteSpace(path)) return;
            TestApplication.RunOnApplicationThread(() =>
            {
                var text = new StringBuilder();
                foreach (var (window, of) in EveryCard())
                    text.Append("=== ").Append(window).Append(" | ").Append(HelpCard.GetTitle(of)).Append(" | ").Append(of.Name).Append(" | ")
                        .Append(HelpCard.GetSuppressionKey(of)).Append('\n').Append(HelpCard.GetText(of)).Append("\n\n");
                File.WriteAllText(path, text.ToString());
            });
        }
    }
}

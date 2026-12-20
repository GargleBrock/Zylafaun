using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Services.Styles;
using Zylafaun.Views.Dialogs;
using Zylafaun.Views.Help;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Every help card is to be editable (his order 2026-12-19: "The style library's
    /// HelpCards aren't editable, and they need to be. That's something that needs to be
    /// checked every time a dialog is opened until we're sure everything is corrected on
    /// that front"). A card authored in XAML is editable; a card whose words stand in the
    /// code is not: it has no pencil button, or has one and the edit is lost when the
    /// program closes. <see cref="NotYetEditable"/> names the files that still hold such
    /// cards. A session that works on one of them gives its cards parts written in a help
    /// page (<see cref="HelpCard.SetParts"/>; the Style Library window is the worked
    /// example) and strikes its line here in the same commit.
    /// </summary>
    public class HelpCardsAreEditableTests
    {
        /// <summary>The files whose cards cannot all be edited yet, as of 2026-12-19.</summary>
        private static readonly string[] NotYetEditable =
        {
            "ViewModels/PianoRollViewModel.cs",
            "Views/CompositionDialog.xaml.cs",
            "Views/Controls/ContrapuntalStyleSelector/ContrapuntalTexturePanel.xaml.cs",
            "Views/Controls/ExperimentalSettingsEditorControl.cs",
            "Views/Controls/Palettes/PaletteButtonVisuals.cs",
            "Views/Controls/PriorityOrderList.cs",
            "Views/Controls/ProfileSettingsEditorControl.cs",
            "Views/Controls/SliderPurposeGlyph.cs",
            "Views/Controls/StructuralTimeline/StructuralTimelineControl.xaml.cs",
            "Views/Controls/UniversalTimeline/UniversalTimelineControl.xaml.cs",
            "Views/DeepStructureControl.xaml.cs",
            "Views/Dialogs/AddBarsDialog.xaml.cs",
            "Views/Dialogs/ApplyCounterpointAgentDialog.xaml.cs",
            "Views/Dialogs/HarmonicCogencyWindow.xaml",
            "Views/Dialogs/HarmonicCogencyWindow.xaml.cs",
            "Views/Dialogs/HouseFileDialog.xaml.cs",
            "Views/Dialogs/ImportedKeyChoiceDialog.xaml.cs",
            "Views/Dialogs/ImportedVoicesDialog.xaml.cs",
            "Views/Dialogs/NewSpanDialog.cs",
            "Views/Dialogs/RhythmTuningDialog.xaml.cs",
            "Views/Dialogs/SpanEditBox.cs",
            "Views/Dialogs/SpanSequenceNameDialog.cs",
            "Views/EventPropertiesDialog.xaml",
            "Views/EventPropertiesDialog.xaml.cs",
            "Views/MainWindow.xaml",                 // two cards set by a style's setter, which the pencil's Save does not find
            "Views/MotivicToneRowView.xaml.cs",
            "Views/RhythmStudioWindow.xaml.cs",
            "Views/SketchView.xaml.cs",
        };

        private static readonly Regex WordsInTheCode = new(
            @"HelpCard\.SetText\(|HelpCard\.SetIsGenerated\(|HelpCard\.IsGenerated=""True""|Property=""\w+:HelpCard\.Text""",
            RegexOptions.CultureInvariant);

        /// <summary>The project's folder, two above this file's own.</summary>
        private static string ProjectFolder([CallerFilePath] string thisFile = "") =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", ".."));

        private static SortedSet<string> FilesWithCardsThatCannotBeEdited()
        {
            string root = ProjectFolder();
            var result = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string folder in new[] { "Views", "ViewModels" })
                foreach (string path in Directory.EnumerateFiles(Path.Combine(root, folder), "*.*", SearchOption.AllDirectories))
                {
                    if (!path.EndsWith(".cs", StringComparison.Ordinal) && !path.EndsWith(".xaml", StringComparison.Ordinal)) continue;
                    string name = Path.GetRelativePath(root, path).Replace('\\', '/');
                    if (name.StartsWith("Views/Help/", StringComparison.Ordinal)) continue;   // the cards' own code
                    if (File.ReadLines(path).Any(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal) && WordsInTheCode.IsMatch(l)))
                        result.Add(name);
                }
            return result;
        }

        [Fact]
        public void NoOtherFileHoldsACardThatCannotBeEdited()
        {
            var others = FilesWithCardsThatCannotBeEdited().Except(NotYetEditable).ToList();
            Assert.True(others.Count == 0,
                "Every help card is to be editable. These files put a card's words in the code, where an edit cannot be kept. "
                + "Write the words in XAML, or in a help page and give the control HelpCard.SetParts:\n" + string.Join("\n", others));
        }

        [Fact]
        public void EveryFileOnTheList_StillHoldsSuchACard()
        {
            var done = NotYetEditable.Except(FilesWithCardsThatCannotBeEdited()).ToList();
            Assert.True(done.Count == 0, "These files hold no such card any more. Strike them from the list:\n" + string.Join("\n", done));
        }

        /// <summary>The whole way of an edit on a card of the Style Library: the pencil's
        /// editor holds the words written for the value, not those the program makes; Save
        /// puts them into the help page; and every card that reads them says them.</summary>
        [Fact]
        public void EveryCardOfTheStyleLibrary_CanBeEdited_AndAnEditReachesThePageAndTheOtherCards()
        {
            string folder = Path.Combine(Path.GetTempPath(), $"help-cards-{Guid.NewGuid():N}");
            string page = Path.Combine(folder, "Help", "Content", StyleValueMeanings.FileName);
            string beside = Path.Combine(folder, "beside-the-program.md");
            Directory.CreateDirectory(Path.GetDirectoryName(page)!);
            File.Copy(StyleValueMeanings.DefaultFilePath, page);
            File.Copy(StyleValueMeanings.DefaultFilePath, beside);
            try
            {
                TestApplication.RunOnApplicationThread(() =>
                {
                    string? rootBefore = HelpCardSource.SourceRootOverride;
                    HelpCardSource.SourceRootOverride = folder;
                    StyleValueMeanings.FilePath = beside;
                    var library = new StyleLibrary();
                    var window = new StyleLibraryWindow(library)
                    {
                        Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false,
                        WindowStartupLocation = WindowStartupLocation.Manual,
                    };
                    try
                    {
                        window.Show();
                        window.ShowStyle(StyleLibrary.Palestrina);
                        Pump();
                        foreach (string group in library.ValuesOf(StyleLibrary.Palestrina)
                                     .Where(v => v.Path.Contains(StyleValueTree.Separator))
                                     .Select(v => v.Path.Substring(0, v.Path.IndexOf(StyleValueTree.Separator))).Distinct())
                            window.OpenGroup(group, keepOthersOpen: true);
                        Pump();

                        var cards = Within(window).Where(e => !string.IsNullOrWhiteSpace(HelpCard.GetText(e))).ToList();
                        // Every value's box has a card, and most values' names one too.
                        Assert.True(cards.Count > library.ValuesOf(StyleLibrary.Palestrina).Count, $"{cards.Count} cards found");
                        Assert.All(cards, c => Assert.True(HelpCard.IsEditable(c), HelpCard.GetTitle(c)));

                        const string path = "MelodicProfile/PeakRetouchPrice";
                        string meaning = StyleValueMeanings.Current.Of(path)!.Text;
                        var box = window.EditorOf(path)!;
                        var card = new HelpCardWindow(HelpCard.GetTitle(box), HelpCard.GetText(box), "", "")
                        {
                            MakeParts = HelpCard.GetParts(box), Left = -4000, Top = -4000, ShowActivated = false,
                            WindowStartupLocation = WindowStartupLocation.Manual,
                        };
                        card.Show();
                        try
                        {
                            card.OpenEditor();
                            Pump();
                            Assert.True(card.IsEditing);
                            Assert.False(card.BodyEditBox.IsVisible);
                            Assert.False(card.TitleEditBox.IsVisible);
                            var boxes = card.PartsEditPanel.Children.OfType<TextBox>().ToList();
                            Assert.Equal(2, boxes.Count);
                            Assert.Equal(meaning, boxes[0].Text);
                            Assert.DoesNotContain(boxes, b => b.Text.Contains("Value in force", StringComparison.Ordinal));
                            WritePicture(card);

                            // Words that cannot be kept: the editor stays open with them.
                            boxes[0].Text = "# a heading";
                            Click(card.SaveEditButton);
                            Assert.True(card.IsEditing);
                            Assert.True(card.EditStatusText.IsVisible);
                            Assert.Equal(meaning, StyleValueMeanings.Load(page).Of(path)!.Text);

                            const string words = "His own words.\n  An indented line.";
                            boxes[0].Text = words.Replace("\n", "\r\n");
                            Click(card.SaveEditButton);
                            Assert.False(card.IsEditing);
                            Assert.False(card.EditStatusText.IsVisible);
                        }
                        finally
                        {
                            card.CloseOnce();
                        }

                        Assert.Equal("His own words.\n  An indented line.", StyleValueMeanings.Load(page).Of(path)!.Text);
                        Assert.Equal(StyleValueMeanings.Load(page).Entries.Count, StyleValueMeanings.Load(StyleValueMeanings.DefaultFilePath).Entries.Count);
                        // The card of the value's name, and the box's own, say the new words.
                        var name = ((Grid)box.Parent).Children.OfType<TextBlock>().First();
                        Assert.Equal("His own words.\n  An indented line.", HelpCardPart.Text(HelpCard.GetParts(name)!()));
                        Assert.StartsWith("His own words.\n  An indented line.\n\n**Value in force:**", HelpCardPart.Text(HelpCard.GetParts(box)!()));
                    }
                    finally
                    {
                        window.Close();
                        StyleValueMeanings.FilePath = StyleValueMeanings.DefaultFilePath;
                        HelpCardSource.SourceRootOverride = rootBefore;
                    }
                });
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        /// <summary>Draws the open editor to a picture: HELP_CARD_EDITOR_PICTURE.</summary>
        private static void WritePicture(HelpCardWindow card)
        {
            string? path = Environment.GetEnvironmentVariable("HELP_CARD_EDITOR_PICTURE");
            if (string.IsNullOrWhiteSpace(path)) return;
            var content = (FrameworkElement)card.Content;
            var picture = new RenderTargetBitmap((int)(content.ActualWidth * 2 + 60), (int)(content.ActualHeight * 2 + 60), 192, 192, PixelFormats.Pbgra32);
            picture.Render(content);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(picture));
            using var file = File.Create(path);
            png.Save(file);
        }

        private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        private static IEnumerable<FrameworkElement> Within(DependencyObject parent)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
            {
                if (child is FrameworkElement element) yield return element;
                foreach (var further in Within(child)) yield return further;
            }
        }

        private static void Pump()
        {
            for (int i = 0; i < 4; i++)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            }
        }
    }
}

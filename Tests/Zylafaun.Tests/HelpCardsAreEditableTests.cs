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
using System.Xml.Linq;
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
    /// code is not, for an edit of it could be kept nowhere, so no card is written that way: the
    /// code gives a card parts whose words stand in a help page (<see cref="HelpCard.SetParts"/>,
    /// <see cref="HelpPageCardWords.GiveCard"/>). The last windows were converted on 2026-12-27
    /// (D595 second amendment); <see cref="HelpCardsMadeInTheCodeTests"/> looks at their cards.
    /// </summary>
    public class HelpCardsAreEditableTests
    {
        private static readonly Regex WordsInTheCode = new(
            @"HelpCard\.SetText\(|Property=""\w+:HelpCard\.Text""",
            RegexOptions.CultureInvariant);

        /// <summary>The project's folder, two above this file's own.</summary>
        private static string ProjectFolder([CallerFilePath] string thisFile = "") =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", ".."));

        private static List<string> FilesWithCardsThatCannotBeEdited()
        {
            string root = ProjectFolder();
            var result = new List<string>();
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
        public void NoFileHoldsACardThatCannotBeEdited()
        {
            var files = FilesWithCardsThatCannotBeEdited();
            Assert.True(files.Count == 0,
                "Every help card is to be editable. These files put a card's words in the code, where an edit cannot be kept. "
                + "Write the words in XAML, or in a help page and give the control HelpCard.SetParts:\n" + string.Join("\n", files));
        }

        /// <summary>
        /// Cards written in XAML whose very words stand on another control's card too: most are
        /// a row's name and its control. An edit goes onto every one of them, in the project and
        /// on the screen, and a window opened after the edit shows it before the next build.
        /// </summary>
        [Fact]
        public void AnEditOfACardThatStandsOnTwoControls_ReachesBoth()
        {
            string root = ProjectFolder();
            var cards = Directory.EnumerateFiles(Path.Combine(root, "Views"), "*.xaml", SearchOption.AllDirectories)
                .Where(path => File.ReadAllText(path).Contains("HelpCard.Text", StringComparison.Ordinal))
                .SelectMany(CardsIn).ToList();
            Assert.True(cards.Count > 400, $"{cards.Count} cards found");
            // Two cards with the same words under different titles would part at the first edit.
            Assert.All(cards.GroupBy(c => c.Text), g => Assert.Single(g.Select(c => c.Title).Distinct()));
            var shared = cards.GroupBy(c => c).Where(g => g.Count() > 1).ToList();
            Assert.NotEmpty(shared);

            string folder = Path.Combine(Path.GetTempPath(), $"help-cards-{Guid.NewGuid():N}");
            foreach (string file in shared.SelectMany(g => g).Select(c => c.File).Distinct())
            {
                string copy = Path.Combine(folder, Path.GetRelativePath(root, file));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy);
            }
            try
            {
                TestApplication.RunOnApplicationThread(() =>
                {
                    string? rootBefore = HelpCardSource.SourceRootOverride;
                    HelpCardSource.SourceRootOverride = folder;
                    try
                    {
                        int number = 0;
                        foreach (var twins in shared)
                        {
                            var (title, text) = (twins.Key.Title, twins.Key.Text);
                            string words = $"His own words, \"{++number}\" & <more>.\n\nA second paragraph.";
                            HelpCardSource.WriteBack(title, text, title, words);
                            var after = Directory.EnumerateFiles(folder, "*.xaml", SearchOption.AllDirectories).SelectMany(CardsIn).ToList();
                            Assert.Equal(twins.Count(), after.Count(c => c.Title == title && c.Text == words));
                            Assert.DoesNotContain(after, c => c.Text == text);

                            // The other control, and the same window opened again, carry the built words.
                            var twin = new Border();
                            HelpCard.SetTitle(twin, title);
                            HelpCard.SetText(twin, text);
                            HelpCard.PutEditedWordsOn(twin);
                            Assert.Equal(words, HelpCard.GetText(twin));
                        }

                        // A second edit, of the title too, and one that puts the first words back.
                        var (firstTitle, firstText) = (shared[0].Key.Title, shared[0].Key.Text);
                        string once = HelpCardSource.EditedSinceTheBuild(firstTitle, firstText)!.Value.Text;
                        HelpCardSource.WriteBack(firstTitle, once, "A new title", "Again.");
                        Assert.Equal(("A new title", "Again."), HelpCardSource.EditedSinceTheBuild(firstTitle, firstText));
                        HelpCardSource.WriteBack("A new title", "Again.", firstTitle, firstText);
                        Assert.Null(HelpCardSource.EditedSinceTheBuild(firstTitle, firstText));
                        Assert.Throws<InvalidOperationException>(() => HelpCardSource.WriteBack("No card's title", "No card's words.", "x", "y"));
                    }
                    finally
                    {
                        HelpCardSource.SourceRootOverride = rootBefore;
                    }
                });
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        private sealed record AuthoredCard(string Title, string Text)
        {
            /// <summary>Where it stands; two controls' cards are the same card when their words are.</summary>
            public string File { get; init; } = "";
            public bool Equals(AuthoredCard? other) => other != null && other.Title == Title && other.Text == Text;
            public override int GetHashCode() => HashCode.Combine(Title, Text);
        }

        private static IEnumerable<AuthoredCard> CardsIn(string path) =>
            XDocument.Load(path).Descendants()
                .Select(e => (Title: Attribute(e, "HelpCard.Title"), Text: Attribute(e, "HelpCard.Text")))
                .Where(c => c.Text != null)
                .Select(c => new AuthoredCard(c.Title ?? "", c.Text!) { File = path });

        private static string? Attribute(XElement element, string name) =>
            element.Attributes().FirstOrDefault(a => a.Name.LocalName == name)?.Value;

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

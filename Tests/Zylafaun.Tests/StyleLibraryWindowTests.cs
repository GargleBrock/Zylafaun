using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Styles;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;
using Zylafaun.Views.Help;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The Style Library window (ruling C155 and its amendments, 2026-11-24): the index
    /// at the left, the Parameters tab at the right. A typed value is held, not in force,
    /// until Apply is pressed; then it is the style's value.
    /// </summary>
    public class StyleLibraryWindowTests
    {
        private const string Late = StyleSettingsPresets.Palestrina;
        private const string Collection = StyleSettingsPresets.LateRenaissancePolyphony;

        [Fact]
        public void TheIndex_OffersEveryStyleWithValues_AndShowsTheHolderAndTheUndefinedStylesUnchoosable()
        {
            OnTheWindow(new StyleLibrary(), (window, library) =>
            {
                var items = window.IndexList.Items.OfType<ListBoxItem>().ToList();
                var choosable = items.Where(i => i.Tag is string).Select(i => (string)i.Tag).ToList();
                Assert.Equal(library.Index.Where(e => e.HasSettings).Select(e => e.Name), choosable);
                Assert.Contains(StyleLibrary.Palestrina, choosable);
                Assert.DoesNotContain(Collection, choosable);
                Assert.DoesNotContain(StyleLibrary.Byrd, choosable);

                string[] shown = items.Select(i => ((TextBlock)i.Content).Text).ToArray();
                Assert.Contains("Diatonic Modality · Polyphony", shown);
                Assert.Contains("Diatonic Modality · Monophony", shown);
                Assert.Contains(Collection, shown);
                Assert.Contains("Palestrina · Roman school", shown);
                Assert.Contains("Byrd · English school (no values yet)", shown);
                Assert.Contains("Lassus · Franco-Flemish school", shown);
                Assert.Contains(StyleLibrary.Lassus, choosable);
                Assert.Contains("Gesualdo · Neapolitan school", shown);
                Assert.Contains(StyleLibrary.Gesualdo, choosable);
                Assert.Contains("Roman school (reads Palestrina's values)", shown);

                // The window opens on the first style; the entry that holds the three shows Palestrina.
                Assert.Equal(library.Index.First(e => e.HasSettings).Name, (string)((ListBoxItem)window.IndexList.SelectedItem).Tag);
                window.ShowStyle(Collection);
                Pump();
                Assert.Equal(StyleLibrary.Palestrina, (string)((ListBoxItem)window.IndexList.SelectedItem).Tag);
                Assert.Equal("Palestrina · Roman school", window.StyleNameText.Text);
                // 1886 values with one figure each; 291 figures for five and for six voices (ruling C224).
                Assert.StartsWith("Diatonic Modality · Polyphony · 2177 values, all as shipped", window.StyleKeyText.Text);
            });
        }

        [Fact]
        public void ATypedValue_IsNotInForceUntilApplyIsPressed_AndThenIsTheStylesValue()
        {
            OnTheWindow(new StyleLibrary(), (window, library) =>
            {
                window.ShowStyle(StyleLibrary.Palestrina);
                Pump();
                Assert.False(window.ApplyButton.IsEnabled);
                Assert.False(window.RestoreDefaultsButton.IsEnabled);
                Assert.Null(window.EditorOf("MelodicProfile/PeakRetouchPrice"));

                window.OpenGroup("MelodicProfile");
                Pump();
                var box = Assert.IsType<TextBox>(window.EditorOf("MelodicProfile/PeakRetouchPrice"));
                Assert.Equal("30", box.Text);

                box.Text = "45";
                Assert.Equal("typed, not applied", window.NoteOf("MelodicProfile/PeakRetouchPrice"));
                Assert.True(window.ApplyButton.IsEnabled);
                Assert.Equal("Apply 1 value", (string)window.ApplyButton.Content);
                Assert.Equal(0, library.ChangedCount(StyleLibrary.Palestrina));

                // Typed back to the value in force, it is no longer a typed value.
                box.Text = "30";
                Assert.False(window.ApplyButton.IsEnabled);
                box.Text = "45";

                window.ApplyButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Pump();
                Assert.Equal(1, library.ChangedCount(StyleLibrary.Palestrina));
                Assert.Equal(45.0, library.Effective(StyleSettingsPresets.ShippedFor(Late)!).MelodicProfile!.PeakRetouchPrice);
                Assert.False(window.ApplyButton.IsEnabled);
                Assert.True(window.RestoreDefaultsButton.IsEnabled);
                // The group stays open, the box shows the value in force and its shipped value beside it.
                box = Assert.IsType<TextBox>(window.EditorOf("MelodicProfile/PeakRetouchPrice"));
                Assert.Equal("45", box.Text);
                Assert.Equal("shipped: 30", window.NoteOf("MelodicProfile/PeakRetouchPrice"));
                Assert.Contains("1 changed by you", window.StyleKeyText.Text);
                Assert.Contains(window.IndexList.Items.OfType<ListBoxItem>().Select(i => ((TextBlock)i.Content).Text),
                    t => t == "Palestrina · Roman school  [1 changed]");

                // A change made elsewhere (Restore Defaults, another window) is shown here.
                library.RestoreDefaults(StyleLibrary.Palestrina);
                Pump();
                Assert.Equal("30", ((TextBox)window.EditorOf("MelodicProfile/PeakRetouchPrice")!).Text);
                Assert.False(window.RestoreDefaultsButton.IsEnabled);
            });
        }

        /// <summary>Ruling C224 (2027-01-01): one Palestrina style for every number of voices. A value's figure
        /// for five voices and its figure for six are rows of their own, directly under the row of the value,
        /// named as the value with the number of voices after it; each is changed by itself.</summary>
        [Fact]
        public void AValuesFiguresForFiveAndSixVoices_StandDirectlyUnderIt_AndEachIsChangedByItself()
        {
            OnTheWindow(new StyleLibrary(), (window, library) =>
            {
                const string fifth = "CadenceProfile/FullCadenceShareOnTheFifth";
                string five = StyleLibrary.VoicesPath(5, fifth), six = StyleLibrary.VoicesPath(6, fifth);
                window.ShowStyle(StyleLibrary.Palestrina);
                Pump();
                Assert.StartsWith("Read for every number of voices. A value with a row marked \"five voices\" or \"six voices\" under it "
                    + "is read with that figure in a passage of that many voices.", window.StyleNoteText.Text);
                // No category of their own: the figures stand with their values.
                Assert.DoesNotContain(window.ParametersPanel.Children.OfType<ToggleButton>(), b => ((string)b.Tag).StartsWith(StyleLibrary.VoicesPrefix, StringComparison.Ordinal));

                window.OpenGroup("CadenceProfile");
                Pump();
                window.OpenSection("CadenceProfile", "Full cadences inside a piece");
                Pump();
                var rows = new[] { fifth, five, six }.Select(p => (Grid)Assert.IsType<TextBox>(window.EditorOf(p)).Parent).ToList();
                var body = (Panel)rows[0].Parent;
                int at = body.Children.IndexOf(rows[0]);
                Assert.Equal(new[] { at, at + 1, at + 2 }, rows.Select(r => body.Children.IndexOf(r)));
                Assert.Equal(new[] { "Full cadence share on the fifth", "Full cadence share on the fifth · five voices", "Full cadence share on the fifth · six voices" },
                    rows.Select(r => r.Children.OfType<TextBlock>().First().Text));
                Assert.Equal(new[] { "0.9", "1", "1" }, rows.Select(r => r.Children.OfType<TextBox>().Single().Text));

                ((TextBox)window.EditorOf(five)!).Text = "0.5";
                window.ApplyButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Pump();
                Assert.Equal(1, library.ChangedCount(StyleLibrary.Palestrina));
                double Read(int voices) => library.Effective(StyleSettingsPresets.ShippedFor(StyleLibrary.Palestrina, null, voices)!).CadenceProfile!.FullCadenceShareOnTheFifth;
                Assert.Equal((0.9, 0.5, 1.0), (Read(4), Read(5), Read(6)));
                Assert.Equal("shipped: 1", window.NoteOf(five));
                Assert.Equal("", window.NoteOf(fifth));
                Assert.Equal("", window.NoteOf(six));

                // The ranges by place are read for five and for six voices only: they stand in their section, each marked.
                window.OpenGroup("VoiceRangeProfile");
                Pump();
                window.OpenSection("VoiceRangeProfile", "Each voice by its place from the top");
                Pump();
                Assert.NotNull(window.EditorOf(StyleLibrary.VoicesPath(5, "VoiceRangeProfile/RangesByPlace/HighestVoice/Span/1")));
                Assert.NotNull(window.EditorOf(StyleLibrary.VoicesPath(6, "VoiceRangeProfile/RangesByPlace/FourthVoiceFromTheTop/Span/9")));
                Assert.Null(window.EditorOf("VoiceRangeProfile/RangesByPlace/HighestVoice/Span/1"));
            });
        }

        [Fact]
        public void AYesOrNo_AChoice_AndAValueAMode_EachHaveTheirOwnControl()
        {
            OnTheWindow(new StyleLibrary(), (window, library) =>
            {
                window.ShowStyle(StyleLibrary.Palestrina);
                Pump();
                // The style's own single values stand above the groups.
                var method = Assert.IsType<DropList>(window.EditorOf("DissonanceMethodId"));
                Assert.Equal(GrammarParser.Id, (string)method.SelectedItem);

                window.OpenGroup("SonorityProfile");
                window.OpenGroup(StyleLibrary.TechniquePrefix);
                Pump();
                var tick = Assert.IsType<CheckBox>(window.EditorOf("SonorityProfile/LastSonorityOtherTonesRefused"));
                Assert.True(tick.IsChecked);
                Assert.IsType<TextBox>(window.EditorOf("ByLengthPitchTogether/AllModes/RockingPrice"));
                var phrygian = Assert.IsType<TextBox>(window.EditorOf("ByLengthPitchTogether/Phrygian/HeldSuspensionPreference"));
                Assert.Equal("7", phrygian.Text);
                Assert.Equal("887", ((TextBox)window.EditorOf("ByLengthPitchTogether/Hypodorian/HeldSuspensionPreference")!).Text);

                method.SelectedItem = SimpleLookup.Id;
                phrygian.Text = "99";
                Assert.Equal("Apply 2 values", (string)window.ApplyButton.Content);
                window.ApplyButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Pump();
                Assert.Equal(2, library.ChangedCount(StyleLibrary.Palestrina));
                Assert.Equal(SimpleLookup.Id, library.Effective(StyleSettingsPresets.ShippedFor(Late)!).DissonanceMethodId);
            });
        }

        [Fact]
        public void TheNamesOfTheCode_AreShownAsWords()
        {
            Assert.Equal("Bass fourth leap cost", StyleLibraryWindow.Words("BassFourthLeapCost"));
            Assert.Equal("Last bass ways Dorian", StyleLibraryWindow.Words("LastBassWaysDorian"));
            Assert.Equal("Third after a step", StyleLibraryWindow.Words("ThirdAfterAStep"));
            Assert.Equal("By length pitch together", StyleLibraryWindow.Words("ByLengthPitchTogether"));
            Assert.Equal("Dissonance method id", StyleLibraryWindow.Words("DissonanceMethodId"));
            Assert.Equal("suspension-7-6", StyleLibraryWindow.Words("suspension-7-6"));
            Assert.Equal("Phrygian", StyleLibraryWindow.Words("Phrygian"));
            Assert.Equal("3", StyleLibraryWindow.Words("3"));
        }

        /// <summary>Ruling C204 twenty-first amendment (2026-12-29): each bar's values have a button that restores them alone. It is
        /// enabled while one of them is changed; values changed or typed under another bar stay as they are.</summary>
        [Fact]
        public void RestoreTheseDefaults_RestoresTheValuesUnderItsBarOnly()
        {
            const string points = "ByLengthPitchTogether/AllModes/QuickFigurePointsPerHundredCrotchets", runs = "ByLengthPitchTogether/AllModes/QuaverRunsPerHundredCrotchets";
            const string figures = "ByLengthPitchTogether/Imitation on quick figures", quickRuns = "ByLengthPitchTogether/Runs of quick notes";
            OnTheWindow(new StyleLibrary(), (window, library) =>
            {
                Assert.Null(library.Change(StyleLibrary.Palestrina, points, 10));
                Assert.Null(library.Change(StyleLibrary.Palestrina, runs, 5));
                window.ShowStyle(StyleLibrary.Palestrina);
                Pump();
                window.OpenSection(StyleLibrary.TechniquePrefix, "Imitation on quick figures");
                window.OpenGroup("MelodicProfile", keepOthersOpen: true);
                Pump();
                Assert.True(window.RestoreButtonOf(figures)!.IsEnabled);
                Assert.True(window.RestoreButtonOf(quickRuns)!.IsEnabled);
                Assert.False(window.RestoreButtonOf("ByLengthPitchTogether/Quavers")!.IsEnabled);
                Assert.Contains("under this bar only", HelpCard.GetText(window.RestoreButtonOf(figures)!));
                ((TextBox)window.EditorOf("MelodicProfile/PeakRetouchPrice")!).Text = "45";

                window.RestoreUnder(StyleLibrary.TechniquePrefix, "Imitation on quick figures");
                Pump();
                Assert.Equal("0", ((TextBox)window.EditorOf(points)!).Text);
                Assert.Equal("5", ((TextBox)window.EditorOf(runs)!).Text);
                Assert.Equal("45", ((TextBox)window.EditorOf("MelodicProfile/PeakRetouchPrice")!).Text);
                Assert.Equal(1, library.ChangedCount(StyleLibrary.Palestrina));
                Assert.False(window.RestoreButtonOf(figures)!.IsEnabled);
                Assert.True(window.RestoreButtonOf(quickRuns)!.IsEnabled);
                window.DiscardTypedValuesForClosing();
            });
        }

        /// <summary>Ruling C204 twentieth amendment (2026-12-29): the rows of the three lists of the quick figures are named by what they
        /// stand for, every one of them; the first row of "how many times" is two times, of "how many notes" four.</summary>
        [Fact]
        public void TheRowsOfTheQuickFiguresLists_AreNamedByWhatTheyStandFor()
        {
            string[] Rows(string list) => new StyleLibrary().ValuesOf(StyleLibrary.Gesualdo).Select(v => v.Path.Split('/')).Where(p => p.Contains(list))
                .Select(p => StyleLibraryWindow.PartsAsWords(p)[^1]).ToArray();
            Assert.Equal(new[] { "Sung 2 times", "Sung 3 times", "Sung 4 times", "Sung 5 times", "Sung 6 times", "Sung 7 times", "Sung 8 times" }, Rows("QuickFigureStatementCountWeights"));
            Assert.Equal(new[] { "After 1 crotchet", "After 2 crotchets", "After 3 crotchets", "After 4 crotchets", "After 5 crotchets", "After 6 crotchets", "After 7 crotchets", "After 8 crotchets" },
                Rows("QuickFigureDelayWeights"));
            Assert.Equal(new[] { "4 notes", "5 notes", "6 notes", "7 notes", "8 notes", "9 notes" }, Rows("QuickFigureNoteCountWeights"));
        }

        /// <summary>
        /// A probe, not a test: with the environment variable STYLE_LIBRARY_PICTURE set
        /// to a file path, it opens the window off screen on Palestrina, opens the groups
        /// named in STYLE_LIBRARY_GROUPS (comma-separated; "MelodicProfile" when unset),
        /// changes one value and types another, scrolls to STYLE_LIBRARY_SCROLL, and
        /// writes a picture of the window to that path, so that a session can see it.
        /// </summary>
        [Fact]
        public void Writes_a_picture_of_the_window()
        {
            string? path = Environment.GetEnvironmentVariable("STYLE_LIBRARY_PICTURE");
            if (string.IsNullOrWhiteSpace(path)) return;
            string[] groups = (Environment.GetEnvironmentVariable("STYLE_LIBRARY_GROUPS") ?? "MelodicProfile")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            double scroll = double.TryParse(Environment.GetEnvironmentVariable("STYLE_LIBRARY_SCROLL"), out double s) ? s : 0;
            string style = Environment.GetEnvironmentVariable("STYLE_LIBRARY_STYLE") ?? StyleLibrary.Palestrina;

            OnTheWindow(new StyleLibrary(), (window, library) =>
            {
                library.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", 45);
                window.ShowStyle(style);
                Pump();
                foreach (string group in groups) window.OpenGroup(group, keepOthersOpen: true);
                Pump();
                // STYLE_LIBRARY_SECTIONS: "Category/Section,Category/Section", opened too.
                foreach (string section in (Environment.GetEnvironmentVariable("STYLE_LIBRARY_SECTIONS") ?? "")
                             .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    int cut = section.IndexOf('/');
                    if (cut > 0) window.OpenSection(section[..cut], section[(cut + 1)..], keepOthersOpen: true);
                }
                Pump();
                if (window.EditorOf("MelodicProfile/ThirdSkipPrice") is TextBox typed) typed.Text = "12";
                window.ParametersScroll.ScrollToVerticalOffset(scroll);
                Pump();
                Wait(TimeSpan.FromMilliseconds(300));

                var content = (FrameworkElement)window.Content;
                const double scale = 1.5;
                var picture = new RenderTargetBitmap(
                    (int)Math.Ceiling(content.ActualWidth * scale), (int)Math.Ceiling(content.ActualHeight * scale),
                    96 * scale, 96 * scale, PixelFormats.Pbgra32);
                var drawing = new DrawingVisual();
                using (var context = drawing.RenderOpen())
                {
                    context.DrawRectangle(Brushes.Black, null, new Rect(0, 0, content.ActualWidth, content.ActualHeight));
                    context.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.None }, null,
                        new Rect(0, 0, content.ActualWidth, content.ActualHeight));
                }
                picture.Render(drawing);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(picture));
                using var file = File.Create(path);
                encoder.Save(file);
            });
        }

        /// <summary>C155 sixth amendment (2026-11-25): a value's name and its box carry a
        /// card that says what the value means, as the help page of the values writes it;
        /// a rule's weight gives the rule's name and what its number measures.</summary>
        [Fact]
        public void AValuesNameAndBox_CarryItsMeaning()
        {
            OnTheWindow(new StyleLibrary(), (window, library) =>
            {
                window.ShowStyle(StyleLibrary.Palestrina);
                Pump();
                window.OpenGroup("MelodicProfile");
                window.OpenGroup(StyleValueMeanings.RuleWeightGroup);
                window.OpenGroup(StyleLibrary.TechniquePrefix);
                Pump();

                var meanings = StyleValueMeanings.Current;
                foreach (string path in new[]
                {
                    "MelodicProfile/PeakRetouchPrice",
                    "ByLengthPitchTogether/Dorian/HeldSuspensionPreference",
                })
                {
                    string meaning = meanings.Of(path)!.Text;
                    var box = window.EditorOf(path)!;
                    Assert.StartsWith(meaning, HelpCard.GetText(box));
                    Assert.Contains("**Value in force:**", HelpCard.GetText(box));
                }

                var name = ((Grid)window.EditorOf("MelodicProfile/PeakRetouchPrice")!.Parent).Children.OfType<TextBlock>().First();
                Assert.Equal(meanings.Of("MelodicProfile/PeakRetouchPrice")!.Text, HelpCard.GetText(name));
                Assert.True(HelpCard.IsEditable(name));

                string rule = StyleValueMeanings.RuleWeightGroup + "/" + ModalRuleKeys.PassingTone;
                string ruleCard = HelpCard.GetText(window.EditorOf(rule)!);
                Assert.Contains("**" + meanings.OfRule(ModalRuleKeys.PassingTone)!.Heading + "**", ruleCard);
                Assert.Contains(StyleValueMeanings.RuleWeightScale(ModalRuleKeys.PassingTone), ruleCard);
            });
        }

        /// <summary>His order 2026-11-28: "When any one of these categories is opened, the
        /// others should close unless the category selected is shift-clicked, in which any
        /// open categories remain open."</summary>
        [Fact]
        public void OpeningACategory_ClosesTheOthers_UnlessTheyAreKeptOpen()
        {
            OnTheWindow(new StyleLibrary(), (window, library) =>
            {
                window.ShowStyle(StyleLibrary.Palestrina);
                Pump();
                window.OpenGroup("MelodicProfile");
                Pump();
                Assert.Equal(new[] { "MelodicProfile" }, window.OpenGroups);

                window.OpenGroup("SonorityProfile");
                Pump();
                Assert.Equal(new[] { "SonorityProfile" }, window.OpenGroups);

                // As a click with Shift held.
                window.OpenGroup("CadenceProfile", keepOthersOpen: true);
                Pump();
                Assert.Equal(new[] { "CadenceProfile", "SonorityProfile" },
                    window.OpenGroups.OrderBy(n => n, StringComparer.Ordinal));

                // A value applied builds the tab again: both stand open as they stood.
                var box = Assert.IsType<TextBox>(window.EditorOf("SonorityProfile/DiminishedRootRisesPreference"));
                box.Text = "210";
                window.ApplyButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Pump();
                Assert.Equal(new[] { "CadenceProfile", "SonorityProfile" },
                    window.OpenGroups.OrderBy(n => n, StringComparer.Ordinal));
            });
        }

        /// <summary>His order 2026-11-28: a lane above the scrolling list "that contains the
        /// name of the parameter category that we're looking at".</summary>
        [Fact]
        public void TheLaneAboveTheList_NamesTheCategoryAtTheTopOfTheList()
        {
            OnTheWindow(new StyleLibrary(), (window, library) =>
            {
                window.ShowStyle(StyleLibrary.Palestrina);
                Pump();
                Assert.Equal(StyleLibraryWindow.OwnValuesCategory, window.CategoryLane);

                // An opened category's bar is brought to the top of the list, where the
                // list below it is long enough: its sections are opened for that.
                window.OpenGroup("SonorityProfile");
                Pump();
                foreach (string section in window.SectionsShown("SonorityProfile"))
                    window.OpenSection("SonorityProfile", section, keepOthersOpen: true);
                Pump();
                // Opened again, sections and all, its bar goes to the top of the list.
                window.OpenGroup("MelodicProfile");
                Pump();
                window.OpenGroup("SonorityProfile");
                Pump();
                Wait(TimeSpan.FromMilliseconds(100));
                Pump();
                Assert.Equal("Sonority profile", window.CategoryLane);

                // Its name stays while its values scroll by and its bar is out of sight.
                window.ParametersScroll.ScrollToVerticalOffset(window.ParametersScroll.VerticalOffset + 400);
                Pump();
                Assert.Equal("Sonority profile", window.CategoryLane);

                window.ParametersScroll.ScrollToVerticalOffset(0);
                Pump();
                Assert.Equal(StyleLibraryWindow.OwnValuesCategory, window.CategoryLane);
            });
        }

        /// <summary>Ruling C204 twenty-sixth amendment (2026-12-30), the user's words: "Put them below the dissonance
        /// method ID column of parameters." The bar stands directly below the values that belong to no category.</summary>
        [Fact]
        public void TheEnteredFigures_StandBelowTheStylesOwnValues_InEveryStyle()
        {
            const string bar = "ByLengthPitchTogether/" + StyleValueSections.EnteredFigures;
            OnTheWindow(new StyleLibrary(), (window, library) =>
            {
                foreach (string style in new[] { StyleLibrary.Palestrina, StyleLibrary.Lassus, StyleLibrary.Gesualdo })
                {
                    window.ShowStyle(style);
                    Pump();
                    var children = window.ParametersPanel.Children.OfType<FrameworkElement>().ToList();
                    int at = children.FindIndex(c => c is ToggleButton && (string)c.Tag == bar);
                    Assert.True(at > 0);
                    Assert.Equal(StyleLibraryWindow.OwnValuesCategory, children[at - 1].Tag);
                    Assert.DoesNotContain(children.Skip(at), c => c.Tag is StyleLibraryWindow.OwnValuesCategory);
                    Assert.Equal(bar, (string)children.OfType<ToggleButton>().ElementAt(style == StyleLibrary.Gesualdo ? 3 : 0).Tag);
                    window.OpenGroup(StyleLibrary.TechniquePrefix);
                    Pump();
                    Assert.DoesNotContain(StyleValueSections.EnteredFigures, window.SectionsShown(StyleLibrary.TechniquePrefix));
                }
            });
        }

        /// <summary>His order 2026-12-09: "organize the parameters page. It's tedious to find
        /// something there. Place the logical groupings within drop bar controls." A large
        /// category is a short list of section bars; every one of its values stands in a
        /// named section, and every name a section holds is a value of the library.</summary>
        [Fact]
        public void EveryValueOfALargeCategory_StandsInANamedSection_AndEverySectionNamesValuesThatExist()
        {
            // Palestrina's figures for five and six voices hold the ranges by place, which no other number of
            // voices reads (ruling C224: each stands in the section of its value). The weights of the user's own
            // figures are there once there is a figure.
            var figures = new EnteredFigureLibrary();
            Assert.Null(figures.Save(new("Turn", new[] { 1, 1, 1, 1 }, new[] { 1, -1, -1, 1 })));
            var library = new StyleLibrary(figures);
            var values = library.ValuesOf(StyleLibrary.Palestrina).Select(v =>
            {
                StyleLibrary.IsVoicesPath(v.Path, out _, out string path);
                return path;
            }).ToList();
            Assert.Contains("VoiceRangeProfile/RangesByPlace/HighestVoice/Span/1", values);
            foreach (string category in StyleValueSections.Categories)
            {
                var names = values.Where(p => p.StartsWith(category + StyleValueTree.Separator, StringComparison.Ordinal))
                    .Select(p => p.Split(StyleValueTree.Separator)[category == StyleLibrary.TechniquePrefix ? 2 : 1])
                    .Distinct().ToList();
                Assert.NotEmpty(names);
                var unnamed = names.Where(n => StyleValueSections.SectionOf(category, n) == StyleValueSections.Other).ToList();
                Assert.True(unnamed.Count == 0, $"{category}: no section names {string.Join(", ", unnamed)}");
                var written = StyleValueSections.Of(category).SelectMany(s => s.Values).ToList();
                Assert.Equal(written.Count, written.Distinct().Count());
                var stale = written.Where(n => !names.Contains(n)).ToList();
                Assert.True(stale.Count == 0, $"{category}: a section names {string.Join(", ", stale)}, which the library does not hold");
                // No section so long that it must be searched: at most sixteen values.
                Assert.All(StyleValueSections.Of(category), s => Assert.InRange(s.Values.Count, 1, 16));
            }
            // The small categories are one plain list.
            Assert.False(StyleValueSections.Has("RhythmProfile"));
            Assert.Null(StyleValueSections.SectionOf("RhythmProfile", "BassSyncopeScale"));
        }

        [Fact]
        public void ALargeCategory_ShowsItsSectionsClosed_AndOpeningOneClosesTheOthers_UnlessTheyAreKeptOpen()
        {
            OnTheWindow(new StyleLibrary(), (window, library) =>
            {
                window.ShowStyle(StyleLibrary.Palestrina);
                Pump();
                window.OpenGroup("CadenceProfile");
                Pump();
                Assert.Equal(
                    new[] { "Kinds of cadence", "How a cadence is evaded", "The inner voices at a cadence", "The top voice at a cadence on its highest note", "Degrees and spacing", "Full cadences inside a piece", "Cadence formulas", "Suspension cadences", "The piece's last cadence" },
                    window.SectionsShown("CadenceProfile"));
                Assert.Empty(window.OpenSections);
                // The values' boxes are there, under their closed sections.
                var box = Assert.IsType<TextBox>(window.EditorOf("CadenceProfile/FullCadenceShareOnTheFinal"));
                Assert.False(box.IsVisible);

                window.OpenSection("CadenceProfile", "Full cadences inside a piece");
                Pump();
                Assert.True(box.IsVisible);
                Assert.Equal(new[] { "CadenceProfile/Full cadences inside a piece" }, window.OpenSections);

                window.OpenSection("CadenceProfile", "Degrees and spacing");
                Pump();
                Assert.False(box.IsVisible);
                Assert.Equal(new[] { "CadenceProfile/Degrees and spacing" }, window.OpenSections);

                // As a click with Shift held.
                window.OpenSection("CadenceProfile", "Full cadences inside a piece", keepOthersOpen: true);
                Pump();
                Assert.Equal(2, window.OpenSections.Count);

                // A value applied builds the tab again: the sections stand open as they stood.
                box.Text = "0.55";
                window.ApplyButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Pump();
                Assert.Equal(2, window.OpenSections.Count);
                box = Assert.IsType<TextBox>(window.EditorOf("CadenceProfile/FullCadenceShareOnTheFinal"));
                Assert.True(box.IsVisible);
                Assert.Equal("0.55", box.Text);

                // The technique's values by mode stand in their section too.
                window.OpenSection(StyleLibrary.TechniquePrefix, "Rests before entries", keepOthersOpen: true);
                Pump();
                Assert.True(window.EditorOf("ByLengthPitchTogether/AllModes/EntryRestEndsAtBarMiddleShare")!.IsVisible);
                Assert.False(window.EditorOf("ByLengthPitchTogether/Phrygian/HeldSuspensionPreference")!.IsVisible);

                // A small category has no sections: its values show when it opens.
                window.OpenGroup("RhythmProfile", keepOthersOpen: true);
                Pump();
                Assert.Empty(window.SectionsShown("RhythmProfile"));
                var density = window.EditorOf("RhythmProfile/BassSyncopeScale");
                Assert.NotNull(density);
                Assert.True(density!.IsVisible);
            });
        }

        /// <summary>Ruling C204 fifteenth amendment (2026-12-27), his words: "put them at the top of the styles
        /// library when it's opened up for Gesualdo". Three sections (the third since the twenty-eighth amendment) stand above everything else in his
        /// style, each value once; in the other styles they stand in the writing technique.</summary>
        [Fact]
        public void InGesualdosStyle_TheSlowAndQuickSectionsAndTheChromaticWriting_StandAtTheTop()
        {
            const string top = "ByLengthPitchTogether/", weights = top + "AllModes/SectionPaceWeights/Slow";
            string[] both = { top + StyleValueSections.SlowAndQuickSections, top + StyleValueSections.ChromaticWriting, top + StyleValueSections.LeapsIntoDissonance };
            OnTheWindow(new StyleLibrary(), (window, library) =>
            {
                window.ShowStyle(StyleLibrary.Gesualdo);
                Pump();
                var children = window.ParametersPanel.Children.OfType<FrameworkElement>().ToList();
                Assert.Equal(both, children.OfType<ToggleButton>().Take(3).Select(b => (string)b.Tag));
                Assert.Same(children[0], children.OfType<ToggleButton>().First());
                Assert.StartsWith("▸  Slow and quick sections", (string)((ToggleButton)children[0]).Content);
                Assert.Equal("Slow and quick sections", window.CategoryLane);
                Assert.Equal(library.ValuesOf(StyleLibrary.Gesualdo).Count(v => v.Path.StartsWith(top + "AllModes/", StringComparison.Ordinal)
                        && StyleValueSections.SectionOf("ByLengthPitchTogether", v.Path.Split('/')[2]) == StyleValueSections.ChromaticWriting),
                    int.Parse(System.Text.RegularExpressions.Regex.Match((string)children.OfType<ToggleButton>().ElementAt(1).Content, "[0-9]+").Value));

                window.OpenGroup(both[0]);
                Pump();
                var box = Assert.IsType<TextBox>(window.EditorOf(weights));
                Assert.True(box.IsVisible);
                Assert.Equal("35", box.Text);
                window.OpenGroup(both[1]);
                Pump();
                Assert.False(box.IsVisible);
                Assert.True(window.EditorOf(top + "AllModes/AlteredTriadWeights/D major")!.IsVisible);
                Assert.True(window.EditorOf(top + "AllModes/ChromaticWritingByPaceWeights/Slow music")!.IsVisible);

                window.OpenGroup(both[2]);
                Pump();
                Assert.True(window.EditorOf(top + "AllModes/LeapsIntoDissonancePerHundredNotes")!.IsVisible);
                Assert.True(window.EditorOf(top + "AllModes/LeapIntoDissonanceWeights/Down a third")!.IsVisible);

                // A value applied there is the style's; the bar stands open as it stood.
                window.OpenGroup(both[0]);
                box.Text = "50";
                window.ApplyButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Pump();
                Assert.Equal(50.0, library.ValuesOf(StyleLibrary.Gesualdo).Single(v => v.Path == weights).Current);
                Assert.Contains(both[0], window.OpenGroups);
                library.RestoreDefaults(StyleLibrary.Gesualdo);
                Pump();

                // Not again under the technique.
                window.OpenGroup(StyleLibrary.TechniquePrefix);
                Pump();
                Assert.DoesNotContain(StyleValueSections.SlowAndQuickSections, window.SectionsShown(StyleLibrary.TechniquePrefix));
                Assert.DoesNotContain(StyleValueSections.ChromaticWriting, window.SectionsShown(StyleLibrary.TechniquePrefix));
                Assert.DoesNotContain(StyleValueSections.LeapsIntoDissonance, window.SectionsShown(StyleLibrary.TechniquePrefix));

                window.ShowStyle(StyleLibrary.Lassus);
                Pump();
                Assert.DoesNotContain(window.ParametersPanel.Children.OfType<ToggleButton>(), b => both.Contains((string)b.Tag));
                Assert.Equal(StyleLibraryWindow.OwnValuesCategory, window.CategoryLane);
                window.OpenGroup(StyleLibrary.TechniquePrefix);
                Pump();
                Assert.Contains(StyleValueSections.SlowAndQuickSections, window.SectionsShown(StyleLibrary.TechniquePrefix));
                Assert.Contains(StyleValueSections.ChromaticWriting, window.SectionsShown(StyleLibrary.TechniquePrefix));
                Assert.Contains(StyleValueSections.LeapsIntoDissonance, window.SectionsShown(StyleLibrary.TechniquePrefix));
            });
        }

        private static void OnTheWindow(StyleLibrary library, Action<StyleLibraryWindow, StyleLibrary> body)
        {
            TestApplication.RunOnApplicationThread(() =>
            {
                var window = new StyleLibraryWindow(library) { Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false };
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Show();
                try
                {
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(500));   // past the opening fade
                    body(window, library);
                }
                finally
                {
                    // Nothing typed is left behind, so the window closes without its question.
                    library.RestoreDefaults(StyleLibrary.Palestrina);
                    window.DiscardTypedValuesForClosing();
                    window.Close();
                }
            });
        }

        private static void Pump()
        {
            for (int i = 0; i < 6; i++)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            }
        }

        private static void Wait(TimeSpan time)
        {
            var frame = new DispatcherFrame();
            var stop = new DispatcherTimer { Interval = time };
            stop.Tick += (_, _) => { stop.Stop(); frame.Continue = false; };
            stop.Start();
            Dispatcher.PushFrame(frame);
        }
    }
}

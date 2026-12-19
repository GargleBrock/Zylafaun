using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Palettes;
using Zylafaun.Views.Controls.Palettes;
using Zylafaun.Views.Dialogs;
using TimeSpan = System.TimeSpan;

namespace Zylafaun.Tests
{
    /// <summary>
    /// A probe, not a test of anything: with the environment variable
    /// PALETTE_STUDIO_PICTURE set to a file path, it opens a Palette Creation Studio
    /// off screen over a composition made here, switches the palette to Local, and
    /// puts buttons on it the way the Add button does, in the order of the audition
    /// of ruling D252's eleventh amendment (LOOSE_ENDS row 0gs, step 7): a rhythm, a
    /// Cadences attribute, a Meters attribute, a second Cadences attribute, a Rhythms
    /// attribute, an attribute of no type, a rhythmic cell. It writes a picture of
    /// the window to that path, a larger picture of the palette box alone beside it
    /// ("-palette"), and a text file naming the order the buttons took and what the
    /// two arrows offer for each attribute button. It then changes the second
    /// Cadences attribute's Type to Meters, has the palette drawn again, and writes
    /// the palette box once more ("-retyped"). Every attribute is Local, held by the
    /// composition made here; nothing is saved anywhere. Without the variable it
    /// does nothing.
    /// </summary>
    public class PaletteStudioPictureProbe
    {
        [Fact]
        public void Writes_a_picture_of_the_Palette_Creation_Studio()
        {
            string? path = Environment.GetEnvironmentVariable("PALETTE_STUDIO_PICTURE");
            if (string.IsNullOrWhiteSpace(path)) return;

            TestApplication.RunOnApplicationThread(() =>
            {
                var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1) { Title = "Probe piece" };
                foreach (var (name, type) in new[]
                {
                    ("Cadence_1", ZySymbol.Cadence),
                    ("Meter_1", ZySymbol.MeterSimple),
                    ("Cadence_2", ZySymbol.Cadence),
                    ("Rhythm note", ZySymbol.Rhythm),
                    ("Plain", ZySymbol.Undefined),
                })
                {
                    Assert.True(composition.Attributes.TryAdd(new ZyAttribute { Name = name, PrimarySymbol = type }));
                }

                // A Local palette already saved in the composition, for the Saved
                // palettes list (D258 third amendment) to show and to open.
                composition.Palettes.Add(new PaletteDefinition
                {
                    Name = "Probe local palette",
                    Scope = PaletteScope.Local,
                    Buttons =
                    {
                        new PaletteReference { Scope = PaletteScope.Local, TargetId = "Cadence_1" },
                        new PaletteReference { Scope = PaletteScope.Local, TargetId = "Meter_1" },
                    },
                });

                var report = new StringBuilder();
                var studio = new PaletteCreationStudioDialog
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -4000,
                    Top = -4000,
                    ShowActivated = false,
                    CompositionProvider = () => composition,
                };
                // No question may stand and wait for a click in a probe.
                studio.StartOverAskOverride = _ => true;
                studio.Show();
                try
                {
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(400));

                    // The Names list on opening (Library Attribute, D258 twelfth
                    // amendment) and the widest name it holds (D258 thirteenth
                    // amendment: his report that the list was not wide enough).
                    SavePicture((FrameworkElement)VisualTreeHelper.GetChild(studio, 0), Beside(path, "-opening"), 2);
                    {
                        double widest = 0;
                        string widestName = "";
                        double dpi = VisualTreeHelper.GetDpi(studio).PixelsPerDip;
                        foreach (object item in studio.AvailableList.Items)
                        {
                            string text = item.ToString() ?? "";
                            var formatted = new FormattedText(text, System.Globalization.CultureInfo.CurrentUICulture,
                                FlowDirection.LeftToRight, new Typeface(studio.AvailableList.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                                studio.AvailableList.FontSize, Brushes.White, dpi);
                            if (formatted.WidthIncludingTrailingWhitespace > widest) { widest = formatted.WidthIncludingTrailingWhitespace; widestName = text; }
                        }
                        report.AppendLine($"Names list: {studio.AvailableList.Items.Count} names, list {studio.AvailableList.ActualWidth:0.0} wide; "
                            + $"widest name \"{widestName}\" {widest:0.0} (a row's text has about 10 less than the list: border, padding, scroll bar)");
                    }

                    // The check / X buttons above the three lists (D538 seventh
                    // amendment): Names on the X, with a Sememe searched for, then clicked.
                    studio.NamesFollowSearch.IsChecked = false;
                    studio.NamesFollowSearch.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, studio.NamesFollowSearch));
                    studio.AttributeSearchBox.Text = "rhy";
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(300));
                    SavePicture((FrameworkElement)VisualTreeHelper.GetChild(studio, 0), Beside(path, "-names-x"), 2);
                    studio.SememeTagList.SelectedItem = "Rhythm";
                    Pump();
                    SavePicture((FrameworkElement)VisualTreeHelper.GetChild(studio, 0), Beside(path, "-names-x-clicked"), 2);
                    studio.SememeTagList.SelectedItem = null;
                    studio.AttributeSearchBox.Text = "";
                    studio.NamesFollowSearch.IsChecked = true;
                    studio.NamesFollowSearch.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, studio.NamesFollowSearch));
                    Pump();

                    // The Palette Selector (D258 thirteenth amendment), on the System
                    // palettes of this computer, then on the composition's.
                    var selector = studio.MakeSelector();
                    selector.WindowStartupLocation = WindowStartupLocation.Manual;
                    selector.Left = -4000;
                    selector.Top = -4000;
                    selector.ShowActivated = false;
                    selector.Show();
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(300));
                    report.AppendLine($"Palette Selector ({selector.TreeToggleLabel.Text}):");
                    foreach (string row in selector.RowTexts) report.AppendLine("  | " + row);
                    SavePicture((FrameworkElement)VisualTreeHelper.GetChild(selector, 0), Beside(path, "-selector-system"), 2);
                    var local = selector.Listed(PaletteScope.Local, "Probe local palette");
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(200));
                    report.AppendLine($"Palette Selector ({selector.TreeToggleLabel.Text}):");
                    foreach (string row in selector.RowTexts) report.AppendLine("  | " + row);
                    SavePicture((FrameworkElement)VisualTreeHelper.GetChild(selector, 0), Beside(path, "-selector-local"), 2);
                    selector.Close();

                    // Open the Local palette, as Open in the selector does; nothing is
                    // unsaved yet, so nothing is asked.
                    report.AppendLine($"opened from the selector: {(local is not null && studio.OpenSavedPalette(local))}; name box reads \"{studio.NameBox.Text}\"");
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(300));
                    SavePicture((FrameworkElement)VisualTreeHelper.GetChild(studio, 0), Beside(path, "-saved"), 2);

                    // Start a New Palette empties the window (nothing unsaved, nothing asked).
                    Click(studio.StartOverButton);
                    Pump();
                    report.AppendLine($"after Start a New Palette, name box reads \"{studio.NameBox.Text}\"");

                    // A System palette refuses a Local attribute with a message box,
                    // which would stand in the way here; the palette goes Local first.
                    Click(studio.ScopeToggle);
                    Pump();
                    report.AppendLine($"tree button reads: {studio.ScopeToggle.Content}");
                    if (!Equals(studio.ScopeToggle.Content, "Local"))
                    {
                        report.AppendLine("STOPPED: the palette did not go Local.");
                        return;
                    }

                    Add(studio, PaletteCandidateCatalog.RhythmAssetsKey, null, report);
                    Add(studio, PaletteCandidateCatalog.AttributesKey, "Cadence_1", report);
                    Add(studio, PaletteCandidateCatalog.AttributesKey, "Meter_1", report);
                    Add(studio, PaletteCandidateCatalog.AttributesKey, "Cadence_2", report);
                    Add(studio, PaletteCandidateCatalog.AttributesKey, "Rhythm note", report);
                    Add(studio, PaletteCandidateCatalog.AttributesKey, "Plain", report);
                    Add(studio, PaletteCandidateCatalog.RhythmicCellsKey, null, report);

                    foreach (string name in new[] { "Rhythm note", "Meter_1", "Cadence_1", "Cadence_2" })
                    {
                        if (studio.PreviewHost.Child is not PaletteBase control) break;
                        int index = control.Palette.Buttons.ToList().FindIndex(button => button.TargetId == name);
                        if (index < 0) continue;
                        control.SetSelection(new[] { index });
                        Pump();
                        report.AppendLine(
                            $"{name} selected, place {index + 1}: earlier arrow {OnOff(studio.MoveEarlierButton.IsEnabled)}, "
                            + $"later arrow {OnOff(studio.MoveLaterButton.IsEnabled)}, Remove {OnOff(studio.RemoveButton.IsEnabled)}");
                    }

                    Wait(TimeSpan.FromMilliseconds(300));
                    SavePicture((FrameworkElement)VisualTreeHelper.GetChild(studio, 0), path, 2);
                    SavePicture(studio.PreviewHost, Beside(path, "-palette"), 4);

                    // The three lists of the Search box (D538 third amendment): Library
                    // Attribute picked, then entries typed.
                    studio.CandidateTypeList.SelectedItem = PaletteCandidateCatalog.ByKey(PaletteCandidateCatalog.AttributesKey);
                    TypePicked.Invoke(studio, new object?[] { studio.CandidateTypeList, EventArgs.Empty });
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(300));
                    SavePicture((FrameworkElement)VisualTreeHelper.GetChild(studio, 0), Beside(path, "-search-empty"), 2);
                    foreach (var (typed, suffix) in new (string, string?)[]
                    {
                        ("cad", "-search-one"), ("? cad", "-search-sememe"), ("? ? ?", "-search-error"),
                        ("? rhythm 2/4", null), ("? ? 2bars", null), ("trip", null), ("? ? phrygianhalf", null), ("? rhythmiccells", null),
                    })
                    {
                        studio.AttributeSearchBox.Text = typed;
                        Pump();
                        Wait(TimeSpan.FromMilliseconds(200));
                        report.AppendLine($"Search \"{typed}\": names [{string.Join(", ", studio.AvailableList.Items.Cast<object>())}] "
                            + $"Sememes [{string.Join(", ", studio.SememeTagList.Items.Cast<object>())}] "
                            + $"atoms [{string.Join(", ", studio.AtomTagList.Items.Cast<object>())}]");
                        if (suffix is not null)
                            SavePicture((FrameworkElement)VisualTreeHelper.GetChild(studio, 0), Beside(path, suffix), 2);
                    }
                    studio.AttributeSearchBox.Text = "";
                    Pump();

                    // A name clicked in the Names list (D538 fifth amendment).
                    foreach (string name in new[] { "Habanera", "Gallop", "Cadence Phrygian Half Cadence", "Pallet Test attribute." })
                    {
                        object? row = studio.AvailableList.Items.Cast<object>().FirstOrDefault(item => NameOf(item) == name);
                        if (row is null) { report.AppendLine($"Name \"{name}\": not in the Names list"); continue; }
                        studio.AvailableList.SelectedItem = row;
                        Pump();
                        report.AppendLine($"Name \"{name}\" clicked: Sememes [{string.Join(", ", studio.SememeTagList.Items.Cast<object>())}] "
                            + $"atoms [{string.Join(", ", studio.AtomTagList.Items.Cast<object>())}] names {studio.AvailableList.Items.Count}");
                        if (name == "Habanera")
                            SavePicture((FrameworkElement)VisualTreeHelper.GetChild(studio, 0), Beside(path, "-search-name"), 2);
                    }
                    studio.AvailableList.UnselectAll();
                    Pump();

                    // The open question of 2026-11-27: an attribute's Type changed
                    // after its button is on the palette.
                    composition.Attributes["Cadence_2"]!.PrimarySymbol = ZySymbol.MeterSimple;
                    // Any change draws the palette again: the button height is changed
                    // and put back. (The System Fixed / User Extensible button takes no
                    // click on a Local palette since D252 thirteenth amendment.)
                    studio.ButtonHeightSlider.Value += 1;
                    studio.ButtonHeightSlider.Value -= 1;
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(300));
                    report.AppendLine($"Cadence_2's Sememe changed to MeterSimple, palette drawn again: {Order(studio)}");
                    SavePicture(studio.PreviewHost, Beside(path, "-retyped"), 4);

                    // The attribute editor, with no Find lane (D531 ninth amendment): New
                    // Attribute unrolls the editor; a letter typed in the Sememe box.
                    studio.CandidateTypeList.SelectedItem = studio.CandidateTypeList.Items
                        .OfType<PaletteCandidateType>().First(t => t.Key == "NewAttribute");
                    TypePicked.Invoke(studio, new object?[] { studio.CandidateTypeList, EventArgs.Empty });
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(500));
                    studio.AttributeDefiner.SymbolFilterBox.Text = "m";
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(300));
                    report.AppendLine($"editor open; Sememe box \"{studio.AttributeDefiner.SymbolFilterBox.Text}\", "
                        + $"list {studio.AttributeDefiner.SymbolList.Items.Count} entries, list height {studio.AttributeDefiner.SymbolListBorder.ActualHeight:0.0}");
                    SavePicture((FrameworkElement)VisualTreeHelper.GetChild(studio, 0), Beside(path, "-editor"), 2);
                    studio.AttributeDefiner.SymbolSearchMode = ZySymbolSearchMode.Groups;
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(300));
                    report.AppendLine($"Groups: list {studio.AttributeDefiner.SymbolList.Items.Count} entries, list height {studio.AttributeDefiner.SymbolListBorder.ActualHeight:0.0}");
                    SavePicture(studio.AttributeDefiner, Beside(path, "-editor-groups"), 2);

                    // Step 7 of his list of 2026-12-02 (D456 third amendment): an atom of the
                    // list opened to be edited, in the studio's editor.
                    studio.AttributeDefiner.SymbolSearchMode = ZySymbolSearchMode.Alphabetic;
                    studio.AttributeDefiner.SymbolFilterBox.Text = "";
                    studio.AttributeDefiner.LoadAttribute(new ZyAttribute
                    {
                        Name = "Probe tempo",
                        PrimarySymbol = ZySymbol.Tempo,
                        TimeShape = BasicCurveShape.None,
                        Atoms = { new Atom { Symbol = ZySymbol.Tempo, ValueType = "int64Range", Value = "[60, 120]", TimeShape = BasicCurveShape.Curve } },
                    });
                    Pump();
                    var tempo = studio.AttributeDefiner.PendingList.Items.Cast<Atom>().FirstOrDefault();
                    bool opened = tempo is not null && studio.AttributeDefiner.OpenAtomForEditing(tempo);
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(300));
                    report.AppendLine($"atom opened to be edited: {opened}; heading \"{new System.Windows.Documents.TextRange(studio.AttributeDefiner.AtomSectionTitle.ContentStart, studio.AttributeDefiner.AtomSectionTitle.ContentEnd).Text}\"; "
                        + $"submit \"{studio.AttributeDefiner.AddAtomToAttributeButton.Content}\"");
                    SavePicture((FrameworkElement)VisualTreeHelper.GetChild(studio, 0), Beside(path, "-edit-atom"), 2);
                }
                finally
                {
                    File.WriteAllText(path + ".txt", report.ToString());
                    studio.Close();
                }
            });
        }

        private static readonly MethodInfo TypePicked = typeof(PaletteCreationStudioDialog).GetMethod(
            "CandidateTypeList_SelectedItemChanged", BindingFlags.Instance | BindingFlags.NonPublic)!;

        /// <summary>
        /// Picks a type in the drop list, highlights one entry of the Available list
        /// (the one whose object carries the given name, or the first when no name is
        /// given) and clicks Add.
        /// </summary>
        private static void Add(PaletteCreationStudioDialog studio, string typeKey, string? targetId, StringBuilder report)
        {
            // A pick from code does not raise the drop list's own event, so the
            // window's handler is called as a pick by hand would call it.
            studio.CandidateTypeList.SelectedItem = PaletteCandidateCatalog.ByKey(typeKey);
            TypePicked.Invoke(studio, new object?[] { studio.CandidateTypeList, EventArgs.Empty });
            Pump();

            object? entry = studio.AvailableList.Items.Cast<object>()
                .FirstOrDefault(item => targetId is null || NameOf(item) == targetId);
            if (entry is null)
            {
                report.AppendLine($"NOT IN THE AVAILABLE LIST: {typeKey} {targetId} ({studio.AvailableList.Items.Count} entries)");
                return;
            }

            studio.AvailableList.UnselectAll();
            studio.AvailableList.SelectedItem = entry;
            Pump();
            if (!studio.AddButton.IsEnabled)
            {
                report.AppendLine($"ADD IS OFF for {entry}");
                return;
            }

            Click(studio.AddButton);
            Pump();
            report.AppendLine($"added \"{entry}\" ({typeKey}): {Order(studio)}");
        }

        private static string NameOf(object availableItem) =>
            ((PaletteCandidate)availableItem.GetType().GetProperty("Candidate")!.GetValue(availableItem)!).Attribute.Name;

        private static string Order(PaletteCreationStudioDialog studio) =>
            studio.PreviewHost.Child is PaletteBase control
                ? string.Join(" | ", control.Palette.Buttons.Select(button => button.TargetId))
                  + $"  [{control.ButtonCount} drawn, selected place(s) {string.Join(",", control.SelectedIndices.Select(i => i + 1))}]"
                : "(no palette in the box)";

        private static string OnOff(bool enabled) => enabled ? "ON" : "off";

        private static void Click(ButtonBase button) =>
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));

        private static string Beside(string path, string suffix) =>
            Path.Combine(Path.GetDirectoryName(path) ?? "", Path.GetFileNameWithoutExtension(path) + suffix + Path.GetExtension(path));

        private static void SavePicture(FrameworkElement element, string path, double scale)
        {
            var picture = new RenderTargetBitmap(
                (int)Math.Ceiling(element.ActualWidth * scale), (int)Math.Ceiling(element.ActualHeight * scale),
                96 * scale, 96 * scale, PixelFormats.Pbgra32);
            var drawing = new DrawingVisual();
            using (var context = drawing.RenderOpen())
            {
                context.DrawRectangle(Brushes.Black, null, new Rect(0, 0, element.ActualWidth, element.ActualHeight));
                context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None }, null,
                    new Rect(0, 0, element.ActualWidth, element.ActualHeight));
            }
            picture.Render(drawing);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(picture));
            using var file = File.Create(path);
            encoder.Save(file);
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

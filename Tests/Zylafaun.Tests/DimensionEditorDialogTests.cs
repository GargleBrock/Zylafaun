using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;
using Zylafaun.Views.Help;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D514 (his order 2026-11-15): the Morphology Dimensions dialog's ten lists are
    /// drop lists (D491), and each dimension has a help card naming every value it
    /// offers, one bold heading per entry (D292). Built off-screen; nothing is shown.
    /// </summary>
    public class DimensionEditorDialogTests
    {
        private static readonly string[] ListNames =
        [
            "DimensionModeCombo", "DimensionCadenceCombo", "DimensionDensityCombo",
            "DimensionOrnamentCombo", "DimensionAmbitusCombo", "DimensionFormulaCombo",
            "DimensionContourCombo", "DimensionBoundaryCombo", "DimensionRecitationCombo",
            "DimensionRepetitionCombo"
        ];

        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { EnsureApplicationResources(); body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static DimensionEditorDialog NewDialog() =>
            new(MorphologyPresetRegistry.Default, MorphologyPresetRegistry.Default);

        private static IEnumerable<DependencyObject> LogicalDescendants(DependencyObject root)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                yield return child;
                foreach (var d in LogicalDescendants(child)) yield return d;
            }
        }

        [Fact]
        public void Every_list_is_a_DropList()
        {
            RunOnStaThread(() =>
            {
                var w = NewDialog();
                try
                {
                    foreach (var name in ListNames)
                        Assert.IsType<DropList>(w.FindName(name));
                    var stray = LogicalDescendants(w).OfType<ComboBox>().Where(c => c is not DropList).ToList();
                    Assert.Empty(stray);
                }
                finally { w.Close(); }
            });
        }

        [Fact]
        public void Each_dimension_card_names_every_entry_of_its_list_in_order()
        {
            RunOnStaThread(() =>
            {
                var w = NewDialog();
                try
                {
                    foreach (var name in ListNames)
                    {
                        var list = (DropList)w.FindName(name)!;
                        var pair = Assert.IsType<StackPanel>(list.Parent);
                        var label = pair.Children.OfType<TextBlock>().Single().Text;
                        Assert.Equal(label, HelpCard.GetTitle(pair));

                        string text = HelpCard.GetText(pair);
                        var headings = Regex.Matches(text, @"\*\*(.+?)\*\*").Select(m => m.Groups[1].Value).ToList();
                        var entries = list.Items.Cast<object>().Select(o => o.ToString()!).ToList();
                        Assert.Equal(entries, headings);

                        // Every heading has its description indented on the next line.
                        foreach (var entry in entries)
                            Assert.Matches($@"\*\*{entry}\*\*\n  \S", text);

                        // The card says what changing the value does today.
                        Assert.Contains("The generator does not read this setting at present.", text);
                    }
                }
                finally { w.Close(); }
            });
        }

        [Fact]
        public void Each_list_is_at_least_8_wider_than_its_longest_entry()
        {
            RunOnStaThread(() =>
            {
                var w = NewDialog();
                try
                {
                    foreach (var name in ListNames)
                    {
                        var list = (DropList)w.FindName(name)!;
                        var typeface = new Typeface(list.FontFamily, list.FontStyle, list.FontWeight, list.FontStretch);
                        double longest = list.Items.Cast<object>()
                            .Select(o => new FormattedText(o.ToString(), CultureInfo.InvariantCulture,
                                FlowDirection.LeftToRight, typeface, list.FontSize, Brushes.White, 1.0)
                                .WidthIncludingTrailingWhitespace)
                            .Max();
                        Assert.True(list.Width >= longest + 8,
                            $"{name} is {list.Width} wide; its longest entry measures {longest:F1}");
                    }
                }
                finally { w.Close(); }
            });
        }

        /// <summary>At 470 wide the right-hand lists lost their right edge: the chrome
        /// takes 9 a side and the content grid 10 more, leaving 432 for 434 of lists.</summary>
        [Fact]
        public void No_list_is_cut_off_at_the_dialogs_own_size()
        {
            RunOnStaThread(() =>
            {
                var w = NewDialog();
                try
                {
                    new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();
                    w.ApplyTemplate();
                    var frame = (FrameworkElement)VisualTreeHelper.GetChild(w, 0);
                    var size = new Size(w.Width, w.Height);
                    frame.Measure(size);
                    frame.Arrange(new Rect(size));
                    frame.UpdateLayout();
                    var content = (FrameworkElement)w.Content;
                    foreach (var name in ListNames)
                    {
                        var list = (DropList)w.FindName(name)!;
                        double right = list.TransformToAncestor(content).Transform(new Point(list.ActualWidth, 0)).X;
                        Assert.True(right <= content.ActualWidth,
                            $"{name} ends at {right:F1}; the dialog's content is {content.ActualWidth:F1} wide");
                    }
                }
                finally { w.Close(); }
            });
        }

        [Fact]
        public void Unchanged_lists_give_back_the_preset_and_a_change_makes_the_unit_Custom()
        {
            RunOnStaThread(() =>
            {
                var preset = MorphologyPresetRegistry.Default;
                var w = new DimensionEditorDialog(preset, preset);
                try
                {
                    var build = typeof(DimensionEditorDialog).GetMethod("BuildProfileFromUi",
                        BindingFlags.Instance | BindingFlags.NonPublic)!;

                    Assert.Same(preset, build.Invoke(w, null));

                    var density = (DropList)w.FindName("DimensionDensityCombo")!;
                    Assert.Equal(preset.Density, density.SelectedItem);
                    density.SelectedItem = preset.Density == MelodicDensity.Sparse
                        ? MelodicDensity.Dense : MelodicDensity.Sparse;

                    var custom = (MelodicMorphologyProfile)build.Invoke(w, null)!;
                    Assert.Equal(MorphologyPresetKind.Free, custom.Preset);
                    Assert.Equal("Custom", custom.DisplayName);
                    Assert.Equal(CorpusGenreTag.Undefined, custom.CorpusGenre);
                    Assert.Equal(density.SelectedItem, custom.Density);
                }
                finally { w.Close(); }
            });
        }
    }
}

using System;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D531 tenth amendment (his order 2026-12-14), in every window that holds the attribute
/// editor: the Attribute caption at the left edge of the Name box; the 𝜏Δ Domain(s) list
/// in the caption's lane, its label at its left, 25% narrower (60), its right edge at the
/// Name box's right edge; the attribute's shape list, labelled "𝜏Δ Shape:", where the
/// Domain(s) list stood, under the Sememe box; in the Atom section the atom's shape list,
/// labelled the same, first under the Symbol box, then Carries a value, the value type
/// and the value; both shape lists 30% narrower (56).
/// </summary>
public class AttributeShapeListsLayoutTests
{
    private const string ShapeLabel = "\U0001D70FΔ Shape:";

    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                if (Application.Current == null)
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
                        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
                }
                body();
            }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static void Pump()
    {
        for (int i = 0; i < 3; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static Window Host(FrameworkElement content) => new()
    {
        Content = content,
        Left = -20000, Top = -20000, Width = 1200, Height = 600,
        ShowActivated = false, ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.Manual,
    };

    private static double Left(FrameworkElement e, FrameworkElement within) => e.TranslatePoint(new Point(0, 0), within).X;
    private static double Right(FrameworkElement e, FrameworkElement within) => e.TranslatePoint(new Point(e.ActualWidth, 0), within).X;
    private static double Top(FrameworkElement e, FrameworkElement within) => e.TranslatePoint(new Point(0, 0), within).Y;
    private static double Bottom(FrameworkElement e, FrameworkElement within) => e.TranslatePoint(new Point(0, e.ActualHeight), within).Y;
    private static double MiddleY(FrameworkElement e, FrameworkElement within) => e.TranslatePoint(new Point(0, e.ActualHeight / 2), within).Y;

    /// <summary>The width a DropList needs for an entry: the text at the list's size, and 4 at each side.</summary>
    private static double NeededFor(string entry, Control list, Visual visual) =>
        new FormattedText(entry, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(list.FontFamily, list.FontStyle, list.FontWeight, list.FontStretch), list.FontSize,
            Brushes.White, VisualTreeHelper.GetDpi(visual).PixelsPerDip).WidthIncludingTrailingWhitespace + 8;

    [Fact]
    public void TheAttributeCaptionAndTheDomainList_ShareALane_LeftAndRightEdgesOfTheNameBox()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(control);
            window.Show();
            try
            {
                Pump();
                var name = control.AttributeNameBox;
                var domains = control.TimeShapeTargetList;

                // The caption at the Name box's left edge.
                Assert.Equal(Left(name, control), Left(control.AttributeCaption, control), 0.6);

                // The Domain(s) list in the caption's lane, its right edge at the Name box's.
                Assert.Equal(MiddleY(control.AttributeCaption, control), MiddleY(domains, control), 1);
                Assert.True(Bottom(domains, control) < Top(control.NameLane, control));
                Assert.Equal(Right(name, control), Right(domains, control), 0.6);
                Assert.Equal(60, domains.ActualWidth, 0.6);

                // Its label at its left, in the same lane.
                var label = (TextBlock)control.DomainLane.Children[0];
                Assert.Equal("\U0001D70FΔ Domain(s):", label.Text);
                Assert.True(Right(label, control) <= Left(domains, control));
                Assert.Equal(MiddleY(domains, control), MiddleY(label, control), 1);
                Assert.True(Left(label, control) > Right(control.AttributeCaption, control));

                // The other captions on the same line as the Attribute caption.
                Assert.Equal(MiddleY(control.AttributeCaption, control), MiddleY(control.AtomSectionTitle, control), 1);

                // "Attribute", the longest entry, fits.
                Assert.True(NeededFor("Attribute", domains, control) <= domains.ActualWidth);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void TheAttributesShapeList_StandsWhereTheDomainListWas_UnderTheSememeBox()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(control);
            window.Show();
            try
            {
                Pump();
                var lane = control.ShapeLane;
                Assert.Equal(2, lane.Children.Count);
                Assert.Equal(ShapeLabel, ((TextBlock)lane.Children[0]).Text);
                Assert.Same(control.ShapeCombo, lane.Children[1]);

                // Next under the Sememe box, then the attribute's own Carries a value
                // (D531 eleventh amendment; Global / Local until then).
                Assert.Equal(Bottom(control.SymbolLane, control) + 8, Top(lane, control), 1);
                Assert.Equal(Bottom(lane, control) + 8, Top(control.AttributeHasValueLane, control), 1);
                Assert.Equal(Left(control.AttributeNameBox, control), Left(control.ShapeCombo, control), 0.6);

                Assert.Equal(56, control.ShapeCombo.ActualWidth, 0.6);
                Assert.True(NeededFor("Constant", control.ShapeCombo, control) <= control.ShapeCombo.ActualWidth);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>
    /// D531 eleventh amendment (his order 2026-12-15: "The attribute column needs a
    /// "Carries a value" checkbox, a value type dropdown list, and the value fields that
    /// the atom has"): under the attribute's 𝜏Δ Shape list, in the Atom section's order,
    /// Carries a value, Value type and Value, then Global / Local; the value fields as
    /// wide as the Name box; the Symbol Search list and the atom list reaching the foot of
    /// the Attribute column, now the tallest.
    /// </summary>
    [Fact]
    public void TheAttributesOwnValue_StandsUnderItsShapeList_InTheAtomSectionsOrder()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(control);
            window.Show();
            try
            {
                Pump();
                Assert.Equal("Carries a value", control.AttributeHasValueCheck.Content);
                Assert.Equal(Bottom(control.AttributeHasValueLane, control) + 8, Top(control.AttributeValuePanel, control), 1);
                Assert.True(Top(control.AttributeValueLane, control) > Bottom(control.AttributeValueTypeLane, control));
                Assert.Equal(Bottom(control.AttributeValuePanel, control) + 8, Top(control.ScopeLane, control), 1);

                double left = Left(control.AttributeNameBox, control);
                Assert.Equal(left, Left(control.AttributeHasValueCheck, control), 0.6);
                Assert.Equal(left, Left(control.AttributeValueTypeCombo, control), 0.6);
                Assert.Equal(left, Left(control.AttributeValueBox, control), 0.6);
                Assert.Equal(Right(control.AttributeNameBox, control), Right(control.AttributeValueBox, control), 0.6);
                Assert.Equal(100, control.AttributeValueTypeCombo.ActualWidth, 0.6);
                Assert.Equal(8, control.AttributeValueTypeCombo.Items.Count);

                // A range's two boxes, and an asset's long name, keep to the column.
                control.AttributeHasValueCheck.IsChecked = true;
                control.AttributeValueTypeCombo.SelectedIndex = 4; // doubleRange
                Pump();
                Assert.Equal(Right(control.AttributeNameBox, control), Right(control.AttributeRangeHighBox, control), 0.6);
                control.AttributeValueTypeCombo.SelectedIndex = 0; // Asset
                control.AttributeChosenAssetText.Text = new string('W', 200);
                Pump();
                Assert.Equal(Right(control.AttributeNameBox, control), Right(control.AttributeAssetNameLane, control), 0.6);

                // The two lists reach the foot of the Attribute column.
                Assert.True(control.CentreColumn.ActualHeight >= control.AttributeColumn.ActualHeight - 0.5);
                Assert.Equal(Bottom(control.AttributeColumn, control), Bottom(control.AtomListColumn, control), 1);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void TheAtomsShapeList_StandsFirstUnderTheSymbolBox_ThenCarriesAValue_TheValueTypeAndTheValue()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(control);
            window.Show();
            try
            {
                Pump();
                var lane = control.AtomShapeLane;
                Assert.Equal(ShapeLabel, ((TextBlock)lane.Children[0]).Text);
                Assert.Same(control.AtomShapeCombo, lane.Children[1]);

                Assert.True(Top(lane, control) > Bottom(control.AtomSymbolLane, control));
                Assert.True(Top(control.HasValueLane, control) > Bottom(lane, control));
                Assert.True(Top(control.ValueTypeLane, control) > Bottom(control.HasValueLane, control));
                Assert.True(Top(control.ValueLane, control) > Bottom(control.ValueTypeLane, control));

                Assert.Equal(56, control.AtomShapeCombo.ActualWidth, 0.6);
                Assert.True(NeededFor("Constant", control.AtomShapeCombo, control) <= control.AtomShapeCombo.ActualWidth);
            }
            finally { window.Close(); }
        });
    }
}

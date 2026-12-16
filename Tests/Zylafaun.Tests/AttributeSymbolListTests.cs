using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D531 ninth amendment (his order 2026-12-14): the attribute editor has no Find lane;
/// the symbol list fills the room it held, on Alphabetic and on Groups alike; a letter
/// typed while the list has the keyboard goes into the box the list is tied to. And the
/// line under the four sections runs the control's whole width, out to the edges of the
/// drop bar it stands in, its thickness that of the three vertical lines.
/// (The Find lane's own tests, AttributeSymbolFindBoxTests, went with it.)
/// </summary>
public class AttributeSymbolListTests
{
    private static readonly string[] Choosable = AttributeDefinitionControl.AllSymbolNames;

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

    /// <summary>A window holding the control stretched across it, as the studio's and the Composition Initialization window's drop bars hold it.</summary>
    private static Window Host(FrameworkElement content) => new()
    {
        Content = content,
        Left = -20000, Top = -20000, Width = 1200, Height = 500,
        ShowActivated = false, ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.Manual,
    };

    private static string[] Listed(AttributeDefinitionControl control) =>
        control.SymbolList.Items.Cast<string>().ToArray();

    [Fact]
    public void TheListTakesTheSameRoomOnAlphabeticAndOnGroups_ReachingUpToTheSearchByLane()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(control);
            window.Show();
            try
            {
                Pump();
                Assert.Null(control.FindName("SymbolFindBox"));
                Assert.Null(control.FindName("SymbolFindLabel"));

                double alphabetic = control.SymbolListBorder.ActualHeight;
                control.SymbolSearchMode = ZySymbolSearchMode.Groups;
                Pump();
                Assert.Equal(alphabetic, control.SymbolListBorder.ActualHeight, 1);

                // The list begins 6 below the Search by button, nothing between them.
                double buttonFoot = control.SearchModeToggle.TranslatePoint(new Point(0, control.SearchModeToggle.ActualHeight), control).Y;
                double listTop = control.SymbolListBorder.TranslatePoint(new Point(0, 0), control).Y;
                Assert.Equal(buttonFoot + 6, listTop, 1);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void ALetterTypedOnTheList_GoesIntoTheTiedBox_OrTheSememeBoxWhenNoneIsTied()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(control);
            window.Show();
            try
            {
                Pump();
                Assert.Equal(Choosable, Listed(control));

                void TypeOnList(string text)
                {
                    var args = new TextCompositionEventArgs(Keyboard.PrimaryDevice,
                        new TextComposition(InputManager.Current, control.SymbolList, text))
                    { RoutedEvent = UIElement.PreviewTextInputEvent };
                    control.SymbolList.RaiseEvent(args);
                    Pump();
                }

                // No box tied: the letters go into the Sememe box, which the list then serves.
                TypeOnList("d");
                TypeOnList("o");
                Assert.Equal("do", control.SymbolFilterBox.Text);
                Assert.Equal(Visibility.Visible, control.SymbolBoxHighlight.Visibility);
                Assert.Equal(ZySymbolSearch.Find("do", ZySymbolSearchMode.Alphabetic, Choosable).Names, Listed(control));

                // The atom's Symbol box tied: the letters go there.
                control.AtomSymbolBox.Text = "hypo";
                Pump();
                TypeOnList("d");
                Assert.Equal("hypod", control.AtomSymbolBox.Text);
                Assert.Equal("do", control.SymbolFilterBox.Text);
                Assert.Contains("Hypodorian", Listed(control));
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void TheLineUnderTheSections_RunsTheControlsWholeWidth_AsThickAsTheVerticalLines()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl { ErrorSink = _ => { }, HorizontalAlignment = HorizontalAlignment.Stretch };
            var window = Host(control);
            window.Show();
            try
            {
                Pump();
                var line = control.SectionsFootLine;
                Assert.Equal(0, line.TranslatePoint(new Point(0, 0), control).X, 1);
                Assert.Equal(control.ActualWidth, line.TranslatePoint(new Point(line.ActualWidth, 0), control).X, 1);
                Assert.Equal(control.SearchAtomLine.ActualWidth, line.ActualHeight, 3);

                // The finishing buttons stay where they were: their right edge under the
                // sections' right edge, not at the control's edge.
                var sectionsRight = control.SectionsGrid.TranslatePoint(new Point(control.SectionsGrid.ActualWidth, 0), control).X;
                var buttonsRight = control.CancelButton.TranslatePoint(new Point(control.CancelButton.ActualWidth, 0), control).X;
                Assert.Equal(sectionsRight, buttonsRight, 1);
                Assert.True(control.ActualWidth - sectionsRight > 50, "the window is wider than the sections, so the line reaches past them");
            }
            finally { window.Close(); }
        });
    }
}

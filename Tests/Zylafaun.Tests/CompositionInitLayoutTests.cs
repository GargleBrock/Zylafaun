using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Views;
using TimeSpan = System.TimeSpan;

namespace Zylafaun.Tests;

/// <summary>
/// His three orders of 2026-12-03 on the Composition Initialization window, as far as
/// they are layout: the Idiom button's picture highlights and its border is fixed white
/// (D528 fourth amendment); the idiom editor's controls stand as one centred block with
/// Install and Cancel in a bottom lane and no style-status text (D9 first amendment);
/// the attribute create bar's top lane is not cut off at the right (D531 fifth
/// amendment). The window is opened off screen.
/// </summary>
public class CompositionInitLayoutTests
{
    private static readonly Color Highlight = Color.FromRgb(0x1D, 0xDD, 0xE0);

    private static Color ColorOf(Brush brush) => ((SolidColorBrush)brush).Color;

    [Fact]
    public void TheIdiomButtonsPictureHighlights_WhileTheEditorIsOpen_AndItsBorderStaysWhite()
    {
        RunOnStaThread(() =>
        {
            var dialog = OffScreen();
            dialog.Show();
            try
            {
                Pump();
                // At rest: a white border one unit wide, a white picture.
                Assert.Equal(Colors.White, ColorOf(dialog.IdiomButton.BorderBrush));
                Assert.Equal(new Thickness(1), dialog.IdiomButton.BorderThickness);
                Assert.Equal(Colors.White, ColorOf(dialog.IdiomButtonPicture.Fill));

                // The editor open: the picture in the highlight color, the border white.
                Click(dialog.IdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                Assert.True(dialog.IdiomBar.IsOpen);
                Assert.Equal(Highlight, ColorOf(dialog.IdiomButtonPicture.Fill));
                Assert.Equal(Colors.White, ColorOf(dialog.IdiomButton.BorderBrush));
                Assert.Equal(new Thickness(1), dialog.IdiomButton.BorderThickness);

                // The editor shut by its Cancel: the picture white again.
                Click(dialog.IdiomSpecPanel.CancelIdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(900));
                Assert.False(dialog.IdiomBar.IsOpen);
                Assert.Equal(Colors.White, ColorOf(dialog.IdiomButtonPicture.Fill));
                Assert.Equal(Colors.White, ColorOf(dialog.IdiomButton.BorderBrush));
            }
            finally { dialog.Close(); }
        });
    }

    [Fact]
    public void TheIdiomEditor_IsOneCentredBlock_WithInstallAndCancelInTheBottomLane()
    {
        RunOnStaThread(() =>
        {
            var dialog = OffScreen();
            dialog.Show();
            try
            {
                Pump();
                Click(dialog.IdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                var editor = dialog.IdiomSpecPanel;

                // The block of controls is centred in the editor's width.
                double left = EdgeIn(editor.EditorBlock, editor, right: false);
                double right = editor.ActualWidth - EdgeIn(editor.EditorBlock, editor, right: true);
                Assert.True(left > 40, $"the block should stand away from the left side: {left:0.0}");
                Assert.Equal(left, right, 1.0);

                // The attribute list: three quarters of the 263 it had, its top level
                // with the Name box's.
                Assert.Equal(197, editor.IdiomAttributesList.ActualWidth, 0.5);
                Assert.Equal(TopIn(editor.DefinitionNameTextBox, editor), TopIn(editor.IdiomAttributesList, editor), 0.6);

                // Install and Cancel: side by side under the block, the pair's right
                // end at the attribute list's right edge (D9 second amendment; until
                // then at the editor's right edge).
                double blockBottom = TopIn(editor.EditorBlock, editor) + editor.EditorBlock.ActualHeight;
                Assert.True(TopIn(editor.PlaceButton, editor) >= blockBottom, "Install should stand under the block of controls");
                Assert.Equal(TopIn(editor.PlaceButton, editor), TopIn(editor.CancelIdiomButton, editor), 0.6);
                Assert.True(EdgeIn(editor.PlaceButton, editor, right: true) < EdgeIn(editor.CancelIdiomButton, editor, right: false) + 0.6,
                    "Install should stand to the left of Cancel");
                Assert.Equal(EdgeIn(editor.IdiomAttributesList, editor, right: true),
                    EdgeIn(editor.CancelIdiomButton, editor, right: true), 0.6);

                // Their lane has a background of its own, from side to side of the
                // editor, that is not the background the editor stands on.
                var lane = editor.BottomLaneBackground;
                Assert.Equal(0, EdgeIn(lane, editor, right: false), 0.6);
                Assert.Equal(editor.ActualWidth, EdgeIn(lane, editor, right: true), 0.6);
                Assert.NotEqual(ColorOf(editor.Background), ColorOf(lane.Background));
                Assert.Equal(TopIn(lane, editor) + lane.ActualHeight, editor.ActualHeight, 0.6);

                // The style-status text is gone.
                Assert.Null(editor.FindName("StyleStatusText"));
            }
            finally { dialog.Close(); }
        });
    }

    [Fact]
    public void TheAttributeCreateBarsColumns_AreNotCutOffAtTheRight()
    {
        RunOnStaThread(() =>
        {
            var dialog = OffScreen();
            dialog.Show();
            try
            {
                Pump();
                Click(dialog.AddCompositionAttributeButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                var definer = dialog.AttributeDefiner;
                Assert.True(dialog.AttributesBar.IsOpen);

                // Every section ends inside the control (D531 seventh amendment: the
                // Attribute column at the far left, the Atom section 160 wide; the
                // window widened to 790 for them). Until then the lane across the
                // top had Global and Local out of view to the right (D531 fifth).
                foreach (var part in new FrameworkElement[]
                         { definer.AttributeColumn, definer.NameLane, definer.SymbolLane, definer.ShapeLane, definer.ScopeLane,
                           definer.CentreColumn, definer.AtomListColumn, definer.OkCancelColumn })
                {
                    Assert.True(EdgeIn(part, definer, right: false) >= 0, $"{part.Name} starts left of the control");
                    double rightEdge = EdgeIn(part, definer, right: true);
                    Assert.True(rightEdge <= definer.ActualWidth,
                        $"{part.Name} ends at {rightEdge:0.0}, the control is {definer.ActualWidth:0.0} wide");
                }

                // The Attribute column stands at the far left, its labels above their fields.
                Assert.True(EdgeIn(definer.AttributeColumn, definer, right: true) <= EdgeIn(definer.SymbolList, definer, right: false));
                Assert.True(TopIn(definer.AttributeNameBox, definer) > TopIn(definer.NameLane, definer));
                Assert.Equal(EdgeIn(definer.NameLane, definer, right: false), EdgeIn(definer.AttributeNameBox, definer, right: false), 0.6);
                Assert.Equal(160, definer.CentreColumn.ActualWidth, 0.6);
                Assert.True(definer.LocalAttributeCheck.IsVisible);
                Assert.True(EdgeIn(definer.LocalAttributeCheck, definer, right: true) <= definer.ActualWidth);
            }
            finally { dialog.Close(); }
        });
    }

    private static CompositionDialog OffScreen() => new()
    {
        Left = -20000, Top = -20000,
        ShowActivated = false, ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.Manual,
    };

    private static double EdgeIn(FrameworkElement element, FrameworkElement within, bool right) =>
        element.TranslatePoint(new Point(right ? element.ActualWidth : 0, 0), within).X;

    private static double TopIn(FrameworkElement element, FrameworkElement within) =>
        element.TranslatePoint(new Point(0, 0), within).Y;

    private static void Click(ButtonBase button) =>
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));

    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? error = null;
        var t = new Thread(() => { try { EnsureApplicationResources(); body(); } catch (Exception ex) { error = ex; } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static void Pump(int rounds = 8)
    {
        for (int i = 0; i < rounds; i++)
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

    private static void EnsureApplicationResources()
    {
        var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox", "MenuStyles" })
        {
            var source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute);
            if (app.Resources.MergedDictionaries.Any(d => d.Source == source)) continue;
            try { app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = source }); } catch { }
        }
    }
}

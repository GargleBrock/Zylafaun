using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// The priority list "When a Figure Does Not Fit" on screen (ruling C140, fourth and
/// fifth amendments): every checked row numbered; a click highlights a row; the up and
/// down arrow buttons and keys move it; a row checked again takes the next number; Done
/// is always available and tells the host to close the list. The control is hosted in
/// an off-screen window; a row press is raised as the routed event a real press bubbles as.
/// </summary>
public class PriorityOrderListControlTests
{
    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? error = null;
        var t = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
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

    private static StackPanel Rows(PriorityOrderList list) => (StackPanel)((StackPanel)list.Content).Children[0];
    private static StackPanel Buttons(PriorityOrderList list) => (StackPanel)((StackPanel)list.Content).Children[1];
    private static Button UpButton(PriorityOrderList list) => (Button)Buttons(list).Children[0];
    private static Button DownButton(PriorityOrderList list) => (Button)Buttons(list).Children[1];
    private static Button DoneButton(PriorityOrderList list) => (Button)Buttons(list).Children[2];

    private static Grid RowOf(PriorityOrderList list, string label) =>
        Rows(list).Children.OfType<Grid>().Single(g => g.Children.OfType<TextBlock>().Any(t => t.Text == label));

    private static void ClickRow(PriorityOrderList list, FigureMisfitOption o)
    {
        var words = RowOf(list, Label(o)).Children.OfType<TextBlock>().Last();
        words.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        { RoutedEvent = Mouse.MouseDownEvent });
        Pump();
    }

    private static void ClickCheck(PriorityOrderList list, FigureMisfitOption o)
    {
        var check = RowOf(list, Label(o)).Children.OfType<CheckBox>().Single();
        check.IsChecked = check.IsChecked != true;
        check.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Pump();
    }

    private static void Press(Button button)
    {
        ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();
        Pump();
    }

    private static string Label(FigureMisfitOption o) => FigureMisfitPriority.Options.Single(x => x.Option == o).Label;
    private static int? NumberOf(PriorityOrderList list, FigureMisfitOption o) => list.Order.NumberOf(o.ToString());

    [Fact]
    public void RowsAreAllNumbered_TheArrowsMoveTheHighlightedRow_DoneIsAlwaysAvailable()
    {
        RunOnStaThread(() =>
        {
            int changed = 0, donePressed = 0;
            var list = new PriorityOrderList
            {
                Labels = FigureMisfitPriority.Options.ToDictionary(o => o.Option.ToString(), o => o.Label),
                Order = FigureMisfitPriority.Fresh,
            };
            // The highlight colour from this thread: another test's Application may hold
            // the app-wide one, made on a thread this test cannot touch.
            list.Resources["ZySplitBorderHighlight"] = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Aqua);
            list.OrderChanged += (_, _) => changed++;
            list.DonePressed += (_, _) => donePressed++;
            var window = new Window
            {
                Content = list, Left = -20000, Top = -20000, Width = 700, Height = 400,
                ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None,
            };
            window.Show();
            Pump();
            try
            {
                // Fresh: six rows numbered 1 to 6; no row highlighted, so the arrows are dimmed.
                Assert.Equal(6, Rows(list).Children.Count);
                Assert.Equal(6, NumberOf(list, FigureMisfitOption.AskInAmanuensisMode));
                Assert.False(UpButton(list).IsEnabled);
                Assert.True(DoneButton(list).IsEnabled);

                // A click only highlights: the numbers stay.
                ClickRow(list, FigureMisfitOption.OtherVoicePair);
                Assert.Equal(3, NumberOf(list, FigureMisfitOption.OtherVoicePair));
                Assert.Equal(0, changed);
                Assert.True(UpButton(list).IsEnabled);

                // The up button moves it; the down arrow key moves it back.
                Press(UpButton(list));
                Assert.Equal(2, NumberOf(list, FigureMisfitOption.OtherVoicePair));
                Assert.Equal(3, NumberOf(list, FigureMisfitOption.MoveFigure));
                list.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(list)!, 0, Key.Down)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                Pump();
                Assert.Equal(3, NumberOf(list, FigureMisfitOption.OtherVoicePair));
                Press(DownButton(list));
                Assert.Equal(4, NumberOf(list, FigureMisfitOption.OtherVoicePair));
                Assert.Equal(3, changed);

                // Unchecked: no number, the arrows dimmed for it; checked again: the next number.
                ClickCheck(list, FigureMisfitOption.ForgoFigure);
                Assert.Null(NumberOf(list, FigureMisfitOption.ForgoFigure));
                Assert.Equal(1, NumberOf(list, FigureMisfitOption.MoveFigure));
                Assert.False(UpButton(list).IsEnabled);
                ClickCheck(list, FigureMisfitOption.ForgoFigure);
                Assert.Equal(6, NumberOf(list, FigureMisfitOption.ForgoFigure));
                Assert.True(UpButton(list).IsEnabled);

                // Done: always available; the list unchanged; the host told; no row highlighted.
                var before = list.Order;
                Press(DoneButton(list));
                Assert.Equal(before, list.Order);
                Assert.Equal(1, donePressed);
                Assert.False(UpButton(list).IsEnabled);
                Press(DoneButton(list));
                Assert.Equal(2, donePressed);
            }
            finally { window.Close(); }
        });
    }
}

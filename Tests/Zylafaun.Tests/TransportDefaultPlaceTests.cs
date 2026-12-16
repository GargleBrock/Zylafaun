using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D511 second amendment (his words 2026-12-12: "The transport's auto-positioning should
/// respond to a double-click on the title bar by returning to its default position in the main
/// menu") and third amendment (his words 2026-12-15: "A pinned location on the transport should
/// be removed when the app is closed, and when the app is reopened, the transport only begins
/// in its default position. And rather than a double-click to move it back to the default
/// position, make a single click on the title bar to move it back."). The main window here is
/// wholly transparent (off the screen it could not be: the transport is kept on the screen), and
/// the transport is made and never shown. A new start is played by forgetting the place kept
/// for the run.
/// </summary>
public class TransportDefaultPlaceTests
{
    private static void OnStaThread(Action body)
    {
        Exception? failed = null;
        var thread = new Thread(() =>
        {
            TransportDialogLite.ForgetPlaceOfThisRun();
            try { body(); }
            catch (Exception ex) { failed = ex; }
            finally
            {
                TransportDialogLite.ForgetPlaceOfThisRun();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failed != null) throw new Xunit.Sdk.XunitException(failed.ToString());
    }

    private static void Settle()
        => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static Window MainWindowWithMenu()
    {
        var menu = new Menu { VerticalAlignment = VerticalAlignment.Top };
        foreach (var heading in new[] { "File", "Edit", "Help" }) menu.Items.Add(new MenuItem { Header = heading });
        var window = new Window
        {
            Width = 1200, Height = 600, Left = 40, Top = 40,
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Opacity = 0, IsHitTestVisible = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowInTaskbar = false, ShowActivated = false, Content = menu,
        };
        NameScope.SetNameScope(window, new NameScope());
        window.RegisterName("mainMenuBar", menu);
        window.Show();
        Settle();
        return window;
    }

    private static TransportDialogLite Transport(Window owner)
    {
        var transport = new TransportDialogLite { Owner = owner };
        new WindowInteropHelper(transport).EnsureHandle();   // placed, as at its first showing
        Settle();
        return transport;
    }

    // Within the pixel a place on the screen is rounded to.
    private static void AssertAt((double X, double Y) place, TransportDialogLite transport, Window owner)
    {
        var now = Against(transport, owner);
        Assert.InRange(now.X, place.X - 1, place.X + 1);
        Assert.InRange(now.Y, place.Y - 1, place.Y + 1);
    }

    private static (double X, double Y) Against(TransportDialogLite transport, Window owner)
        => (Math.Round(transport.Left - owner.Left, 1), Math.Round(transport.Top - owner.Top, 1));

    // As his drag would leave it: moved, and the place taken as his.
    private static void DragBy(TransportDialogLite transport, double dx, double dy)
    {
        transport.Left += dx;
        transport.Top += dy;
        transport.TakeCurrentPlaceAsHis();
    }

    [Fact]
    public void The_transport_goes_back_beside_the_menu_and_stays_with_it()
        => OnStaThread(() =>
        {
            var main = MainWindowWithMenu();
            try
            {
                var fresh = Transport(main);                    // nothing kept: the default place
                var defaultPlace = Against(fresh, main);
                DragBy(fresh, 300, 200);
                var his = Against(fresh, main);
                fresh.Close();

                var transport = Transport(main);                // made again in the same run: his place
                AssertAt(his, transport, main);

                transport.ReturnToDefaultPlace();
                AssertAt(defaultPlace, transport, main);

                main.Left += 60;                                // it follows the main window from there
                main.Top += 30;
                transport.OwnerSettled();
                AssertAt(defaultPlace, transport, main);
                transport.Close();

                var next = Transport(main);                     // and opens there the next time
                AssertAt(defaultPlace, next, main);
                next.Close();
            }
            finally { main.Close(); }
        });

    [Fact]
    public void A_pinned_transport_is_unpinned_and_goes_back_too()
        => OnStaThread(() =>
        {
            var main = MainWindowWithMenu();
            try
            {
                var fresh = Transport(main);
                var defaultPlace = Against(fresh, main);
                DragBy(fresh, 250, 150);
                fresh.SetPinned(true);
                fresh.Close();

                var transport = Transport(main);                // made again in the same run: still pinned
                Assert.True(transport.IsPinned);
                Assert.NotEqual(defaultPlace, Against(transport, main));
                transport.ReturnToDefaultPlace();
                Assert.False(transport.IsPinned);
                AssertAt(defaultPlace, transport, main);
                transport.Close();
            }
            finally { main.Close(); }
        });

    [Fact]
    public void The_pin_never_turns_the_default_place_into_a_place_of_his()
        => OnStaThread(() =>
        {
            var main = MainWindowWithMenu();
            try
            {
                var transport = Transport(main);
                var defaultPlace = Against(transport, main);
                transport.SetPinned(true);
                transport.Close();

                main.Left += 70;                                // made again, pinned: its place on the screen
                var next = Transport(main);
                Assert.True(next.IsPinned);
                Assert.NotEqual(defaultPlace, Against(next, main));
                next.SetPinned(false);                          // unpinned: beside the menu
                AssertAt(defaultPlace, next, main);
                next.Close();
            }
            finally { main.Close(); }
        });

    [Fact]
    public void A_new_start_opens_it_unpinned_at_the_default_place()
        => OnStaThread(() =>
        {
            var main = MainWindowWithMenu();
            try
            {
                var transport = Transport(main);
                var defaultPlace = Against(transport, main);
                DragBy(transport, 300, 200);
                transport.SetPinned(true);
                transport.Close();

                TransportDialogLite.ForgetPlaceOfThisRun();    // the program closed and started again
                var next = Transport(main);
                Assert.False(next.IsPinned);
                AssertAt(defaultPlace, next, main);
                next.Close();
            }
            finally { main.Close(); }
        });

    [Fact]
    public void Nothing_of_the_transports_place_is_in_the_settings()
    {
        var kept = typeof(SharedSettings).GetProperties().Select(p => p.Name)
            .Where(name => name.StartsWith("Transport", StringComparison.Ordinal)).ToList();
        Assert.Empty(kept);
    }

    [Fact]
    public void A_press_let_go_where_it_was_is_a_click_and_a_move_is_a_drag()
    {
        Assert.True(DialogLiteWindow.IsClickNotDrag(100, 50, 100, 50));
        Assert.True(DialogLiteWindow.IsClickNotDrag(100, 50, 103, 47));    // a trembling hand
        Assert.False(DialogLiteWindow.IsClickNotDrag(100, 50, 104, 50));
        Assert.False(DialogLiteWindow.IsClickNotDrag(100, 50, 100, 60));
        Assert.False(DialogLiteWindow.IsClickNotDrag(double.NaN, 50, 100, 50));
    }

    [Fact]
    public void Only_the_strip_at_the_top_is_the_title_bar()
        => OnStaThread(() =>
        {
            var main = MainWindowWithMenu();
            try
            {
                var transport = Transport(main);
                transport.ApplyTemplate();
                var whole = (FrameworkElement)System.Windows.Media.VisualTreeHelper.GetChild(transport, 0);
                whole.Measure(new Size(600, 200));
                whole.Arrange(new Rect(whole.DesiredSize));
                Assert.True(whole.ActualHeight > 40);
                Assert.True(transport.IsOnTitleBar(new Point(200, 8)));
                Assert.False(transport.IsOnTitleBar(new Point(200, 25)));   // the row of buttons
                Assert.False(transport.IsOnTitleBar(new Point(200, -1)));
                transport.Close();
            }
            finally { main.Close(); }
        });
}

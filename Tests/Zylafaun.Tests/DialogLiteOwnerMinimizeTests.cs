using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report 2026-11-12: the main window would not minimize while a house dialog (the
    /// transport, or any other) stood open; it minimized only after he had minimized the
    /// dialog. Windows hides a window's owned windows when it minimizes; a DialogLite took
    /// that hiding for its own dismissal and restored and activated its owner. Hidden with its
    /// owner, a dialog now leaves the owner minimized, and comes back with it.
    /// </summary>
    public class DialogLiteOwnerMinimizeTests
    {
        [Fact]
        public void The_owner_minimizes_with_a_house_dialog_open_and_the_dialog_comes_back_with_it()
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                Window? owner = null;
                DialogLiteWindow? dialog = null;
                try
                {
                    owner = new Window
                    {
                        Width = 240, Height = 120, Left = 0, Top = 0,
                        ShowActivated = false, ShowInTaskbar = false, Title = "owner (test)",
                    };
                    owner.Show();
                    dialog = new DialogLiteWindow
                    {
                        DialogTitle = "Test", Width = 200, Height = 100, Left = 20, Top = 20,
                        ShowActivated = false, ShowInTaskbar = false, Owner = owner,
                    };
                    dialog.Style = (Style)dialog.FindResource(typeof(DialogLiteWindow));
                    dialog.Show();
                    Pump();

                    owner.WindowState = WindowState.Minimized;
                    Pump();
                    Pump();
                    Assert.Equal(WindowState.Minimized, owner.WindowState);

                    owner.WindowState = WindowState.Normal;
                    Pump();
                    Assert.True(dialog.IsVisible, "the dialog came back with its owner");
                }
                catch (Exception ex) { error = ex; }
                finally
                {
                    try { dialog?.Close(); } catch { }
                    try { owner?.Close(); } catch { }
                }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        /// <summary>
        /// Runs everything queued so far, down to the idle work: a frame-ending item queued at
        /// the lowest application priority runs after what was queued at that priority before it.
        /// </summary>
        private static void Pump()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }
}

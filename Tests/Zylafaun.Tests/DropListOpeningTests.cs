using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using Xunit;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The house drop list opens on a click and on nothing else (D80 amendment 7,
    /// 2026-11-06, his order "require a click to get them to drop"): the pointer entering
    /// the display box does not drop the list. Opening from code still works.
    /// </summary>
    public class DropListOpeningTests
    {
        [Fact]
        public void ThePointerEnteringTheBox_DoesNotOpenTheList_ButCodeStillCan()
        {
            RunOnStaThread(() =>
            {
                var list = new DropList { Width = 120, Height = 22 };
                list.Items.Add("one");
                list.Items.Add("two");
                var window = new Window
                {
                    Left = -20000, Top = -20000, Width = 200, Height = 100,
                    ShowInTaskbar = false, ShowActivated = false, Content = list,
                };
                window.Show();
                try
                {
                    list.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
                    Assert.False(list.IsDropDownOpen, "the pointer entering the box opened the list");

                    list.OpenAndHoldUntilPointerArrives();
                    Assert.True(list.IsDropDownOpen, "opening from code did not open the list");

                    list.IsDropDownOpen = false;
                    list.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent });
                    list.OpenAndHoldUntilPointerArrives();
                    Assert.True(list.IsDropDownOpen, "a second opening from code did not open the list");
                }
                finally
                {
                    window.Close();
                }
            });
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try { body(); }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}

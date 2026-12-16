using System;
using System.Threading;
using System.Windows;
using Xunit;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D428 (his order 2026-11-02): the keypad's ⊝ stands left of its "?", says what a click
    /// does in his words, and the keypad answers for its own help cards. Read only: a click
    /// would write the switch into his settings.
    /// </summary>
    public class KeypadTooltipsSwitchTests
    {
        [Fact]
        public void The_switch_stands_left_of_the_help_button_and_names_what_a_click_does()
        {
            RunOnStaThread(() =>
            {
                var pad = new KeypadControl();
                var tooltips = (FrameworkElement)pad.FindName("KeypadTooltipsButton");
                var help = (FrameworkElement)pad.FindName("KeypadHelpButton");

                Assert.True(tooltips.Margin.Left + tooltips.Width <= help.Margin.Left);
                Assert.Equal(KeypadControl.TooltipsHidden ? "Turn on tooltips" : "Turn off tooltips", tooltips.ToolTip);
                Assert.Equal(KeypadControl.TooltipsHidden,
                    ((Zylafaun.Views.Help.HelpCard.IHelpCardHost)pad).HelpCardsHidden);
            });
        }

        [Fact]
        public void Every_other_switch_says_Help_cards()
        {
            Assert.Equal("Turn off Help cards", DialogLiteWindow.DisableHelpCardsTooltip);
            Assert.Equal("Turn on Help cards", DialogLiteWindow.EnableHelpCardsTooltip);
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}

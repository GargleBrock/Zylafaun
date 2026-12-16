using System;
using System.IO;
using System.Threading;
using System.Windows.Interop;
using Xunit;
using Zylafaun.Diagnostics;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// 2026-12-07: every message box is written to startup-log.txt with its title and its
    /// text when it comes up, and with how it ended when it closes. Two boxes he met on
    /// 2026-12-05 could not be named afterwards: he did not remember them, and the log held
    /// only the press on their OK button. The boxes here get their window handle without
    /// being shown, so nothing appears on screen.
    /// </summary>
    public class MessageBoxLogTests
    {
        [Fact]
        public void A_message_box_is_written_to_the_log_with_its_title_and_text_and_its_ending()
        {
            string title = "Log check " + Guid.NewGuid().ToString("N");
            RunOnStaThread(() =>
            {
                var box = new MessageBoxLite { Message = "The first line.\r\nThe second line.", Caption = title };
                try { new WindowInteropHelper(box).EnsureHandle(); }
                finally
                {
                    // A message box fades out: its first close starts the fade and is held
                    // back, and the close the fade asks for at its end goes through. The
                    // second call here is that close, without the half second's wait.
                    box.Close();
                    box.Close();
                }
            });

            string log = File.ReadAllText(StartupLogger.LogPath);
            Assert.Contains($"Message box shown: '{title}': The first line. / The second line.", log);
            Assert.Contains($"Message box closed: '{title}': the 'OK' button, the X or a key", log);
        }

        [Fact]
        public void A_long_message_is_cut_at_a_thousand_characters_and_kept_on_one_line()
        {
            string line = MessageBoxLite.OneLine(new string('a', 1500) + "\nend");
            Assert.Equal(1004, line.Length);
            Assert.EndsWith(" ...", line);
            Assert.DoesNotContain("\n", MessageBoxLite.OneLine("one\ntwo\rthree\r\nfour"));
            Assert.Equal("one / two / three / four", MessageBoxLite.OneLine("one\ntwo\rthree\r\nfour"));
            Assert.Equal(string.Empty, MessageBoxLite.OneLine(null));
        }

        /// <summary>
        /// The press record names a button that has no name of its own by its kind and by
        /// what it does or belongs to. "on a button" alone, as the log of 2026-12-05 had it,
        /// could have been a slider's track, a list's arrow, a scroll bar or the window's X.
        /// </summary>
        [Fact]
        public void The_press_record_says_what_a_button_without_a_name_is()
        {
            RunOnStaThread(() =>
            {
                var x = new System.Windows.Controls.Button { Command = DialogLiteWindow.CancelCommand };
                Assert.Equal("a button [the window's X]", DockingActionTrace.Describe(x));

                var track = new System.Windows.Controls.Primitives.RepeatButton();
                Assert.Equal("a button [RepeatButton]", DockingActionTrace.Describe(track));

                var arrow = new System.Windows.Controls.Primitives.ToggleButton { Name = "Arrow", ToolTip = "Opens the list" };
                Assert.Equal("a button ('Opens the list') [ToggleButton Arrow]", DockingActionTrace.Describe(arrow));

                // A button with a name is recorded by its name, as before.
                var named = new System.Windows.Controls.Button { Name = "OkButton" };
                Assert.Equal("button OkButton", DockingActionTrace.Describe(named));
            });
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

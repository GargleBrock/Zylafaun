using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Xunit;
using Zylafaun.Services.Midi;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D411 second and third amendments (his orders 2026-10-28): the window "Voices from the
    /// MIDI file" names the opened file after its title and shows four columns — MIDI channel,
    /// Gen MIDI (the sound number, its name in the tooltip), Instrument (starting with the
    /// file's track name; its text becomes the voice's name and the instrument's name) and Key.
    /// </summary>
    public class ImportedVoicesDialogTests
    {
        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
            }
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

        // Flute: a named track, sound 73 in the file (74 in the General MIDI list).
        private static readonly ImportedVoice Flute =
            new(1, "Flauto 1", 1, "Flauto 1", null, "Flute", 120, 62, 86, true, Program: 73);

        // A LilyPond track named by its staff number, with its sound as the instrument name.
        private static readonly ImportedVoice StaffTwo =
            new(2, "two (english horn)", 2, "two", "english horn", "English Horn", 80, 55, 79, false, Program: 69);

        // Drums on channel 10: no sound number shown.
        private static readonly ImportedVoice Drums =
            new(3, "Drums", 10, null, null, null, 40, 36, 42, false);

        [Fact]
        public void TheTitle_EndsWithTheFileName_AndTheColumns_AreFour()
        {
            RunOnStaThread(() =>
            {
                var dlg = new ImportedVoicesDialog(new[] { Flute, StaffTwo, Drums }, "Symphony 25.mid");
                try
                {
                    Assert.Equal("Voices from the MIDI file: Symphony 25.mid", dlg.DialogTitle);

                    var table = (Grid)dlg.FindName("Table");
                    Assert.Equal(4, table.ColumnDefinitions.Count);
                    var headers = table.Children.OfType<TextBlock>()
                        .Where(t => Grid.GetRow(t) == 0)
                        .OrderBy(Grid.GetColumn)
                        .Select(t => t.Text);
                    Assert.Equal(new[] { "MIDI channel", "Gen MIDI", "Instrument", "Key" }, headers);

                    TextBlock Cell(int row, int column) => table.Children.OfType<TextBlock>()
                        .Single(t => Grid.GetRow(t) == row && Grid.GetColumn(t) == column);
                    Assert.Equal(("74", "Flute"), (Cell(1, 1).Text, Cell(1, 1).ToolTip as string));
                    Assert.Equal(("70", "English Horn"), (Cell(2, 1).Text, Cell(2, 1).ToolTip as string));
                    Assert.Equal(("", null), (Cell(3, 1).Text, Cell(3, 1).ToolTip as string));

                    var boxes = table.Children.OfType<TextBox>().OrderBy(Grid.GetRow).Select(b => b.Text);
                    Assert.Equal(new[] { "Flauto 1", "", "" }, boxes);
                }
                finally { dlg.Close(); }

                var untitled = new ImportedVoicesDialog(new[] { Flute });
                try { Assert.Equal("Voices from the MIDI file", untitled.DialogTitle); }
                finally { untitled.Close(); }
            });
        }

        [Fact]
        public void AVoiceNamedForItsSound_StartsWithThatName()
        {
            // D411 fourth amendment: the file names nothing; the import named the voice for
            // its sound, and the Instrument box starts with that name.
            var horn = new ImportedVoice(5, "French Horn 2", 4, null, null, "French Horn", 30, 55, 72, false,
                Program: 60, NamedFromSound: true);
            Assert.Equal(new[] { "Flauto 1", "French Horn 2", "" },
                ImportedVoicesDialog.StartingInstruments(new[] { Flute, horn, StaffTwo }));
        }

        [Fact]
        public void TwoTracksOfOneName_StartWithANumberAfterTheSecond()
        {
            var second = Flute with { ChannelIndex = 4, MidiChannel = 4 };
            Assert.Equal(new[] { "Flauto 1", "Flauto 1 2", "" },
                ImportedVoicesDialog.StartingInstruments(new[] { Flute, second, StaffTwo }));
        }

        [Fact]
        public void TheGreenCheck_ReturnsEachInstrumentBox_WithItsKey()
        {
            RunOnStaThread(() =>
            {
                var dlg = new ImportedVoicesDialog(new[] { Flute, StaffTwo });
                try
                {
                    var table = (Grid)dlg.FindName("Table");
                    var boxes = table.Children.OfType<TextBox>().OrderBy(Grid.GetRow).ToList();
                    boxes[1].Text = "Corni in G.";
                    typeof(ImportedVoicesDialog).GetMethod("Accept", BindingFlags.NonPublic | BindingFlags.Instance)!
                        .Invoke(dlg, null);

                    Assert.NotNull(dlg.Entries);
                    Assert.Equal(new[] { "Flauto 1", "Corni in G." }, dlg.Entries!.Select(e => e.Instrument));
                    Assert.All(dlg.Entries!, e => Assert.Equal((0, 0), (e.KeyLetter, e.KeyAlteration)));
                }
                finally { dlg.Close(); }
            });
        }
    }
}

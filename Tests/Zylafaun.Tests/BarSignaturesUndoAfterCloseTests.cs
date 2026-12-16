using System;
using System.Linq;
using System.Threading;
using System.Windows;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report 2026-12-09: "Undo after changing the meter doesn't work." He changed the
    /// meter in the bar signatures window (Re-bar), closed the window, and pressed Ctrl+Z. The
    /// score was taken back (the Notation drew it in the old meter), but the roll stops
    /// listening to the window when it closes, and the undo told only the window's listeners
    /// of that moment: nobody, so the roll still showed the new meter. Those listening when
    /// the edit was made are now told of its undo and redo. On the one edit history, so the
    /// class runs beside no other test.
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class BarSignaturesUndoAfterCloseTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private static readonly ZyMeter TwoFour = new(new TimeSignature(2, 4));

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

        /// <summary>Four 4/4 bars, a whole note in each.</summary>
        private static Composition Piece()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4);
            var measures = c.Measures.ToList();
            int[] pitches = { 60, 62, 64, 65 };
            for (int i = 0; i < 4; i++)
                NotePlacement.PlaceNote(measures, c.ChannelCount, (ulong)i * W, pitches[i], new MetricLength(1), 100, 1);
            return c;
        }

        [Fact]
        public void A_meter_change_undone_after_the_window_closed_still_tells_the_roll()
        {
            RunOnStaThread(() =>
            {
                var c = Piece();
                var window = new BarSignaturesWindow();
                int told = 0;
                bool meterChanged = false;
                EventHandler<BarSignaturesEditedEventArgs> roll = (_, e) => { told++; meterChanged = e.MeterChanged; };

                // As the roll does: it listens while the window is open and stops when it closes.
                window.SignaturesEdited += roll;
                window.Closed += (_, _) => window.SignaturesEdited -= roll;
                window.ShowMeasure(c, c.Measures[1], null);

                UndoRedoManager.Instance.Clear();
                try
                {
                    // Bars 2 to 4 re-barred in 2/4, as through the window's Re-bar.
                    var done = MeterRewrite.Apply(c, new MeterRewriteRequest(2, 4, TwoFour, MeterRewriteMode.Rebar),
                        window.RedrawAfterUndoRedo());
                    Assert.True(done.Changed);
                    Assert.Equal(7, c.Measures.Count);

                    window.SignaturesEdited -= roll;
                    window.Close();

                    UndoRedoManager.Instance.Undo();
                    Assert.Equal(4, c.Measures.Count);
                    Assert.Equal(1, told);
                    Assert.True(meterChanged);

                    UndoRedoManager.Instance.Redo();
                    Assert.Equal(7, c.Measures.Count);
                    Assert.Equal(2, told);
                }
                finally { UndoRedoManager.Instance.Clear(); }
            });
        }
    }
}

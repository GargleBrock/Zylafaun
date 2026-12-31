using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D520 eleventh amendment, his order 2026-12-31: "When volume sliders are opened on
    /// multiple channels simultaneously, adjusting one level moves all the others
    /// accordingly." Three voices of two half notes: voice 1 at 100 and 90, voice 2 at 80 and
    /// 60, voice 3 at 40 and 20. A slider is moved by its value, as a drag of its pointer does.
    /// </summary>
    public class VelocityLaneLevelSliderTests
    {
        private const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly int[][] Start = { Array.Empty<int>(), new[] { 100, 90 }, new[] { 80, 60 }, new[] { 40, 20 } };

        [Fact]
        public void With_one_slider_open_a_drag_moves_its_voice_alone()
        {
            InAWindow((bar, c) =>
            {
                Open(bar, 2);
                Move(bar, 2, 10);
                Assert.Equal(new[] { 100, 90, 90, 70, 40, 20 }, All(c));
            });
        }

        [Fact]
        public void With_several_open_a_drag_of_one_moves_every_open_voice_and_its_slider()
        {
            InAWindow((bar, c) =>
            {
                Open(bar, 1);
                Open(bar, 3);
                double other = Slider(bar, 3).Value;
                Move(bar, 1, 12);
                Assert.Equal(new[] { 112, 102, 80, 60, 52, 32 }, All(c));   // voice 2 has no slider open
                Assert.Equal(other + 12 / 127.0, Slider(bar, 3).Value, 6);

                // The other slider then takes them on from there, and back to the start.
                Move(bar, 3, -22);
                Assert.Equal(new[] { 90, 80, 80, 60, 30, 10 }, All(c));
                Move(bar, 1, 10);
                Assert.Equal(new[] { 100, 90, 80, 60, 40, 20 }, All(c));
            });
        }

        [Fact]
        public void All_stop_when_the_first_note_of_any_open_voice_reaches_an_edge()
        {
            InAWindow((bar, c) =>
            {
                Open(bar, 1);
                Open(bar, 2);
                Open(bar, 3);
                Move(bar, 3, 60);   // voice 1 has 27 to go
                Assert.Equal(new[] { 127, 117, 107, 87, 67, 47 }, All(c));
                Assert.Equal((30 + 27) / 127.0, Slider(bar, 3).Value, 6);   // the pointer is held there
                Move(bar, 1, -100);   // voice 3 has 47 to go
                Assert.Equal(new[] { 80, 70, 60, 40, 20, 0 }, All(c));
            });
        }

        [Fact]
        public void A_slider_opened_after_a_drag_moves_on_from_where_its_voice_stands()
        {
            InAWindow((bar, c) =>
            {
                Open(bar, 1);
                Move(bar, 1, 10);
                Open(bar, 2);
                Move(bar, 2, 5);
                Assert.Equal(new[] { 115, 105, 85, 65, 40, 20 }, All(c));
                Move(bar, 1, -15);
                Assert.Equal(new[] { 100, 90, 70, 50, 40, 20 }, All(c));
            });
        }

        [Fact]
        public void A_drag_after_the_wheel_goes_on_from_the_wheels_values()
        {
            InAWindow((bar, c) =>
            {
                Open(bar, 1);
                Open(bar, 2);
                typeof(VelocityAftertouchLane).GetMethod("ApplyProportionalWheel", Priv)!.Invoke(bar, new object[] { 600 });   // five notches, times 1.1
                Assert.Equal(new[] { 110, 99, 88, 66, 40, 20 }, All(c));
                Move(bar, 2, 7);
                Assert.Equal(new[] { 117, 106, 95, 73, 40, 20 }, All(c));
            });
        }

        [Fact]
        public void The_rows_stay_on_screen_is_one_undo_step_for_every_voice()
        {
            InAWindow((bar, c) =>
            {
                Open(bar, 1);
                Open(bar, 2);
                Open(bar, 3);
                Move(bar, 2, 10);
                Open(bar, 2);   // a second Shift+click takes voice 2's slider down
                Move(bar, 1, 5);
                Assert.Equal(new[] { 115, 105, 90, 70, 55, 35 }, All(c));
                typeof(VelocityAftertouchLane).GetMethod("EndChannelVolumeAdjust", Priv)!.Invoke(bar, null);

                UndoRedoManager.Instance.Undo();
                Assert.Equal(new[] { 100, 90, 80, 60, 40, 20 }, All(c));
                Assert.False(UndoRedoManager.Instance.CanUndo);
                UndoRedoManager.Instance.Redo();
                Assert.Equal(new[] { 115, 105, 90, 70, 55, 35 }, All(c));
            });
        }

        /// <summary>What a Shift+click on a voice's circle does.</summary>
        private static void Open(VelocityAftertouchLane bar, int voice)
        {
            typeof(VelocityAftertouchLane).GetMethod("BeginChannelVolumeAdjust", Priv)!
                .Invoke(bar, new object?[] { null, bar.VelocityChannels.Single(v => v.ChannelIndex == voice) });
        }

        private static void Move(VelocityAftertouchLane bar, int voice, int velocities) => Slider(bar, voice).Value += velocities / 127.0;

        private static ZySlider Slider(VelocityAftertouchLane bar, int voice)
        {
            var open = (IEnumerable)typeof(VelocityAftertouchLane).GetField("_openVolumes", Priv)!.GetValue(bar)!;
            object unit = open.Cast<object>().Single(u => (int)u.GetType().GetProperty("ChannelIndex")!.GetValue(u)! == voice);
            return (ZySlider)unit.GetType().GetField("Slider")!.GetValue(unit)!;
        }

        private static int[] All(Composition c) => c.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>()
            .OrderBy(n => n.Channel).ThenBy(n => n.AbsoluteStartTime).Select(n => n.EffectiveVelocity).ToArray();

        private static void InAWindow(Action<VelocityAftertouchLane, Composition> body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    typeof(StreamListTests).GetMethod("EnsureApplicationResources", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null);
                    UndoRedoManager.Instance.Clear();
                    var c = new Composition(surfaceChannelCount: 3, initialMeasureCount: 1);
                    var measures = c.Measures.ToList();
                    for (int voice = 1; voice <= 3; voice++)
                        for (int i = 0; i < 2; i++)
                            NotePlacement.PlaceNote(measures, c.ChannelCount, (ulong)(2 * i) * ChrononTime.CHRONONS_PER_QUARTER_NOTE, 84 - 12 * voice, new MetricLength(2), Start[voice][i], voice);
                    var bar = new VelocityAftertouchLane { IsOpen = true, Composition = c, PixelsPerUnit = 100 };
                    var window = new Window
                    {
                        Left = -4000, Top = -4000, Width = 500, Height = 160, ShowInTaskbar = false, ShowActivated = false,
                        WindowStyle = WindowStyle.None, Content = bar, Background = Brushes.Black
                    };
                    window.Show();
                    try
                    {
                        window.UpdateLayout();
                        body(bar, c);
                    }
                    finally { window.Close(); }
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}

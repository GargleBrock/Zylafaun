using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Shapes;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report 2026-12-07: "the visual muting of channels when another channel is
    /// soloed, often disappears, even though it continues to sound in muted mode." Two
    /// causes, both pinned here: (1) the pass that runs after every full draw of the note
    /// lane set every event back to full strength; (2) a rebuilt Velocity / Aftertouch bar
    /// emptied the composition's solo while playback kept the solo it had read at its start.
    /// Two voices, one bar of 4/4, C4 on voice 1 and C5 on voice 2.
    /// </summary>
    public class SoloDrawingKeptTests
    {
        private const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static Composition Piece()
        {
            var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
            var measures = c.Measures.ToList();
            NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(4), 90, 1);
            NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 72, new MetricLength(4), 90, 2);
            return c;
        }

        [Fact]
        public void The_pass_after_a_full_draw_keeps_the_voices_outside_a_solo_faint()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { 1, 2 } };
                var notes = c.Measures[0].GetAllEvents().OfType<ZyNote>().ToList();
                double faint = (double)typeof(NoteChannelLane).GetField("UnsoloedChannelOpacity", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
                var pass = typeof(NoteChannelLane).GetMethod("ApplyMarkerFocusDim", Priv)!;

                // A change of solo redraws the lane, so the shapes are put down after it.
                (Rectangle Soloed, Rectangle Outside) Shapes(double opacity)
                {
                    lane.NotesCanvas.Children.Clear();
                    var a = new Rectangle { Tag = notes.Single(n => n.Channel == 1), Opacity = opacity };
                    var b = new Rectangle { Tag = notes.Single(n => n.Channel == 2), Opacity = opacity };
                    lane.NotesCanvas.Children.Add(a);
                    lane.NotesCanvas.Children.Add(b);
                    return (a, b);
                }

                c.SetSoloedChannels(new[] { 1 });
                var (soloed, outside) = Shapes(0.5);
                pass.Invoke(lane, null);
                Assert.Equal(1.0, soloed.Opacity);
                Assert.Equal(faint, outside.Opacity);

                // With the solo ended, the same pass returns every voice to full strength.
                c.SetSoloedChannels(Array.Empty<int>());
                (soloed, outside) = Shapes(faint);
                pass.Invoke(lane, null);
                Assert.Equal(1.0, soloed.Opacity);
                Assert.Equal(1.0, outside.Opacity);
            });
        }

        [Fact]
        public void A_velocity_bar_given_the_piece_keeps_its_solo()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                c.SetSoloedChannels(new[] { 2 });

                // A bar built anew for the same piece (a tab shown again, a channel set edited).
                var bar = new VelocityAftertouchLane { Composition = c };

                Assert.Equal(new[] { 2 }, c.SoloedChannelIndices());
                Assert.Equal(new[] { 2 }, bar.SoloChannelIndices.ToArray());
                Assert.True(bar.VelocityChannels.Single(v => v.ChannelIndex == 1).IsDimmedBySolo);
                Assert.False(bar.VelocityChannels.Single(v => v.ChannelIndex == 2).IsDimmedBySolo);
            });
        }

        [Fact]
        public void A_soloed_voice_no_longer_listed_leaves_the_solo()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                c.SetSoloedChannels(new[] { 2, 99 });   // 99 names no channel of the piece
                var bar = new VelocityAftertouchLane { Composition = c };
                Assert.Equal(new[] { 2 }, c.SoloedChannelIndices());
                Assert.Equal(new[] { 2 }, bar.SoloChannelIndices.ToArray());
            });
        }

        [Fact]
        public void Taking_the_solo_again_after_the_piece_lost_it_clears_the_circles()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                c.SetSoloedChannels(new[] { 2 });
                var bar = new VelocityAftertouchLane { Composition = c };
                c.SetSoloedChannels(Array.Empty<int>());   // what opening a piece does
                bar.TakeSoloFromComposition();
                Assert.Empty(bar.SoloChannelIndices);
                Assert.All(bar.VelocityChannels, v => Assert.False(v.IsDimmedBySolo));
            });
        }

        private static void OnUiThread(Action body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    typeof(StreamListTests).GetMethod("EnsureApplicationResources", BindingFlags.Static | BindingFlags.NonPublic)!
                        .Invoke(null, null);
                    UndoRedoManager.Instance.Clear();
                    body();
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

using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D494 (his words 2026-11-11): a time signature changed over bars holding music no longer
    /// cuts or removes notes; it is Erase, Push by X bars, or Re-bar, and a channel the change
    /// does not act on keeps its music where it is in time, re-barred.
    /// </summary>
    public class MeterRewriteTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private static readonly ZyMeter ThreeFour = new(new TimeSignature(3, 4));

        /// <summary>Four 4/4 bars on channels 1 and 2; a whole note in every bar of each: channel 1
        /// C4 D4 E4 F4 (60 62 64 65), channel 2 an octave lower.</summary>
        private static Composition Piece(int channels = 1)
        {
            var c = new Composition(surfaceChannelCount: channels, initialMeasureCount: 4);
            var measures = c.Measures.ToList();
            int[] pitches = { 60, 62, 64, 65 };
            for (int ch = 1; ch <= channels; ch++)
                for (int i = 0; i < 4; i++)
                    NotePlacement.PlaceNote(measures, c.ChannelCount, (ulong)i * W, pitches[i] - 12 * (ch - 1), new MetricLength(1), 100, ch);
            return c;
        }

        private static List<ZyNote> Notes(Composition c, int ch, int pitch) =>
            c.Measures.SelectMany(m => m.GetChannelBar(ch)?.Events ?? Enumerable.Empty<ChannelEvent>())
                .OfType<ZyNote>().Where(n => n.MidiNoteNum == pitch).OrderBy(n => n.AbsoluteStartTime).ToList();

        private static ulong Sum(IEnumerable<ZyNote> notes) => notes.Aggregate(0UL, (a, n) => a + (n.MetricChronons ?? 0UL));

        /// <summary>Every voice bar is covered end to end, with no overlap.</summary>
        private static void AssertBarsFull(Composition c)
        {
            foreach (var m in c.Measures)
                foreach (var bar in m.ChannelBars.OfType<ChannelBar_Voice>())
                {
                    ulong pos = 0;
                    foreach (var e in bar.Events.Where(e => (e.MetricChronons ?? 0) > 0).OrderBy(e => e.StartTime))
                    {
                        Assert.Equal(pos, e.StartTime);
                        pos += e.MetricChronons!.Value;
                    }
                    Assert.Equal(m.Duration, pos);
                }
        }

        [Fact]
        public void Only_bars_holding_music_ask_and_a_span_starts_with_its_voices_holding_music()
        {
            var c = Piece(2);
            Assert.True(MeterRewrite.HoldsMusic(c, 2, 2));
            Assert.True(MeterRewrite.HoldsMusic(c, 2, 2, new[] { 2 }));
            var fresh = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            Assert.False(MeterRewrite.HoldsMusic(fresh, 1, 4));
            Assert.Equal(new[] { 1, 2 }, MeterRewrite.ChannelsWithMusicBetween(c, W, 2 * W));
            Assert.Empty(MeterRewrite.ChannelsWithMusicBetween(fresh, 0, 4 * W));
        }

        [Fact]
        public void Rebar_keeps_every_note_where_it_was_in_time_and_ties_it_over_the_new_bar_lines()
        {
            var c = Piece();
            var r = MeterRewrite.Apply(c, new MeterRewriteRequest(2, 4, ThreeFour, MeterRewriteMode.Rebar));
            Assert.True(r.Changed);
            // Twelve quarters in 3/4: four bars, after bar 1.
            Assert.Equal(5, c.Measures.Count);
            Assert.All(c.Measures.Skip(1), m => Assert.Equal(3 * Q, m.Duration));
            // D4 stands at W as before, 3/4 then a tied quarter.
            var d = Notes(c, 1, 62);
            Assert.Equal(W, d[0].AbsoluteStartTime);
            Assert.Equal(3 * Q, d[0].MetricChronons);
            Assert.Equal(TieFlags.Right, d[0].Tie);
            Assert.Equal(W + 3 * Q, d[1].AbsoluteStartTime);
            Assert.Equal(TieFlags.Left, d[1].Tie);
            Assert.Equal(W, Sum(d));
            // E4 and F4 keep their times and whole lengths.
            Assert.Equal(2 * W, Notes(c, 1, 64)[0].AbsoluteStartTime);
            Assert.Equal(W, Sum(Notes(c, 1, 64)));
            Assert.Equal(3 * W, Notes(c, 1, 65)[0].AbsoluteStartTime);
            Assert.Equal(W, Sum(Notes(c, 1, 65)));
            // Bar 1 untouched.
            Assert.Equal(W, Assert.Single(Notes(c, 1, 60)).MetricChronons);
            AssertBarsFull(c);
        }

        [Fact]
        public void Rebar_completes_its_last_bar_and_what_follows_starts_on_a_bar_line()
        {
            var c = Piece();
            // Bars 2 and 3 (eight quarters) in 3/4: three bars, nine quarters; bar 4 follows a quarter later.
            MeterRewrite.Apply(c, new MeterRewriteRequest(2, 3, ThreeFour, MeterRewriteMode.Rebar));
            Assert.Equal(5, c.Measures.Count);
            Assert.Equal(4 * Q, c.Measures[4].Duration);
            Assert.Equal(c.Measures[4].StartTime, Notes(c, 1, 65)[0].AbsoluteStartTime);
            Assert.Equal(3 * W + Q, Notes(c, 1, 65)[0].AbsoluteStartTime);
            AssertBarsFull(c);
        }

        [Fact]
        public void Erase_empties_the_bars_and_sets_the_new_time_signature()
        {
            var c = Piece();
            MeterRewrite.Apply(c, new MeterRewriteRequest(2, 4, ThreeFour, MeterRewriteMode.Erase));
            Assert.Equal(4, c.Measures.Count);
            Assert.Equal(W, c.Measures[0].Duration);
            Assert.All(c.Measures.Skip(1), m => Assert.Equal(3 * Q, m.Duration));
            Assert.Single(Notes(c, 1, 60));
            Assert.Empty(Notes(c, 1, 62));
            Assert.Empty(Notes(c, 1, 64));
            Assert.Empty(Notes(c, 1, 65));
            Assert.All(c.Measures.Skip(1), m => Assert.IsType<ZyArtifact>(Assert.Single(m.GetChannelBar(1)!.Events)));
            AssertBarsFull(c);
        }

        [Fact]
        public void Erase_on_one_channel_keeps_the_other_channel_where_it_was_in_time()
        {
            var c = Piece(2);
            MeterRewrite.Apply(c, new MeterRewriteRequest(2, 4, ThreeFour, MeterRewriteMode.Erase, Channels: new[] { 1 }));
            // Channel 2's twelve quarters need four bars of 3/4.
            Assert.Equal(5, c.Measures.Count);
            Assert.Empty(Notes(c, 1, 62));
            Assert.Equal(W, Notes(c, 2, 50)[0].AbsoluteStartTime);
            Assert.Equal(W, Sum(Notes(c, 2, 50)));
            Assert.Equal(3 * W, Notes(c, 2, 53)[0].AbsoluteStartTime);
            AssertBarsFull(c);
        }

        [Fact]
        public void Push_puts_new_bars_in_and_the_music_moves_later_with_its_own_time_signature()
        {
            var c = Piece();
            var request = new MeterRewriteRequest(2, 4, ThreeFour, MeterRewriteMode.Push, PushBars: 2, Overflow: PushOverflow.AddBars);
            Assert.True(MeterRewrite.PushRunsPastEnd(c, request));
            MeterRewrite.Apply(c, request);
            Assert.Equal(6, c.Measures.Count);
            Assert.Equal(new[] { 4 * Q, 3 * Q, 3 * Q, 4 * Q, 4 * Q, 4 * Q }, c.Measures.Select(m => m.Duration));
            Assert.Equal(c.Measures[3].StartTime, Assert.Single(Notes(c, 1, 62)).AbsoluteStartTime);
            Assert.Equal(c.Measures[5].StartTime, Assert.Single(Notes(c, 1, 65)).AbsoluteStartTime);
            Assert.IsType<ZyArtifact>(Assert.Single(c.Measures[1].GetChannelBar(1)!.Events));
            AssertBarsFull(c);
        }

        [Fact]
        public void Push_cut_at_the_end_keeps_the_piece_to_its_length()
        {
            var c = Piece();
            MeterRewrite.Apply(c, new MeterRewriteRequest(2, 4, ThreeFour, MeterRewriteMode.Push, PushBars: 2, Overflow: PushOverflow.CutAtEnd));
            Assert.Equal(4, c.Measures.Count);
            Assert.Single(Notes(c, 1, 62));
            Assert.Empty(Notes(c, 1, 64));
            Assert.Empty(Notes(c, 1, 65));
            AssertBarsFull(c);
            // A push carrying nothing past the end does not ask.
            var empty = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4);
            NotePlacement.PlaceNote(empty.Measures.ToList(), empty.ChannelCount, W, 62, new MetricLength(1), 100, 1);
            Assert.False(MeterRewrite.PushRunsPastEnd(empty, new MeterRewriteRequest(2, 4, ThreeFour, MeterRewriteMode.Push, PushBars: 1)));
        }

        [Fact]
        public void Push_on_one_channel_keeps_the_other_where_it_was_in_time()
        {
            var c = Piece(2);
            MeterRewrite.Apply(c, new MeterRewriteRequest(2, 4, ThreeFour, MeterRewriteMode.Push,
                Channels: new[] { 1 }, PushBars: 1, PushAllChannels: false, Overflow: PushOverflow.AddBars));
            // Channel 1's D4 after one new 3/4 bar; channel 2's D3 still at W, tied over the 3/4 bar line.
            Assert.Equal(W + 3 * Q, Assert.Single(Notes(c, 1, 62)).AbsoluteStartTime);
            var d3 = Notes(c, 2, 50);
            Assert.Equal(W, d3[0].AbsoluteStartTime);
            Assert.Equal(TieFlags.Right, d3[0].Tie);
            Assert.Equal(W, Sum(d3));
            AssertBarsFull(c);
        }

        [Fact]
        public void One_undo_takes_the_whole_change_back_and_redo_does_it_again()
        {
            var c = Piece();
            UndoRedoManager.Instance.Clear();
            MeterRewrite.Apply(c, new MeterRewriteRequest(2, 4, ThreeFour, MeterRewriteMode.Rebar));
            Assert.Equal(5, c.Measures.Count);
            Assert.True(UndoRedoManager.Instance.CanUndo);

            UndoRedoManager.Instance.Undo();
            Assert.Equal(4, c.Measures.Count);
            Assert.All(c.Measures, m => Assert.Equal(W, m.Duration));
            Assert.Equal(W, Assert.Single(Notes(c, 1, 62)).MetricChronons);
            Assert.Equal(W, Notes(c, 1, 62)[0].AbsoluteStartTime);

            UndoRedoManager.Instance.Redo();
            Assert.Equal(5, c.Measures.Count);
            Assert.Equal(2, Notes(c, 1, 62).Count);
        }

        // D589 third amendment: each bar's sketch section and the tempo line go with the music.

        private static string Leaves(Composition c) => string.Concat(c.Measures.Select(m => m.SketchLeafId));

        private static int[] Tempos(Composition c) =>
            Enumerable.Range(1, c.Measures.Count).Select(b => (int)System.Math.Round(TempoLine.AtStartOf(c, b))).ToArray();

        /// <summary>Bars A, B, B, C; 60 from the start, 80 over B, 120 over C.</summary>
        private static Composition Sections()
        {
            var c = Piece();
            for (int i = 0; i < 4; i++) c.Measures[i].SketchLeafId = "ABBC"[i].ToString();
            TempoLine.Write(c, 1, 1, 60);
            TempoLine.Write(c, 2, 3, 80);
            TempoLine.Write(c, 4, 4, 120);
            Assert.Equal(new[] { 60, 80, 80, 120 }, Tempos(c));
            return c;
        }

        [Theory]
        [InlineData(MeterRewriteMode.Rebar, "ABBBC", new[] { 60, 80, 80, 80, 120 })]   // eight crotchets: three bars of 3/4
        [InlineData(MeterRewriteMode.Erase, "ABBC", new[] { 60, 80, 80, 120 })]
        [InlineData(MeterRewriteMode.Push, "ABBBBC", new[] { 60, 80, 80, 80, 80, 120 })]
        public void Sections_and_tempos_go_with_the_music_and_one_undo_puts_them_back(MeterRewriteMode mode, string leaves, int[] tempos)
        {
            var c = Sections();
            UndoRedoManager.Instance.Clear();
            MeterRewrite.Apply(c, new MeterRewriteRequest(2, 3, ThreeFour, mode, PushBars: 2, Overflow: PushOverflow.AddBars));
            Assert.Equal(leaves, Leaves(c));
            Assert.Equal(tempos, Tempos(c));

            UndoRedoManager.Instance.Undo();
            Assert.Equal("ABBC", Leaves(c));
            Assert.Equal(new[] { 60, 80, 80, 120 }, Tempos(c));

            UndoRedoManager.Instance.Redo();
            Assert.Equal(leaves, Leaves(c));
            Assert.Equal(tempos, Tempos(c));
        }

        [Fact]
        public void A_push_cut_at_the_end_cuts_the_tempo_line_there()
        {
            var c = Sections();
            MeterRewrite.Apply(c, new MeterRewriteRequest(2, 3, ThreeFour, MeterRewriteMode.Push, PushBars: 1, Overflow: PushOverflow.CutAtEnd));
            Assert.Equal("ABBB", Leaves(c));
            Assert.Equal(new[] { 60, 80, 80, 80 }, Tempos(c));
            Assert.Equal(5, TempoLine.Of(c)!.Domain.End.MeasureNumber);
        }

        [Fact]
        public void A_change_of_tempo_inside_re_barred_music_stays_where_it_was_in_time()
        {
            // 60 to the third crotchet of bar 2, then 90: the sixth crotchet of the piece.
            var c = Piece();
            var domain = new Zylafaun.Models.Curves.MeasureSpanEx(StartPositionEx.Create(1, 1), StartPositionEx.Create(5, 1));
            double Y(double bpm) => Composition.CurveYFromTempoBpm(bpm);
            c.SetFunctionCurve(TempoLine.Channel(c)!.Value, Composition.TempoCurveName, new Zylafaun.Models.Curves.PiecewiseCurve(domain, new[]
            {
                new Zylafaun.Models.Curves.MeteredAnchor(domain.Start, Y(60)),
                new Zylafaun.Models.Curves.MeteredAnchor(StartPositionEx.Create(2, 3), Y(60)),
                new Zylafaun.Models.Curves.MeteredAnchor(StartPositionEx.Create(2, 3), Y(90)),
                new Zylafaun.Models.Curves.MeteredAnchor(domain.End, Y(90)),
            }));
            MeterRewrite.Apply(c, new MeterRewriteRequest(1, 4, ThreeFour, MeterRewriteMode.Rebar));
            Assert.Equal(6, c.Measures.Count);
            // Six crotchets of 3/4 are two bars: the change stands at bar 3.
            Assert.Equal(new[] { 60, 60, 90, 90, 90, 90 }, Tempos(c));
            Assert.Equal(60, TempoLine.JustBefore(c, 3), 3);
            Assert.Equal(4, TempoLine.Of(c)!.Anchors.Count);
        }

        [Fact]
        public void An_undo_leaves_a_bar_to_the_section_made_for_it_since()
        {
            var c = Sections();
            UndoRedoManager.Instance.Clear();
            MeterRewrite.Apply(c, new MeterRewriteRequest(2, 3, ThreeFour, MeterRewriteMode.Rebar));   // A B B B C
            c.Measures[3].SketchLeafId = "D";   // the Sketch gives the fourth bar to another section
            UndoRedoManager.Instance.Undo();
            Assert.Equal("ABBD", Leaves(c));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D384 sixth amendment (his report 2026-11-14: the copy and paste "is losing notes and
    /// misplacing them"). With the copy box set to Degrees — its setting when it appears — a
    /// drop in a piece with no church mode in force threw while counting degrees, after the
    /// drop had already cleared (Overwrite) or shifted (Push) what stood there, so the copy
    /// never arrived. Four bars of 4/4, one voice: C4 D4 E4 F4 in bar 1, G4 whole in bar 3.
    /// </summary>
    public class CopyBoxDropTests
    {
        private const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        private static Composition Piece()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4);
            var measures = c.Measures.ToList();
            int[] pitches = { 60, 62, 64, 65 };
            for (int i = 0; i < 4; i++)
                NotePlacement.PlaceNote(measures, c.ChannelCount, (ulong)i * Q, pitches[i], new MetricLength(4), 90, Ch);
            NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * W, 67, new MetricLength(1), 90, Ch);
            return c;
        }

        private static List<(ulong At, int Pitch)> Notes(Composition c)
            => c.Measures.SelectMany(m => m.GetChannelBar(Ch)!.Events).OfType<ZyNote>()
                .OrderBy(n => n.AbsoluteStartTime).Select(n => (n.AbsoluteStartTime, n.MidiNoteNum)).ToList();

        /// <summary>Copies bar 1's four notes and drops the box at <paramref name="at"/>, <paramref name="offset"/> rows up.</summary>
        private static void CopyBarOneAndDrop(Composition c, ulong at, int offset, bool degrees, bool push)
        {
            var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
            var selection = (SelectedEventSet)typeof(NoteChannelLane).GetField("_selectedEvents", Priv)!.GetValue(lane)!;
            foreach (var n in c.Measures[0].GetChannelBar(Ch)!.Events.OfType<ZyNote>()) selection.Add(n);
            typeof(NoteChannelLane).GetMethod("BeginCopyBox", Priv)!.Invoke(lane, null);
            object box = typeof(NoteChannelLane).GetField("_copyBox", Priv)!.GetValue(lane)!;
            box.GetType().GetField("Start")!.SetValue(box, at);
            box.GetType().GetField("Offset")!.SetValue(box, offset);
            box.GetType().GetField("ByDegrees")!.SetValue(box, degrees);
            typeof(NoteChannelLane).GetMethod("FinishCopyBoxDrop", Priv)!.Invoke(lane, new object[] { push });
        }

        private static void Covered(Composition c)
        {
            string? fault = PianoRollLaneTilingTests.TilingFault(c);
            Assert.True(fault == null, fault);
        }

        [Fact]
        public void Overwrite_set_to_degrees_with_no_scale_declared_writes_the_copy_keeping_semitones()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                CopyBarOneAndDrop(c, at: W, offset: 2, degrees: true, push: false);

                Assert.Equal(new[] { (0UL, 60), (Q, 62), (2 * Q, 64), (3 * Q, 65),
                                     (W, 62), (W + Q, 64), (W + 2 * Q, 66), (W + 3 * Q, 67),
                                     (2 * W, 67) }, Notes(c));
                Covered(c);
            });
        }

        [Fact]
        public void Push_set_to_degrees_with_no_scale_declared_moves_the_rest_and_writes_the_copy()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                CopyBarOneAndDrop(c, at: 2 * W, offset: 0, degrees: true, push: true);

                Assert.Equal(new[] { (0UL, 60), (Q, 62), (2 * Q, 64), (3 * Q, 65),
                                     (2 * W, 60), (2 * W + Q, 62), (2 * W + 2 * Q, 64), (2 * W + 3 * Q, 65),
                                     (3 * W, 67) }, Notes(c));
                Covered(c);
            });
        }

        [Fact]
        public void Under_a_major_key_degrees_are_counted_in_the_keys_own_scale()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                c.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(0, "Major")));   // C major
                // Two rows up puts the lowest note, C4, on D4: one degree. E4 goes to F4, not F sharp.
                CopyBarOneAndDrop(c, at: W, offset: 2, degrees: true, push: false);

                Assert.Equal(new[] { (W, 62), (W + Q, 64), (W + 2 * Q, 65), (W + 3 * Q, 67) },
                    Notes(c).Where(n => n.At >= W && n.At < 2 * W));
            });
        }

        [Fact]
        public void The_degree_scale_is_null_without_a_key_and_seven_steps_under_one()
        {
            var c = Piece();
            var none = PitchContextResolver.Resolve(c, Ch, 0, out _)!;
            if (none.CumulativeSemitones.Length != 7)
                Assert.Null(PitchContextResolver.DegreeScale(c, Ch, 0, none));

            c.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(9, "Minor")));       // A minor
            var keyed = PitchContextResolver.Resolve(c, Ch, 0, out _)!;
            var scale = PitchContextResolver.DegreeScale(c, Ch, 0, keyed);
            Assert.NotNull(scale);
            Assert.Equal(7, scale!.CumulativeSemitones.Length);
            Assert.Null(scale.MutableDegreeIndex);
            Assert.Equal(71, NoteTransposition.TransposeDiatonic(69, 1, scale));          // A up a degree is B
            Assert.Equal(72, NoteTransposition.TransposeDiatonic(71, 1, scale));          // B up a degree is C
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
                    Zylafaun.Services.UndoRedoManager.Instance.Clear();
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

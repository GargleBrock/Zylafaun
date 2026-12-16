using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D399 eleventh amendment (his order 2026-12-14): "The key lane needs the same toggle, start
    /// and end fields, and labels as the meter lane." A key is written over the measures from Start
    /// to End, over the key changes standing inside them; the measures after End keep the key they had.
    /// </summary>
    public class KeySpanTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static readonly KeySignature C = new(0, "Major"), G = new(7, "Major"), D = new(2, "Major"), F = new(5, "Major");

        private static Composition Piece(int staves = 2, int measures = 6)
        {
            var comp = new Composition(surfaceChannelCount: staves, initialMeasureCount: measures);
            UndoRedoManager.Instance.Clear();
            return comp;
        }

        private static void Mark(Composition comp, int channel, int measure, KeySignature key, ulong offset = 0)
            => Assert.NotNull(MarkerPlacement.PlaceMarker(comp.Measures, comp.Measures[measure - 1].StartTime + offset,
                new ZyKeySignature(key, 0, channel), channel));

        private static bool Write(Composition comp, int channel, int measure, KeySignature key,
            int? first = null, int? last = null, bool allStaves = false, ulong offset = 0, bool later = false)
            => BarSignatureEditor.Apply(comp, channel, measure, new BarSignatureEdit(null, true, key, null,
                KeyAllStaves: allStaves, KeyOffset: offset, KeyLaterOnHeldStaves: later, KeyFirst: first, KeyLast: last)).KeyChanged;

        /// <summary>The key each measure begins in on the staff, a major key by its letter, a mode by its name.</summary>
        private static string Keys(Composition comp, int channel)
            => string.Join(" ", comp.Measures.Select(m => KeySpans.KeyAt(comp, channel, m.StartTime) switch
            {
                TonalKeySignature t => "CDEFGAB"[t.Key.TonicLetter].ToString(),
                LetteredModeSignature l => l.LaneName,
                var other => other.ToString(),
            }));

        private static int[] MarkedMeasures(Composition comp, int channel)
            => comp.Measures.Where(m => m.GetChannelBar(channel)!.Events.OfType<ZyKeySignature>().Any())
                .Select(m => m.MeasureNumber).ToArray();

        [Fact]
        public void AKeyFromStartToEnd_ReplacesTheChangesInside_AndTheMeasuresAfterKeepTheirs()
        {
            var comp = Piece();
            Mark(comp, 1, 4, G);
            Assert.True(Write(comp, 1, 3, D, first: 2, last: 5));
            Assert.Equal("C D D D D G", Keys(comp, 1));
            Assert.Equal(new[] { 2, 6 }, MarkedMeasures(comp, 1));
            Assert.Equal("C C C C C C", Keys(comp, 2));
            Assert.Empty(MarkedMeasures(comp, 2));

            UndoRedoManager.Instance.Undo();
            Assert.Equal("C C C G G G", Keys(comp, 1));
            Assert.Equal(new[] { 4 }, MarkedMeasures(comp, 1));
            Assert.False(UndoRedoManager.Instance.CanUndo);   // one step
            UndoRedoManager.Instance.Redo();
            Assert.Equal("C D D D D G", Keys(comp, 1));
            Assert.Equal(new[] { 2, 6 }, MarkedMeasures(comp, 1));

            // The same again writes nothing; to the piece's last measure leaves nothing to keep.
            Assert.False(Write(comp, 1, 3, D, first: 2, last: 5));
            Assert.True(Write(comp, 1, 3, D, first: 2, last: 6));
            Assert.Equal(new[] { 2 }, MarkedMeasures(comp, 1));
        }

        [Fact]
        public void ThisMeasureOnly_ThePieceWithoutAKey_ReturnsToCMajor()
        {
            var comp = Piece();
            Assert.True(Write(comp, 1, 3, D, first: 3, last: 3));
            Assert.Equal("C C D C C C", Keys(comp, 1));
            Assert.Equal(new[] { 3, 4 }, MarkedMeasures(comp, 1));

            // C major itself, where C major stood by default, needs no second marker after it.
            Assert.True(Write(comp, 2, 3, C, first: 3, last: 3));
            Assert.Equal(new[] { 3 }, MarkedMeasures(comp, 2));
        }

        [Fact]
        public void WithoutMeasuresNamed_TheKeyStandsToTheStaffsNextChange()
        {
            var comp = Piece();
            Mark(comp, 1, 5, G);
            Assert.True(Write(comp, 1, 2, D));
            Assert.Equal("C D D D G G", Keys(comp, 1));
            Assert.Equal(new[] { 2, 5 }, MarkedMeasures(comp, 1));

            // A marker that only names the key already standing is no change.
            var again = Piece();
            Mark(again, 1, 4, C);
            Mark(again, 1, 5, G);
            Assert.Equal((1, 4), KeySpans.RunAround(again, 1, 0));
            Assert.True(Write(again, 1, 2, D));
            Assert.Equal("C D D D G G", Keys(again, 1));
        }

        [Fact]
        public void AStaffThatFollowsTheMasterChannel_StillTakesItsLaterChanges()
        {
            foreach (bool named in new[] { true, false })
            {
                var comp = Piece();
                comp.PlaceRootMarker(0, new ZyKeySignature(G));
                comp.PlaceRootMarker(comp.Measures[3].StartTime, new ZyKeySignature(F));
                comp.PlaceRootMarker(comp.Measures[5].StartTime, new ZyKeySignature(C));
                Assert.Equal("G G G F F C", Keys(comp, 1));
                Assert.Equal((4, 5), KeySpans.RunAround(comp, 1, comp.Measures[4].StartTime));

                Assert.True(named ? Write(comp, 1, 2, D, first: 2, last: 2) : Write(comp, 1, 2, D));
                Assert.Equal(named ? "G D G F F C" : "G D D F F C", Keys(comp, 1));
                Assert.Equal("G G G F F C", Keys(comp, 2));
                UndoRedoManager.Instance.Undo();
                Assert.Empty(MarkedMeasures(comp, 1));
                Assert.Equal("G G G F F C", Keys(comp, 1));
            }
        }

        [Fact]
        public void AMode_OverMeasures_GoesOnEveryStaff_AndEachStaffReturnsToItsOwnKey()
        {
            var comp = Piece(staves: 3);
            Mark(comp, 2, 1, G);
            Assert.True(Write(comp, 1, 3, new KeySignature(2, "Dorian"), first: 2, last: 4));
            string dorian = IdiomSignature.FromKey(new KeySignature(2, "Dorian")) is LetteredModeSignature l ? l.LaneName : "";
            Assert.Equal($"C {dorian} {dorian} {dorian} C C", Keys(comp, 1));
            Assert.Equal($"G {dorian} {dorian} {dorian} G G", Keys(comp, 2));
            Assert.Equal($"C {dorian} {dorian} {dorian} C C", Keys(comp, 3));

            // A tonal key that begins before the modal measures and reaches into them goes on every
            // staff; one that ends before them stays on its own.
            Assert.True(Write(comp, 1, 1, F, first: 1, last: 1));
            Assert.Equal($"F {dorian} {dorian} {dorian} C C", Keys(comp, 1));
            Assert.Equal($"G {dorian} {dorian} {dorian} G G", Keys(comp, 2));
            Assert.True(Write(comp, 1, 1, D, first: 1, last: 3));
            Assert.All(new[] { 1, 2, 3 }, ch => Assert.StartsWith($"D D D {dorian} ", Keys(comp, ch)));
            UndoRedoManager.Instance.Undo();
            Assert.Equal($"G {dorian} {dorian} {dorian} G G", Keys(comp, 2));
        }

        [Fact]
        public void BeforeAClickedNote_ToTheEndOfThatMeasure_AHeldStaffWithoutALaterNoteKeepsItsKey()
        {
            var comp = Piece(staves: 3, measures: 3);
            foreach (int ch in new[] { 1, 2, 3 })
            {
                var bar = comp.Measures[1].GetChannelBar(ch)!;
                foreach (var old in bar.Events.ToList()) bar.RemoveEvent(old);
                if (ch == 3) { bar.AddEventDirect(new ZyChord { StartTime = 0, MetricChronons = 4 * Q, Channel = 3 }); continue; }
                bar.AddEventDirect(new ZyChord { StartTime = 0, MetricChronons = (ch == 1 ? 2UL : 3UL) * Q, Channel = ch });
                bar.AddEventDirect(new ZyChord { StartTime = (ch == 1 ? 2UL : 3UL) * Q, MetricChronons = (ch == 1 ? 2UL : 1UL) * Q, Channel = ch });
            }
            ulong bar2 = comp.Measures[1].StartTime, bar3 = comp.Measures[2].StartTime;
            var staves = BarSignatureEditor.PitchedStaves(comp);
            Assert.Equal(new ulong?[] { bar2 + 2 * Q, bar2 + 3 * Q, bar3 },
                KeyChangePoints.Of(comp, bar2 + 2 * Q, staves).Select(p => p.TakesAt));
            Assert.Equal(new ulong?[] { bar2 + 2 * Q, bar2 + 3 * Q, null },
                KeyChangePoints.Of(comp, bar2 + 2 * Q, staves, until: bar3).Select(p => p.TakesAt));
            var held = KeyChangePoints.Held(comp, bar2 + 2 * Q, staves, IdiomSignature.FromKey(D), bar3);
            Assert.Contains("before the end of measure 2.",
                KeyChangePoints.Question(comp, bar2 + 2 * Q, held, IdiomSignature.FromKey(D), "At the note you clicked", bar3));

            Assert.False(Write(comp, 1, 2, D, first: 2, last: 2, allStaves: true, offset: 2 * Q));   // not agreed to
            Assert.True(Write(comp, 1, 2, D, first: 2, last: 2, allStaves: true, offset: 2 * Q, later: true));
            Assert.Equal(IdiomSignature.FromKey(C), KeySpans.KeyAt(comp, 1, bar2 + Q));
            Assert.Equal(IdiomSignature.FromKey(D), KeySpans.KeyAt(comp, 1, bar2 + 2 * Q));
            Assert.Equal(IdiomSignature.FromKey(C), KeySpans.KeyAt(comp, 2, bar2 + 2 * Q));
            Assert.Equal(IdiomSignature.FromKey(D), KeySpans.KeyAt(comp, 2, bar2 + 3 * Q));
            Assert.All(staves, ch => Assert.Equal(IdiomSignature.FromKey(C), KeySpans.KeyAt(comp, ch, bar3)));
            Assert.Empty(MarkedMeasures(comp, 3));
        }

        /// <summary>What the editor's boxes open on: the measures the key standing here stands in.</summary>
        [Fact]
        public void TheRunOfAKey_IsReadFromItsMarkerToItsNextChange()
        {
            var comp = Piece();
            Assert.Equal((1, 6), KeySpans.RunAround(comp, 1, comp.Measures[2].StartTime));
            Mark(comp, 1, 3, G);
            Mark(comp, 1, 5, D, offset: 2 * Q);
            ulong At(int measure) => comp.Measures[measure - 1].StartTime;
            Assert.Equal((1, 2), KeySpans.RunAround(comp, 1, At(1)));
            Assert.Equal((3, 5), KeySpans.RunAround(comp, 1, At(4)));      // D comes inside measure 5
            Assert.Equal((3, 5), KeySpans.RunAround(comp, 1, At(5)));
            Assert.Equal((5, 6), KeySpans.RunAround(comp, 1, At(5) + 2 * Q));
            Assert.Equal((1, 6), KeySpans.RunAround(comp, 2, At(4)));
        }
    }
}

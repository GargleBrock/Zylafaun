using System;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.ViewModels;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His order 2026-12-13 ("Yes, correct that"): a marker deleted in the marker lane, a key
    /// changed there with the Edit button and a marker placed with the keypad are each one step
    /// that Ctrl+Z takes back and Ctrl+Shift+Z makes again.
    /// </summary>
    public class MarkerEditsTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private static readonly IdiomSignature Dorian = IdiomSignature.FromKey(new KeySignature(2, "Dorian"));

        /// <summary>Three voices, two bars: halves on every staff, but the third holds a whole note in bar 1.</summary>
        private static Composition Piece()
        {
            UndoRedoManager.Instance.Clear();
            var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: 2);
            foreach (int ch in new[] { 1, 2, 3 })
            {
                var bar = comp.Measures[0].GetChannelBar(ch)!;
                bar.AddEvent(new ZyNote(0UL, (ch == 3 ? 4UL : 2UL) * Q, 60 + ch, channel: ch), comp);
                if (ch != 3) bar.AddEvent(new ZyNote(2 * Q, 2 * Q, 64 + ch, channel: ch), comp);
                comp.Measures[1].GetChannelBar(ch)!.AddEvent(new ZyNote(0UL, 4 * Q, 62 + ch, channel: ch), comp);
            }
            return comp;
        }

        private static ulong[] KeysOn(Composition comp, int channel)
            => comp.Measures.SelectMany(m => m.GetChannelBar(channel)!.Events.OfType<ZyKeySignature>())
                .Select(k => k.AbsoluteStartTime).ToArray();

        [Fact]
        public void AClefDeleted_ComesBackWithUndo_WhereItStood_AndGoesAgainWithRedo()
        {
            var comp = Piece();
            var clef = new ZyClef { Clef = ClefType.AltoC };
            MarkerPlacement.PlaceMarker(comp.Measures, 4 * Q + Q, clef, 2);
            comp.MarkSaved();
            int told = 0;

            Assert.Equal(1, MarkerEdits.Delete(comp, comp.Measures, comp, clef, () => told++));
            Assert.False(MarkerEdits.Stands(comp.Measures, clef));
            Assert.True(comp.HasUnsavedChanges);

            comp.MarkSaved();
            UndoRedoManager.Instance.Undo();
            Assert.Same(clef, Assert.Single(comp.Measures[1].GetChannelBar(2)!.Events.OfType<ZyClef>()));
            Assert.Equal((Q, 5 * Q, 2), (clef.StartTime, clef.AbsoluteStartTime, clef.Channel));
            Assert.True(comp.HasUnsavedChanges);

            UndoRedoManager.Instance.Redo();
            Assert.False(MarkerEdits.Stands(comp.Measures, clef));
            Assert.Equal(2, told);
            Assert.Equal(1, comp.Measures[1].GetChannelBar(2)!.Events.Count);
        }

        /// <summary>A mode put before the note on beat 3, the third staff taking it at bar 2: deleted
        /// on any one of the staves, the later one included, it goes from all three, and one undo
        /// brings the three back.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        public void AModeDeletedOnOneStaff_GoesFromAll_TheStaffThatTookItLaterToo(int channel)
        {
            var comp = Piece();
            Assert.True(BarSignatureEditor.Apply(comp, 1, 1, new BarSignatureEdit(null, true, new KeySignature(2, "Dorian"), null,
                KeyOffset: 2 * Q, KeyLaterOnHeldStaves: true)).KeyChanged);
            Assert.Equal((2 * Q, 2 * Q, 4 * Q), (KeysOn(comp, 1).Single(), KeysOn(comp, 2).Single(), KeysOn(comp, 3).Single()));

            var marker = comp.ChannelKeySignatureAt(channel, 4 * Q)!;
            Assert.Equal(3, MarkerEdits.Delete(comp, comp.Measures, comp, marker, null));
            Assert.All(new[] { 1, 2, 3 }, ch => Assert.Empty(KeysOn(comp, ch)));

            UndoRedoManager.Instance.Undo();
            Assert.Equal((2 * Q, 2 * Q, 4 * Q), (KeysOn(comp, 1).Single(), KeysOn(comp, 2).Single(), KeysOn(comp, 3).Single()));
        }

        [Fact]
        public void AKeyChangedToAMode_GoesOnEveryStaff_LaterOnTheOneHoldingANote_AndUndoTakesItAllBack()
        {
            var comp = Piece();
            var major = IdiomSignature.FromKey(new KeySignature(7, "Major"));
            var marker = new ZyKeySignature(major, 0, 1);
            MarkerPlacement.PlaceMarker(comp.Measures, 2 * Q, marker, 1);

            // A tonal key changed to another stays on its staff: nobody is asked.
            Assert.Empty(MarkerEdits.StavesTakingItLater(comp, marker, IdiomSignature.FromKey(new KeySignature(2, "Major"))));
            Assert.Equal(new[] { new StaffKeyPoint(3, 4 * Q) }, MarkerEdits.StavesTakingItLater(comp, marker, Dorian).ToArray());

            int changes = 0;
            using (var relay = new CompositionChangeRelay(comp.Measures, comp))
            {
                relay.ContentChanged += (_, _) => changes++;
                Assert.Equal(2, MarkerEdits.ChangeKey(comp, comp, marker, Dorian, null));
            }
            Assert.True(changes > 0);
            Assert.All(new[] { 1, 2, 3 }, ch => Assert.Equal(Dorian, comp.ChannelKeySignatureAt(ch, 4 * Q)!.Signature));
            Assert.Equal(4 * Q, KeysOn(comp, 3).Single());

            // Changed on the staff that took it later: all three change, none is added.
            var phrygian = IdiomSignature.FromKey(new KeySignature(4, "Phrygian"));
            Assert.Equal(2, MarkerEdits.ChangeKey(comp, comp, comp.ChannelKeySignatureAt(3, 4 * Q)!, phrygian, null));
            Assert.All(new[] { 1, 2, 3 }, ch => Assert.Equal(phrygian,
                Assert.Single(comp.Measures.SelectMany(m => m.GetChannelBar(ch)!.Events.OfType<ZyKeySignature>())).Signature));

            UndoRedoManager.Instance.Undo();
            UndoRedoManager.Instance.Undo();
            Assert.Equal(major, marker.Signature);
            Assert.Empty(KeysOn(comp, 2));
            Assert.Empty(KeysOn(comp, 3));
        }

        /// <summary>The Notation is drawn again when a key is changed in place, its undo included: no
        /// bar announces it, so the marker does.</summary>
        [Fact]
        public void AKeyChangedInPlace_IsAnnouncedToTheNotation()
        {
            var comp = Piece();
            var marker = new ZyKeySignature(new KeySignature(7, "Major"), 0, 1);
            MarkerPlacement.PlaceMarker(comp.Measures, 0, marker, 1);
            int changes = 0;
            using var relay = new CompositionChangeRelay(comp.Measures, comp);
            relay.ContentChanged += (_, _) => changes++;
            MarkerEdits.ChangeKey(comp, comp, marker, IdiomSignature.FromKey(new KeySignature(2, "Major")), null);
            Assert.True(changes > 0);
            changes = 0;
            UndoRedoManager.Instance.Undo();
            Assert.True(changes > 0);
        }

        [Fact]
        public void AMarkerPlacedWithTheKeypad_IsTakenOutByUndo_AndPutBackByRedo() => OnSta(() =>
        {
            var comp = Piece();
            var vm = new PianoRollViewModel { Composition = comp, ArmedMarkerKind = MarkerKind.Pedal };
            int drawn = 0;
            vm.MarkersChanged += (_, _) => drawn++;
            vm.PlaceChannelMarkerAt(2, 5 * Q);
            var bar = comp.Measures[1].GetChannelBar(2)!;
            var pedal = Assert.Single(bar.Events.OfType<ZyPedal>());
            Assert.Equal(1, drawn);

            UndoRedoManager.Instance.Undo();
            Assert.Empty(bar.Events.OfType<ZyPedal>());
            Assert.Equal(2, drawn);
            UndoRedoManager.Instance.Redo();
            Assert.Same(pedal, Assert.Single(bar.Events.OfType<ZyPedal>()));
        });

        /// <summary>
        /// D550 first amendment, his words 2026-12-14: "Yellow marker triangles are reserved for
        /// edit spans. Context markers, which include clef, key signature, and time signature,
        /// are bright green." The section start keeps its sky blue (D551).
        /// </summary>
        [Fact]
        public void ContextMarkersAreBrightGreen_YellowStaysWithTheEditSpan() => OnSta(() =>
        {
            static System.Windows.Media.Color Of(System.Windows.Media.Brush b) => ((System.Windows.Media.SolidColorBrush)b).Color;
            var green = System.Windows.Media.Color.FromRgb(0x00, 0xFF, 0x00);
            foreach (var kind in Enum.GetValues<MarkerKind>())
                Assert.Equal(green, Of(Views.PianoRollView.MarkerLaneBrush(MarkerFactory.Create(kind, 0UL, 1))));

            Assert.Equal(System.Windows.Media.Color.FromRgb(0x56, 0xB6, 0xE8), Of(Views.PianoRollView.MarkerLaneBrush(new ZySectionStart())));
            Assert.Equal(System.Windows.Media.Color.FromRgb(0xE0, 0xA0, 0x00), Of(Views.PianoRollView._editSpanMarker));
        });

        /// <summary>The view-model builds the keypad's text elements, which WPF makes on an STA thread only.</summary>
        private static void OnSta(Action body)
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

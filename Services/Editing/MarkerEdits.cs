using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The changes made to markers by hand outside the signatures editor, each one undo step in
    /// the one edit history: a marker deleted in the marker lane, a key changed there with the
    /// Edit button, a marker placed with the keypad. Until 2026-12-13 none of the three was
    /// recorded, and Ctrl+Z took back the edit before it instead (his order that day: "Yes,
    /// correct that").
    /// <para>
    /// A marker is never copied: the same object is taken out of its bar and put back, as the note
    /// edits' own snapshots carry it (<see cref="ChannelEditSnapshot"/>).
    /// </para>
    /// </summary>
    public static class MarkerEdits
    {
        private readonly record struct Place(int MeasureNumber, int Channel, ulong StartTime, ulong AbsoluteStartTime);

        /// <summary>True while the marker stands in one of the measures.</summary>
        public static bool Stands(IReadOnlyList<Measure> measures, ChronLine marker) => BarHolding(measures, marker) != null;

        private static ChannelBar? BarHolding(IReadOnlyList<Measure> measures, ChronLine marker)
        {
            if (marker.OwningBar is not { } bar) return null;
            foreach (var measure in measures)
                if (ReferenceEquals(measure.GetChannelBar(bar.ChannelIndex), bar)) return bar;
            return null;
        }

        /// <summary>
        /// Deletes the marker; a mode's marker goes from every staff of a composition with it (D408
        /// seventh amendment), from a staff that took the mode later at its next note or rest too
        /// (D399 eighth amendment). One undo step. Returns how many markers went.
        /// </summary>
        /// <param name="document">The composition or the asset's workspace, as the note edits record it.</param>
        /// <param name="measures">The document's own list of measures, read again at an undo.</param>
        /// <param name="composition">The composition, or null for an asset.</param>
        /// <param name="afterUndoRedo">Run after an undo and after a redo, to draw the markers again.</param>
        public static int Delete(object document, IReadOnlyList<Measure> measures, Composition? composition,
            ChronLine marker, Action? afterUndoRedo)
        {
            var going = new List<ChronLine> { marker };
            if (composition != null && marker is ZyKeySignature { Signature: LetteredModeSignature } mode)
                going.AddRange(ModalStaves.SameChangeOnOtherStaves(composition, mode));

            var undo = new List<Action>();
            var redo = new List<Action>();
            foreach (var m in going)
            {
                if (BarHolding(measures, m) is not { } bar) continue;
                var place = PlaceOf(m, bar);
                if (!bar.RemoveEvent(m)) continue;
                undo.Add(() => PutBack(measures, m, place));
                redo.Add(() => TakeOut(measures, m));
            }
            Record("Delete marker", document, composition, undo, redo, afterUndoRedo);
            return undo.Count;
        }

        /// <summary>Records a marker just placed by hand, so that an undo takes it out again.</summary>
        public static void RecordPlaced(object document, IReadOnlyList<Measure> measures, Composition? composition,
            ChronLine marker, Action? afterUndoRedo)
        {
            if (BarHolding(measures, marker) is not { } bar) return;
            var place = PlaceOf(marker, bar);
            Record("Place marker", document, composition,
                new List<Action> { () => TakeOut(measures, marker) },
                new List<Action> { () => PutBack(measures, marker, place) },
                afterUndoRedo);
        }

        /// <summary>
        /// The staves that would take <paramref name="signature"/> later than the marker stands, were
        /// the marker's key changed to it: the key goes on every staff, and those are in the middle
        /// of a note or a rest there. Empty when the key stays on the marker's own staff.
        /// </summary>
        public static IReadOnlyList<StaffKeyPoint> StavesTakingItLater(
            Composition composition, ZyKeySignature marker, IdiomSignature signature)
            => GoesOnEveryStaff(composition, marker, signature)
                ? KeyChangePoints.Held(composition, marker.AbsoluteStartTime,
                    StavesWithoutTheChange(composition, marker, ModalStaves.SameChangeOnOtherStaves(composition, marker)), signature)
                : Array.Empty<StaffKeyPoint>();

        /// <summary>The mode that stands by an attribute where the marker's key is about to be changed
        /// to <paramref name="signature"/>, and what is asked about it; null when none does (D592
        /// second amendment).</summary>
        public static KeyMeetsMode? ModeMet(Composition composition, ZyKeySignature marker, IdiomSignature signature)
            => KeyMeetsMode.InScore(composition,
                GoesOnEveryStaff(composition, marker, signature) ? ModalStaves.PitchedStaves(composition) : new[] { marker.Channel },
                marker.AbsoluteStartTime, null, signature);

        /// <summary>
        /// Changes the marker's key. In a composition a mode, or a key set where the staves stand in
        /// one, goes on every pitched staff (D408 seventh amendment): the markers of the same change
        /// on the other staves take it, and a staff holding none gets one, at its next note or rest
        /// when it is in the middle of one. One undo step. Returns how many other staves changed.
        /// </summary>
        /// <param name="overMode">The mode the user was told of and sets the key over
        /// (<see cref="ModeMet"/>); part of the same undo step.</param>
        public static int ChangeKey(object document, Composition? composition, ZyKeySignature marker,
            IdiomSignature signature, Action? afterUndoRedo, KeyMeetsMode? overMode = null)
        {
            var undo = new List<Action>();
            var redo = new List<Action>();
            void Change(ZyKeySignature key)
            {
                var old = key.Signature;
                if (Equals(old, signature)) return;
                key.Signature = signature;
                undo.Add(() => key.Signature = old);
                redo.Add(() => key.Signature = signature);
            }

            int others = 0;
            if (composition != null && GoesOnEveryStaff(composition, marker, signature))
            {
                var same = ModalStaves.SameChangeOnOtherStaves(composition, marker);
                var points = KeyChangePoints.Of(composition, marker.AbsoluteStartTime,
                    StavesWithoutTheChange(composition, marker, same));
                int before = undo.Count;
                foreach (var key in same) Change(key);
                foreach (var (channel, takesAt) in points)
                {
                    if (takesAt is not ulong at) continue;
                    if (KeyChangePoints.KeyMarkerAt(composition, channel, at) is { } standing)
                    {
                        Change(standing);
                        continue;
                    }
                    if (Equals(KeyChangePoints.InForce(composition, channel, at)?.Signature, signature)) continue;
                    var placed = new ZyKeySignature(signature, 0, channel);
                    if (MarkerPlacement.PlaceMarker(composition.Measures, at, placed, channel) == null
                        || BarHolding(composition.Measures, placed) is not { } bar) continue;
                    var place = PlaceOf(placed, bar);
                    undo.Add(() => TakeOut(composition.Measures, placed));
                    redo.Add(() => PutBack(composition.Measures, placed, place));
                }
                others = undo.Count - before;
            }
            Change(marker);
            overMode?.Approve(undo, redo);
            Record("Change key signature", document, composition, undo, redo, afterUndoRedo);
            return others;
        }

        private static bool GoesOnEveryStaff(Composition composition, ZyKeySignature marker, IdiomSignature signature)
            => ModalStaves.KeyGoesOnEveryStaff(composition, marker.AbsoluteStartTime, signature, except: marker.Channel);

        private static IEnumerable<int> StavesWithoutTheChange(
            Composition composition, ZyKeySignature marker, IReadOnlyList<ZyKeySignature> same)
            => ModalStaves.PitchedStaves(composition)
                .Where(ch => ch != marker.Channel && same.All(k => k.Channel != ch))
                .ToList();

        private static Place PlaceOf(ChronLine marker, ChannelBar bar)
            => new(bar.MeasureNumber, bar.ChannelIndex, marker.StartTime, marker.AbsoluteStartTime);

        private static void TakeOut(IReadOnlyList<Measure> measures, ChronLine marker)
            => BarHolding(measures, marker)?.RemoveEvent(marker);

        private static void PutBack(IReadOnlyList<Measure> measures, ChronLine marker, Place place)
        {
            if (Stands(measures, marker)) return;
            var bar = measures.FirstOrDefault(m => m.MeasureNumber == place.MeasureNumber)?.GetChannelBar(place.Channel);
            if (bar == null) return;
            marker.StartTime = place.StartTime;
            marker.AbsoluteStartTime = place.AbsoluteStartTime;
            bar.AddEvent(marker);
        }

        /// <summary>Records one step, the undo run backwards; a composition is marked as changed by
        /// the edit, by its undo and by its redo. Nothing is recorded when nothing changed.</summary>
        internal static void Record(string description, object document, Composition? composition,
            List<Action> undo, List<Action> redo, Action? afterUndoRedo)
        {
            if (undo.Count == 0) return;
            composition?.NoteMarkersChanged();
            EditHistory.EnterDocument(document);
            void Run(IEnumerable<Action> steps)
            {
                if (!EditHistory.IsCurrentDocument(document)) return;
                foreach (var step in steps) step();
                composition?.NoteMarkersChanged();
                afterUndoRedo?.Invoke();
            }
            var backwards = undo.AsEnumerable().Reverse().ToList();
            UndoRedoManager.Instance.Push(description, undo: () => Run(backwards), redo: () => Run(redo));
        }
    }
}

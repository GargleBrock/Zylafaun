using System;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>
    /// A COPY of a span, frozen in the state it stood in at the moment it was
    /// dropped into the span sequence (his order 2026-08-12, D156; the strip was
    /// the "assembly lane" until D190 named it): "the button
    /// is attached to an object that holds a copy of the span in the state that
    /// it was in when it was dropped. So when the user changes those buttons on
    /// the span staff control, it doesn't affect the ones that have been
    /// dropped."
    ///
    /// So this object does NOT read the spans staff and is not read by it.
    /// Reloading a row, applying a 12-tone composition set, clearing the spans
    /// staff, or switching the row's transformation all leave every copy in the
    /// lane exactly as it was.
    ///
    /// THE ONE EXCEPTION, and it is his: while the copy's button is SELECTED in
    /// the lane, clicking that same span's left/right reading-order arrows above
    /// the spans staff sets this copy's own reading order too — see
    /// <see cref="WithReadingOrder"/>. Nothing else on the staff reaches it.
    /// </summary>
    /// <param name="Span">The span marker this is a copy of.</param>
    /// <param name="BasePitches">
    /// The span's notes in its OWN forward order, under the row transformation
    /// that was in force when it was dragged. <see cref="Pitches"/> reads them
    /// backward when <see cref="IsReversed"/> is set, so the reading order can
    /// be flipped without losing which order is the span's own.
    /// </param>
    /// <param name="IsReversed">
    /// The span's direction of flow: false = its own order (the right arrow on
    /// the spans staff), true = reversed (the left arrow).
    /// </param>
    /// <param name="RowIsReversed">
    /// The ROW transformation in force when this was dragged: false = the row's
    /// own order (the row display's right arrow), true = reversed (its left).
    /// </param>
    /// <param name="RowIsInverted">
    /// The other half of that transformation: false = the row's own intervals
    /// (the up arrow), true = inverted (the down arrow).
    /// </param>
    public sealed record DroppedSpanCopy(
        RowMarker Span,
        ImmutableArray<int> BasePitches,
        bool IsReversed,
        bool RowIsReversed,
        bool RowIsInverted)
    {
        /// <summary>
        /// The copy's notes in the order it now reads them — its own order, or
        /// that order backward when the flow is reversed.
        /// </summary>
        public ImmutableArray<int> Pitches
            => IsReversed ? BasePitches.Reverse().ToImmutableArray() : BasePitches;

        /// <summary>
        /// The two arrow characters naming the ROW transformation this copy was
        /// taken under: the horizontal arrow the reading order (→ the row's own,
        /// ← reversed), the vertical arrow the intervals (↑ the row's own, ↓
        /// inverted). The same pair a dropped row's button carries (D154).
        /// </summary>
        public string RowTransformArrows
            => (RowIsReversed ? "←" : "→") + (RowIsInverted ? "↓" : "↑");

        /// <summary>
        /// The one arrow character naming THIS SPAN's direction of flow: → its
        /// own order, ← reversed.
        /// </summary>
        public string FlowArrow => IsReversed ? "←" : "→";

        /// <summary>
        /// This copy read in the given direction. Returns the same object when
        /// the direction is already that, so a caller can assign the result
        /// unconditionally without a needless redraw.
        /// </summary>
        public DroppedSpanCopy WithReadingOrder(bool reversed)
            => reversed == IsReversed ? this : this with { IsReversed = reversed };

        /// <summary>
        /// Takes a copy from a span as the spans staff had just drawn it: the
        /// pitches handed over by the drag are in the order they were SHOWN, so
        /// a reversed span's are already backward and are turned round here to
        /// recover the span's own forward order.
        /// </summary>
        public static DroppedSpanCopy FromDraggedSpan(RowMarker span,
            System.Collections.Generic.IReadOnlyList<int> shownPitches, bool isReversed,
            bool rowIsReversed, bool rowIsInverted)
        {
            if (span == null) throw new ArgumentNullException(nameof(span));
            var shown = (shownPitches ?? Array.Empty<int>()).ToImmutableArray();
            var forward = isReversed ? shown.Reverse().ToImmutableArray() : shown;
            return new DroppedSpanCopy(span, forward, isReversed, rowIsReversed, rowIsInverted);
        }
    }
}

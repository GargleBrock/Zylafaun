using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The Tone row atonality tab's UPPER staff: the whole tone row written as
    /// quarter notes on a treble staff, one per order position, evenly spaced
    /// across the control, with the row's POINT markers standing over the notes
    /// they name.
    ///
    /// A point marker is drawn as a small filled triangle above the staff at
    /// its note's horizontal center — the house teal while it is the
    /// highlighted one, the house passive outline gray otherwise. Clicking a
    /// triangle highlights that marker and raises
    /// <see cref="SelectedPointMarkerChanged"/>; the tab's text field beside
    /// this staff shows the highlighted marker's name. Clicking away from every
    /// triangle clears the highlight.
    ///
    /// Only ONE point marker may stand on a note (ruling D98, 2026-08-03), so a
    /// triangle never has to be told apart from another on the same position.
    /// Span markers are not drawn here — they are the lower staff's subject.
    /// </summary>
    public class SeriesQuarterNoteStaffControl : FrameworkElement
    {
        /// <summary>Where the G clef is drawn from, in pixels from the left edge.</summary>
        private const double ClefLeft = 4.0;

        /// <summary>The point-marker triangle's half-width, in staff spaces.</summary>
        private const double MarkerHalfWidthSpaces = 0.45;

        /// <summary>
        /// The band under the staff frame, inside the black rectangle, where a
        /// clicked point marker's name shows centered below the staff (his
        /// order 2026-08-05 — it replaced a text box that stood to the staff's
        /// right). The control's height must include it: the staff frame takes
        /// what is left above.
        /// </summary>
        private const double NameRegionHeight = 16.0;

        private const double MarkerNameFontSize = 10.0;

        private static readonly Typeface MarkerNameTypeface =
            new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        /// <summary>
        /// A column of buttons in a lane at this control's own LEFT edge (his
        /// order 2026-08-10, D128, which gave the lane four arrows). Reduced
        /// to TWO buttons on his order of 2026-08-17, "for consistency" with
        /// the spans staff's single flipping arrow: one button flips between
        /// "→" and "←" (reading order), the other between "↑" and "↓"
        /// (intervals). Each shows the row's CURRENT state, a click flips
        /// both the state and the button's own face, and ONLY the reversing
        /// states ("←", "↓") draw highlighted — the default faces ("→", "↑")
        /// stay the plain glyph color.
        ///
        /// The staff itself — clef, note spacing, every note position — is UNCHANGED:
        /// <see cref="Geometry"/> still computes <c>step</c> from this control's own
        /// unchanged width, and only shifts where the result is DRAWN. The rectangle
        /// simply grows by <see cref="ButtonLaneWidth"/> to hold the lane, and since
        /// the spans display's own left margin has been bound to this control's
        /// published <see cref="BackdropWidth"/> since D122, that growth is already
        /// what "shortens the span staff display" — nothing changes on the spans side.
        ///
        /// 21px — literally midway between the spans control's 14px buttons (D125)
        /// and the house OneShotIconButton's 28px, "mid-sized... between" the two
        /// (mine to size; he asked for the range, not the number).
        /// </summary>
        private const double ButtonSize = 21.0;

        private const double ButtonVerticalGap = 3.0;
        private const double ButtonLanePadding = 6.0;
        private const double ButtonLaneWidth = ButtonLanePadding + ButtonSize + ButtonLanePadding;

        private const int LaneButtonCount = 2;
        private const int OrderButtonIndex = 0;
        private const int IntervalButtonIndex = 1;

        // Plain passive gray, since no color was specified for this chrome — the
        // spans control's own button outlines (D125) use the same brush.
        private static readonly Pen LaneButtonOutlinePen = new(RowStaffGlyphs.PassiveMarkerBrush, 1.0);

        static SeriesQuarterNoteStaffControl()
        {
            LaneButtonOutlinePen.Freeze();
        }

        public SeriesQuarterNoteStaffControl()
        {
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            Focusable = false;
        }

        public static readonly DependencyProperty SeriesPitchesProperty =
            DependencyProperty.Register(
                nameof(SeriesPitches), typeof(IReadOnlyList<int>), typeof(SeriesQuarterNoteStaffControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSeriesPitchesChanged));

        /// <summary>The row as ordered MIDI pitches, index = order position.</summary>
        public IReadOnlyList<int>? SeriesPitches
        {
            get => (IReadOnlyList<int>?)GetValue(SeriesPitchesProperty);
            set => SetValue(SeriesPitchesProperty, value);
        }

        /// <summary>
        /// A newly loaded row always starts on the untransformed row (his
        /// description 2026-08-10 treats Right+Up as the default state) —
        /// a transformation left active from whatever row was showing before
        /// does not carry over.
        /// </summary>
        private static void OnSeriesPitchesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (SeriesQuarterNoteStaffControl)d;
            control.IsRowReversed = false;
            control.IsRowInverted = false;
        }

        public static readonly DependencyProperty IsRowReversedProperty =
            DependencyProperty.Register(
                nameof(IsRowReversed), typeof(bool), typeof(SeriesQuarterNoteStaffControl),
                new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// The order flip button's state: false names the row's own order
        /// (the button shows a plain "→"), true the reversed order (it shows
        /// "←" highlighted).
        /// </summary>
        public bool IsRowReversed
        {
            get => (bool)GetValue(IsRowReversedProperty);
            set => SetValue(IsRowReversedProperty, value);
        }

        public static readonly DependencyProperty IsRowInvertedProperty =
            DependencyProperty.Register(
                nameof(IsRowInverted), typeof(bool), typeof(SeriesQuarterNoteStaffControl),
                new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// The interval flip button's state: false names the row's own
        /// intervals (the button shows a plain "↑"), true their inversion
        /// (it shows "↓" highlighted).
        /// </summary>
        public bool IsRowInverted
        {
            get => (bool)GetValue(IsRowInvertedProperty);
            set => SetValue(IsRowInvertedProperty, value);
        }

        private static readonly DependencyPropertyKey TransformedSeriesPitchesPropertyKey =
            DependencyProperty.RegisterReadOnly(
                nameof(TransformedSeriesPitches), typeof(IReadOnlyList<int>), typeof(SeriesQuarterNoteStaffControl),
                new FrameworkPropertyMetadata(null));

        public static readonly DependencyProperty TransformedSeriesPitchesProperty =
            TransformedSeriesPitchesPropertyKey.DependencyProperty;

        /// <summary>
        /// The row this control's lane buttons currently name, or null when
        /// neither switch is off its default (Right+Up) and so the row
        /// shown is just <see cref="SeriesPitches"/> itself. Published so the
        /// tab's spans staff can show the same transformed row's contents
        /// under its spans (his order 2026-08-10: "the contents but not the
        /// actual note counts of each span change to fit the changed row") —
        /// a span's order-position range does not change, only which pitches
        /// stand at those positions, so the spans control needs nothing new
        /// beyond being handed this array in place of the plain row.
        /// </summary>
        public IReadOnlyList<int>? TransformedSeriesPitches
            => (IReadOnlyList<int>?)GetValue(TransformedSeriesPitchesProperty);

        /// <summary>Raised whenever a lane button click changes which row is transformed (or clears it).</summary>
        public event EventHandler? TransformationChanged;

        /// <summary>
        /// The four described row forms (his description 2026-08-10), computed
        /// from the two switches' current state: Right+Up is the row itself, so
        /// it returns null — there is nothing transformed to show a second staff
        /// for. Retrograde-Inversion is not computed independently; it mirrors
        /// the ALREADY-REVERSED row around ITS OWN first pitch, per
        /// <see cref="RowForms"/>'s own doc comment and his words, "down-arrow
        /// and left-arrow inverts the reverse order row."
        /// </summary>
        private IReadOnlyList<int>? ComputeTransformedPitches()
        {
            var series = SeriesPitches;
            if (series == null || series.Count == 0) return null;
            if (!IsRowReversed && !IsRowInverted) return null;

            IReadOnlyList<int> ordered = IsRowReversed ? RowForms.Retrograde(series) : series;
            IReadOnlyList<int> transformed = IsRowInverted ? RowForms.Inversion(ordered) : ordered;

            // A transformed row is always placed in whichever octave gives it
            // the fewest ledger lines above and below (his order 2026-08-17).
            // Whole-octave shift only: the pitch classes the transformation
            // computed are untouched, and drawing, playing, dragging and the
            // published TransformedSeriesPitches all carry the same placement.
            return RowStaffGlyphs.OctaveShiftToFewestLedgerLines(transformed);
        }

        public static readonly DependencyProperty MarkersProperty =
            DependencyProperty.Register(
                nameof(Markers), typeof(IReadOnlyList<RowMarker>), typeof(SeriesQuarterNoteStaffControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// The row's markers. Only those of kind Point are drawn; a span marker
        /// in this list is ignored rather than refused, so the caller can hand
        /// over the row's whole marker list unfiltered.
        /// </summary>
        public IReadOnlyList<RowMarker>? Markers
        {
            get => (IReadOnlyList<RowMarker>?)GetValue(MarkersProperty);
            set => SetValue(MarkersProperty, value);
        }

        public static readonly DependencyProperty SelectedPointMarkerProperty =
            DependencyProperty.Register(
                nameof(SelectedPointMarker), typeof(RowMarker), typeof(SeriesQuarterNoteStaffControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>The point marker now highlighted, or null when none is.</summary>
        public RowMarker? SelectedPointMarker
        {
            get => (RowMarker?)GetValue(SelectedPointMarkerProperty);
            set => SetValue(SelectedPointMarkerProperty, value);
        }

        /// <summary>Raised when the user's click changes which point marker is highlighted.</summary>
        public event EventHandler? SelectedPointMarkerChanged;

        /// <summary>
        /// Raised when the user clicks one of the two staves, carrying the
        /// pitches of the staff that was clicked — the row itself for the
        /// upper staff, the transformed row for the lower one (his order
        /// 2026-08-10, D132) — and WHICH staff, so the tab can drive
        /// <see cref="PlayingOrderIndex"/>/<see cref="IsPlayingTransformedStaff"/>
        /// during playback (his order 2026-08-11: the sounding notes
        /// highlight). The control does not play anything itself: it reports
        /// the click and the tab decides, so the audition stays out of a
        /// drawing control and a caller with no window could raise the same
        /// play (D78). Fires only on a PLAIN click — a press that turns into a
        /// drag (his order 2026-08-11: either staff can also be grabbed and
        /// dragged) does not also play it.
        /// </summary>
        public event EventHandler<StaffClickedEventArgs>? StaffClicked;

        public static readonly DependencyProperty PlayingOrderIndexProperty =
            DependencyProperty.Register(
                nameof(PlayingOrderIndex), typeof(int), typeof(SeriesQuarterNoteStaffControl),
                new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// The order position now sounding, or -1 when nothing is (his order
        /// 2026-08-11: the notes highlight as they play) — the same contract
        /// <c>TwoOctavePianoRollControl.PlayheadOrderIndex</c> already uses.
        /// The owner (the tab) sets this during playback only and returns it
        /// to -1 when the sound stops. Which of the two staves it names is
        /// <see cref="IsPlayingTransformedStaff"/>.
        /// </summary>
        public int PlayingOrderIndex
        {
            get => (int)GetValue(PlayingOrderIndexProperty);
            set => SetValue(PlayingOrderIndexProperty, value);
        }

        public static readonly DependencyProperty IsPlayingTransformedStaffProperty =
            DependencyProperty.Register(
                nameof(IsPlayingTransformedStaff), typeof(bool), typeof(SeriesQuarterNoteStaffControl),
                new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Whether <see cref="PlayingOrderIndex"/> names a position on the
        /// lower, transformed staff rather than the upper, original one.</summary>
        public bool IsPlayingTransformedStaff
        {
            get => (bool)GetValue(IsPlayingTransformedStaffProperty);
            set => SetValue(IsPlayingTransformedStaffProperty, value);
        }

        private static readonly DependencyPropertyKey BackdropWidthPropertyKey =
            DependencyProperty.RegisterReadOnly(
                nameof(BackdropWidth), typeof(double), typeof(SeriesQuarterNoteStaffControl),
                new FrameworkPropertyMetadata(double.NaN));

        public static readonly DependencyProperty BackdropWidthProperty =
            BackdropWidthPropertyKey.DependencyProperty;

        /// <summary>
        /// The rendered width of the black backdrop rectangle — where the
        /// staff block really ENDS on screen, which the layout cannot know
        /// (the staff stops half a note-spacing past the last note, computed
        /// at render time). Published so the tab's top control lane can bind
        /// its own width to the block and hold its button's right edge on the
        /// block's right edge (his order 2026-08-05). NaN until first render.
        /// </summary>
        public double BackdropWidth => (double)GetValue(BackdropWidthProperty);

        /// <summary>
        /// Horizontal center of each order position, and the staff geometry the
        /// markers are drawn against. Computed in one place so the drawing and
        /// the hit test cannot drift apart.
        /// </summary>
        private (double Sp, double BottomLineY, double FirstX, double Step) Geometry()
        {
            double sp = SharedStaffSp();
            double bottomLineY = (RowStaffGlyphs.SpacesAboveTopLine + 4.0) * sp;

            // The clef's real right edge, measured rather than reserved: the
            // gap from it to the first note is then exactly half the gap
            // between notes (his order 2026-08-04), which a fixed reservation
            // could not guarantee.
            double clefRight = ClefLeft + RowStaffGlyphs.MeasureGlyphWidth(RowStaffGlyphs.GlyphClefG, sp);

            int count = Math.Max(SeriesPitches?.Count ?? 0, 1);
            // Half the spacing that would spread the row across the whole
            // width (his order 2026-08-04). ActualWidth here is UNCHANGED by
            // the button lane (D128) — the lane is not subtracted from it —
            // so step, and therefore every note's spacing, is exactly what it
            // was before the lane existed. Only the RESULT is shifted right
            // by the lane's width, below.
            double step = (ActualWidth - clefRight) / count / 2.0;
            return (sp, bottomLineY, ButtonLaneWidth + clefRight + step / 2.0, step);
        }

        /// <summary>
        /// The staff-space size shared by BOTH staves (his order 2026-08-10:
        /// "The staff for the transformations below the source row should be
        /// the same size. Right now, you've reduced it. If it doesn't fit,
        /// increase the height of the control") — half of the height left
        /// after the shared name band between them, so the two staff frames
        /// are always equal and neither changes size when a transformation
        /// shows or clears. The control's own XAML Height was grown from 110
        /// to 132 (D128's old, permanently-unused 36px reservation replaced
        /// by a genuine 58px second staff frame) so this comes out to the
        /// same staff-space size the single staff always had.
        /// </summary>
        private double SharedStaffSp()
            => Math.Max((ActualHeight - NameRegionHeight) / 2.0, 1.0) / RowStaffGlyphs.TotalSpaces;

        /// <summary>
        /// Where the rectangle (and so the staff) ends, shared by
        /// <see cref="OnRender"/> and the click hit test so the two can never
        /// drift apart. The cap allows the lane's width on top of the old
        /// ActualWidth cap, since <paramref name="firstX"/> now already carries
        /// that width forward (D128).
        /// </summary>
        private double ComputeStaffRight(double firstX, int count, double step)
            => Math.Min(firstX + (count - 1) * step + step / 2.0, ActualWidth + ButtonLaneWidth);

        protected override void OnRender(DrawingContext dc)
        {
            if (ActualWidth <= 0 || ActualHeight <= 0) return;

            var (sp, bottomLineY, firstX, step) = Geometry();
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            // The staff runs only as far as the row does (his order
            // 2026-08-04): a tone row is always the same length, so there is
            // no reason for the lines to carry on past its last note. Half a
            // note's spacing of trailing room closes the staff off. The
            // button lane's width (D128) is already folded into firstX, so
            // the rectangle grows to cover it without moving anything else.
            int count = Math.Max(SeriesPitches?.Count ?? 0, 1);
            double staffRight = ComputeStaffRight(firstX, count, step);
            SetValue(BackdropWidthPropertyKey, staffRight);

            // The black rectangle behind the staff, for contrast. It is drawn
            // first, over the staff's whole extent, so the lines and every
            // notehead stand on it.
            dc.DrawRectangle(RowStaffGlyphs.StaffBackdropBrush, null,
                new Rect(0, 0, staffRight, ActualHeight));

            // The button lane is drawn BEFORE the content-scale transform below
            // (his correction 2026-08-10) — it is chrome, not notation, so it
            // keeps its true fixed pixel size and position rather than
            // shrinking and sliding toward the staff's center along with
            // everything else. Drawing it inside that transform (its first
            // build) put its left margin and its right-side gap to the clef at
            // DIFFERENT screen distances despite equal LOCAL padding on both
            // sides — the scale pulled the whole lane rightward, toward the
            // transform's center, since the lane sits far from it.
            DrawButtonLane(dc, pixelsPerDip, staffRight);

            // Everything from here shrinks about the backdrop's center, so the
            // notation stands clear of the rectangle's edges on all four sides
            // (his order 2026-08-04). The backdrop above keeps its full size.
            dc.PushTransform(new ScaleTransform(
                RowStaffGlyphs.ContentScale, RowStaffGlyphs.ContentScale,
                staffRight / 2.0, ActualHeight / 2.0));

            // The five lines stop at the lane's right edge (his correction
            // 2026-08-10) — they used to run the OLD staff's full width from
            // x=0, which put them (and so the buttons drawn over them) behind
            // the lane instead of leaving it genuinely clear. Only the true
            // staff, to the right of the lane, carries lines now.
            RowStaffGlyphs.DrawStaffLines(dc, ButtonLaneWidth, staffRight, bottomLineY, sp);
            RowStaffGlyphs.DrawGlyph(dc, RowStaffGlyphs.GlyphClefG, ButtonLaneWidth + ClefLeft, bottomLineY - sp, sp, pixelsPerDip);

            var series = SeriesPitches;
            var transformed = ComputeTransformedPitches();
            SetValue(TransformedSeriesPitchesPropertyKey, transformed);
            TransformationChanged?.Invoke(this, EventArgs.Empty);

            if (series == null || series.Count == 0)
            {
                dc.Pop();   // the content scale — the bare staff still needs it closed
                return;
            }

            // The sounding note highlights in the house teal while it plays
            // (his order 2026-08-11) — PlayingOrderIndex/IsPlayingTransformedStaff
            // are set by the tab during playback only (see StaffClicked) and
            // returned to -1/false when the sound stops.
            for (int i = 0; i < series.Count; i++)
            {
                bool highlight = !IsPlayingTransformedStaff && i == PlayingOrderIndex;
                RowStaffGlyphs.DrawQuarterNote(dc, firstX + i * step, series[i],
                    bottomLineY, sp, pixelsPerDip, highlight ? RowStaffGlyphs.HighlightBrush : RowStaffGlyphs.GlyphBrush);
            }

            DrawPointMarkerTriangles(dc, bottomLineY, sp, firstX, step, series.Count);

            // The clicked point marker's name, centered below the staff in the
            // name band (his order 2026-08-05). The same teal as its triangle,
            // which is what ties the name to the marker it belongs to.
            if (SelectedPointMarker is { } selectedMarker)
            {
                string name = MarkerDisplayName(selectedMarker);
                if (name.Length > 0)
                {
                    var text = new FormattedText(name, System.Globalization.CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight, MarkerNameTypeface, MarkerNameFontSize,
                        RowStaffGlyphs.HighlightBrush, pixelsPerDip);
                    double frameBottom = RowStaffGlyphs.TotalSpaces * sp;
                    dc.DrawText(text, new Point(
                        staffRight / 2.0 - text.Width / 2.0,
                        frameBottom + (NameRegionHeight - text.Height) / 2.0));
                }
            }

            // The transformed row (his order 2026-08-10): a second staff, the
            // SAME size as the row staff above (see SharedStaffSp), standing
            // below the shared name band. Since his order of 2026-08-18 it
            // ALWAYS shows: while no transformation is applied it carries the
            // ORIGINAL row in the passive gray, and once a transformation is
            // applied it carries the transformed row in the plain (white)
            // glyph color as it always did. Point markers use the SAME
            // order-position index and the SAME column x as the row staff
            // above (his "point markers stay in place") — only the pitch
            // drawn at that index differs.
            {
                var lowerRow = transformed ?? series;
                var lowerBrush = transformed != null
                    ? RowStaffGlyphs.GlyphBrush
                    : RowStaffGlyphs.PassiveMarkerBrush;

                double sp2 = sp;
                double secondaryTop = RowStaffGlyphs.TotalSpaces * sp + NameRegionHeight;
                double bottomLineY2 = secondaryTop + (RowStaffGlyphs.SpacesAboveTopLine + 4.0) * sp2;

                RowStaffGlyphs.DrawStaffLines(dc, ButtonLaneWidth, staffRight, bottomLineY2, sp2);
                RowStaffGlyphs.DrawGlyph(dc, RowStaffGlyphs.GlyphClefG,
                    ButtonLaneWidth + ClefLeft, bottomLineY2 - sp2, sp2, pixelsPerDip);

                for (int i = 0; i < lowerRow.Count; i++)
                {
                    bool highlight = IsPlayingTransformedStaff && i == PlayingOrderIndex;
                    RowStaffGlyphs.DrawQuarterNote(dc, firstX + i * step, lowerRow[i],
                        bottomLineY2, sp2, pixelsPerDip, highlight ? RowStaffGlyphs.HighlightBrush : lowerBrush);
                }

                DrawPointMarkerTriangles(dc, bottomLineY2, sp2, firstX, step, lowerRow.Count);
            }

            dc.Pop();   // the content scale
        }

        /// <summary>
        /// The point-marker triangles above a staff, shared by the row staff
        /// and (when a transformation is active) the transformed staff below
        /// it — same code, different staff-line position and staff-space
        /// size, since a point marker names the same order position on both.
        /// </summary>
        private void DrawPointMarkerTriangles(DrawingContext dc, double bottomLineY, double sp,
            double firstX, double step, int count)
        {
            double markerY = bottomLineY - 4.0 * sp - RowStaffGlyphs.SpacesAboveTopLine * sp * 0.55;
            double half = MarkerHalfWidthSpaces * sp;
            foreach (var marker in PointMarkers())
            {
                if (marker.FirstColumn < 0 || marker.FirstColumn >= count) continue;
                double x = firstX + marker.FirstColumn * step;
                bool selected = SelectedPointMarker is RowMarker sel
                    && sel.FirstColumn == marker.FirstColumn && sel.TextId == marker.TextId;

                var triangle = new StreamGeometry();
                using (var g = triangle.Open())
                {
                    g.BeginFigure(new Point(x, markerY + half * 1.6), isFilled: true, isClosed: true);
                    g.LineTo(new Point(x - half, markerY - half * 1.6), true, false);
                    g.LineTo(new Point(x + half, markerY - half * 1.6), true, false);
                }
                triangle.Freeze();
                dc.DrawGeometry(selected ? RowStaffGlyphs.HighlightBrush : RowStaffGlyphs.PassiveMarkerBrush,
                    null, triangle);
            }
        }

        /// <summary>
        /// Where the staff's five lines really begin ON SCREEN. They are drawn
        /// inside the centered content-scale transform, at the untransformed
        /// coordinate <see cref="ButtonLaneWidth"/> — but that scale pulls
        /// everything toward the backdrop's own center, which lies far to the
        /// RIGHT of the lane, so on screen the lines land a good deal further
        /// right than <see cref="ButtonLaneWidth"/> alone says. The button
        /// column is centered against THIS edge, not that raw coordinate.
        /// </summary>
        private static double StaffLeftOnScreen(double staffRight)
        {
            double center = staffRight / 2.0;
            return center + (ButtonLaneWidth - center) * RowStaffGlyphs.ContentScale;
        }

        /// <summary>
        /// The four lane buttons' rectangles, in <see cref="LaneArrowGlyphs"/>
        /// order, the column centered as a whole BOTH horizontally — equally
        /// far from the container's left edge and from the staff's true
        /// on-screen left edge (his correction 2026-08-10: "the column isn't
        /// equidistant. It's much closer to the left edge of the black
        /// rectangle... than it is to the staff") — and vertically in the
        /// control's full height. Shared by the drawing and the click hit test
        /// so the two cannot drift apart, the same discipline
        /// <see cref="ComputeStaffRight"/> already keeps for the staff itself.
        /// </summary>
        private Rect[] ButtonRects(double staffRight)
        {
            double padding = Math.Max((StaffLeftOnScreen(staffRight) - ButtonSize) / 2.0, 1.0);

            double columnHeight = ButtonSize * LaneButtonCount
                + ButtonVerticalGap * (LaneButtonCount - 1);
            double y = (ActualHeight - columnHeight) / 2.0;

            var rects = new Rect[LaneButtonCount];
            for (int i = 0; i < LaneButtonCount; i++)
            {
                rects[i] = new Rect(padding, y, ButtonSize, ButtonSize);
                y += ButtonSize + ButtonVerticalGap;
            }
            return rects;
        }

        /// <summary>The face the lane button at <paramref name="index"/> shows
        /// now: the row's current state, not an action to take.</summary>
        private string LaneButtonGlyph(int index) => index == OrderButtonIndex
            ? (IsRowReversed ? "←" : "→")
            : (IsRowInverted ? "↓" : "↑");

        /// <summary>Whether the lane button at <paramref name="index"/> is in
        /// its REVERSING state — the only state that highlights (his order
        /// 2026-08-17: the default faces stay plain).</summary>
        private bool IsLaneButtonReversing(int index) => index == OrderButtonIndex
            ? IsRowReversed
            : IsRowInverted;

        /// <summary>
        /// The two lane buttons (D128 as reduced 2026-08-17), drawn OUTSIDE
        /// the content-scale transform the rest of the staff uses (his
        /// correction 2026-08-10) — the lane is chrome, not notation, so it
        /// keeps its true fixed pixel margins on both sides rather than
        /// shrinking and sliding toward the staff's center along with
        /// everything else. Each button shows the row's current state and a
        /// click flips it — see <see cref="OnMouseLeftButtonDown"/>. Only a
        /// reversing face ("←", "↓") draws in the house teal; the default
        /// faces ("→", "↑") stay the plain glyph gray.
        /// </summary>
        private void DrawButtonLane(DrawingContext dc, double pixelsPerDip, double staffRight)
        {
            var rects = ButtonRects(staffRight);
            for (int i = 0; i < rects.Length; i++)
            {
                dc.DrawRectangle(null, LaneButtonOutlinePen, rects[i]);

                var brush = IsLaneButtonReversing(i) ? RowStaffGlyphs.HighlightBrush : RowStaffGlyphs.GlyphBrush;
                var text = new FormattedText(LaneButtonGlyph(i), System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight, MarkerNameTypeface, 13.0, brush, pixelsPerDip);
                dc.DrawText(text, new Point(
                    rects[i].X + (ButtonSize - text.Width) / 2.0,
                    rects[i].Y + (ButtonSize - text.Height) / 2.0));
            }
        }

        /// <summary>
        /// The typed part of a marker's TextId — the fixed position prefix the
        /// marker-entry panel composes ("3:") is dropped, since the staff
        /// already shows which note the marker stands on. A marker with no
        /// typed name falls back to the whole TextId.
        /// </summary>
        private static string MarkerDisplayName(RowMarker marker)
        {
            string id = marker.TextId ?? string.Empty;
            int colon = id.IndexOf(':');
            if (colon < 0 || colon + 1 >= id.Length) return id.Trim();
            string typed = id[(colon + 1)..].Trim();
            return typed.Length > 0 ? typed : id.Trim();
        }

        private IEnumerable<RowMarker> PointMarkers()
            => (Markers ?? Array.Empty<RowMarker>()).Where(m => m.Kind == RowMarkerKind.Point);

        /// <summary>How far the pointer must move from its press point before a
        /// press on a staff is read as the start of a drag rather than a click.</summary>
        private const double DragThresholdPixels = 4.0;

        private bool _pendingPress;
        private Point _pressPoint;
        private IReadOnlyList<int> _pendingPitches = Array.Empty<int>();
        private bool _pendingIsTransformedStaff;

        private bool _isDragging;
        private Popup? _dragPopup;
        private DraggedNotationGhostVisual? _dragGhost;

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);

            // The lane buttons are drawn at their true screen position, OUTSIDE
            // the content-scale transform (his correction 2026-08-10), so the
            // click is compared against them directly with no inverse mapping —
            // unlike the note-marker hit test below, which still needs one,
            // since markers stay inside that transform. ButtonRects still needs
            // staffRight, which is what fixes where the staff (and so the
            // column centered against it) actually lands.
            Point click = e.GetPosition(this);

            var (_, _, laneFirstX, laneStep) = Geometry();
            double laneStaffRight = ComputeStaffRight(
                laneFirstX, Math.Max(SeriesPitches?.Count ?? 0, 1), laneStep);

            var rects = ButtonRects(laneStaffRight);
            for (int i = 0; i < rects.Length; i++)
            {
                if (!rects[i].Contains(click)) continue;
                // Each button is a flip (his order 2026-08-17): its face shows
                // the state now in force, and clicking it reverses that state
                // along with the face.
                if (i == OrderButtonIndex) IsRowReversed = !IsRowReversed;
                else IsRowInverted = !IsRowInverted;
                return;
            }

            var series = SeriesPitches;
            if (series == null || series.Count == 0) return;

            var (sp, _, firstX, step) = Geometry();

            // Which staff was pressed (his order 2026-08-10, D132: "either staff
            // in the tone row control, when clicked, should play that tone
            // row"; extended 2026-08-11 to also be draggable — the UPPER staff
            // always names the ORIGINAL row, so it stays a valid drag source
            // even while a transformation is showing below it). The upper
            // staff frame runs from the top to its own TotalSpaces height; the
            // shared name band follows; the lower staff occupies the rest.
            // Since his order of 2026-08-18 the lower staff always shows a
            // row — the transformed row when a transformation is applied, the
            // ORIGINAL row in gray otherwise — so a press there always has
            // notes to play or drag: the gray staff plays and drags the
            // original row, the same notes the upper staff carries.
            //
            // The press is held PENDING rather than acted on immediately —
            // OnMouseMove decides, by how far the pointer travels before
            // release, whether this is a click (play, D132) or the start of a
            // drag (his order 2026-08-11: grab a staff — original or
            // transformed — and move it). Either way what is captured here is
            // the RESOLVED pitch array as it stood at this instant — the row's
            // own transformation switches cannot change mid-gesture since the
            // mouse capture below keeps their buttons from receiving a click
            // until this press ends.
            double secondaryTop = RowStaffGlyphs.TotalSpaces * sp + NameRegionHeight;
            bool pressedTransformedStaff = click.Y >= secondaryTop;
            var clickedStaff = pressedTransformedStaff
                ? ComputeTransformedPitches() ?? series
                : series;
            if (clickedStaff is { Count: > 0 })
            {
                _pendingPress = true;
                _pressPoint = click;
                _pendingPitches = clickedStaff;
                _pendingIsTransformedStaff = pressedTransformedStaff;
                CaptureMouse();
            }

            // The markers are drawn inside the content scale, so the pointer is
            // mapped back through it before being compared with their unscaled
            // positions. Without this every triangle would answer to a click
            // some distance from where it is drawn.
            int noteCount = Math.Max(series.Count, 1);
            double staffRight = ComputeStaffRight(firstX, noteCount, step);
            double centerX = staffRight / 2.0;
            double clickX = (click.X - centerX) / RowStaffGlyphs.ContentScale + centerX;

            // The nearest point marker within half a column of the click.
            RowMarker? hit = null;
            double best = step / 2.0;
            foreach (var marker in PointMarkers())
            {
                if (marker.FirstColumn < 0 || marker.FirstColumn >= series.Count) continue;
                double distance = Math.Abs(firstX + marker.FirstColumn * step - clickX);
                if (distance <= best) { best = distance; hit = marker; }
            }

            if (Equals(hit, SelectedPointMarker)) return;
            SelectedPointMarker = hit;
            SelectedPointMarkerChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (_isDragging)
            {
                PositionGhost(e.GetPosition(this));
                return;
            }

            if (!_pendingPress) return;

            Point now = e.GetPosition(this);
            if ((now - _pressPoint).Length < DragThresholdPixels) return;

            StartDrag();
            PositionGhost(now);
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);

            if (_isDragging)
                EndDrag(e.GetPosition(this));
            else if (_pendingPress)
                StaffClicked?.Invoke(this, new StaffClickedEventArgs(_pendingPitches, _pendingIsTransformedStaff));

            _pendingPress = false;
            ReleaseMouseCapture();
        }

        /// <summary>
        /// Defensive cleanup: if capture is lost any other way (Alt-Tab, the
        /// window losing focus mid-drag), the real cursor and the ghost popup
        /// must not be left stuck — there is no Escape-cancel built yet, so
        /// this is the only path that guarantees they come back.
        ///
        /// No release point, so no drop is offered: a drag that ends this way
        /// was abandoned, not dropped anywhere.
        /// </summary>
        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            if (_isDragging) EndDrag(null);
            _pendingPress = false;
        }

        /// <summary>
        /// Raised when a row drag is RELEASED (his order 2026-08-12, D154).
        /// The control itself changes nothing and knows nothing about where the
        /// pointer landed — it reports the release and the row that was
        /// dragged, and the owner decides whether that point is over something
        /// that takes a drop. The drag itself is untouched by this.
        /// </summary>
        public event EventHandler<RowDroppedEventArgs>? RowDropped;

        /// <summary>
        /// Starts the drag (his order 2026-08-11: the tone row — original or
        /// transformed, whichever staff was grabbed — drags the same way a
        /// span does). A floating copy of the grabbed staff's own notation —
        /// no clef — appears just above a red crosshair marking the pointer's
        /// exact position, and the real pointer is hidden. No drop target
        /// exists yet, so a release just ends the drag; nothing changes.
        /// </summary>
        private void StartDrag()
        {
            _isDragging = true;
            _dragGhost = new DraggedNotationGhostVisual
            {
                Pitches = _pendingPitches.ToArray(),
                NotationBrush = RowStaffGlyphs.GlyphBrush
            };
            _dragPopup = new Popup
            {
                Placement = PlacementMode.Absolute,
                AllowsTransparency = true,
                StaysOpen = true,
                IsHitTestVisible = false,
                Child = _dragGhost
            };
            _dragPopup.IsOpen = true;
            Mouse.OverrideCursor = Cursors.None;

            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Motivic Row Studio: row drag started, {_pendingPitches.Count} note(s) - no drop target built yet.");
        }

        /// <summary>
        /// Keeps the ghost's crosshair centered exactly on the pointer, in real
        /// SCREEN coordinates (Popup Absolute placement) — measured directly
        /// with PointToScreen rather than trusted to WPF's target-relative
        /// placement math, which the spans staff's own drag found landed about
        /// 100px off inside this window's docked layout.
        /// </summary>
        private void PositionGhost(Point pointerInControl)
        {
            if (_dragGhost == null || _dragPopup == null) return;

            Point screen = ToScreen(pointerInControl);

            Point center = _dragGhost.CrosshairCenter;
            _dragPopup.HorizontalOffset = screen.X - center.X;
            _dragPopup.VerticalOffset = screen.Y - center.Y;

            // The crosshair turns GREEN over a place that takes the drop and is
            // red everywhere else (his order 2026-08-12, D155). This control
            // does not know what the targets are — the owner supplies the test.
            bool valid = DropTargetTest?.Invoke(screen) ?? false;
            if (valid == _dragGhost.ValidTarget) return;
            _dragGhost.ValidTarget = valid;
            _dragGhost.InvalidateVisual();
        }

        /// <summary>
        /// The owner's test for "would a drop here be taken?", asked of the
        /// pointer's SCREEN point as the drag moves, and used for nothing but
        /// the crosshair's colour (D155). Null — the default — leaves the
        /// crosshair red throughout, which is what it did before any drop
        /// target existed.
        /// </summary>
        public Func<Point, bool>? DropTargetTest { get; set; }

        /// <summary>
        /// Ends the drag and, when it ended in a real release, reports it
        /// through <see cref="RowDropped"/> so the owner can decide whether the
        /// pointer landed on something that takes a drop (D154). The release
        /// point is handed on in SCREEN coordinates, since the target is not
        /// this control and no shared coordinate space exists between them.
        ///
        /// The row reported is the one that was GRABBED: the upper staff always
        /// carries the plain row, so a drag from it is untransformed whatever
        /// the lane switches say; a drag from the lower staff carries the
        /// transformation those switches name.
        /// </summary>
        private void EndDrag(Point? releaseInControl)
        {
            _isDragging = false;
            if (_dragPopup != null) _dragPopup.IsOpen = false;
            _dragPopup = null;
            _dragGhost = null;
            Mouse.OverrideCursor = null;

            if (releaseInControl is not Point release)
            {
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    "Motivic Row Studio: row drag abandoned - nothing changed.");
                DragEnded?.Invoke(this, EventArgs.Empty);
                return;
            }

            bool reversed = _pendingIsTransformedStaff && IsRowReversed;
            bool inverted = _pendingIsTransformedStaff && IsRowInverted;

            RowDropped?.Invoke(this, new RowDroppedEventArgs(
                _pendingPitches.ToArray(), reversed, inverted, ToScreen(release)));
            DragEnded?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Raised when a drag ends, released or abandoned — after
        /// <see cref="RowDropped"/> when there was a release — so the owner can undo
        /// what the drag's passage showed (D406: a span it opened closes again).</summary>
        public event EventHandler? DragEnded;

        /// <summary>This control's own point in screen coordinates.</summary>
        private Point ToScreen(Point inControl)
        {
            Point device = PointToScreen(inControl);
            return PresentationSource.FromVisual(this) is PresentationSource source
                ? source.CompositionTarget.TransformFromDevice.Transform(device)
                : device;
        }
    }

    /// <summary>
    /// A released row drag (D154, 2026-08-12): the row that was dragged, the
    /// transformation it was carrying, and where the pointer was let go. The
    /// control raises this and does nothing else — whether anything accepts the
    /// drop is the owner's business.
    /// </summary>
    public sealed class RowDroppedEventArgs : EventArgs
    {
        public RowDroppedEventArgs(IReadOnlyList<int> pitches, bool isReversed, bool isInverted,
            Point screenPoint)
        {
            Pitches = pitches;
            IsReversed = isReversed;
            IsInverted = isInverted;
            ScreenPoint = screenPoint;
        }

        /// <summary>The dragged row's pitches, in order.</summary>
        public IReadOnlyList<int> Pitches { get; }

        /// <summary>True when the dragged row read backward (the left arrow).</summary>
        public bool IsReversed { get; }

        /// <summary>True when the dragged row was inverted (the down arrow).</summary>
        public bool IsInverted { get; }

        /// <summary>Where the pointer was released, in screen coordinates.</summary>
        public Point ScreenPoint { get; }
    }

    /// <summary>
    /// Carries a staff click's pitches plus WHICH staff they came from — the
    /// original row (upper) or the currently active transformation (lower) —
    /// so the tab can drive <see cref="SeriesQuarterNoteStaffControl.PlayingOrderIndex"/>
    /// and <see cref="SeriesQuarterNoteStaffControl.IsPlayingTransformedStaff"/>
    /// on the correct staff during playback (his order 2026-08-11).
    /// </summary>
    public sealed class StaffClickedEventArgs : EventArgs
    {
        public StaffClickedEventArgs(IReadOnlyList<int> pitches, bool isTransformedStaff)
        {
            Pitches = pitches;
            IsTransformedStaff = isTransformedStaff;
        }

        public IReadOnlyList<int> Pitches { get; }
        public bool IsTransformedStaff { get; }
    }
}

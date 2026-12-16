using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// The Tone row atonality tab's LOWER staff: the row's NAMED SPANS written
    /// out in score, one after another left to right on a single treble staff,
    /// each span a sequence of quarter notes and each separated from the next
    /// by a barline (his spec 2026-08-03).
    ///
    /// A span names a contiguous run of order positions, so its notes are that
    /// run of the row read in order. Spans are written in the order they begin.
    /// Two spans that overlap in the row are each written out in full, so the
    /// positions they share appear once in each — the staff shows the spans,
    /// not the row.
    ///
    /// Each span carries its name on a leader beneath the staff: a line drops
    /// 10px straight down from under the span's CENTER, then veers down and to
    /// the left at 45 degrees. Every leader is the same length, so the names
    /// end on a common diagonal. The name is rotated to lie along the angled
    /// segment — his instruction, to save width when a row carries many spans —
    /// and is justified at the end of the line, so its last character sits at
    /// the leader's lower-left end and the names read up and to the right.
    /// </summary>
    public class SpanSequenceStaffControl : FrameworkElement
    {
        /// <summary>Where the G clef is drawn from, in pixels from the left edge.</summary>
        private const double ClefLeft = 4.0;

        private const double SpanNameFontSize = 10.0;

        /// <summary>
        /// The arrow button's hit-rectangle size. The arrow draws ON the
        /// staff since his order of 2026-08-17 — see
        /// <see cref="DrawSpanArrows"/> — so this sizes only the click
        /// target, no band anywhere.
        /// </summary>
        private const double ButtonSize = 22.0;

        /// <summary>
        /// The control height NOT given to the staff frame. Kept at the three
        /// retired bands' total (30 arrow lane + 16 name band + 36 controls
        /// band) so the frame stays 58px inside the 140px control — the staff
        /// and its notes are exactly the size they were. The bands themselves
        /// are gone (his order 2026-08-17: the staff moves to the bottom of
        /// its rectangle, the count numbers and the arrows move onto the
        /// staff, the names to the rectangle's very bottom), so this is no
        /// longer a stack of regions; the room it names collects as empty
        /// black ABOVE the staff.
        /// </summary>
        private const double NonFrameHeight = 30.0 + 16.0 + 36.0;

        /// <summary>The gap between the staff frame's bottom and the span name
        /// text below it (his order 2026-08-17: "Leave 3 px between the bottom
        /// of the span and the text").</summary>
        private const double NameGapBelowFrame = 3.0;

        /// <summary>How far each span's arrow's left ink edge stands to the
        /// right of that span's starting barline (his order 2026-08-17: "the
        /// tip of the arrow is horizontally offset from that span's starting
        /// bar line by 2 px").</summary>
        private const double ArrowTipOffset = 2.0;

        /// <summary>Extra space between the clef's right edge and the FIRST
        /// span's first note (his order 2026-08-17, second round: "add 4 px of
        /// space between the right edge of the clef and the first note"). The
        /// later spans follow it rightward by the same amount, since they lay
        /// out from the first.</summary>
        private const double FirstNoteClefGap = 4.0;

        /// <summary>How far the FIRST span's arrow stands LEFT of where its
        /// clef-edge anchor plus <see cref="ArrowTipOffset"/> would put it
        /// (his order 2026-08-17, second round: "Move the arrow leftward by
        /// 4 px"). First span only — the other spans' arrows keep their
        /// barline anchors.</summary>
        private const double FirstSpanArrowLeftShift = 4.0;

        /// <summary>
        /// The room kept below the bottom staff line, in staff spaces — the
        /// ledger lines' equivalent (his order 2026-08-18: "lower the staff
        /// and all its parts to ledger line equivalents"), replacing the
        /// frame's full 5-space footroom as what stands between the staff and
        /// the name text. 2.5 = the two ledger lines below the staff (one and
        /// two spaces down) plus half a space for a notehead riding the lower
        /// one; every downward stem (1.5 spaces at most) fits inside it. A
        /// note deeper than two ledger lines can reach into the name text —
        /// the fewest-ledger-lines octave rule (D185) is what keeps rows
        /// clear of that.
        /// </summary>
        private const double FootroomLedgerSpaces = 2.5;

        private const double ButtonGlyphFontSize = 18.0;

        /// <summary>
        /// The single arrow's two faces (his order 2026-08-17, replacing the
        /// left/right pair): "→" while the span reads in its normal order —
        /// drawn WHITE, the default state — and "←" while it reads in reverse,
        /// drawn in the span's own color. Only the reversing state highlights.
        /// </summary>
        private const string NormalOrderArrow = "→";
        private const string ReversedOrderArrow = "←";

        // The name takes its span's own color, so there is no single brush for
        // it here — see RowStaffGlyphs.SpanColor. The button/field outline is
        // the house passive gray regardless of which arrow is active — only
        /// <summary>
        /// The digits in each span's integer field. The same 10 the span names
        /// take, so the two rows of text under the staff read at one size.
        /// </summary>
        private const double SpanFieldFontSize = 10.0;

        private static readonly Typeface SpanNameTypeface =
            new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        /// <summary>
        /// How much of the LEFT clearance <see cref="RowStaffGlyphs.ContentScale"/>
        /// leaves this control gives back (his order 2026-08-10, D127): "reduce the
        /// margin between the left side of the span's staff and its container edge,
        /// by 66%." Only the LEFT margin moves — the scale factor itself, and so the
        /// right, top and bottom margins and every note's size, are untouched. See
        /// <see cref="ShiftedContentScale"/>.
        /// </summary>
        private const double LeftMarginReduction = 0.66;

        /// <summary>
        /// The house centered content-scale transform (D121), followed by a leftward
        /// shift equal to <see cref="LeftMarginReduction"/> of the LEFT margin that
        /// scale alone would leave. The scaled drawing's own width is unchanged by a
        /// shift, so the right margin grows by the same pixel amount the left one
        /// gives up — the only way to move one side alone without touching the shrink
        /// that D121 set.
        /// </summary>
        private static Transform ShiftedContentScale(double width, double height)
        {
            double leftMargin = width * (1.0 - RowStaffGlyphs.ContentScale) / 2.0;
            var group = new TransformGroup();
            group.Children.Add(new ScaleTransform(
                RowStaffGlyphs.ContentScale, RowStaffGlyphs.ContentScale, width / 2.0, height / 2.0));
            group.Children.Add(new TranslateTransform(-leftMargin * LeftMarginReduction, 0));
            return group;
        }

        public SpanSequenceStaffControl()
        {
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            Focusable = false;
        }

        /// <summary>
        /// Each written span's horizontal extent and the pitches actually
        /// drawn in it, recorded as it is drawn (see <see cref="OnRender"/>)
        /// and used by <see cref="OnMouseLeftButtonDown"/> to tell which span
        /// a click landed on. In the content transform's own coordinates —
        /// the click is mapped back through <see cref="_contentTransform"/>
        /// before being compared.
        /// </summary>
        private readonly List<(double Left, double Right, int[] Pitches, int SpanIndex, RowMarker Span)> _spanHitAreas = new();

        /// <summary>Each span's single arrow button's hit rectangle — recorded as
        /// drawn (see <see cref="DrawSpanArrows"/>), the same pattern as
        /// <see cref="_spanHitAreas"/>. A click TOGGLES that span's reading
        /// direction (his order 2026-08-17: one arrow that changes direction
        /// when it is clicked).</summary>
        private readonly List<(Rect Rect, RowMarker Span)> _arrowButtonHitAreas = new();

        /// <summary>The spans currently reading in REVERSE order (his order
        /// 2026-08-11: the left arrow plays a span's notes back to front, the
        /// right arrow — the default — its normal order). Presentation only,
        /// exactly like the row staff's own transformation switches (D130):
        /// nothing here is written back to the row's stored markers.</summary>
        private readonly HashSet<RowMarker> _reversedSpans = new();

        private Transform? _contentTransform;

        /// <summary>How far down a click still counts as "on the span". Since the
        /// staff moved to its rectangle's bottom (his order 2026-08-17) no band
        /// sits below it, so this is the whole control height; the arrows are
        /// hit-tested first, so they cannot double-fire.</summary>
        private double _clickableBottom;

        /// <summary>
        /// Raised when the user clicks a written span, carrying that span's
        /// pitches exactly as drawn (his order 2026-08-10, D132: "in the
        /// spans, a clicked span should play its notes") and WHICH span, so
        /// the tab can drive <see cref="PlayingSpan"/>/<see cref="PlayingIndexInSpan"/>
        /// during playback (his order 2026-08-11: the sounding notes
        /// highlight). The control does not play anything itself — it reports
        /// the click and the tab decides, so the audition stays out of a
        /// drawing control (D78). Fires only on a PLAIN click — a press that
        /// turns into a drag (see below) does not also play the span.
        /// </summary>
        public event EventHandler<SpanClickedEventArgs>? SpanClicked;

        public static readonly DependencyProperty PlayingSpanProperty =
            DependencyProperty.Register(
                nameof(PlayingSpan), typeof(RowMarker), typeof(SpanSequenceStaffControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>The span now sounding, or null when none is (his order
        /// 2026-08-11: the notes highlight as they play). The owner (the tab)
        /// sets this during playback only and returns it to null when the
        /// sound stops. Which note within that span is <see cref="PlayingIndexInSpan"/>.</summary>
        public RowMarker? PlayingSpan
        {
            get => (RowMarker?)GetValue(PlayingSpanProperty);
            set => SetValue(PlayingSpanProperty, value);
        }

        public static readonly DependencyProperty PlayingIndexInSpanProperty =
            DependencyProperty.Register(
                nameof(PlayingIndexInSpan), typeof(int), typeof(SpanSequenceStaffControl),
                new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>The note position, within <see cref="PlayingSpan"/>'s own
        /// drawn run (0 = that span's first note), now sounding.</summary>
        public int PlayingIndexInSpan
        {
            get => (int)GetValue(PlayingIndexInSpanProperty);
            set => SetValue(PlayingIndexInSpanProperty, value);
        }

        /// <summary>How far the pointer must move from its press point before a
        /// press on a span is read as the start of a drag rather than a click.</summary>
        private const double DragThresholdPixels = 4.0;

        private bool _pendingPress;
        private Point _pressPoint;
        private int[] _pendingPitches = Array.Empty<int>();
        private Brush _pendingBrush = RowStaffGlyphs.PassiveMarkerBrush;
        private RowMarker? _pendingSpan;

        private bool _isDragging;
        private Popup? _dragPopup;
        private DraggedNotationGhostVisual? _dragGhost;

        /// <summary>
        /// A press on a span is held pending rather than acted on immediately —
        /// <see cref="OnMouseMove"/> decides, by how far the pointer travels
        /// before release, whether this is a click (play, D132) or the start of
        /// a drag (his order 2026-08-11: grab a span and move it).
        /// </summary>
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);

            if (_contentTransform?.Inverse is not GeneralTransform inverse) return;
            if (!inverse.TryTransform(e.GetPosition(this), out Point click)) return;

            foreach (var (rect, span) in _arrowButtonHitAreas)
            {
                if (!rect.Contains(click)) continue;
                SetSpanReversed(span, !_reversedSpans.Contains(span));
                return;
            }

            if (click.Y > _clickableBottom) return;

            foreach (var (left, right, pitches, spanIndex, span) in _spanHitAreas)
            {
                if (click.X < left || click.X > right) continue;
                if (pitches.Length == 0) return;

                _pendingPress = true;
                _pressPoint = e.GetPosition(this);
                _pendingPitches = pitches;
                _pendingBrush = RowStaffGlyphs.SpanColor(spanIndex);
                _pendingSpan = span;
                CaptureMouse();
                return;
            }
        }

        /// <summary>
        /// Sets a span's reading direction. Since his order of 2026-08-17 the
        /// caller is a TOGGLE — one arrow per span that flips between "→"
        /// (normal order) and "←" (reversed) on each click — so every call
        /// from a click changes the state; the no-change guard remains for
        /// the bulk paths.
        /// </summary>
        private void SetSpanReversed(RowMarker span, bool reversed)
        {
            bool changed = reversed ? _reversedSpans.Add(span) : _reversedSpans.Remove(span);
            if (!changed) return;
            InvalidateVisual();
            SpanReadingOrderChanged?.Invoke(this, new SpanReadingOrderChangedEventArgs(span, reversed));
        }

        /// <summary>
        /// Raised when a CLICK on a span's arrow pair changes that span's
        /// reading order (his order 2026-08-12, D156). It carries which span
        /// and which way, so the owner can pass the change on to a selected
        /// copy of that span standing in the span sequence.
        ///
        /// It fires ONLY on the user's own click. The bulk reset that a new set
        /// of <see cref="Markers"/> performs does not raise it — that is a
        /// different row's spans arriving, not a reading order being changed.
        /// </summary>
        public event EventHandler<SpanReadingOrderChangedEventArgs>? SpanReadingOrderChanged;

        /// <summary>True when the given span is currently read backward.</summary>
        public bool IsSpanReversed(RowMarker span) => _reversedSpans.Contains(span);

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
            else if (_pendingPress && _pendingSpan is RowMarker pendingSpan)
                SpanClicked?.Invoke(this, new SpanClickedEventArgs(pendingSpan, _pendingPitches));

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
        /// Raised when a span drag is RELEASED (his order 2026-08-12, D154).
        /// This control changes nothing and knows nothing about where the
        /// pointer landed — it reports the release, the span that was dragged
        /// and the color it is drawn in, and the owner decides whether that
        /// point is over something that takes a drop. The drag itself, and
        /// everything else this control does, are untouched.
        /// </summary>
        public event EventHandler<SpanDroppedEventArgs>? SpanDropped;

        /// <summary>
        /// Starts the drag: a floating copy of the grabbed span's own notation —
        /// staff and notes, no clef — appears just above a crosshair marking the
        /// pointer's exact position, and the real pointer is hidden so the
        /// crosshair is the only thing shown there (his order 2026-08-11: "you
        /// can see exactly where the pointer is when you drop it").
        ///
        /// The crosshair is always RED here — nothing yet turns it green,
        /// because no drop target exists to accept the span (his words: "that's
        /// not our concern at this point. We just want to see if we can drag
        /// them"). Dropping does nothing but end the drag; the span itself is
        /// untouched.
        /// </summary>
        private void StartDrag()
        {
            _isDragging = true;
            _dragGhost = new DraggedNotationGhostVisual { Pitches = _pendingPitches, NotationBrush = _pendingBrush };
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
                $"Motivic Row Studio: span drag started, {_pendingPitches.Length} note(s) - no drop target built yet.");
        }

        /// <summary>
        /// Keeps the ghost's crosshair centered exactly on the pointer as it
        /// moves. Positioned in real SCREEN coordinates (Popup Absolute
        /// placement) rather than relative to this control — Relative
        /// placement (offset from this control's own PlacementTarget) landed
        /// the ghost about 100px away from the actual pointer inside this
        /// window's docked layout (his report 2026-08-11), so this control's
        /// on-screen position is measured directly with PointToScreen instead
        /// of trusted to WPF's target-relative placement math.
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
        /// through <see cref="SpanDropped"/> so the owner can decide whether the
        /// pointer landed on something that takes a drop (D154). The release
        /// point is handed on in SCREEN coordinates, since the target is not
        /// this control and no shared coordinate space exists between them.
        /// </summary>
        private void EndDrag(Point? releaseInControl)
        {
            _isDragging = false;
            if (_dragPopup != null) _dragPopup.IsOpen = false;
            _dragPopup = null;
            _dragGhost = null;
            Mouse.OverrideCursor = null;

            if (releaseInControl is not Point release || _pendingSpan is not RowMarker span)
            {
                if (releaseInControl == null)
                    TraceLogger.LogInspectorEvent("TwelveToneRow",
                        "Motivic Row Studio: span drag abandoned - nothing changed.");
                DragEnded?.Invoke(this, EventArgs.Empty);
                return;
            }

            SpanDropped?.Invoke(this, new SpanDroppedEventArgs(
                span, _pendingPitches, _pendingBrush, _reversedSpans.Contains(span), ToScreen(release)));
            DragEnded?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Raised when a drag ends, released or abandoned — after
        /// <see cref="SpanDropped"/> when there was a release — so the owner can undo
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

        public static readonly DependencyProperty SpanFieldNumbersProperty =
            DependencyProperty.Register(
                nameof(SpanFieldNumbers), typeof(IReadOnlyList<int>), typeof(SpanSequenceStaffControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// The integer standing under each span, in the same order the spans are
        /// drawn (his order 2026-08-16: "Hide the text box borders. We just want
        /// to see the numbers centered there. Before any spans are dropped into
        /// the row, the numbers are all zero.").
        ///
        /// A list positionally aligned with the drawn spans. Null, short, or
        /// absent entries read as 0, which is why an untouched row shows a row
        /// of zeros without anything having to set this. The control only DRAWS
        /// them: what the numbers mean and what changes them is the balance
        /// discipline, which is not built and whose arithmetic is still his to
        /// settle.
        /// </summary>
        public IReadOnlyList<int>? SpanFieldNumbers
        {
            get => (IReadOnlyList<int>?)GetValue(SpanFieldNumbersProperty);
            set => SetValue(SpanFieldNumbersProperty, value);
        }

        public static readonly DependencyProperty SeriesPitchesProperty =
            DependencyProperty.Register(
                nameof(SeriesPitches), typeof(IReadOnlyList<int>), typeof(SpanSequenceStaffControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>The row as ordered MIDI pitches, index = order position — the
        /// row now showing, which may be a transformed row (D130).</summary>
        public IReadOnlyList<int>? SeriesPitches
        {
            get => (IReadOnlyList<int>?)GetValue(SeriesPitchesProperty);
            set => SetValue(SeriesPitchesProperty, value);
        }

        public static readonly DependencyProperty ReferenceSeriesPitchesProperty =
            DependencyProperty.Register(
                nameof(ReferenceSeriesPitches), typeof(IReadOnlyList<int>), typeof(SpanSequenceStaffControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// The row's PLAIN (untransformed) pitches, same index meaning as
        /// <see cref="SeriesPitches"/> — always the row itself, never a
        /// transformed one. Used only as the register target for
        /// <see cref="RowForms.OctaveFoldToward"/> when <see cref="SeriesPitches"/>
        /// is showing a transformed row (his order 2026-08-10): each span is
        /// octave-shifted as a whole toward where it sits in THIS row, without
        /// touching the pitch classes the transformation computed. Left null
        /// (or equal to <see cref="SeriesPitches"/>) and nothing folds.
        /// </summary>
        public IReadOnlyList<int>? ReferenceSeriesPitches
        {
            get => (IReadOnlyList<int>?)GetValue(ReferenceSeriesPitchesProperty);
            set => SetValue(ReferenceSeriesPitchesProperty, value);
        }

        public static readonly DependencyProperty MarkersProperty =
            DependencyProperty.Register(
                nameof(Markers), typeof(IReadOnlyList<RowMarker>), typeof(SpanSequenceStaffControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnMarkersChanged));

        /// <summary>
        /// The row's markers. Only those of kind Span are written; a point
        /// marker in this list is ignored rather than refused, so the caller can
        /// hand over the row's whole marker list unfiltered.
        /// </summary>
        public IReadOnlyList<RowMarker>? Markers
        {
            get => (IReadOnlyList<RowMarker>?)GetValue(MarkersProperty);
            set => SetValue(MarkersProperty, value);
        }

        /// <summary>
        /// A different row's markers arriving clears every span's reversed-order
        /// state — the same reset the row staff's own transformation switches
        /// take whenever a different row loads (D130 point 7). This does NOT
        /// fire when only <see cref="SeriesPitches"/> changes (the row staff's
        /// transformation buttons toggling Prime/Inversion/Retrograde/RI), so
        /// reversing a span survives switching between those.
        /// </summary>
        private static void OnMarkersChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is SpanSequenceStaffControl control) control._reversedSpans.Clear();
        }

        protected override void OnRender(DrawingContext dc)
        {
            // Cleared up front, not at the drawing loop: every early return
            // below is a render that writes no spans, and a stale hit area
            // left behind would answer a click over a span no longer on screen.
            _spanHitAreas.Clear();
            _arrowButtonHitAreas.Clear();
            _contentTransform = null;

            if (ActualWidth <= 0 || ActualHeight <= 0) return;

            double staffFrameHeight = ActualHeight - NonFrameHeight;
            if (staffFrameHeight <= 0) return;

            double sp = staffFrameHeight / RowStaffGlyphs.TotalSpaces;
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            // The staff stands at the BOTTOM of its rectangle (his order
            // 2026-08-17: "move the span staff as close to the bottom of its
            // containing rectangle as we can"): the span names' text bottom
            // lands on the control's own bottom edge, the staff frame ends
            // NameGapBelowFrame above the names' top, and every pixel the old
            // bands held collects as empty black ABOVE the staff instead. The
            // name height is measured from the real typeface rather than
            // assumed, so the 3px gap holds if the name font ever changes.
            double nameHeight = new FormattedText("Ag", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                SpanNameTypeface, SpanNameFontSize, Brushes.Black, pixelsPerDip).Height;
            double nameTop = ActualHeight - nameHeight;

            // The staff and all its parts sit lower still (his order
            // 2026-08-18): only FootroomLedgerSpaces — the ledger lines'
            // equivalent, not the frame's full 5-space footroom — stands
            // between the bottom staff line and the 3px gap over the names.
            double bottomLineY = nameTop - NameGapBelowFrame - FootroomLedgerSpaces * sp;

            var series = SeriesPitches;
            var spans = OrderedSpans(series);

            // The clef's real right edge, measured rather than reserved, so the
            // gap from it to the first note is exactly half the gap between
            // notes (his order 2026-08-04).
            double clefRight = ClefLeft + RowStaffGlyphs.MeasureGlyphWidth(RowStaffGlyphs.GlyphClefG, sp);

            if (series == null || spans.Count == 0)
            {
                dc.DrawRectangle(RowStaffGlyphs.StaffBackdropBrush, null,
                    new Rect(0, 0, ActualWidth, ActualHeight));
                dc.PushTransform(ShiftedContentScale(ActualWidth, ActualHeight));
                RowStaffGlyphs.DrawStaffLines(dc, 0, ActualWidth, bottomLineY, sp);
                RowStaffGlyphs.DrawGlyph(dc, RowStaffGlyphs.GlyphClefG, ClefLeft, bottomLineY - sp, sp, pixelsPerDip);
                dc.Pop();
                return;
            }

            // Every span's notes, plus one barline's worth of room between
            // neighbors, share the width left after the clef.
            int noteCount = spans.Sum(s => SpanLength(s, series.Count));
            int gapCount = Math.Max(spans.Count - 1, 0);
            // 0.65 of the spacing that would spread the spans across the whole
            // width. His order 2026-08-04 halved it (0.5); his correction
            // 2026-08-05 widened it again — at half there was no room for the
            // accidentals, a sharp overlapping the notehead before it.
            double step = (ActualWidth - clefRight) / (noteCount + gapCount) * 0.65;
            if (step <= 0) return;

            // The staff runs only as far as the spans do, and the black
            // rectangle behind it covers the whole control height so the
            // leaders and their names stand on it too.
            double staffRight = Math.Min(
                clefRight + FirstNoteClefGap + (noteCount + gapCount) * step + step / 2.0, ActualWidth);
            double backdropWidth = Math.Max(staffRight, ActualWidth);
            dc.DrawRectangle(RowStaffGlyphs.StaffBackdropBrush, null,
                new Rect(0, 0, backdropWidth, ActualHeight));

            // Everything from here shrinks about the backdrop's center, so the
            // notation stands clear of the rectangle's edges (his order
            // 2026-08-04). The backdrop above keeps its full size. The LEFT
            // margin that shrink leaves is then cut by 66% (his order
            // 2026-08-10, D127) — see ShiftedContentScale.
            var contentTransform = ShiftedContentScale(backdropWidth, ActualHeight);
            dc.PushTransform(contentTransform);

            RowStaffGlyphs.DrawStaffLines(dc, 0, staffRight, bottomLineY, sp);
            RowStaffGlyphs.DrawGlyph(dc, RowStaffGlyphs.GlyphClefG, ClefLeft, bottomLineY - sp, sp, pixelsPerDip);

            // The register target for RowForms.OctaveFoldToward, below — the
            // row's own plain pitches at the same order positions, so a
            // transformed span (a genuinely different set of pitch classes,
            // in Inversion's case) is shifted by whole octaves toward where
            // it sits in the row itself rather than left wherever the
            // transformation's own math happened to place it (his order
            // 2026-08-10). Only used when it actually names the plain row —
            // a length mismatch (a stale binding mid-update) is treated as
            // absent rather than indexed against.
            var reference = ReferenceSeriesPitches;
            bool hasReference = reference != null && reference.Count == series.Count;

            _contentTransform = contentTransform;
            _clickableBottom = ActualHeight;

            double x = clefRight + FirstNoteClefGap + step / 2.0;
            for (int spanIndex = 0; spanIndex < spans.Count; spanIndex++)
            {
                var span = spans[spanIndex];
                var spanBrush = RowStaffGlyphs.SpanColor(spanIndex);
                int first = Math.Max(span.FirstColumn, 0);
                int last = Math.Min(span.LastColumn, series.Count - 1);
                if (last < first) continue;

                var spanPitches = new int[last - first + 1];
                for (int position = first; position <= last; position++)
                    spanPitches[position - first] = series[position];

                if (hasReference)
                {
                    var spanReference = new int[last - first + 1];
                    for (int position = first; position <= last; position++)
                        spanReference[position - first] = reference![position];
                    spanPitches = RowForms.OctaveFoldToward(spanPitches, spanReference).ToArray();
                }

                // The reversal (his order 2026-08-11) is applied LAST, after
                // every pitch value is finalized — so it is purely "read the
                // same notes back to front" and cannot change what the
                // octave-folding above computed.
                if (_reversedSpans.Contains(span))
                    Array.Reverse(spanPitches);

                // The sounding note highlights in the house teal while it plays
                // (his order 2026-08-11) — PlayingSpan/PlayingIndexInSpan are
                // set by the tab during playback only (see SpanClicked) and
                // returned to null/-1 when the sound stops.
                bool isPlayingThisSpan = PlayingSpan is RowMarker playingSpan && playingSpan.Equals(span);

                double spanFirstX = x;
                for (int noteIndex = 0; noteIndex < spanPitches.Length; noteIndex++)
                {
                    bool highlight = isPlayingThisSpan && noteIndex == PlayingIndexInSpan;
                    RowStaffGlyphs.DrawQuarterNote(dc, x, spanPitches[noteIndex],
                        bottomLineY, sp, pixelsPerDip, highlight ? RowStaffGlyphs.HighlightBrush : spanBrush);
                    x += step;
                }

                // Recorded for the click audition (D132) as the span is drawn,
                // so what answers a click is exactly what was written — the
                // octave-folded pitches, not the raw transformed ones — and the
                // hit test cannot drift from the drawing the way a second,
                // parallel layout computation would.
                _spanHitAreas.Add((spanFirstX - step / 2.0, x - step / 2.0, spanPitches, spanIndex, span));

                DrawSpanName(dc, spanFirstX, nameTop, sp,
                    pixelsPerDip, SpanDisplayName(span), spanBrush);

                // The span's starting barline: the double bar drawn before
                // this span (its left edge is one step before the span's first
                // note — see the barline drawing below), or the clef for the
                // first span, which no barline precedes. The arrow anchors to
                // its RIGHT edge (his order 2026-08-17); the first span's
                // arrow stands a further 4px LEFT of its clef anchor (his
                // order later the same day).
                double startBarlineRight = spanIndex == 0
                    ? clefRight - FirstSpanArrowLeftShift
                    : spanFirstX - step + RowStaffGlyphs.MeasureGlyphWidth(RowStaffGlyphs.GlyphBarlineDouble, sp);
                DrawSpanArrows(dc, span, startBarlineRight, bottomLineY, sp, pixelsPerDip, spanBrush);

                var fieldNumbers = SpanFieldNumbers;
                int fieldNumber = fieldNumbers != null && spanIndex < fieldNumbers.Count
                    ? fieldNumbers[spanIndex]
                    : 0;
                // The count number stands OVER the span's center, above one
                // ledger line (his order 2026-08-18): horizontally centered
                // between the span's first and last note centers (x here is
                // one step past the last note), its ink resting just above
                // the height the FIRST ledger line above the staff takes —
                // one space over the top line, five over the bottom one.
                DrawSpanField(dc, (spanFirstX + x - step) / 2.0, bottomLineY - 5.0 * sp,
                    fieldNumber, pixelsPerDip);

                if (spanIndex < spans.Count - 1)
                {
                    // The double barline sits ONE note's spacing after the
                    // span's last note, and the next span's first note one
                    // spacing after it — so the separation reads evenly on both
                    // sides. It used to be drawn half a spacing after the last
                    // note while the next span still began a whole spacing
                    // later, which left the gap he reported after the barline.
                    RowStaffGlyphs.DrawGlyph(dc, RowStaffGlyphs.GlyphBarlineDouble,
                        x, bottomLineY, sp, pixelsPerDip);
                    x += step;
                }
            }

            dc.Pop();   // the content scale
        }

        /// <summary>
        /// The span's name, written straight under its LEFTMOST note and
        /// left-justified there (his ruling 2026-08-04). The angled leader that
        /// carried the name before is gone: rotating the text onto a 45-degree
        /// line never read properly, whether the line crossed the letters or ran
        /// alongside them, so the name is now plain horizontal text under the
        /// span it belongs to. It takes the span's own color, which is what ties
        /// it to those notes now that no line joins them.
        ///
        /// Drawn at <paramref name="nameTop"/> — the line whose bottom is the
        /// control's own bottom edge, 3px below the staff frame (his order
        /// 2026-08-17), no longer a fixed distance under the bottom staff line.
        /// </summary>
        private static void DrawSpanName(DrawingContext dc, double firstNoteX, double nameTop,
            double sp, double pixelsPerDip, string name, Brush brush)
        {
            if (string.IsNullOrWhiteSpace(name)) return;

            var text = new FormattedText(name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                SpanNameTypeface, SpanNameFontSize, brush, pixelsPerDip);

            double headWidth = RowStaffGlyphs.MeasureGlyphWidth(RowStaffGlyphs.GlyphNoteheadBlack, sp);
            dc.DrawText(text, new Point(firstNoteX - headWidth / 2.0, nameTop));
        }

        /// <summary>
        /// One span's SINGLE arrow button (his order 2026-08-17, replacing the
        /// left/right pair), with NO border around it (his order 2026-08-10).
        /// Drawn ON the staff region: its ink's left edge stands
        /// <see cref="ArrowTipOffset"/> to the right of
        /// <paramref name="startBarlineRight"/> — the span's starting barline,
        /// where the retired pair's LEFT arrow stood — and it rides at the
        /// second ledger line above the staff.
        ///
        /// The arrow shows the span's CURRENT reading direction and clicking
        /// it flips both the direction and its own face: "→" drawn plain
        /// WHITE while the span reads in its normal order (the default
        /// state), "←" drawn in the span's own color while it reads in
        /// reverse — only the reversing state highlights. Its hit rectangle
        /// is recorded into <see cref="_arrowButtonHitAreas"/> as it is
        /// drawn, the same pattern <see cref="_spanHitAreas"/> uses.
        /// </summary>
        private void DrawSpanArrows(DrawingContext dc, RowMarker span, double startBarlineRight,
            double bottomLineY, double sp, double pixelsPerDip, Brush spanBrush)
        {
            bool reversed = _reversedSpans.Contains(span);

            // Two ledger lines above the staff: the first ledger line sits one
            // space over the top line, the second two — and the top line is
            // four spaces over the bottom one, so the arrow's center rides six
            // spaces above bottomLineY.
            double centerY = bottomLineY - 6.0 * sp;
            double inkLeft = startBarlineRight + ArrowTipOffset;

            Brush glyphBrush = reversed ? spanBrush : Brushes.White;
            var text = new FormattedText(
                reversed ? ReversedOrderArrow : NormalOrderArrow,
                CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                SpanNameTypeface, ButtonGlyphFontSize, glyphBrush, pixelsPerDip);

            // Placed by the glyph's own INK, not its text line box — the box
            // reserves ascender and descender room an arrow never uses, so
            // placing the box would land the arrow visibly off both measures
            // (his correction 2026-08-10, "the moves requested did not
            // occur"). Anchoring the ink's LEFT edge holds the arrow in one
            // place whichever way it points, since the two glyphs' ink boxes
            // match.
            var ink = text.BuildGeometry(new Point(0, 0)).Bounds;
            dc.DrawText(text, new Point(
                inkLeft - ink.X,
                centerY - ink.Height / 2.0 - ink.Y));

            _arrowButtonHitAreas.Add((new Rect(
                inkLeft + ink.Width / 2.0 - ButtonSize / 2.0,
                centerY - ButtonSize / 2.0,
                ButtonSize, ButtonSize), span));
        }

        /// <summary>
        /// One span's count number, with NO BORDER DRAWN around it (his order
        /// 2026-08-16: "Hide the text box borders. We just want to see the
        /// numbers centered there."). It stands over the CENTER of its span,
        /// above one ledger line (his order 2026-08-18): its ink is centered
        /// on <paramref name="centerX"/> and its ink's BOTTOM rests 1px above
        /// <paramref name="ledgerLineY"/>, the height the first ledger line
        /// above the staff takes. The number comes from
        /// <see cref="SpanFieldNumbers"/> and is 0 when nothing has set one.
        /// </summary>
        private static void DrawSpanField(DrawingContext dc, double centerX, double ledgerLineY,
            int number, double pixelsPerDip)
        {
            var text = new FormattedText(
                number.ToString(CultureInfo.CurrentCulture),
                CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                SpanNameTypeface, SpanFieldFontSize, Brushes.White, pixelsPerDip);

            // Placed by the digits' own INK, the same correction the arrow
            // glyphs take: a text line box carries ascent and descent the drawn
            // digits do not fill, so placing the box would leave the number
            // standing off where it was aimed.
            var ink = text.BuildGeometry(new Point(0, 0)).Bounds;
            dc.DrawText(text, new Point(
                centerX - ink.Width / 2.0 - ink.X,
                ledgerLineY - 1.0 - ink.Height - ink.Y));
        }

        /// <summary>
        /// The spans as they are DRAWN, left to right — the same order
        /// <see cref="SpanFieldNumbers"/> is indexed by. Public so the owner can
        /// build that list without reproducing the ordering rule, which would
        /// put the same decision in two places and let them drift apart.
        /// </summary>
        public IReadOnlyList<RowMarker> DrawnSpans => OrderedSpans(SeriesPitches);

        /// <summary>The row's span markers, in the order they begin.</summary>
        private IReadOnlyList<RowMarker> OrderedSpans(IReadOnlyList<int>? series)
        {
            if (series == null || series.Count == 0) return Array.Empty<RowMarker>();
            return (Markers ?? Array.Empty<RowMarker>())
                .Where(m => m.Kind == RowMarkerKind.Span)
                .Where(m => m.FirstColumn < series.Count && m.LastColumn >= 0)
                .OrderBy(m => m.FirstColumn)
                .ThenBy(m => m.LastColumn)
                .ToArray();
        }

        private static int SpanLength(RowMarker span, int seriesCount)
        {
            int first = Math.Max(span.FirstColumn, 0);
            int last = Math.Min(span.LastColumn, seriesCount - 1);
            return Math.Max(last - first + 1, 0);
        }

        /// <summary>
        /// The name written under a span. A marker's TextId carries the fixed
        /// position prefix the marker-entry panel composes ("1-4:") followed by
        /// the typed name; only the typed part is written here, since the staff
        /// already shows which notes the span covers. A span with no typed name
        /// falls back to the whole TextId.
        /// </summary>
        private static string SpanDisplayName(RowMarker span)
        {
            string id = span.TextId ?? string.Empty;
            int colon = id.IndexOf(':');
            if (colon < 0 || colon + 1 >= id.Length) return id.Trim();
            string typed = id[(colon + 1)..].Trim();
            return typed.Length > 0 ? typed : id.Trim();
        }
    }

    /// <summary>
    /// Carries a span click's pitches plus WHICH span they came from, so the
    /// tab can drive <see cref="SpanSequenceStaffControl.PlayingSpan"/> and
    /// <see cref="SpanSequenceStaffControl.PlayingIndexInSpan"/> on the
    /// correct span during playback (his order 2026-08-11).
    /// </summary>
    /// <summary>
    /// A released span drag (D154, 2026-08-12): the span that was dragged, its
    /// notes, the color it is drawn in on the staff, and where the pointer was
    /// let go. The control raises this and does nothing else — whether anything
    /// accepts the drop is the owner's business.
    /// </summary>
    public sealed class SpanDroppedEventArgs : EventArgs
    {
        public SpanDroppedEventArgs(RowMarker span, IReadOnlyList<int> pitches, Brush color,
            bool isReversed, Point screenPoint)
        {
            Span = span;
            Pitches = pitches;
            Color = color;
            IsReversed = isReversed;
            ScreenPoint = screenPoint;
        }

        /// <summary>
        /// The span's direction of flow at the moment it was dragged: true when
        /// its left arrow was in force, so <see cref="Pitches"/> are already
        /// backward (D156).
        /// </summary>
        public bool IsReversed { get; }

        /// <summary>The span marker that was dragged.</summary>
        public RowMarker Span { get; }

        /// <summary>The span's own notes, in order.</summary>
        public IReadOnlyList<int> Pitches { get; }

        /// <summary>The color this span is drawn in on the spans staff.</summary>
        public Brush Color { get; }

        /// <summary>Where the pointer was released, in screen coordinates.</summary>
        public Point ScreenPoint { get; }
    }

    /// <summary>
    /// A span's reading order changed by a click on its own arrow pair above
    /// the spans staff (D156, 2026-08-12).
    /// </summary>
    public sealed class SpanReadingOrderChangedEventArgs : EventArgs
    {
        public SpanReadingOrderChangedEventArgs(RowMarker span, bool isReversed)
        {
            Span = span;
            IsReversed = isReversed;
        }

        /// <summary>The span whose arrow pair was clicked.</summary>
        public RowMarker Span { get; }

        /// <summary>True when it now reads backward (the left arrow).</summary>
        public bool IsReversed { get; }
    }

    public sealed class SpanClickedEventArgs : EventArgs
    {
        public SpanClickedEventArgs(RowMarker span, IReadOnlyList<int> pitches)
        {
            Span = span;
            Pitches = pitches;
        }

        public RowMarker Span { get; }
        public IReadOnlyList<int> Pitches { get; }
    }

    /// <summary>
    /// The floating copy of grabbed notation, shown in a Popup that follows
    /// the pointer while either <see cref="SpanSequenceStaffControl"/> (a
    /// span) or <see cref="SeriesQuarterNoteStaffControl"/> (the row itself,
    /// original or transformed) is dragging one (his order 2026-08-11 and its
    /// 2026-08-11 extension: "the tone rows, the original or a transform when
    /// it's present, should also be able to drag and drop"). Draws the
    /// grabbed notes on a small staff — no clef — sitting just above a
    /// crosshair that marks the pointer's exact position, so the exact drop
    /// point stays visible under a copy that is otherwise much smaller than
    /// the full-size rendering it was grabbed from.
    ///
    /// Red for now: nothing sets <see cref="ValidTarget"/>, since no drop
    /// target exists yet to turn it green (his words: "that's not our concern
    /// at this point").
    /// </summary>
    internal sealed class DraggedNotationGhostVisual : FrameworkElement
    {
        private static readonly Brush InvalidCrosshairBrush =
            new SolidColorBrush(Color.FromRgb(0xE0, 0x30, 0x30));
        private static readonly Brush ValidCrosshairBrush =
            new SolidColorBrush(Color.FromRgb(0x30, 0xC0, 0x30));

        static DraggedNotationGhostVisual()
        {
            ((Freezable)InvalidCrosshairBrush).Freeze();
            ((Freezable)ValidCrosshairBrush).Freeze();
        }

        public DraggedNotationGhostVisual()
        {
            IsHitTestVisible = false;
        }

        /// <summary>The grabbed notes' own pitches, exactly as they stood at the
        /// moment they were grabbed (whatever transformation, octave-folding, or
        /// reversal was in force already applied — the same values the click
        /// audition plays).</summary>
        public int[] Pitches { get; set; } = Array.Empty<int>();

        /// <summary>The color the notes were drawn in, so the copy still reads
        /// as what it was grabbed from — a span's own color, or the row
        /// staff's plain notehead color for a whole row.</summary>
        public Brush NotationBrush { get; set; } = RowStaffGlyphs.PassiveMarkerBrush;

        /// <summary>
        /// True while the pointer stands somewhere the notes could be dropped,
        /// which draws the crosshair GREEN instead of red (his order
        /// 2026-08-12, D155: "while the pointer is in that lane, it should turn
        /// green"). The dragging control sets it from the test its owner
        /// supplied — see <c>DropTargetTest</c> on either staff control.
        /// </summary>
        public bool ValidTarget { get; set; }

        private const double CrosshairRadius = 8.0;
        private const double CrosshairThickness = 1.6;
        private const double NotationGap = 6.0;
        private const double NoteStep = 14.0;
        private const double SidePadding = 10.0;
        private const double NoteSpace = 5.0;
        private const double HeadroomSpaces = 3.0;
        private const double FootroomSpaces = 3.0;

        private double StaffFrameHeight => (HeadroomSpaces + 4.0 + FootroomSpaces) * NoteSpace;
        private double BottomLineY => (HeadroomSpaces + 4.0) * NoteSpace;

        /// <summary>The horizontal run from the first note's center to the last's —
        /// zero for a one-note span, so it alone never widens the ghost.</summary>
        private double NoteRunWidth => Math.Max(Pitches.Length - 1, 0) * NoteStep;

        private double GhostWidth =>
            Math.Max(NoteRunWidth + SidePadding * 2.0, CrosshairRadius * 2.0 + 4.0);
        private double GhostHeight => StaffFrameHeight + NotationGap + CrosshairRadius * 2.0 + 4.0;

        /// <summary>The crosshair's center, in this element's own coordinates —
        /// what <see cref="SpanSequenceStaffControl.PositionGhost"/> lines up
        /// with the pointer.</summary>
        public Point CrosshairCenter => new(GhostWidth / 2.0, GhostHeight - CrosshairRadius - 2.0);

        protected override Size MeasureOverride(Size availableSize) => new(GhostWidth, GhostHeight);

        protected override void OnRender(DrawingContext dc)
        {
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            // The staff and its notes — the same drawing SpanSequenceStaffControl
            // itself uses, minus the clef, which a copy this small has no room
            // to carry meaningfully.
            var backdrop = new SolidColorBrush(Color.FromArgb(0xC8, 0x00, 0x00, 0x00));
            dc.DrawRoundedRectangle(backdrop, null,
                new Rect(0, 0, GhostWidth, StaffFrameHeight), 3, 3);

            // The staff runs the ghost's full width, and SidePadding is the SAME
            // margin on both sides — from the left edge to the first note's
            // center, and from the last note's center to the right edge — by
            // construction, since GhostWidth is built from NoteRunWidth plus
            // SidePadding twice. His report 2026-08-11: the first note sat hard
            // against the left edge, because the old margins were not equal.
            RowStaffGlyphs.DrawStaffLines(dc, 0, GhostWidth, BottomLineY, NoteSpace);

            double x = SidePadding;
            foreach (int pitch in Pitches)
            {
                RowStaffGlyphs.DrawQuarterNote(dc, x, pitch, BottomLineY, NoteSpace, pixelsPerDip, NotationBrush);
                x += NoteStep;
            }

            Point center = CrosshairCenter;
            var pen = new Pen(ValidTarget ? ValidCrosshairBrush : InvalidCrosshairBrush, CrosshairThickness);
            dc.DrawLine(pen, new Point(center.X - CrosshairRadius, center.Y), new Point(center.X + CrosshairRadius, center.Y));
            dc.DrawLine(pen, new Point(center.X, center.Y - CrosshairRadius), new Point(center.X, center.Y + CrosshairRadius));
        }
    }
}
